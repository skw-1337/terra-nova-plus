# ============================================================
#  rain_fix.py - the rain and the snow in HD, as large as at 320x400, and in the infrared view
#
#  The game draws a drop of rain as one point of its screen. In HD that was one point of ours: a sixth of the place it takes at
#  320x400 in 1280x720, half of it in 640x400 and 848x480, so nobody saw the rain. In 1280x720 the height was not scaled either
#  (the third of the picture at the bottom of the full view stayed dry), and in 16:9 nothing fell on the two sides that the
#  4:3 picture does not have. And its routine gives up when the view is drawn through a table of colours, which is what the
#  infrared does: no weather there, in the 1996 game either. Shown there too now, in HD only.
#
#  Now, in HD: the same drops (the game's own list, its places, its fall, its colour), each as many of our points as one of the
#  game's takes; the snow's small stars (3 x 3 points) the same; the field of drops repeated on the sides of the wide picture; the
#  cockpit's cameras too; in infrared a colour of the infrared's own scale, the same in every mission. Still drawn by the game at
#  its four depths, so behind the hills and the cockpit. A view that is not in HD gets the very points the game drew.
#
#  Two jumps in the game's routine (0x2AFA5C English) and one routine of the game that nothing calls (free_rooms.py), known by
#  its length and SHA-256: no copy of the game's code. At 320x400 without the HD nothing is changed.
#
#   python rain_fix.py cs                        C# table for TN+ (src/TNPlusRain.cs)
#   python rain_fix.py test                      in unicorn, both games, the three HD sizes, without a game
#   python rain_fix.py sum EN_IMAGE FR_IMAGE     the SHA-256 of the room (memory images, or parts of them from 0x1AB000)
# ============================================================
import hashlib
import struct
import sys

ROOM_SIZE = 600
# per game: the routine, the room, the canvas in use, the infrared switch
EXES = [dict(lang='English', at=0x2AFA5C, room=0x2C12EC, canvas=0x44B1A0, vision=0x35ADE0,
             sha='aeda88d69774c2aa0a287bfd8f6560484b86ee2db2e813354fe11483f380263e'),
        dict(lang='French', at=0x2AFA4C, room=0x2C1320, canvas=0x44B250, vision=0x35AE00,
             sha='646bf6aecbbb4e2689e23aae1490209740179e6a553029009d30034c48b4be9f')]
# the HD's own variables (hd720.py, hd_mod.py: V): the main view's canvas, the width of its picture in HD, the camera under way
HD = [dict(name='640x400 and 848x480', kx=2, tall=False, s_canvas=0x466174, w_cur=0x466184, svcur=None),
      dict(name='1280x720', kx=3, tall=True, s_canvas=0x466954, w_cur=0x466964, svcur=0x466A60)]
IR_RAIN, IR_SNOW = 209, 207                      # of the infrared's scale, 204 (hot) to 227, the same in every mission: as clear as a tree, over the ground's 215 to 226
SITES = 0x14, 0xD0                               # from the routine's start: "a table of colours: nothing", "a drop's place is known"
BACK = 0x1A, 0x157, 0x170                        # go on, next drop, the end

ASM = '''
infrared:
    cmp byte ptr [{vision}], 0
    je {end}
    jmp {go}

drop:
    push ecx
    push esi
    push ebp
    movsx ebx, word ptr [esp + 16]
    movsx edi, word ptr [esp + 12]
    movzx eax, byte ptr [ecx + 5]
    xor edx, edx
    cmp al, 2
    je point
    mov edx, [esi + eax*4]
point:
    movzx eax, byte ptr [esi + 9]
    cmp byte ptr [{vision}], 0
    je seen
    mov ax, {ir_rain}
    cmp dword ptr [esi], 0
    je seen
    mov al, {ir_snow}
seen:
    movsx ebp, word ptr [esi + 0x2E]
    movsx ecx, word ptr [esi + 0x2A]
    sub ebp, ecx
    push 1
    pop ecx
    mov esi, [{canvas}]
    cmp esi, [{s_canvas}]
    jne other
    push eax
    movzx eax, word ptr [esi + 8]
    cmp eax, [{w_cur}]
    pop eax
    jne scaled
    mov cl, {kx}
    jmp scaled
other:
{cameras}
scaled:
    imul ebp, ecx
    call shape
    sub ebx, ebp
    call shape
    lea ebx, [ebx + ebp*2]
    call shape
    pop ebp
    pop esi
    pop ecx
    jmp {next}

shape:
    cmp bx, [esi + 0x36]
    jge none
    push ebx
    add ebx, 12
    cmp bx, [esi + 0x2E]
    pop ebx
    jl none
    test edx, edx
    jz block
    pushad
    push 3
line:
    push ebx
    push 3
star:
    cmp byte ptr [edx], 0
    je hole
    test ah, ah
    jnz same
    mov al, [edx]
same:
    call block
hole:
    inc edx
    add ebx, ecx
    dec dword ptr [esp]
    jnz star
    pop ebx
    pop ebx
    inc edi
    dec dword ptr [esp]
    jnz line
    pop ebx
    popad
none:
    ret

block:
    pushad
    push 1
    pop edx
{tall}
row:
    cmp di, [esi + 0x32]
    jl gone
    cmp di, [esi + 0x3A]
    jge gone
    movzx ebp, word ptr [esi + 0xC]
    imul ebp, edi
    add ebp, [esi]
    push ebx
    push ecx
column:
    cmp bx, [esi + 0x2E]
    jl out
    cmp bx, [esi + 0x36]
    jge out
    mov [ebp + ebx], al
out:
    inc ebx
    dec ecx
    jnz column
    pop ecx
    pop ebx
gone:
    inc edi
    dec edx
    jnz row
    popad
    ret
'''
# the cockpit's cameras in HD (1280x720 only): 3 or 4 of our columns for one of the game's, in the camera's record
CAMERAS = '''    push eax
    mov eax, [{svcur}]
    test eax, eax
    jz nocam
    mov ecx, [eax + 40]
nocam:
    pop eax'''
# three of our lines for two of the game's
TALL = '''    cmp ecx, edx
    je row
    lea edi, [edi + edi*2]
    sar edi, 1
    inc edx'''


def build(x, h):
    """(code of the room, [the two jumps]) for that game in that HD size"""
    from keystone import Ks, KS_ARCH_X86, KS_MODE_32
    ks = Ks(KS_ARCH_X86, KS_MODE_32)
    n = {k: '%#x' % x[k] for k in ('canvas', 'vision')}
    n.update(s_canvas='%#x' % h['s_canvas'], w_cur='%#x' % h['w_cur'], kx=h['kx'], ir_rain=IR_RAIN + 256, ir_snow=IR_SNOW,
             go='%#x' % (x['at'] + BACK[0]), next='%#x' % (x['at'] + BACK[1]), end='%#x' % (x['at'] + BACK[2]),
             cameras=CAMERAS.format(svcur='%#x' % h['svcur']) if h['svcur'] else '', tall=TALL if h['tall'] else '')
    asm = ASM.format(**n); code = bytes(ks.asm(asm, x['room'])[0])
    drop = struct.unpack('<I', bytes(ks.asm(asm + '\n    mov eax, drop\n', x['room'])[0])[-4:])[0]
    assert len(code) <= ROOM_SIZE, len(code)
    a, b = x['at'] + SITES[0], x['at'] + SITES[1]
    return code, [b'\x0f\x85' + struct.pack('<i', x['room'] - a - 6), b'\xe9' + struct.pack('<i', drop - b - 5)]


OLD = [b'\x0f\x85' + struct.pack('<i', BACK[2] - SITES[0] - 6), bytes.fromhex('8a610580fc')]


def cs():
    q = lambda b: '"' + b.hex().upper() + '"'
    out = ['// Generated by tools/rain_fix.py (python rain_fix.py cs > ../src/TNPlusRain.cs): do not edit.',
           '// The rain and the snow in HD, as large as at 320x400, and in the infrared view. English then French exe: a routine of the game',
           '// that nothing calls, which takes our code (known by its length and SHA-256, no game code here), then two jumps to it.',
           '// New: per game, for 640x400 and 848x480, then for 1280x720.',
           'static class RainFix', '{',
           '    public const int SeenSize = %d;' % ROOM_SIZE,
           '    public static readonly string[] SeenSum = { %s };' % ', '.join('"%s"' % x['sha'] for x in EXES),
           '    public static readonly uint[][] At = { %s };' % ', '.join('new[] { %s }' % ', '.join('0x%XU' % a for a in (x['room'], x['at'] + SITES[0], x['at'] + SITES[1])) for x in EXES),
           '    public static readonly string[] Old = { null, %s };' % ', '.join(q(o) for o in OLD),
           '    public static readonly string[][][] New = {']
    for x in EXES:
        out.append('        new[] {')
        for h in HD:
            c, j = build(x, h); out.append('            new[] { %s }%s' % (', '.join([q(c)] + [q(y) for y in j]), ',' if h is HD[0] else ''))
        out.append('        }' + (',' if x is EXES[0] else ' };'))
    print('\r\n'.join(out + ['}']), end='\r\n')


def test():
    """the code alone, against a plain drawing in Python: every size, both games, drops and stars, in and out of the view"""
    import random
    from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_MEM_WRITE
    from unicorn import x86_const as R
    rnd = random.Random(7); BUF, CAN, SLOT, FLAKE, STACK, CAM, BMP = 0x600000, 0x500000, 0x500100, 0x500200, 0x5F0000, 0x500300, 0x500400
    n = 0
    for x in EXES:
        for h in HD:
            code, jumps = build(x, h); u = Uc(UC_ARCH_X86, UC_MODE_32); u.mem_map(0, 0x800000); u.mem_write(x['room'], code)
            for s, j in zip(SITES, jumps): u.mem_write(x['at'] + s, j)
            bad = []; u.hook_add(UC_HOOK_MEM_WRITE, lambda uc, t, a, z, v, _: bad.append(hex(a)) if not (STACK - 0x100 <= a < STACK + 16 or BUF <= a < BUF + W * H) else None)
            W = H = 0
            for k in range(600):
                view = rnd.choice(('main', 'plain', 'camera') if h['tall'] else ('main', 'plain')); ir = rnd.random() < .3; kind = rnd.choice((0, 1, 2)); snow = kind < 2 and rnd.random() < .7
                kx = {'main': h['kx'], 'plain': 1, 'camera': rnd.choice((3, 4))}[view]; ky = 1.5 if h['tall'] and view != 'plain' else 1
                W, H = 160 * kx, int(100 * ky); w = lambda a, *v: u.mem_write(a, struct.pack('<%dI' % len(v), *[z & 0xffffffff for z in v]))
                bmp = bytes(rnd.choice((0, 0, 29, 31)) for _ in range(9)); stars = [BMP, BMP + 9] if snow else [0, 0]; u.mem_write(BMP, bmp + bmp[::-1])
                clip = [rnd.choice((0, 5)), rnd.choice((0, 3)), W - rnd.choice((0, 7)), H - rnd.choice((0, 4))]
                u.mem_write(CAN, struct.pack('<IIHHH', BUF, 0, W, H, W)); u.mem_write(CAN + 0x2C, struct.pack('<4I', *[c << 16 for c in clip]))
                w(x['canvas'], CAN); w(h['s_canvas'], CAN if view != 'camera' else CAN + 4); w(h['w_cur'], W if view != 'plain' else W + 1)
                if h['svcur']: w(h['svcur'], CAM if view == 'camera' else 0); w(CAM + 40, kx)
                u.mem_write(x['vision'], bytes([ir])); span = 190; colour = 38
                u.mem_write(SLOT, struct.pack('<IIBB', *stars, 3, colour)); u.mem_write(SLOT + 0x2A, struct.pack('<4h', -15, -9, span - 15, 110)); u.mem_write(FLAKE, bytes(5) + bytes([kind]))
                X, Y = rnd.randrange(-20 * kx, W + 20 * kx), rnd.randrange(-9, 110)
                u.mem_write(BUF, bytes(W * H)); u.mem_write(STACK, struct.pack('<ii', Y, X))
                reg = {R.UC_X86_REG_ECX: FLAKE, R.UC_X86_REG_ESI: SLOT, R.UC_X86_REG_EBP: 0x1234, R.UC_X86_REG_ESP: STACK}
                for a, v in reg.items(): u.reg_write(a, v)
                u.emu_start(x['at'] + SITES[1], x['at'] + BACK[1], 0, 100000)
                assert u.reg_read(R.UC_X86_REG_EIP) == x['at'] + BACK[1] and all(u.reg_read(a) == v for a, v in reg.items()), 'registers'
                want = bytearray(W * H); star = (bmp, bmp[::-1])[kind] if snow else None; irc = IR_SNOW if snow or stars[0] else IR_RAIN
                for sx in (0, -span * kx, span * kx):
                    for r, c, v in [(i // 3, i % 3, v) for i, v in enumerate(star) if v] if star else [(0, 0, colour)]:
                        x0, y0 = X + sx + c * kx, int((Y + r) * ky // 1)
                        for yy in range(y0, y0 + (2 if ky > 1 else 1)):
                            for xx in range(x0, x0 + kx):
                                if clip[0] <= xx < clip[2] and clip[1] <= yy < clip[3]: want[yy * W + xx] = irc if ir else v
                assert bytes(u.mem_read(BUF, W * H)) == bytes(want), (x['lang'], h['name'], view, ir, kind, snow, X, Y); assert not bad, bad[:4]; n += 1
            for ir, to in ((0, BACK[2]), (1, BACK[0])):           # the first jump: taken when the view has a table of colours
                u.mem_write(x['vision'], bytes([ir])); u.reg_write(R.UC_X86_REG_EFLAGS, 2); u.emu_start(x['at'] + SITES[0], x['at'] + to, 0, 20); assert u.reg_read(R.UC_X86_REG_EIP) == x['at'] + to
            print('%-8s %-20s %d bytes of %d: ok' % (x['lang'], h['name'], len(code), ROOM_SIZE))
    print('%d drops and stars drawn like the plain drawing, nothing written elsewhere' % n)


if __name__ == '__main__':
    c = sys.argv[1] if len(sys.argv) > 1 else 'test'
    if c == 'cs': cs()
    elif c == 'sum':
        for f, x in zip(sys.argv[2:4], EXES):
            b = open(f, 'rb').read(); a = x['room'] - (0x1AB000 if len(b) < 0x400000 else 0); print(x['lang'], hashlib.sha256(b[a:a + ROOM_SIZE]).hexdigest())
            for s, o in zip(SITES, OLD): a = x['at'] + s - (0x1AB000 if len(b) < 0x400000 else 0); assert b[a:a + len(o)] == o or b[a] in (0x0f, 0xe9), b[a:a + 8].hex()
    else: test()
