# The frame counter of fps_counter.py in unicorn, on made-up pictures, in both games (no game, no image needed):
#   python fps_counter_test.py          every display: HD 640x400, HD 848x480 (interface stretched and centred), 320x400, 320x200
# Each time: outside the digits not a point changes; the digits are the right ones, in the right place; a copy to the screen that
# keeps the number never puts another value under them, not even for one instruction; hidden, the picture is the one without it.
import struct, sys
import numpy as np
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import *
import box_fix, fps_counter as F

STACK, STOP, HEAP = 0xBF0000, 0x210000, 0x800000
P = lambda *x: struct.pack('<%dI' % len(x), *(y & 0xffffffff for y in x))
REGS = (UC_X86_REG_EBX, UC_X86_REG_ESI, UC_X86_REG_EDI, UC_X86_REG_EBP)


def machine():
    mu = Uc(UC_ARCH_X86, UC_MODE_32)
    for a, n in ((0x200000, 0x2A0000), (0x600000, 0x600000), (0xE0000000, 0x400000)): mu.mem_map(a, n)
    return mu


def call(mu, a, **reg):
    mu.mem_write(STACK, P(STOP)); mu.reg_write(UC_X86_REG_ESP, STACK)
    for i, r in enumerate(REGS): mu.reg_write(r, 0x1111 * (i + 1))
    if 'ebp' in reg: mu.reg_write(UC_X86_REG_EBP, reg['ebp'])
    was = [mu.reg_read(r) for r in REGS]
    mu.emu_start(a, STOP)
    assert mu.reg_read(UC_X86_REG_ESP) == STACK + 4 and [mu.reg_read(r) for r in REGS] == was, 'registers'


def digits(n, glyphs, w, step, x_last, rows, shape):
    """the points of the number: True where a digit is. rows: for each row of the digits, the rows of the screen it is on"""
    m = np.zeros(shape, bool)
    for k, c in enumerate(reversed(str(n))):
        g = glyphs[int(c)]
        for i, ys in enumerate(rows):
            for j in range(w):
                if g[i * w + j] == '#':
                    for y in ys: m[y, x_last - k * step + j] = True
    return m


class Watch:
    """a write to the screen under the digits that is not their colour"""
    def __init__(s, mu, at, w): s.w, s.at, s.mask, s.col, s.bad = w, at, None, 0, 0; mu.hook_add(UC_HOOK_MEM_WRITE, s.see, None, at, at + 0x3FFFFF)
    def see(s, mu, acc, a, n, val, u):
        if s.mask is None: return
        for i in range(n):
            y, x = divmod(a - s.at + i, s.w)
            if y < s.mask.shape[0] and s.mask[y, x] and (val >> 8 * i) & 255 != s.col: s.bad += 1


def hd(kind, en, stretch, view, seed):
    rng = np.random.default_rng(seed); g = box_fix.generator(kind, en); m, V = g.M, g.V
    OW, OH = (848, 480) if kind == '848' else (640, 400); fx, fy, fw, fh = view
    ow = OW if kind == '848' else fw * 2; side = (ow - fw * 2) // 2; mu = machine()
    SB, HB, LFB, CANVAS = 0x600000, 0x680000, 0xE0000000, 0x49FF00
    mu.mem_write(g.DATA, bytes(g.DATA_INIT)); mu.mem_write(g.CODE, g.code); mu.mem_write(m(0x26282C), b'\xc3')
    mu.mem_write(m(0x35F54C), P(0x200000)); mu.mem_write(0x200100, P(HEAP)); mu.mem_write(0x200000, bytes.fromhex('8b0d0001200001c8a30001200089c8c3'))
    mu.mem_write(m(0x35F978), P(19)); mu.mem_write(m(0x44B258), P(CANVAS)); mu.mem_write(CANVAS, P(SB)); mu.mem_write(m(0x4470C0), P(0x10))
    var = dict(SBUF=SB, LFB=LFB, HBUF=HB, VALID=1, FX0=fx, FY0=fy, FW=fw, FH=fh, FWW=ow, FSIDE=side, SIDE=side, SIDEOK=int(side == (OW - 640) // 2 + fx * 2), HSTR=int(stretch))
    for k, x in var.items(): mu.mem_write(V[k], P(x))
    shown = lambda: np.frombuffer(mu.mem_read(LFB, OW * OH), np.uint8).reshape(OH, OW).copy()
    def picture(n):
        y, x = np.mgrid[0:fh, 0:ow]; d = ((np.sin(x / 9.0 + n) + np.sin(y / 7.0 - n)) * 9 + 60 + rng.integers(0, 3, (fh, ow))).astype(np.uint8)
        s = np.full((400, 640), 7, np.uint8); s[:, :320] = 100 + (np.arange(320) // 5 + np.arange(400)[:, None] // 9) % 30
        s[fy:fy + fh, fx:fx + fw] = d[:, side + np.arange(fw) * 2]; s[fy + fh // 2, fx + fw // 2 - 6:fx + fw // 2 + 6] = 200
        mu.mem_write(HB, d.tobytes()); mu.mem_write(SB, s.tobytes())
    def number(n, col): mu.mem_write(V['FPSCOL'], bytes([col])); mu.mem_write(V['FPSV'], P(n))
    # where a row of the game goes: 848x480 shows rows 0, 5, 10... twice
    ys = [[y] for y in range(F.ROW, F.ROW + F.ROWS)] if kind == '640' else [[y + (y + 4) // 5] + ([y + (y + 4) // 5 + 1] if y % 5 == 0 else []) for y in range(F.ROW, F.ROW + F.ROWS)]
    last = OW - 9 if kind == '848' and stretch else OW - (104 if kind == '848' else 0) - 8
    mask = lambda n: digits(n, F.TALL, 4, 5, last, ys, (OH, OW)) if n else np.zeros((OH, OW), bool)
    w = Watch(mu, LFB, OW); flush = lambda: call(mu, g.LBL['flush']); steps = 0
    # the same turns twice: without a number (the picture as it was), then with one
    turns = [(1, 0, 0), (1, 60, 211), (1, 60, 211), (2, 60, 211), (2, 61, 211), (3, 7, 211), (3, 7, 212), (4, 998, 212), (4, 0, 212), (4, 0, 212), (5, 134, 9), (5, 25, 9), (5, 0, 9), (6, 0, 9)]
    seen = {}
    for with_it in (False, True):
        rng = np.random.default_rng(seed); before = None
        mu.mem_write(LFB, bytes(OW * OH))
        for k in ('FORCE', 'TRIED'): mu.mem_write(V[k], P(1 if k == 'FORCE' else 0))
        for i, (pic, n, col) in enumerate(turns):
            if not with_it: n = 0
            if i == 0 or turns[i - 1][0] != pic: picture(pic)
            number(n, col); same = before == (n, col); w.mask, w.col = (mask(n), col) if same and n else (None, 0)
            flush(); a = shown(); before = n, col
            if not with_it: seen[i] = a; continue
            want = seen[i].copy(); want[mask(n)] = col
            assert (a == want).all(), (kind, en, stretch, view, i, 'points', np.argwhere(a != want)[:5]); steps += 1
    assert w.bad == 0, 'the digits went away while the picture was copied'
    return '%s %s %s view %dx%d at %d,%d: %d pictures' % ('en' if en else 'fr', kind, 'stretched' if stretch else 'centred', fw, fh, fx, fy, steps)


def low(fr, height, pitch, seed):
    """the two calls of the game through our routine; what it calls in the game is played by us, with the game's own order of things"""
    rng = np.random.default_rng(seed); mu = machine(); en = F.english(); h = lambda a: a if fr else en.get(a, a - 0xB0)
    for a, b in F.low(fr): mu.mem_write(a, b)
    room, view_at, copy_at = [a for a, b in F.low(fr)]; WORK, LFB = 0x600000, 0xE0000000
    mu.mem_write(view_at + 11, b'\xc3'); mu.mem_write(copy_at + 5, b'\xc3')
    names = {0x26282C: 'game', 0x2E5EF0: 'list', 0x2E62B4: 'rect', 0x2EAD10: 'canvas', 0x2AD1CC: 'late'}
    for a in names: mu.mem_write(h(a), b'\xc3')
    mu.mem_write(h(0x447028), P(WORK)); mu.mem_write(h(0x447034), struct.pack('<H', pitch)); mu.mem_write(h(0x44706C), struct.pack('<2H', 320, height)); mu.mem_write(h(0x44B250), P(0x1234))
    log = []; place = [None]; copied = [None]                     # what the game copies by itself: a rectangle, or None
    def rect(l, t, r, b):
        for y in range(t, b): mu.mem_write(LFB + y * 320 + l, bytes(mu.mem_read(WORK + y * pitch + l, r - l))); w.see(mu, 0, LFB + y * 320 + l, r - l, int.from_bytes(mu.mem_read(WORK + y * pitch + l, r - l), 'little'), None)
    def at(uc, a, n, u):
        k = [v for x, v in names.items() if h(x) == a]
        if not k: return
        log.append(k[0]); eax = uc.reg_read(UC_X86_REG_EAX)
        if k[0] == 'list': place[0] = struct.unpack('<4H', uc.mem_read(eax, 8)); assert place[0] == ((304, 3, 320, 10) if height == 400 else (304, 2, 320, 7))
        if k[0] == 'rect': rect(*place[0])
        if k[0] == 'canvas': assert eax == 0x1234
        if k[0] == 'game' and copied[0]: rect(*copied[0])
        for r in (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EDX): uc.reg_write(r, 0xDEAD)        # (the game keeps the others)
    for a in names: mu.hook_add(UC_HOOK_CODE, at, None, h(a), h(a))
    w = Watch(mu, LFB, 320)
    shown = lambda: np.frombuffer(mu.mem_read(LFB, 320 * height), np.uint8).reshape(height, 320).copy()
    work = lambda: bytes(mu.mem_read(WORK, pitch * height))
    ys = [[3], [4, 5], [6], [7, 8], [9]] if height == 400 else [[y] for y in range(2, 7)]
    mask = lambda n: digits(n, F.SMALL, 3, 4, 315, ys, (height, 320)) if n else np.zeros((height, 320), bool)
    # the 3D pictures: only those of the main view, the late call as the game has it
    for ebp, late, n in ((h(0x38FBD4), 0, 1), (h(0x38FBD4), 1, 2), (0x41EC74, 1, 2)):
        mu.mem_write(ebp + 0x2C, bytes([late])); log.clear(); call(mu, view_at, ebp=ebp); assert log == ['late'] * late and struct.unpack('<I', mu.mem_read(room + 4, 4))[0] == n
    # (picture, number, colour, turn, what the game copies)
    corner, view, whole = None, (0, 0, 320, height), (0, 0, 320, height)
    turns = [(1, 0, 0, 0, whole), (1, 60, 211, 1, None), (1, 60, 211, 1, None), (1, 60, 211, 0, None), (2, 60, 211, 0, view), (2, 61, 211, 1, (40, 40, 80, 80)),
             (3, 7, 212, 0, view), (3, 7, 212, 0, view), (3, 998, 212, 1, None), (3, 0, 0, 0, None), (3, 0, 0, 0, None), (4, 134, 9, 1, whole), (4, 0, 0, 0, None)]
    was = None; pic = None; base = np.zeros((height, 320), np.uint8); mu.mem_write(LFB, bytes(320 * height))
    for i, (p, n, col, turn, cop) in enumerate(turns):
        if p != pic: pic = p; mu.mem_write(WORK, rng.integers(20, 200, pitch * height, np.uint8).tobytes())
        word = (n | turn << 16 | col << 24) if n else 0; clean = work()
        if cop: l, t, r, b = cop; base[t:b, l:r] = np.frombuffer(clean, np.uint8).reshape(height, pitch)[t:b, l:r]
        # (that corner is copied with the number: what the game had not copied yet comes with it. Every picture here is copied whole first)
        mu.mem_write(room, P(word)); copied[0] = cop; log.clear()
        w.mask, w.col = (mask(n), col) if was and was[:2] == (n, col) and n else (None, 0)
        call(mu, copy_at); assert work() == clean, 'the game\'s picture is given back'
        again = word != (was[2] if was else 0)
        assert log == (['list', 'rect', 'canvas'] if again else []) + ['game'], (i, log)
        want = base.copy(); want[mask(n)] = col; a = shown(); assert (a == want).all(), (fr, height, i, np.argwhere(a != want)[:5]); was = n, col, word
    # a screen we do not know: the game's own copy, nothing else
    mu.mem_write(h(0x44706C), struct.pack('<2H', 640, 480)); mu.mem_write(room, P(60)); log.clear(); clean = work(); call(mu, copy_at); assert log == ['game'] and work() == clean
    assert w.bad == 0, 'the digits went away while the picture was copied'
    return '%s 320x%d, %d bytes a row: %d pictures' % ('fr' if fr else 'en', height, pitch, len(turns))


def main(args=()):
    for en in (True, False):
        for kind, stretch in (('640', False), ('848', True), ('848', False)):
            for view in ((11, 14, 298, 199), (0, 0, 320, 390), (0, 5, 320, 300), (40, 2, 240, 150)): print(hd(kind, en, stretch, view, 5))
        for height in (400, 200):
            for pitch in (320, 640): print(low(not en, height, pitch, 7))
    print('all right'); return 0


if __name__ == '__main__': sys.exit(main())
