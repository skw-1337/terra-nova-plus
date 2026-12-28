# The game's own window left alone while Terra Nova Uplink says nobody looks (UNTIL / UNSEEN in hd_mod.py, 848x480 only):
# the HD code run in unicorn on made-up pictures, next to the same code that never leaves anything out.
#   python unseen_test.py             both games, HUD stretched and centred, cockpit and full view
#   python unseen_test.py window      the same with the cut taken out of the code: it must fail
#   python unseen_test.py turns       the same without the shortest turn (8 ms): it must fail
import struct, sys
import numpy as np
import box_fix

OW, OH = 848, 480
SB, HB, LFB, CANVAS, HEAP, STACK, STOP = 0x600000, 0x680000, 0xe0000000, 0x4a0000 - 0x100, 0x800000, 0xbf0000, 0x210000


class Machine:
    """hd_mod.py's code as TN+ puts it in place, with a made-up game around it: its copy to the screen, its allocator,
    its clock (1/100 ms a look) and the end of a turn of its main loop"""
    def __init__(s, g, view, stretch):
        from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_MEM_READ, UC_HOOK_MEM_WRITE
        s.g, s.view, s.clock, s.writes = g, view, 1000.0, 0
        m, V = g.M, g.V
        fx, fy, fw, fh = view
        s.side = (OW - fw * 2) // 2
        mu = s.mu = Uc(UC_ARCH_X86, UC_MODE_32)
        for a, n in ((0x200000, 0x2a0000), (0x600000, 0x600000), (0xe0000000, 0x400000)): mu.mem_map(a, n)
        mu.mem_write(g.DATA, bytes(g.DATA_INIT)); mu.mem_write(g.CODE, g.code)
        mu.mem_write(m(0x26282c), b'\xc3')
        s.w32(m(0x35f54c), 0x200000); s.w32(0x200100, HEAP)
        mu.mem_write(0x200000, bytes.fromhex('8b0d00012000') + bytes.fromhex('01c8a300012000') + bytes.fromhex('89c8c3'))
        s.at, sig = box_fix.check(m)
        mu.mem_write(s.at, sig + box_fix.WAIT + struct.pack('<I', m(box_fix.CLOCK)) + bytes.fromhex('77f8') + box_fix.END + bytes.fromhex('5a595bc3'))
        s.w32(m(box_fix.MODE), 19); s.w32(m(box_fix.SCREEN), CANVAS); s.w32(CANVAS, SB); s.w32(m(box_fix.TASKS), 0x70faf)
        for n, x in dict(SBUF=SB, LFB=LFB, HBUF=HB, VALID=1, FX0=fx, FY0=fy, FW=fw, FH=fh, FWW=OW, FSIDE=s.side, SIDE=s.side,
                         SIDEOK=int(s.side == 104 + fx * 2), HSTR=int(stretch)).items(): s.w32(V[n], x)
        mu.hook_add(UC_HOOK_MEM_READ, s.tick, None, m(box_fix.CLOCK), m(box_fix.CLOCK) + 3)
        mu.hook_add(UC_HOOK_MEM_WRITE, s.wrote, None, LFB, LFB + OW * OH - 1)

    def w32(s, a, *x): s.mu.mem_write(a, struct.pack('<%dI' % len(x), *(y & 0xffffffff for y in x)))
    def r32(s, a): return struct.unpack('<I', s.mu.mem_read(a, 4))[0]
    def var(s, n): return s.r32(s.g.V[n])
    still = False                                                              # the clock does not move when it is read
    def tick(s, uc, acc, addr, size, val, user):
        if not s.still: s.clock += .01; s.set_clock(s.clock)
    def wrote(s, uc, acc, addr, size, val, user): s.writes += 1
    def set_clock(s, c): s.clock = c; s.w32(s.g.M(box_fix.CLOCK), int(c))
    def shown(s): return np.frombuffer(s.mu.mem_read(LFB, OW * OH), np.uint8).reshape(OH, OW).copy()

    def run(s, a, esi=0):
        from unicorn.x86_const import UC_X86_REG_EBP, UC_X86_REG_ESI, UC_X86_REG_ESP
        s.w32(STACK, STOP); s.mu.reg_write(UC_X86_REG_ESP, STACK); s.mu.reg_write(UC_X86_REG_ESI, esi); s.mu.reg_write(UC_X86_REG_EBP, 0x1234567)
        s.mu.emu_start(a, STOP)
        assert s.mu.reg_read(UC_X86_REG_ESP) == STACK + 4 and s.mu.reg_read(UC_X86_REG_EBP) == 0x1234567 and s.mu.reg_read(UC_X86_REG_ESI) == esi

    def picture(s, hd, sb, ms=20):
        """one picture of the game: its 3D, its screen, its copy to the screen (ours)"""
        s.set_clock(s.clock + ms); s.mu.mem_write(HB, hd.tobytes()); s.mu.mem_write(SB, sb.tobytes()); s.writes = 0
        s.run(s.g.LBL['flush'])

    def turn(s):
        """the end of a turn of the main loop, its registers on the stack; says how long it waited"""
        from unicorn.x86_const import UC_X86_REG_EBP, UC_X86_REG_EFLAGS, UC_X86_REG_ESI, UC_X86_REG_ESP
        s.set_clock(s.clock); t = s.clock
        s.w32(STACK, 0, 0xed1, 0xe51, 0xed8, 0xec8, 0xeb8, STOP)
        s.mu.reg_write(UC_X86_REG_ESP, STACK); s.mu.reg_write(UC_X86_REG_ESI, int(t)); s.mu.reg_write(UC_X86_REG_EBP, 0x1234567)
        s.mu.reg_write(UC_X86_REG_EFLAGS, 0x202)
        box_fix.run_on(s.mu, s.at, STOP, lambda: s.set_clock((int(s.clock) // box_fix.TICK + 1) * box_fix.TICK + .001))
        assert s.mu.reg_read(UC_X86_REG_ESP) == STACK + 28
        return s.clock - t

    def end_of_turn(s, tick, irq):
        """the same for a game that is not held (its loop goes round at once), the clock moving by tick at each sleep; says
        how many times it slept. The clock is looked at without moving it here."""
        from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EBP, UC_X86_REG_EBX, UC_X86_REG_ECX, UC_X86_REG_EDI, UC_X86_REG_EDX, UC_X86_REG_EFLAGS, UC_X86_REG_ESI, UC_X86_REG_ESP
        s.w32(STACK, 0, 0xed1, 0xe51, 0xed8, 0xec8, 0xeb8, STOP); keep = s.tick; s.still = True
        for r, x in ((UC_X86_REG_ESP, STACK), (UC_X86_REG_ESI, int(s.clock)), (UC_X86_REG_EBP, 0x1234567), (UC_X86_REG_EFLAGS, 0x202 if irq else 2)): s.mu.reg_write(r, x)
        try: n = box_fix.run_on(s.mu, s.at, STOP, lambda: s.set_clock(int(s.clock) + tick))
        finally: s.still = False
        assert [s.mu.reg_read(r) for r in (UC_X86_REG_ESP, UC_X86_REG_EBP, UC_X86_REG_EDI, UC_X86_REG_ESI, UC_X86_REG_EDX, UC_X86_REG_ECX, UC_X86_REG_EBX)] == [STACK + 28, 0x1234567, 0xed1, 0xe51, 0xed8, 0xec8, 0xeb8]
        return n


def made_up(view, n, rng):
    """the game's 3D picture number n (848 columns) and its own screen: a HUD, the 3D reduced, a sight, a line of text"""
    fx, fy, fw, fh = view; side = (OW - fw * 2) // 2
    y, x = np.mgrid[0:fh, 0:OW]
    hd = (np.sin(x / 9.0 + n) + np.sin(y / 7.0 - n) + np.sin((x + y) / 23.0)) * 3 + 40
    hd = (hd + rng.integers(0, 3, hd.shape)).astype(np.uint8)
    sb = np.full((400, 640), 7, np.uint8); sb[:, :320] = 60 + (np.arange(320) // 5 + np.arange(400)[:, None] // 9) % 30
    sb[fy:fy + fh, fx:fx + fw] = hd[:, side + np.arange(fw) * 2]
    sb[fy + fh // 2, fx + fw // 2 - 6:fx + fw // 2 + 6] = 200
    sb[fy + 8 + n:fy + 14 + n, fx + 20:fx + 20 + 9 * n] = 210                  # (moves with n: the HUD of picture n)
    return hd, sb


OUT = dict(window=('jae fl_bufs\n', 'jmp fl_bufs\n'), turns=('    call turn_floor\n', ''))


def one(en, stretch, view, seed, without):
    if without:                                                                # the cut taken out, everything else the same
        import types
        g = box_fix.generator('848', en); src = g.ASM.replace(*OUT[without], 1); assert src != g.ASM
        from keystone import Ks, KS_ARCH_X86, KS_MODE_32
        c = bytes(Ks(KS_ARCH_X86, KS_MODE_32).asm(src, g.CODE)[0]); g.code = c + g.code[len(c):]
    else: g = box_fix.generator('848', en)
    V = g.V; what = '%s %s view %dx%d' % ('en' if en else 'fr', 'stretched' if stretch else 'centred', view[2], view[3])
    a, b = Machine(g, view, stretch), Machine(g, view, stretch)                # a: always looked at. b: not always
    look = lambda on, ahead=1000: b.w32(V['UNTIL'], int(b.clock) + ahead) if on else b.w32(V['UNTIL'], 0)
    both = lambda pic: (a.picture(*pic), b.picture(*pic))
    P = [made_up(view, n, np.random.default_rng(seed * 100 + n)) for n in range(12)]
    same = lambda: (a.shown() == b.shown()).all() and a.var('COPIES') == b.var('COPIES')
    both(P[0]); assert same() and a.shown().any(), what
    look(True); both(P[1]); assert same() and b.writes > 1000, (what, 'UNSEEN is 0: nothing may be left out')
    b.w32(V['UNSEEN'], g.WIN)
    look(False); both(P[2]); assert same() and b.writes > 1000, (what, 'no date: looked at')
    n = 0
    for k in (3, 4, 5):
        look(True); had = b.shown(); both(P[k])
        assert b.writes == 0 and (b.shown() == had).all(), (what, 'nobody looks: %d writes in the window' % b.writes)
        assert a.var('COPIES') == b.var('COPIES'), (what, 'the pictures must still be counted')
        assert bytes(b.mu.mem_read(SB, 640 * 400)) == P[k][1].tobytes() and bytes(b.mu.mem_read(HB, OW * view[3])) == P[k][0].tobytes(), what
        n += int((a.shown() != had).sum())
    look(False); both(P[6]); assert same(), (what, 'looked at again: the whole picture, at once', int((a.shown() != b.shown()).sum()))
    both(P[7]); assert same(), (what, 'and the next one')
    # Uplink stops: nothing written any more, the window comes back after the date by itself
    look(True); both(P[8]); assert b.writes == 0, what
    b.set_clock(b.clock + 990); a.set_clock(a.clock + 990); both(P[9]); assert same(), (what, 'Uplink stopped')
    # the game's clock starts again from nothing (a new mission): the date is no longer one
    look(True); both(P[10]); assert b.writes == 0, what
    b.set_clock(50); both(P[11]); assert same(), (what, 'the clock went back')
    # another view meanwhile (cockpit <-> full view): the whole screen again too
    look(True); both(P[3])
    for q in (a, b): q.w32(V['FH'], view[3] - 40); q.w32(V['VALID'], 0)
    look(False); both(P[4]); assert same(), (what, 'the view changed while nobody looked')
    for q in (a, b): q.w32(V['FH'], view[3]); q.w32(V['VALID'], 1)
    both(P[5]); assert same(), what
    # a question box and "Paused" opened while nobody looks: shown whole
    look(True, 1900); both(P[6]); assert b.writes == 0, what
    m = g.M; box = P[6][1].copy(); box[130:262, 70:250] = np.random.default_rng(seed).choice(np.array([36, 40, 43, 90], np.uint8), (132, 180))
    for paused, answered, tasks, at in ((0, 0, 0x180, box_fix.BOX), (1, 1, 0x701a3, box_fix.PAUSE)):
        for q in (a, b):
            q.mu.mem_write(SB, box.tobytes()); q.mu.mem_write(m(at), struct.pack('<4H', 70, 130, 250, 262))
            q.w32(m(box_fix.TASKS), tasks); q.w32(m(box_fix.PAUSED), paused); q.mu.mem_write(m(box_fix.ANSWERED), bytes([answered])); q.mu.mem_write(m(box_fix.HELD), b'\1')
            assert 49 <= q.turn() <= 50 + box_fix.TICK, what
        assert (a.shown() == b.shown()).all() and (b.shown() == 90).sum() > 1000, (what, 'box %x' % at, int((a.shown() != b.shown()).sum()))
        for q in (a, b): q.w32(m(box_fix.TASKS), 0x70faf); q.w32(m(box_fix.PAUSED), 0); q.mu.mem_write(m(box_fix.ANSWERED), b'\1'); q.mu.mem_write(m(box_fix.HELD), b'\0')
        look(True); had = b.shown(); both(P[7]); assert b.writes == 0 and (b.shown() == had).all(), what
    # a turn of the game while nobody looks: 8 ms of its clock at least, asleep; its own pace in every other case
    def took(ms, tick=box_fix.TICK, irq=True):
        """a turn that has lasted ms so far: its sleeps, and what the clock says of it once it ends"""
        b.w32(m(box_fix.LAST), int(b.clock) - ms)
        return b.end_of_turn(tick, irq), int(b.clock) - b.r32(m(box_fix.LAST))
    b.set_clock(5000)
    for ms, naps, long in ((0, 2, 8), (4, 1, 8), (8, 0, 8), (12, 0, 12), (40, 0, 40)):
        look(True); assert took(ms) == (naps, long), (what, 'a turn of %d ms, nobody looks' % ms, took(ms))
        look(False); assert took(ms) == (0, ms), (what, 'a turn of %d ms, looked at' % ms)
    look(True); b.w32(V['UNSEEN'], 0x4E550000); assert took(4) == (0, 4), (what, 'nothing may be left out: its own pace')
    b.w32(V['UNSEEN'], 0x4E550000 | g.WIN); assert took(4) == (1, 8), what
    b.w32(m(box_fix.MODE), 3); assert took(4) == (0, 4), (what, 'not in a mission'); b.w32(m(box_fix.MODE), 19)
    b.set_clock(b.clock + 1001); assert took(4) == (0, 4), (what, 'Uplink stopped')
    look(True); assert took(4, tick=0) == (8, 4), (what, 'a clock that stands still: the turn ends all the same')
    assert took(4, irq=False) == (0, 4), (what, 'no interrupts: it would never wake up')
    print('ok  %-34s %d points of the window left alone in 3 pictures' % (what, n))


def test(without=False):
    k = 0
    for en in (1, 0):
        for stretch in (1, 0):
            for view in ((11, 9, 298, 199), (0, 5, 320, 390)): k += 1; one(en, stretch, view, k, without)
    print('%d cases, all right' % k)


if __name__ == '__main__': test(sys.argv[1] if len(sys.argv) > 1 else None)
