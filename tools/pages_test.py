# Terra Nova HD 720 : essai du module de presentation (hd720.py, PG_ASM) dans unicorn, sans le jeu.
#   python pages_test.py [--en] [images] [graine]
# Un faux VGA (retour vertical sur le port 3DA, adresse de depart prise au debut du retour, comme DOSBox), une fausse
# horloge RDTSC et un faux DPMI 0x300 / VESA 4F07. A chaque image : des lignes de BACK changent comme le flush les
# change (3D, lignes du jeu modifiees, FORCE, cameras, compteur), puis le module tourne. Verifie : la page copiee n'est
# jamais celle que le faux DOSBox lit, et apres la copie elle est identique a BACK (aucune ligne oubliee).
import random, struct, sys
import numpy as np
sys.argv = [sys.argv[0], 'asm'] + sys.argv[1:]
import importlib.util, os
spec = importlib.util.spec_from_file_location('hd720', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'hd720.py'))
H = importlib.util.module_from_spec(spec); spec.loader.exec_module(H)
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_INSN, UC_HOOK_INTR, UC_HOOK_CODE
from unicorn.x86_const import *

args = [a for a in sys.argv[2:] if not a.startswith('--')]
NFR = int(args[0]) if args else 3000
random.seed(int(args[1]) if len(args) > 1 else 1)
OW, OH, PAGE = H.OW, H.OH, H.PG_PAGE
PGD, V = H.PGD, H.V
BASE, VRAM, STACK = 0x500000, 0xE0000000, 0x700000
DB = BASE + 0x1000
mu = Uc(UC_ARCH_X86, UC_MODE_32)
mu.mem_map(BASE, 0x2000); mu.mem_map(0x460000, 0x10000); mu.mem_map(VRAM, 0x400000); mu.mem_map(STACK - 0x10000, 0x10000)
mu.mem_map(0x600000, 0x1000)                      # les 3 blocs des cameras
mu.mem_write(BASE, H.PG_CODE)
LBL = {}
from keystone import Ks, KS_ARCH_X86, KS_MODE_32
for name in ('pg_copy', 'pg_flip'):
    r = bytes(Ks(KS_ARCH_X86, KS_MODE_32).asm(H.PG_ASM + '\n    mov eax, %s\n' % name, BASE)[0])
    LBL[name] = struct.unpack('<I', r[-4:])[0]
w32 = lambda a, x: mu.mem_write(a, struct.pack('<I', x & 0xffffffff))
r32 = lambda a: struct.unpack('<I', mu.mem_read(a, 4))[0]
dat = lambda k: r32(DB + PGD[k])

K = 70000.0                                       # unites RDTSC par ms (DOSBox : 70000 en cycles auto)
P0 = 1000.0 / 60.05                               # periode du balayage (ms)
W0 = 0.064                                        # retour vertical (ms)
PH0 = random.uniform(0, P0)
clock = [100.0]                                   # temps emule (ms)
starts = [(0.0, 0)]                               # (heure, page demandee)
def latched(t):                                   # page lue par le faux DOSBox a l'heure t
    k = np.floor((t - PH0) / P0); L = PH0 + k * P0
    pg = 0
    for tt, p in starts:
        if tt < L: pg = p
    return pg
def on_in(uc, port, size, user):
    clock[0] += 0.0011
    if port != 0x3da: return 0xff
    ph = (clock[0] - PH0) % P0
    return 8 if ph < W0 else 0
KNOW = [K]                                        # --kjump : l'echelle change (DOSBox qui change ses cycles)
def on_rdtsc(uc, user):
    clock[0] += 0.0001
    t = int(clock[0] * KNOW[0])
    uc.reg_write(UC_X86_REG_EAX, t & 0xffffffff); uc.reg_write(UC_X86_REG_EDX, t >> 32)
    return 1
flips = [0]
def on_intr(uc, intno, user):
    assert intno == 0x31 and uc.reg_read(UC_X86_REG_EAX) == 0x300 and uc.reg_read(UC_X86_REG_EBX) & 0xff == 0x10
    s = uc.reg_read(UC_X86_REG_EDI)
    assert r32(s + 0x1c) & 0xffff == 0x4f07 and r32(s + 0x10) & 0xff == 0 and r32(s + 0x18) == 0
    y = r32(s + 0x14); assert y % OH == 0 and y // OH < 3, y
    clock[0] += 0.010
    starts.append((clock[0], y // OH)); flips[0] += 1
    clock[0] += 0.010
    w32(s + 0x1c, 0x4f)
    uc.reg_write(UC_X86_REG_EFLAGS, uc.reg_read(UC_X86_REG_EFLAGS) & ~1)
mu.hook_add(UC_HOOK_INSN, on_in, None, 1, 0, UC_X86_INS_IN)
import capstone                                   # unicorn ne sait pas crocheter RDTSC : on le saute a la main
RDTSC_AT = [i.address for i in capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_32).disasm(H.PG_CODE, BASE) if i.mnemonic == 'rdtsc']
def on_rd(uc, addr, size, user):
    on_rdtsc(uc, user); uc.reg_write(UC_X86_REG_EIP, addr + 2)
for a in RDTSC_AT: mu.hook_add(UC_HOOK_CODE, on_rd, None, a, a)
mu.hook_add(UC_HOOK_INTR, on_intr)
bad = []
def on_code(uc, addr, size, user):
    if addr == LBL['pg_copy']:
        tg = dat('TGT'); scr = latched(clock[0])
        if tg == scr: bad.append(('page lue', clock[0], tg))
    elif addr == LBL['pg_flip'] and dat('ST') == 1:
        tg = uc.reg_read(UC_X86_REG_ECX)
        pg = bytes(mu.mem_read(VRAM + tg * PAGE, PAGE)); bk = bytes(mu.mem_read(dat('BACK'), PAGE))
        if pg != bk:
            a = np.frombuffer(pg, np.uint8).reshape(OH, OW) != np.frombuffer(bk, np.uint8).reshape(OH, OW)
            bad.append(('lignes oubliees', clock[0], tg, list(np.nonzero(a.any(1))[0][:8])))
mu.hook_add(UC_HOOK_CODE, on_code, None, LBL['pg_copy'], LBL['pg_copy'])
mu.hook_add(UC_HOOK_CODE, on_code, None, LBL['pg_flip'], LBL['pg_flip'])

def call():
    sp = STACK - 0x100; w32(sp, 0xdead0000)
    mu.mem_map(0xdead0000, 0x1000) if not hasattr(call, 'm') else None; call.m = 1
    mu.mem_write(0xdead0000, b'\xf4')
    mu.reg_write(UC_X86_REG_ESP, sp)
    mu.emu_start(BASE, 0xdead0000, count=50_000_000)

back = lambda: dat('BACK')
def put_row(r):
    mu.mem_write(back() + r * OW, bytes([random.randrange(256)]) * OW)
def compose(force):
    """ce que le flush ecrit dans LFB pour une image, et les drapeaux que le module lit"""
    lfb = r32(V['LFB'])
    w32(V['FORCE'], 1 if force else 0)
    dirt = bytearray(400)
    for _ in range(random.choice((0, 0, 1, 3, 20))): dirt[random.randrange(400)] = 1
    mu.mem_write(H.DIRTYP, bytes(dirt))
    valid = random.random() < 0.95
    w32(V['VALID'], valid); w32(V['FY0'], 0); w32(V['FH'], 200)
    rows = set()
    for y in range(400):
        sv = any(y >= 300 + 30 * s and y < 300 + 30 * s + 20 for s in range(3))
        if force or dirt[y] or (valid and y < 200) or sv:
            for r in range((3 * y) >> 1, (3 * y + 3) >> 1): rows.add(r)
    for r in rows:
        if random.random() < 0.9 or force: mu.mem_write(lfb + r * OW, bytes([random.randrange(256)]) * OW)
for s in range(3):                                # 3 cameras valides aux lignes du jeu 300.., 330.., 360.. (20 lignes)
    blk = 0x600000 + 0x100 * s
    w32(V['SVB0'] + 4 * s, blk); w32(blk + H.SV_B['VALID'], 1); w32(blk + H.SV_B['Y0'], 300 + 30 * s); w32(blk + H.SV_B['H'], 20)

w32(V['LFB'], VRAM)
stats = dict(frames=0, resets=0)
for f in range(NFR):
    if '--kjump' in sys.argv and random.random() < 0.005: KNOW[0] = random.uniform(0.5, 1.5) * K
    reinit = f == 0 or random.random() < 0.004
    if reinit and f:                              # check_mode : le jeu a refait son ecran (mode remis, depart 0)
        w32(V['LFB'], VRAM); starts.append((clock[0], 0))
        clock[0] += random.uniform(20, 300)
    compose(force=reinit or random.random() < 0.01)
    call()
    for r in range(2, 17): put_row(r) if dat('ST') == 1 else None    # fps_draw apres le module
    stats['frames'] += 1
    clock[0] += random.choice((random.uniform(4, 9), random.uniform(7, 14), random.uniform(12, 30))) if random.random() > 0.01 else random.uniform(100, 3000)
print('images %d, montrees %d, sautees %d, remises %d, recalages %d, recalibrages %d, echecs %d, etat %d' % (
    stats['frames'], dat('PRES'), dat('SKIP'), dat('RESET'), dat('REF'), dat('CAL'), dat('FAIL'), dat('ST')))
print('periode mesuree %.4f ms (vraie %.4f), retour %.4f ms (vrai %.4f)' % (dat('PER') / KNOW[0], P0, dat('WID') / KNOW[0], W0))
if bad: print('ERREURS', len(bad), bad[:10]); sys.exit(1)
print('OK : jamais la page lue, pages toujours identiques a BACK')
