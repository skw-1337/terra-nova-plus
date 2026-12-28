# The near ground's cells and corners in HD (all three displays), written again (EN 0x2AA398 and 0x2AE004, FR -0x10). Each picture lays
# about 2 800 cells and 3 100 corners, whatever the view. Each cell was one call that read back every 16-bit value it had just
# written; each corner went through 60 reads and writes of memory and one call.
#   - spans: the cells of a row of the ground, on its two sides and behind its middle. Position packed in one register, the
#     four corners' places in the map worked out together, five writes a cell.
#   - run: a line of corners (light, height, place seen from the eye, outside bits, point on the screen) in one loop, no call.
# Same cells and corners, in the same order, with the same values; the numbers a corner gets are the same.
# It lies on the game's own spans of 0x2AA398 (checked first, by SHA-256): no other memory is used.
# Written by TN+ with the HD patches, before the first mission (nothing of it has run yet). All of it or nothing.
#   python strips_fast.py EN_IMAGE FR_IMAGE      sizes; the bytes against memory images of a game prepared by TN+
#   python strips_fast.py cs                     writes ../src/TNPlusStrips.cs
import hashlib, os, struct, sys
from keystone import Ks, KS_ARCH_X86, KS_MODE_32

ks = Ks(KS_ARCH_X86, KS_MODE_32)
ROOM, ROOM_END = 0x2AA8C4, 0x2AAF3D                       # the three spans of a row: replaced whole
INIT, RUNA, RUNB = 0x2AA52B, 0x2AF15E, 0x2AF34C           # five bytes each: jumps to ours
# what our code relies on, seen when the game has just started: (first, last + 1)
SEEN = ((0x2AA513, 0x2AAF8A), (0x2AE598, 0x2AF4C9), (0x2ADF58, 0x2ADFD3), (0x2B1218, 0x2B12B4))

# ---- slots of the frame of 0x2AA398 that only the replaced code used
P0, BASE, TAB, TEND, TP, G, SCNT, SECX, SEDI, KN, BN, CN, NOW = 0x90, 0x88, 0xB4, 0xA4, 0x1C, 0xA0, 0x8C, 0x94, 0xA8, 0xBC, 0x18, 0x10, 0x04
BS, CS = (0x84, 0xAC, 0x14), (0xB0, 0xB8, 0x98)           # step from a column to the next, from a cell to the next: y << 16 | x
K, SP = (0x78, 0x80, 0x7C), (0x40, 0x44, 0x3C)            # first column still to do, the columns' own limits


def pack(y, x, to): return '''
    mov eax, %s
    shl eax, 16
    add eax, %s
    mov dword ptr [esp+%d], eax''' % (y if y in ('ecx', 'edi') else 'dword ptr [esp+%d]' % y, x if x in ('ecx', 'edi') else 'dword ptr [esp+%d]' % x, to)


INIT_SRC = 'init:' + pack(0x54, 0x58, P0) + pack(0x70, 0x64, BS[0]) + pack(0x20, 0x24, CS[0]) + pack(0x6C, 0x68, BS[1]) + pack(0x2C, 0x30, CS[1]) + pack(0x74, 0x60, BS[2]) + pack('edi', 'ecx', CS[2]) + '''
    mov dword ptr [esp+{SECX}], ecx
    mov dword ptr [esp+{SEDI}], edi
    mov eax, 8
    jmp {INIT5}
'''

SPANS_HEAD = '''
spans:
    mov dword ptr [esp+{SCNT}], esi
    movzx eax, byte ptr [esp+0xc]
    shl eax, 24
    mov dword ptr [esp+{G}], eax
    mov eax, dword ptr [{v438c0c}]
    add eax, dword ptr [esp+0x50]
    mov eax, dword ptr [eax]
    mov dword ptr [esp+{TAB}], eax
    mov ecx, dword ptr [esp+0x9c]
    lea eax, [eax+ecx*2]
    mov dword ptr [esp+{TEND}], eax
    mov edi, dword ptr [esp]
'''


def side(n):
    guard = '' if n == 0 else '''
    mov eax, dword ptr [esp+0x5c]
    mov ecx, dword ptr [esp+0x9c]
    cmp ecx, dword ptr [eax+%d]
    jae done%d''' % ((0, 0x34, 0x38)[n], n)
    return '\nside%d:' % n + guard + '''
    mov ecx, dword ptr [esp+%d]
    cmp ecx, dword ptr [esp+0x9c]
    ja done%d
    mov dword ptr [esp+{KN}], ecx
    mov dword ptr [esp+{NOW}], %d
    mov esi, dword ptr [esp+%d]
    lea esi, [esi+ecx*8]
    mov eax, dword ptr [esp+%d]
    mov dword ptr [esp+{CN}], eax
    mov eax, dword ptr [esp+%d]
    jmp span
back%d:
    mov eax, dword ptr [esp+{KN}]
    mov dword ptr [esp+%d], eax
done%d:''' % (K[n], n, n, SP[n], CS[n], BS[n], n, K[n], n)


SPAN = '''
span:
    mov dword ptr [esp+{BN}], eax
    imul eax, ecx
    add eax, dword ptr [esp+{P0}]
    mov dword ptr [esp+{BASE}], eax
    mov ebp, dword ptr [esp+{TAB}]
    lea ebp, [ebp+ecx*2-2]
s_next:
    movzx ecx, word ptr [ebp]
    movzx eax, cl
    movzx ecx, ch
    mov edx, dword ptr [esi+4]
    mov ebx, dword ptr [esi]
    cmp ebx, eax
    jge s_a
    mov ebx, eax
s_a:
    cmp ecx, edx
    jle s_b
    mov ecx, edx
s_b:
    cmp ebx, ecx
    jl s_go
    cmp eax, edx
    jl s_skip
    lea edx, [ebp+4]
    sub edx, dword ptr [esp+{TAB}]
    shr edx, 1
    mov dword ptr [esp+{KN}], edx
    jmp s_skip
s_go:
    cmp ecx, edx
    jne s_c
    lea edx, [ebp+4]
    sub edx, dword ptr [esp+{TAB}]
    shr edx, 1
    mov dword ptr [esp+{KN}], edx
s_c:
    mov dword ptr [esp+{TP}], ebp
    mov ebp, ecx
    sub ebp, ebx
    mov eax, dword ptr [esp+{CN}]
    imul eax, ebx
    mov ebx, dword ptr [esp+{BASE}]
    add eax, ebx
    add ebx, dword ptr [esp+{BN}]
    mov dword ptr [esp+{BASE}], ebx
s_cell:
    lea edx, [eax+0x7dff7dff]
    or edx, eax
    test edx, 0x80008000
    jne out
    mov dword ptr [edi], 0
    mov dword ptr [edi+0x10], eax
    mov edx, eax
    shr edx, 9
    and edx, 0x3f80
    mov ecx, edx
    shl ecx, 16
    or edx, ecx
    mov ecx, eax
    and ecx, 0x7f
    lea ebx, [eax+1]
    and ebx, 0x7f
    shl ebx, 16
    or ebx, ecx
    mov ecx, ebx
    or ecx, edx
    mov dword ptr [edi+0x14], ecx
    lea edx, [edx+0x800080]
    and edx, 0x3f803f80
    rol ebx, 16
    or ebx, edx
    mov dword ptr [edi+0x18], ebx
    mov ecx, dword ptr [esp+{G}]
    mov dword ptr [edi+0x1c], ecx
    add eax, dword ptr [esp+{CN}]
    lea edi, [edi+0x20]
    dec ebp
    jne s_cell
    mov ebp, dword ptr [esp+{TP}]
s_skip:
    lea esi, [esi+8]
    lea ebp, [ebp+2]
    cmp ebp, dword ptr [esp+{TEND}]
    jb s_next
    mov eax, dword ptr [esp+{NOW}]
    cmp eax, 1
    jb back0
    je back1
    jmp back2
'''


SPANS_END = '''
    mov dword ptr [esp], edi
    mov ecx, dword ptr [esp+{SECX}]
    mov edi, dword ptr [esp+{SEDI}]
    jmp {ROWEND}
out:
    mov esi, edi
    sub esi, dword ptr [esp]
    shr esi, 5
    add esi, dword ptr [esp+{SCNT}]
    mov dword ptr [esp], edi
    jmp {ABORT}
'''

# ---- slots of the frame of 0x2AE004 that its earlier loops used and nobody reads any more
IDX, DX, DY, DZ, STR, STEP, WRAP, STOP, END, SIDE, CELL0, V0 = 0xF4, 0x118, 0x10C, 0x104, 0xEC, 0x64, 0x60, 0x5C, 0xD0, 0xD4, 0x80, 0x84
X, Y, Z = 0x114, 0x108, 0x100
# away from the start of the line (A), back from it (B)
RUN_SRC = '''
runa:
    sub edi, eax
    inc edi
    mov dword ptr [esp+{Y}], ebp
    mov eax, dword ptr [esp+0x4c]
    mov dword ptr [esp+{DX}], eax
    mov eax, dword ptr [esp+0x48]
    mov dword ptr [esp+{DY}], eax
    mov eax, dword ptr [esp+0x44]
    mov dword ptr [esp+{DZ}], eax
    mov eax, dword ptr [esp+0xc8]
    mov dword ptr [esp+{STR}], eax
    mov dword ptr [esp+{SIDE}], 0
    mov ebp, dword ptr [esp+0xf8]
    mov edx, dword ptr [esp+4]
    mov eax, dword ptr [esp+0x1c]
    mov dword ptr [esp+{IDX}], ecx
    mov ecx, dword ptr [esp+0x18]
    jmp run
runb:
    mov edi, dword ptr [esp+0x11c]
    dec edi
    mov eax, dword ptr [esp+0x110]
    mov dword ptr [esp+{X}], eax
    mov eax, dword ptr [esp+0xfc]
    mov dword ptr [esp+{Z}], eax
    mov eax, dword ptr [esp+0x4c]
    neg eax
    mov dword ptr [esp+{DX}], eax
    mov eax, dword ptr [esp+0x48]
    neg eax
    mov dword ptr [esp+{DY}], eax
    mov eax, dword ptr [esp+0x44]
    neg eax
    mov dword ptr [esp+{DZ}], eax
    mov eax, dword ptr [esp+0xc8]
    neg eax
    mov dword ptr [esp+{STR}], eax
    mov dword ptr [esp+{SIDE}], 1
    mov edx, dword ptr [esp]
    mov dword ptr [esp+{IDX}], ecx
    mov ecx, dword ptr [esp+0x18]
    neg ecx
    mov eax, dword ptr [esp+0x1c]
    neg eax
run:
    and ebp, 0x7f
    and edx, 0x7f
    mov dword ptr [esp+{CELL0}], esi
    mov dword ptr [esp+{V0}], ebx
    lea edi, [edi+edi*2]
    mov esi, edi
    lea edi, [edi+edi*2]
    lea edi, [esi+edi*4]
    add edi, ebx
    mov dword ptr [esp+{END}], edi
    test eax, eax
    je r_y
    mov esi, ebp
    shl edx, 7
    or ebp, edx
    lea edx, [eax*4]
    jmp r_1
r_y:
    mov esi, edx
    shl edx, 7
    or ebp, edx
    mov eax, ecx
    mov edx, ecx
    shl edx, 9
r_1:
    mov dword ptr [esp+{STEP}], edx
    mov ecx, edx
    shl ecx, 7
    neg ecx
    mov dword ptr [esp+{WRAP}], ecx
    mov ecx, dword ptr [{v438c34}]
    lea ebp, [ecx+ebp*4]
    test eax, eax
    jl r_2
    xor esi, 0x7f
r_2:
    lea esi, [esi+esi*2]
    mov ecx, esi
    lea esi, [esi+esi*2]
    lea esi, [ecx+esi*4]
    add esi, ebx
    cmp esi, edi
    jb r_3
    mov esi, edi
r_3:
    mov dword ptr [esp+{STOP}], esi
    mov esi, dword ptr [esp+{CELL0}]
    jmp r_test
r_seen:
    mov eax, ecx
    mov edx, ecx
    sar edx, 16
    shl eax, 16
    idiv edi
    lea eax, [eax+0x10000]
    imul eax, dword ptr [{v41ebd4}]
    mov dword ptr [ebx], eax
    mov eax, dword ptr [ebx+0x1c]
    mov edx, eax
    sar edx, 16
    shl eax, 16
    idiv edi
    lea eax, [eax+0x10000]
    imul eax, dword ptr [{v41ebd8}]
    mov dword ptr [ebx+4], eax
    mov eax, 0xd00
r_put:
    mov word ptr [ebx+0x24], ax
    lea ebx, [ebx+0x27]
r_test:
    cmp ebx, dword ptr [esp+{STOP}]
    jae r_stop
r_loop:
    add esi, dword ptr [esp+{STR}]
    add ebp, dword ptr [esp+{STEP}]
    mov eax, dword ptr [esp+{IDX}]
    mov dword ptr [ebp], eax
    inc eax
    mov dword ptr [esp+{IDX}], eax
    mov edi, dword ptr [esi]
    mov eax, edi
    shl eax, 10
    and eax, 0xe0000
    xor eax, 0xf8000
    mov dword ptr [ebx+0x14], eax
    mov eax, edi
    shr eax, 10
    and eax, 3
    mov byte ptr [ebx+0x26], al
    shl edi, 8
    sar edi, 20
    mov ecx, dword ptr [esp+{X}]
    add ecx, dword ptr [esp+{DX}]
    mov dword ptr [esp+{X}], ecx
    mov eax, dword ptr [{v41eb96}]
    imul eax, edi
    add ecx, eax
    mov dword ptr [ebx+0x18], ecx
    mov edx, dword ptr [esp+{Y}]
    add edx, dword ptr [esp+{DY}]
    mov dword ptr [esp+{Y}], edx
    mov eax, dword ptr [{v41eba2}]
    imul eax, edi
    add edx, eax
    mov dword ptr [ebx+0x1c], edx
    mov eax, dword ptr [esp+{Z}]
    add eax, dword ptr [esp+{DZ}]
    mov dword ptr [esp+{Z}], eax
    imul edi, dword ptr [{v41ebae}]
    add edi, eax
    mov dword ptr [ebx+0x20], edi
    mov eax, edi
    shr eax, 24
    and eax, 0x80
    cmp ecx, edi
    jle r_4
    or eax, 2
    neg edi
    jmp r_5
r_4:
    neg edi
    cmp edi, ecx
    jl r_5
    or eax, 1
r_5:
    cmp edi, edx
    jl r_6
    neg edi
    cmp edx, edi
    jge r_7
    or eax, 0x508
    jmp r_put
r_6:
    neg edi
    cmp edx, edi
    jge r_7
    test eax, eax
    je r_seen
    or eax, 0x500
    jmp r_put
r_7:
    or eax, 0x504
    jmp r_put
r_stop:
    mov eax, dword ptr [esp+{END}]
    cmp ebx, eax
    jae r_end
    mov dword ptr [esp+{STOP}], eax
    add ebp, dword ptr [esp+{WRAP}]
    jmp r_loop
r_end:
    cmp byte ptr [esp+0x12c], 0
    jne r_ir
r_out:
    mov ecx, dword ptr [esp+{IDX}]
    cmp dword ptr [esp+{SIDE}], 0
    je {RUNA_END}
    jmp {RUNB_END}
r_ir:
    mov esi, dword ptr [esp+{CELL0}]
    mov edi, dword ptr [esp+{V0}]
r_ir1:
    add esi, dword ptr [esp+{STR}]
    mov eax, esi
    mov edx, edi
    mov cl, byte ptr [edi+0x25]
    call {COLOURS}
    and cl, 8
    or byte ptr [edi+0x25], cl
    lea edi, [edi+0x27]
    cmp edi, ebx
    jb r_ir1
    jmp r_out
'''


def keys(fr):
    c = -0x10 if fr else 0; d = 0xB0 if fr else 0
    return dict({k: v for k, v in globals().items() if isinstance(v, int)},
                INIT5=hex(INIT + 5 + c), ROWEND=hex(0x2AAF3D + c), ABORT=hex(0x2AAF8A + c), RUNA_END=hex(0x2AF296 + c), RUNB_END=hex(0x2AF47B + c), COLOURS=hex(0x2ADF58 + c),
                **{'v%x' % a: hex(a + d) for a in (0x438C0C, 0x438C34, 0x41EB96, 0x41EBA2, 0x41EBAE, 0x41EBD4, 0x41EBD8)})


def source(): return SPANS_HEAD + side(0) + side(1) + side(2) + SPANS_END + SPAN + INIT_SRC + RUN_SRC


def build(fr):
    """(address, code, {name: address of init, runa, runb})"""
    k = keys(fr); at = ROOM + (-0x10 if fr else 0); src = source(); go = lambda t: bytes(ks.asm(t.format(**k), at)[0])
    code = go(src); at_of = {}
    for n in ('init', 'runa', 'runb'):                     # a label's place: that of the jump that would go to it, put at the end
        j = bytes(ks.asm((src + '\n.byte 0xe9\n.long %s - . - 4\n' % n).format(**k), at)[0]); at_of[n] = at + len(j) + struct.unpack('<i', j[-4:])[0]; assert j[:-5] == code
    assert len(code) <= ROOM_END - ROOM, (len(code), ROOM_END - ROOM)
    return at, code, at_of


# the SHA-256 of the pieces of SEEN in the game (English, French) once its file has been prepared for the long ground: never the bytes
WAS = (('77507e85c6fb1dee5b4a256e7879a26be3b886c369daa6f8e5d251d0c659fbe5', 'cb2e69e4f1189afd7e84b0f35c7649ac2a3483f5a1268f9f1aab2c16d6fa2489',
        '0a790e841a07adfe1dca3dfde488fe0a102c39892342693c954ea88a19756d37', 'b64d547d68575931175dc49e77ef57482a9c10951d452f6ffbbbc90815f878a7'),
       ('998dd5701e5b25eee22fb6df959075bd6c778bd850b23943808d1a701e9eeded', '6361c3c746e9a20c42959feb6bd7ba9ee0c4c21cf5162d6e3702e9b202fb3a9c',
        '7137b8ee5cf3e650ddc9cd523cd07f0e5ade06f49117fee8eaabba47d8e6f9c6', 'dc78cbca81a562907da10a278361c64495b1f4acc3308b3077031c710b80963d'))


def patches(fr):
    """[(address, new bytes)]"""
    c = -0x10 if fr else 0; at, code, e = build(fr)
    return [(at, code + b'\xcc' * (ROOM_END - ROOM - len(code)))] + [(a + c, b'\xe9' + struct.pack('<i', e[n] - a - c - 5)) for a, n in ((INIT, 'init'), (RUNA, 'runa'), (RUNB, 'runb'))]


def shas(read, fr): c = -0x10 if fr else 0; return tuple(hashlib.sha256(read(a + c, b - a)).hexdigest() for a, b in SEEN)


CS_TEXT = '''// Generated by tools/strips_fast.py (python strips_fast.py cs): do not edit.
// The near ground's cells and corners (HD), written over the game's own spans at the menu. Ours only, no game code in it:
// what must be there before is known by its SHA-256. Each table: French, then English.
static class StripsFast
{
%s}
'''


def cs():
    P = [patches(True), patches(False)]; L = lambda f: ', '.join('new uint[] { %s }' % ', '.join('0x%X' % x for x in f(i)) for i in (1, 0))
    s = '    public static readonly uint[][] SeenAt = { %s };      // the game code it relies on or replaces\n' % L(lambda fr: [a - 0x10 * fr for a, b in SEEN])
    s += '    public static readonly int[] SeenSize = { %s };\n' % ', '.join(str(b - a) for a, b in SEEN)
    s += '    public static readonly string[][] SeenSum = {\n%s    };\n' % ''.join('        new[] { %s },\n' % ',\n                '.join('"%s"' % x for x in WAS[fr]) for fr in (1, 0))
    s += '    public static readonly uint[][] At = { %s };      // the code, then the three jumps to it\n' % L(lambda fr: [a for a, b in P[1 - fr]])
    s += '    public static readonly string[][] New = {\n'
    for p in P:
        s += '        new[] {\n'
        for a, b in p: h = b.hex().upper(); s += '            ' + ' +\n            '.join('"%s"' % h[i:i + 200] for i in range(0, len(h), 200)) + ',\n'
        s += '        },\n'
    s += '    };\n'
    f = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'TNPlusStrips.cs'); open(f, 'w', encoding='utf-8', newline='\r\n').write(CS_TEXT % s); print('written', f)


if __name__ == '__main__':
    if sys.argv[1] == 'cs': cs(); sys.exit()
    for img, fr in ((sys.argv[1], False), (sys.argv[2], True)):
        b = open(img, 'rb').read(); at, code, e = build(fr); s = shas(lambda a, n: b[a:a + n], fr)
        print('FR' if fr else 'EN', '%d of %d bytes' % (len(code), ROOM_END - ROOM), {n: hex(a) for n, a in e.items()}, 'known' if s == WAS[fr] else s)
