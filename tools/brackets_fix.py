# ============================================================
#  brackets_fix.py - the squad's brackets that all vanished in front of many buildings and trees
#
#  The game notes each unit it draws in a list of 64 places (its box on the screen and its number), emptied at the start of
#  each picture; the brackets, the click that picks a target, the next / previous target keys and the lock read it. Trees and
#  props went in it too, though nothing ever does anything with them, and the far ones come first: in a village the 64 places
#  were full of trees before the squad's turn came. With the game's own distances that takes a crowded place (43 at the worst
#  place of the map measured), with TN+'s Object distance on MAX a plain look at the village does it (up to 130 in view, 33 at
#  most of any use).
#
#  Now what no reader ever takes is not noted: a prop (class 0) whose type is not one of those the player can click (the
#  game's own table, a byte per type), and the classes above 5. The unit locked is always noted. The list, its place, its
#  64 places and its records stay the game's: its readers, and Terra Nova Uplink's, need no change.
#  Should 64 still not be enough, the oldest building or prop goes (the far ones come first), never the unit locked; if
#  there are only soldiers, vehicles and aircraft, the oldest one: the units a mission can hold with a mind of their own are
#  60, so they always all fit.
#
#  In place: the routine that notes a unit (108 bytes, 0x26A11C English), and one routine of the game nothing calls, jumps to
#  or points at (free_rooms.py) for the rest. No copy of the game's code: both known by their length and SHA-256.
#
#   python brackets_fix.py cs                        C# table for TN+ (src/TNPlusBrackets.cs)
#   python brackets_fix.py test                      in unicorn, both games, without a game: 0 to 1200 units
#   python brackets_fix.py test EN_IMAGE FR_IMAGE    the same, and side by side with the game's own routine (memory images)
#   python brackets_fix.py sum EN_IMAGE FR_IMAGE     the SHA-256 of the two places
# ============================================================
import hashlib
import random
import struct
import sys

SIZE, ROOM_SIZE, PLACES = 0x6C, 0x18B, 64
# per game: the routine, the free one, the count, the list, the 3D window (+8 its width), the unit locked, the units (37 bytes
# each, +1 the class, +2 the type), the props' types (3 bytes each, +0 can be clicked)
EXES = [dict(lang='English', at=0x26A11C, room=0x269BA0, count=0x35BF80, list=0x397CA0, view=0x38FB40, lock=0x35A93C, unit=0x3C3240, prop=0x3960C4,
             sha=('505ca297390816a44de69afb9c507437cf1eba17d2b3d5325e21e89c405a2244', '8ac1c06ee7b5ef1391fae9816dbc2ba2e8852d14b933d33e48c650fd1b8c5452')),
        dict(lang='French', at=0x26A12C, room=0x269BB0, count=0x35BFA0, list=0x397D50, view=0x38FBF0, lock=0x35A95C, unit=0x3C32F0, prop=0x396174,
             sha=('45f451fd56437d6948fb30f4b7642433011c7f6d8a1780bbe9efd099ee9b89d6', '5bb06c860c280272ddf68ae9181f724cc415f133668c2aca921c8a8c15d4047c'))]

# eax = the box (4 words: x0, y0, x1, y1), edx = the unit (its word, sign extended). (0xA5: movsd, which the assembler does not know)
NOTE = '''
    pushad
    mov esi, eax
    mov cx, [esi + 6]
    cmp cx, [esi + 2]
    jl gone
    mov cx, [esi + 4]
    cmp cx, [esi]
    jl gone
    test cx, cx
    jl gone
    mov ecx, [{view}]
    mov cx, [ecx + 8]
    cmp [esi], cx
    jg gone
    call {room}
    jc gone
    .byte 0xA5
    .byte 0xA5
    mov [edi], dx
    inc dword ptr [{count}]
gone:
    popad
    ret
'''
# is unit edx of any use (carry: no); then edi = where it goes, a place made if there is none left
ROOM = '''
    cmp dx, [{lock}]
    je keep
    imul ebx, edx, 37
    movzx eax, word ptr [ebx + {unit} + 1]
    cmp al, 5
    ja useless
    test al, al
    jne keep
    movzx eax, ah
    lea eax, [eax + eax * 2]
    cmp byte ptr [eax + {prop}], 0
    jne keep
useless:
    stc
    ret
keep:
    mov ecx, [{count}]
    cmp ecx, {places}
    jae full
    lea edi, [ecx + ecx * 4]
    lea edi, [edi * 2 + {list}]
    clc
    ret
full:
    mov edi, {list}
look:
    mov ax, [edi + 8]
    cmp ax, [{lock}]
    je next
    movzx ebx, ax
    imul ebx, ebx, 37
    mov al, [ebx + {unit} + 1]
    dec al
    cmp al, 3
    jae drop
next:
    add edi, 10
    cmp edi, {end}
    jb look
    mov edi, {list}
    mov ax, [edi + 8]
    cmp ax, [{lock}]
    jne drop
    add edi, 10
drop:
    mov ebp, esi
    lea esi, [edi + 10]
    mov ecx, {end}
    sub ecx, esi
    cld
    rep movsb
    mov esi, ebp
    mov dword ptr [{count}], {places} - 1
    clc
    ret
'''


def asm(src, at, e):
    from keystone import Ks, KS_ARCH_X86, KS_MODE_32
    v = {k: hex(x) for k, x in e.items() if isinstance(x, int)}
    return bytes(Ks(KS_ARCH_X86, KS_MODE_32).asm(src.format(places=PLACES, end=hex(e['list'] + 10 * PLACES), **v), at)[0])


def build(exe):
    """[(address, our code)]: the room first, then the routine that calls it"""
    e = EXES[exe]
    new, room = asm(NOTE, e['at'], e), asm(ROOM, e['room'], e)
    assert len(new) <= SIZE and len(room) <= ROOM_SIZE, (len(new), len(room))
    return [(e['room'], room), (e['at'], new)]


def cs():
    ps = [build(i) for i in range(2)]
    two = lambda f: '{ ' + ', '.join('new[] { %s }' % ', '.join(f(i, k) for k in (0, 1)) for i in (0, 1)) + ' }'
    return '\n'.join([
        '// Generated by tools/brackets_fix.py (python brackets_fix.py cs > ../src/TNPlusBrackets.cs): do not edit.',
        "// The squad's brackets that vanished in front of many buildings and trees: English then French exe, for each the routine",
        "// of the game nothing calls that holds the rest of our code, then the one that notes a unit. Ours only, no game code in",
        '// it: both are known by their length and SHA-256.',
        'static class BracketsFix', '{',
        '    public static readonly int[] SeenSize = { 0x%X, 0x%X };' % (ROOM_SIZE, SIZE),
        '    public static readonly uint[][] At = %s;' % two(lambda i, k: '0x%XU' % ps[i][k][0]),
        '    public static readonly string[][] SeenSum = {'] + ['        new[] { "%s",\n                "%s" }%s' % (EXES[i]['sha'][1], EXES[i]['sha'][0], ',' if i == 0 else ' };') for i in (0, 1)] + [
        '    public static readonly string[][] New = {'] + ['        new[] { "%s",\n                "%s" }%s' % (ps[i][0][1].hex().upper(), ps[i][1][1].hex().upper(), ',' if i == 0 else ' };') for i in (0, 1)] + [
        '}', ''])


# ---- in unicorn
def model(recs, kinds, props, lock, width):
    """what must be in the list after these (box, unit), written from the words above"""
    out = []
    for box, u in recs:
        x0, y0, x1, y1 = box
        if y1 < y0 or x1 < x0 or x1 < 0 or x0 > width:
            continue
        c, t = kinds[u]
        if u != lock and (c > 5 or c == 0 and not props[t]):
            continue
        if len(out) == PLACES:
            k = next((k for k, (_, v) in enumerate(out) if v != lock and kinds[v][0] not in (1, 2, 3)), int(out[0][1] == lock))
            del out[k]
        out.append((box, u))
    return out


class Machine:
    def __init__(self, exe, code):
        import unicorn as U
        import unicorn.x86_const as X
        self.e, self.X, e = EXES[exe], X, EXES[exe]
        self.uc = u = U.Uc(U.UC_ARCH_X86, U.UC_MODE_32)
        u.mem_map(0x200000, 0x300000)
        for a, b in code:
            u.mem_write(a, b)
        self.wrote, self.count = [], 0
        u.hook_add(U.UC_HOOK_MEM_WRITE, lambda m, k, a, n, v, d: self.wrote.append((a, n)))
        u.hook_add(U.UC_HOOK_CODE, self.step)
        u.mem_write(e['view'], struct.pack('<I', 0x480000)); u.mem_write(0x480008, struct.pack('<h', 297))

    def step(self, *a):
        self.count += 1

    def add(self, box, unit):
        """one unit noted; the registers its caller goes on with are kept, and so is what is not the list, its count or the stack"""
        u, X, e, sp = self.uc, self.X, self.e, 0x4F0000
        u.mem_write(0x4A0000, struct.pack('<4h', *box)); u.mem_write(sp, struct.pack('<I', 0x4B0000))
        kept = {X.UC_X86_REG_EBX: 0x11, X.UC_X86_REG_ECX: 0x22, X.UC_X86_REG_ESI: 0x33, X.UC_X86_REG_EDI: 0x44, X.UC_X86_REG_EBP: 0x55}
        for r, v in kept.items():
            u.reg_write(r, v)
        u.reg_write(X.UC_X86_REG_EAX, 0x4A0000); u.reg_write(X.UC_X86_REG_EDX, unit); u.reg_write(X.UC_X86_REG_ESP, sp)
        self.wrote.clear()
        u.emu_start(e['at'], 0x4B0000, count=20000)
        assert u.reg_read(X.UC_X86_REG_EIP) == 0x4B0000 and u.reg_read(X.UC_X86_REG_ESP) == sp + 4, 'it comes back'
        assert all(u.reg_read(r) == v for r, v in kept.items()), 'registers kept'
        for a, n in self.wrote:
            assert e['list'] <= a and a + n <= e['list'] + 10 * PLACES or (a, n) == (e['count'], 4) or sp - 0x80 <= a < sp, 'written outside: %X' % a

    def run(self, recs, kinds, props, lock):
        u, e = self.uc, self.e
        u.mem_write(e['count'], b'\0\0\0\0'); u.mem_write(e['list'], b'\xEE' * (10 * PLACES)); u.mem_write(e['list'] + 10 * PLACES, b'\x5A' * 10)
        for i, (c, t) in enumerate(kinds):
            u.mem_write(e['unit'] + 37 * i, struct.pack('<3B', 1, c, t))
        for t, p in enumerate(props):
            u.mem_write(e['prop'] + 3 * t, struct.pack('<BH', p, 500))
        u.mem_write(e['lock'], struct.pack('<H', lock))
        self.count = 0
        for box, i in recs:
            self.add(box, i)
        n = struct.unpack('<I', u.mem_read(e['count'], 4))[0]
        assert n <= PLACES and bytes(u.mem_read(e['list'] + 10 * PLACES, 10)) == b'\x5A' * 10, 'the lock\'s text, just after the list, is not touched'
        l = [struct.unpack('<5h', u.mem_read(e['list'] + 10 * k, 10)) for k in range(n)]
        assert bytes(u.mem_read(e['list'] + 10 * n, 10 * (PLACES - n))).count(0xEE) == 10 * (PLACES - n), 'nothing after the last'
        return [(r[:4], r[4]) for r in l]


def test(images=()):
    props = [1 if 26 <= t < 60 and t != 52 else 0 for t in range(60)]
    box = lambda k: (k % 250, 40 + k % 30, k % 250 + 1 + k % 40, 80 + k % 30)
    for exe in range(2):
        rnd = random.Random(7); m = Machine(exe, build(exe)); own = None
        if images:
            e, g = EXES[exe], open(images[exe], 'rb').read()
            own = Machine(exe, [(e['at'], g[e['at']:e['at'] + SIZE])])
            # our addresses are those the game's own routines have: here, the drawing's and the click's
            for k, o, d in (('count', 9, 0), ('view', 0x32, 0), ('list', 0x4C, 0), ('lock', 0xD0, 0), ('unit', -0x116, 1), ('prop', -0xF4, 0)):
                assert struct.unpack_from('<I', g, e['at'] + o)[0] == e[k] + d, (e['lang'], k)
        # n units far to near, the squad (1 to 4, soldiers) the nearest of all, a building locked far away: unit 5, the first
        for n in (0, 1, 63, 64, 65, 200, 1200):
            for crowd in ('trees', 'buildings', 'both', 'soldiers'):
                N = 300; kinds = [(0, 0)] + [(1, 15)] * 4 + [(4, 14)]
                for i in range(6, N):
                    kinds.append({'trees': (0, i % 8), 'buildings': (4, 13 + i % 9), 'both': ((0, i % 8), (4, i % 22), (0, 33), (6, 29))[i % 4], 'soldiers': (1 + i % 3, i % 5)}[crowd])
                order = ([5] + [6 + i % (N - 6) for i in range(max(0, n - 5))] + [4, 3, 2, 1])[-n:] if n else []
                if n >= 5: order[0] = 5
                recs = [(box(k), i) for k, i in enumerate(order)]
                got = m.run(recs, kinds, props, 5); steps = m.count
                assert got == model(recs, kinds, props, 5, 297), (n, crowd)
                units = [i for _, i in got]
                if n >= 5: assert units[0] == 5 and units[-4:] == [4, 3, 2, 1], 'the lock and the whole squad'
                line = '%-7s %4d units, %-9s: %2d noted, the squad %s, %4.0f instructions a unit' % (EXES[exe]['lang'], n, crowd, len(got), 'yes' if {1, 2, 3, 4} <= set(units) else '-', steps / max(1, n))
                if own:
                    was = [i for _, i in own.run(recs, kinds, props, 5)]
                    line += '; the game: %2d, the squad %s, %3.0f' % (len(was), 'yes' if {1, 2, 3, 4} <= set(was) else 'NO' if n >= 5 else '-', own.count / max(1, n))
                    if n <= PLACES:                     # not full: ours is the game's list without what nothing reads, in the same order
                        assert units == [i for i in was if i == 5 or kinds[i][0] in (1, 2, 3, 4, 5) or kinds[i][0] == 0 and props[kinds[i][1]]], 'the same units'
                print(line)
        for k in range(300):                               # anything: boxes out of the view, wrong way round, any class, any lock
            N = 299; kinds = [(rnd.choice((0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 255)), rnd.randrange(60)) for _ in range(N)]
            recs = [(tuple(rnd.choice((-32768, -5, 0, 5, 296, 297, 298, 32767, rnd.randrange(-60, 400))) for _ in range(4)), rnd.randrange(1, N)) for _ in range(rnd.randrange(0, 220))]
            lock = rnd.choice((0, rnd.randrange(1, N)))
            assert m.run(recs, kinds, props, lock) == model(recs, kinds, props, lock, 297)
    print('all right')


if __name__ == '__main__':
    what = sys.argv[1] if len(sys.argv) > 1 else ''
    if what == 'cs':
        sys.stdout.write(cs())
    elif what == 'test':
        test(sys.argv[2:4])
    elif what == 'sum' and len(sys.argv) > 3:
        for e, f in zip(EXES, sys.argv[2:4]):
            g = open(f, 'rb').read()
            for a, n in ((e['at'], SIZE), (e['room'], ROOM_SIZE)):
                print(e['lang'], hex(a), n, hashlib.sha256(g[a:a + n]).hexdigest())
    else:
        for i in range(2):
            for a, b in build(i):
                print('%s 0x%X  %d bytes  %s' % (EXES[i]['lang'], a, len(b), b.hex()))
