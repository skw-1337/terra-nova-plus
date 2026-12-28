# The walk over the far hills, written again, in every HD mode (hd720.py, hd_mod.py: the view's width and tables are read from
# the game, so the code is the same) (EN 0x2B4A70, 0x2B4B6C, 0x2B4C78, 0x2B4D88: one routine a side
# of a ring, FR -0x10). For each point of the side the game called the step 0x2B4428 (30 globals read and written), the
# projection 0x2B2930, the horizon test 0x2B4780, then went through the same tests again: about 12 000 times a picture,
# most of them for points hidden by the hills in front. Here the four sides share one loop: the running sums stay in
# registers, a hidden point takes 4 blocks and no call, and what the game kept up to date at every point is worked out
# only when a point is seen (or beside an object, 'near' rings). The segment
# routines (0x2B3E9C, 0x2AC19C) and the objects' quick test (0x2B44FC) are in line too. Same points, same order, same calls
# to the column routine 0x2B29B0 and to the objects' test 0x2A13B8, with the same values.
# It lies on the four routines themselves and on three they called (1908 bytes, checked first): no other memory is used.
# Written by TN+ with the other HD patches, before the first mission (nothing of it has run yet).
# Left out: the wire frame of 0x42880C (nothing in the game sets it) and a few globals read nowhere else.
#   python hills_fast.py EN_IMAGE FR_IMAGE      sizes; the bytes against memory images (RAM from 0) of a game without the HD
import hashlib, struct, sys
from keystone import Ks, KS_ARCH_X86, KS_MODE_32

ks = Ks(KS_ARCH_X86, KS_MODE_32)
LOW = 0x20                                                  # the French game's low data (0x35....)
START, END = 0x2B4A70, 0x2B4E8A
CALLS = (0x2B4F56, 0x2B4F5F, 0x2B4FBB, 0x2B4FC4)          # their only callers, in the order of the sides
SIDES = (0x2B4A70, 0x2B4B6C, 0x2B4C78, 0x2B4D88)
N, T, BIAS, DP, BN, LP, N0, RS, A84, A88, OFFT, Q, BX, CX, XI, SIZE = range(0, 64, 4)

SRC = '''
side1:
    push ecx
    xor ecx, ecx
    jmp in_up
side3:
    push ecx
    mov ecx, 2
in_up:
    push esi
    push edi
    push ebp
    sub esp, {SIZE}
    mov ebp, edx
    mov esi, ebx
    mov edi, ecx
    test ecx, ecx
    jne i3
    call {S1}
    jmp i_up
i3:
    call {S3}
i_up:
    sub ebp, eax
    mov ebx, dword ptr [{cab8}]
    jmp i_all
side2:
    push ecx
    mov ecx, 1
    jmp in_down
side4:
    push ecx
    mov ecx, 3
in_down:
    push esi
    push edi
    push ebp
    sub esp, {SIZE}
    mov ebp, eax
    mov esi, ebx
    mov edi, ecx
    mov eax, edx
    mov edx, ebp
    cmp ecx, 1
    jne i4
    call {S2}
    jmp i_down
i4:
    call {S4}
i_down:
    neg ebp
    add ebp, eax
    mov ebx, dword ptr [{cab8}]
    neg ebx
i_all:
    mov dword ptr [esp+{XI}], ebp
    mov ebp, dword ptr [{caac}]
    lea ebp, [ebp+ebp*2]
    cmp edi, 2
    jge i_y
    mov edx, esi
    xor ecx, ecx
    call {INIT}
    mov edx, -3
    mov eax, ebp
    mov ebx, -1
    xor ecx, ecx
    test edi, edi
    je i_set
    neg eax
    mov edx, eax
    xor ebx, ebx
    dec ecx
    jmp i_set
i_y:
    mov ecx, ebx
    mov edx, eax
    mov eax, esi
    xor ebx, ebx
    call {INIT}
    xor edx, edx
    mov eax, 3
    xor ebx, ebx
    xor ecx, ecx
    cmp edi, 3
    je i_set
    mov eax, -3
    lea edx, [eax]
    sub edx, ebp
    dec ebx
    dec ecx
i_set:
    add ebx, dword ptr [{ca80}]
    add ecx, dword ptr [{ca68}]
    mov dword ptr [esp+{OFFT}], edx
    mov dword ptr [esp+{Q}], eax
    mov dword ptr [esp+{BX}], ebx
    mov dword ptr [esp+{CX}], ecx
    mov eax, dword ptr [esp+{XI}]
    test eax, eax
    jl leave
    xor edx, edx
    mov dword ptr [esp+{LP}], edx
    div dword ptr [{cab8}]
    inc eax
    mov dword ptr [esp+{N}], eax
    mov dword ptr [esp+{N0}], eax
    mov dword ptr [esp+{BN}], eax
    mov dword ptr [esp+{RS}], eax
    mov ebp, dword ptr [{ca70}]
    mov eax, dword ptr [{ca6c}]
    lea eax, [eax+eax*2]
    mov dword ptr [esp+{DP}], eax
    mov eax, dword ptr [{ca84}]
    mov dword ptr [esp+{A84}], eax
    mov eax, dword ptr [{ca88}]
    mov dword ptr [esp+{A88}], eax
    mov esi, dword ptr [{cac4}]
    mov edi, dword ptr [{cb44}]
    mov eax, dword ptr [{cc0b}]
    and eax, 0xffff
set_bias:
    neg eax
    sbb eax, eax
    and eax, 0x20000
    mov dword ptr [esp+{BIAS}], eax

p_top:
    add ebp, dword ptr [esp+{DP}]
    mov eax, dword ptr [{m7ec}]
    mov ecx, dword ptr [{m7f8}]
    mov ebx, dword ptr [{m804}]
    movsx edx, word ptr [ebp+1]
    sar edx, 4
    imul eax, edx
    imul ecx, edx
    imul ebx, edx
    add eax, esi
    add ecx, edi
    add ebx, dword ptr [{cac8}]
    mov dword ptr [esp+{T}], ecx
    lea edx, [ebx-0x10000]
    cmp edx, 0xff0000
    jae p_odd
    mov edx, ebx
    shr edx, 16
    movzx ecx, byte ptr [edx+{c960}]
    add ecx, 8
p_scale:
    shr ebx, cl
    and ebx, 0xff
    add ecx, 8
    mov edx, dword ptr [ebx*4+{c560}]
    test ecx, ecx
    imul edx
    shrd eax, edx, cl
    mov edx, dword ptr [ebx*4+{c160}]
    mov ebx, eax
    mov eax, dword ptr [esp+{T}]
    test ecx, ecx
    imul edx
    shrd eax, edx, cl
    add ebx, dword ptr [{cb4c}]
    add eax, dword ptr [{cb48}]
    mov edx, dword ptr [{ca7c}]
    add dword ptr [{cac8}], edx
    add esi, dword ptr [{ca78}]
    add edi, dword ptr [{ca8c}]
    mov edx, eax
    sar edx, 16
    sub edx, dword ptr [esp+{BIAS}]
    mov ecx, dword ptr [{e08}]
    sar ebx, 16
    cmp ebx, dword ptr [{cacc}]
    jae p_side
    cmp edx, dword ptr [ecx+ebx*4]
    jle seen
p_hidden:
    mov dword ptr [{cab0}], eax
    mov dword ptr [{cabc}], ebx
    sub dword ptr [esp+{N}], 1
    jne p_top
finish:
    mov eax, dword ptr [esp+{RS}]
    test eax, eax
    je f_1
    mov dword ptr [{cab4}], 0x10
f_1:
    mov eax, dword ptr [esp+{LP}]
    cmp dword ptr [esp+{BN}], 0
    je f_2
    mov eax, 1
f_2:
    test eax, eax
    je leave
    neg eax
    add eax, dword ptr [esp+{N0}]
    mov ecx, dword ptr [{ca80}]
    mov edx, dword ptr [{ca68}]
    test eax, eax
    imul ecx, eax
    imul edx, eax
    add ecx, dword ptr [esp+{A84}]
    add edx, dword ptr [esp+{A88}]
    mov eax, dword ptr [{df0}]
    mov word ptr [eax+0x10], cx
    mov word ptr [eax+0x12], dx
leave:
    add esp, {SIZE}
    pop ebp
    pop edi
    pop esi
    pop ecx
    ret

p_side:
    test ebx, ebx
    jl p_left
    mov edx, dword ptr [{cacc}]
    lea ecx, [ecx+edx*4-4]
    mov edx, eax
    sar edx, 16
    sub edx, dword ptr [esp+{BIAS}]
p_left:
    cmp edx, dword ptr [ecx]
    jle seen
    jmp p_hidden

p_odd:
    cmp ebx, 0x10000
    jl p_behind
    mov edx, ebx
    shr edx, 24
    movzx ecx, byte ptr [edx+{c960}]
    add ecx, 16
    jmp p_scale
p_behind:
    mov eax, dword ptr [esp+{N}]
    lea edx, [eax-1]
    cmp dword ptr [esp+{RS}], eax
    jne b_1
    mov dword ptr [esp+{RS}], edx
b_1:
    cmp dword ptr [esp+{BN}], eax
    je b_2
    inc eax
    mov dword ptr [esp+{LP}], eax
b_2:
    mov dword ptr [esp+{BN}], edx
    mov ecx, dword ptr [{ca7c}]
    add dword ptr [{cac8}], ecx
    add esi, dword ptr [{ca78}]
    add edi, dword ptr [{ca8c}]
    mov dword ptr [esp+{N}], edx
    test edx, edx
    jne p_top
    jmp finish

'''


# A point that is seen, or any point of a ring close to the objects: the cell's place is written for the drawer (texture
# phase), the objects' test (0x2B44FC and its two tables, 0x2B3D7C) is answered here when nothing stands in the cell, then
# the horizon again (the objects may have been drawn), the light of the cell and the stretch.
SEEN, SEEN_END = 0x2B4428, 0x2B4589       # where the step and the objects' test were, no longer called
SEEN_SRC = '''
seen:
    mov dword ptr [{cad4}], eax
    mov dword ptr [esp+{XI}], ebx
    mov eax, dword ptr [esp+{N}]
    cmp dword ptr [esp+{RS}], eax
    je s_first
    mov dword ptr [{cab4}], 0x10
s_first:
    mov ecx, dword ptr [{ca80}]
    mov edx, dword ptr [{ca68}]
    mov eax, dword ptr [esp+{N0}]
    sub eax, dword ptr [esp+{N}]
    imul ecx, eax
    imul edx, eax
    add ecx, dword ptr [esp+{A84}]
    add edx, dword ptr [esp+{A88}]
    mov eax, dword ptr [{df0}]
    mov word ptr [eax+0x10], cx
    mov word ptr [eax+0x12], dx
    cmp byte ptr [{cc0b}], 0
    je s_test
    mov eax, dword ptr [{cabc}]
    cmp eax, dword ptr [{cacc}]
    jl s_1
    mov eax, dword ptr [{cacc}]
    dec eax
s_1:
    mov dword ptr [esp+{T}], eax
    test ebx, ebx
    jge s_2
    xor ebx, ebx
s_2:
    add eax, ebx
    sar eax, 1
    mov dword ptr [{f40}], eax
    add ecx, dword ptr [esp+{BX}]
    add edx, dword ptr [esp+{CX}]
    lea eax, [edx+ecx*4]
    and eax, 0x1ff
    cmp word ptr [eax*4+{HASH}], 0
    jne s_look
    mov eax, ecx
    mov ebx, edx
    sar eax, 2
    sar ebx, 2
    shl eax, 7
    cmp byte ptr [ebx+eax+{MAP}], 0
    jne s_look
s_test:
    mov eax, dword ptr [esp+{XI}]
    mov ecx, dword ptr [{e08}]
    mov edx, dword ptr [{cad4}]
    sar edx, 16
    cmp eax, dword ptr [{cacc}]
    jae s_side
s_3:
    xor ebx, ebx
    cmp edx, dword ptr [ecx+eax*4]
    jg s_4
    inc ebx
s_4:
    mov ecx, 0x10
    mov dword ptr [esp+{T}], ebx
    or bl, byte ptr [{cc0c}]
    je s_none
    movzx eax, word ptr [ebp]
    shr eax, 6
    and eax, 0xe
    mov edx, dword ptr [esp+{Q}]
    cmp byte ptr [{cc0d}], 0
    je s_coarse
    movzx ecx, word ptr [ebp+edx]
    shr ecx, 6
    and ecx, 0xe
    add ecx, eax
    shr ecx, 1
s_shade:
    mov eax, dword ptr [esp+{OFFT}]
    mov edx, dword ptr [ebp+eax]
    mov eax, dword ptr [esp+{XI}]
    mov ebx, ecx
    jmp seg
'''
RARE_SRC = '''
s_none:
    mov dword ptr [{cab4}], ecx
    mov eax, dword ptr [{cad4}]
    mov dword ptr [{cab0}], eax
    mov eax, dword ptr [esp+{XI}]
    mov dword ptr [{cabc}], eax
    mov eax, dword ptr [esp+{T}]
    mov byte ptr [{cc0c}], al
    or al, byte ptr [{cc0b}]
    mov ecx, dword ptr [esp+{N}]
    dec ecx
    mov dword ptr [esp+{N}], ecx
    mov dword ptr [esp+{RS}], ecx
    jne set_bias
    jmp finish
s_side:
    test eax, eax
    mov eax, 0
    jl s_3
    mov eax, dword ptr [{cacc}]
    dec eax
    jmp s_3
s_coarse:
    mov ecx, eax
    test edx, edx
    jge s_shade
    cmp edx, -3
    je s_shade
    mov eax, ebp
    call {AVERAGE}
    mov ecx, eax
    jmp s_shade
s_look:
    mov ebx, edx
    mov eax, ecx
    call {OBJECTS}
    test eax, eax
    je s_test
    PP esi
    PP edi
    mov eax, dword ptr [esp+8+{XI}]
    cdq
    not edx
    and eax, edx
    mov edx, dword ptr [{e08}]
    mov edi, dword ptr [esp+8+{T}]
    mov eax, dword ptr [edx+eax*4]
    add eax, dword ptr [edx+edi*4]
    sar eax, 1
    mov edx, dword ptr [{df0}]
    mov edi, dword ptr [edx+0x10]
    mov word ptr [edx+0x1c], ax
    mov word ptr [edx+0x12], bx
    mov word ptr [edx+0x10], cx
    mov eax, edx
    xor edx, edx
    call {FOUND}
    mov eax, dword ptr [{df0}]
    mov dword ptr [eax+0x10], edi
    pop edi
    pop esi
    jmp s_test
'''.replace('PP', 'pu' 'sh')


# ---------------------------------------------------------------- one stretch between two seen points (EN 0x2B3E9C, then 0x2AC19C)
# The game prepares the call of the column drawer 0x2B29B0 in two routines that hand each other everything through memory.
# One routine here, on the bytes of the second (0x2AC19C, called by the first only): same values in the drawer's record
# 0x427E10. Left out: the wire frame drawn when 0x42880C is not 0 (nothing in the game ever writes it), and the globals
# 0x35C93C and 0x35C940 when nobody reads them. The first routine stays as it is, no longer called.
SEG, SEG_END = 0x2AC19C, 0x2AC339
RARE, RARE_END = 0x2B4724, 0x2B4780       # its rare branches: where two small routines of the old walk were, no longer called
SEG_SRC = '''
seg:
    PP ecx
    PP esi
    PP edi
    PP ebp
    mov ebp, edx
    mov ecx, eax
    mov edi, dword ptr [{cabc}]
    mov esi, dword ptr [{cacc}]
    test eax, eax
    jle g_out
    cmp edi, esi
    jge g_out
    sub ecx, edi
    jle g_out
    mov eax, dword ptr [{cad4}]
    lea edx, [eax+0x3f000000]
    cmp edx, 0x7e000000
    ja g_c1
g_1:
    mov edx, dword ptr [{cab0}]
    add edx, 0x3f000000
    cmp edx, 0x7e000000
    ja g_c2
g_2:
    sub edx, 0x3f000000
    PP eax
    mov dword ptr [{e20}], edx
    sub eax, edx
    cdq
    idiv ecx
    mov dword ptr [{e24}], eax
    lea edx, [ecx+edi]
    cmp edx, esi
    jg g_cut
g_3:
    mov edx, dword ptr [{e08}]
    mov esi, dword ptr [{f50}]
    test edi, edi
    jl g_left
    lea edx, [edx+edi*4]
    add esi, edi
g_4:
    mov dword ptr [{e18}], edx
    mov dword ptr [{e1c}], esi
    mov edx, 15
    sub edx, ebx
    mov ebx, 15
    sub ebx, dword ptr [{cab4}]
    cmp dword ptr [{cadc}], 0x10
    jge g_full
    mov esi, edx
    or esi, ebx
    jl g_zero
    mov eax, dword ptr [ecx*4+{RECIP}]
    mov esi, edx
    sub esi, ebx
    imul eax, esi
    mov esi, ebx
    sar eax, 8
    je g_zero
    shl esi, 8
    add esi, 0x80
    mov edx, {SB}
    jmp g_5
g_full:
    mov edx, 15
g_zero:
    xor eax, eax
    xor esi, esi
    shl edx, 8
    add edx, {SB}
g_5:
    cmp dword ptr [{f48}], 0
    jne g_6
    mov dword ptr [{e3c}], eax
    mov dword ptr [{e38}], esi
    mov dword ptr [{e28}], edx
g_6:
    test ebp, 0x40
    jne g_remap
g_7:
    and ebp, 0x3f
    mov eax, dword ptr [{TEX}]
    mov eax, dword ptr [eax+ebp*4]
g_8:
    mov dword ptr [{e10}], eax
    mov eax, dword ptr [{df0}]
    movzx edx, word ptr [eax+0x10]
    movzx eax, word ptr [eax+0x12]
    xor eax, edx
    shl eax, 4
    and eax, 0xff
    mov dword ptr [{e14}], eax
    pop edx
    mov eax, dword ptr [{e20}]
    mov ebx, {e10}
    or eax, edx
    jl g_odd
    cmp ecx, 0x140
    jge g_out
    call {COLUMNS}
g_out:
    pop ebp
    pop edi
    pop esi
    pop ecx
    jmp s_none
g_remap:
    cmp byte ptr [{cc10}], 0
    jne g_7
    mov eax, ebp
    call {REMAP}
    jmp g_8
g_odd:
    shr edx, 31
    mov dword ptr [{NEG}], edx
    mov eax, ecx
    call {ODD}
    jmp g_out
'''.replace('PP', 'pu' 'sh')
SEG_RARE = '''
g_c1:
    cdq
    mov eax, 0x3f000000
    xor eax, edx
    sub eax, edx
    jmp g_1
g_c2:
    mov esi, 0x3f000000
    cmp edx, 0xbf000000
    jb g_c3
    neg esi
g_c3:
    mov dword ptr [{cab0}], esi
    lea edx, [esi+0x3f000000]
    mov esi, dword ptr [{cacc}]
    jmp g_2
g_cut:
    mov ecx, esi
    sub ecx, edi
    mov edx, eax
    imul edx, ecx
    add edx, dword ptr [{e20}]
    mov dword ptr [esp], edx
    jmp g_3
g_left:
    add ecx, edi
    imul edi, eax
    sub dword ptr [{e20}], edi
    jmp g_4
'''.replace('PP', 'pu' 'sh')


def keys(fr):
    c = -0x10 if fr else 0; d = 0xB0 if fr else 0; e = LOW if fr else 0
    return dict(N=N, T=T, BIAS=BIAS, DP=DP, BN=BN, LP=LP, N0=N0, RS=RS, A84=A84, A88=A88, OFFT=OFFT, Q=Q, BX=BX, CX=CX, XI=XI, SIZE=SIZE,
                m7ec=0x4287EC + d, m7f8=0x4287F8 + d, m804=0x428804 + d, SB=hex(0x41C228 + d), RECIP=hex(0x427F54 + d), TEX=hex(0x41DD50 + d),
                cadc=hex(0x35CADC + e), NEG=hex(0x35C940 + e), f40=hex(0x427F40 + d), f48=hex(0x427F48 + d), HASH=hex(0x3BB190 + d), MAP=hex(0x3C5E1C + d), f50=hex(0x427F50 + d), df0=hex(0x427DF0 + d),
                **{'e' + n: hex(0x427E00 + int(n, 16) + d) for n in '08 10 14 18 1c 20 24 28 38 3c'.split()},
                **{n: hex(0x430000 + int(n, 16) + d) for n in 'ca68 ca6c ca70 ca78 ca7c ca80 ca84 ca88 ca8c caac cab0 cab4 cab8 cabc cac4 cac8 cacc cad4 cb44 cb48 cb4c cc0b cc0c cc0d cc10 c960 c560 c160'.split()},
                **{n: hex(a + c) for n, a in dict(S1=0x2B47C0, S2=0x2B486C, S3=0x2B4918, S4=0x2B49C4, INIT=0x2B42C0, OBJECTS=0x2B3D7C, FOUND=0x2A13B8, AVERAGE=0x2B46D0,
                                                  COLUMNS=0x2B29B0, REMAP=0x2AC128, ODD=0x2AC378).items()})


def build(fr):
    """([(address, last address + 1, code)], addresses of the four sides)"""
    k = keys(fr); c = -0x10 if fr else 0
    parts = [(SEG, SEG_END, SEG_SRC), (SEEN, SEEN_END, SEEN_SRC), (RARE, RARE_END, SEG_RARE), (START, END, SRC + RARE_SRC)]
    # one source, so that each piece can jump to the others: the gaps between them are filled, first with any length (those jumps
    # are long whatever it is), then with the right one
    def go(gaps):
        s = ''.join(x + (('\n    .fill %d, 1, 0xcc\n' % g) if g else '') for (_, _, x), g in zip(parts, gaps + [0]))
        return bytes(ks.asm(s.format(**k), SEG + c)[0])
    far = 0x1000; b = go([far] * 3); n = []; at = 0
    for _ in range(3): e = b.index(b'\xcc' * far, at); n.append(e - at); at = e + far
    b = go([parts[i + 1][0] - parts[i][0] - n[i] for i in range(3)]); n.append(len(b) - (START - SEG)); out = []
    for (a, e, _), z in zip(parts, n):
        assert z <= e - a, (hex(a), z, e - a); x = b[a - SEG:e - SEG]; assert not x[z:].strip(b'\xcc'); out.append((a + c, e + c, x[:z] + b'\xcc' * (e - a - z)))
    x = out[-1][2]; return out, [START + c + x.index(MARK[i]) for i in range(1, 5)]


MARK = {1: b'\x51\x31\xc9', 2: b'\x51\xb9\x01\0\0\0', 3: b'\x51\xb9\x02\0\0\0', 4: b'\x51\xb9\x03\0\0\0'}      # how each side begins


# what must be there before: the SHA-256 of the game's bytes in the four pieces (English, French), never the bytes
WAS = (('54b8449a3e11ef4adb67a153e3418c0ec68ef401791a823eb6b5727a24a56786',
           'ba954737238d76fca1699df79c2615d4d1f82aa7ac488c7203b188412d0f2b23',
           '52935dda5c84dfb831e066d5a0928c1f6a46c8afe0d5f38fbac87ad8d108d587',
           '1ab727c0ccaaad9bd369e3ebd9374959ea39a932ae615bb0ee4f49fe6a1a37d7'),
          ('b4b721f0230c99aa3ffe8b824345b41505d2176332bbb66e77da055865807d90',
           'c7f0ec9bd0e508dae4f5a3f1a8ec0b65a031b668f3b04763f010f725d14c33a6',
           '2293b0d8b6b7745d691283a9fa12da5a6637b472a0db8822ea3a085d4c1c5354',
           'eff5b55b0e52cb73d1154fe7843d7afdb75900afbaa440a31de207f5ea17850e'))


def patches(fr):
    """[(address, old bytes, new bytes, None)]; for the four pieces no old bytes but their SHA-256: (address, b'', new bytes, sha)"""
    c = -0x10 if fr else 0; parts, ent = build(fr); out = [(a, b'', x, w) for (a, e, x), w in zip(parts, WAS[fr])]
    for a, s, e in zip(CALLS, SIDES, ent):
        a += c
        if e != s + c: out.append((a, b'\xe8' + struct.pack('<i', s + c - a - 5), b'\xe8' + struct.pack('<i', e - a - 5), None))
    return out


def as_before(read, p):
    """are the bytes the game's own? read(address, length)"""
    a, old, new, was = p; b = read(a, len(new)); return hashlib.sha256(b).hexdigest() == was if was else b == old


if __name__ == '__main__':
    for img, fr in ((sys.argv[1], False), (sys.argv[2], True)):
        b = open(img, 'rb').read(); p = patches(fr); bad = [hex(x[0]) for x in p if not as_before(lambda a, n: b[a:a + n], x)]
        print('FR' if fr else 'EN', ['%#x: %d of %d' % (x[0], len(x[2].rstrip(b'\xcc')), len(x[2])) for x in p[:4]], [hex(x) for x in build(fr)[1]], 'the game holds other bytes at %s' % bad if bad else 'same bytes as the game')
