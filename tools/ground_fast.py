# The ground's own drawer (steady_ground, HD): the ring table points here instead of the game's perspective routine.
#
# The game's library follows lines of constant depth and pays one chain of calls for each of them; the ground is made of
# thousands of small triangles, so most of the time goes in set-up. Here: horizontal rows, the plane of u/z, v/z and 1/z from one
# division a triangle, exact values every 16 or 32 points and straight steps between, 11 instructions and 3 memory accesses a point.
# DOSBox's costs decide the form: a return or a jump through a table goes by its search, a linked jump is nearly free; a memory access after
# an instruction that sets the flags saves them first. So: no routine of our own (but for slivers), no table of jumps, lea for the sums, reads together.
#   - edges: those of the affine drawer (tools/affine_fix.py), to the bit: no crack against a neighbour drawn by the library
#   - which triangles are drawn without perspective: the library's own rule (smaller than 30 points both ways, or depth within 1/16)
#   - anything unusual goes to the game's routine: other canvas, other texture size, another drawer or light table in the library
#     (it is changed for some views), a vertex off the canvas, a sliver of more than 128 texels a point, a texture above 8 MB
#   - infrared (drawn through a table of colours, canvas + 0x20 = 1): the game's two routines by the distance of the cell, as with steady_ground = 0; its
#     perspective one everywhere took a third of the fps there
# find(mem, near) -> the addresses, build(base, addresses) -> (code, the drawer's entry, the outline's). Nothing of the game's code is copied here.
import hashlib, os, re, struct, sys
from keystone import Ks, KS_ARCH_X86, KS_MODE_32
ks = Ks(KS_ARCH_X86, KS_MODE_32)

# The addresses, read in the game's own code (the same way in src/TNPlusGround.cs): its perspective routine NEAR, the drawer it calls
# through the renderer's table, the light and set-up routines behind it. One signature each, English and French exe alike.
SIG_NEAR = ('56 57 55 83ec04 89c5 89d7 891c24 89ce 803d(IR) 00 7528 833d(VIS) 00 741f a1(CANVAS) 83782000 7514 8b1c24 89e8 89fa e8(SMALL)'
            ' 84c0 0f858e000000 a1(CELLS) 8d0cb500000000 8b1c24 01c1 8d049d00000000 29d8 8b994e080000 8a0403 247f 25ff000000 a840 740a 83e03f'
            ' e8(ANIM) eb07 8b0485(TEX) a3(BM)')
SIG_DRAWER = '51 56 57 83ec08 89c6 89d7 8a480e b801000000 d3e0 31c9 668b4e0c 39c1 7541 89d0 89da e8(LIGHT) 89442404 85c0 7512 b837000000'
SIG_LINE = '51 56 57 55 83ec20 89442404 89d7 895c2408 8b07 8b6c2404 8b00 893c24 05ffff0000 31d2 c1f810 c1e502 98 01fd'
SIG_FAR = '56 57 55 83ec04 89c7 89d6 891c24 89cd 803d(IR) 00 7524'      # near + 0xD8: the game's routine for the cells further away
AT_FAR = 0xD8
# the walk of the cells: (what the place counts from, where, how many bytes of code between the addresses, the SHA-256 of that code).
# The code itself is not written down here. Two of the pieces lie in the routines ring type 1's follows; the bytes speed_fix.py
# changes there are left out. A name seen twice must be the same address twice.
WALKS = (
    ('PER', -0xb2c, '11 (TRIS) 2 (KIND) 21 (CELL) 41 (THINGS) 10 (LAY) 0',
     '949a615aace09eacf95507fedb333e67d2ab2cd97349d75409371bc2b862aa2e'),
    ('PER', -0xaa7, '4 (EYEX) 4 (LOOKX) 4 (LOOKY) 2 (EYEY) 7',
     '6ca4659950ddf7416aada74516cfa3303adaed5b0d3f37acd9e46bdde24e670f'),
    ('PER', -0xa6d, '1 (INDEX) 6 (CORNER) 3',
     '6031326d7316aa2af39320e84623ee2c76a183f4defb62c4c71510d0b266ee54'),
    ('PER', -0x89b, '25 (CLIP) 28 (CLIP) 0',
     '14789e1176d12a44afe37e6093af3d3368f64c5d8dbfd93f45518702d774e94f'),
    ('PER', -0x850, '19 (LINEH) 3',
     '1ad22f1f57302c8f1cfa873442031f838196daaba0d4c3341955507f854bd222'),
    ('PER', -0x574, '10 (EYEX) 8 (EYEY) 8 (COUNT) 18 (CELL) 5 (MARKL) 4 (KIND) 25 (COUNT) 18 (MARKS) 39 (AWAY) 5 (MARKA) 3 (MARK) 10 (MARKD) 31 (KIND) 8 (RING) 13 (LAY) 10 (ONE) 0',
     'c740749311aa02e37b608484c613c733389cea26a0e45ee366da8035c9877621'),
    ('THINGS', 0, '73 (SLOT) 1 (SLOTL) 9 (HEAD) 9 (HEADL) 1 (PLACE) 10',
     '8d95ee2a700440d1da135095d70b5cdd508001f3971bda9c1f8bb4bb3dc58575'),
    ('THINGS', 0x8f, '4 (SLOT) 0',
     '2fac9cfb34728419ce526c42c528ea0cf6a3c9e052dd5c309e9a66e5cfc42865'),
    ('THINGS', 0xa8, '1 (FIND) 5 (HEAD) 14',
     'df7351f1821199a015f39d60fe955021a45b19c265048e0117413c9f8c159ccb'),
    ('THINGS', 0x217, '47 (COARSE) 17',
     'a3d01677129fb9d4c0b967c3c3c2505b57ff36eb5e435ccb20ec860879311789'),
    ('FIND', 0, '27 (NEXT) 15 (HEADL) 8',
     '54a54567bf818a2a2dafed02ae4077ec86da90dc200378b7f2b3757299363e40'),
    ('FIND', 0x7f, '17',
     'b2488f3c797ab62d346258add0d19d8960b6572c443d87252c67a0883eadb888'),
    ('AWAY', 0, '54',
     '1080d7bc905bb9358c95c4d88a05e7d33a44e9f991ba7198776e1c8e1d6c146b'),
    ('LAY', 0, '8 (INDEX) 7',
     'c7b4ffc4c853e76c4e183bd70479fa6fb1ebb4cb43b6e06cbd0fe402a3b2e25a'),
    ('CLIP', 0, '22',
     'a072823f6b635eb7c955f46ebf9a48a5bf19bfdf0def69259ff25105238833a2'),
    ('ONE', 0, '16',
     '6e44514144008e981b0a2e97589f34ff9be711c1b6b18c5c907dfc2388209c8f'),
)
WALK_REL = 'THINGS LAY CLIP AWAY MARK ONE FIND'.split()     # those that follow a call
WALK_PAIRS = (('SLOTL', 'SLOT', -2), ('HEADL', 'HEAD', -2), ('NEXT', 'HEAD', 2), ('MARKL', 'MARKD', 8))      # the same table, a field further
WALK1, WALK2, AT_ONE = 0xb2c, 0x574, 0x113         # near - these: the two walks; the second one's call for a cell (its last 4 bytes)
BACK = 0x831, 0x812, 0x7F1, 0x7D1                  # near - these: where the four calls of the outline test return to
AT_SETUP = 0x5A                                    # drawer + 0x5A: the call to the library's set-up
SIG_LIGHT = '53 51 56 89d6 85c0 7e'                # + 0x48: mov edx,[SHADE]
SIG_SETUP = '56 57 55 81ecfc000000'                # + 0x6A: cmp byte ptr [TINY],0


def match(sig, mem, at):
    out = {}; k = at
    for t in re.findall(r'\([A-Z]+\)|[0-9a-f]+', sig):
        if t[0] == '(':
            v = struct.unpack('<I', mem(k, 4))[0]; k += 4; n = t[1:-1]
            if n in WALK_REL: v = (v + k) & 0xffffffff
            if out.get(n, v) != v: raise ValueError('two addresses for ' + n)
            out[n] = v; out['after' + n] = k
        else:
            b = bytes.fromhex(t)
            if mem(k, len(b)) != b: raise ValueError('unexpected code at %#x' % k)
            k += len(b)
    return out


def match_sum(lay, sha, mem, at):
    """the same for a piece known by its lengths and its sum"""
    out = {}; k = at; code = b''
    for t in lay.split():
        if t[0] == '(':
            v = struct.unpack('<I', mem(k, 4))[0]; k += 4; n = t[1:-1]
            if n in WALK_REL: v = (v + k) & 0xffffffff
            if out.get(n, v) != v: raise ValueError('two addresses for ' + n)
            out[n] = v
        else: code += mem(k, int(t)); k += int(t)
    if hashlib.sha256(code).hexdigest() != sha: raise ValueError('unexpected code at %#x' % at)
    return out


def find(mem, near):
    """mem(address, length) -> bytes; near = the game's routine for ring type 1"""
    m = match(SIG_NEAR, mem, near); d32 = lambda a: struct.unpack('<I', mem(a, 4))[0]; rel = lambda m, n: (m[n] + m['after' + n]) & 0xffffffff
    c = {k: m[k] for k in ('IR', 'VIS', 'CANVAS', 'CELLS', 'TEX', 'BM')}
    if match(SIG_FAR, mem, near + AT_FAR)['IR'] != c['IR']: raise ValueError('far')
    c.update(PER=near, FAR=near + AT_FAR, SMALL=rel(m, 'SMALL'), ANIM=rel(m, 'ANIM'))
    if mem(near + 0xB4, 6) != bytes.fromhex('8b0d') + mem(near + 0xB6, 4) or mem(near + 0xC8, 6) != bytes.fromhex('ff91a0010000'): raise ValueError('table')
    c['TABLE'] = d32(near + 0xB6); drawer = c['DRAW'] = d32(d32(c['TABLE']) + 2 * 8 + 0x1A0)     # the renderer's table: 8-bit pictures, by perspective, lit
    m = match(SIG_DRAWER, mem, drawer); light = rel(m, 'LIGHT')
    if mem(drawer + AT_SETUP, 1) != b'\xe8': raise ValueError('set-up')
    setup = (d32(drawer + AT_SETUP + 1) + drawer + AT_SETUP + 5) & 0xffffffff
    match(SIG_LIGHT, mem, light); match(SIG_SETUP, mem, setup)
    if mem(light + 0x48, 2) != b'\x8b\x15' or mem(setup + 0x6A, 2) != b'\x80\x3d': raise ValueError('light')
    # the outline test: its four calls sit in the routine just before, at the same distance in both exes
    ret = [near - d for d in BACK]
    goal = {(d32(r - 4) + r) & 0xffffffff for r in ret if mem(r - 5, 1) == b'\xe8'}
    if len(goal) != 1: raise ValueError('outline')
    c['LINE'] = goal.pop(); c['FIRST1'], c['SECOND1'], c['FIRST2'], c['SECOND2'] = ret
    match(SIG_LINE, mem, c['LINE'])
    c['SHADE'] = d32(light + 0x4A); c['TINY'] = d32(setup + 0x6C); c['LIT'] = d32(d32(c['SHADE']) + 0x20)
    return c


def find_walks(mem, near):
    """what the walk of the cells needs, or ValueError"""
    c = {'PER': near}
    for base, d, lay, sha in WALKS:
        for n, v in match_sum(lay, sha, mem, c[base] + d).items():
            if c.get(n, v) != v: raise ValueError('two addresses for ' + n)
            c[n] = v
    for a, b, d in WALK_PAIRS:
        if c[a] != c[b] + d: raise ValueError(a)
    c['ATONE'] = near - WALK2 + AT_ONE; del c['PER']
    return {k: v for k, v in c.items() if k in WALK_NAMES}


def walks_off_the_fixes():
    """the pieces above are looked at before the game writes the speed fixes, then after: none may hold a byte they change"""
    import speed_fix
    at = {'PER': EN['PER'], 'FIND': 0x295CFC, 'AWAY': 0x2EC930, **EN_WALK}; read = set()
    for base, d, lay, sha in WALKS:
        k = at[base] + d
        for t in lay.split():
            if t[0] == '(': k += 4; continue
            read |= set(range(k, k + int(t))); k += int(t)
    for name, recs in speed_fix.build(False, 0x468100, 0x466000, 0x466004, 0x466008)[2]:
        bad = [hex(a + i) for a, bs in recs for i, (old, new, m) in enumerate(bs) if m & 2 and old != new and a + i in read]
        if bad: raise ValueError('the walks look at what the speed fix "%s" changes: %s' % (name, bad))


WALK_AT = []; HEAD = bytes.fromhex('53515256575583ec58')      # how both walks begin
UNROLL = 32
PAIR = 2                                           # points between two boundaries (see build)
NEAR_IR = 0x50000                                  # depth (16.16) up to which infrared keeps the perspective: the game's own nearest cells

V = {}                                             # places in the frame, filled in by place_frame below


def expand(text, c):
    out = []
    for l in text.split('\n'):
        l = l.split(';')[0].strip()
        if not l: continue
        for n in sorted(V, key=len, reverse=True): l = l.replace('$+' + n, 'dword ptr [esp+%d]' % (V[n] + 4)).replace('$' + n, 'dword ptr [esp+%d]' % V[n])      # $+: inside a routine
        for n in sorted(c, key=len, reverse=True): l = l.replace('@' + n, '%#x' % c[n])
        out.append(l)
    return '\n'.join(out)


GRAD = """
    mov  esi, $D{a}1
    mov  edi, $D{a}2
    mov  ecx, $K
    mov  eax, esi
    imul $DY2
    mov  ebx, eax
    mov  ebp, edx
    mov  eax, edi
    imul $DY1
    sub  ebx, eax
    sbb  ebp, edx
    shrd ebx, ebp, cl
    sar  ebp, cl
    mov  eax, ebx
    imul $R
    mov  eax, ebx
    sar  eax, 31
    cmp  eax, ebp                     ; 32 bits hold it, but for slivers
    je   {a}ok1
    call steeper
{a}ok1:
    mov  ${a}X, edx
    mov  eax, edi
    imul $DX1
    mov  ebx, eax
    mov  ebp, edx
    mov  eax, esi
    imul $DX2
    sub  ebx, eax
    sbb  ebp, edx
    shrd ebx, ebp, cl
    sar  ebp, cl
    mov  eax, ebx
    imul $R
    mov  eax, ebx
    sar  eax, 31
    cmp  eax, ebp                     ; 32 bits hold it, but for slivers
    je   {a}ok2
    call steeper
{a}ok2:
    mov  ${a}Y, edx
"""
ORIGIN = """
    mov  eax, edi              ; y of the first row less y of the vertex, 1/4096
    imul $%(a)sY
    shrd eax, edx, 12
    mov  ebx, eax
    mov  eax, esi              ; less x of the vertex
    imul $%(a)sX
    shrd eax, edx, 12
    add  ebx, eax
    add  ebx, $%(v)s
    mov  $%(a)sC, ebx
"""
# value of the three planes at column ebx -> esi = u, edx = v (16.18); ebx and edi kept. DOSBox: a memory access after an instruction that
# sets the flags has to save them first, so the reads go together and the sums are made with lea
EVAL = """
    mov  ecx, $WX
    mov  eax, $WR
    mov  esi, $UX
    mov  ebp, $UR
    imul ecx, ebx
    imul esi, ebx
    lea  ecx, [ecx+eax]
    lea  esi, [esi+ebp]
    mov  edx, 0x400000
    xor  eax, eax
    div  ecx
    mov  ecx, eax
    mul  esi
    mov  esi, edx
    mov  eax, $VX
    mov  edx, $VR
    imul eax, ebx
    lea  eax, [eax+edx]
    mul  ecx
"""
# from esi down to edi: ebx = x of row 0 of the triangle (with the 0xffff of the rounding up), ecx = step a row; the edge begins at row {j}
EDGE = """
    mov  ecx, dword ptr [edi+4]
    mov  eax, dword ptr [edi]
    mov  ebx, dword ptr [esi]
    mov  ebp, dword ptr [esi+4]
    sub  ecx, ebp
    sub  eax, ebx
    cdq
    mov  edi, edx
    xor  edx, eax
    shr  edx, 15
    cmp  edx, ecx
    jae  {t}steep
    mov  edx, eax
    sar  edx, 16
    shl  eax, 16
    idiv ecx
    add  eax, edi
{t}e1:
    mov  ecx, eax
    xor  edx, edx
    sub  edx, ebp
    and  edx, 0xffff
    imul edx
    shrd eax, edx, 16
    lea  ebx, [ebx+eax+0xffff]
"""
STEEP = """
{t}steep:
    mov  eax, edi
    xor  eax, 0x7fffffff
    jmp  {t}e1
"""

SRC = """
entry:
    lea  esp, [esp-{frame}]
    mov  $VERTS, eax
    mov  $FANN, edx
    mov  $SB, ebx
    mov  $SC, ecx
    mov  $SS, esi
    mov  $SD, edi
    mov  $SP, ebp
    mov  esi, dword ptr [@CANVAS]
    cmp  dword ptr [esi+0x20], 0
    jne  other
    cmp  byte ptr [@TINY], 0
    jne  game
    mov  edi, dword ptr [@TABLE]
    cmp  dword ptr [edi+0x1b0], @DRAW
    jne  game
    cmp  dword ptr [@BM+4], 2
    jne  game
    cmp  dword ptr [@BM+8], 0x400040
    jne  game
    cmp  dword ptr [@BM+12], 0x6060040
    jne  game
    mov  edi, dword ptr [@SHADE]
    cmp  dword ptr [edi+0x20], @LIT
    jne  game
    xor  eax, eax
    mov  $READY, eax
    mov  $MORE, eax
    inc  eax
    mov  $FAN, eax

; one triangle of the fan: 0, i, i+1
tri:
    mov  esi, $VERTS
    mov  eax, $FAN
    mov  ebx, dword ptr [esi+eax*4]
    mov  ecx, dword ptr [esi+eax*4+4]
    mov  eax, dword ptr [esi]
    mov  edx, dword ptr [eax+4]       ; the highest first, the order kept
    mov  esi, dword ptr [ebx+4]
    mov  edi, dword ptr [ecx+4]
    cmp  edx, esi
    jg   not_a
    cmp  edx, edi
    jle  sorted
    jmp  c_top
not_a:
    cmp  esi, edi
    jg   c_top
    mov  edx, eax
    mov  eax, ebx
    mov  ebx, ecx
    mov  ecx, edx
    jmp  sorted
c_top:
    mov  edx, eax
    mov  eax, ecx
    mov  ecx, ebx
    mov  ebx, edx
sorted:
    mov  $PA, eax
    mov  $PB, ebx
    mov  $PC, ecx
    mov  esi, dword ptr [eax]
    mov  edi, dword ptr [eax+4]
    sar  esi, 4
    sar  edi, 4
    mov  edx, dword ptr [ebx]
    mov  ebp, dword ptr [ebx+4]
    sar  edx, 4
    sar  ebp, 4
    sub  edx, esi
    sub  ebp, edi
    mov  $DX1, edx
    mov  $DY1, ebp
    mov  edx, dword ptr [ecx]
    mov  ebp, dword ptr [ecx+4]
    sar  edx, 4
    sar  ebp, 4
    sub  edx, esi
    sub  ebp, edi
    mov  $DX2, edx
    mov  $DY2, ebp
    mov  eax, edx
    imul $DY1
    mov  esi, eax
    mov  edi, edx
    mov  eax, $DX1
    imul ebp
    sub  eax, esi
    sbb  edx, edi
    js   next_tri                     ; seen from behind: the library draws nothing either
    mov  $LO, eax
    mov  $HI, edx
    cmp  $READY, 0
    je   prepare
ready:
    mov  eax, $LO
    mov  edx, $HI
    test edx, edx
    jz   narrow
    cmp  edx, 0x100
    jae  wide
    movzx ecx, byte ptr [edx+blen]
    jmp  shift
wide:
    mov  ebx, edx
    shr  ebx, 8
    movzx ecx, byte ptr [ebx+blen]
    add  ecx, 8
shift:
    inc  ecx
    shrd eax, edx, cl
    jmp  recip
narrow:
    mov  edx, eax
    shr  edx, 24
    jz   tiny
    movzx ecx, byte ptr [edx+blen]
    sub  ecx, 7
    jle  left
    shr  eax, 1
    jmp  recip
left:
    neg  ecx
    shl  eax, cl
    neg  ecx
recip:
    add  ecx, 17
    mov  $K, ecx
    or   eax, 1
    mov  ecx, eax
    mov  edx, 0x20000000
    xor  eax, eax
    div  ecx
    mov  $R, eax
    mov  $THIN, 0

; with or without perspective
    mov  esi, $PA
    mov  edi, $PB
    mov  ebp, $PC
    mov  eax, dword ptr [esi+0x20]
    mov  ebx, dword ptr [edi+0x20]
    mov  ecx, eax                     ; ecx nearest, eax farthest
    cmp  ebx, ecx
    jge  z1
    mov  ecx, ebx
z1:
    cmp  ebx, eax
    jle  z2
    mov  eax, ebx
z2:
    mov  ebx, dword ptr [ebp+0x20]
    cmp  ebx, ecx
    jge  z3
    mov  ecx, ebx
z3:
    cmp  ebx, eax
    jle  z4
    mov  eax, ebx
z4:
    mov  edx, eax                     ; within 1/16: 15 far <= 16 near
    shl  eax, 4
    sub  eax, edx
    mov  ebx, ecx
    shl  ebx, 4
    cmp  eax, ebx
    jle  linear
    test ebx, ebx                     ; a depth of 0 or less has no 1/z: the divisions below would stop the game
    jle  game
    shr  ebx, 1
    cmp  edx, ebx                     ; more than 8 times the depth: the game's own routine
    ja   game
    mov  eax, $DX1                    ; 30 points both ways
    mov  ebx, $DX2
    cmp  eax, ebx
    jl   w1
    xchg eax, ebx
w1:
    test eax, eax                     ; eax <= ebx
    jle  w2
    xor  eax, eax
w2:
    test ebx, ebx
    jge  w3
    xor  ebx, ebx
w3:
    sub  ebx, eax
    cmp  ebx, 0x1e000
    jge  persp
    mov  eax, $DY1                    ; (the first vertex is the highest)
    cmp  eax, 0x1e000
    jge  persp
    mov  eax, $DY2
    cmp  eax, 0x1e000
    jge  persp
linear:
    mov  $LIN, 1
    mov  eax, dword ptr [esi+8]
    mov  ebx, dword ptr [esi+0xC]
    shl  eax, 8
    shl  ebx, 8
    mov  $U0, eax
    mov  $V0, ebx
    mov  ecx, dword ptr [edi+8]
    mov  edx, dword ptr [edi+0xC]
    shl  ecx, 8
    shl  edx, 8
    sub  ecx, eax
    sub  edx, ebx
    mov  $DU1, ecx
    mov  $DV1, edx
    mov  ecx, dword ptr [ebp+8]
    mov  edx, dword ptr [ebp+0xC]
    shl  ecx, 8
    shl  edx, 8
    sub  ecx, eax
    sub  edx, ebx
    mov  $DU2, ecx
    mov  $DV2, edx
    jmp  light
persp:
    mov  $LIN, 0
    mov  edx, ecx
    mov  eax, ecx
    shr  edx, 4
    shl  eax, 28
    div  dword ptr [esi+0x20]
    mov  $W0, eax
    mov  edx, ecx
    mov  eax, ecx
    shr  edx, 4
    shl  eax, 28
    div  dword ptr [edi+0x20]
    mov  $W1, eax
    mov  edx, ecx
    mov  eax, ecx
    shr  edx, 4
    shl  eax, 28
    div  dword ptr [ebp+0x20]
    mov  $W2, eax
    mov  ebx, eax
    mov  eax, $W0
    sub  ebx, eax
    mov  $DW2, ebx
    mov  ebx, $W1
    sub  ebx, eax
    mov  $DW1, ebx
    mov  ebx, eax
    imul dword ptr [esi+8]
    shrd eax, edx, 20
    mov  $U0, eax
    mov  eax, ebx
    imul dword ptr [esi+0xC]
    shrd eax, edx, 20
    mov  $V0, eax
    mov  ebx, $W1
    mov  eax, ebx
    imul dword ptr [edi+8]
    shrd eax, edx, 20
    sub  eax, $U0
    mov  $DU1, eax
    mov  eax, ebx
    imul dword ptr [edi+0xC]
    shrd eax, edx, 20
    sub  eax, $V0
    mov  $DV1, eax
    mov  ebx, $W2
    mov  eax, ebx
    imul dword ptr [ebp+8]
    shrd eax, edx, 20
    sub  eax, $U0
    mov  $DU2, eax
    mov  eax, ebx
    imul dword ptr [ebp+0xC]
    shrd eax, edx, 20
    sub  eax, $V0
    mov  $DV2, eax
light:
    mov  eax, dword ptr [esi+0x14]
    shl  eax, 8
    lea  ecx, [eax+0x1000]
    mov  $I0, ecx
    mov  ebx, dword ptr [edi+0x14]
    mov  ecx, dword ptr [ebp+0x14]
    shl  ebx, 8
    shl  ecx, 8
    sub  ebx, eax
    sub  ecx, eax
    mov  $DI1, ebx
    mov  $DI2, ecx
{gu}{gv}{gi}
    cmp  $LIN, 0
    jne  origin
{gw}
origin:
    mov  eax, $IX                     ; light step 8.8, towards 0: never past the vertices
    mov  edx, eax
    sar  edx, 31
    movzx edx, dx
    add  eax, edx
    sar  eax, 16
    mov  $IST, eax
    mov  esi, $PA
    mov  ebp, dword ptr [esi+4]
    add  ebp, 0xffff
    sar  ebp, 16
    mov  $Y, ebp
    mov  edi, ebp
    shl  edi, 12
    mov  eax, dword ptr [esi+4]
    sar  eax, 4
    sub  edi, eax
    mov  esi, dword ptr [esi]
    sar  esi, 4
    neg  esi
{ou}{ov}{oi}
    cmp  $LIN, 0
    je   weight
    mov  eax, $UX
    add  eax, 0x4000
    sar  eax, 15
    mov  $STU, eax
    mov  eax, $VX
    shl  eax, 2
    add  eax, 0x8000
    and  eax, 0xffff0000
    add  eax, $IST
    mov  $STV, eax
    jmp  edges
weight:
{ow}
    mov  eax, $W0                     ; 1/z changes by less than 1/1024 a point: exact every 32 points, else every 16
    mov  ebx, $W1
    cmp  ebx, eax
    jge  s1
    mov  eax, ebx
s1:
    mov  ebx, $W2
    cmp  ebx, eax
    jge  s2
    mov  eax, ebx
s2:
    shr  eax, 10
    mov  ebx, $WX
    mov  edx, ebx
    sar  edx, 31
    xor  ebx, edx
    sub  ebx, edx
    mov  ecx, 5
    cmp  ebx, eax
    jle  s3
    dec  ecx
s3:
    mov  $SEG, ecx
    mov  eax, 1
    shl  eax, cl
    mov  $SEGN, eax

edges:
    mov  esi, dword ptr [@CANVAS]
    mov  ebx, dword ptr [esi]
    mov  eax, $Y
    imul eax, $ROWB
    lea  eax, [eax+ebx-1-{un}]
    mov  $BITS, eax
    cmp  $THIN, 0
    jne  thin
thin_ok:
    xor  eax, eax
    mov  $J, eax
    mov  esi, $PA
    mov  edi, $PC
    mov  eax, dword ptr [edi+4]
    add  eax, 0xffff
    sar  eax, 16
    mov  $YC, eax
    cmp  eax, $Y
    jle  no_left
{edge_a}
    mov  $LX, ebx
    mov  $LS, ecx
no_left:
    mov  esi, $PA
    mov  edi, $PB
    mov  eax, dword ptr [edi+4]
    add  eax, 0xffff
    sar  eax, 16
    mov  $YB, eax
    cmp  eax, $Y
    jle  no_right
{edge_b}
    mov  $RX, ebx
    mov  $RS, ecx
no_right:
    mov  eax, $YB                     ; rows down to the first of the two lower vertices
    mov  ebx, $YC
    cmp  eax, ebx
    jle  b1
    mov  eax, ebx
b1:
    sub  eax, $Y
    mov  $JE, eax
    mov  eax, 0
    jg   row
half:
    mov  eax, $YB
    mov  ebx, $YC
    cmp  eax, ebx
    je   next_tri
    jl   right2
    mov  $YC, eax                     ; the left side turns at C
    mov  esi, $PC
    mov  edi, $PB
    mov  $LO, 1
    jmp  turn
right2:
    mov  $YB, ebx
    mov  eax, ebx
    mov  esi, $PB
    mov  edi, $PC
    mov  $LO, 0
turn:
    sub  eax, $Y
    mov  $JE, eax
{edge_c}
    mov  edx, $J                      ; back to what row 0 would have: a row's place is one product from it
    mov  eax, ecx
    imul eax, edx
    sub  ebx, eax
    mov  eax, edx
    cmp  $LO, 0
    je   turned
    mov  $LX, ebx
    mov  $LS, ecx
    jmp  row
turned:
    mov  $RX, ebx
    mov  $RS, ecx

; row eax of the triangle: its places are worked out from row 0, nothing is kept from one row to the next
row:
    mov  ebx, $LS
    mov  ecx, $RS
    mov  esi, $LX
    mov  edi, $RX
    imul ebx, eax
    imul ecx, eax
    lea  ebx, [ebx+esi]
    lea  ecx, [ecx+edi]
    sar  ebx, 16
    sar  ecx, 16
    sub  ecx, ebx
    jle  next_row
    cmp  $LIN, 0
    je   slant
flat:                                ; ebx = x, ecx = points
    cmp  ecx, {un}
    jg   wide_row
flat1:
    mov  esi, $UX
    mov  edi, $UY
    mov  edx, $UC
    imul esi, ebx
    imul edi, eax
    lea  esi, [esi+edx]
    lea  esi, [esi+edi]
    shr  esi, 15
    mov  edx, $VX
    mov  edi, $VY
    mov  ebp, $VC
    imul edx, ebx
    imul edi, eax
    lea  edx, [edx+ebp]
    lea  edx, [edx+edi]
    shl  edx, 2
    and  edx, 0xffff0000
    mov  edi, $IX
    mov  ebp, $IY
    imul edi, ebx
    imul ebp, eax
    lea  edi, [edi+ebp]
    add  edi, $IC
    shr  edi, 16
    or   edx, edi
    mov  edi, $ROWB
    mov  ebp, $BITS
    imul edi, eax
    lea  edi, [edi+ebp]
    lea  edi, [edi+ebx]
    lea  edi, [edi+ecx]
    add  esi, $T
    mov  eax, ecx
    mov  ecx, $STU
    mov  ebp, $STV
{tree}
wide_row:
    lea  edx, [ecx-{un}]
    lea  esi, [ebx+{un}]
    mov  $MORE, edx
    mov  $X, esi
    mov  ecx, {un}
    jmp  flat1

slant:
    mov  $X, ebx
    mov  $N, ecx
    mov  esi, $UY
    mov  edi, $UC
    mov  ebp, $VY
    mov  edx, $VC
    imul esi, eax
    imul ebp, eax
    lea  esi, [esi+edi]
    lea  ebp, [ebp+edx]
    mov  $UR, esi
    mov  $VR, ebp
    mov  esi, $WY
    mov  edi, $WC
    mov  ebp, $IY
    mov  edx, $IC
    mov  ecx, $ROWB
    imul esi, eax
    imul ebp, eax
    imul ecx, eax
    lea  esi, [esi+edi]
    lea  ebp, [ebp+edx]
    mov  $WR, esi
    mov  $IR, ebp
    add  ecx, $BITS
    mov  $BR, ecx
{eval}
seg:
    mov  $U1, esi
    mov  $V1, edx
    mov  eax, $SEGN
    mov  edi, $N
    mov  ebx, $X
    cmp  edi, eax
    jle  last
    sub  edi, eax
    lea  ebx, [ebx+eax]
    mov  $MORE, edi
    mov  $X, ebx
{eval}
    mov  $U2, esi
    mov  $V2, edx
    mov  ecx, $SEG
    mov  eax, $U1
    mov  ebp, $V1
    mov  edi, $SEGN
    sub  esi, eax
    sub  edx, ebp
    sub  ebx, edi
    sar  esi, cl
    sar  edx, cl
    jmp  go
last:
    dec  edi
    jz   one
    add  ebx, edi
{eval}
    mov  eax, $U1
    mov  ebp, $V1
    mov  ecx, dword ptr [edi*4+inv]
    sub  esi, eax
    sub  edx, ebp
    mov  ebp, edx
    mov  eax, esi
    imul ecx
    shrd eax, edx, 16
    mov  esi, eax
    mov  eax, ebp
    imul ecx
    shrd eax, edx, 16
    mov  edx, eax
    sub  ebx, edi
    inc  edi
    jmp  go
one:
    xor  esi, esi
    xor  edx, edx
    inc  edi
go:                                  ; esi, edx = steps, edi = points, ebx = x
    lea  ecx, [esi+0x100]
    sar  ecx, 9
    mov  ebp, edx
    shl  ebp, 8
    add  ebp, 0x8000
    and  ebp, 0xffff0000
    add  ebp, $IST
    mov  eax, $IX
    mov  esi, $U1
    mov  edx, $V1
    imul eax, ebx
    shr  esi, 9
    shl  edx, 8
    and  edx, 0xffff0000
    add  eax, $IR
    add  esi, $T
    shr  eax, 16
    or   edx, eax
    mov  eax, edi
    lea  edi, [ebx+edi]
    add  edi, $BR
    cmp  eax, {un}
    je   {all}
    jmp  pick

done:
    cmp  $MORE, 0
    jne  more
next_row:
    mov  eax, $J
    mov  ecx, $JE
    inc  eax
    mov  $J, eax
    cmp  eax, ecx
    jl   row
    jmp  half
more:
    cmp  $LIN, 0
    je   more2
    mov  ebx, $X
    mov  ecx, $MORE
    mov  eax, $J
    mov  $MORE, 0
    jmp  flat
more2:
    mov  eax, $MORE
    mov  esi, $U2
    mov  edx, $V2
    mov  $N, eax
    mov  $MORE, 0
    jmp  seg
{steeps}
next_tri:
    mov  eax, $FAN
    inc  eax
    mov  $FAN, eax
    inc  eax
    cmp  eax, $FANN
    jl   tri
leave:                               ; (ebx, ecx, edx are anybody's: the game's own routine does not keep them)
    mov  esi, $SS
    mov  edi, $SD
    mov  ebp, $SP
    lea  esp, [esp+{frame}]
    mov  eax, 1
    ret
anim:
    and  eax, 0x3f
    call @ANIM
    jmp  tex_ok
other:                               ; infrared: the game's two routines, by the distance of the cell, as without steady_ground
    cmp  dword ptr [esi+0x20], 1
    jne  game
    mov  esi, dword ptr [eax]
    cmp  dword ptr [esi+0x20], {near}
    jl   game
    mov  esi, $SS                     ; the others are as they came
    lea  esp, [esp+{frame}]
    jmp  @FAR
prepare:                             ; once a polygon, and only for one that faces us
    mov  $READY, esp                  ; (anything but 0)
    cmp  dword ptr [@VIS], 0
    je   texture
    cmp  byte ptr [@IR], 0            ; night and infrared: no such test
    jne  texture
    mov  eax, $VERTS
    mov  edx, $FANN
    mov  ebx, $SB
    mov  ecx, $SC
    call @SMALL
    test al, al
    jne  leave
texture:
    mov  ebx, $SB
    mov  ecx, $SC
    mov  eax, dword ptr [@CELLS]
    mov  edx, dword ptr [eax+ecx*4+0x84E]
    lea  ebx, [ebx+ebx*2]
    movzx eax, byte ptr [edx+ebx]
    and  eax, 0x7f
    test al, 0x40
    jne  anim
    mov  eax, dword ptr [@TEX+eax*4]
tex_ok:
    mov  dword ptr [@BM], eax
    cmp  eax, 0x7ff000
    jae  game
    shl  eax, 9
    mov  $T, eax
    mov  esi, dword ptr [@CANVAS]
    movzx eax, word ptr [esi+0xC]
    mov  $ROWB, eax
    mov  edx, $FANN
    movzx ecx, word ptr [esi+8]
    movzx edi, word ptr [esi+0xA]
    shl  ecx, 16
    shl  edi, 16
    add  ecx, 0xffff
    mov  esi, $VERTS
bound:                               ; a corner cut at the left edge comes out 1/100 of a point outside: its first column is still 0
    mov  ebx, dword ptr [esi]
    add  esi, 4
    mov  eax, dword ptr [ebx]
    add  eax, 0xffff
    cmp  eax, ecx
    ja   game
    cmp  dword ptr [ebx+4], edi
    ja   game
    dec  edx
    jnz  bound
    jmp  ready
tiny:                                ; under half a point: not for `other`, esi is no canvas here
    test eax, eax
    jz   next_tri
    xor  ecx, ecx
tiny1:
    sub  ecx, 8
    shl  eax, 8
    mov  edx, eax
    shr  edx, 24
    jz   tiny1
    movzx edx, byte ptr [edx+blen]
    mov  ebx, ecx
    mov  ecx, 8
    sub  ecx, edx
    shl  eax, cl
    shr  eax, 1
    lea  ecx, [edx+ebx-7]
    cmp  ecx, -17
    jge  recip
    jmp  game
steeper:                             ; a gradient of more than 32 texels a point: three bits less, up to 128. ebp:ebx = the product, back in edx
    mov  $+THIN, esp
    shrd ebx, ebp, 3
    sar  ebp, 3
    mov  eax, ebx
    sar  eax, 31
    cmp  eax, ebp
    jne  too_steep
    mov  eax, ebx
    imul $+R
    lea  eax, [edx+0x10000000]
    shr  eax, 29
    jnz  too_steep
    shl  edx, 3
    ret
thin:                                ; there, 1/4096 of a point of rounding could take a light of 0 below it: a little more, under 1/16 of a step
    mov  eax, $IX
    cdq
    xor  eax, edx
    mov  ebx, eax
    mov  eax, $IY
    cdq
    xor  eax, edx
    add  eax, ebx
    shr  eax, 12
    add  $IC, eax
    jmp  thin_ok
too_steep:
    lea  esp, [esp+4]
game:
{regs}
    jmp  @PER
"""
REGS = """
    mov  eax, $VERTS
    mov  edx, $FANN
    mov  ebx, $SB
    mov  ecx, $SC
    mov  esi, $SS
    mov  edi, $SD
    mov  ebp, $SP
    lea  esp, [esp+{frame}]
"""

POINT = """
    mov  eax, edx
    shr  eax, 20
    mov  ebx, esi
    and  eax, 0xfc0
    shr  ebx, 9
    mov  al, byte ptr [eax+ebx]
    mov  ah, dh
    lea  esi, [esi+ecx]
    mov  al, byte ptr [eax+@LIT]
    lea  edx, [edx+ebp]
    mov  byte ptr [edi+%d], al
"""


# ---------------------------------------------------------------- the line of the near ground
# The game takes the cells of the near ground from near to far and keeps, for each column, the height of the ground so far: a cell
# wholly under that line is not drawn, and the far hills start from it. A triangle may only raise the line where it leaves no hole
# under it. Two things broke that, on the side of a hill at the player's feet above all: a corner cut at the edge of the picture is
# worked out in each triangle by itself and comes out one row apart (a hole of one row), and in the player's own cell the two
# triangles come in the wrong order. The line then stayed at the bottom of the picture: every hidden cell was drawn, and the far
# hills under the whole near ground. Here: one row of tolerance, and the half-cell refused is tried again once the other half is in.
# The upper outline is looked at first: a hidden triangle (more than half of them) needs no more.
# Same arguments and results as the game's routine: 0 hidden, 1 the line was raised, 2 refused (seen, with a hole under it).
HV = {n: 4 * i for i, n in enumerate('HN HV HH HI HX HJ'.split())}
SIDE = """
    mov  esi, $HI
    mov  edx, $HV
{t}edge:
    mov  edi, esi
{step}
    mov  $HJ, edi
    mov  esi, dword ptr [edx+esi*4]
    mov  edi, dword ptr [edx+edi*4]
    mov  ecx, dword ptr [edi]
    mov  ebx, dword ptr [esi]
    lea  ebp, [ecx+0xffff]
    lea  edx, [ebx+0xffff]
    sar  ebp, 16
    sar  edx, 16
    sub  ebp, edx
    jle  {t}next
    sub  ecx, ebx
    mov  eax, dword ptr [edi+4]
    mov  edi, $HH
    lea  edi, [edi+edx*4]
    neg  ebx
    movzx ebx, bx
    sub  eax, dword ptr [esi+4]
    mov  esi, dword ptr [esi+4]
    jz   {t}level
    cdq
    add  esi, edx                     ; the game's rounding: up, never above the edge
    inc  esi
    xor  eax, edx                     ; |dy| (less one below 0)
    mov  $HT, edx
    mov  edx, eax
    shr  edx, 15
    cmp  edx, ecx
    jae  {t}steep
    xor  eax, $HT
    mov  edx, eax
    sar  edx, 16
    shl  eax, 16
    idiv ecx
    add  eax, $HT
    inc  eax
{t}k:
    mov  ecx, eax
    imul ebx
    shrd eax, edx, 16
    add  esi, eax
    jmp  {t}go
{t}steep:
    mov  eax, 0x7fffffff
    xor  eax, $HT
    jmp  {t}k
{t}level:
    xor  ecx, ecx
{t}go:
    lea  ebx, [esi+{bias}]
{loop}
{t}next:
    mov  esi, $HJ
    mov  edx, $HV
    mov  eax, dword ptr [edx+esi*4]
    mov  eax, dword ptr [eax]
    add  eax, 0xffff
    sar  eax, 16
    cmp  eax, $HX
    jne  {t}edge
"""
UP = """    inc  edi
    cmp  edi, $HN
    jne  {t}step
    xor  edi, edi
{t}step:"""
DOWN = """    dec  edi
    jns  {t}step
    mov  edi, $HN
    dec  edi
{t}step:"""
COLUMN = """    mov  eax, ebx
    sar  eax, 16
    sub  eax, dword ptr [edi+%d]
    add  ebx, ecx
    or   edx, eax"""
QN = 8
LOOK = """    xor  edx, edx
    sub  ebp, 4
    jl   {t}few
{t}many:
""" + '\n'.join(COLUMN % (4 * i) for i in range(4)) + """
    test edx, edx
    js   {hit}
    add  edi, 16
    sub  ebp, 4
    jge  {t}many
{t}few:
    add  ebp, 4
    jz   {t}next
{t}one:
""" + COLUMN % 0 + """
    add  edi, 4
    dec  ebp
    jnz  {t}one
    test edx, edx
    js   {hit}"""
LOWER = """{t}%d:
    mov  eax, ebx
    sar  eax, 16
    cmp  dword ptr [edi+%d], eax
    jle  {t}same%d
    mov  dword ptr [edi+%d], eax
{t}same%d:
    add  ebx, ecx"""
RAISE = """    sub  ebp, 3
    jle  {t}few
""" + '\n'.join(LOWER % (i, 4 * i, i, 4 * i, i) for i in range(3)) + """
    add  edi, 12
    sub  ebp, 3
    jg   {t}0
{t}few:
    add  ebp, 3
""" + LOWER % (3, 0, 3, 0, 3) + """
    add  edi, 4
    dec  ebp
    jnz  {t}3"""
# most hidden triangles (three in four of them) lie under the line with their highest corner: no edge to work out, the columns are only
# compared with that corner, eight at a time (up to 7 read past the triangle: at worst it is then looked at the long way). The margin is
# far above what the rounding along an edge can add up to.
QUICK = """
    mov  ecx, $HH
    sub  ebx, 2048
    lea  ecx, [ecx+ebp*4]
    sar  ebx, 16
    sub  ebp, edi
quick:
    mov  edx, ebx
    sub  edx, dword ptr [ecx]
""" + ''.join("""    mov  eax, ebx
    sub  eax, dword ptr [ecx+%d]
    or   edx, eax
""" % (4 * i) for i in range(1, QN)) + """    test edx, edx
    js   uedge0
    add  ecx, %d
    add  ebp, %d
    jl   quick
    jmp  hidden
uedge0:
""" % (4 * QN, QN)
LINE = """
line_entry:
    call outline
    mov  edx, dword ptr [esp]
    cmp  edx, @FIRST1
    je   first
    cmp  edx, @FIRST2
    je   first
    cmp  eax, 1
    jne  l_out
    cmp  dword ptr [@STATE], 0
    je   l_out
    cmp  edx, @SECOND1
    jne  other
    mov  eax, dword ptr [ebp]
    lea  edx, [ebp+4]
    call outline
    test eax, eax
    jnz  l_one
    and  byte ptr [esi+0x1c], 0xfe
l_one:
    mov  eax, 1
l_out:
    ret
other:
    mov  eax, dword ptr [edi]
    lea  edx, [edi+4]
    call outline
    test eax, eax
    jnz  l_one
    and  byte ptr [esi+0x1c], 0xfd
    jmp  l_one
first:                                ; STATE: 1 when it was refused, else 0
    mov  edx, eax
    shr  edx, 1
    mov  dword ptr [@STATE], edx
    ret

outline:
    pushad
    call contour
    mov  dword ptr [esp+28], eax
    popad
    ret
"""
CONTOUR = """
contour:                              ; the same, every register lost
    sub  esp, 28
    mov  $HN, eax
    mov  $HV, edx
    mov  $HH, ebx
    xor  esi, esi
    mov  ebp, 0x7fffffff
    mov  edi, 0x80000000
    mov  ebx, ebp                     ; the highest corner
o1:
    mov  ecx, dword ptr [edx+esi*4]
    cmp  dword ptr [ecx+4], ebx
    jge  o0
    mov  ebx, dword ptr [ecx+4]
o0:
    mov  ecx, dword ptr [ecx]
    add  ecx, 0xffff
    sar  ecx, 16
    cmp  ecx, ebp
    jge  o2
    mov  ebp, ecx
    mov  $HI, esi
o2:
    cmp  ecx, edi
    jle  o3
    mov  edi, ecx
o3:
    inc  esi
    cmp  esi, eax
    jl   o1
    mov  $HX, edi
    cmp  ebp, edi
    je   hidden
{quick}
{up}
hidden:
    xor  eax, eax
    jmp  o_out
seen:
{down}
{put}
    mov  eax, 1
    jmp  o_out
hole:
    mov  eax, 2
o_out:
    add  esp, 28
    ret
"""

# ---------------------------------------------------------------- the walk of the cells of the near ground
# The game goes over all the cells of the near ground (about 2,400) twice a picture: once from near to far (0x2B1814: the things
# that stand there, the two triangles of the cell, what the edge of the view cuts, the outline test), once from far to near
# (0x2B1DCC: draws). In both it lays the corners' place in the texture for each cell, and calls a routine to draw each cell. But
#  - the texture is only needed where the edge of the view cuts a triangle, or where the cell is drawn: about one cell in five.
#    The corners belong to four cells and each cell lays them again before it uses them: what is left in them is never read;
#  - a triangle wholly in the view needs no clipping, nor does one wholly out on one side;
#  - a cell with nothing on it (not in the table of the places, 0 in the coarse map) needs no search;
#  - a cell with no triangle left and no thing on it has nothing to draw.
# Same order, same calls for what is left, same results. Entered by a jmp [pointer] at the head of the game's two routines, like the
# outline test. The clouds of tools/smoke_cloud.py put their own routine in the second walk's call for one cell and must hear of
# each cell: that call is read once a walk, and when it is not the game's own every cell goes through it.
WV = {n: 4 * i for i, n in enumerate('SI DI LEFT TEXT LAID ODD EVEN ORD1 ORD2 ORD3 ORD4 ORD BITS WAIT P Q EX EY ALL ONE MAT DRAW'.split())}
W_IN = """
    push ebx
    push ecx
    push edx
    push esi
    push edi
    push ebp
    sub  esp, %d
    movzx eax, byte ptr [@KIND]       ; 1 or 2: a view with textures
    dec  eax
    cmp  eax, 2
    sbb  eax, eax
    mov  $TEXT, eax
""" % (4 * len(WV))
W_OUT = """
    add  esp, %d
    pop  ebp
    pop  edi
    pop  esi
    pop  edx
    pop  ecx
    pop  ebx
    ret
""" % (4 * len(WV))
W_CUT = """
    mov  eax, dword ptr [edi+{o}+4]
    mov  edx, dword ptr [edi+{o}+8]
    mov  ebx, dword ptr [edi+{o}+12]
    movzx eax, byte ptr [eax+0x24]
    movzx edx, byte ptr [edx+0x24]
    movzx ebx, byte ptr [ebx+0x24]
    mov  ecx, eax
    or   ecx, edx
    or   ecx, ebx
    jz   in{b}
    and  eax, edx
    and  eax, ebx
    jnz  out{b}
    cmp  $LAID, 0
    jne  laid{b}
    mov  $LAID, 1
    cmp  $TEXT, 0
    je   laid{b}
    mov  eax, esi
    call @LAY
laid{b}:
    lea  eax, [edi+{o}+4]
    mov  ebx, eax
    lea  ecx, [edi+{o}]
    mov  edx, 3
    call @CLIP
    test al, al
    jz   no{b}
in{b}:
    or   $BITS, {b}
    jmp  no{b}
out{b}:
    mov  dword ptr [edi+{o}], 0
no{b}:
"""
W_ASK = """
    mov  eax, dword ptr [edi+{o}]
    lea  edx, [edi+{o}+4]
    mov  ebx, dword ptr [@LINEH]
    call contour
    mov  esi, $SI
    mov  edi, $DI
    test eax, eax
"""
W_ORDER = """
    mov  $WAIT, 0
    test $BITS, {b}
    jz   sec{b}
""" + W_ASK + """
    jnz  seen{b}
    xor  $BITS, {b}
    jmp  sec{b}
seen{b}:
    sub  eax, 2                       ; seen, but with a hole under it: again once the other half is in
    neg  eax
    sbb  eax, eax
    inc  eax
    mov  $WAIT, eax
sec{b}:
    test $BITS, {B}
    jz   w_next
""" + W_ASK.replace('{o}', '{O}') + """
    jnz  both{b}
    xor  $BITS, {B}
    jmp  w_next
both{b}:
    dec  eax
    jnz  w_next
    cmp  $WAIT, eax
    je   w_next
""" + W_ASK + """
    jnz  w_next
    and  $BITS, {n}
"""
# the same without the second look: each half asked once, as the game does
W_ONCE = """
    test $BITS, {b}
    jz   sec{b}
""" + W_ASK + """
    jnz  sec{b}
    xor  $BITS, {b}
sec{b}:
    test $BITS, {B}
    jz   w_next
""" + W_ASK.replace('{o}', '{O}') + """
    jnz  w_next
    xor  $BITS, {B}
"""
WALK = """
walk1:
""" + W_IN + """
    xor  ecx, ecx
    mov  $LEFT, ecx
    mov  $ORD1, ecx
    mov  $ORD2, ecx
    mov  $ORD3, ecx
    mov  $ORD4, ecx
    inc  ecx
    mov  eax, dword ptr [@EYEX]
    mov  edx, dword ptr [@EYEY]
    lea  ebx, [eax+edx]
    sub  eax, edx
    mov  $ODD, ebx
    mov  $EVEN, eax
    mov  eax, dword ptr [@LOOKX]      ; which of the two triangles is asked first, for each way to cut a cell
    mov  edx, dword ptr [@LOOKY]
    cmp  edx, eax
    jg   v1
    mov  $ORD3, ecx
v1:
    cmp  eax, edx
    jg   v2
    mov  $ORD4, ecx
v2:
    add  eax, edx
    test eax, eax
    js   v3
    mov  $ORD1, ecx
v3:
    test eax, eax
    jg   v4
    mov  $ORD2, ecx
v4:
    mov  edi, dword ptr [@TRIS]
    mov  esi, dword ptr [@CELL]
    jmp  w_more
w_cell:
    mov  $SI, esi
    mov  $DI, edi
    mov  dword ptr [esi+0xc], 0
    ; the things on it: for most the game's own search finds nothing
    movsx eax, word ptr [esi+0x10]
    movsx ecx, word ptr [esi+0x12]
    lea  edx, [ecx+eax*4]
    and  edx, 0x1ff
    or   edx, 0x200
    mov  word ptr [@SLOT], dx
    movsx ebx, word ptr [edx*4+@HEAD]
    sar  eax, 2
    sar  ecx, 2
    shl  eax, 7
    test ebx, ebx
    jz   w_none
    mov  ebp, dword ptr [esi+0x10]
w_chain:
    shl  ebx, 4
    cmp  dword ptr [ebx+@PLACE], ebp
    je   w_things
    movsx edx, word ptr [edx*4+@HEAD+2]
    test edx, edx
    jz   w_none
    movsx ebx, word ptr [edx*4+@HEAD]
    jmp  w_chain
w_none:
    movzx edx, word ptr [@HEAD]
    movzx eax, byte ptr [eax+ecx+@COARSE]
    or   eax, edx
    jz   w_way
w_things:
    mov  eax, esi
    xor  edx, edx
    call @THINGS
w_way:
    ; which way the cell is cut in two, and which triangle is the one of bit 1
    lea  ecx, [edi+0x20]
    mov  dword ptr [esi+4], edi
    mov  dword ptr [esi+8], ecx
    movsx eax, word ptr [esi+0x10]
    movsx edx, word ptr [esi+0x12]
    lea  ebx, [eax+edx]
    test ebx, 1
    jz   w_even
    shl  ebx, 16
    sub  ebx, $ODD
    cmp  ebx, 0xffff0000
    jl   w_two
    mov  eax, $ORD1
    jmp  w_one
w_two:
    mov  eax, $ORD2
    jmp  w_swap
w_even:
    sub  eax, edx
    shl  eax, 16
    sub  eax, $EVEN
    test eax, eax
    js   w_four
    mov  eax, $ORD3
w_one:
    mov  $P, edi
    mov  $Q, ecx
    xor  edx, edx
    jmp  w_corners
w_four:
    mov  eax, $ORD4
w_swap:
    mov  $P, ecx
    mov  $Q, edi
    mov  edx, 4
w_corners:
    mov  $ORD, eax
    mov  $BITS, edx
    and  ebx, 1                       ; (the sum moved up for the odd ones: 0 for both)
    mov  ebx, dword ptr [@INDEX]
    mov  ecx, dword ptr [@CORNER]
    movzx eax, word ptr [esi+0x14]
    imul eax, dword ptr [ebx+eax*4], 0x27
    add  eax, ecx
    movzx edx, word ptr [esi+0x16]
    imul edx, dword ptr [ebx+edx*4], 0x27
    add  edx, ecx
    movzx ebp, word ptr [esi+0x18]
    imul ebp, dword ptr [ebx+ebp*4], 0x27
    add  ebp, ecx
    movzx ecx, word ptr [esi+0x1a]
    imul ebx, dword ptr [ebx+ecx*4], 0x27
    add  ebx, dword ptr [@CORNER]
    mov  dword ptr [edi], 3
    mov  dword ptr [edi+0x20], 3
    mov  ecx, dword ptr [esi+0x10]
    shr  ecx, 16
    xor  ecx, dword ptr [esi+0x10]
    test ecx, 1
    mov  ecx, $P
    lea  ecx, [ecx]
"""
WALK = WALK.replace("""    and  ebx, 1                       ; (the sum moved up for the odd ones: 0 for both)
""", '').replace("""    mov  ecx, dword ptr [esi+0x10]
    shr  ecx, 16
    xor  ecx, dword ptr [esi+0x10]
    test ecx, 1
    mov  ecx, $P
    lea  ecx, [ecx]
""", """    mov  ecx, dword ptr [esi+0x10]
    shr  ecx, 16
    xor  ecx, dword ptr [esi+0x10]
    and  ecx, 1
    jz   w_ev
    mov  ecx, $P
    mov  dword ptr [ecx+4], eax
    mov  dword ptr [ecx+8], edx
    mov  dword ptr [ecx+12], ebx
    mov  ecx, $Q
    mov  dword ptr [ecx+4], edx
    mov  dword ptr [ecx+8], ebp
    mov  dword ptr [ecx+12], ebx
    jmp  w_flags
w_ev:
    mov  ecx, $P
    mov  dword ptr [ecx+4], eax
    mov  dword ptr [ecx+8], ebp
    mov  dword ptr [ecx+12], ebx
    mov  ecx, $Q
    mov  dword ptr [ecx+4], edx
    mov  dword ptr [ecx+8], ebp
    mov  dword ptr [ecx+12], eax
w_flags:
    movzx ecx, byte ptr [eax+0x24]
    or   cl, byte ptr [edx+0x24]
    or   cl, byte ptr [ebp+0x24]
    or   cl, byte ptr [ebx+0x24]
    jnz  w_cut
    or   $BITS, 3
    jmp  w_line
w_cut:
    mov  $LAID, 0
""") + W_CUT.format(o=0, b=1) + W_CUT.format(o=32, b=2) + """
w_line:
    cmp  $ORD, 0
    je   w_other
    (first)
    jmp  w_next
w_other:
    (other)
w_next:
    mov  al, byte ptr [esi+0x1c]
    and  al, 0xf8
    or   al, byte ptr $BITS
    mov  byte ptr [esi+0x1c], al
    add  edi, 0x40
    add  esi, 0x20
    inc  $LEFT
w_more:
    movsx eax, word ptr [@COUNT+2]
    cmp  $LEFT, eax
    jl   w_cell
""" + W_OUT + """
walk2:
""" + W_IN + """
    mov  eax, dword ptr [@EYEX]
    sar  eax, 16
    mov  $EX, eax
    mov  eax, dword ptr [@EYEY]
    sar  eax, 16
    mov  $EY, eax
    mov  eax, dword ptr [@ATONE]      ; what draws one cell: the game's routine, or the clouds'
    add  eax, @ATONE
    add  eax, 4
    mov  $ONE, eax
    sub  eax, @ONE
    mov  $ALL, eax
    mov  $MAT, -1
    mov  ebx, 2
    mov  esi, dword ptr [@MARKD+8]
    movsx ebp, word ptr [@COUNT+2]
    mov  edi, ebp
    shl  edi, 5
    add  edi, dword ptr [@CELL]
    jmp  x_more
x_cell:
    cmp  byte ptr [@MARKS], 0xff
    je   x_draw
x_mark:
    movsx eax, word ptr [edi+0x10]
    movsx ecx, word ptr [edi+0x12]
    sub  eax, $EX
    cdq
    xor  eax, edx
    sub  eax, edx
    sub  ecx, $EY
    mov  edx, ecx
    sar  edx, 31
    xor  ecx, edx
    sub  ecx, edx
    cmp  eax, ecx
    jg   x_wide
    shr  eax, 1
    jmp  x_away
x_wide:
    shr  ecx, 1
x_away:
    add  eax, ecx                     ; the game's distance: the longer side and half the other
    cmp  eax, esi
    jge  x_draw
    mov  eax, dword ptr [@MARKA]
    mov  edx, ebx
    call @MARK
    dec  ebx
    mov  esi, -1
    test ebx, ebx
    jl   x_mark
    mov  esi, dword ptr [ebx*4+@MARKD]
    jmp  x_mark
x_draw:
    movzx eax, byte ptr [edi+0x1c]
    and  eax, 3
    or   eax, dword ptr [edi]
    jz   x_empty
    cmp  $TEXT, 0
    je   x_one
    mov  eax, edi
    call @LAY
x_one:
    movzx eax, byte ptr [edi+0x1f]
    mov  edx, $DRAW
    cmp  eax, $MAT
    je   x_same
    mov  $MAT, eax
    imul eax, eax, 0xc
    movzx eax, byte ptr [eax+@KIND]
    mov  edx, dword ptr [eax*4+@RING]
    mov  $DRAW, edx
x_same:
    mov  eax, edi
    call $ONE
    jmp  x_more
x_empty:
    cmp  $ALL, 0
    jne  x_one
x_more:
    sub  edi, 0x20
    dec  ebp
    jns  x_cell
""" + W_OUT


def line_text(c, entry=True, play=1):
    """entry: with what the game's own walk calls; play: the rows a hole may have (0 = the game's own test)"""
    HV['HT'] = 24
    side = lambda t, step, bias, loop: SIDE.format(t=t, step=step.format(t=t), bias=bias, loop=loop)
    t = (LINE if entry else '') + CONTOUR.format(quick=QUICK, up=side('u', UP, 0xffff, LOOK.format(t='u', hit='seen')), down=side('d', DOWN, '%#x' % (0xffff + (play << 16)), LOOK.format(t='d', hit='hole')),
                    put=side('p', UP, 0xffff, RAISE.format(t='p')))
    for n, o in HV.items(): t = t.replace('$' + n, 'dword ptr [esp+%d]' % o)
    return t


def cells_text(order=W_ORDER):
    """the two walks alone (tools/walks_fast.py puts them in the displays that have no module)"""
    t = WALK.replace('(first)', order.format(o=0, b=1, O=32, B=2, n=6)).replace('(other)', order.format(o=32, b=2, O=0, B=1, n=5))
    for n, o in WV.items(): t = re.sub(r'\$%s\b' % n, 'dword ptr [esp+%d]' % o, t)
    return t.replace('byte ptr dword ptr', 'byte ptr')


def walk_text(c):
    """the outline test and the two walks, one source: the first walk calls the test's body"""
    return expand(line_text(c) + cells_text(), dict(EN_WALK, **c))


def asm(text, addr): return bytes(ks.asm(text, addr)[0])


def drawer_text(tree, all):
    g = {('g' + a.lower()): GRAD.format(a=a) for a in 'UVIW'}
    o = {('o' + a.lower()): ORIGIN % dict(a=a, v=a + '0') for a in 'UVIW'}
    e = {'edge_' + x: EDGE.format(t=x) for x in 'abc'}
    return SRC.format(frame='FRAME', un=UNROLL, near='%#x' % NEAR_IR, eval=EVAL, tree=tree, all=all, steeps=''.join(STEEP.format(t=x) for x in 'abc'),
                      regs=REGS.format(frame='FRAME'), **g, **o, **e)


def place_frame():
    """the places most often named come first: up to 127 bytes away an instruction is 3 bytes shorter"""
    n = re.findall(r'\$\+?(\w+)', drawer_text('', '0'))
    for i, v in enumerate(sorted(set(n), key=lambda v: (-n.count(v), v))): V[v] = 4 * i
    return 4 * len(V)


def tree(at, a, b):
    """jumps by eax = a..b to the points of at[eax]: linked jumps of DOSBox, where a jump through a table goes by its search each time"""
    if a == b: return 'jmp %#x\n' % at[a]
    if b == a + 1: return 'cmp eax, %d\njl %#x\njmp %#x\n' % (b, at[a], at[b])
    if b == a + 2: return 'cmp eax, %d\njl %#x\nje %#x\njmp %#x\n' % (a + 1, at[a], at[a + 1], at[b])
    m = (a + b + 1) // 2; n = 'pick%d' % m
    return 'cmp eax, %d\njl %s\n' % (m, n) + tree(at, m, b) + n + ':\n' + tree(at, a, m - 1)


FRAME = place_frame()


def build(base, c):
    """(code, the drawer's entry, the outline test's); WALK_AT: the two walks' in the last code built"""
    # A jump to the next instruction after each pair of points. DOSBox translates at most 32 instructions at a time, from where a jump lands: without it
    # each of the 32 ways in gets a translation of its own for all the points after it, some 400 KB for the processor to hold; with it they join again
    pts = b''; at = {}
    for i in range(UNROLL):
        at[UNROLL - i] = len(pts)
        pts += asm(expand(POINT % (i + 1), c), 0)
        if i % PAIR == PAIR - 1 and i < UNROLL - 1: pts += b'\xeb\x00'
    # data first (never written), then the points, then the rest
    blen = bytes(max(1, i.bit_length()) if i else 0 for i in range(256))
    inv = struct.pack('<%dI' % (UNROLL + 1), 0, *(65536 // i for i in range(1, UNROLL + 1)))
    D = base; P = D + 256 + len(inv); at = {n: P + o for n, o in at.items()}
    t = drawer_text('pick:\n' + tree(at, 1, UNROLL), '%#x' % at[UNROLL]).replace('FRAME', str(FRAME))
    t = expand(t, c).replace('+blen]', '+%#x]' % D).replace('+inv]', '+%#x]' % (D + 256))
    Q = P + len(pts)
    lines = t.split('\n'); i = lines.index('done:')
    # the points fall into "done": that part comes right after them
    a, b = lines[:i], lines[i:]
    body = asm('\n'.join(b + a), Q)
    R = Q + len(body); line = asm(walk_text(c), R)
    WALK_AT[:] = [R + i for i in range(len(line)) if line[i:i + len(HEAD)] == HEAD]; assert len(WALK_AT) == 2
    body += line
    code = blen + inv + pts + body
    mark = asm(expand('lea esp, [esp-%d]\nmov $VERTS, eax' % FRAME, c), 0)
    k = code.index(mark, Q - base); assert code.find(mark, k + 1) < 0
    return code, base + k, R


# ---------------------------------------------------------------- src/TNPlusGround.cs
# The module there is a template: built at TPL for the English addresses below, each dword that holds an address listed by what it
# depends on. TN+ adds the difference (its page, the addresses found in the player's game).
WALK_STUB, WALK_PTR = (0x469FE9, 0x469FF4), (0x4693B4, 0x4693B8)
STUB, PTR = 0x469FA0, 0x4693B0                     # free places of TN+'s area in the prepared exe (between ashford_fix.py's and view_fix.py's; after ir_fix.py's)
OFF, STATE_OFF, TPL = 0x4000, 0x6000, 0x100000     # from the page-aligned XCODE buffer; the outline's memory in a page without code
NAMES = 'IR VIS CANVAS CELLS TEX BM TINY TABLE DRAW SHADE LIT STATE PER FAR SMALL ANIM LINE FIRST1 SECOND1 FIRST2 SECOND2'.split()
WALK_NAMES = 'TRIS KIND CELL THINGS LAY EYEX EYEY LOOKX LOOKY INDEX CORNER CLIP LINEH COUNT MARKS MARKA MARK MARKD RING ONE ATONE SLOT HEAD PLACE COARSE'.split()
EN_WALK = dict(TRIS=0x438C30, KIND=0x41EC20, CELL=0x427DE0, THINGS=0x2A13B8, LAY=0x2B12D0, EYEX=0x41EB68, EYEY=0x41EB6C, LOOKX=0x41EB76, LOOKY=0x41EB7A, INDEX=0x438C34, CORNER=0x438C38, CLIP=0x2B0548, LINEH=0x427E08,
               COUNT=0x427DE2, MARKS=0x35CADA, MARKA=0x41EB60, MARK=0x2AFA5C, MARKD=0x35CAFC, RING=0x35C0E0, ONE=0x2B1BC0, ATONE=0x2B1EDF, SLOT=0x3C5DC2, HEAD=0x3BA990, PLACE=0x3BDF10, COARSE=0x3C5E1C)
EN = dict(EN_WALK, IR=0x41DE34, VIS=0x35C100, CANVAS=0x44B1A0, CELLS=0x35BFB4, TEX=0x41DC40, BM=0x41EB40, TINY=0x36DF30, TABLE=0x44B194, DRAW=0x327C28, SHADE=0x35F8BC, LIT=0x41C228, STATE=0x102000,
          PER=0x2B2340, FAR=0x2B2418, SMALL=0x2B219C, ANIM=0x2AC5BC, LINE=0x2FB220, FIRST1=0x2B1B0F, SECOND1=0x2B1B2E, FIRST2=0x2B1B4F, SECOND2=0x2B1B6F)


def template():
    code, e, l = build(TPL, EN); walks = [w - TPL for w in WALK_AT]; fix = {}; n = len(code); seen = set()
    def moved(a, b, d):
        """offsets of the dwords of b that are d more than in a"""
        out = []; k = 0
        while k < n:
            if a[k] == b[k]: k += 1; continue
            for o in range(k, k - 4, -1):          # the first byte that differs may be any of the four
                x, y = struct.unpack_from('<I', a, o)[0], struct.unpack_from('<I', b, o)[0]
                if (y - x) & 0xffffffff == d & 0xffffffff: break
            else: raise ValueError('%#x' % k)
            out.append(o); k = o + 4
        return out
    for name in NAMES + WALK_NAMES:
        c = dict(EN); c[name] += 0x01010101
        b = build(TPL, c)[0]; assert len(b) == n
        fix[name] = moved(code, b, 0x01010101); assert not seen & set(fix[name]); seen |= set(fix[name])
    b = build(TPL + 0x01010101, EN)[0]
    # what depends on the module's own place: its data (more) and its calls to the game (less)
    up, down = [], []; k = 0
    while k < n:
        if code[k] == b[k]: k += 1; continue
        for o in range(k, k - 4, -1):
            d = (struct.unpack_from('<I', b, o)[0] - struct.unpack_from('<I', code, o)[0]) & 0xffffffff
            if d in (0x01010101, 0xfefefeff): (up if d == 0x01010101 else down).append(o); k = o + 4; break
        else: raise ValueError('%#x' % k)
    return code, e - TPL, l - TPL, fix, up, down, walks


def place(t, base, c):
    """the template put at base for the addresses c: what the C# side does"""
    code, e, l, fix, up, down, walks = t; b = bytearray(code)
    def add(o, v): struct.pack_into('<I', b, o, (struct.unpack_from('<I', b, o)[0] + v) & 0xffffffff)
    for n in NAMES + WALK_NAMES:
        for o in fix[n]: add(o, c.get(n, EN[n]) - EN[n])        # (no walk found: its entries stay the game's, nothing reads these)
    for o in up: add(o, base - TPL)
    for o in down: add(o, TPL - base)
    return bytes(b)


def cs(path):
    walks_off_the_fixes()
    code, e, l, fix, up, down, walks = template(); q = lambda sig: re.sub(r'\([A-Z]+\)', ' (....) ', sig).split()
    sig = lambda s: '"' + ' '.join(q(s)) + '"'
    arr = lambda v: '{ ' + ', '.join(str(x) for x in v) + ' }'
    h = code.hex().upper(); rows = ['        "%s"' % h[i:i + 160] for i in range(0, len(h), 160)]
    out = ['// Generated by tools/ground_fast.py (python ground_fast.py cs): do not edit.',
           "// The ground's own drawer and the line of the near ground (steady_ground, HD 1280x720). Ours only, no game code in it; the addresses",
           "// it needs are found in the player's game with the signatures below. See tools/ground_fast.py.",
           'static class GroundFast', '{',
           '    public const int Off = 0x%X, State = 0x%X;     // from the page-aligned XCODE base' % (OFF, STATE_OFF),
           '    public const int Entry = %d, Line = %d;         // the drawer, the outline test' % (e, l),
           '    public const int Setup = 0x%X;                   // the call to the set-up in the library\'s drawer' % AT_SETUP,
           '    public static readonly string[] Back = { "FIRST1", "SECOND1", "FIRST2", "SECOND2" };       // where the outline test returns to,',
           '    public static readonly uint[] BackAt = { %s };      // so far before the ring type 1 routine' % ', '.join('0x%X' % x for x in BACK),
           '    public const uint Stub = 0x%X, Ptr = 0x%X;    // the outline test\'s entry: jmp [Ptr]; the stub runs the game\'s own' % (STUB, PTR),
           '    // the near ground\'s routine (ring type 1), then what it leads to. Addresses in order: Near',
           '    public const string SigNear =', '        %s;' % sig(SIG_NEAR),
           '    public const string SigDrawer =', '        %s;' % sig(SIG_DRAWER),
           '    public const string SigLight = %s, SigSetup = %s;' % (sig(SIG_LIGHT), sig(SIG_SETUP)),
           '    public const string SigLine = %s;' % sig(SIG_LINE),
           '    public const string SigFar = %s;      // the ring type 2 routine, FarAt after the ring type 1 one' % sig(SIG_FAR),
           '    public const uint FarAt = 0x%X;' % AT_FAR,
           '    // the walks of the cells (the two entries, then their pointers and stubs), and what they need: where each piece of code is,',
           '    // counted from an address of Walk (WalkFrom), how many bytes of code before, between and after the addresses in it (WalkCut),',
           '    // the SHA-256 of that code (WalkSum; the code itself is not here), and the names of the addresses',
           '    public static readonly int[] Walks = %s;' % arr(walks),
           '    public static readonly uint[] WalkAt = { 0x%X, 0x%X }, WalkStub = { 0x%X, 0x%X }, WalkPtr = { 0x%X, 0x%X };     // At: so far before ring type 1' % ((WALK1, WALK2) + WALK_STUB + WALK_PTR),
           '    public const uint CellCall = 0x%X;             // in the second walk: where its call for one cell keeps the address' % AT_ONE,
           '    public static readonly string[] WalkFrom = { %s };' % ', '.join('"%s"' % w[0] for w in WALKS),
           '    public static readonly int[] WalkOff = %s;' % arr([w[1] for w in WALKS]),
           '    public static readonly int[][] WalkCut = {'] + ['        new int[] { %s },' % ', '.join(t for t in w[2].split() if t[0] != '(') for w in WALKS] + ['    };',
           '    public static readonly string[] WalkSum = {'] + ['        "%s",' % w[3] for w in WALKS] + ['    };',
           '    public static readonly string[] WalkIn = {'] + ['        "%s",' % ' '.join(re.findall(r'\(([A-Z]+)\)', w[2])) for w in WALKS] + ['    };',
           '    public static readonly string[] WalkRel = { %s };' % ', '.join('"%s"' % n for n in WALK_REL),
           '    public static readonly string[] WalkPairs = { %s };      // the first = the second + so much' % ', '.join('"%s %s %d"' % w for w in WALK_PAIRS),
           '    public static readonly string[] WalkNames = { %s };' % ', '.join('"%s"' % n for n in WALK_NAMES),
           '    public static readonly string[] Near = { %s };' % ', '.join('"%s"' % n for n in re.findall(r'\(([A-Z]+)\)', SIG_NEAR)),
           '    public static readonly string[] Names = { %s };' % ', '.join('"%s"' % n for n in NAMES + WALK_NAMES),
           '    public static readonly uint[] Made = { %s };      // the addresses the code below was made for' % ', '.join('0x%X' % EN[n] for n in NAMES + WALK_NAMES),
           '    public const uint MadeAt = 0x%X;' % TPL,
           '    public static readonly int[][] Fix = {'] + ['        new int[] %s,' % arr(fix[n]) for n in NAMES + WALK_NAMES] + ['    };',
           '    public static readonly int[] Up = %s;' % arr(up), '    public static readonly int[] Down = %s;' % arr(down),
           '    public static readonly string Code =', ' +\n'.join(rows) + ';', '}']
    open(path, 'w', encoding='utf-8', newline='\r\n').write('\n'.join(out) + '\n')
    print('exported', path, len(code), 'bytes')


if __name__ == '__main__':
    if sys.argv[1] == 'cs': cs(sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'TNPlusGround.cs'))
    else:                                          # python ground_fast.py MEMORY NEAR: a picture of the game's memory, in mission
        d = open(sys.argv[1], 'rb').read(); c = find(lambda a, n: d[a:a + n], int(sys.argv[2], 16)); c.update(find_walks(lambda a, n: d[a:a + n], c['PER'])); t = template()
        for base in (0xB3D000, 0xB26000, 0x1B80000):
            c['STATE'] = base - OFF + STATE_OFF; assert place(t, base, c) == build(base, c)[0]
        print({k: hex(v) for k, v in c.items()}); print(len(t[0]), 'bytes, the template and the direct build agree at 3 places')
