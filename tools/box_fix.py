# Terra Nova HD: the question boxes of a mission ("Abort Mission?" Yes / No...) and "Paused", shown in HD.
# While one of them is up the game's main loop leaves out its frame routine, and that routine holds our copy of the game's
# screen (flush): the box was drawn in the game's screen and never reached the HD one. The keys still answered, the
# picture looked frozen.
# When the game is held, each turn of its main loop ends with a wait (until 50 ms after the turn began). That wait
# becomes ours: the same one, which also copies the screen about 60 times a second (the mouse pointer moves) while a
# box or "Paused" is up in a mission. Everywhere else (menus, options, end of a mission) it only waits.
# A question asked over "Paused" leaves the game half paused once answered: "Paused" still up, the frame routine still
# left out, but no longer held, so its loop jumps over the wait (P then has to be pressed twice, the game's own way; a
# Yes only takes effect after that). The question stayed on the HD screen until P was pressed. The end of each turn, just
# after the wait, comes through box_end, which waits (and shows the screen) in that state only.
# Between two looks at the clock the wait sleeps (bw_nap: hlt, until the next interrupt, the game's timer comes 250 times
# a second): going round in circles it kept one core of the PC full in "Paused", in a question box, in the menus after a
# mission, for nothing. Only where the processor lets a program do that (ring 0, as DOS/4GW runs the game) and with the
# interrupts on: otherwise it goes round as before.
# Nobody looks at the game's window (UNTIL / UNSEEN in hd_mod.py, 848x480 only): box_end also makes a turn last FLOOR ms of
# the game's clock at least, asleep. That clock goes by 4 ms and the game divides a kick (the jets', a blast's) by the
# length of the turn it falls in: in a turn of 4 ms anything over 131 is too big for its numbers and comes out backwards.
# Painted, the game never got there; with nothing painted a turn in four did, and the same jump went half as high.
# Both are written by the game itself, once, at its first HD copy: that loop runs before TN+ is there, and DOSBox
# does not see a write from outside in code it has already translated.
# The box's pixels are shown as they are even where one has the colour of the 3D under it: with a HUD wider than the
# game's screen (848x480, 1280x720) through HUDW (what the copy knows of the interface, pixel by pixel), in 640x400 by
# giving that colour to the other half of the 3D pixel.
# COPIES (hd_mod.py, hd720.py) does not move: for Terra Nova Uplink it counts the frames of the game itself.
# Included by hd_mod.py and hd720.py. French addresses below, EN turns them into the English ones.
#   python box_fix.py test              the three HD sizes, both games, in unicorn
import struct

SITE = 0x2dec1a                 # the wait: lea eax,[esi+50] / cmp eax,[clock] / ja (11 bytes)
HELD_AT = 0x2dec11              # just before it: cmp byte ptr [HELD],0 / je (checked by TN+, never changed)
END_AT = 0x2dec25               # just after it, where that je goes: add esp,4 / pop edi / pop esi (5 bytes) / pop edx...
END_ON = 0x2dec2a               # that pop edx
HELD = 0x35f4a4                 # the game is held: box, pause, options, menus
CLOCK = 0x35f984                # ms
LAST = 0x446b94                 # the same clock when the length of this turn was worked out (in a mission whose clock runs)
MODE = 0x35f978                # the video driver's mode, 19 = HD mission
TASKS = 0x446b9c                # what the main loop runs, one bit each: 0x70faf in a mission, 0x180 (keyboard and mouse)
                                # with a question box, 0x701a3 with "Paused"
FRAME = 0x800                   # the frame routine's bit
ANSWERED = 0x3597ba             # question box: 0 while it is up (and until the first one of the game)
BOX = 0x36f3a0                  # its rectangle, 4 words: left, top, right, bottom (not included)
PAUSED = 0x36f558               # 1 = "Paused" is up
PAUSE = 0x390300                # its rectangle
SCREEN = 0x44b258               # pointer to the canvas of the screen (its first dword: the pixels)
EN = {SITE: 0x2deaca, HELD_AT: 0x2deac1, END_AT: 0x2dead5, END_ON: 0x2deada, HELD: 0x35f3fc, CLOCK: 0x35f8dc, LAST: 0x446ae4,
      TASKS: 0x446aec, ANSWERED: 0x35979e, BOX: 0x36f2f0, PAUSED: 0x36f4a8, PAUSE: 0x390250}
WAIT = bytes.fromhex('8d46323b05')                # the start of the wait, the same in both games
END = bytes.fromhex('83c4045f5e')                 # the end of the turn, as above
PERIOD = 16                     # ms between two copies
TICK = 4                        # ms between two interrupts of the game's timer
FLOOR = 8                       # ms, the shortest turn while nobody looks


def check(m):
    """What TN+ looks at before it puts the HD code in place (address, bytes); m: French address -> this game's."""
    return m(HELD_AT), bytes.fromhex('803d') + struct.pack('<I', m(HELD)) + bytes.fromhex('00740b')


def asm(v, hudw, copy='fl_bufs', unseen=False):
    """v: name of a variable of the HD code -> its address; hudw: 848x480 and 1280x720; copy: where the flush begins
    its copy (after a pushad, it ends with popad / ret); unseen: that code knows when nobody looks (hd_mod.py)."""
    rect = f"""
box_rect:
    pushad
    mov ebp, dword ptr [{v('HUDW')}]
    test ebp, ebp
    jz br_ret
    movzx ecx, word ptr [edi]
    movzx edx, word ptr [edi+2]
    movzx ebx, word ptr [edi+4]
    movzx edi, word ptr [edi+6]
    cmp ebx, 320
    ja br_ret
    cmp edi, 400
    ja br_ret
    sub ebx, ecx
    jbe br_ret
    sub edi, edx
    jbe br_ret
    imul edx, edx, 640
    lea esi, [edx+ecx]
    add esi, dword ptr [{v('SBUF')}]
    lea edx, [edx+ecx*2]
    add edx, ebp
br_row:
    xor ecx, ecx
br_px:
    mov al, byte ptr [esi+ecx]
    mov word ptr [edx+ecx*2], ax
    inc ecx
    cmp ecx, ebx
    jb br_px
    add esi, 640
    add edx, 640
    dec edi
    jnz br_row
br_ret:
    popad
    ret
""" if hudw else f"""
box_rect:
    pushad
    cmp dword ptr [{v('VALID')}], 0
    je br_ret
    movzx ecx, word ptr [edi]
    movzx edx, word ptr [edi+2]
    movzx ebx, word ptr [edi+4]
    movzx ebp, word ptr [edi+6]
    sub ecx, dword ptr [{v('FX0')}]
    jns br_a
    xor ecx, ecx
br_a:
    sub edx, dword ptr [{v('FY0')}]
    jns br_b
    xor edx, edx
br_b:
    sub ebx, dword ptr [{v('FX0')}]
    cmp ebx, dword ptr [{v('FW')}]
    jle br_c
    mov ebx, dword ptr [{v('FW')}]
br_c:
    sub ebp, dword ptr [{v('FY0')}]
    cmp ebp, dword ptr [{v('FH')}]
    jle br_d
    mov ebp, dword ptr [{v('FH')}]
br_d:
    cmp ecx, ebx
    jge br_ret
br_row:
    cmp edx, ebp
    jge br_ret
    mov esi, edx
    add esi, dword ptr [{v('FY0')}]
    imul esi, esi, 640
    add esi, dword ptr [{v('FX0')}]
    add esi, dword ptr [{v('SBUF')}]
    mov edi, edx
    imul edi, dword ptr [{v('FWW')}]
    add edi, dword ptr [{v('HBUF')}]
    push ecx
br_px:
    mov al, byte ptr [esi+ecx]
    cmp al, byte ptr [edi+ecx*2]
    jne br_nx
    mov byte ptr [edi+ecx*2+1], al
br_nx:
    inc ecx
    cmp ecx, ebx
    jl br_px
    pop ecx
    inc edx
    jmp br_row
br_ret:
    popad
    ret
"""
    before, after = ('    mov eax, 256\n    call box_rects', '    xor eax, eax\n    call box_rects') if hudw else ('    call box_rects', '')
    # (8 sleeps at most: any interrupt ends one, not the clock's only, and a turn must end whatever that clock does)
    floor, turn_floor = ('    call turn_floor', f"""
turn_floor:
    cmp word ptr [{v('UNSEEN')}], 0
    je tf_ret
    cmp dword ptr [{MODE:#x}], 19
    jne tf_ret
    mov ecx, 8
tf_next:
    mov eax, dword ptr [{CLOCK:#x}]
    sub eax, dword ptr [{LAST:#x}]
    cmp eax, {FLOOR}
    jae tf_ret
    call unseen
    jae tf_ret
    call bw_nap
    dec ecx
    jnz tf_next
tf_ret:
    ret
""") if unseen else ('', '')
    return f"""
box_hook:
    mov edx, {SITE:#x}
    cmp dword ptr [edx], {struct.unpack('<I', WAIT[:4])[0]}
    jne bh_ret
    lea eax, [box_wait]
    sub eax, edx
    sub eax, 5
    mov byte ptr [edx], 0xe8
    mov dword ptr [edx+1], eax
    mov word ptr [edx+5], 0x4eb
    mov edx, {END_AT:#x}
    cmp dword ptr [edx], {struct.unpack('<I', END[:4])[0]}
    jne bh_ret
    lea eax, [box_end]
    sub eax, edx
    sub eax, 5
    mov byte ptr [edx], 0xe9
    mov dword ptr [edx+1], eax
bh_ret:
    ret

box_end:
    cmp dword ptr [{PAUSED:#x}], 0
    je be_out
    cmp byte ptr [{HELD:#x}], 0
    jne be_out
    test dword ptr [{TASKS:#x}], {FRAME:#x}
    jnz be_out
    cmp dword ptr [{MODE:#x}], 19
    jne be_out
    call box_wait
be_out:
{floor}
    add esp, 4
    pop edi
    pop esi
    jmp {END_ON:#x}
{turn_floor}
box_wait:
    cmp dword ptr [{MODE:#x}], 19
    jne bw_wait
    mov eax, dword ptr [{SCREEN:#x}]
    mov eax, dword ptr [eax]
    cmp eax, dword ptr [{v('SBUF')}]
    jne bw_wait
    test dword ptr [{TASKS:#x}], {FRAME:#x}
    jnz bw_wait
    cmp dword ptr [{PAUSED:#x}], 0
    jne bw_show
    cmp byte ptr [{ANSWERED:#x}], 0
    jne bw_wait
bw_show:
{before}
    call bw_copy
{after}
    mov ecx, dword ptr [{CLOCK:#x}]
    add ecx, {PERIOD}
bw_next:
    lea eax, [esi+50]
    cmp eax, dword ptr [{CLOCK:#x}]
    jbe bw_ret
    cmp ecx, dword ptr [{CLOCK:#x}]
    jbe bw_show
    call bw_nap
    jmp bw_next
bw_wait:
    lea eax, [esi+50]
    cmp eax, dword ptr [{CLOCK:#x}]
    jbe bw_ret
    call bw_nap
    jmp bw_wait
bw_nap:
    mov eax, cs
    test al, 3
    jnz bw_ret
    pushfd
    pop eax
    test ah, 2
    jz bw_ret
    hlt
bw_ret:
    ret
bw_copy:
    pushad
    jmp {copy}
box_rects:
    mov edi, {PAUSE:#x}
    cmp dword ptr [{PAUSED:#x}], 0
    je bs_box
    call box_rect
bs_box:
    mov edi, {BOX:#x}
    cmp byte ptr [{ANSWERED:#x}], 0
    je box_rect
    ret
{rect}"""


# ------------------------------------------------------------------------------------------------------------ test
# The HD code of hd_mod.py / hd720.py as TN+ puts it in place, its copy (flush) and the wait written by it, on made-up
# screens: a 3D picture, a HUD, then a box whose colours are also those of the 3D under it.
def generator(kind, en):
    import importlib.util, os, sys
    here = os.path.dirname(os.path.abspath(__file__))
    args, out = sys.argv, sys.stdout
    sys.argv = ['x', 'asm'] + ['--en'] * en + ['--wide'] * (kind == '848')
    sys.path.insert(0, here)
    spec = importlib.util.spec_from_file_location('gen_%s_%d' % (kind, en), os.path.join(here, 'hd720.py' if kind == '720' else 'hd_mod.py'))
    m = importlib.util.module_from_spec(spec)
    sys.stdout = open(os.devnull, 'w')
    try:
        spec.loader.exec_module(m)
    finally:
        sys.argv, sys.stdout = args, out
    return m


def run_on(mu, a, stop, nap):
    """the code from a to stop, through its sleeps (hlt): nap() is what goes by until the next interrupt. How many."""
    from unicorn.x86_const import UC_X86_REG_EIP
    n = 0
    while True:
        mu.emu_start(a, stop); a = mu.reg_read(UC_X86_REG_EIP)
        if a == stop: return n
        assert mu.mem_read(a - 1, 1) == b'\xf4' and n < 1000, 'stopped at %#x' % a
        n += 1; nap()


def try_one(kind, en, stretch, view, seed):
    import numpy as np
    from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_MEM_READ
    from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EBP, UC_X86_REG_EBX, UC_X86_REG_EDI, UC_X86_REG_EFLAGS, UC_X86_REG_ESI, UC_X86_REG_ESP
    rng = np.random.default_rng(seed)
    g = generator(kind, en)
    m, V = g.M, g.V
    OW, OH = {'640': (640, 400), '848': (848, 480), '720': (1280, 600)}[kind]
    k = 3 if kind == '720' else 2                              # HD columns for one of the game's
    fx, fy, fw, fh = view
    ow = fw * k if kind == '640' else OW                       # 16:9: the 3D takes the whole width
    side = (ow - fw * k) // 2
    vb = fy * 3 // 2 if kind == '720' else fy                  # first HD row (rows x 1.5 in 1280x720)
    hh = (fh * 3 + 1) // 2 + 1 if kind == '720' else fh
    mu = Uc(UC_ARCH_X86, UC_MODE_32)
    for a, n in ((0x200000, 0x2a0000), (0x600000, 0x600000), (0xe0000000, 0x400000)): mu.mem_map(a, n)
    SB, HB, LFB, CANVAS, HEAP, STACK, STOP = 0x600000, 0x680000, 0xe0000000, 0x4a0000 - 0x100, 0x800000, 0xbf0000, 0x210000
    w32 = lambda a, *x: mu.mem_write(a, struct.pack('<%dI' % len(x), *(y & 0xffffffff for y in x)))
    r32 = lambda a: struct.unpack('<I', mu.mem_read(a, 4))[0]
    mu.mem_write(g.DATA, bytes(g.DATA_INIT)); mu.mem_write(g.CODE, g.code)
    # what the code calls in the game: the end of its copy, its allocator (a made-up one)
    mu.mem_write(m(0x26282c), b'\xc3')
    w32(m(0x35f54c), 0x200000); w32(0x200100, HEAP)
    mu.mem_write(0x200000, bytes.fromhex('8b0d00012000') + bytes.fromhex('01c8a300012000') + bytes.fromhex('89c8c3'))
    at, sig = check(m)
    mu.mem_write(at, sig + WAIT + struct.pack('<I', m(CLOCK)) + bytes.fromhex('77f8') + END + bytes.fromhex('5a595bc3'))
    w32(m(MODE), 19); w32(m(SCREEN), CANVAS); w32(CANVAS, SB)
    for n_, x in dict(SBUF=SB, LFB=LFB, HBUF=HB, VALID=1, FX0=fx, FY0=fy, FW=fw, FH=fh, FWW=ow, FSIDE=side, SIDE=side,
                      SIDEOK=int(side == (OW - 320 * k) // 2 + fx * k), HSTR=int(stretch), VB0=vb).items():
        if n_ in V: w32(V[n_], x)
    clock, looks = [1000.0], [0]
    def tick(uc, acc, addr, size, val, user): clock[0] += 0.01; looks[0] += 1; w32(m(CLOCK), int(clock[0]))
    def nap(): clock[0] = (int(clock[0]) // TICK + 1) * TICK + 0.001; w32(m(CLOCK), int(clock[0]))
    mu.hook_add(UC_HOOK_MEM_READ, tick, None, m(CLOCK), m(CLOCK) + 3)
    def call(a, esi=0):
        w32(STACK, STOP); mu.reg_write(UC_X86_REG_ESP, STACK); mu.reg_write(UC_X86_REG_ESI, esi)
        mu.reg_write(UC_X86_REG_EBP, 0x1234567)
        mu.emu_start(a, STOP)
        assert mu.reg_read(UC_X86_REG_ESP) == STACK + 4 and mu.reg_read(UC_X86_REG_EBP) == 0x1234567
        assert mu.reg_read(UC_X86_REG_ESI) == esi
    flush = lambda: call(g.LBL['flush'])
    def wait(irq=True):                                        # the end of a turn of the main loop, its registers on the stack
        w32(m(CLOCK), int(clock[0])); t = clock[0]; looks[0] = 0
        w32(STACK, 0, 0xed1, 0xe51, 0xed8, 0xec8, 0xeb8, STOP)
        mu.reg_write(UC_X86_REG_ESP, STACK); mu.reg_write(UC_X86_REG_ESI, int(t)); mu.reg_write(UC_X86_REG_EBP, 0x1234567)
        mu.reg_write(UC_X86_REG_EFLAGS, 0x202 if irq else 2)
        n = run_on(mu, at, STOP, nap)
        if clock[0] - t > 40: assert 10 <= n <= 14 and looks[0] < 60 if irq else n == 0, 'asleep between two looks at the clock: %d sleeps, %d looks' % (n, looks[0])
        assert mu.reg_read(UC_X86_REG_ESP) == STACK + 28 and mu.reg_read(UC_X86_REG_EBP) == 0x1234567
        assert [mu.reg_read(r) for r in (UC_X86_REG_EDI, UC_X86_REG_ESI, UC_X86_REG_EBX)] == [0xed1, 0xe51, 0xeb8]
        return clock[0] - t
    shown = lambda: np.frombuffer(mu.mem_read(LFB, OW * OH), np.uint8).reshape(OH, OW).copy()
    def picture(n):
        """3D picture number n and the game's screen with it: soft colours, few of them, so that the box shares some."""
        y, x = np.mgrid[0:hh, 0:ow]
        hd = (np.sin(x / 9.0 + n) + np.sin(y / 7.0 - n) + np.sin((x + y) / 23.0)) * 3 + 40
        hd = (hd + rng.integers(0, 3, hd.shape)).astype(np.uint8)
        sb = np.full((400, 640), 7, np.uint8); sb[:, :320] = 60 + (np.arange(320) // 5 + np.arange(400)[:, None] // 9) % 30
        gy = np.arange(fh)
        rows = ((gy + fy) * 3 // 2 - vb) if kind == '720' else gy
        sb[fy:fy + fh, fx:fx + fw] = hd[rows][:, side + np.arange(fw) * k]
        sb[fy + fh // 2, fx + fw // 2 - 6:fx + fw // 2 + 6] = 200     # the sight
        return hd, sb
    def put(hd, sb):
        mu.mem_write(HB, hd.tobytes()); mu.mem_write(SB, sb.tobytes())
    # columns and rows of the HD screen for the game's
    if kind == '640': cx = lambda x: x * 2
    elif not stretch: cx = lambda x: (104 if kind == '848' else 160) + x * k
    else: cx = (lambda x: (1696 * x + 319) // 640) if kind == '848' else (lambda x: x * 4)
    cy = {'640': lambda y: y, '848': lambda y: y + (y + 4) // 5, '720': lambda y: y * 3 // 2}[kind]
    what = '%s %s %s view %dx%d' % ('en' if en else 'fr', kind, 'stretched' if stretch else 'centred', fw, fh)

    hd, sb = picture(1)
    put(hd, sb); w32(m(TASKS), 0x70faf); flush()
    assert mu.mem_read(m(SITE), 1)[0] == 0xe8 and r32(m(SITE) + 1) + m(SITE) + 5 & 0xffffffff in range(g.CODE, g.DATA + 0x500), what
    before = shown(); copies = r32(V['COPIES'])
    # nothing is up: the game's wait, no copy
    mu.mem_write(m(HELD), b'\1')
    other = sb.copy(); other[40:60, 40:80] = 90; mu.mem_write(SB, other.tobytes()); mu.mem_write(LFB, bytes(OW * OH))
    states = [(20, SB, 0x180, 0, 0), (19, SB + 4, 0x180, 0, 0), (19, SB, 0x70faf, 0, 0), (19, SB, 0x70faf, 1, 0), (19, SB, 0x180, 0, 1)]
    for mode, bits, tasks, paused, answered in states:
        w32(m(MODE), mode); w32(CANVAS, bits); w32(m(TASKS), tasks); w32(m(PAUSED), paused); mu.mem_write(m(ANSWERED), bytes([answered]))
        for irq in (True, False): assert 49 <= wait(irq) <= 50 + TICK and not shown().any(), (what, mode, tasks, paused, answered, irq)
    w32(m(MODE), 19); w32(CANVAS, SB); mu.mem_write(SB, sb.tobytes()); mu.mem_write(LFB, before.tobytes())
    n_px = 0
    # the first question of the game, "Paused", then a question asked while paused
    for paused, answered, tasks, rects in ((0, 0, 0x180, {BOX: (70, 130, 250, 262)}), (1, 1, 0x701a3, {PAUSE: (110, 170, 210, 222)}),
                                           (1, 0, 0x180, {PAUSE: (110, 170, 210, 222), BOX: (90, 205, 270, 337)})):
        box = sb.copy(); want = before.copy()
        for rect_at, (l, t, r, b) in rects.items():
            box[t:b, l:r] = rng.choice(np.array([36, 40, 43, 90], np.uint8), (b - t, r - l), p=[.3, .5, .1, .1])
            n_px += int((box[t:b, l:r] == sb[t:b, l:r]).sum()); mu.mem_write(m(rect_at), struct.pack('<4H', l, t, r, b))
        for l, t, r, b in rects.values():
            for y in range(t, b):
                for x in range(l, r): want[cy(y):cy(y + 1), cx(x):cx(x + 1)] = box[y, x]
        mu.mem_write(SB, box.tobytes()); w32(m(TASKS), tasks); w32(m(PAUSED), paused); mu.mem_write(m(ANSWERED), bytes([answered]))
        ms = wait(); assert 49 <= ms <= 50 + TICK, (what, ms)
        got = shown()
        assert (got == want).all(), (what, 'box', np.argwhere(got != want)[:5].tolist(), int((got != want).sum()))
        # the pointer over it, moved between two turns
        for px in (l + 9, l + 60):
            c = box.copy(); c[t + 20:t + 36, px:px + 8] = 40; mu.mem_write(SB, c.tobytes()); wait()
            want2 = want.copy()
            for y in range(t + 20, t + 36): want2[cy(y):cy(y + 1), cx(px):cx(px + 8)] = 40
            assert (shown() == want2).all(), (what, 'pointer')
        # the question over "Paused" answered: it goes, "Paused" stays, the pointer still moves
        if len(rects) > 1:
            l, t, r, b = rects[PAUSE]; l2, t2, r2, b2 = rects[BOX]
            half = sb.copy(); half[t:b, l:r] = box[t:b, l:r]; half[t2:b, l:r] = 90; want3 = before.copy(); sure = np.ones_like(want3, bool)
            if kind == '640': sure[t2:b2, 2 * l2 + 1:2 * r2:2] = False; sure[t2:b, 2 * l:2 * r] = True       # (box_rect gave the 3D pixels under it one colour)
            mu.mem_write(m(ANSWERED), b'\1'); w32(m(TASKS), 0x701a3); mu.mem_write(m(HELD), b'\0')
            for px in (None, l + 5, l + 40):
                c = half.copy()
                if px: c[t + 4:t + 20, px:px + 8] = 40
                for y in range(t, b):
                    for x in range(l, r): want3[cy(y):cy(y + 1), cx(x):cx(x + 1)] = c[y, x]
                mu.mem_write(SB, c.tobytes()); ms = wait(); assert 49 <= ms <= 50 + TICK, (what, 'half paused', ms)
                assert (shown() == want3)[sure].all(), (what, 'half paused', px, int((shown() != want3)[sure].sum()))
            # in play (the pause flag left up, or not) and on another screen: no wait, no copy
            had = shown().tobytes(); mu.mem_write(LFB, bytes(OW * OH))
            for paused, mode, tasks in ((1, 19, 0x70faf), (0, 19, 0x180), (1, 20, 0x701a3)):
                w32(m(PAUSED), paused); w32(m(MODE), mode); w32(m(TASKS), tasks)
                assert wait() < 1 and not shown().any(), (what, 'not half paused', paused, mode, tasks)
            w32(m(MODE), 19); mu.mem_write(LFB, had)
        # closed: the game puts its screen back
        mu.mem_write(SB, sb.tobytes()); mu.mem_write(m(ANSWERED), b'\1'); w32(m(PAUSED), 0); w32(m(TASKS), 0x70faf); mu.mem_write(m(HELD), b'\0')
        assert wait() < 1
        assert r32(V['COPIES']) == copies, what
        put(hd, sb); flush(); copies += 1
        assert (shown() == before).all() and r32(V['COPIES']) == copies, (what, 'closed', int((shown() != before).sum()))
        mu.mem_write(m(HELD), b'\1')
    hd2, sb2 = picture(2); put(hd2, sb2); flush(); after = shown()
    assert (after != before).any()
    print('ok  %-38s %d box pixels had the colour of the 3D' % (what, n_px))


def test():
    n = 0
    for en in (1, 0):
        for kind in ('640', '848', '720'):
            for stretch in ((1,) if kind == '640' else (1, 0)):
                for view in ((11, 9, 298, 199), (0, 5, 320, 390)):
                    n += 1; try_one(kind, en, stretch, view, n)
    print('%d cases, all right' % n)


if __name__ == '__main__':
    import sys
    if sys.argv[1:2] == ['test']: test()
    else: print(__doc__ or 'python box_fix.py test')
