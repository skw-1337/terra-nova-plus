# The small frame counter, top right, where the 1280x720 code (hd720.py, which has its own) is not:
#  - HD 640x400 and 848x480: asm(), included by hd_mod.py;
#  - 320x400 and 320x200 without the HD: low(), two calls of the game that go through a routine of ours, in a routine of the game
#    that nothing calls (free_rooms.py), so an executable nobody prepared has the room too.
# TN+ counts the 3D pictures (FpsCounter in TNPlus.cs) and writes the number and its colour twice a second; 0 hides it.
# Drawn into the row, or into the game's picture, before that goes to the screen, never on the screen itself: no moment without
# the digits, so no flicker. The game's own picture gets its points back once copied.
#   python fps_counter.py cs                      writes ../src/TNPlusCounter.cs
#   python fps_counter.py EN_IMAGE FR_IMAGE       looks at the places of low() in memory images (RAM 0x1AB000-0x470000) of the game
#   python fps_counter.py test EN_IMAGE FR_IMAGE [PICTURES]    every display and both games, in unicorn
import hashlib, json, os, struct, sys
from keystone import Ks, KS_ARCH_X86, KS_MODE_32

HERE = os.path.dirname(os.path.abspath(__file__))
ROW, ROWS = 3, 7                                  # its rows of the game's 400 (848x480 shows one in five twice: the third one)

# 4 x 7, one letter a point: the HD displays
TALL = ('.##.#..##..##..##..##..#.##.', '..#..##...#...#...#...#..###', '.##.#..#...#..#..#..#...####', '###....#...#.##....#...####.', '...#..##.#.##..#####...#...#',
        '#####...###....#...##..#.##.', '.##.#...#...###.#..##..#.##.', '####...#..#...#..#...#...#..', '.##.#..##..#.##.#..##..#.##.', '.##.#..##..#.###...#...#.##.')
# 3 x 5, those of 1280x720: 320 points wide. With 400 rows the second and the fourth are drawn twice
SMALL = ('####.##.##.####', '.#.##..#..#.###', '###..#####..###', '###..####..####', '#.##.####..#..#', '####..###..####', '####..####.####', '###..#..#..#..#', '####.#####.####', '####.####..####')


def bits(glyph): return sum(1 << i for i, c in enumerate(glyph) if c == '#')


def put(data, at):
    """the digits, in the HD code's data"""
    assert all(len(g) == 28 for g in TALL)
    for i, g in enumerate(TALL): struct.pack_into('<I', data, at + 4 * i, bits(g))


def asm(v, font, dirty, wide, outrow):
    """v: name of a variable of the HD code -> its address; dirty: its byte a row, "the game changed it"; wide: 848, or 0"""
    end = f'''
fps_row:
    mov edi, {outrow + 640 - 8:#x}
'''
    if wide: end = f'''
fps_wide:
    cmp dword ptr [{v('FPSV')}], 0
    je stretch_row
    mov eax, dword ptr [{v('ROWN')}]
    sub eax, {ROW}
    cmp eax, {ROWS}
    jae stretch_row
    push ebx
    mov ebx, dword ptr [{v('HBUF')}]
    add ebx, {wide * 400}
    call stretch_row
    lea edi, [ebx+{wide - 9}]
    mov esi, ebx
    call fps_at
    pop ebx
    mov edi, ebx
    mov ecx, {wide // 4}
    rep movsd dword ptr es:[edi], dword ptr [esi]
    ret
''' + end                                         # (the row is made in the margin under the 3D picture: used by nobody by then, and there since a number is)
    return f'''
fps_mark:
    mov eax, dword ptr [{v('FPSCOL')}]
    shl eax, 16
    add eax, dword ptr [{v('FPSV')}]
    xor ecx, ecx
    cmp eax, dword ptr [{v('FPSL')}]
    je fk_set
    mov dword ptr [{v('FPSL')}], eax
    mov eax, 0x1010101
    mov dword ptr [{dirty + ROW:#x}], eax
    mov dword ptr [{dirty + ROW + ROWS - 4:#x}], eax
    inc ecx
fk_set:
    mov dword ptr [{v('FPSD')}], ecx
    ret
{end}
fps_at:
    mov ecx, dword ptr [{v('ROWN')}]
    sub ecx, {ROW}
    cmp ecx, {ROWS}
    jae fa_ret
    shl ecx, 2
    mov eax, dword ptr [{v('FPSV')}]
    mov ebp, 10
    test eax, eax
    jz fa_ret
fa_dig:
    xor edx, edx
    div ebp
    mov ebx, dword ptr [edx*4+{font:#x}]
    shr ebx, cl
    mov dl, byte ptr [{v('FPSCOL')}]
    mov dh, 4
fa_px:
    shr ebx, 1
    jnc fa_no
    mov byte ptr [edi], dl
fa_no:
    inc edi
    dec dh
    jnz fa_px
    sub edi, 9
    test eax, eax
    jnz fa_dig
fa_ret:
    ret
'''



# ---- without the HD ------------------------------------------------------------------------------------------------------
# The game draws its picture in memory and copies to the screen what changed (0x26282C): the whole 3D view each time, the rest
# now and then. Our call takes that one's place: the digits are drawn in the picture, the game copies, its points come back. When
# the number is written again (twice a second) that corner is copied too, for it may lie outside the 3D view: put on the game's own
# list of places to copy (0x2E5EF0), then its list copied (0x2E62B4), as its boxes do, so the mouse pointer over it is kept.
ROOM = (0x2BBCA4, 0x2BBCC0, 790)                  # English, French, bytes: a routine nothing calls
ROOM_WAS = ('2a1e21329161a1ce6d9379ddefa1acc232e3548ea8311a0900e8b7f93837492f', 'ada8ba5ff6715dd9ee0ef53d9560ee2702db83ca0f05da7fb6546e1f259ac26b')                 # its SHA-256, never its bytes
# French addresses: after the 3D view (cmp byte [ebp+0x2c],0 / je / call), the copy to the screen
VIEW_AT, VIEW_OLD = 0x29E80C, bytes.fromhex('807d2c007405e8b5e90000')
COPY_AT, COPY_OLD = 0x261FE4, bytes.fromhex('e843080000')
VARS = 12                                         # the room begins with: the number, the 3D pictures counted, what is on the screen
FIXED = {0x2AD1CC: 0x2AD1DC, 0x2E5EF0: 0x2E5DB0, 0x2E62B4: 0x2E6174, 0x2EAD10: 0x2EAB30}


def english():
    m = {int(k, 16): int(x, 16) for k, x in json.load(open(os.path.join(HERE, 'port_en.json'))).items() if x}
    m.update(FIXED); return m


LOW = """
picture:
    cmp byte ptr [ebp+0x2c], 0
    je pi_n
    call 0x2ad1cc
pi_n:
    cmp ebp, 0x38fbd4
    jne pi_ret
    inc dword ptr [{count}]
pi_ret:
    ret

copy:
    pushad
    mov ebp, dword ptr [{number}]
    test bp, bp
    jnz co_a
    xor ebp, ebp
co_a:
    mov eax, ebp
    or eax, dword ptr [{shown}]
    jz co_plain
    mov eax, dword ptr [0x44706c]
    mov esi, {tall}
    cmp eax, 0x1900140
    je co_box
    mov esi, {small}
    cmp eax, 0xc80140
    je co_box
co_plain:
    popad
    jmp 0x26282c
co_box:
    cld
    movzx ebx, word ptr [0x447034]
    movzx edx, word ptr [esi+2]
    imul edx, ebx
    add edx, dword ptr [0x447028]
    add edx, {x0}
    sub esp, {under}
    mov edi, esp
    push esi
    mov ecx, dword ptr [esi+8]
    mov esi, edx
co_save:
    movsd dword ptr es:[edi], dword ptr [esi]
    movsd dword ptr es:[edi], dword ptr [esi]
    movsd dword ptr es:[edi], dword ptr [esi]
    movsd dword ptr es:[edi], dword ptr [esi]
    lea esi, [esi+ebx-16]
    dec ecx
    jnz co_save
    pop esi
    push edx
    movzx eax, bp
    test eax, eax
    jz co_drawn
    lea edi, [edx+11]
co_digit:
    xor edx, edx
    mov ecx, 10
    div ecx
    push eax
    push edi
    shl edx, 2
    add edx, dword ptr [esi+12]
    mov edx, dword ptr [edx]
    mov ecx, dword ptr [esi+8]
    mov eax, ebp
    shr eax, 24
co_row:
    shr edx, 1
    jnc co_1
    mov byte ptr [edi], al
co_1:
    shr edx, 1
    jnc co_2
    mov byte ptr [edi+1], al
co_2:
    shr edx, 1
    jnc co_3
    mov byte ptr [edi+2], al
co_3:
    add edi, ebx
    dec ecx
    jnz co_row
    pop edi
    pop eax
    sub edi, 4
    test eax, eax
    jnz co_digit
co_drawn:
    cmp ebp, dword ptr [{shown}]
    je co_game
    mov dword ptr [{shown}], ebp
    push dword ptr [0x44b250]
    mov eax, esi
    call 0x2e5ef0
    call 0x2e62b4
    pop eax
    call 0x2ead10
co_game:
    call 0x26282c
    pop edi
    mov ecx, dword ptr [esi+8]
    mov esi, esp
co_put:
    movsd dword ptr es:[edi], dword ptr [esi]
    movsd dword ptr es:[edi], dword ptr [esi]
    movsd dword ptr es:[edi], dword ptr [esi]
    movsd dword ptr es:[edi], dword ptr [esi]
    lea edi, [edi+ebx-16]
    dec ecx
    jnz co_put
    add esp, {under}
    popad
    ret
"""


def low(fr):
    """[(address, bytes)]: the room, then the two calls of the game that go through it"""
    import re
    en = english(); at = ROOM[fr]; h = lambda a: a if fr else en.get(a, a - 0xB0 if a >= 0x360000 else 0)
    # a screen's record: the corner (left, top, right, bottom), its rows, the address of its digits
    recs = at + VARS; fonts = recs + 32; data = bytearray(VARS)
    fonts += -fonts % 4
    for y, n, f in ((3, 7, fonts), (2, 5, fonts + 40)): data += struct.pack('<4HII', 304, y, 320, y + n, n, f)
    data += bytes(fonts - at - len(data))
    for g in SMALL: data += struct.pack('<I', bits(g[:6] + g[3:12] + g[9:]))
    for g in SMALL: data += struct.pack('<I', bits(g))
    text = LOW.format(number=hex(at), count=hex(at + 4), shown=hex(at + 8), tall=hex(recs), small=hex(recs + 16), x0=304, under=16 * 7)
    own = set(range(at, at + ROOM[2]))
    text = re.sub(r'0x[0-9a-fA-F]{5,6}\b', lambda m: m.group() if int(m.group(), 16) in own or m.group() in ('0xc80140',) else hex(h(int(m.group(), 16))), text)
    assert '0x0' not in re.findall(r'0x[0-9a-f]+', text)
    ks = Ks(KS_ARCH_X86, KS_MODE_32); start = at + len(data); code = bytes(ks.asm(text, start)[0])
    second = start + len(bytes(ks.asm(text.split('\ncopy:\n')[0], start)[0]))
    assert len(data) + len(code) <= ROOM[2], len(data) + len(code)
    call = lambda a, to, n: b'\xe8' + struct.pack('<i', to - a - 5) + b'\x90' * (n - 5)
    v, c = h(VIEW_AT), h(COPY_AT)
    return [(at, bytes(data) + code), (v, call(v, start, len(VIEW_OLD))), (c, call(c, second, len(COPY_OLD)))]


def cs():
    x = lambda b: b.hex().upper(); two = [low(fr) for fr in (0, 1)]
    long = lambda s: ' +\n            '.join('"%s"' % s[i:i + 200] for i in range(0, len(s), 200))
    return """// Generated by tools/fps_counter.py (python fps_counter.py cs): do not edit.
// The frame counter in 320x400 and 320x200, without the HD (TryCounter): a routine of ours in one of the game's that nothing calls,
// known by its SHA-256, then the two calls that go through it. Each table: English, then French.
static class CounterLow
{
    public const int Vars = %d;                  // the room begins with: the number, the 3D pictures counted, what is on the screen
    public static readonly string[] RoomSum = { %s };
    public static readonly string[] Old = { "%s", "%s" };        // the two calls, the same in both games
    public static readonly uint[][] At = { %s };
    public static readonly string[][] New = {
%s    };
}
""" % (VARS, ', '.join('"%s"' % s for s in ROOM_WAS), x(VIEW_OLD), x(COPY_OLD), ', '.join('new uint[] { %s }' % ', '.join('0x%X' % a for a, b in p) for p in two),
       ''.join('        new[] {\n%s        },\n' % ''.join('            %s,\n' % long(x(b)) for a, b in p) for p in two))


def room_sum(read, fr):
    a, n = ROOM[fr], len(low(fr)[0][1]); return hashlib.sha256(read(a, n)).hexdigest()


if __name__ == '__main__':
    a = sys.argv[1:]
    if a[:1] == ['cs']:
        p = os.path.join(HERE, '..', 'src', 'TNPlusCounter.cs'); open(p, 'w', encoding='utf-8', newline='\r\n').write(cs()); print('written', p, [len(low(f)[0][1]) for f in (0, 1)])
    elif a[:1] == ['test']:
        import fps_counter_test; sys.exit(fps_counter_test.main(a[1:]))
    elif len(a) == 2:
        for fr, f in enumerate(a):
            b = open(f, 'rb').read(); rd = lambda at, n: b[at - 0x1AB000:at - 0x1AB000 + n]; p = low(fr)
            print('FR' if fr else 'EN', 'room', room_sum(rd, fr), room_sum(rd, fr) == ROOM_WAS[fr], '| calls', rd(p[1][0], 11) == VIEW_OLD, rd(p[2][0], 5) == COPY_OLD, '| %d bytes' % len(p[0][1]))
