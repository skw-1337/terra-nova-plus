# The view without its pixels (nodraw.py, ini unseen = 2) between a made-up game and its canvas, in unicorn, both games:
# what is left out while nobody looks and only then, that everything is back as it was after each view, that a question or
# "Paused" always opens over a whole picture, and that a shot has the same streak and the same trail whatever the turns last.
#   python nodraw_test.py             everything
#   python nodraw_test.py without     the two calls that open a box left to the game: it must fail
import random, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import *
import nodraw as N

P, STACK, STOP, TABLE, HB, PART, SHOT, TYPE, CLOUD = 0x601800, 0x7f0000, 0x7f8000, 0x610000, 0x620000, 0x7f4000, 0x7f5000, 0x7f5100, 0x35B880
MARK, WIN = 0x4E550000, 64
REGS = (UC_X86_REG_EAX, UC_X86_REG_EBX, UC_X86_REG_ECX, UC_X86_REG_EDX, UC_X86_REG_ESI, UC_X86_REG_EDI, UC_X86_REG_EBP)
ENDS = {'as TN+ sets them': [1, 64, 128, 180, 280, 420, 999], 'medium': [1, 48, 96, 140, 240, 360, 999], 'short': [1, 60, 100, 119, 999],
        'just enough': [1, 60, 121, 999], 'one ring': [1, 300, 999], "the game's own": [1, 24, 48, 100, 180, 270, 999]}


def cut(ends, far):
    """the far rings walked for nobody: the ring that passes the last distance looked at ends one cell after it, no more ring"""
    for k in range(1, len(ends) - 1):
        if ends[k] > far + 1: return ends[:k] + [far + 1, 999]
    return ends


def looked(ends, far):
    """the distances at which the walk looks for units and trees (the game's loop: after each line of cells, those it has
    passed since the last one, as long as the last one was not past the limit), steps of 1, 2, 4... by ring"""
    d, done, k, step, out = 5, 0, 1, 1, []
    while True:
        if done <= far: out += range(done, d); done = d
        while d >= ends[k]:
            k += 1
            if k == len(ends) - 1: return out
            step *= 2; d = (d + step - 1) & -step
        d += step


class Game:
    def __init__(s, l, taken=True):
        s.l, s.A = l, {k: v[l] for k, v in N.AT.items()}; A = s.A
        mu = s.mu = Uc(UC_ARCH_X86, UC_MODE_32); mu.mem_map(0x200000, 0x600000)
        code, rel, box, far, shot, puff = N.build(l, P); mu.mem_write(P, code)
        s.seen, s.stops, s.frames, s.ends = [], 0, 0, ENDS['as TN+ sets them']; mu.mem_write(A['look'], b'\x78')
        for a, b in ((A['col1'], 0), (A['col2'], 4), (A['sky'], 0x53), (A['sky1'], 0x53)): mu.mem_write(a, bytes([b]))
        for a in (A['stop'], A['ends']): mu.mem_write(a, b'\xc3')
        # its scene: the far walk, which works out its rings first (that call is taken over), then what is painted
        mu.mem_write(A['scene'], s.near(A['scene'], A['far']) + b'\x90\xc3'); mu.mem_write(A['far'], s.near(A['far'], P + far) + b'\xc3')
        # its routine that draws and shows one picture: the view's call, with the view in eax and ebp, if the view is marked
        # (the clock has not moved since the last picture: only the mark counts)
        f = A['frame']; s.w(A['part'], PART)
        mu.mem_write(f, b'\xf6\x05' + struct.pack('<IB', PART + 0x20, 0x20) + b'\x74\x0f' + b'\x55\xbd' + struct.pack('<I', A['view']) + b'\x89\xe8' + s.near(f + 17, A['call']) + b'\x5d\xc3\xc3')
        mu.mem_write(A['call'], s.near(A['call'], P + N.ENTER) + b'\xc3')
        for k in ('box1', 'box2'): mu.mem_write(A[k], s.near(A[k], P + box if taken else A['stop']) + b'\xc3')
        s.w(A['canvas'], TABLE)
        for i in range(0, 0x510, 4): s.w(TABLE + i, 0x11110000 + i)
        for i in range(3): s.w(A['near'] + 4 * i, 0x22220000 + i)
        s.w(A['clouds'], 77); s.w(A['active'], 1); s.w(A['hbuf'], HB); s.w(A['mode'], 19)
        s.start = s.state()
        for a, f in ((A['scene'] + 5, s.scene), (A['stop'], s.stop), (A['frame'], s.frame), (A['ends'], s.rings)): mu.hook_add(UC_HOOK_CODE, f, None, a, a)
        # its shots: the call of the routine that draws what one flew in a turn; that routine, in four pieces, each with its
        # cloud (one call or the other, by the kind of shot), its counter where the game keeps it; the effect it calls
        def text(at, t): b = bytes(N.Ks(N.KS_ARCH_X86, N.KS_MODE_32).asm(t, at)[0]); mu.mem_write(at, b); return at + len(b)
        mu.mem_write(A['shot'], s.near(A['shot'], P + shot) + b'\xc3')
        loop = text(A['streak'], 'sub esp, 0x3e0\n mov esi, edx\n xor edi, edi')
        end = text(loop, 'mov dword ptr [esp + 0x3b4], edi\n mov byte ptr [%d], 1\n mov eax, %d\n xor edx, edx\n cmp byte ptr [esi + 30], 7\n je %d\n jmp %d' % (A['aimed'], CLOUD, A['puff1'], A['puff2']))
        over = text(end, 'inc edi\n cmp edi, 4\n jl %d\n add esp, 0x3e0\n ret 0x10' % loop); assert over < A['puff1']
        for k in ('puff1', 'puff2'): mu.mem_write(A[k], s.near(A[k], P + puff)); text(A[k] + 5, 'jmp %d' % end)
        text(A['effect'], 'mov byte ptr [%d], 0\n mov eax, 0x5e\n ret' % A['aimed'])
        for a, f in ((A['streak'], s.streak), (A['effect'], s.cloud), (end, s.piece)): mu.hook_add(UC_HOOK_CODE, f, None, a, a)

    near = staticmethod(lambda at, to: b'\xe8' + struct.pack('<i', to - at - 5))
    def w(s, a, v): s.mu.mem_write(a, struct.pack('<I', v & 0xffffffff))
    def r(s, a): return struct.unpack('<I', s.mu.mem_read(a, 4))[0]
    def b(s, a): return s.mu.mem_read(a, 1)[0]
    def word(s, n): return s.r(P + N.W[n])

    def state(s):
        """all the module may touch in the game"""
        A = s.A
        return (s.r(A['canvas']), tuple(s.r(TABLE + i) for i in range(0, 0x510, 4)), tuple(s.r(A['near'] + 4 * i) for i in range(3)), s.r(A['clouds']))

    def rings(s, *a):
        """the far walk works out its rings"""
        for i, v in enumerate(s.ends): s.w(s.A['ring'] + 4 * i, v)
        s.w(s.A['rings'], len(s.ends) - 1); s.mu.reg_write(UC_X86_REG_EAX, 0xE0D5)

    def scene(s, *a):
        """the game draws its view: what it would have painted with"""
        A, stub = s.A, {P + o: n for n, o in N.STUBS.items()}; mu = s.mu
        assert mu.reg_read(UC_X86_REG_EAX) == 0xE0D5                     # (the call taken over gives back what the game's own did)
        n = s.r(A['rings']); walked = [s.r(A['ring'] + 4 * i) for i in range(n + 1)]; assert walked[-1] == 999
        left = {i: stub[s.r(TABLE + i)] for i in range(0, 0x510, 4) if s.r(TABLE + i) in stub}
        assert all(s.r(TABLE + i) == 0x11110000 + i for i in range(0, 0x510, 4) if i not in left)
        s.seen.append(dict(models=left, near=s.r(A['near']) == P + N.STUBS[0], clouds=s.r(A['clouds']) == 0, far=(s.b(A['col1']), s.b(A['col2'])), sky=(s.b(A['sky']), s.b(A['sky1'])), hills=walked))
        mu.mem_write(HB, b'\x42' * 0x54780)                              # (painted: the module's colour must go over it)
        for r in REGS: mu.reg_write(r, 0xdeadbeef)                       # it keeps no register
        s.w(A['until'], s.r(A['clock']) + 900)                           # Uplink says "nobody looks" again at that very moment

    def stop(s, *a): s.stops += 1; s.at_stop = s.whole(); s.mu.reg_write(UC_X86_REG_EAX, 0x5709)
    def frame(s, *a): s.frames += 1
    def is_whole(s): return dict(models={}, near=False, clouds=False, far=(0, 4), sky=(0x53, 0x53), hills=s.ends)
    def is_blank(s): return dict(models=ALL, near=True, clouds=True, far=(0x1f, 0x23), sky=(0xc3, 0xc3), hills=cut(s.ends, s.b(s.A['look'])))
    def whole(s): return bool(s.seen) and s.seen[-1] == s.is_whole() and s.b(HB) == 0x42 and s.b(HB + 0x5477f) == 0x42

    def go(s, a, view=None):
        mu = s.mu; v = [0x1010 + i for i in range(7)]
        if view is not None: v[0] = v[6] = view
        for r, x in zip(REGS, v): mu.reg_write(r, x)
        mu.reg_write(UC_X86_REG_ESP, STACK); mu.reg_write(UC_X86_REG_EFLAGS, 0x246); s.w(STACK, STOP); mu.emu_start(a, STOP)
        assert mu.reg_read(UC_X86_REG_ESP) == STACK + 4
        return [mu.reg_read(r) for r in REGS], v

    def fill(s, n, args):
        """one of the fillers that fill nothing, with its arguments on the stack: they are gone, the answer is 1"""
        mu = s.mu; mu.reg_write(UC_X86_REG_ESP, STACK); s.w(STACK, STOP); mu.reg_write(UC_X86_REG_EAX, 0); mu.emu_start(P + N.STUBS[n], STOP)
        return mu.reg_read(UC_X86_REG_ESP) == STACK + 4 + args and mu.reg_read(UC_X86_REG_EAX) == 1

    def regs(s): return [s.mu.reg_read(r) for r in REGS + (UC_X86_REG_EFLAGS,)]
    def streak(s, *a): esp = s.mu.reg_read(UC_X86_REG_ESP); s.drawn = s.regs(), struct.unpack('<4i', s.mu.mem_read(esp + 4, 16)); s.puffs = []
    def cloud(s, *a): assert s.b(s.A['aimed']) == 1 and s.mu.reg_read(UC_X86_REG_EAX) == CLOUD; s.puffs.append(s.r(s.mu.reg_read(UC_X86_REG_ESP) + 4 + 0x3b4))
    def piece(s, *a): assert s.b(s.A['aimed']) == 0, 'the next cloud of all would go along this shot'

    def fly(s, kind, reach, speed, way, turns, t=70001):
        """a shot from its gun to the end of its range, turn after turn, its numbers worked out as the game does: where each
        streak starts and ends (cells flown), the pieces that get a cloud, the clock before and after"""
        mu, A = s.mu, s.A; gun = (0x640000, 0x1234567, 0x50000); life = reach << 16; at, out = 0, []
        mu.mem_write(TYPE, bytes(36)); mu.mem_write(TYPE + 14, struct.pack('<Hi', reach, speed)); mu.mem_write(TYPE + 30, bytes([kind]))
        for dt in turns:
            if not life: break
            go = min((speed * ((dt << 16) // 1000) >> 16) // 6, life); life -= go; t += dt
            mu.mem_write(SHOT, bytes(30)); mu.mem_write(SHOT + 10, struct.pack('<4i', *way, life)); s.w(A['turn'], dt); s.w(A['time'], t)
            a, b = ([g + (w * d >> 16) for g, w in zip(gun, way)] for d in (at, at + go)); at += go
            was = [0xE171, a[0], a[1], TYPE, 0x1014, 0x1015, SHOT, 0x246]
            for r, v in zip(REGS + (UC_X86_REG_EFLAGS,), was): mu.reg_write(r, v & 0xffffffff)
            mu.reg_write(UC_X86_REG_ESP, STACK - 16); mu.mem_write(STACK - 16, struct.pack('<4iI', a[2], *b, STOP)); s.puffs = None; mu.emu_start(A['shot'], STOP)
            assert mu.reg_read(UC_X86_REG_ESP) == STACK + 4
            (eax, x, y, edx, *rest), (z, *to) = s.drawn
            assert [eax, edx] + rest == [was[0], was[3]] + was[4:] and to == b, 'only where it starts from may change'
            back = sum((p - q) * w for p, q, w in zip((x, y, z), gun, way)) / 65536.0; off = max(abs(p - q - back * w / 65536) for p, q, w in zip((x, y, z), gun, way))
            assert off < 66, 'the streak leaves the line of the shot'      # (a thousandth of a cell)
            out.append((back / 65536, at / 65536, s.puffs, t - dt, t, (x, y, z) == tuple(a)))
        return out

    def nobody(s, yes, clock=5000): s.w(s.A['clock'], clock); s.w(s.A['until'], clock + 1000 if yes else 0)
    def view(s, which=None): s.go(s.A['call'], s.A['view'] if which is None else which); return s.seen[-1]


ALL = {i: n for a, b, n in N.CUT for i in range(a, b + 4, 4)}
without = 'without' in sys.argv[1:]; done = 0
for l in (0, 1):
    g = Game(l); A = g.A; WHOLE, BLANK = g.is_whole(), g.is_blank()
    assert all(g.fill(n, n) for n in N.STUBS); done += 1
    # somebody looks, or nothing may be left out: the game's own view
    for until, unseen in ((0, MARK | WIN | N.VIEW3D), (6000, MARK), (6000, MARK | WIN), (5000, MARK | N.VIEW3D), (4000, MARK | N.VIEW3D), (5000 + N.AHEAD + 1, MARK | N.VIEW3D)):
        g.w(A['clock'], 5000); g.w(A['until'], until); g.w(A['unseen'], unseen)
        assert g.view() == WHOLE and g.whole() and g.word('blank') == 0 and g.state() == g.start, (l, until, unseen); done += 1
    # nobody looks: nothing painted, one colour, all of it back afterwards; again and again
    g.w(A['unseen'], MARK | WIN | N.VIEW3D)
    for k in range(3):
        g.nobody(True)
        assert g.view() == BLANK and g.word('blank') == N.VIEW3D and g.state() == g.start, (l, g.seen[-1])
        assert bytes(g.mu.mem_read(HB, 0x54780)) == bytes([N.KEY]) * 0x54780; done += 1
    # the small cameras always painted, and they say nothing of the last picture of the main view; nor without the HD code
    assert g.view(A['view'] + 0x1000) == WHOLE and g.word('blank') == N.VIEW3D; g.nobody(True)
    g.w(A['active'], 0); assert g.view() == WHOLE; g.w(A['active'], 1); done += 2
    # each bit alone
    for bit, what in ((1, 'near'), (2, 'models'), (16, 'clouds'), (4, 'far'), (8, 'sky'), (128, 'hills')):
        g.nobody(True); g.w(A['unseen'], MARK | bit); v = g.view()
        assert [k for k in WHOLE if v[k] != WHOLE[k]] == [what] and v[what] == BLANK[what] and g.state() == g.start and g.b(HB) == 0x42, (l, bit, v); done += 1
    # the rings of the far walk, whatever they are, as far as the game or TN+ looks: the same units and trees are looked at
    g.w(A['unseen'], MARK | WIN | N.VIEW3D)
    for far in (120, 127):
        g.mu.mem_write(A['look'], bytes([far]))
        for name, ends in ENDS.items():
            g.ends = ends; g.nobody(True); v = g.view()['hills']; assert v == cut(ends, far) and looked(v, far) == looked(ends, far), (l, name, far, v)
            g.nobody(False); assert g.view()['hills'] == ends; done += 1
    g.ends = ENDS['as TN+ sets them']; g.mu.mem_write(A['look'], b'\x78')
    # Uplink stops: the first view past its date is whole
    g.nobody(True); assert g.view() == BLANK; g.w(A['clock'], g.r(A['until'])); assert g.view() == WHOLE; done += 1
    # a question, then "Paused": over a whole picture, whatever Uplink writes meanwhile; the call gives back what the game's own does
    for k in ('box1', 'box2'):
        for blank, mode in ((True, 19), (False, 19), (True, 3)):
            g = Game(l, not without); g.w(A['unseen'], MARK | WIN | N.VIEW3D); g.nobody(blank); g.view(); g.w(A['mode'], mode); n = g.frames
            got, was = g.go(A[k])
            assert got == [0x5709] + was[1:] and g.stops == 1, (l, k, [hex(x) for x in got])
            assert g.at_stop == (mode == 19) and g.frames - n == int(blank and mode == 19), (l, k, 'the box opens over an unpainted view')
            if mode == 19 and blank: g.nobody(True); assert g.word('whole') == 0 and g.word('blank') == 0 and g.view() == BLANK
            assert g.state() == g.start; done += 1
    # a shot, whatever the turns last: its streak is what it flew in the last 16 ms, from its gun on, and it leaves a cloud
    # every 4 ms of the clock, on the pieces that are new; from 16 ms a turn on, the game's own streak and its four clouds
    g = Game(l); rnd = random.Random(1996); S3 = 37837                    # (its way: 1 / the root of 3 on each axis)
    for kind, reach, speed, way in ((7, 12, 350 << 16, (65536, 0, 0)), (2, 30, 144 << 16, (-S3, S3, -S3)), (8, 17, 84 << 16, (0, -65536, 0)), (5, 25, 0x505555, (0, 46341, 46341))):
        for turns in [[dt] * 4000 for dt in (1, 2, 3, 4, 7, 8, 9, 11, 13, 15, 16, 17, 25, 40)] + [[0, 8, 0, 16, 5, 0] * 700, [8, 40] * 100, [rnd.choice((8, 9)) for _ in range(900)], [rnd.randrange(1, 40) for _ in range(900)]]:
            cells = speed / 65536 / 6000                                    # a ms
            for start, end, puffs, t0, t1, own in g.fly(kind, reach, speed, way, turns):
                dt = t1 - t0; w = (l, kind, dt, start, end, puffs)
                if not 0 < dt < 16: assert own and puffs == [0, 1, 2, 3], w; continue
                last = end >= reach - 1e-6                                  # (its range ends within the turn: the turn's part is shorter)
                assert abs(start - max(0, end - 16 * cells)) < 0.003 or last and 0 <= start - (end - 16 * cells) < dt * cells, w
                n = t1 // 4 - t0 // 4; assert puffs == list(range(4 - n, 4)), w
            done += 1
print('ok: %d situations, both games' % done)
