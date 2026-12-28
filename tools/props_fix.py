# ============================================================
#  props_fix.py - the game that froze in places with a lot of trees
#
#  Each picture the game lists what it is going to draw: units, buildings and props (trees, bushes, rocks). A prop has a
#  number, which goes on with each block of 4 x 4 cells seen, and two tables hold 1024 of them: one bit each (already
#  listed) and one dword each (the height the smooth ground hides it at). Nothing checks the number. With the 1996 distance it
#  stays under; with TN+'s Object distance, or its smooth ground (which brings all the plants that stand on it), a forest goes
#  past 1024: the heights then fall on the list itself, whose rings no longer close, and the game walks one for ever. The bits
#  fall outside too, are never cleared, and those trees are not drawn any more.
#  Two more limits next to it: the blocks are kept in 512 places, linked by a number of which one byte is read (past 255 the
#  walk goes astray), without a check; and a full list (400 objects, 1200 with TN+) writes over its last object, which is
#  already in a ring: same endless walk.
#
#  Now: 8192 props (the most 511 blocks of 16 cells hold), 3400 objects (more than 511 blocks bring), the bits next to the heights in the memory the game
#  takes for each picture (59 KB more, of the 1.5 MB TN+'s prepared exe gives it: not with the game's own 312 KB), whole links, and at each limit what does not fit is left out:
#  nothing is ever written outside. The units have 300 places for the 300 there can be: nothing to do there.
#
#  In place, nothing elsewhere, no jump into free room. No copy of the game's code: each place known by its length and SHA-256.
#
#   python props_fix.py cs                                C# table for TN+ (src/TNPlusProps.cs)
#   python props_fix.py sum EN_IMAGE FR_IMAGE             length and SHA-256 of the places (memory images from 0x1AB000)
#   python props_fix.py test EN_IMAGE FR_IMAGE MEM...     copies of a running game (from 0): the listing, before / after
# ============================================================
import hashlib
import struct
import sys

PROPS, BLOCKS, OBJECTS = 8192, 511, 3400
BASE = 0x1AB000                                  # first address of the memory images

# the pieces: name, place in the English exe (the French one: 0x10 bytes before), length, code
PIECES = [
    # which block of 4 x 4 cells is kept where: the whole link (al = the block's kind, edx = its place on the map)
    ('link', 0x2991D7, 0x23, '''
        movzx ebx, bl
    again:
        test ebx, ebx
        je done
        cmp [ebx*8 + {block}], edx
        je done
        movzx ebx, word ptr [ebx*8 + {block} + 4]
        jmp again
    done:
        mov eax, ebx
        pop esi
        pop ecx
        pop ebx
        ret
    '''),
    # one more block, unless the places are all taken (di = the first free one, ebx = the kind, eax = 8 x it)
    ('block', 0x299128, 0x4C, '''
        cmp di, {last}
        jae {noroom}
        movzx edx, di
        mov cx, [eax + {block} + 4]
        mov [edx*8 + {block} + 4], cx
        mov [eax + {block} + 4], di
        mov eax, [esp]
        mov [edx*8 + {block}], eax
        imul eax, ebx, 19
        movsx ax, byte ptr [eax + {kind}]
        add ax, [edx*8 + {block} + 6]
        inc edi
        mov [edx*8 + {block} + 14], ax
    '''),
    # the memory of one picture: units, objects, props (heights, then the bits, cleared). The list stays at the address it had,
    # behind room for the old table: at the edge of the view the game reads a height just past its columns, where a pointer
    # into the list can lie, and the trees there would not be the same ones
    ('memory', 0x2A0EFD, 0x4A, '''
        mov eax, 0x14B0
        call {alloc}
        mov [{units}], eax
        mov eax, {listbytes}
        call {alloc}
        mov [{list}], eax
        mov eax, {propbytes}
        call {alloc}
        mov [{props}], eax
        add eax, {bits}
        mov ebx, {bitbytes}
        xor edx, edx
        call {memset}
        mov [{count}], dx
        pop edx
        pop ebx
        ret
    '''),
    # one unit or building in the ring of a place (eax = the place, dx = the unit), unless the list is full
    ('unit', 0x2A10E8, 0x78, '''
        push ebx
        push ecx
        movsx ecx, dx
        mov ebx, eax
        movzx eax, word ptr [{count}]
        cmp eax, {objects}
        jae full
        lea eax, [eax + eax*2]
        shl eax, 2
        add eax, [{list}]
        mov edx, [ebx]
        test edx, edx
        jne more
        mov [ebx], eax
        mov [eax + 8], eax
        jmp linked
    more:
        push dword ptr [edx + 8]
        pop dword ptr [eax + 8]
        mov [edx + 8], eax
    linked:
        inc byte ptr [ebx + 0x1E]
        xor edx, edx
        mov [eax], cx
        mov [eax + 2], dx
        mov [eax + 4], edx
        mov dl, 1
        mov eax, ecx
        sar eax, 3
        and cl, 7
        shl dl, cl
        or [eax + {unitbits}], dl
        inc word ptr [{count}]
    full:
        pop ecx
        pop ebx
        ret
    '''),
    # the old check of a full list, which gave the last object twice: the routine above has its own
    ('check', 0x2A14EC, 0x16, '''
        jmp {goon}
    '''),
    # a prop: its number (dx), was it listed, is there room (esi = its block, 0: none)
    ('prop', 0x2A16A9, 0x4C, '''
        mov [esp + 0x3C], dx
        test esi, esi
        je {skip}
        cmp edx, {maxprops}
        jae {skip}
        mov ecx, edx
        mov eax, edx
        shr eax, 5
        mov edi, [{props}]
        mov eax, [edi + eax*4 + {bits}]
        shr eax, cl
        test al, 1
        jne {skip}
        movzx eax, word ptr [{count}]
        cmp eax, {objects}
        jae {skip}
    '''),
    # it is listed now
    ('listed', 0x2A17FA, 0x1B, '''
        movzx ecx, word ptr [esp + 0x3C]
        mov eax, [{props}]
        mov edx, 1
        shl edx, cl
        shr ecx, 5
        or [eax + ecx*4 + {bits}], edx
    '''),
]
# filled by "sum": SHA-256 of each place as the game has it, English then French
SUMS = {
    'link':   ('03bc35f4ef7409157943d5faeb177209fa0b7a778da114287210795e72f49c79',
               '706e97395044be83e390eafac5dca4ee30e072bbc1064f8434e4bda92f05b3b6'),
    'block':  ('f9dadc63015b12828b016fac3d1875558565b077f98a4bfede43aed5c7b5cc73',
               '2866abac80dc82681cefb85d39e312e086cce1c627d1f5af2651898394203981'),
    'memory': ('f953d801638d4fc37ff6d2b5103cd7846b302db9f5007e8162604b4f30e47099',
               '082357b3211f44ce4cc17feef3bfd8918414a33f1d416088f99265b7e33b5477'),
    'unit':   ('8003645597c2a1990a209c8325dd9537015f21bd40db8f430f6b2855764ccbe1',
               '695f4fdd6046e92f8fd047c8cdf5ab221d1f49adf56f3d6b30c421114c69113c'),
    'check':  ('b7d03de554ad6abc71e9233561d1c5c7e4932de0e32519545bdd6f65ac2cffee',
               'de53baf5ec9872517bf2bc0c64f3e055099dbb965a986e0f6bb76fbec43f2fbe'),
    'prop':   ('2eb1d76d922c2b1dcffdd4758c2c76c3f7e0b4c2286fbe3f3ce2037d1189a89b',
               '21d7008d0256fff5175fb2eb201dd80288039adb8be2bf09a2f09d2843376a32'),
    'listed': ('d3de4f7a5ea2072c26bb4b075b28ce7cdb2852024cd4e24f85690d34843eccba',
               '63c10b694ad0ef4bf2a6c6ddee836c2b943a1fbe6458d5dee7def138d00c28a8'),
}


def names(l):
    d = 0xB0 if l else 0
    return dict(noroom=0x2991A2 - 0x10 * l, goon=0x2A1502 - 0x10 * l, skip=0x2A181C - 0x10 * l, alloc=(0x2C4F40, 0x2C4FD0)[l],
                memset=(0x2E7DF0, 0x2E84A0)[l], block=0x3CB8EC + d, kind=0x3CAE9E + d, last=BLOCKS, units=0x420150 + d, props=0x42014C + d,
                list=0x420140 + d, count=0x420156 + d, unitbits=0x3C5D9C + d, bits=PROPS * 4, bitbytes=PROPS // 8, propbytes=PROPS * 4 + PROPS // 8,
                listbytes=OBJECTS * 12, objects=OBJECTS, maxprops=PROPS)


def at(l, p):
    return p[1] - 0x10 * l


def build(l):
    import keystone
    ks = keystone.Ks(keystone.KS_ARCH_X86, keystone.KS_MODE_32)
    out = []
    for p in PIECES:
        c = bytes(ks.asm(p[3].format(**names(l)), at(l, p))[0])
        assert len(c) <= p[2], '%s: %d bytes for %d' % (p[0], len(c), p[2])
        out.append((at(l, p), c + b'\x90' * (p[2] - len(c))))
    return out


def cs():
    o = ['// Generated by tools/props_fix.py (python props_fix.py cs > ../src/TNPlusProps.cs): do not edit.',
         '// No more freeze in places with a lot of trees: %d props and %d objects a picture, and nothing written past them.' % (PROPS, OBJECTS),
         '// In place, English then French exe. Ours only, no game code in it: the places are known by their length and SHA-256.',
         'static class PropsFix', '{', '    public const int Props = %d, Objects = %d;' % (PROPS, OBJECTS)]
    b = [build(0), build(1)]
    o.append('    public static readonly uint[][] At = { ' + ', '.join('new[] { ' + ', '.join('0x%XU' % a for a, _ in x) + ' }' for x in b) + ' };')
    for name, get in (('SeenSum', lambda l: [SUMS[p[0]][l] for p in PIECES]), ('New', lambda l: [c.hex().upper() for _, c in b[l]])):
        o.append('    public static readonly string[][] %s = {' % name)
        for l in (0, 1):
            o.append('        new[] { ' + (',\n' + ' ' * 16).join('"%s"' % s for s in get(l)) + ' }' + (',' if l == 0 else ' };'))
    print('\n'.join(o + ['}']))


def sums(images):
    for p in PIECES:
        print("    %-9s ('%s',\n               '%s')," % ("'%s':" % p[0], *[hashlib.sha256(images[l][at(l, p) - BASE:at(l, p) - BASE + p[2]]).hexdigest() for l in (0, 1)]))


class Game:
    """the game's own listing of a place of the map, in unicorn, on a copy of a running game"""
    END, STACK, NODES = 0x5F00000, 0x5E00000, 0x5C00000

    def __init__(self, mem, l, images, fixed):
        import unicorn
        from unicorn import x86_const as X
        self.X, self.l, self.d = X, l, 0xB0 if l else 0
        m = bytearray(mem)
        for p in PIECES:                         # the game's own code first, with TN+ 1.2.13's two numbers (1200 objects)
            a = at(l, p); m[a:a + p[2]] = images[l][a - BASE:a - BASE + p[2]]
        for a, o, n in ((0x2A0F2C, 'B8C0120000', 'B840380000'), (0x2A14F2, '663D9001', '663DB004'), (0x2A16DC, '6681F99001', '6681F9B004')):
            a -= 0x10 * l; o, n = bytes.fromhex(o), bytes.fromhex(n)
            assert m[a:a + len(o)] == o, hex(a); m[a:a + len(o)] = n
        if fixed:
            for a, c in build(l): m[a:a + len(c)] = c
        a = (0x2E7DF0, 0x2E84A0)[l]               # the library's fill, without its segments: eax = where, ebx = how many, dl
        c = bytes.fromhex('5751508BF88BCB8AC2F3AA58595FC3'); m[a:a + len(c)] = c
        self.m = m
        u = self.u = unicorn.Uc(unicorn.UC_ARCH_X86, unicorn.UC_MODE_32)
        u.mem_map(0, 0x6000000); u.mem_write(0, bytes(m)); self.start = bytes(m)
        self.outside = []
        u.hook_add(unicorn.UC_HOOK_MEM_WRITE, self.wrote)
        self.zones = []

    def w(self, a): return struct.unpack('<H', self.u.mem_read(a, 2))[0]
    def q(self, a): return struct.unpack('<I', self.u.mem_read(a, 4))[0]

    def wrote(self, u, access, a, size, value, _):   # by the listing itself (the height it asks for has its own notes)
        pc = u.reg_read(self.X.UC_X86_REG_EIP) + 0x10 * self.l
        if self.zones and (0x2A10E8 <= pc < 0x2A1840 or 0x299080 <= pc < 0x299200) and not any(x <= a and a + size <= y for x, y in self.zones): self.outside.append(a)

    def call(self, f, **regs):
        X, u = self.X, self.u
        for r in ('EAX', 'EBX', 'ECX', 'EDX', 'ESI', 'EDI', 'EBP'): u.reg_write(getattr(X, 'UC_X86_REG_' + r), regs.get(r.lower(), 0))
        u.mem_write(self.STACK, struct.pack('<I', self.END)); u.reg_write(X.UC_X86_REG_ESP, self.STACK)
        try: u.emu_start(f, self.END, count=3000000)
        except Exception as e: raise AssertionError('%s at %x in %x' % (e, u.reg_read(X.UC_X86_REG_EIP), f))
        assert u.reg_read(X.UC_X86_REG_EIP) == self.END, 'did not come back from %x' % f
        assert u.reg_read(X.UC_X86_REG_ESP) == self.STACK + 4

    def picture(self, places, smooth):
        """lists the props of these cells, those of 'smooth' through the smooth ground's place; what the game then holds"""
        u, d, f = self.u, self.d, 0x10 * self.l
        u.mem_write(0x355000, self.start[0x355000:0x600000])
        self.zones = []; self.outside = []
        self.call(0x2A0EC8 - f)
        units, props, objs = (self.q(a + d) for a in (0x420150, 0x42014C, 0x420140))
        ground = self.q(0x427DE0 + d) - 0x20
        n = len(places)
        u.mem_write(self.NODES, b''.join(struct.pack('<IIIIhhIII', 0, 0, 0, 0, x, y, 0, 0, 0)[:32] for x, y in places))
        u.mem_write(ground, bytes(12)); u.mem_write(ground + 0x1E, b'\0')
        fixed = self.fixed()
        size = (PROPS * 4 + PROPS // 8, OBJECTS * 12) if fixed else (0x1000, 14400)
        B = lambda a, k: (a + d, a + d + k)
        self.zones = [(units, units + 0x4B0), (props, props + size[0]), (objs, objs + size[1]), (self.NODES, self.NODES + 32 * n), (self.STACK - 0x1000, self.STACK + 4),
                      (ground, ground + 0x20), B(0x3C5D9C, 0x26), B(0x3C9E1C, 0x80), B(0x3CB0EC, 0x800), B(0x3CB8EC, 0x1000), B(0x3CC8EC, 6), B(0x3C5DC0, 4), B(0x420156, 2),
                      B(0x427E08, 4), B(0x427F40, 4), B(0x43CA60, 4)]
        hung = None
        for i in range(n + len(smooth)):
            node = self.NODES + 32 * i
            if i >= n: node = ground; u.mem_write(ground + 0x10, struct.pack('<hh', *smooth[i - n]))
            try: self.call(0x2A13B8 - f, eax=node, edx=0)
            except AssertionError as e: hung = str(e); break
        self.zones = []
        count = self.w(0x420156 + d); mem = bytes(u.mem_read(objs, 12 * min(count, size[1] // 12)))
        items = [struct.unpack_from('<hHHHI', mem, 12 * i) for i in range(len(mem) // 12)]
        rings, broken, held = [], 0, 0
        for i in range(n + 1):
            node = self.NODES + 32 * i if i < n else ground
            h = q = self.q(node); r = []
            while h:
                k = (q - objs) // 12
                if (q - objs) % 12 or not 0 <= k < len(items) or len(r) > 4000: broken += 1; break
                r.append(k); q = items[k][4]
                if q == h: break
            rings.append(tuple(r)); held += len(r)
        blocks = self.w(0x3CC8F0 + d)
        where = []                               # what each object is: the unit, or the prop with the place of its block
        for e, kind, b, num, _ in items:
            where.append((e,) if e else (kind, bytes(u.mem_read(0x3CB8EC + d + 8 * b, 4)), num, self.w(props + 4 * num + 2) == 9999, bytes(u.mem_read(props + 4 * num, 4)) if self.w(props + 4 * num + 2) != 9999 else b''))
        highest = max([x[3] for x in items if not x[0]] or [0])
        return dict(count=count, rings=rings, broken=broken, held=held, outside=len(self.outside), first=[hex(a) for a in self.outside[:3]], hung=hung, blocks=blocks, highest=highest, where=where,
                    end=objs + size[1])

    def fixed(self): return self.m[at(self.l, PIECES[0]):at(self.l, PIECES[0]) + 3] == build(self.l)[0][1][:3]


def test(images, mems):
    import random
    first = None
    for f in mems:
        mem = bytearray(open(f, 'rb').read())
        near = lambda i: sum(x == y for x, y in zip(mem[0x299000:0x2A1900], images[i][0x299000 - BASE:0x2A1900 - BASE]))
        l = 0 if near(0) > near(1) else 1
        for z in ((0x290000, 0x2AB000),):    # a copy taken after a freeze can have holes in its code
            mem[z[0]:z[1]] = images[l][z[0] - BASE:z[1] - BASE]
        d = 0xB0 if l else 0
        if first is None: first = mem
        elif l: mem[0x3C5ECC:0x3CE690] = first[0x3C5E1C:0x3CE5E0]; mem[0x41EB68 + d:0x41EB70 + d] = first[0x41EB68:0x41EB70]     # the first copy's trees and place (a map with few trees proves little)
        cx, cy = (struct.unpack_from('<h', mem, a + d + 2)[0] for a in (0x41EB68, 0x41EB6C))
        print(f.replace(chr(92), '/').split('/')[-2], ('English', 'French')[l], 'camera', cx, cy)
        a, b = Game(mem, l, images, False), Game(mem, l, images, True)
        def cells(r, far=None): return [(x, y) for y in range(cy - r, cy + r) for x in range(cx - r, cx + r) if 0 < x < 511 and 0 < y < 511 and (far is None or max(abs(x - cx), abs(y - cy)) < far)]
        R = random.Random(28)
        same = other = 0; most = 0
        for t in range(60):                      # ordinary views: a wedge, near cells in their places, far ones on the smooth ground
            import math
            yaw, r, half = R.uniform(-3.2, 3.2), R.choice((20, 30, 48)), R.uniform(.5, .8)
            v = [(x, y) for x, y in cells(r) if abs(math.remainder(math.atan2(y - cy, x - cx) - yaw, 2 * math.pi)) < half and math.hypot(x - cx, y - cy) < r]
            near = [c for c in v if math.hypot(c[0] - cx, c[1] - cy) < 20]; far = [c for c in v if c not in set(near)]
            p = a.picture(near, far)
            if p['highest'] >= 1024 or p['count'] >= 1200 or p['blocks'] > 255: continue
            q = b.picture(near, far); most = max(most, p['count'])
            if all(p[k] == q[k] for k in ('count', 'rings', 'where', 'broken', 'hung')) and not q['outside']: same += 1
            else: other += 1; print('   not the same:', [k for k in ('count', 'rings', 'where', 'broken', 'hung') if p[k] != q[k]], p['count'], q['count'], p['hung'], q['hung'], q['first'])
            if p['outside']: print('   before writes outside in an ordinary view?', p['first'])
        print('   ordinary views: %d the same, %d not (up to %d objects)' % (same, other, most))
        assert same and not other
        for r in (30, 38, 48, 60, 90):           # whole turns: more than any picture asks for
            v = cells(r); near = [c for c in v if max(abs(c[0] - cx), abs(c[1] - cy)) < 12]; far = [c for c in v if c not in set(near)]
            for n, g in (('before', a), ('after', b)):
                p = g.picture(near, far)
                print('   %3d cells around, %-6s: %4d blocks, highest prop %5d, %4d objects (%4d in rings), written outside %4d %s, broken rings %d %s'
                      % (r, n, p['blocks'], p['highest'], p['count'], p['held'], p['outside'], p['first'], p['broken'], p['hung'] or ''))
                if n == 'after':
                    assert not p['outside'] and not p['broken'] and not p['hung'] and p['held'] == p['count'] and p['count'] <= OBJECTS and p['blocks'] <= BLOCKS
                    k = [x for x in p['where'] if len(x) > 1]; assert len(set(x[2] for x in k)) == len(k), 'a prop twice'
    print('good')


if __name__ == '__main__':
    what = sys.argv[1] if len(sys.argv) > 1 else ''
    if what == 'cs': cs()
    elif what == 'sum': sums([open(f, 'rb').read() for f in sys.argv[2:4]])
    elif what == 'test': test([open(f, 'rb').read() for f in sys.argv[2:4]], sys.argv[4:])
    else: print(__doc__ or open(__file__).read().split('# ====')[1])
