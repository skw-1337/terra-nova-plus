# No picture of the 3D view (ini unseen = 2, off by default): for Terra Nova Uplink, which draws the 3D itself and shows
# nothing of the game's. The game goes through the whole view as always (ground heights, cells, projections, what
# hides what, lists of the units drawn, joints, brackets) and only the fillers are left out: the pixels.
#   python tools/nodraw.py            writes src/TNPlusNoDraw.cs
# The module is our own code. TN+ copies it into the HD buffer (XCODE, page + 0x1800) once the speed fixes are in, then
# hands over the call of the routine that draws the view (gcopy, as the speed fixes) so that it goes through it.
# What to leave out is in the HD code's word UNSEEN, until the game's clock reaches UNTIL (see hd_mod.py: when Uplink
# stops writing that date, the picture comes back by itself). Its bits here: 1 near ground, 2 models, sprites, lines
# (the drawing library's table), 4 far ground, 8 sky, 16 clouds, 32 the picture is one colour (KEY), 128 the far hills are
# not walked further than the game looks for units and trees (the walk goes to 420 cells for the picture's sake).
# While a question, "Paused" or the box of a failed mission is up, the game draws no picture at all: it stays over the last
# one. So the two calls that open them (they stop the mission's clock first) go through BOX, which has the game draw one
# more picture, its view whole, if the last one was not. The mission is still there then: its end takes that call away first.
# With nothing to paint the game goes twice as fast, and two things of a shot follow its turns, not its clock: the streak of
# a laser is what the shot flew in one turn, half as long then, and its trail is four clouds a turn, of the 64 the game has
# for everybody: half as far behind the shot, or gone. Uplink shows both. So a turn shorter than SPAN ms gives what turns of
# SPAN ms do: the streak is what the shot flew in the last SPAN ms, from its gun on, and the trail gets a cloud every SPAN / 4
# ms (SHOT and PUFF). A turn of SPAN ms or more: the game's own way.
# Only the main view of the cockpit, never the small cameras. (The game reads one painted pixel back to know which unit
# is under the pointer, 0x41EC6D; in this display it looks in its own small picture, which the HD code fills after the
# view: it finds nothing there with or without our module.)
import os, struct, sys
from keystone import Ks, KS_ARCH_X86, KS_MODE_32
KEY = 0xFD
VIEW3D = 63 | 128                 # the bits of the view
# entries of the drawing library's table left out: (first, last, bytes of arguments the routine takes off the stack). Written
# into the table itself for the time of the view: the library takes its address again each time it changes canvas (a unit
# half behind a hill is drawn into a second picture first), so another table in its place would not last.
CUT = [(0x64, 0x80, 0), (0xE8, 0x204, 0), (0x2A8, 0x2B4, 4), (0x2C0, 0x2CC, 4), (0x2E8, 0x2EC, 8), (0x2F8, 0x304, 8)]
#             English,  French
AT = dict(
    call=    (0x29E7FF, 0x29E7EF),    # the call of the routine that draws a view
    scene=   (0x29E2D8, 0x29E2C8),    # that routine (eax: the view, ebp too)
    view=    (0x38FB24, 0x38FBD4),    # the main view
    active=  (0x466104, 0x466104),    # the HD code draws this view
    hbuf=    (0x466100, 0x466100),    # its picture
    near=    (0x35C0E0, 0x35C100),    # near ground: the routines by ring type
    clouds=  (0x35C100, 0x35C120),    # cloud pass on
    canvas=  (0x44B194, 0x44B244),    # the drawing library's table
    col1=    (0x2B2A8F, 0x2B2A7F),    # far ground: jump over the pixel loop of a column, 00 / 1F
    col2=    (0x2B2B9B, 0x2B2B8B),    # 04 / 23
    sky=     (0x2A79A8, 0x2A7998),    # sky spans: its first instruction / ret
    sky1=    (0x2A82D0, 0x2A82C0),    # sky of one colour: the same
    until=   (0x466268, 0x466268),    # the HD code's words (hd_mod.py)
    unseen=  (0x46626C, 0x46626C),
    clock=   (0x35F8DC, 0x35F984),    # the game's clock, ms
    mode=    (0x35F8D0, 0x35F978),    # its display, 19 = a mission in HD
    frame=   (0x261E48, 0x261E60),    # what draws and shows one picture (hook 11 of its loop, no argument)
    part=    (0x389DF4, 0x389EA8),    # the view among the parts of that picture (+0x20: bit 0x20 = to be drawn; else only
                                      # when the mission's clock moved since the last one)
    stop=    (0x2DEB80, 0x2DECD0),    # stops the mission's clock
    box1=    (0x24613E, 0x24613E),    # its call when a question opens (only with a mission running)
    box2=    (0x275B8C, 0x275B9C),    # its call when "Paused" comes
    ends=    (0x2B53B0, 0x2B53A0),    # the far walk works out where each of its rings ends (its own table, made again for each view)
    far=     (0x2B564F, 0x2B563F),    # its call
    ring=    (0x43B730, 0x43B7E0),    # that table: cells, by ring from 1, then 999
    rings=   (0x43CA64, 0x43CB14),    # how many
    look=    (0x2B585E, 0x2B584E),    # up to where it looks for units and trees: the number in its own compare, 120 cells,
                                      # 127 with TN+'s object distance
    streak=  (0x28D730, 0x28D730),    # draws what a shot flew in a turn, in four pieces (eax: the shot; edx: its type, +14 its
                                      # range in cells, +16 its speed, six times its cells a second, 16.16; ebx, ecx and four
                                      # numbers on the stack: from x, y, z to x, y, z)
    shot=    (0x2D9759, 0x2D98A9),    # its call, once a turn (ebp: the shot's record, +10 its direction, a line of length 1,
                                      # +22 how far it may still fly, this turn taken off)
    effect=  (0x28C714, 0x28C714),    # makes an effect: here a cloud of the trail
    puff1=   (0x28D9DC, 0x28D9DC),    # its call for each piece, when the shot has a streak and a trail
    puff2=   (0x28DBA1, 0x28DBA1),    # the same, a trail alone
    turn=    (0x35F3F8, 0x35F4A0),    # how long this turn of the game is, ms
    time=    (0x446AE8, 0x446B98),    # the mission's clock, this turn in it
    aimed=   (0x39711C, 0x3971CC),    # the next cloud goes along the shot: 1, taken back as it is made
)
AHEAD = 2000                          # as in hd_mod.py: UNTIL further than this is not a date
# The module's place: page aligned to 256 bytes. 0: "TNND", then the words below; 0x30: the fillers that fill nothing, by
# what they take off the stack; 0x44: the routine called in place of the game's; then BOX, FAR, SHOT and PUFF. The code is
# position independent but for one call, the game's own routine (rel32 at REL). SAVE: the entries of the library's table.
#   blank: what the last picture of the main view went without (0 = whole); whole: 1 = the next one must be whole
#   trail: the first of this shot's four pieces that gets its cloud (0 = all of them, 4 = none)
W = dict(blank=4, whole=8, cur=12, code=16, table=20, near=28, clouds=40, count=44, trail=0x4FC)
SPAN = 16                             # ms: a turn at 62 a second
STUBS, ENTER, SAVE, END = {0: 0x30, 4: 0x34, 8: 0x3A}, 0x44, 0x500, 0x700
SRC = '''
    pushfd
    pushad
    cld
    call here
here:
    pop esi
    and esi, 0xffffff00
    xor ebx, ebx
    cmp ebp, __view__
    jne want
    cmp dword ptr [__active__], 0
    je want
    cmp dword ptr [esi + 8], 0
    jne whole
    mov eax, dword ptr [__until__]
    sub eax, dword ptr [__clock__]
    dec eax
    cmp eax, __AHEAD__
    jae whole
    mov ebx, dword ptr [__unseen__]
    and ebx, __VIEW__
whole:
    mov dword ptr [esi + 4], ebx
want:
    mov dword ptr [esi + 12], ebx
    mov eax, ebx
    and eax, 12
    cmp eax, dword ptr [esi + 16]
    je same
    mov dword ptr [esi + 16], eax
    mov cl, 0x00
    mov ch, 0x04
    test al, 4
    je c1
    mov cl, 0x1f
    mov ch, 0x23
c1:
    mov byte ptr [__col1__], cl
    mov byte ptr [__col2__], ch
    mov cl, 0x53
    test al, 8
    je c2
    mov cl, 0xc3
c2:
    mov byte ptr [__sky__], cl
    mov byte ptr [__sky1__], cl
same:
    test ebx, ebx
    je done
    inc dword ptr [esi + 44]
    test bl, 1
    je noground
    mov eax, dword ptr [__near__]
    mov dword ptr [esi + 28], eax
    mov eax, dword ptr [__near__ + 4]
    mov dword ptr [esi + 32], eax
    mov eax, dword ptr [__near__ + 8]
    mov dword ptr [esi + 36], eax
    lea eax, [esi + __STUB0__]
    mov dword ptr [__near__], eax
    mov dword ptr [__near__ + 4], eax
    mov dword ptr [__near__ + 8], eax
noground:
    test bl, 16
    je noclouds
    mov eax, dword ptr [__clouds__]
    mov dword ptr [esi + 40], eax
    mov dword ptr [__clouds__], 0
noclouds:
    test bl, 2
    je nomodels
    mov edx, dword ptr [__canvas__]
    mov dword ptr [esi + 20], edx
    mov ebp, esi
    lea edi, [ebp + __SAVE__]
__CUTS__
nomodels:
done:
    popad
    popfd
    call __scene__
    pushfd
    pushad
    cld
    call here2
here2:
    pop ebp
    sub ebp, __HERE2__
    mov ebx, dword ptr [ebp + 12]
    mov dword ptr [ebp + 12], 0
    test bl, 2
    je l1
    mov edx, dword ptr [ebp + 20]
    lea esi, [ebp + __SAVE__]
__BACK__
l1:
    test bl, 16
    je l2
    mov eax, dword ptr [ebp + 40]
    mov dword ptr [__clouds__], eax
l2:
    test bl, 1
    je l3
    mov eax, dword ptr [ebp + 28]
    mov dword ptr [__near__], eax
    mov eax, dword ptr [ebp + 32]
    mov dword ptr [__near__ + 4], eax
    mov eax, dword ptr [ebp + 36]
    mov dword ptr [__near__ + 8], eax
l3:
    test bl, 32
    je l4
    mov edi, dword ptr [__hbuf__]
    test edi, edi
    je l4
    mov ecx, 0x54780 / 4
    mov eax, __KEY4__
    rep stosd
l4:
    popad
    popfd
    ret
box:
    pushfd
    pushad
    call here3
here3:
    pop esi
    sub esi, __HERE3__
    cmp dword ptr [esi + 4], 0
    je b1
    cmp dword ptr [__mode__], 19
    jne b1
    mov dword ptr [esi + 8], 1
    mov eax, dword ptr [__part__]
    or byte ptr [eax + 32], 32
    push esi
    mov eax, __frame__
    call eax
    pop esi
    mov dword ptr [esi + 8], 0
b1:
    mov eax, __stop__
    call eax
    mov dword ptr [esp + 28], eax
    popad
    popfd
    ret
far:
    mov eax, __ends__
    call eax
    pushfd
    pushad
    call here4
here4:
    pop esi
    test byte ptr [esi - __HERE4__ + 12], 128
    je f2
    movzx edx, byte ptr [__look__]
    inc edx
    xor ecx, ecx
f1:
    inc ecx
    cmp ecx, dword ptr [__rings__]
    jge f2
    cmp dword ptr [ecx * 4 + __ring__], edx
    jle f1
    mov dword ptr [ecx * 4 + __ring__], edx
    inc ecx
    mov dword ptr [ecx * 4 + __ring__], 999
    mov dword ptr [__rings__], ecx
f2:
    popad
    popfd
    ret
shot:
    pushfd
    pushad
    call here5
here5:
    pop esi
    sub esi, __HERE5__
    xor edi, edi
    mov ecx, dword ptr [__turn__]
    lea eax, [ecx - 1]
    cmp eax, __SPAN1__
    jae s2
    mov ebx, dword ptr [__time__]
    mov eax, ebx
    sub eax, ecx
    shr eax, __PIECE__
    shr ebx, __PIECE__
    sub eax, ebx
    lea edi, [eax + 4]
    movzx ebx, word ptr [edx + 14]
    shl ebx, 16
    sub ebx, dword ptr [ebp + 22]
    mov eax, __FLY__
    mul dword ptr [edx + 16]
    cmp ebx, edx
    jl s1
    mov ebx, edx
s1:
    imul ecx, edx
    shr ecx, __SPAN2__
    sub ebx, ecx
    jle s2
    mov eax, dword ptr [ebp + 10]
    imul ebx
    shrd eax, edx, 16
    sub dword ptr [esp + 16], eax
    mov eax, dword ptr [ebp + 14]
    imul ebx
    shrd eax, edx, 16
    sub dword ptr [esp + 24], eax
    mov eax, dword ptr [ebp + 18]
    imul ebx
    shrd eax, edx, 16
    sub dword ptr [esp + 40], eax
s2:
    mov dword ptr [esi + __TRAIL__], edi
    popad
    popfd
    push __streak__
    ret
puff:
    pushfd
    pushad
    call here6
here6:
    pop esi
    mov eax, dword ptr [esp + 40 + 0x3b4]
    cmp eax, dword ptr [esi - __HERE6__ + __TRAIL__]
    jb p1
    popad
    popfd
    push __effect__
    ret
p1:
    mov byte ptr [__aimed__], 0
    popad
    popfd
    ret
'''
HEAD = b'\x9c\x60'                                                        # pushfd, pushad: the beginning of each part


def build(lang, P):
    """the module for a place in memory, where its call of the game's routine is (rel32), where BOX, FAR, SHOT and PUFF are"""
    assert P & 255 == 0
    assert SAVE + sum(b - a + 4 for a, b, _ in CUT) <= END
    cuts, back = [], []
    for a, b, n in CUT:
        k = (b - a) // 4 + 1
        cuts.append('    lea esi, [edx + %d]\n    push esi\n    mov ecx, %d\n    rep movsd dword ptr es:[edi], dword ptr [esi]\n    pop esi\n    xchg esi, edi\n    lea eax, [ebp + %d]\n    mov ecx, %d\n    rep stosd\n    mov edi, esi' % (a, k, STUBS[n], k))
        back.append('    lea edi, [edx + %d]\n    mov ecx, %d\n    rep movsd dword ptr es:[edi], dword ptr [esi]' % (a, k))
    ks = Ks(KS_ARCH_X86, KS_MODE_32)
    s = SRC.replace('__CUTS__', '\n'.join(cuts)).replace('__BACK__', '\n'.join(back))
    ks2 = SPAN.bit_length() - 1; assert SPAN == 1 << ks2 >= 4
    for k, v in dict(AHEAD=AHEAD, VIEW=VIEW3D, SAVE=SAVE, STUB0=STUBS[0], KEY4=hex(KEY * 0x01010101), TRAIL=W['trail'], SPAN1=SPAN - 1, SPAN2=ks2, PIECE=ks2 - 2,
                     FLY=(SPAN << 32) // 6000).items(): s = s.replace('__%s__' % k, str(v))      # (what it flies in SPAN ms: its speed x SPAN / 6000)
    for k, v in AT.items(): s = s.replace('__%s__' % k, hex(v[lang]))
    here = {'HERE%d' % n: 0x1000 for n in range(2, 7)}
    for _ in range(4):
        t = s
        for k, v in here.items(): t = t.replace('__%s__' % k, str(v))
        c = bytes(ks.asm(t, P + ENTER)[0]); at, i = [], 8
        for tail in [b'\xfc\xe8\0\0\0\0\x5d'] + [b'\xe8\0\0\0\0\x5e'] * 4:                   # (cld), call the next line, pop
            i = c.index(HEAD + tail, i); at.append(i); i += len(HEAD + tail)
        new = {'HERE%d' % (n + 2): ENTER + a + (7 if n else 8) for n, a in enumerate(at)}
        if here == new: break
        here = new
    else: raise SystemExit('the places do not settle')
    out = bytearray(ENTER)
    out[0:4] = b'TNND'
    for n, o in STUBS.items(): out[o:o + (5 if n else 3)] = b'\xb0\x01' + (b'\xc2' + struct.pack('<H', n) if n else b'\xc3')
    out += c
    rel = ENTER + at[0] - 4
    assert out[rel - 1] == 0xE8 and struct.unpack_from('<i', out, rel)[0] == AT['scene'][lang] - (P + rel + 4)
    far = ENTER + at[2] - 7
    assert out[far:far + 7] == b'\xb8' + struct.pack('<I', AT['ends'][lang]) + b'\xff\xd0'
    assert len(out) <= W['trail'], len(out)
    return bytes(out), rel, ENTER + at[1], far, ENTER + at[3], ENTER + at[4]


# the calls taken over, what they call in the game
CALLS = (('call', 'scene'), ('box1', 'stop'), ('box2', 'stop'), ('far', 'ends'), ('shot', 'streak'), ('puff1', 'effect'), ('puff2', 'effect'))


def export_cs():
    mods = [build(l, 0x600000) for l in (0, 1)]
    print('// Generated by tools/nodraw.py (python nodraw.py > ../src/TNPlusNoDraw.cs): do not edit.')
    print('// The view without its pixels (ini unseen = 2, for Terra Nova Uplink), English then French. See tools/nodraw.py.')
    print('static class NoDraw\n{')
    print('    public const int Off = 0x1800, List = 0x1F00;  // from the page-aligned XCODE base; List: the writes the game copies')
    print('    public const int View = %d;                    // its bits in the word UNSEEN' % VIEW3D)
    print('    public const int Blank = %d, Count = %d;' % (W['blank'], W['count']))
    print('    public static readonly int[] Rel = { %d, %d };' % (mods[0][1], mods[1][1]))
    print('    // the calls taken over: the view, the clock stopped by a question and by "Paused", the ends of the far rings,')
    print('    // the streak of a shot, the clouds of its trail (two places); what they call in the game, and in the module')
    print('    public static readonly uint[][] Call = {')
    for l in (0, 1): print('        new uint[] { %s },' % ', '.join('0x%X' % AT[k][l] for k, _ in CALLS))
    print('    };')
    print('    public static readonly uint[][] Goal = {')
    for l in (0, 1): print('        new uint[] { %s },' % ', '.join('0x%X' % AT[k][l] for _, k in CALLS))
    print('    };')
    _, _, box, far, shot, puff = mods[0]
    print('    public static readonly int[] Ours = { %d, %d, %d, %d, %d, %d, %d };' % (ENTER, box, box, far, shot, puff, puff))
    print('    public static readonly uint[][] Known = {    // code bytes the module changes, then two it reads next to: address, the game\'s own')
    for l in (0, 1): print('        new uint[] { 0x%X, 0x00, 0x%X, 0x04, 0x%X, 0x53, 0x%X, 0x53, 0x%X, 0x83, 0x%X, 0xF9 },' % (tuple(AT[k][l] for k in ('col1', 'col2', 'sky', 'sky1')) + (AT['look'][l] - 2, AT['look'][l] - 1)))
    print('    };')
    print('    public static readonly string[] Code = {')
    assert mods[0][1:] == mods[1][1:]
    for m in mods:
        h = m[0].hex().upper()
        print('        ' + ' +\n        '.join('"%s"' % h[k:k + 160] for k in range(0, len(h), 160)) + ',')
    print('    };\n}')


if __name__ == '__main__': export_cs()
