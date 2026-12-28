# The jump jets on the ground (ini jets, JETS_AT and JETS2_AT in src/TNPlus.cs): how often the suit is kicked upwards while
# the button is held, for every length of the game's turn. The game's way counts turns, ours counts milliseconds and
# carries over what is left at a kick.   python jets_test.py
# Runs the bytes of TNPlus.cs between a made-up beginning and end (the kick is only counted), in unicorn.
import os, re, struct
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import UC_X86_REG_EBX, UC_X86_REG_EDX, UC_X86_REG_ESP

SRC = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'TNPlus.cs'), encoding='utf-8-sig').read()
hexes = lambda t: [x.strip() for x in t.split(',')]
old = lambda n: bytes(int(x, 16) for x in hexes(re.search(n + r'_OLD = \{([^}]*)\}', SRC).group(1)))
form = lambda n: hexes(re.search(n + r'\(int ms\) \{ return new byte\[\] \{([^}]*)\}', SRC).group(1))
OLD, FORM = (old('JETS'), old('JETS2')), (form('JetsNew'), form('Jets2New'))
MS_1996 = int(re.search(r'JETS_1996 = (\d+)', SRC).group(1))
new = lambda ms: tuple(bytes({'(byte)ms': ms, '(byte)(ms + 8)': ms + 8}[x] if '(' in x else int(x, 16) for x in f) for f in FORM)
CODE, REC, STACK, KICKS, STOP = 0x10000, 0x20000, 0x30F00, 0x20100, 0x11000


def kicks(two, dt, secs=3.0, state=0):
    """when the kicks come (ms), the button held from the start, always on the ground"""
    branch, reset = two
    mu = Uc(UC_ARCH_X86, UC_MODE_32); mu.mem_map(CODE, 0x2000); mu.mem_map(REC, 0x1000); mu.mem_map(STACK & ~0xFFF, 0x2000)
    # the branch, jb out / kick (22 bytes after the branch's start, as in the game): inc [KICKS], the counter after a kick, state = 1 / out: ret
    code = branch + b'\x72\x0f' + b'\xff\x05' + struct.pack('<I', KICKS) + reset + bytes.fromhex('c6420301') + b'\xc3'
    assert len(branch) == 20 and len(reset) == 5 and len(code) == 38
    mu.mem_write(CODE, code); mu.mem_write(REC, struct.pack('<HBB', 7, 1, state)); at, seen = [], 0
    for i in range(int(secs * 1000 / dt)):
        mu.mem_write(STACK, struct.pack('<I', STOP)); mu.reg_write(UC_X86_REG_ESP, STACK); mu.reg_write(UC_X86_REG_EDX, REC); mu.reg_write(UC_X86_REG_EBX, dt)
        mu.emu_start(CODE, STOP)
        n = struct.unpack('<I', mu.mem_read(KICKS, 4))[0]
        if n != seen: at.append(i * dt); seen = n
    return at


for dt in range(3, 61):
    for state in (0, 2, 3):                                 # pressed on the ground, back on it: a kick at once
        assert kicks(OLD, dt, .5, state)[0] == 0 and kicks(new(MS_1996), dt, .5, state)[0] == 0, (dt, state)
    at = kicks(OLD, dt); assert {b - a for a, b in zip(at, at[1:])} == {2 * dt}, ('the game: every second picture', dt)
    for ms in (MS_1996, 60, 32, 20):
        at = kicks(new(ms), dt)
        # kick number k at the first picture past k x ms less 8, one kick a picture at most
        want = [0]
        while True:
            t = max(-(-(len(want) * ms - 8) // dt) * dt, want[-1] + dt)
            if t >= int(3000 / dt) * dt: break
            want.append(t)
        assert at == want, (ms, dt, at[:6], want[:6])
print('ok: 58 lengths of the turn; the game kicks every 6 to 120 ms, ours every %d ms at every one of them' % MS_1996)
