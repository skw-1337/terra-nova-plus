# Trees, soldiers and sprites with see-through points: the two loops that draw them, a few points at a time.
# The game draws such pictures with two routines of its 3D library, both through a table of colours: the scaler (EN
# 0x32E8CD: a picture that only grows or shrinks, trees above all) and the textured polygon's filler (EN 0x3316A0). Both
# test every point and jump, two or three translated blocks of DOSBox a point.
#  - scaler: four points in one block, nothing tested but "all four see-through". The colours are written over what is
#    there with a mask, four at once; the end of a line is the same block with a mask that hides what is past it
#    (it writes back up to three points past the line, unchanged).
#  - filler: two points in one block and one test for both; the step to the texture's next row is a mask, not a jump.
# Same sums in the same order, so the same points and the same colours. The numbers of a line or of a picture are written
# into the code as the game's own loops do, always in places DOSBox then reads from memory.
# CODE goes at the main menu, with the HD, in a routine of the game nothing calls (tools/free_rooms.py: part of the C
# library's reading of formatted text), known by its SHA-256. The two jumps to it are laid by the game (speed_fix.py, group
# 'sprites') at its first 3D picture: the old loops may have run before. That group looks for the code first.
# Every other kind of picture (one colour, no see-through points) keeps the game's loops. FR: +0x280.
#   python sprite_fast.py EN_IMAGE FR_IMAGE      checks against memory pictures (RAM 0x1AB000-0x470000 at the main menu)
#   python sprite_fast.py EN_IMAGE FR_IMAGE test    old and new loops in an emulator (unicorn) on made-up pictures: same memory after
import hashlib, random, struct, sys
from keystone import Ks, KS_ARCH_X86, KS_MODE_32

ks = Ks(KS_ARCH_X86, KS_MODE_32)
asm = lambda src, at: bytes(ks.asm(src, at)[0])
FR = 0x280
ROOM, ROOM_END = 0x318AB0, 0x318F00            # EN
SCALER, FILLER = 0x32E98A, 0x3316E2            # where the jumps go, 5 bytes each (the filler's sixth stays, never run)
SLOT = 0x44556600
# what the two old routines and the room must be, SHA-256 (address, length, EN, FR)
SEEN = ((0x32e872, 673,
         '67e6f65586b45503973e8939b96c9a81a24f635fa8f6d393e3083a97b700bfa6',
         'dd6c4b1a434c42ca6c7124860a83457988578666032f0be68b7bc1123ad8383b'),
        (0x3316a0, 449,
         '305abf7e9a314d8f8e709126a5f18382111e204686301083c650a8c3d8326204',
         '61e5457705d67ad24cc1f16ea8e29e3de96d18d14d09dac186a328b7c2cff7a9'),
        (0x318ab0, 912,
         'f1484659c7a7215e18fdc8d649dd52b13899daf464dbcc5e71ee3b61f3ea5590',
         'c34ade5c50c66e525e2baec9155f72539d8082d161c664d93a03fdc63f39ec03'))
ROOM_LEN = SEEN[2][1]


class Slots:
    """numbers written into the code: s(name) stands for one in the source, w(name, register) writes them all"""
    def __init__(s, guess): s.pos = {}; s.v = {}; s.guess = guess

    def s(s, k): v = SLOT + len(s.v) + 1; s.v[v] = k; return '%#x' % v

    def w(s, k, r): return '\n'.join('mov dword ptr [%#x], %s' % (p, r) for p in s.pos.get(k, [0x7000000] * s.guess.get(k, 1)))

    def first(s, k): return '%#x' % s.pos.get(k, [0x7000000])[0]


def fix(body, at, guess):
    """assembled again until the places of the numbers stay the same -> (code, {name: addresses})"""
    S = Slots(guess)
    for _ in range(8):
        S.v = {}; code = asm(body(S), at); pos = {}
        for v, k in sorted(S.v.items()):
            b = struct.pack('<I', v); assert code.count(b) == 1, k; pos.setdefault(k, []).append(at + code.index(b))
        if pos == S.pos: return code, pos
        S.pos = pos
    raise SystemExit('the places never settle')


def scaler(d):
    A = lambda a: '%#x' % (a + d)

    def f(S):
        px = lambda r: f"mov {r}, byte ptr [edi]\nadd esi, {S.s('FS')}\nadc edi, {S.s('ST')}\n"
        cl = lambda r: f"movzx eax, {r}\nmov {r}, byte ptr [eax + {S.s('CL')}]\n"
        return f"""
        mov eax, esi
        mov edx, dword ptr [esi + 0x70]
        cmp dword ptr [{A(0x32e9a3)}], 0x119
        jne {A(0x32e98f)}
        {S.w('ST','ecx')}
        {S.w('FS','ebp')}
        {S.w('CL','edx')}
        mov ecx, dword ptr [{A(0x32e9ac)}]
        mov eax, dword ptr [{A(0x32e9b8)}]
        lea eax, [eax + ecx - 4]
        {S.w('ADV','eax')}
        shl ecx, 3
        mov eax, 1
        shl eax, cl
        sub eax, 1
        {S.w('RM','eax')}
        movzx eax, word ptr [{A(0x32e998)}]
        shl eax, 2
        {S.w('Q4','eax')}
    line:
        mov eax, dword ptr [esp + 0x1c]
        mov esi, dword ptr [{A(0x32e998)}]
        mov edi, dword ptr [eax + 8]
        and esi, 0xffff0000
        lea eax, [ebx + {S.s('Q4')}]
        {S.w('END','eax')}
        cmp ebx, eax
        je tail
    four:
        {px('dl')}{px('dh')}{px('cl')}{px('ch')}
        mov eax, ecx
        shl eax, 0x10
        mov ax, dx
        and eax, {S.s('TM')}
        je next
        mov ebp, eax
        and ebp, 0x7f7f7f7f
        add ebp, 0x7f7f7f7f
        or ebp, eax
        shr ebp, 7
        and ebp, 0x01010101
        imul ebp, ebp, 0xff
        {cl('dl')}{cl('dh')}{cl('cl')}{cl('ch')}
        mov eax, ecx
        shl eax, 0x10
        mov ax, dx
        and eax, ebp
        xor ebp, 0xffffffff
        and ebp, dword ptr [ebx]
        or eax, ebp
        mov dword ptr [ebx], eax
    next:
        add ebx, 4
        cmp ebx, {S.s('END')}
        jb four
        je tail
        sub ebx, 4
        mov eax, 0xffffffff
        {S.w('TM','eax')}
        jmp eol
    tail:
        mov eax, {S.s('RM')}
        test eax, eax
        je eol
        {S.w('TM','eax')}
        jmp four
    eol:
        add ebx, {S.s('ADV')}
        mov eax, dword ptr [esp + 0x1c]
        mov edx, dword ptr [{A(0x32e9c5)}]
        mov ecx, dword ptr [{A(0x32e9d4)}]
        add dword ptr [eax + 0x4c], edx
        sbb edx, edx
        and edx, dword ptr [{A(0x32e9ce)}]
        add edx, ecx
        add dword ptr [eax + 8], edx
        sub dword ptr [eax], 1
        jne line
        jmp {A(0x32e9df)}
        """
    return f

def filler(d):
    A = lambda a: '%#x' % (a + d)

    def f(S):
        px = lambda r: f"""
        mov {r}, byte ptr [eax + {S.s('TEX')}]
        add ecx, {S.s('DU')}
        adc eax, {S.s('STEP')}
        add esi, ebp
        sbb edi, edi
        and edi, {S.s('W')}
        lea eax, [eax + edi]"""
        return f"""
        imul ecx
        mov ecx, eax
        add edx, esi
        cmp byte ptr [{A(0x3317ab)}], 0x93
        jne {A(0x3316e8)}
        cmp byte ptr [{A(0x331760)}], 1
        jne {A(0x3316e8)}
        {S.w('STEP','edx')} 
        mov esi, dword ptr [{A(0x3317a6)}]
        cmp esi, dword ptr [{S.first('CLUT')}]
        je sameclut
        {S.w('CLUT','esi')}
    sameclut:
        mov esi, dword ptr [{A(0x331754)}]
        cmp esi, dword ptr [{S.first('TEX')}]
        je sametex
        {S.w('TEX','esi')}
    sametex:
        mov esi, dword ptr [{A(0x3316f8)}]
        cmp esi, dword ptr [{S.first('W')}]
        je samew
        {S.w('W','esi')}
    samew:
        neg ebx
        mov esi, dword ptr [edi + 0x28]
        mov eax, dword ptr [edi + 0x24]
        ror esi, 0x10
        ror eax, 0x10
        movzx edx, si
        shl edx, 2
        add edx, dword ptr [{A(0x33171f)}]
        mov edx, dword ptr [edx]
        xor cl, cl
        {S.w('DU','ecx')}
        mov ecx, eax
        and eax, 0xffff
        add eax, edx
        and esi, 0xffff0000
        and ecx, 0xffff0000
        mov cl, 0xff
        mov edx, dword ptr [{A(0x3317ac)}]
        {S.w('DSTm0','edx')}
        lea edx, [edx - 1]
        {S.w('DSTm1','edx')}
        add ebx, 1
        jns last
    two:
        {px('dl')}
        {px('dh')}
        mov edi, edx
        and edi, 0x7f7f
        add edi, 0x7f7f
        or edi, edx
        and edi, 0x8080
        cmp edi, 0x8080
        jne mixed
        movzx edi, dl
        mov dl, byte ptr [edi + {S.s('CLUT')}]
        movzx edi, dh
        mov dh, byte ptr [edi + {S.s('CLUT')}]
        mov word ptr [ebx + {S.s('DSTm1')}], dx
    next:
        add ebx, 2
        js two
    last:
        jne {A(0x3317f0)}
        mov dl, byte ptr [eax + {S.s('TEX')}]
        test dl, dl
        je {A(0x3317f0)}
        movzx edi, dl
        mov dl, byte ptr [edi + {S.s('CLUT')}]
        mov byte ptr [ebx + {S.s('DSTm1')}], dl
        jmp {A(0x3317f0)}
    mixed:
        test dl, dl
        je m2
        movzx edi, dl
        mov dl, byte ptr [edi + {S.s('CLUT')}]
        mov byte ptr [ebx + {S.s('DSTm1')}], dl
    m2: test dh, dh
        je next
        movzx edi, dh
        mov dl, byte ptr [edi + {S.s('CLUT')}]
        mov byte ptr [ebx + {S.s('DSTm0')}], dl
        jmp next
        """
    return f


def parts(fr):
    """[(address, code)]: the scaler, then the filler"""
    d = FR if fr else 0; at = ROOM + d
    a, pos = fix(scaler(d), at, dict(ST=4, FS=4, CL=4)); a = bytearray(a); i = pos['TM'][0] - at; a[i:i + 4] = b'\xff' * 4      # no point hidden, to begin with
    a += b'\xcc' * (-len(a) % 16)
    b = fix(filler(d), at + len(a), dict(TEX=3, CLUT=5, W=2, STEP=2, DU=2, DSTm1=3))[0]; assert at + len(a) + len(b) <= ROOM_END + d
    return [(at, bytes(a)), (at + len(a), b)]


def patches(fr):
    """for hd720.py, like hills_fast.patches: [(address, b'', new bytes, SHA-256 of the bytes there before)]"""
    (a, x), (b, y) = parts(fr); new = x + y
    return [(a, b'', new.ljust(ROOM_LEN, b'\xcc'), SEEN[2][3 if fr else 2])]


def group(fr, rec):
    """for speed_fix.py: the code is there, then the two jumps"""
    d = FR if fr else 0; P = parts(fr); out = [rec(at, code[:8].hex()) for at, code in P]
    for h, (at, code), old in zip((SCALER, FILLER), P, ('8bc68b5670', 'f7e98bc803')): out.append(rec(h + d, old, '%s' % (b'\xe9' + struct.pack('<i', at - h - d - 5)).hex()))
    return ('sprites', out)


def test(image, fr, n=1500):
    """every loop from the same state with the game's code and with ours: the screen, the record and ebx after it, compared"""
    from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
    from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EBX, UC_X86_REG_ECX, UC_X86_REG_EBP, UC_X86_REG_ESI, UC_X86_REG_ESP
    import speed_fix
    d = FR if fr else 0; img = bytearray(open(image, 'rb').read()); B = 0x1AB000; rnd = random.Random(720 + fr)
    speed_fix.apply(img, [('transparent filler', speed_fix.tf_groups(fr))])
    new = bytearray(img)
    for a, _, x, was in patches(fr): new[a - B:a - B + len(x)] = x
    assert speed_fix.apply(new, [group(fr, speed_fix.rec)]) == [('sprites', 'on')]
    assert speed_fix.apply(bytearray(img), [group(fr, speed_fix.rec)]) == [('sprites', 'bad')]      # without the code: no jump
    SRC, DST, REC, TAB, STACK = 0x1000000, 0x1100000, 0x1200000, 0x1210000, 0x1280000; ms = []
    for x in (img, new):
        m = Uc(UC_ARCH_X86, UC_MODE_32); m.mem_map(B & ~0xFFFF, 0x400000); m.mem_write(B, bytes(x)); m.mem_map(SRC, 0x300000)
        m.mem_write(0x45F71C + (0xB0 if fr else 0), b''.join(struct.pack('<I', 0x10000 // max(1, i)) for i in range(0x400))); ms.append(m)
    recip = struct.unpack('<I', img[0x3316BB + d - B:][:4])[0]
    for m in ms: m.mem_write(recip, b''.join(struct.pack('<I', 0x10000 // max(1, i)) for i in range(0x400)))
    kinds = {}
    for t in range(n):
        see = rnd.choice((0, .05, .5, .95, 1)); src = bytes(0 if rnd.random() < see else rnd.randrange(1, 256) for _ in range(0x4000)); clut = bytes(rnd.randrange(256) for _ in range(256))
        back = bytes(rnd.randrange(256) for _ in range(0x2000)); lines = rnd.randrange(1, 6); w = rnd.choice((rnd.randrange(1, 9), rnd.randrange(1, 200))); rec = bytearray(0x100); regs = {}; code = {}; p = lambda o, v: struct.pack_into('<I', rec, o, v & 0xFFFFFFFF)
        p(0, lines); p(0x70, TAB); at = lambda a, v: code.__setitem__(a + d, struct.pack('<I', v & 0xFFFFFFFF)); dst = DST + 0x100
        if t % 2:       # the scaler, from the place of the jump to its end
            step = rnd.randrange(-0x20000, 0x20000); q, r = divmod(w, 4); p(8, SRC + 0x2000); p(0x4C, rnd.randrange(65536) << 16); at(0x32E9A3, rnd.choice((0x119, 0x119, 0x119, 0x59)))
            at(0x32E998, rnd.randrange(65536) << 16 | q); at(0x32E9AC, r); at(0x32E9B2, (0x14A if code[0x32E9A3 + d][0] == 0x19 else 0x89) - 16 * r); at(0x32E9B8, 0x204 - w); at(0x32E9C5, rnd.randrange(65536) << 16)
            at(0x32E9CE, 0x40); at(0x32E9D4, rnd.choice((0, 0x40, -0x40))); code[0x32E98F + d] = b'\xf6'
            regs = {UC_X86_REG_ESI: REC, UC_X86_REG_EBX: dst, UC_X86_REG_ECX: step >> 16, UC_X86_REG_EBP: (step & 0xFFFF) << 16}; go, end = SCALER, 0x32E9DF; k = 'scaler %x' % code[0x32E9A3 + d][0]
        else:           # the filler, whole
            see_through, table = rnd.choice(((1, 0x93), (1, 0x93), (0, 0x93), (1, 0x8B))); left = 0x300 + rnd.randrange(64)
            for a in (0x331754, 0x331774): at(a, SRC + 0x2000)
            at(0x3317A6, TAB); W = 64; at(0x3316F8, W); at(0x33171F, TAB + 0x400)
            p(0x14, W); p(0x1C, left); at(0x3317AC, DST + left + w); p(0x1C, DST + left)
            for o in (0x24, 0x28, 0x48, 0x4C): p(o, rnd.randrange(0x3FFFFF) & (0xFFFFF if o in (0x24, 0x48) else 0x3FFFFF))
            for a in (0x3317FE, 0x331837, 0x331843, 0x33182C, 0x33184E): at(a, rnd.randrange(-0x8000, 0x8000))
            at(0x331817, 0x200); code[0x331804 + d] = struct.pack('<H', 0x200); code[0x331813 + d] = struct.pack('<H', rnd.randrange(65536)); p(8, rnd.randrange(1 << 32))
            for a in (0x331760, 0x331780): code[a + d] = bytes([see_through])
            code[0x3317AB + d] = bytes([table]); regs = {UC_X86_REG_EAX: REC}; go, end = 0x3316A0, 0x331860; k = 'filler %d %x' % (see_through, table)
        kinds[k] = kinds.get(k, 0) + 1; out = []
        for m in ms:
            m.mem_write(SRC, src); m.mem_write(TAB, clut); m.mem_write(TAB + 0x400, b''.join(struct.pack('<i', 64 * i) for i in range(-0, 128))); m.mem_write(DST, back); m.mem_write(REC, bytes(rec))
            for a, x in code.items(): m.mem_write(a, x)
            m.mem_write(STACK - 0x100, bytes(0x200)); m.mem_write(STACK + 0x1C, struct.pack('<I', REC)); m.mem_write(STACK, struct.pack('<I', end + d)); m.reg_write(UC_X86_REG_ESP, STACK); m.ctl_flush_tb()
            for r_, v in regs.items(): m.reg_write(r_, v & 0xFFFFFFFF)
            m.emu_start(go + d, end + d, count=200000); out.append((bytes(m.mem_read(DST, 0x2000)), bytes(m.mem_read(REC, 0x100)), m.reg_read(UC_X86_REG_EBX) if go == SCALER else 0))
        if out[0] != out[1]:
            print('   DIFFERENT', t, k, 'width', w, 'lines', lines, [i for i in range(0x2000) if out[0][0][i] != out[1][0][i]][:8], out[0][1] == out[1][1], [hex(o[2]) for o in out]); return False
        kinds[k + ' drawn'] = kinds.get(k + ' drawn', 0) + (out[0][0] != back)
    print('   same after', n, 'pictures:', kinds); return True


if __name__ == '__main__':
    ok = True
    for img, fr in ((sys.argv[1], 0), (sys.argv[2], 1)):
        b = open(img, 'rb').read()
        for (a, n, *s), what in zip(SEEN, ('scaler', 'filler', 'room')):
            h = hashlib.sha256(b[a + FR * fr - 0x1AB000:][:n]).hexdigest(); ok &= h == s[fr]
            print('FR' if fr else 'EN', what, '%#x' % (a + FR * fr), n, 'the game\'s' if h == s[fr] else 'OTHER BYTES ' + h)
        print('   code', ['%#x: %d' % (a, len(c)) for a, c in parts(fr)])
        if sys.argv[3:] == ['test']: ok &= test(img, fr)
    sys.exit(not ok)
