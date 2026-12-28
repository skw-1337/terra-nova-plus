# python ground_check.py [SEED] [N]    the drawer of ground_fast.py alone in Unicorn, no game needed: random and extreme fans (slivers, corners
# on the edges, off the picture or behind the eye, depths of 0, 1, below 0 and the largest, 3 to 8 corners, small views in a wider picture).
# Looked at: every read and write outside the places it may touch, divisions, registers, stack, direction flag, points outside the
# picture or the triangle. Left out: textures and light past their table when a corner is itself past it (the game's are not:
# textures from 8192 to 4186112, light up to 15.5). Exit code 1 if something is wrong.
import sys, struct, random, collections, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ground_fast as gf, numpy as np
from unicorn import *; from unicorn.x86_const import *
E = dict(gf.EN); AT = 0x1B80000; E['STATE'] = AT + 0x1FFC
code, entry, line = gf.build(AT, E)
CV, SH, TB, UV, BUF, TEX, VB, SP = 0x1C00000, 0x1C01000, 0x1C02000, 0x1C03000, 0x1E00000, 0x200000, 0x1D00000, 0x2FF0000
seed, N = (int(sys.argv[i]) if len(sys.argv) > i else d for i, d in ((1, 1), (2, 3000))); random.seed(seed); C = collections.Counter(); ex = collections.defaultdict(list)
def new():
    u = Uc(UC_ARCH_X86, UC_MODE_32); u.mem_map(0, 0x4000000); u.mem_write(AT, code); w = lambda a, v: u.mem_write(a, struct.pack('<I', v & 0xffffffff))
    w(E['CANVAS'], CV); w(E['SHADE'], SH); w(SH + 0x20, E['LIT']); w(E['TABLE'], TB); w(TB + 0x1b0, E['DRAW']); w(E['VIS'], 0); w(E['CELLS'], UV); w(UV + 0x84E, UV + 0x800); u.mem_write(UV + 0x800, b'\x05')
    u.mem_write(E['BM'] + 4, struct.pack('<III', 2, 0x400040, 0x6060040)); w(E['TEX'] + 20, TEX); u.mem_write(E['TINY'], b'\0'); u.mem_write(E['IR'], b'\0'); w(E['STATE'], 0x55AA55AA)
    u.mem_write(TEX - 0x4000, b'\xee' * 0x4000 + b'\x11' * 4096 + b'\xee' * 0x4000)
    u.mem_write(E['LIT'], b'\x22' * 0x1000)          # 16 rows
    ok = sorted([(E['CANVAS'], 4), (E['SHADE'], 4), (SH + 0x20, 4), (E['TABLE'], 4), (TB + 0x1b0, 4), (E['VIS'], 4), (E['CELLS'], 4), (UV + 0x84E, 4), (UV + 0x800, 1), (E['BM'], 16), (E['TEX'] + 20, 4), (E['TINY'], 1), (E['IR'], 1),
                 (TEX, 4096), (E['LIT'], 0x1000), (AT, len(code)), (CV, 0x40), (VB, 0x1000), (SP - 0x140, 0x148), (BUF, 0x200000)])
    a = 0
    for b, n in ok + [(0x4000000, 0)]:
        assert b >= a, hex(b)
        if b > a: u.hook_add(UC_HOOK_MEM_READ | UC_HOOK_MEM_WRITE, bad, None, a, b - 1)
        a = b + n
    u.hook_add(UC_HOOK_MEM_WRITE, bad, None, AT, AT + len(code)); u.hook_add(UC_HOOK_MEM_WRITE, bad, None, TEX, TEX + 4095); u.hook_add(UC_HOOK_MEM_WRITE, bad, None, CV, CV + 63)
    u.hook_add(UC_HOOK_MEM_UNMAPPED, bad); u.hook_add(UC_HOOK_INTR, intr); u.hook_add(UC_HOOK_CODE, back, None, E['PER'], E['PER']); u.hook_add(UC_HOOK_CODE, back, None, E['FAR'], E['FAR'])
    return u
cur = {}
def bad(u, acc, a, size, v, _):
    ip = u.reg_read(UC_X86_REG_EIP) - AT; k = 'write' if acc in (UC_MEM_WRITE, UC_MEM_WRITE_UNMAPPED) else 'read'
    z = 'texture+%dK' % ((a - TEX) >> 10) if TEX - 0x8000 <= a < TEX + 0x800000 else 'light row %d' % ((a - E['LIT']) >> 8) if E['LIT'] <= a < E['LIT'] + 0x10000 else 'elsewhere'
    cur.setdefault('bad', set()).add((k, z)); cur['ip'] = hex(ip); cur['at'] = hex(a)
    if acc in (UC_MEM_READ_UNMAPPED, UC_MEM_WRITE_UNMAPPED): u.mem_map(a & ~0xfff, 0x2000 if (a & 0xfff) > 0xffc and a < 0xfffff000 else 0x1000)
    return True
def intr(u, n, _): cur['int'] = (n, hex(u.reg_read(UC_X86_REG_EIP) - AT)); u.emu_stop()
def back(u, a, s, _): cur['back'] = a; cur['regs'] = [u.reg_read(r) for r in REG]; u.emu_stop()
REG = [UC_X86_REG_EAX, UC_X86_REG_EBX, UC_X86_REG_ECX, UC_X86_REG_EDX, UC_X86_REG_ESI, UC_X86_REG_EDI, UC_X86_REG_EBP, UC_X86_REG_ESP]
def fan():
    kind = random.choice(('any', 'any', 'thin', 'tiny', 'edge', 'depth', 'off', 'small', 'real', 'real', 'flatw')); C['kind ' + kind] += 1
    W, H = random.choice(((1280, 720), (1280, 720), (1280, 298), (288, 192), (640, 400), (8, 8))); pad = random.choice((0, 0, 32, 1280 - W if W < 1280 else 0)); n = 3 if random.random() < .7 else random.randint(4, 8)
    f = lambda m: random.choice((0, m << 16, random.randint(0, m << 16), random.randint(0, m << 16), random.randint(0, m) << 16, min(m << 16, (random.randint(0, m) << 16) + random.choice((1, 15, 16, 0xffff, 0x8000)))))
    P = [[f(W), f(H)] for _ in range(n)]
    if kind in ('thin', 'tiny', 'small', 'real', 'flatw'):
        R = {'thin': 1 << 22, 'tiny': 1 << random.randint(1, 18), 'small': 1 << random.randint(16, 21), 'real': 1 << random.randint(18, 26), 'flatw': 1 << random.randint(8, 25)}[kind]
        x, y = random.randint(0, W << 16), random.randint(0, H << 16); cl = lambda v, m: max(0, min(m << 16, v))
        P = [[cl(x + random.randint(-R, R), W), cl(y + random.randint(-R, R) // (1 if kind != 'flatw' else random.choice((1, 64, 4096))), H)] for _ in range(n)]
        if kind == 'thin':
            a, b = [f(W), f(H)], [f(W), f(H)]; e = 1 << random.randint(0, 17)
            P = []
            for _ in range(n): t = random.choice((0, 1, random.random(), random.random())); P.append([cl(int(a[0] + (b[0] - a[0]) * t) + random.randint(-e, e), W), cl(int(a[1] + (b[1] - a[1]) * t) + random.randint(-e, e), H)])
    if kind == 'off':
        p = random.choice(P); p[random.randrange(2)] = random.choice((-1, -65536, (W << 16) + 1 if random.random() < .5 else (H << 16) + 1, 0x7fffffff, -0x80000000, W + 1 << 16))
    zb = random.choice((0x3000, 0x10000, 0x40000, 0x200000, 0x300000)); V = []
    full = False
    for p in P:
        z = int(zb * random.choice((1, 1.01, 1.05, random.uniform(1, 2), random.uniform(1, 9))))
        if kind == 'depth': z = random.choice((0, 1, 2, 15, 16, 17, -1, -65536, 0x7fffffff, -0x80000000, 0x10000, 0x8000000, 0xfffffff, 0x300000, z))
        lo, hi = (0, 64 << 16) if full else (8192, 4186112)
        uv = lambda: random.choice((lo, hi, random.randint(lo, hi)))
        V.append([p[0], p[1], uv(), uv(), 0, random.choice((1 << 15, 1 << 15, 31 << 15, random.randint(1 << 15, 31 << 15))), 0, 0, z])
    return kind, W, H, W + pad, V, full
def ar(a, b, c): return (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
u = new()
for k in range(N):
    if k % 500 == 499: u = new()
    kind, W, H, RB, V, full = fan(); cur.clear(); off = random.choice((0, 0, 4096 + 7))
    b0 = BUF + 0x1000 + off; size = RB * H; u.mem_write(BUF, b'\xff' * (size + 0x3000)); u.mem_write(CV, struct.pack('<IIHHIIIII', b0, 0, W, H, RB, 0, 0, 0, 0)); u.mem_write(CV + 0x20, bytes(4))
    for i, v in enumerate(V): u.mem_write(VB + 0x100 + 64 * i, struct.pack('<9i', *v)); u.mem_write(VB + 4 * i, struct.pack('<I', VB + 0x100 + 64 * i))
    r0 = [VB, 0, 0, len(V), 11, 12, 13, SP]; u.mem_write(SP, struct.pack('<II', 0x4F0, 0x12345678))
    for r, v in zip(REG, r0): u.reg_write(r, v)
    u.reg_write(UC_X86_REG_EFLAGS, 0x202); err = ''
    try: u.emu_start(entry, 0x4F0, count=30000000)
    except UcError as e: err = str(e)
    r1 = cur.get('regs') or [u.reg_read(r) for r in REG]; want = r0[:] if 'back' in cur else [VB & ~0xff | 1] + r0[1:7] + [SP + 4]
    C['back to the game' if 'back' in cur else 'ours'] += 1; bads = []
    if 'back' not in cur: r1[1:4] = want[1:4]; r1[0] = want[0] if r1[0] & 255 == 1 else r1[0]                  # (ebx, ecx, edx: the game's own routine loses them too, its callers load them again; only al is an answer)
    if err: bads.append('ERROR ' + err)
    if 'int' in cur: bads.append('INTERRUPT %s' % (cur['int'],))
    elif not err and r1 != want: bads.append('registers %s' % [hex(x) for x in r1])
    if u.reg_read(UC_X86_REG_EFLAGS) & 0x400: bads.append('direction')
    if bytes(u.mem_read(SP + 4, 4)) != b'\x78\x56\x34\x12': bads.append('stack')
    a = np.frombuffer(bytes(u.mem_read(BUF, size + 0x3000)), np.uint8); pre, mid, post = a[:b0 - BUF], a[b0 - BUF:b0 - BUF + size].reshape(H, RB), a[b0 - BUF + size:]
    if (pre != 255).any() or (post != 255).any() or (mid[:, W:] != 255).any(): bads.append('WRITE OUTSIDE THE PICTURE')
    m = mid[:, :W] != 255; C['points'] += int(m.sum())
    if m.any() and 'back' not in cur:                    # every painted point inside the bounding box and near a front triangle
        ys, xs = np.nonzero(m); inside = np.zeros(len(xs), bool)
        for i in range(1, len(V) - 1):
            t = [V[0], V[i], V[i + 1]]; A = ar(*t)
            if A <= -(1 << 22): continue
            o = np.ones(len(xs), bool)
            for j in range(3):
                p, q = t[j], t[(j + 1) % 3]; L = max(1, abs(q[0] - p[0]) + abs(q[1] - p[1]))
                o &= (q[0] - p[0]) * (ys * 65536. - p[1]) - (q[1] - p[1]) * (xs * 65536. - p[0]) >= -L * 1500.      # 0.02 point
            inside |= o
        if not inside.all(): bads.append('POINT OUTSIDE THE TRIANGLE %d' % int((~inside).sum()))
    c = np.unique(mid[:, :W][m]); C['points of a wrong colour'] += int((m & (mid[:, :W] != 0x22)).sum())
    for x in cur.get('bad', ()): bads.append('%s %s' % x)
    for x in bads: C[x, kind] += 1; ex[x].append((k, cur.get('ip'), cur.get('at'), V)) if len(ex[x]) < 3 else None
for a, b in sorted(C.items(), key=lambda x: str(x[0])): print(a, b)
print()
for a in ex: print('WRONG', a, [(e[0], e[1], e[2]) for e in ex[a]], ex[a][0][3])
sys.exit(1 if ex or C['points of a wrong colour'] else 0)
