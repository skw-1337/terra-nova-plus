# passes supplementaires du constructeur de terrain : bandes laterales hors de la fenetre de 3 octants
import math, struct
from keystone import Ks, KS_ARCH_X86, KS_MODE_32
ks = Ks(KS_ARCH_X86, KS_MODE_32)
W0, SAVE, VARS, SIN = 0x46A300, 0x469440, 0x469480, 0x469500
MODE = 0x4694F0
VSTART, VEND = 0x469410, 0x469414   # indice du premier sommet de la passe / sommets utilises a la fin
VC1, VC2, VC3 = 0x46A9C0, 0x46A9D8, 0x46A9F0
SORT = 0x46A7B0        # tri de la liste par anneau carre (proche -> loin), apres les bandes
CNT = 0x469900         # 64 compteurs
# The merge: the cells of the game's pass stay where they are in the list, only moved up by the place the others need, from
# the far end. One look at each cell of the pass (does it go further out than all before it?), no list built beside.
# Its frame on the stack: for each ring 0..63, where in the list its new cells go; then three values.
KEYS, ENDA, NEW, FR = 0x100, 0x104, 0x108, 0x10C
# une case (1 unite) est prise des que son disque (rayon 0,75) touche la bande vue : avant, son centre devait etre
# dans la bande ET a plus de 2 unites devant la camera, et les parois proches manquaient aux bords de l'image
NEAR = 0xC00000         # 0,75 unite en unites x 2^24 (ecarts 8.8 x cos/sin 16.16)
MASK8 = 0x46A7A0       # masques 1, 2, 4 .. 128 du bitmap des cellules, au bout du code principal
                       # (bt/bts ne sont pas traduits par le coeur dynamique de DOSBox)
SINTAB = b''.join(struct.pack('<i', int(round(65536 * math.sin(2 * math.pi * i / 256)))) for i in range(256))
out, pieces = {}, {}


def cs_caves(pieces):
    # le tableau EDGE_CAVES de src/TNPlus.cs, a coller tel quel (adresses et octets ensemble)
    s = '    static readonly string[][][] EDGE_CAVES = {\n'
    for lang, name in (('FR', 'French'), ('EN', 'English (GOG, Steam)')):
        s += '        new[] {   // %s\n' % name
        for k, (at, b) in enumerate(pieces[lang]):
            h = bytes(b).hex().upper()
            s += '            new[] { "0x%X",\n' % at
            s += ' +\n'.join('            "%s"' % h[i:i + 200] for i in range(0, len(h), 200))
            s += ' },\n' if k < len(pieces[lang]) - 1 else ' }\n'
        s += '        },\n'
    return s + '    };\n'


for lang, builder, hook, setup in (('FR', 0x2AA388, 0x29E2F0, 0x2A8968), ('EN', 0x2AA398, 0x29E300, 0x2A8978)):
    H, h, B, T, OFF, HALF, C1, HS, E1C, E1S, E2C, E2S = (VARS + 4 * i for i in range(12))
    alloc, free = (0x2C4FD0, 0x2C5074) if lang == 'FR' else (0x2C4F40, 0x2C4FE4)
    LIST, NCELL = (0x427E90, 0x427E94) if lang == 'FR' else (0x427DE0, 0x427DE4)   # liste des cellules, nombre
    VMAP, VBUF = (0x438CE4, 0x438CE8) if lang == 'FR' else (0x438C34, 0x438C38)   # carte et tampon des sommets
    VHOOK = (0x2AE01B, 0x2AE033, 0x2AF4B9) if lang == 'FR' else (0x2AE02B, 0x2AE043, 0x2AF4C9)
    a = f"""push ecx
push ebp
push esi
push edi
mov ebp, eax
mov esi, edx
mov edi, ebx
mov dword ptr [{VSTART:#x}], 0
mov ecx, {builder:#x}
call ecx
mov eax, dword ptr [{VEND:#x}]
mov dword ptr [{VSTART:#x}], eax
mov dword ptr [{VARS + 56:#x}], esi
cmp dword ptr [{MODE:#x}], 0
je done
movzx eax, word ptr [esi+0xc]
mov dword ptr [{H:#x}], eax
movzx ecx, word ptr [ebp+0x18]
mov dword ptr [{h:#x}], ecx
and eax, 0x1fff
sub eax, 0x1000
jge p1
neg eax
p1:
neg eax
add eax, 0x3080
cmp ecx, eax
jbe done
sub eax, 0x80
mov dword ptr [{VARS + 84:#x}], eax
cmp dword ptr [{VSTART:#x}], 6400
jae done
movzx edx, word ptr [{NCELL:#x}]
cmp edx, 2900
jae done
mov dword ptr [{T:#x}], edx
mov dword ptr [{C1:#x}], edx
mov edx, ecx
add edx, eax
shr edx, 1
mov dword ptr [{OFF:#x}], edx
sub ecx, eax
shr ecx, 1
add ecx, 0x100
mov dword ptr [{HALF:#x}], ecx
mov edx, dword ptr [{LIST:#x}]
mov dword ptr [{B:#x}], edx
mov edx, dword ptr [esi+0xe]
mov dword ptr [{VARS + 60:#x}], edx
mov edx, dword ptr [esi+0x12]
mov dword ptr [{VARS + 64:#x}], edx
push esi
push edi
mov esi, edi
mov edi, {SAVE:#x}
mov ecx, 16
rep movsd dword ptr es:[edi], dword ptr [esi]
pop edi
pop esi
mov eax, 2048
mov ecx, {alloc:#x}
call ecx
mov dword ptr [{VARS + 100:#x}], eax
test eax, eax
je nobmp
push edi
mov edi, eax
xor eax, eax
mov ecx, 512
rep stosd
pop edi
mov ebx, dword ptr [{B:#x}]
mov ecx, dword ptr [{C1:#x}]
test ecx, ecx
je nobmp
bmark:
movzx eax, word ptr [ebx+0x12]
and eax, 0x7f
shl eax, 7
movzx edx, word ptr [ebx+0x10]
and edx, 0x7f
or eax, edx
mov edx, eax
shr edx, 3
and eax, 7
mov al, byte ptr [eax + {MASK8:#x}]
add edx, dword ptr [{VARS + 100:#x}]
or byte ptr [edx], al
add ebx, 32
dec ecx
jnz bmark
nobmp:
mov eax, dword ptr [{H:#x}]
add eax, dword ptr [{VARS + 84:#x}]
sub eax, 0x300
mov dword ptr [{VARS + 76:#x}], eax
mov eax, dword ptr [{H:#x}]
add eax, dword ptr [{h:#x}]
add eax, 0x200
mov dword ptr [{VARS + 80:#x}], eax
call strip
cmp dword ptr [{MODE:#x}], 5
je nostrip2
mov eax, dword ptr [{H:#x}]
sub eax, dword ptr [{h:#x}]
sub eax, 0x200
mov dword ptr [{VARS + 76:#x}], eax
mov eax, dword ptr [{H:#x}]
sub eax, dword ptr [{VARS + 84:#x}]
add eax, 0x300
mov dword ptr [{VARS + 80:#x}], eax
call strip
nostrip2:
mov eax, dword ptr [{VARS + 100:#x}]
test eax, eax
je nofree
mov ecx, {free:#x}
call ecx
nofree:
mov eax, dword ptr [{H:#x}]
mov word ptr [esi+0xc], ax
mov eax, dword ptr [{VARS + 60:#x}]
mov dword ptr [esi+0xe], eax
mov eax, dword ptr [{VARS + 64:#x}]
mov dword ptr [esi+0x12], eax
mov eax, dword ptr [{h:#x}]
mov word ptr [ebp+0x18], ax
mov eax, dword ptr [{B:#x}]
mov dword ptr [{LIST:#x}], eax
mov eax, dword ptr [{T:#x}]
cmp dword ptr [{MODE:#x}], 1
je reset
cmp dword ptr [{MODE:#x}], 5
jne keep
reset:
mov eax, dword ptr [{C1:#x}]
keep:
mov word ptr [{NCELL:#x}], ax
cmp dword ptr [{MODE:#x}], 7
je nosort
mov ecx, {SORT:#x}
call ecx
nosort:
push esi
push edi
mov esi, {SAVE:#x}
mov ecx, 16
rep movsd dword ptr es:[edi], dword ptr [esi]
pop edi
pop esi
done:
mov dword ptr [{VSTART:#x}], 0
pop edi
pop esi
pop ebp
pop ecx
ret

strip:
mov eax, dword ptr [{VARS + 80:#x}]
sub eax, dword ptr [{VARS + 76:#x}]
shr eax, 1
mov ecx, eax
add ecx, dword ptr [{VARS + 76:#x}]
add eax, 0x200
mov dword ptr [{HALF:#x}], eax
mov eax, ecx
and eax, 0xffff
mov dword ptr [{HS:#x}], eax
mov word ptr [esi+0xc], ax
mov ebx, {VARS + 68:#x}
call sincos
mov eax, dword ptr [{VARS + 68:#x}]
mov dword ptr [esi+0xe], eax
mov eax, dword ptr [{VARS + 72:#x}]
mov dword ptr [esi+0x12], eax
mov eax, dword ptr [{HALF:#x}]
mov word ptr [ebp+0x18], ax
mov eax, dword ptr [{T:#x}]
cmp eax, 2900
jae sret
shl eax, 5
add eax, dword ptr [{B:#x}]
mov dword ptr [{LIST:#x}], eax
cmp dword ptr [{MODE:#x}], 4
je sret
mov eax, ebp
mov edx, esi
mov ebx, edi
mov ecx, {builder:#x}
call ecx
mov eax, dword ptr [{VEND:#x}]
mov dword ptr [{VSTART:#x}], eax
mov eax, dword ptr [esi]
mov dword ptr [{VARS + 48:#x}], eax
mov eax, dword ptr [esi+4]
mov dword ptr [{VARS + 52:#x}], eax
movzx eax, word ptr [{NCELL:#x}]
mov dword ptr [{VARS + 88:#x}], eax
cmp dword ptr [{MODE:#x}], 5
je sret
cmp dword ptr [{MODE:#x}], 3
jne filt
movzx eax, word ptr [{NCELL:#x}]
add dword ptr [{T:#x}], eax
ret
filt:
mov eax, dword ptr [{VARS + 76:#x}]
mov ebx, {E1C:#x}
call sincos
mov eax, dword ptr [{VARS + 80:#x}]
mov ebx, {E2C:#x}
call sincos
push ebp
push edi
movzx ecx, word ptr [{NCELL:#x}]
mov ebx, dword ptr [{LIST:#x}]
mov edi, ebx
test ecx, ecx
je floop_end
floop:
mov edx, dword ptr [{VARS + 100:#x}]
test edx, edx
je nobt
movzx eax, word ptr [ebx+0x12]
and eax, 0x7f
shl eax, 7
movzx ebp, word ptr [ebx+0x10]
and ebp, 0x7f
or eax, ebp
mov ebp, eax
shr ebp, 3
and eax, 7
mov al, byte ptr [eax + {MASK8:#x}]
test byte ptr [edx + ebp], al
jnz skip
nobt:
movsx eax, word ptr [ebx+0x10]
shl eax, 16
add eax, 0x8000
sub eax, dword ptr [esi]
sar eax, 8
movsx edx, word ptr [ebx+0x12]
shl edx, 16
add edx, 0x8000
sub edx, dword ptr [esi+4]
sar edx, 8
far:
push eax
push edx
push ecx
mov ecx, eax
imul ecx, dword ptr [{VARS + 60:#x}]
imul edx, dword ptr [{VARS + 64:#x}]
add ecx, edx
cmp ecx, {-NEAR}
pop ecx
pop edx
pop eax
jl skip
push eax
push edx
imul edx, dword ptr [{E1C:#x}]
imul eax, dword ptr [{E1S:#x}]
sub edx, eax
cmp edx, {-NEAR}
pop edx
pop eax
jl skip
imul eax, dword ptr [{E2S:#x}]
imul edx, dword ptr [{E2C:#x}]
sub eax, edx
cmp eax, {-NEAR}
jl skip
take:
mov edx, dword ptr [{VARS + 100:#x}]
test edx, edx
je nomark
movzx eax, word ptr [ebx+0x12]
and eax, 0x7f
shl eax, 7
movzx ebp, word ptr [ebx+0x10]
and ebp, 0x7f
or eax, ebp
mov ebp, eax
shr ebp, 3
and eax, 7
mov al, byte ptr [eax + {MASK8:#x}]
or byte ptr [edx + ebp], al
nomark:
mov eax, edi
sub eax, dword ptr [{B:#x}]
shr eax, 5
cmp eax, 3600
jae skip
cmp edi, ebx
je same
push esi
push ecx
mov esi, ebx
mov ecx, 8
push edi
rep movsd dword ptr es:[edi], dword ptr [esi]
pop edi
pop ecx
pop esi
same:
add edi, 32
skip:
add ebx, 32
dec ecx
jnz floop
floop_end:
sub edi, dword ptr [{LIST:#x}]
shr edi, 5
add dword ptr [{T:#x}], edi
pop edi
pop ebp
sret:
ret

sincos:
mov ecx, eax
shr ecx, 8
and ecx, 0xff
mov edx, dword ptr [ecx*4 + {SIN:#x}]
mov dword ptr [ebx+4], edx
add ecx, 64
and ecx, 0xff
mov edx, dword ptr [ecx*4 + {SIN:#x}]
mov dword ptr [ebx], edx
ret"""
    vbase = VBUF
    c1 = f"""mov ebx, dword ptr [{VSTART:#x}]
imul ebx, ebx, 0x27
add ebx, dword ptr [{vbase:#x}]
ret"""
    c2 = f"""mov ecx, dword ptr [{VSTART:#x}]
cmp ah, 3
sete al
ret"""
    c3 = f"""push eax
push ecx
push edx
mov eax, ebx
sub eax, dword ptr [{vbase:#x}]
xor edx, edx
mov ecx, 0x27
div ecx
mov dword ptr [{VEND:#x}], eax
pop edx
pop ecx
pop eax
add esp, 0x130
pop ebp
pop edi
pop esi
ret"""
    c4 = f"""pushad
mov ecx, dword ptr [{VARS + 12:#x}]
mov eax, ecx
sub ecx, dword ptr [{VARS + 24:#x}]
jbe m_out
sub esp, {FR:#x}
mov dword ptr [esp + {NEW:#x}], ecx
shl eax, 6
mov ecx, {alloc:#x}
call ecx
test eax, eax
je m_none
mov dword ptr [{VARS + 96:#x}], eax
mov edi, {CNT:#x}
xor eax, eax
mov ecx, 64
rep stosd
mov eax, dword ptr [{VARS + 56:#x}]
movsx esi, word ptr [eax+2]
movsx ebp, word ptr [eax+6]
mov ebx, dword ptr [{VARS + 24:#x}]
shl ebx, 5
add ebx, dword ptr [{LIST:#x}]
mov dword ptr [esp + {ENDA:#x}], ebx
mov ecx, dword ptr [esp + {NEW:#x}]
mov edi, dword ptr [{VARS + 12:#x}]
shl edi, 5
add edi, dword ptr [{VARS + 96:#x}]
mov dword ptr [esp + {KEYS:#x}], edi
m_key:
call s_key
mov byte ptr [edi], al
inc dword ptr [eax*4 + {CNT:#x}]
inc edi
add ebx, 32
dec ecx
jnz m_key
xor eax, eax
xor ecx, ecx
m_pre:
mov edx, dword ptr [ecx*4 + {CNT:#x}]
mov dword ptr [ecx*4 + {CNT:#x}], eax
add eax, edx
inc ecx
cmp ecx, 64
jb m_pre
mov ebx, dword ptr [{LIST:#x}]
mov ecx, dword ptr [{VARS + 24:#x}]
neg esi
neg ebp
xor edi, edi
mov dword ptr [esp], ebx
test ecx, ecx
je m_far
m_a:
movsx eax, word ptr [ebx+0x10]
add eax, esi
cmp eax, edi
ja m_grow
movsx eax, word ptr [ebx+0x12]
add eax, ebp
cmp eax, edi
ja m_grow
m_an:
add ebx, 32
dec ecx
jnz m_a
jmp m_far
m_grow:
mov edx, edi
shr edx, 1
sub esi, edx
sub ebp, edx
neg esi
neg ebp
call s_key
neg esi
neg ebp
m_gk:
cmp edx, eax
jae m_gd
inc edx
mov dword ptr [esp + edx*4], ebx
jmp m_gk
m_gd:
add esi, edx
add ebp, edx
lea edi, [edx+edx]
cmp edx, 63
jb m_an
m_far:
shr edi, 1
mov ebx, dword ptr [esp + {ENDA:#x}]
m_f:
cmp edi, 63
jae m_put
inc edi
mov dword ptr [esp + edi*4], ebx
jmp m_f
m_put:
mov edx, dword ptr [esp + {KEYS:#x}]
mov ebp, dword ptr [esp + {NEW:#x}]
m_mov:
movzx eax, byte ptr [edx]
mov edi, dword ptr [eax*4 + {CNT:#x}]
inc dword ptr [eax*4 + {CNT:#x}]
shl edi, 5
add edi, dword ptr [{VARS + 96:#x}]
mov esi, ebx
mov ecx, 8
rep movsd dword ptr es:[edi], dword ptr [esi]
add ebx, 32
inc edx
dec ebp
jnz m_mov
mov edx, ebx
mov ebx, dword ptr [esp + {ENDA:#x}]
mov ebp, 64
m_k:
dec ebp
js m_done
mov eax, dword ptr [ebp*4 + {CNT:#x}]
test ebp, ebp
je m_k0
sub eax, dword ptr [ebp*4 + {CNT - 4:#x}]
m_k0:
test eax, eax
je m_k
mov ecx, ebx
sub ecx, dword ptr [esp + ebp*4]
je m_kb
lea esi, [ebx-4]
lea edi, [edx-4]
sub ebx, ecx
sub edx, ecx
shr ecx, 2
std
rep movsd dword ptr es:[edi], dword ptr [esi]
cld
m_kb:
mov esi, dword ptr [ebp*4 + {CNT:#x}]
sub esi, eax
shl esi, 5
add esi, dword ptr [{VARS + 96:#x}]
mov ecx, eax
shl ecx, 3
shl eax, 5
sub edx, eax
mov edi, edx
rep movsd dword ptr es:[edi], dword ptr [esi]
jmp m_k
m_done:
mov eax, dword ptr [{VARS + 96:#x}]
mov ecx, {free:#x}
call ecx
m_none:
add esp, {FR:#x}
m_out:
popad
ret
s_key:
PP edx
movsx eax, word ptr [ebx+0x10]
movsx edx, word ptr [ebx+0x12]
sub eax, esi
jge skk1
neg eax
skk1:
sub edx, ebp
jge skk2
neg edx
skk2:
cmp eax, edx
jge skk3
mov eax, edx
skk3:
pop edx
cmp eax, 63
jbe skk4
mov eax, 63
skk4:
ret""".replace('PP', 'pu' 'sh')
    v1, _ = ks.asm(c1, VC1); v2, _ = ks.asm(c2, VC2); v3, _ = ks.asm(c3, VC3); v4, _ = ks.asm(c4, SORT)
    assert SORT + len(v4) <= VC1, len(v4)
    assert VC1 + len(v1) <= VC2 and VC2 + len(v2) <= VC3 and VC3 + len(v3) <= 0x46AA40, (len(v1), len(v2), len(v3))
    e, _ = ks.asm(a, W0)
    assert W0 + len(e) <= MASK8 and MASK8 + 8 <= SORT, len(e)
    e = bytes(e) + bytes(MASK8 - W0 - len(e)) + bytes(1 << i for i in range(8))   # masques dans le morceau du code
    pieces[lang] = [(W0, e), (SORT, v4), (VC1, v1), (VC2, v2), (VC3, v3)]
    rel = lambda at, to: bytes([0xE8]) + (to - (at + 5)).to_bytes(4, 'little', signed=True)
    out[lang] = (bytes(e).hex().upper(), rel(hook, builder).hex().upper(), rel(hook, W0).hex().upper(), SINTAB.hex().upper())
    print(lang, len(e)); [print('  ', x) for x in out[lang][:3]]
    jmp = lambda at, to: bytes([0xE9]) + (to - (at + 5)).to_bytes(4, 'little', signed=True)
    if True:
        h1, h2, h3 = VHOOK
        hooks = [(h1, '8b1d' + VBUF.to_bytes(4, 'little').hex(), rel(h1, VC1) + bytes([0x90])),
                 (h2, '31c980fc030f94c0', rel(h2, VC2) + bytes([0x90]) * 3),
                 (h3, '81c4300100005d5f5ec3', jmp(h3, VC3) + bytes([0x90]) * 5)]
        parts = ['poke=%x:%s:%s' % (a, '00' * len(c), bytes(c).hex()) for a, c in pieces[lang]]
        parts += ['poke=%x:%s:%s' % (a, o, n.hex()) for a, o, n in hooks]
        print(('VPOKES ' if lang == 'FR' else 'VPOKES_EN ') + ' '.join(parts))
print('SIN', out['FR'][3])
print(cs_caves(pieces), end='')
