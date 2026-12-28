# ============================================================
#  smoke_cloud.py - thick_smoke: a smoke grenade's cloud as a real smoke screen, that shots open
#
#  python smoke_cloud.py cs EN FR      writes src/TNPlusSmoke.cs (EN, FR: the games' programs in memory, from 0x1AB000)
#  python smoke_cloud.py size          what is in each room, and what is left there
#
#  The game draws a smoke particle as a disc 40 / distance pixels wide, one pixel beyond 10 units, whatever the
#  display: in 1280x720 that is a sixteenth of the surface it had in 320x400. Its particle engine (EN 0x2A3C70 to
#  0x2A6B80, the same code in the French game 16 bytes lower) knows two ways to draw a system: points (record +0xC = 0,
#  the only one its records ask for) and lines (1, 0x2A538C). The lines' routine never runs: ours starts there and goes on
#  in ROOMS, routines nothing calls, jumps to or points at, in both games. A record of our own (number 1 of the table, a
#  preset nothing uses) asks for it. The two effects of the smoke grenade (0x35BAA8 and 0x35BC84, one for each of the
#  game's two impact tables) name that record in place of number 11, which the trees and explosions keep. All of it is
#  data, or code that never ran: it can be written while the game runs.
#
#  The cloud: the engine moves the particles (straight, no brake); the drawer takes 3 in 8 of them as puffs, fewer from
#  near, and brakes them (x T / (T + age): most of the way in the first second; one that comes back later shows softly in
#  its place, or they would all leave the middle again together). It adds them up at points 4, 8, 16 or 32
#  pixels apart: how thick, and the mean of their greys, where the puffs in front count more (light on top). Between these
#  points thickness and grey run smoothly, by blocks of 4 x 4 pixels at the edges and 8 x 4 inside, so the cost does not
#  grow with the number of puffs and no square shows. Which pixels of a block are smoke: a blue noise of 16 x 16 pixels
#  (GRAIN), no mesh. The greys are 29 to 44 of the palette, the same in every mission, darker where the world is dark.
#  When a cloud is drawn, once a view, and what the ground hides of its foot: see `order`.
#  What the cloud stops, the holes that shots make in it, and what happens when the engine has no particle left: see below.
#  Since then the smoke is really transparent: see BLOCK and `blend`. TN+ makes a table from the mission's colours, and each pixel
#  is mixed once, with what is behind it; the blue noise only chooses between two close colours. The dots above are what is drawn
#  while there is no table yet, and where the game had no memory for it. (The game's own veils, laid several times over, turn blue
#  or orange in some palettes: tried and dropped.)
# ============================================================
import base64, hashlib, os, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
# where our code and tables are: (EN, FR, bytes free in both, what goes there in this order). Before taking another place, ask
# free_rooms.py: it follows the two original programs, and tells a place that can run. Never the end of the last page of
# the code (from 0x354940 / 0x354BC0 on): the wide menus sit there, at 0x354C00 in both games (menu_wide.py)
ROOMS = (
    (0x2A538C, 0x2A537C, 795, ('entry', 'eight', 'four', 'full', 'V0')),     # the lines' routine, which the engine calls
    (0x34BC14, 0x34BE94, 1624, ('main', 'proj', 'window', 'after', 'VT', 'solid', 'clear')),
    (0x2A5BF4, 0x2A5BE4, 150, ('lum', 'cam', 'wipe', 'hclear')),
    (0x295FB0, 0x295FA0, 734, ('roll', 'ask', 'ray', 'span', 'rise')),                            # the cover; `roll` first: the switch points at it
    (0x2F1F50, 0x2F2140, 432, ('holes',)),
    (0x2FEFBE, 0x2FF24E, 447, ('sample', 'hue')),
    (0x33733F, 0x3375BF, 442, ('strips',)),                                      # this one and the next three: one long routine, 2544 bytes
    (0x337500, 0x337780, 432, ('punch', 'along', 'live', 'edge', 'cast', 'stamp')),
    (0x3376C0, 0x337940, 448, ('cells', 'cells1', 'cells2', 'cells3', 'boom', 'born')),
    (0x337880, 0x337B00, 960, ('V5', 'V6', 'axis')),
    (0x30F5FE, 0x30F87E, 408, ('smooth', 'small', 'ir4', 'ir8')),
    (0x2C56FE, 0x2C578E, 428, ('open', 'make', 'age', 'flat')),
    (0x248179, 0x248179, 409, ('pool', 'thin', 'focal', 'known')),
    (0x269838, 0x269848, 512, ('V1', 'again')),
    (0x32ACFC, 0x32AF7C, 488, ('V2', 'hour')),
    (0x2F459C, 0x2F478C, 1141, ('V3', 'V4', 'spot', 'way', 'first')),
    (0x30E3B8, 0x30E638, 456, ('V7',)),
    (0x338000, 0x338280, 4400, ('mode', 'raw', 'kinds', 'veil', 'hrow')),   # the end of that long routine: the smoke as a mix of colours
    (0x29628E, 0x29627E, 1434, ('walk', 'walk2', 'turn', 'cell', 'fire', 'next1', 'kept', 'away', 'thing', 'crest', 'gate', 'far', 'far2', 'shade')),   # the rest of the routines where the cover is. When a cloud is drawn: see `order`
    (0x337C40, 0x337EC0, 960, ('few', 'foot', 'root', 'dot', 'fade')),                # and the ground under it
)
LANG = {'en': dict(code=0, low=0, data=0, ray=0, call=0, ask=0), 'fr': dict(code=-16, low=0x20, data=0xB0, ray=0x150, call=0x1F0, ask=0)}
# The mix of colours. BLOCK: a block of the game's own memory, asked for when a cloud is first drawn; its address goes in VAR, in
# the place of a behaviour no record names. TN+ (src/TNPlusBlend.cs, the same numbers) fills it with tables made from the mission's colours.
BLOCK = dict(stamp=4, want=8, drawn=12, alive=16, N=0x3000, S=0x8000, save=0xF800, H0=0x10700, H1=0x10C80, RV=0x11200, RN=0x11500, T=0x12000, swap=0x48000, F=0xA2000, size=0xC1800)
RECORD, BEHAV, EFFECTS = 0x35C390 + 0x44, 0x35C290 + 9 * 8, (0x35BAA8 + 7, 0x35BC84 + 7)      # (EN; FR + 0x20)
RING, SLOTS, CLOCK = 0x35C390 + 5 * 0x44, 11, 0x446AE8       # the holes: 12 bytes each, in the records 5 and 6, which no effect of the game names; the game's clock, ms

# DEAR: what costs in DOSBox is not what costs on a real 486 (measured in the running game, 26/12/2026). A look into memory or a
# write is some ten instructions of the PC, and before the first one of a row DOSBox puts the flags aside; it brings them back, at the
# price of three or four looks, when the next instruction leaves some of them as they were: ror, rol, inc, dec, adc, or reads
# them, as a jump does. So in the loops that run for every pixel: no `ror`, no `dec [counter]; jnz` (see `less`), sums done with `lea`, limits without
# jumps (see KEEP). `bswap`, `setcc`, `bt` and `cmc` are not translated at all: 35 to 45 ns each. A call and its return, or `pushad` and
# `popad`: 16 to 25 ns. Byte registers inside a wider one cost nothing more.

# the C library's own malloc, in the two games, and how it begins: it answers 0 when there is no room, and does nothing else. Not the
# game's (0x35F4A4), which ends the game with a message when there is no room and can hand out the map's buffer for this size while no
# mission is played; nor the one between the two (0x2FCD80), which first throws out every picture the game keeps, in the middle of a drawing
MALLOC = dict(en=(0x2DF631, '53515206'), fr=(0x2DF781, '53515206'))
VAR = BEHAV + 8                                   # (after the holes there is one word left, and PEND is there)

# --- what can be tuned -------------------------------------------------------------------------------------------------
B = dict(n=256, scale=180, h=127, z1=84, l0=130, l1=250, pc=84,           # the record: how many, size of the whole,
         tau=26, dome=.3,                                                  # speeds, lives (turns of 32 ms, 255 at most), % that come back
         stay=80, thick=57, gone=106,                                   # until when they do; when the cloud begins to clear, and is gone, in 256 ms: see LIFE
         r0=.42, r1=1.10,                                                  # radius of the puffs, in units
         puffs=112, sel=3, few=5,
         c8=300, c16=400, c32=1000,                                        # from how wide a cloud on the points are 8, 16, 32 pixels apart
         near=48, veil=40, far=8, rim=3,                                   # a mix thickens slower: from near to veil at `far` / 4 units, and begins at rim
         m16=240, m32=900,                                                 # and how wide it is for points 16 and 32 pixels apart
         soft=72, edge=6, inside=13, infrared=10,                          # how fast it closes, where it begins; points in 16 from inside, in infrared
         light=215, contrast=7, octave=9,                                 # its greys, against the mean of the world's own; a puff 1.8 units nearer counts twice
         most=150)                                                         # the thickness a hole has to take away, at most
C = dict(B, n=384, scale=290, pc=86, r0=.60, r1=1.65)
VERSIONS = {'B': B, 'C': C}
# LIFE. The engine takes one from the life of each particle every 32 ms of the game's clock (0x2A4978; it counts by 4 ms and drops the
# rest at each picture, so a life is up to a fifth longer at 60 pictures a second and more). At 0 (0x2A62DC) the particle begins again with
# a chance of `pc` %, or is gone for good; under 10 particles none begins again. Nothing else ends a cloud: its object goes when it
# has none left. With that alone a cloud melts by the same part every 6 s and never seems to end: half of it was there at 25 s, a fifth at
# 60 s, and as the drawer makes up for those that are gone, it looked as thick as ever for most of a minute. So ours has an hour: `born`
# notes when the cloud was made (in the last byte of its line of 0x421A04, which the engine moves with the line and never writes; only
# ways of drawing that no record asks for read it). From `thick` on, `fade` thins it, in one place for the eye (`clear`) and
# for the looks and trial shots it stops (`ray`), down to nothing at `gone`: what is seen through can be seen through by all. `again`,
# in place of the chance the engine draws, answers no once `stay` is over: what is left, unseen, goes within one life.
for v in (B, C): assert 41 <= v['gone'] - v['thick'] <= 64 and v['stay'] < v['gone'] < 128 and v['l1'] < 256, 'see `fade`; the hour is a byte'
# The holes. A radius is in 1/64 of a unit, a strength in 1/32 of a shot. One shot takes half of the cloud's thickness
# away in its middle, for the eye as for the shots and the looks. `life`: ms, and ms for each 1/64 of radius. `reach`: how
# far before or behind a cloud's middle, in units, a hole can begin and still be one of that cloud. `deep`: how far behind
# its middle the smoke goes on: from inside, a hole is drawn as wide as it is 5/8 of the way out, not as it is near the eye.
HOLE = dict(shot=29, widest=52, more=4, small=96, big=128, power=18, limit=96, near=20, life=(1480, 18), reach=3.2, deep=2.0)


def record(v):
    return struct.pack('<17i', v['n'], v['scale'], 8, 1, 8, 9, v['h'], -v['z1'], v['z1'], 0, v['l0'], v['l1'], 0, 0, 0, 0, v['pc'])


BEHAVIOUR = bytes([0, 0, 0, 0, 1, 3, 1, 1])       # number 9: turns slowly on itself, a dead particle comes back from record 1

NAMES = ['QX', 'QY', 'CNT', 'NPF', 'X0', 'X1', 'Y0', 'Y1', 'NC', 'SH', 'CW', 'BAND', 'Y', 'BP', 'FEW', 'SEL', 'YS', 'STEP', 'NB', 'JP',
         'BACK', 'PH', 'LUM', 'CAP', 'R8', 'FAC', 'ZC', 'XP', 'YP', 'ZP', 'OUT', 'R4', 'NH', 'CX', 'CY', 'RAD', 'K2', 'TOP', 'HALF', 'CNT2', 'AGE', 'OWN',
         'FADE', 'DIST', 'GROW', 'GX', 'GY', 'GN', 'GQ', 'GSL', 'GLO',
         'BL', 'DRAW', 'HN', 'BIAS', 'TA', 'TB', 'PHF', 'PHS', 'PHN', 'DY', 'DDY', 'S2', 'SV', 'XH', 'OVER', 'YT', 'HL', 'HR', 'GA', 'GS', 'RA', 'RB', 'RAS', 'RBS', 'U0', 'U1', 'HS', 'HX', 'SK', 'SL', 'HP', 'A0', 'SFT', 'EDG', 'KN', 'SLOPE', 'SPREAD']
assert len(set(NAMES)) == len(NAMES), 'two numbers of the frame with one name'
L = {k: 4 * i for i, k in enumerate(NAMES)}
MAXP = 164                                        # points a row, at most: 1200 / 8 + 1 and some
ACC = 4 * len(NAMES)                              # at each point of the row: thickness, weight, weighted grey
ROWP = ACC + 12 * MAXP                            # row above (thickness 8.8, grey 8.7), then its change for 4 rows of pixels, then what each cell needs
ROWN = ROWP + 12 * MAXP                           # row below
DIFF, KIND = 4 * MAXP, 8 * MAXP
PUFF = ROWN + 4 * MAXP

GREYS = bytes((1, 9, 5, 13, 1, 9, 5, 13, 11, 3, 15, 7, 11, 3, 15, 7))              # two rows alike: worked out once for both
# 16 x 16 pixels: rank of each, 0 to 255 (void and cluster, sigma 1.5): the first that are smoke, the next... with no pattern
GRAIN = base64.b64decode('6QPNe0qRdUCnfgzX8bZYNqSOILehHc/qJ7xSjWIPiW8u2lw582Y1Vpn1H60szu7AVft0wwvdroQHXdw+d59FHoYImkmKbRrI5HCQv/4AbLPKN6vVLe+ePyqyFDFP2ZPmE2rsF1+1Tnr3WtSBqGEpRqCCS8Z/Adu+EZtD8gq7ffm53yGm/DyWJmTMcyOL0hhbBTpljzBu54OsM+CjUetCmPDQtAnWwVkN+k0EuGkvyXGMUHz0SByiQcSSeegbhbAlEKUZXpW6eO0oYNM7nP1U4b09xeUka9gVh7ESV8cGNGh2+CuIqjhTneMy9nKpgNGUr0xj3g7/wgJny0eXIkTiFg==')


def grain(n):
    """the masks of the n-th of the 8 blocks of 8 x 4 pixels of GRAIN, for 1 to 14 sixteenths of smoke"""
    x0, y0 = n % 2 * 8, n // 2 * 4
    return bytes(255 * (GRAIN[(y0 + y) * 16 + x0 + x] < 16 * a) for a in range(1, 15) for y in range(4) for x in range(8))


def frame(v): return PUFF + (v['puffs'] + SLOTS) * 16


def m(k, extra=0): return 'dword ptr [esp + %d]' % (L[k] + extra)


def less(k, to, extra=4):
    """one less in a counter of the frame, back to `to` until it is 0; eax is lost. Not `dec [k]; jnz`: see DEAR"""
    return 'mov eax, %s\nlea eax, [eax - 1]\nmov %s, eax\ntest eax, eax\njnz %s' % (m(k, extra), m(k, extra), to)


P = 'pu' + 'sh'


def ROWS(w, mask):
    """four rows of w pixels. eax: the grey (0 to 239, four times), ecx: its lines of masks (8 pixels a row)"""
    t = []
    for r in (0, 2):                              # (two rows with the same grey pattern at a time)
        t += ['lea edx, [eax + %#x]' % struct.unpack('<I', GREYS[4 * r:4 * r + 4]), 'shr edx, 4', 'and edx, 0x0F0F0F0F', 'add edx, 0x1D1D1D1D']
        for row, base in ((r, 'edi'), (r + 1, 'edi + ebx')):
            for o in range(0, w, 4):
                if not mask: t.append('mov dword ptr [%s + %d], edx' % (base, o)); continue
                q = 'edx' if row & 1 and o == w - 4 else 'ebp'
                if q == 'ebp': t.append('mov ebp, edx')
                t += ['xor %s, dword ptr [%s + %d]' % (q, base, o), 'and %s, dword ptr [ecx + %d]' % (q, 8 * row + o), 'xor dword ptr [%s + %d], %s' % (base, o, q)]
        t.append('lea edi, [edi + ebx*2]')
    return '\n'.join(t) + '\nret'


def drawer(lang, v, at):
    """name -> source of everything that draws. at: name -> address"""
    A = lambda a: hex(a + LANG[lang]['data'])
    pu = 2048 * 32 / v['scale']                   # a unit in particle units
    r0 = round(v['r0'] * pu); dr = round((v['r1'] - v['r0']) * pu / 15)
    FR = frame(v); canvas = A(0x44B1A0); ring = hex(RING + LANG[lang]['low'])
    MAT = FR + 12 + 0x24                          # the caller's caller's: world to camera, 3 rows of 3, then where the world's origin is
    pattern = [struct.unpack('<I', GREYS[4 * r:4 * r + 4])[0] for r in range(4)]
    return {
        # a full pool can leave a cloud of one or two particles with none until the next turn: nothing to draw then, and the
        # drawer divides by their number
        'entry': f"""
            test ebx, ebx
            jnz more
            ret
        more: jmp {at['gate']:#x}
        """,
        # |row at ebx| / 4 -> eax, ebx on the next row; ecx, edx, edi lost
        'focal': """
            xor ecx, ecx
            lea edi, [ecx + 3]
        f1: mov eax, dword ptr [ebx]
            sar eax, 2
            imul eax, eax
            add ecx, eax
            add ebx, 4
            dec edi
            jnz f1
            xor edx, edx
            mov edi, 0x40000000
        f2: lea eax, [edx + edi]
            shr edx, 1
            cmp ecx, eax
            jb f3
            sub ecx, eax
            add edx, edi
        f3: shr edi, 2
            jnz f2
            mov eax, edx
            ret
        """,
        # the puff's place (XP, YP, ZP) along the row at ebx -> eax, 16.16 units; edx lost, ebx on the next row
        'axis': f"""
            mov eax, dword ptr [ebx]
            imul eax, {m('XP', 4)}
            mov edx, dword ptr [ebx + 4]
            imul edx, {m('YP', 4)}
            add eax, edx
            mov edx, dword ptr [ebx + 8]
            imul edx, {m('ZP', 4)}
            add eax, edx
            sar eax, 8
            add ebx, 12
            ret
        """,
        # how old the cloud is -> eax, in turns of 32 ms: the oldest of one particle in four (esi: the first). all lost but esi
        'age': f"""
            mov ecx, {m('CNT', 4)}
            mov edi, esi
            xor ebx, ebx
        q1: movsx ebp, byte ptr [edi + 8]
            test ebp, ebp
            jz q2
            movsx eax, word ptr [edi + 4]
            cdq
            idiv ebp
            cmp eax, ebx
            jle q2
            mov ebx, eax
        q2: add edi, 48
            sub ecx, 4
            jg q1
            mov eax, ebx
            ret
        """,
        # one side of a puff, in points. ebp: centre, radius (words); ebx where the points begin, edx how many
        # -> place at the first point, step (words, 4096 = the radius), first point, how many (bytes)
        'span': f"""
            movsx eax, word ptr [ebp]
            sub eax, ebx
            movzx esi, word ptr [ebp + 2]
            mov ecx, {m('SH', 8)}
            lea edi, [eax + esi]
            mov ebx, eax
            sub ebx, esi
            sar ebx, cl
            jns s1
            xor ebx, ebx
        s1: mov byte ptr [ebp + 4], bl
            sar edi, cl
            inc edi
            cmp edi, edx
            jle s2
            mov edi, edx
        s2: sub edi, ebx
            jg s3
            xor edi, edi
        s3: mov edx, edi
            mov byte ptr [ebp + 5], dl
            shl ebx, cl
            sub ebx, eax
            mov eax, ebx
            shl eax, 12
            cdq
            idiv esi
            mov word ptr [ebp], ax
            mov eax, {m('CW', 8)}
            shl eax, 12
            cdq
            idiv esi
            mov word ptr [ebp + 2], ax
            ret
        """,
        'lum': f"""
            mov esi, {A(0x44AE90)} + {162 * 3}
            mov ecx, 210
            xor edx, edx
            xor eax, eax
        lum:
            mov al, byte ptr [esi + ecx - 1]
            add edx, eax
            dec ecx
            jnz lum
            ret
        """,
        'four': ROWS(4, True), 'full': ROWS(8, False), 'eight': ROWS(8, True),
        # what is at CX, CY, ZC of the camera and RAD wide -> its place and radius on the screen, written at edi, place in ecx, ebx.
        # "ja": too far aside
        'proj': f"""
            mov eax, {m('RAD', 4)}
            mov ebx, eax
            imul eax, {m('QX', 4)}
            xor edx, edx
            div {m('ZC', 4)}
            inc eax
            inc eax
            mov word ptr [edi + 2], ax
            mov eax, ebx
            imul eax, {m('QY', 4)}
            xor edx, edx
            div {m('ZC', 4)}
            inc eax
            inc eax
            mov word ptr [edi + 8], ax
            mov eax, {m('CX', 4)}
            imul dword ptr [{A(0x4219FC)}]
            idiv {m('ZC', 4)}
            mov ecx, dword ptr [{A(0x4219F0)}]
            sar ecx, 16
            add ecx, eax
            mov eax, {m('CY', 4)}
            imul dword ptr [{A(0x4219F8)}]
            idiv {m('ZC', 4)}
            mov ebx, dword ptr [{A(0x4219EC)}]
            sar ebx, 16
            add ebx, eax
            mov word ptr [edi], cx
            mov word ptr [edi + 6], bx
            lea edx, [ecx + 16000]
            cmp edx, 32000
            ja j1
            lea edx, [ebx + 16000]
            cmp edx, 32000
        j1: ret
        """,
        'main': f"""
            {P} esi
            {P} edi
            {P} ebp
            sub esp, {FR}
            mov {m('CNT')}, ebx
            mov esi, edx
            ; how many in 8 are puffs: more and more as particles go, so that the cloud stays whole until a third is left
            mov eax, {v['sel'] * v['n']}
            cdq
            div ebx
            mov {m('SEL')}, eax
            mov ebx, {A(0x421930)}
            call {at['focal']:#x}
            imul eax, dword ptr [{A(0x4219FC)}]
            shr eax, 6
            mov {m('QX')}, eax
            call {at['focal']:#x}
            imul eax, dword ptr [{A(0x4219F8)}]
            shr eax, 6
            mov {m('QY')}, eax
            mov eax, 0x7FFF
            mov {m('X0')}, eax
            mov {m('Y0')}, eax
            neg eax
            mov {m('X1')}, eax
            mov {m('Y1')}, eax
            lea edi, [esp + {PUFF}]
            mov {m('OUT')}, edi
            ; from near, fewer of them: they are enough to fill the view
            call {at['few']:#x}
            mov {m('FEW')}, eax
            and {m('NPF')}, 0
            call {at['age']:#x}
            mov {m('AGE')}, eax
            mov eax, dword ptr [{A(0x421A10)}]        ; the system the engine draws
            call {at['fade']:#x}
            mov {m('FADE')}, eax
            test eax, eax
            jz none
        puff:
            mov al, byte ptr [esi + 6]
            xor al, byte ptr [esi + 7]
            and al, 7
            cmp al, byte ptr [esp + {L['SEL']}]
            jae nextpuff
            mov eax, esi
            shr eax, 2
            and al, 7
            cmp al, byte ptr [esp + {L['FEW']}]
            ja nextpuff
            mov eax, {m('AGE')}
            movsx ecx, byte ptr [esi + 8]
            jecxz old
            movsx eax, word ptr [esi + 4]
            cdq
            idiv ecx
        old:
            mov {m('OWN')}, eax
            ; its place: as if it were as old as the cloud. One that has just come back is not in the middle again
            mov eax, {m('AGE')}
            mov ebx, ecx
            imul ebx, eax
            test ebx, ebx
            jns up
            neg ebx
        up: lea edi, [eax + {v['tau']}]
            mov eax, {v['tau'] << 15}
            cdq
            idiv edi
            mov {m('FAC')}, eax
            imul ebx, eax
            shr ebx, 15
            mov {m('ZP')}, ebx
            imul ecx, ecx
            imul ecx, ecx, {round(v['dome'] * 65536 / (v['z1'] / 2.4) ** 2)}
            sub ecx, 0x10000
            neg ecx
            jns dm
            xor ecx, ecx
        dm:
            imul eax, ecx
            shr eax, 16
            movsx ecx, byte ptr [esi + 6]
            imul ecx, {m('AGE')}
            imul ecx, eax
            sar ecx, 15
            mov {m('XP')}, ecx
            movsx ecx, byte ptr [esi + 7]
            imul ecx, {m('AGE')}
            imul ecx, eax
            sar ecx, 15
            mov {m('YP')}, ecx
            mov edi, {m('OUT')}
            mov ebx, {A(0x421948)}
            call {at['axis']:#x}
            ; how much its grey counts: twice as much for each 1.8 units nearer
            imul ecx, eax, {v['octave']}
            sar ecx, 16
            sub ecx, 48
            neg ecx
            jns w1
            xor ecx, ecx
        w1: cmp ecx, 100
            jle w2
            mov ecx, 100
        w2: mov edx, ecx
            and edx, 15
            add edx, 16
            shr ecx, 4
            shl edx, cl
            shr edx, 4
            mov word ptr [edi + 14], dx
            mov ecx, dword ptr [{A(0x42195C)}]
            add ecx, eax
            mov {m('ZC')}, ecx
            sub ecx, 0x6600
            sar ecx, 10
            jle nextpuff
            movzx eax, byte ptr [esi + 10]            ; it goes in .8 s too
            add eax, eax
            cmp eax, ecx
            jle a1
            mov eax, ecx
        a1: cmp eax, 63
            jle a2
            mov al, 63
        a2: mov ecx, {m('OWN')}
            inc ecx
            inc ecx
            cmp ecx, {m('AGE')}
            jge a3
            add ecx, ecx                              ; it comes back: it shows in .8 s
            cmp eax, ecx
            jle a3
            mov eax, ecx
        a3: mov byte ptr [edi + 12], al
            imul eax, {m('ZP')}, {round(24 * 256 / (v['z1'] * .43 * v['tau']))}
            shr eax, 8
            mov dl, byte ptr [esi + 7]
            and dl, 7
            lea eax, [eax + edx*2 + 5]
            mov byte ptr [edi + 13], al
            imul eax, {m('FAC')}, 333
            sar eax, 15
            sub eax, 448
            neg eax
            cmp eax, 256
            jle g1
            mov eax, 256
        g1: mov cl, byte ptr [esi + 6]
            and ecx, 15
            imul ecx, ecx, {dr}
            add ecx, {r0}
            imul ecx, eax
            shr ecx, 8
            mov {m('RAD')}, ecx
            mov ebx, {A(0x421930)}
            call {at['axis']:#x}
            add eax, dword ptr [{A(0x421954)}]
            mov {m('CX')}, eax
            call {at['axis']:#x}
            add eax, dword ptr [{A(0x421958)}]
            mov {m('CY')}, eax
            call {at['proj']:#x}
            ja nextpuff
            movsx eax, word ptr [edi + 8]
            imul edx, eax, 5
            shr edx, 4
            sub ebx, edx
            mov word ptr [edi + 6], bx
            lea edx, [ebx + eax]
            cmp edx, {m('Y1')}
            jle e1
            mov {m('Y1')}, edx
        e1: sub ebx, eax
            cmp ebx, {m('Y0')}
            jge e2
            mov {m('Y0')}, ebx
        e2: movsx eax, word ptr [edi + 2]
            lea edx, [ecx + eax]
            cmp edx, {m('X1')}
            jle e3
            mov {m('X1')}, edx
        e3: sub ecx, eax
            cmp ecx, {m('X0')}
            jge e4
            mov {m('X0')}, ecx
        e4: add {m('OUT')}, 16
            inc {m('NPF')}
            cmp {m('NPF')}, {v['puffs']}
            jae enough
        nextpuff:
            add esi, 12
            dec {m('CNT')}
            jnz puff
        enough:
            cmp {m('NPF')}, 0
            je none
            jmp {at['holes']:#x}
        none:
            add esp, {FR}
            pop ebp
            pop edi
            pop esi
            ret
        """,
        # row of the camera at ebx by the place at esi (1/64 of a unit) -> ecx, 16.16; ebx on the next row
        'cam': """
            xor ecx, ecx
            lea edi, [ecx + 3]
        kr: movsx eax, word ptr [esi]
            imul dword ptr [ebx]
            shrd eax, edx, 6
            add ecx, eax
            inc esi
            inc esi
            add ebx, 4
            dec edi
            jnz kr
            sub esi, 6
            ret
        """,
        # the holes that are open now, a puff each after the cloud's; then all the drawing
        'holes': f"""
            lea ebx, [esp + {MAT}]                    ; (its rows are not 1 long: the view's shape is in them)
            call {at['focal']:#x}
            imul eax, dword ptr [{A(0x4219FC)}]
            shr eax, 4
            mov {m('QX')}, eax
            call {at['focal']:#x}
            imul eax, dword ptr [{A(0x4219F8)}]
            shr eax, 4
            mov {m('QY')}, eax
            mov {m('CNT')}, {SLOTS}
            and {m('NH')}, 0
            mov esi, {ring}
        h1: movzx eax, byte ptr [esi + 6]
            test eax, eax
            jz h9
            mov {m('RAD')}, eax
            call {at['live']:#x}
            test eax, eax
            jz h9
            imul eax, {m('RAD')}
            shr eax, 4
            cmp eax, 255
            jle h2
            mov eax, 255
        h2: mov ebp, eax
            lea ebx, [esp + {MAT}]
            call {at['cam']:#x}
            add ecx, dword ptr [esp + {MAT + 36}]
            mov {m('CX')}, ecx
            call {at['cam']:#x}
            add ecx, dword ptr [esp + {MAT + 40}]
            mov {m('CY')}, ecx
            call {at['cam']:#x}
            add ecx, dword ptr [esp + {MAT + 44}]
            mov {m('ZC')}, ecx
            cmp ecx, 0x4000
            jl h9
            sub ecx, dword ptr [{A(0x42195C)}]        ; not in another cloud, before or behind this one
            mov eax, ecx
            cdq
            xor eax, edx
            sub eax, edx
            mov edx, {m('RAD')}
            shl edx, 10
            add edx, {round(HOLE['reach'] * 65536)}
            cmp eax, edx
            jg h9
            ; from inside, a shot opens a window where it goes, not the whole view: the smoke behind and beside it stays
            mov ebx, dword ptr [{A(0x42195C)}]
            add ebx, {round(HOLE['deep'] * 65536)}
            lea ebx, [ebx + ebx*4]
            sar ebx, 3
            mov ecx, {m('ZC')}
            cmp ecx, ebx
            jge h3
            mov eax, {m('RAD')}
            imul eax, ecx
            xor edx, edx
            div ebx
            inc eax
            mov {m('RAD')}, eax
        h3: sub ecx, 0x4000                           ; and it goes softly when one walks through it
            cmp ecx, 0x8000
            jge h4
            imul ebp, ecx
            shr ebp, 15
        h4: mov edi, {m('OUT')}
            mov eax, ebp
            movzx eax, al
            mov dword ptr [edi + 12], eax             ; (no weight: a hole)
            call {at['proj']:#x}
            ja h9
            add {m('OUT')}, 16
            inc {m('NH')}
        h9: add esi, 12
            dec {m('CNT')}
            jnz h1
            call {at['mode']:#x}
            call {at['window']:#x}
            jbe out
            call {at['foot']:#x}
            ; row after row of points; between two of them, the pixels
            and {m('BAND')}, 0
        band:
            call {at['sample']:#x}
            call {at['clear']:#x}
            call {at['shade']:#x}
            call {at['cells']:#x}
            inc {m('BAND')}
            cmp {m('BAND')}, 1
            je band
            call {m('DRAW')}
            mov eax, {m('CW')}
            add eax, {m('Y')}
            mov {m('Y')}, eax
            cmp eax, {m('Y1')}
            jl band
        out:
            add esp, {FR}
            pop ebp
            pop edi
            pop esi
            ret
        """,
        # how strong the hole at esi still is -> eax (0: none, and the slot is free again); ecx, edx lost
        'live': f"""
            movzx ecx, byte ptr [esi + 6]
            imul ecx, ecx, {HOLE['life'][1]}
            add ecx, {HOLE['life'][0]}
            mov eax, dword ptr [{A(CLOCK)}]
            sub eax, dword ptr [esi + 8]
            js l2                                     ; from before a mission begun again, or a save loaded
            sub ecx, eax
            jle l2
            imul eax, ecx, 320
            movzx ecx, byte ptr [esi + 6]
            imul ecx, ecx, {HOLE['life'][1]}
            add ecx, {HOLE['life'][0]}
            cdq
            idiv ecx
            cmp eax, 256
            jle l1
            mov eax, 256
        l1: movzx edx, byte ptr [esi + 7]
            imul eax, edx
            shr eax, 8
            ret
        l2: mov byte ptr [esi + 6], 0
            xor eax, eax
            ret
        """,
        # which part of the view, points how far apart; every puff's place among them. "jbe": nothing to draw
        'window': f"""
            mov esi, dword ptr [{canvas}]
            movsx eax, word ptr [esi + 0x2E]
            mov ebx, {m('X0', 4)}
            sub ebx, eax
            jge x1
            xor ebx, ebx
        x1: movsx ebp, word ptr [esi + 0x36]
            sub ebp, eax                              ; the view's width
            mov edx, {m('X1', 4)}
            sub edx, eax
            cmp edx, ebp
            jle x2
            mov edx, ebp
        x2: mov ecx, 2
            cmp {m('BL', 4)}, 1                        ; (a mix: never less than 8, the edge does not follow the points)
            cmc
            adc ecx, 0
            cmp word ptr [esi + 8], 400
            jbe x4
            mov eax, edx
            sub eax, ebx
            cmp {m('BL', 4)}, 0
            jne x8
            cmp eax, {v['c8']}
            jle x4
            inc ecx
            cmp eax, {v['c16']}
            jle x4
            inc ecx
            cmp eax, {v['c32']}
            jle x3
            inc ecx
            jmp x4
        x8: cmp eax, {v['m16']}
            jle x4
            inc ecx
            cmp eax, {v['m32']}
            jle x4
            inc ecx
            jmp x4
        x3: cmp eax, 960                              ; a hole is small: points twice as close while there is one
            jg x4
            cmp {m('NH', 4)}, 0
            je x4
            dec ecx
        x4: xor eax, eax
            inc eax
            shl eax, cl
            lea edi, [eax - 1]
            test ebp, edi
            jz x5
            dec ecx
            mov eax, ebp
            shr eax, cl
            cmp eax, 160
            ja x7
            cmp ecx, 2
            jge x4
        x7: inc ecx
        x5: mov eax, 1
            shl eax, cl
            mov {m('SH', 4)}, ecx
            mov {m('CW', 4)}, eax
            mov edi, eax
            shr edi, 3
            mov {m('NB', 4)}, edi
            sar ebx, cl
            lea edx, [edx + eax - 1]
            sar edx, cl
            sar ebp, cl
            cmp edx, ebp
            jle x6
            mov edx, ebp
        x6: sub edx, ebx
            jle nowin
            mov {m('NC', 4)}, edx
            shl ebx, cl
            movsx edx, word ptr [esi + 0x2E]
            add ebx, edx
            mov {m('X0', 4)}, ebx
            movsx eax, word ptr [esi + 0x32]
            mov {m('TOP', 4)}, eax
            mov edx, {m('Y0', 4)}
            sub edx, eax
            jge y1
            xor edx, edx
        y1: sar edx, cl
            shl edx, cl
            add edx, eax
            mov {m('Y', 4)}, edx
            movsx eax, word ptr [esi + 0x3A]
            cmp eax, {m('Y1', 4)}
            jge y2
            mov {m('Y1', 4)}, eax
        y2: cmp edx, {m('Y1', 4)}
            jge nowin
            ; the grain and the greys through plain memory, or through the infrared display's own table
            mov eax, {m('DIST', 4)}                    ; (how far it is, not how deep in the view: the same when one looks aside)
            sub eax, 0x18000                          ; `inside` up to 1.5 units from the middle, full at 2.5 and beyond, with no step between
            lea eax, [eax + eax*2]                    ; (15/16 looks full, and costs twice as much)
            sar eax, 8
            jns i1
            xor eax, eax
        i1: add eax, {v['inside'] << 8}
            cmp eax, 0x1000
            jle i2
            mov eax, 0x1000
        i2: mov {m('R8', 4)}, {at['eight']:#x}
            mov {m('R4', 4)}, {at['four']:#x}
            cmp dword ptr [esi + 0x20], 0
            je i3
            mov eax, {v['infrared'] << 8}
            mov {m('R8', 4)}, {at['ir8']:#x}
            mov {m('R4', 4)}, {at['ir4']:#x}
        i3: mov {m('CAP', 4)}, eax
            ; how light this world is: the mean of the colours of its ground and sky
            call {at['lum']:#x}
            mov {m('LUM', 4)}, edx
            lea ebp, [esp + {PUFF + 4}]
            mov eax, {m('NPF', 4)}
            add eax, {m('NH', 4)}
            mov {m('NPF', 4)}, eax
            mov {m('CNT', 4)}, eax
        conv:
            mov ebx, {m('X0', 4)}
            mov edx, {m('NC', 4)}
            inc edx
            call {at['span']:#x}
            mov ebx, {m('Y', 4)}
            mov edx, 255
            add ebp, 6
            call {at['span']:#x}
            add ebp, 10
            dec {m('CNT', 4)}
            jnz conv
            or ebp, ebp                               ; ("ja")
            ret
        nowin:
            xor eax, eax
            ret
        """,
        # one row of points of a cloud that clears: its edges and thin places go first. Before the ground takes its part (`shade`), or
        # the smoke before a hill would go sooner than the smoke beside it
        'clear': f"""
            mov ebx, {m('FADE', 4)}
            cmp ebx, 4096
            je w9
            lea edi, [esp + {ACC + 4}]
            mov ecx, {m('NC', 4)}
            inc ecx
        w8: mov eax, dword ptr [edi]
            imul ebx
            shrd eax, edx, 12
            mov dword ptr [edi], eax
            add edi, 12
            dec ecx
            jnz w8
        w9: ret
        """,
        # one row of points: the puffs, then the holes
        'sample': f"""
            lea edi, [esp + {ACC + 4}]
            mov ecx, {m('NC', 4)}
            lea ecx, [ecx + ecx*2 + 3]
            xor eax, eax
            rep stosd
            lea ebp, [esp + {PUFF + 4}]
            mov eax, {m('NPF', 4)}
            mov {m('CNT', 4)}, eax
        pl: mov eax, {m('CNT', 4)}
            cmp eax, {m('NH', 4)}
            jne p1
            ; the holes: no more to take away than what makes it solid
            lea edi, [esp + {ACC + 4}]
            mov ecx, {m('NC', 4)}
            inc ecx
        most: cmp dword ptr [edi], {v['most']}
            jle p0
            mov dword ptr [edi], {v['most']}
        p0: add edi, 12
            dec ecx
            jnz most
        p1: mov al, byte ptr [esp + {L['BAND'] + 4}]
            sub al, byte ptr [ebp + 10]
            cmp al, byte ptr [ebp + 11]
            jae pn
            movsx eax, word ptr [ebp + 6]
            movsx edx, word ptr [ebp + 8]
            add edx, eax
            mov word ptr [ebp + 6], dx
            movzx ebx, byte ptr [ebp + 13]
            imul ecx, eax, 15
            sar ecx, 12
            sub ebx, ecx
            imul eax, eax
            neg eax
            add eax, 0x1000000
            jle pn
            movsx ecx, word ptr [ebp]
            movsx edx, word ptr [ebp + 2]
            mov esi, ecx
            imul esi, ecx
            sub eax, esi
            lea ecx, [ecx*2 + edx]
            imul ecx, edx
            neg ecx
            imul edx, edx
            movzx esi, byte ptr [ebp + 12]
            sar eax, 6
            imul eax, esi
            sar ecx, 6
            imul ecx, esi
            sar edx, 5
            imul edx, esi
            mov {m('K2', 4)}, edx
            mov {m('BP', 4)}, ebp
            movzx esi, word ptr [ebp + 14]
            add ebx, 128
            shl ebx, 20
            movzx edx, byte ptr [ebp + 5]
            test edx, edx
            jz pn
            add ebx, edx
            movzx edi, byte ptr [ebp + 4]
            lea edi, [edi + edi*2]
            lea edi, [esp + edi*4 + {ACC + 4}]
            test esi, esi
            jz hole
        cell:
            test eax, eax
            jle c9
            mov edx, eax
            sar edx, 17
            mov ebp, dword ptr [edi]
            lea ebp, [ebp + edx]
            mov dword ptr [edi], ebp
            imul edx, esi
            mov ebp, dword ptr [edi + 4]
            lea ebp, [ebp + edx]
            mov dword ptr [edi + 4], ebp
            mov ebp, ebx
            shr ebp, 20
            imul edx, ebp
            mov ebp, dword ptr [edi + 8]
            lea ebp, [ebp + edx]
            mov dword ptr [edi + 8], ebp
        c9: add eax, ecx
            sub ecx, {m('K2', 4)}
            add edi, 12
            sub bl, 1
            jnz cell
            mov ebp, {m('BP', 4)}
        pn: add ebp, 16
            dec {m('CNT', 4)}
            jnz pl
            ret
        hole:
            test eax, eax
            jle o9
            mov edx, eax
            sar edx, 17
            sub dword ptr [edi], edx
        o9: add eax, ecx
            sub ecx, {m('K2', 4)}
            add edi, 12
            sub bl, 1
            jnz hole
            jmp pn
        """,
        # the row of points as thickness and grey, its change from the row above, and what each cell needs:
        # 0 nothing, 1 the same thickness all over (2 sixteenths or more), 2 smooth
        'cells': f"""
            lea edi, [esp + {ACC + 4}]
            lea esi, [esp + {ROWP + 4}]
            mov eax, {m('NC', 4)}
            inc eax
            mov {m('CNT', 4)}, eax
        """,
        # (`raw` and `hue` are jumped to, and jump back: a return costs more in DOSBox than what they do)
        'cells1': f"""
            mov ebx, dword ptr [edi]
            sub ebx, {m('EDG', 4)}
            imul ebx, {m('SFT', 4)}
            cmp {m('BL', 4)}, 0
            jne {at['raw']:#x}
        """,
        'cells2': f"""
            test ebx, ebx
            jns z2
            xor ebx, ebx
        z2: cmp ebx, {m('CAP', 4)}
            jle z3
            mov ebx, {m('CAP', 4)}
        z3: shl ebx, 16
            mov eax, 128
            mov ecx, dword ptr [edi + 4]
            jecxz z4
            mov eax, dword ptr [edi + 8]
            xor edx, edx
            div ecx
        z4: sub eax, 128
            imul eax, eax, {v['contrast']}
            add eax, {v['light']}
            jns z5
            xor eax, eax
        z5: imul eax, {m('LUM', 4)}
            shr eax, 9
            sub eax, {(239 << 7) - 640}
            neg eax
            jns z6
            xor eax, eax
        z6: lea ebx, [ebx + eax + 400]                ; (16: the steps between the points round down; 384: what SPREAD can take; and it never leaves T)
            add ebx, {m('BIAS', 4)}
            cmp {m('BL', 4)}, 0
            jne {at['hue']:#x}
        """,
        'cells3': f"""
            mov eax, dword ptr [esi + {ROWN - ROWP}]      ; the last row is now the one above
            mov dword ptr [esi], eax
            mov dword ptr [esi + {ROWN - ROWP}], ebx
            ; the change for 4 rows of pixels
            mov ecx, {m('SH', 4)}
            sub ecx, 2
            sub ebx, eax
            movsx edx, bx
            sub ebx, edx
            sar ebx, cl
            and ebx, 0xFFFF0000
            sar edx, cl
            add ebx, edx
            mov dword ptr [esi + {DIFF}], ebx
            add edi, 12
            add esi, 4
            {less('CNT', hex(at['cells1']))}
            lea esi, [esp + {ROWP + 4}]
            cmp {m('BL', 4)}, 0
            jne {at['kinds']:#x}
            jmp {at['flat']:#x}
        """,
        # (the end of `cells` without the tables)
        'flat': f"""
            mov edi, {m('NC', 4)}
        n1: mov eax, dword ptr [esi]
            mov edx, dword ptr [esi + 4]
            mov ebx, eax
            mov ecx, eax
            or ebx, edx
            xor ecx, edx
            mov edx, dword ptr [esi + {ROWN - ROWP}]
            or ebx, edx
            xor edx, eax
            or ecx, edx
            mov edx, dword ptr [esi + {ROWN - ROWP} + 4]
            or ebx, edx
            xor edx, eax
            or ecx, edx
            xor eax, eax
            shr ebx, 24
            jz n2
            inc eax
            inc eax
            shr ecx, 24
            jnz n2
            cmp ebx, 2
            jb n2
            dec eax
        n2: mov dword ptr [esi + {KIND}], eax
            add esi, 4
            dec edi
            jnz n1
            ret
        """,
        # the pixels between two rows of points, 4 rows at a time
        'strips': f"""
            mov eax, {m('Y', 4)}
            mov {m('YS', 4)}, eax
            mov eax, {m('CW', 4)}
            shr eax, 2
            mov {m('CNT2', 4)}, eax
        t1: mov edx, dword ptr [{canvas}]
            mov eax, {m('YS', 4)}
            movsx ecx, word ptr [edx + 0x3A]
            cmp eax, ecx
            jge t9
            mov esi, eax
            sub ecx, 4
            cmp eax, ecx
            jle t2
            mov eax, ecx                              ; the last rows of the view: up a little, over the ones above
        t2: movzx ebx, word ptr [edx + 0xC]
            imul eax, ebx
            add eax, dword ptr [edx]
            mov edi, {m('X0', 4)}
            movsx ecx, word ptr [edx + 0x2E]
            sub ecx, edi
            add edi, eax
            mov eax, ecx
            and eax, 4
            mov {m('HALF', 4)}, eax                    ; (points 4 pixels apart: the right half of a block)
            and ecx, 8
            shr ecx, 1
            sub esi, {m('TOP', 4)}
            and esi, 12
            lea ecx, [ecx + esi*2 + {at['VT']:#x}]
            mov {m('PH', 4)}, ecx                      ; which blocks of the grain
            lea eax, [ebx*4 - 8]
            mov {m('BACK', 4)}, eax
            lea eax, [esp + {ROWP + 4}]
            mov {m('JP', 4)}, eax
            mov eax, {m('NC', 4)}
            mov {m('CNT', 4)}, eax
        px: mov edx, {m('JP', 4)}
            mov ecx, dword ptr [edx + {KIND}]
            mov esi, dword ptr [edx]
            mov eax, dword ptr [edx + 4]
            mov ebp, dword ptr [edx + {DIFF}]
            add {m('JP', 4)}, 4
            add dword ptr [edx], ebp
            cmp {m('NB', 4)}, 0
            jne wide
            call {at['small']:#x}
            jmp t8
        wide:
            test ecx, ecx
            jz none
            sub eax, esi
            movsx edx, ax
            sub eax, edx
            mov ebp, ecx
            mov ecx, {m('SH', 4)}
            sub ecx, 3
            sar eax, cl
            and eax, 0xFFFF0000
            sar edx, cl
            add eax, edx
            mov {m('STEP', 4)}, eax
            mov eax, {m('NB', 4)}
            mov {m('HALF', 4)}, eax
            dec ebp
            jnz soft
            cmp esi, 0x0F000000
            jae solid
            mov ecx, esi
            shr ecx, 24
            shl ecx, 5
            mov edx, {m('PH', 4)}
            mov eax, dword ptr [edx]
            xor edx, 4
            mov ebp, dword ptr [edx]
            add ebp, ecx
            add ecx, eax
            xor ebp, ecx
            mov {m('BP', 4)}, ebp                      ; from a block of the grain to the one beside
        b1: mov eax, esi
            and eax, 0x7F80
            shr eax, 7
            imul eax, eax, 0x01010101
            add esi, {m('STEP', 4)}
            call {m('R8', 4)}
            sub edi, {m('BACK', 4)}
            xor ecx, {m('BP', 4)}
            dec {m('HALF', 4)}
            jnz b1
            jmp odd
        t8: dec {m('CNT', 4)}
            jnz px
            mov eax, {m('YS', 4)}
            add eax, 4
            mov {m('YS', 4)}, eax
            dec {m('CNT2', 4)}
            jnz t1
        t9: ret
        solid:
            mov eax, esi
            and eax, 0x7F80
            shr eax, 7
            imul eax, eax, 0x01010101
            add esi, {m('STEP', 4)}
            call {at['full']:#x}
            sub edi, {m('BACK', 4)}
            dec {m('HALF', 4)}
            jnz solid
        odd:
            test byte ptr [esp + {L['NB'] + 4}], 1
            jz t8
            xor {m('PH', 4)}, 4
            jmp t8
        soft:
            call {at['smooth']:#x}
            jmp t8
        none:
            add edi, {m('CW', 4)}
            test byte ptr [esp + {L['CW'] + 4}], 8
            jz t8
            xor {m('PH', 4)}, 4
            jmp t8
        """,
        # a cell of 8 pixels or more where the thickness changes: by blocks of 4 x 4. esi: thickness and grey, STEP: theirs for 8 pixels
        'smooth': f"""
        s1: mov eax, esi
            and eax, 0x7F80
            shr eax, 7
            imul eax, eax, 0x01010101
            mov ecx, esi
            shr ecx, 24
            mov edx, {m('STEP', 8)}
            sar edx, 1
            add edx, esi
            shr edx, 24
            cmp ecx, edx
            jne s2
            dec edx
            cmp edx, 14
            jae s2
            mov edx, {m('PH', 8)}                      ; both halves alike: at once
            shl ecx, 5
            add ecx, dword ptr [edx]
            call {m('R8', 8)}
            sub edi, {m('BACK', 8)}
            mov edx, {m('PH', 8)}
            jmp s3
        s2: mov ecx, esi
            call one
            mov ecx, {m('STEP', 8)}
            sar ecx, 1
            add ecx, esi
            add {m('PH', 8)}, 32                       ; (the right halves: 32 bytes further in VT)
            call one
            mov edx, {m('PH', 8)}
            sub edx, 32
        s3: xor edx, 4
            mov {m('PH', 8)}, edx
            add esi, {m('STEP', 8)}
            dec {m('HALF', 8)}
            jnz s1
            ret
        one:
            mov edx, {m('PH', 12)}
            shr ecx, 24
            cmp ecx, 15
            jae o2
            shl ecx, 5
            jz o4
            add ecx, dword ptr [edx]
        o1: call {m('R4', 12)}
            jmp o5
        o2: cmp ecx, 16
            ja o4                                     ; (just under nothing)
            mov ecx, {at['solid']:#x}
            jmp o1
        o4: lea edi, [edi + ebx*4]
        o5: lea edx, [ebx*4 - 4]
            sub edi, edx
            ret
        """,
        # points 4 pixels apart: one block of 4 x 4 for each
        'small': f"""
            mov eax, esi
            and eax, 0x7F80
            shr eax, 7
            imul eax, eax, 0x01010101
            shr esi, 24
            jz r4
            cmp esi, 15
            jb r1
            mov ecx, {at['solid']:#x}
            cmp esi, 16
            jbe r2
            jmp r4
        r1: shl esi, 5
            mov edx, {m('PH', 8)}
            mov ecx, dword ptr [edx]
            add ecx, esi
            add ecx, {m('HALF', 8)}
        r2: call {m('R4', 8)}
            jmp r5
        r4: lea edi, [edi + ebx*4]
        r5: lea edx, [ebx*4 - 4]
            sub edi, edx
            xor {m('HALF', 8)}, 4
            jnz r6
            xor {m('PH', 8)}, 4
        r6: ret
        """,
        # infrared: the same greys through the display's own table
        'ir4': f"""
            {P} esi
            {P} eax
            mov esi, dword ptr [{canvas}]
            mov esi, dword ptr [esi + 0x24]
            xor ebp, ebp
        q1: mov eax, dword ptr [esp]
            add eax, dword ptr [ebp*4 + {at['VT'] + 64:#x}]
            shr eax, 4
            and eax, 0x0F0F0F0F
            movzx edx, al
            mov al, byte ptr [esi + edx + 29]
            movzx edx, ah
            mov ah, byte ptr [esi + edx + 29]
            ror eax, 16
            movzx edx, al
            mov al, byte ptr [esi + edx + 29]
            movzx edx, ah
            mov ah, byte ptr [esi + edx + 29]
            ror eax, 16
            xor eax, dword ptr [edi]
            and eax, dword ptr [ecx + ebp*8]
            xor dword ptr [edi], eax
            add edi, ebx
            inc ebp
            cmp ebp, 4
            jb q1
            pop eax
            pop esi
            ret
        """,
        'ir8': f"""
            call {at['ir4']:#x}
            lea edx, [ebx*4 - 4]
            sub edi, edx
            add ecx, 4
            call {at['ir4']:#x}
            sub ecx, 4
            sub edi, 4
            ret
        """,
        'VT': None, 'solid': None,
        **blend(lang, v, at),
    }


def blend(lang, v, at):
    """the smoke as a mix of colours, when its tables are there (see BLOCK). In T a row is a level of smoke (0 to 16) and a grey (half
    steps of the palette's own); it gives two colours for each colour behind. Three ways to fill a cell, from the cheapest:
    full smoke, 8 x 4 pixels copied; a thick even veil, one look behind for two pixels; anything else, each pixel for itself"""
    A = lambda a: hex(a + LANG[lang]['data'])
    canvas = A(0x44B1A0); K = BLOCK; var = hex(VAR + LANG[lang]['low'])

    def pair(r, o, base):                          # 4 pixels of row r: the row of T goes on by what F says, then two looks behind
        return f"""
            mov edx, dword ptr [ecx + {8 * r + o}]
            lea ebp, [edx + ebp]
            mov al, byte ptr [{base} + {o + 2 + (r & 1)}]
            mov dx, word ptr [ebp + eax*2]
            shl edx, 16
            mov al, byte ptr [{base} + {o + (r & 1)}]
            mov dx, word ptr [ebp + eax*2]
            mov dword ptr [{base} + {o}], edx"""

    def FOUR(at, between=''):                      # the 4 pixels of edx, two by two. (No `ror`: it keeps some flags, so DOSBox would put back all those it had put
        return f"""mov al, dl                      ; aside for the look into memory before, and that costs more than the rest: see DEAR)
            mov dl, byte ptr [ebp + eax*2]
            mov al, dh
            mov dh, byte ptr [ebp + eax*2 + 1]
            mov word ptr [{at}], dx
            {between}
            shr edx, 16
            mov al, dl
            mov dl, byte ptr [ebp + eax*2]
            mov al, dh
            mov dh, byte ptr [ebp + eax*2 + 1]
            mov word ptr [{at} + 2], dx"""

    def OVER0(at):                                 # adds what eax has above 0 (/ 16384) to a number in memory. edx lost
        return f"""mov edx, eax
            sar edx, 31
            not edx
            and eax, edx
            shr eax, 14
            mov edx, dword ptr [{at}]
            lea edx, [edx + eax]
            mov dword ptr [{at}], edx"""

    def KEEP(r):                                   # r between 0 and esi, without a jump (a jump costs as much as twenty of these). ebp lost
        return f"""mov ebp, {r}
            sar ebp, 31
            not ebp
            and {r}, ebp
            sub {r}, esi
            mov ebp, {r}
            sar ebp, 31
            and {r}, ebp
            add {r}, esi"""

    def each(r, o, base):                          # 4 pixels of row r as `pair` does, but each looks behind itself
        return f"""
            mov edx, dword ptr [ecx + {8 * r + o}]
            lea ebp, [edx + ebp]
            mov edx, dword ptr [{base} + {o}]
            {FOUR(f'{base} + {o}')}"""

    def thick(r, base):                            # the same, with one look for two pixels
        return f"""
            mov ebp, dword ptr [ecx + {4 * r}]
            add ebp, esi
            and ebp, 0x1F007C00
            imul ebp, ebp, 0x201
            shr ebp, 10
            add ebp, {m('TB' if r & 1 else 'TA', 4)}
            mov al, byte ptr [{base} + {r & 1}]
            mov dx, word ptr [ebp + eax*2]
            mov al, byte ptr [{base} + {2 + (r & 1)}]
            add ebp, {m('SL', 4)}
            mov word ptr [{base}], dx
            mov dx, word ptr [ebp + eax*2]
            mov word ptr [{base} + 2], dx""" + ('' if r == 3 else f"""
            add esi, {m('DY', 4)}""")

    def run(r, base):                              # 4 pixels of row r, each for itself
        return f"""
            mov ebp, dword ptr [ecx + {4 * r}]
            add ebp, esi
            and ebp, 0x1F007C00
            imul ebp, ebp, 0x201
            shr ebp, 10
            add ebp, {m('TB' if r & 1 else 'TA', 4)}
            mov edx, dword ptr [{base}]
            {FOUR(base, f"add ebp, {m('SL', 4)}")}""" + ('' if r == 3 else f"""
            add esi, {m('DY', 4)}""")
    lines = lambda f: ''.join(f(r, 'edi + ebx' if r & 1 else 'edi') + ('\n            lea edi, [edi + ebx*2]' if r == 1 else '') for r in range(4))
    return {
        # are the tables there, for these colours? then BL is the block, and `veil` draws
        'mode': f"""
            xor eax, eax
            mov {m('BL', 4)}, eax
            mov {m('HN', 4)}, eax
            mov {m('BIAS', 4)}, eax
            mov {m('DRAW', 4)}, {at['strips']:#x}
            mov {m('SFT', 4)}, {v['soft']}
            mov {m('EDG', 4)}, {v['edge']}
            mov ebx, dword ptr [{var}]
            test ebx, ebx
            jnz d4
            mov eax, {K['size'] + 0x1000:#x}             ; the first picture of a cloud: a place for the tables
            call {MALLOC[lang][0]:#x}
            test eax, eax
            jz d5
            lea edx, [eax + 0xFFF]
            and edx, 0xFFFFF000
            and dword ptr [edx + {K['stamp']}], 0
            jmp d6
        d5: inc eax                                   ; (no room: never asked again)
        d6: mov dword ptr [{var}], eax
            mov ebx, eax
        d4: cmp ebx, 0x100000
            jb d9
            add ebx, 0xFFF
            and ebx, 0xFFFFF000
            xor eax, eax
            mov esi, dword ptr [{canvas}]
            cmp word ptr [esi + 0xC], 1280            ; (what the tables are made for)
            ja d9
            cmp dword ptr [esi + 0x20], eax
            setne al
            mov dword ptr [ebx + {K['want']}], eax
            mov ebp, eax
            shl ebp, 30
            or ebp, 0x80000000
            mov edi, dword ptr [{A(CLOCK)}]
            mov dword ptr [ebx + {K['drawn']}], edi
            call {at['lum']:#x}
            or edx, ebp
            mov eax, dword ptr [ebx + {K['stamp']}]
            cmp eax, edx
            je d1
            xor eax, edx                              ; the colours have just changed: TN+ is making others, these will do till then
            shr eax, 30
            jnz d9
            sub edi, dword ptr [ebx + {K['alive']}]
            cmp edi, 1000
            ja d9
        d1: mov {m('BL', 4)}, ebx
            mov {m('BIAS', 4)}, 0x100000
            mov eax, {m('DIST', 4)}                    ; from afar the smoke thickens slowly behind its edge; from inside it must fill the view
            sar eax, 14
            jns d2
            xor eax, eax
        d2: cmp eax, {v['far']}
            jle d3
            mov eax, {v['far']}
        d3: imul eax, eax, {(v['near'] - v['veil']) // v['far']}
            neg eax
            add eax, {v['near']}
            mov {m('SFT', 4)}, eax
            mov {m('EDG', 4)}, {v['rim']}
            mov {m('DRAW', 4)}, {at['veil']:#x}
            add ebx, {K['T']}
            mov {m('TA', 4)}, ebx
            add ebx, {K['swap']}
            mov {m('TB', 4)}, ebx
            xor eax, eax
            xchg eax, {m('NH', 4)}                     ; the holes are not taken from the points but from each run of 4 pixels
            mov {m('HN', 4)}, eax
            lea edi, [esp + {ROWN + 4}]
            mov ecx, {MAXP}
            mov eax, 0x100000
            rep stosd
        d9: ret
        """,
        # how thick a point is before it is cut to what shows (ebx, kept): the holes are taken from that. The last row goes up
        'raw': f"""
            mov edx, {m('CNT', 4)}
            shl edx, 2
            add edx, {m('BL', 4)}
            mov eax, dword ptr [edx + {K['RN']}]
            mov dword ptr [edx + {K['RV']}], eax
            imul eax, {m('SFT', 4)}, {v['most'] - v['edge']}
            cmp eax, ebx
            jle r1
            mov eax, ebx
        r1: mov dword ptr [edx + {K['RN']}], eax
            jmp {at['cells2']:#x}
        """,
        # a point with no smoke has no grey: it takes the one beside it or above, or the cloud would have a rim of another grey
        'hue': f"""
            cmp dword ptr [edi + 4], 0
            jne i5
            mov edx, dword ptr [esi + {ROWN - ROWP - 4}]
            cmp edx, 0x110000
            jae i4
            mov edx, dword ptr [esi + {ROWN - ROWP}]
            cmp edx, 0x110000
            jb i9
        i4: mov bx, dx
            jmp {at['cells3']:#x}
        i5: cmp dword ptr [esi + {ROWN - ROWP}], 0x110000
            jae i9
            mov word ptr [esi + {ROWN - ROWP}], bx
        i9: jmp {at['cells3']:#x}
        """,
        # (the end of `cells`) how to fill each cell: 0 nothing, 1 a thick even veil, 2 full, 4 a thin even veil, 3 the rest
        'kinds': f"""
            mov eax, {m('NC', 4)}
            mov {m('CNT', 4)}, eax
        kd1: mov eax, dword ptr [esi]
            mov ebx, dword ptr [esi + 4]
            mov ecx, dword ptr [esi + {ROWN - ROWP}]
            mov edx, dword ptr [esi + {ROWN - ROWP} + 4]
            mov edi, eax
            or edi, ebx
            or edi, ecx
            or edi, edx
            mov ebp, edi
            shr ebp, 22
            jz kd9
            mov ebp, 3
            cmp {m('SH', 4)}, 2
            je kd9
            and edi, eax
            and edi, ebx
            and edi, ecx
            and edi, edx                              ; (all at 16: the only number with that bit)
            test edi, 0x10000000
            jnz kd7
            mov ebp, eax
            or ebp, ebx
            or ebp, ecx
            or ebp, edx
            test ebp, 0x10000000
            mov ebp, 3
            jnz kd9                                   ; the edge of the heart
            ; does it change by more than four levels from a block of 8 pixels to the next?
            sub ebx, eax
            sub ecx, eax
            sub edx, eax
            mov eax, {m('NB', 4)}
            shl eax, 26
            add ebx, eax
            add ecx, eax
            add edx, eax
            add eax, eax
            cmp ebx, eax
            ja kd9
            cmp ecx, eax
            ja kd9
            cmp edx, eax
            ja kd9
            inc ebp
            test edi, 0x08000000
            jz kd9
            mov ebp, 1
            jmp kd9
        kd7: mov ebp, 2
        kd9: mov dword ptr [esi + {KIND}], ebp
            add esi, 4
            {less('CNT', 'kd1')}
            ret
        """,
        # the pixels between two rows of points, 4 rows at a time
        'veil': f"""
            mov eax, {m('Y', 4)}
            mov {m('YS', 4)}, eax
            mov eax, {m('CW', 4)}
            shr eax, 2
            mov {m('CNT2', 4)}, eax
        t1: mov edx, dword ptr [{canvas}]
            mov eax, {m('YS', 4)}
            movsx ecx, word ptr [edx + 0x3A]
            cmp eax, ecx
            jge t9
            mov esi, eax
            movzx ebx, word ptr [edx + 0xC]
            and {m('OVER', 4)}, 0
            sub eax, ecx
            add eax, 4
            jle t2
            mov {m('OVER', 4)}, eax                    ; the last rows of the view: up a little. What is there already is put back after
            sub esi, eax
        t2: mov {m('YT', 4)}, esi
            mov eax, esi
            imul eax, ebx
            add eax, dword ptr [edx]
            mov ecx, {m('X0', 4)}
            lea edi, [eax + ecx]
            movsx eax, word ptr [edx + 0x2E]
            sub ecx, eax                              ; from the view's left side
            cmp {m('OVER', 4)}, 0
            je t3
            xor eax, eax
            call {at['edge']:#x}
        t3: mov eax, {m('YS', 4)}
            sub eax, {m('TOP', 4)}
            shr eax, 2                                ; which strip
            mov edx, ecx
            shr edx, 3
            and edx, 1
            and eax, 3
            mov ebp, eax                              ; F goes by quarters of a level and of a grey: a part of that less, another for each of 8 blocks (F
            xor ebp, edx                              ; knows it), or the line from one quarter to the next would show, with the corners of the blocks
            and ebp, 1
            mov esi, eax
            shr esi, 1
            lea ebp, [esi + ebp*2]
            imul ebp, ebp, {128 * 0x2001}
            mov {m('SPREAD', 4)}, ebp
            lea edx, [edx + eax*2]
            mov ebp, edx
            shl ebp, 8
            add ebp, {m('BL', 4)}
            add ebp, {K['F'] + (3 * 9 + 4) * 2048}
            mov {m('PHF', 4)}, ebp
            shl edx, 5
            add edx, {m('BL', 4)}
            add edx, {K['S']}
            mov {m('PHS', 4)}, edx
            imul eax, eax, 5120
            lea eax, [eax + ecx*4 + {K['N']}]
            add eax, {m('BL', 4)}
            mov {m('PHN', 4)}, eax
            lea eax, [ebx*2 - 8]
            mov {m('BACK', 4)}, eax
            lea eax, [esp + {ROWP + 4}]
            mov {m('JP', 4)}, eax
            mov eax, {m('NC', 4)}
            mov {m('CNT', 4)}, eax
            cmp {m('HN', 4)}, 0
            je px
            call {at['hrow']:#x}
        px: mov edx, {m('JP', 4)}
            mov ecx, dword ptr [edx + {KIND}]
            mov esi, dword ptr [edx]
            mov ebp, dword ptr [edx + {DIFF}]
            add {m('JP', 4)}, 4
            add dword ptr [edx], ebp
            test ecx, ecx
            jz none
            cmp {m('HN', 4)}, 0
            jne hcell
        whole:
            cmp ecx, 3
            je fine
            mov {m('KN', 4)}, ecx
            and {m('SLOPE', 4)}, 0
            cmp ecx, 2
            je w5
            ; how it changes down the strip, whole levels, towards 0, the least of its two sides: it can never leave the table
            sar ebp, 16
            movsx eax, word ptr [edx + {DIFF} + 6]
            mov ecx, eax
            xor ecx, ebp
            js w5
            test eax, eax
            js w2
            cmp eax, ebp
            jle w3
            mov eax, ebp
            jmp w3
        w2: cmp eax, ebp
            jge w1
            mov eax, ebp
        w1: add eax, 255
        w3: sar eax, 8
            lea eax, [eax + eax*8]
            mov {m('SLOPE', 4)}, eax
        w5: mov eax, dword ptr [edx + 4]
            sub eax, esi
            movsx ebp, ax
            sub eax, ebp
            mov edx, {m('KN', 4)}
            mov ecx, {m('SH', 4)}
            sub ecx, 3
            sar eax, cl
            and eax, 0xFFFF0000
            sar ebp, cl
            add eax, ebp
            mov {m('STEP', 4)}, eax
            mov ecx, {m('NB', 4)}
            mov {m('HALF', 4)}, ecx
            cmp edx, 2
            je full
            sar eax, 16
            jns w4
            add eax, 255
        w4: sar eax, 8
            add eax, {m('SLOPE', 4)}
            shl eax, 11
            mov {m('SLOPE', 4)}, eax
            add {m('PHF', 4)}, eax
            xor eax, eax
            dec edx
            jz even
        thin:
            cmp esi, 0x00400000
            jb th2
            mov ecx, esi
            sub ecx, {m('SPREAD', 4)}
            mov ebp, ecx
            and ecx, 0x00C00200
            imul ecx, ecx, 0x1001
            shr ecx, 16
            add ecx, {m('PHF', 4)}
            and ebp, 0x1F007C00
            imul ebp, ebp, 0x201
            shr ebp, 10
            add ebp, {m('TA', 4)}
            {lines(lambda r, b: each(r, 0, b) + each(r, 4, b))}
            sub edi, {m('BACK', 4)}
        th1: add esi, {m('STEP', 4)}
            xor {m('PHF', 4)}, 256
            xor {m('SPREAD', 4)}, {2 * 128 * 0x2001}
            {less('HALF', 'thin')}
            jmp th3
        th2: add edi, 8
            jmp th1
        even:
            mov ecx, esi
            sub ecx, {m('SPREAD', 4)}
            mov ebp, ecx
            and ecx, 0x00C00200
            imul ecx, ecx, 0x1001
            shr ecx, 16
            add ecx, {m('PHF', 4)}
            and ebp, 0x1F007C00
            imul ebp, ebp, 0x201
            shr ebp, 10
            add ebp, {m('TA', 4)}
            {lines(lambda r, b: pair(r, 0, b) + pair(r, 4, b))}
            sub edi, {m('BACK', 4)}
            add esi, {m('STEP', 4)}
            xor {m('PHF', 4)}, 256
            xor {m('SPREAD', 4)}, {2 * 128 * 0x2001}
            {less('HALF', 'even')}
        th3: mov eax, {m('SLOPE', 4)}
            sub {m('PHF', 4)}, eax
            test byte ptr [esp + {L['NB'] + 4}], 1
            jz pn
            xor {m('PHS', 4)}, 32
        pn: mov eax, {m('CW', 4)}
            shl eax, 2
            add {m('PHN', 4)}, eax
            jmp next
        full:
            mov ecx, esi
            and ecx, 0x7F00
            add ecx, {m('PHS', 4)}
            {lines(lambda r, b: ''.join(f'''
            mov edx, dword ptr [ecx + {8 * r + o}]
            mov dword ptr [{b} + {o}], edx''' for o in (0, 4)))}
            sub edi, {m('BACK', 4)}
            add esi, {m('STEP', 4)}
            xor {m('PHS', 4)}, 32
            {less('HALF', 'full')}
            test byte ptr [esp + {L['NB'] + 4}], 1
            jz pn
            xor {m('PHF', 4)}, 256
            xor {m('SPREAD', 4)}, {2 * 128 * 0x2001}
            jmp pn
        none:
            mov eax, {m('CW', 4)}
            add edi, eax
            shl eax, 2
            add {m('PHN', 4)}, eax
        odd:
            test byte ptr [esp + {L['NB'] + 4}], 1
            jz next
            xor {m('PHF', 4)}, 256
            xor {m('SPREAD', 4)}, {2 * 128 * 0x2001}
            xor {m('PHS', 4)}, 32
        next:
            {less('CNT', 'px')}
            cmp {m('OVER', 4)}, 0
            je t4
            mov eax, 1
            call {at['edge']:#x}
        t4: cmp {m('HN', 4)}, 0
            je t5
            call {at['hclear']:#x}
        t5: add {m('YS', 4)}, 4
            dec {m('CNT2', 4)}
            jnz t1
        t9: ret
        hcell:                                        ; is one of the strip's holes on this cell?
            mov eax, {m('NC', 4)}
            sub eax, {m('CNT', 4)}
            mov {m('KN', 4)}, ecx
            mov ecx, {m('SH', 4)}
            sub ecx, 2
            shl eax, cl
            cmp eax, {m('HR', 4)}
            jge h0
            mov esi, 1
            shl esi, cl
            add esi, eax
            cmp esi, {m('HL', 4)}
            jle h0
            mov {m('SK', 4)}, edx
            mov ecx, {m('BL', 4)}
            lea esi, [ecx + esi*4 + {K['H0']}]        ; just after its last run of 4 pixels; edi: its first
            lea eax, [ecx + eax*4 + {K['H0']}]
            mov {m('HP', 4)}, edi
            mov edi, eax
            lea ecx, [eax + esi]
            shr ecx, 1
            and ecx, 0xFFFFFFFC                       ; the middle
            ; the least and the most that the holes take there
            mov edx, dword ptr [edi]
            mov ebp, edx
            {''.join(f'''
            mov eax, dword ptr [{a}]
            or ebp, eax
            cmp eax, edx
            jge y{n}
            mov edx, eax
        y{n}: ''' for n, a in enumerate((f"edi + {K['H1'] - K['H0']}", 'ecx', f"ecx + {K['H1'] - K['H0']}", 'esi', f"esi + {K['H1'] - K['H0']}")))}
            mov edi, {m('HP', 4)}
            test ebp, ebp
            jz h2
            mov ecx, {m('CNT', 4)}                     ; as much as there is? then nothing shows
            shl ecx, 2
            add ecx, {m('BL', 4)}
            {''.join(f'''
            cmp edx, dword ptr [ecx + {a}]
            jl h1''' for a in (K['RV'], K['RV'] + 4, K['RN'], K['RN'] + 4))}
            jmp none
        h1: mov edx, {m('SK', 4)}
            mov esi, dword ptr [edx]
            sub esi, dword ptr [edx + {DIFF}]
            jmp fine
        h2: mov edx, {m('SK', 4)}
        h0: mov ebp, dword ptr [edx + {DIFF}]
            mov esi, dword ptr [edx]
            sub esi, ebp
            mov ecx, {m('KN', 4)}
            jmp whole
            ; each pixel for itself, by runs of 4. The thickness goes from point to point before it is cut to what shows, or the
            ; edge would follow the rows of points; then the holes are taken away, then it is cut
        fine:
            movzx eax, si
            mov {m('GA', 4)}, eax
            movzx ebp, word ptr [edx + 4]
            sub ebp, eax
            mov ecx, {m('SH', 4)}
            sub ecx, 2
            sar ebp, cl
            mov {m('GS', 4)}, ebp
            mov edx, 1
            shl edx, cl
            mov {m('HALF', 4)}, edx
            mov eax, {m('NC', 4)}
            sub eax, {m('CNT', 4)}
            shl eax, cl
            shl eax, 2
            add eax, {m('BL', 4)}
            mov {m('HP', 4)}, eax
            sub edx, {m('CNT2', 4)}
            mov esi, edx                              ; which strip between the two rows of points
            mov edx, {m('CNT', 4)}
            shl edx, 2
            add edx, {m('BL', 4)}
            ; how thick at the four corners of these 4 rows of pixels
            mov eax, dword ptr [edx + {K['RN'] + 4}]
            sub eax, dword ptr [edx + {K['RV'] + 4}]
            mov ebp, eax
            sar ebp, cl
            imul eax, esi
            sar eax, cl
            add eax, dword ptr [edx + {K['RV'] + 4}]
            mov {m('RA', 4)}, eax
            add ebp, eax
            mov {m('RB', 4)}, ebp
            mov eax, dword ptr [edx + {K['RN']}]
            sub eax, dword ptr [edx + {K['RV']}]
            mov ebp, eax
            sar ebp, cl
            imul eax, esi
            sar eax, cl
            add eax, dword ptr [edx + {K['RV']}]
            add ebp, eax
            sub eax, {m('RA', 4)}
            sar eax, cl
            mov {m('RAS', 4)}, eax
            sub ebp, {m('RB', 4)}
            sar ebp, cl
            mov {m('RBS', 4)}, ebp
            mov edx, {m('HP', 4)}
            mov eax, {m('RA', 4)}
            sub eax, dword ptr [edx + {K['H0']}]
            jns f1
            xor eax, eax
        f1: cmp eax, {m('CAP', 4)}
            jle f2
            mov eax, {m('CAP', 4)}
        f2: mov {m('A0', 4)}, eax
        run:
            mov edx, {m('HP', 4)}
            lea eax, [edx + 4]
            mov {m('HP', 4)}, eax
            mov ecx, {m('RB', 4)}                      ; below
            sub ecx, dword ptr [edx + {K['H1']}]
            mov esi, {m('CAP', 4)}
            {KEEP('ecx')}
            mov eax, {m('RAS', 4)}                     ; where the next run begins
            add eax, {m('RA', 4)}
            mov {m('RA', 4)}, eax
            sub eax, dword ptr [edx + {K['H0'] + 4}]
            {KEEP('eax')}
            mov esi, {m('A0', 4)}
            mov {m('A0', 4)}, eax
            mov edx, eax
            or edx, ecx
            or edx, esi
            cmp edx, 64
            jb none4
            sub eax, esi
            mov edx, ecx
            sub ecx, esi
            mov ebp, eax
            or ebp, ecx
            or ebp, esi
            cmp ebp, 0x1000
            je full4
            sar eax, 1
            add eax, 128
            sar eax, 8                                ; 2 pixels further, in rows of T: never out of it
            js f8
            test ecx, ecx
            jns f9
            mov edx, esi
        f9: sub edx, 0x1000
            neg edx
            shr edx, 8
            cmp eax, edx
            jle fa
            mov eax, edx
            jmp fa
        f8: test ecx, ecx
            js fb
            mov edx, esi
        fb: shr edx, 8
            neg edx
            cmp eax, edx
            jge fa
            mov eax, edx
        fa: shl eax, 14
            mov {m('SL', 4)}, eax
            shl ecx, 14
            and ecx, 0xFFFF0000
            mov {m('DY', 4)}, ecx
            shl esi, 16
            add esi, {m('GA', 4)}
            add esi, {m('BIAS', 4)}
            ; 4 x 4 pixels. esi: thickness and grey of the first row, DY: from a row to the next. edi goes 4 pixels on
            mov ecx, {m('PHN', 4)}
            add {m('PHN', 4)}, 16
            mov eax, {m('DY', 4)}
            lea eax, [esi + eax*4]
            and eax, esi
            and eax, 0x18000000
            mov eax, 0
            jnz fc                                    ; (8 sixteenths and more, up and down)
            {lines(run)}
            lea ecx, [ebx*2 - 4]
            sub edi, ecx
            jmp f7
        fc: {lines(thick)}
            lea ecx, [ebx*2 - 4]
            sub edi, ecx
        f7: mov eax, {m('GS', 4)}
            add {m('GA', 4)}, eax
            mov eax, {m('RBS', 4)}
            add {m('RB', 4)}, eax
            {less('HALF', 'run')}
            jmp odd
        none4:
            add edi, 4
            add {m('PHN', 4)}, 16
            jmp f7
        full4:
            mov ecx, {m('PHN', 4)}
            add {m('PHN', 4)}, 16
            mov edx, ecx
            and edx, 32
            and ecx, 16
            shr ecx, 2
            add ecx, edx
            mov edx, {m('PHS', 4)}
            and edx, 0xFFFFFFDF
            add ecx, edx
            mov edx, {m('GA', 4)}
            and edx, 0x7F00
            add ecx, edx
            {lines(lambda r, b: f'''
            mov edx, dword ptr [ecx + {8 * r}]
            mov dword ptr [{b}], edx''')}
            lea ecx, [ebx*2 - 4]
            sub edi, ecx
            jmp f7
        """,
        # what the holes take from the 4 rows of pixels that begin at YS: at the top (H0) and just below (H1), for each run of 4
        'hrow': f"""
            {P} edi
            {P} ecx
            {P} ebx
            mov {m('HL', 20)}, 9999
            and {m('HR', 20)}, 0
            mov eax, {m('HN', 20)}
            mov {m('SK', 20)}, eax
            mov ebp, {m('NPF', 20)}
            shl ebp, 4
            lea ebp, [esp + ebp + {PUFF + 20}]
        u2: movsx ebx, word ptr [ebp + 8]              ; from its middle, in 1/4096 of its half height
            movsx ecx, word ptr [ebp + 6]
            mov eax, {m('YT', 20)}
            sub eax, ecx
            shl eax, 12
            cdq
            idiv ebx
            cmp eax, 4096
            jge u9
            mov {m('U0', 20)}, eax
            mov ecx, eax
            mov eax, 16384
            xor edx, edx
            div ebx
            add ecx, eax
            cmp ecx, -4096
            jle u9
            mov eax, {m('U0', 20)}
            imul eax, eax
            sub eax, 0x1000000
            neg eax
            mov {m('U0', 20)}, eax
            imul ecx, ecx
            sub ecx, 0x1000000
            neg ecx
            mov {m('U1', 20)}, ecx
            movzx eax, word ptr [ebp + 12]
            imul eax, {m('SFT', 20)}
            mov {m('HS', 20)}, eax
            ; the runs it covers
            movsx ebx, word ptr [ebp + 2]
            movsx ecx, word ptr [ebp]
            sub ecx, {m('X0', 20)}
            mov esi, ecx
            sub esi, ebx
            sar esi, 2
            jns u3
            xor esi, esi
        u3: lea edi, [ecx + ebx]
            sar edi, 2
            inc edi
            mov edx, {m('NC', 20)}
            imul edx, {m('CW', 20)}
            shr edx, 2
            cmp edi, edx
            jle u4
            mov edi, edx
        u4: cmp esi, edi
            jge u9
            cmp esi, {m('HL', 20)}
            jge u5
            mov {m('HL', 20)}, esi
        u5: cmp edi, {m('HR', 20)}
            jle u6
            mov {m('HR', 20)}, edi
        u6: lea eax, [esi*4 + 2]
            sub eax, ecx
            cmp ebx, 8
            jl u9                                     ; (too small to be seen)
            shl eax, 16
            cdq
            idiv ebx
            mov ecx, eax                              ; from its middle, in 1/65536 of its half width
            mov eax, {m('BL', 20)}
            lea edi, [eax + edi*4 + {K['H0']}]
            mov {m('HP', 20)}, edi
            lea edi, [eax + esi*4 + {K['H0']}]
            mov eax, 0x40000
            xor edx, edx
            div ebx
            mov {m('HX', 20)}, eax                     ; from a run to the next
            {P} ebp
            ; in 1/16384: what the first run loses, the change to the next one, the change of that change
            mul eax
            shrd eax, edx, 8
            mov ebx, eax
            mul {m('HS', 24)}
            shrd eax, edx, 8
            mov esi, eax
            mov eax, {m('HX', 24)}
            imul ecx
            shrd eax, edx, 7
            add eax, ebx
            imul {m('HS', 24)}
            shrd eax, edx, 9
            mov ebx, eax
            neg ebx
            mov eax, ecx
            imul eax
            shrd eax, edx, 8
            sub eax, {m('U0', 24)}
            neg eax
            imul {m('HS', 24)}
            shrd eax, edx, 9
            mov ecx, eax
            mov eax, {m('U1', 24)}
            sub eax, {m('U0', 24)}
            imul {m('HS', 24)}
            shrd eax, edx, 9
            mov ebp, eax
        u7: mov eax, ecx
            {OVER0('edi')}
            lea eax, [ecx + ebp]
            {OVER0(f"edi + {K['H1'] - K['H0']}")}
            add ecx, ebx
            sub ebx, esi
            add edi, 4
            cmp edi, {m('HP', 24)}
            jb u7
            pop ebp
        u9: add ebp, 16
            dec {m('SK', 20)}
            jnz u2
            pop ebx
            pop ecx
            pop edi
            ret
        """,
        # what they took is forgotten before the next strip
        'hclear': f"""
            mov ecx, {m('HR', 8)}
            mov eax, {m('HL', 8)}
            sub ecx, eax
            jle u1
            mov ebp, {m('BL', 8)}
            lea edi, [ebp + eax*4 + {K['H0']}]
            lea ebp, [ebp + eax*4 + {K['H1']}]
            mov edx, ecx
            xor eax, eax
            rep stosd
            mov edi, ebp
            mov ecx, edx
            rep stosd
        u1: ret
        """,
        # the OVER rows of pixels from edi on: put aside (eax 0), or back (1). all kept but eax
        'edge': f"""
            pushad
            mov edx, {m('OVER', 40)}
            mov esi, {m('YT', 40)}
            mov ecx, dword ptr [{canvas}]
            imul esi, ebx
            add esi, dword ptr [ecx]
            add esi, {m('X0', 40)}
            mov edi, {m('BL', 40)}
            add edi, {K['save']}
            mov ebp, {m('NC', 40)}
            imul ebp, {m('CW', 40)}
            sub ebx, ebp
            shr ebp, 2
        e1: mov ecx, ebp
            test eax, eax
            jz e2
            xchg esi, edi
            .byte 0xF3, 0xA5                          ; (rep movsd)
            xchg esi, edi
            jmp e3
        e2: .byte 0xF3, 0xA5                          ; (rep movsd)
        e3: add esi, ebx
            dec edx
            jnz e1
            popad
            ret
        """}


# --- the cover: what the cloud stops ---------------------------------------------------------------------------------
# The game's physics casts one ray (0x2DA678) for a look (0x24A3E0: the 25 units, or 45, at which its units see) and for a
# shot (0x2D9540). It asks each object of the cells it crosses; a smoke cloud (6/29) sits in one cell, is 1 unit wide,
# and says yes with a chance of particles / 4 %, drawn at every ray. For the grenade's cloud only (behaviour 9):
#  - the ray is cut where it has gone through enough smoke, in a ball of COVER['r'] units around the grenade: the solid
#    part of what is drawn, the ground cutting the lower half. "Enough" is drawn anew each time between COVER['a'] and
#    COVER['b'] units: a look at somebody deep inside or behind never comes through, the torn edges let some through.
#    Under COVER['full'] particles it takes more smoke, as the inverse of what is left: the edges go first, then all.
#  - a ray that starts inside goes out free: whoever stands in the cloud sees out, as the player does through
#    the veil, and nobody is shut in. Another cloud on the way stops it.
#  - the game's own question to that object (its 1 unit) is answered no: that would be a second chance.
#  - no shot is stopped, whoever fires it. 0x2D9540 casts a shot in two ways: one that flies, a step at each tick (it asks the
#    ray to shove what it meets: force 0x10000), and a trial, the whole line at once, by which the units of the game ask
#    what they would hit before they fire, several times a second (force 0, as for a look). A trial is not a shot: it
#    is judged by the smoke as a look is, on its whole way, so nobody fires at what the smoke hides, and it leaves no hole.
#    (An early version did, on the line from an enemy to their target: each enemy behind the smoke stood in a hole.)
# The holes (as in Counter-Strike 2). A shot that flies leaves one where it goes into the smoke and one where it comes out (`way`):
# RING, SLOTS places, the weakest makes room. Shots at the same place add up. An explosion leaves a big one (`boom`, where
# the game throws the debris of an explosion and of nothing else). The drawer takes them away from the thickness, and here
# their part of the way counts as no smoke (`open`): what one sees through can be seen through by everybody.
# The calls it takes over have run long before: DOSBox does not see a write from outside in code it has translated.
# So the game writes them itself: the engine's random numbers go through a pointer (0x35C278), which TN+ aims at `roll`;
# making a cloud draws hundreds of them. That pointer is also the switch: with the game's own value there, all these
# routines hand over to the game's at once.
COVER = dict(r=2.7, a=.5, b=2.0, full=96)
# The routine that casts for both (0x311283) keeps the address of that force in its frame, `force` bytes below the ray's record: it
# lays down its four registers under 0x500 bytes (the last is the force), and its record begins 0x1A below ebp. In both programs:
CASTER = dict(force=0x490, en=(0x311286, 0x3114B6), fr=(0x311506, 0x311736), frame='89E581EC000500005052535183ED66', record='8D45E650')
SWITCH = 0x35C278                                                                      # (FR + 0x20)
# the calls (address, its shift in the French game), what they call, and ours
SITES = ((0x2F0860, 'call', 0x2DA678, 'ray', 'ray'), (0x28BA27, 'ask', 0x2A5914, 'code', 'ask'), (0x28CB12, 'ask', 0x28BEFC, 'ask', 'boom'),
         (0x28D381, 'ask', 0x2A6134, 'code', 'make'), (0x2A4335, 'code', 0x2A420C, 'code', 'pool'),
         (0x29E4A2, 'code', 0x2B1DCC, 'code', 'walk'), (0x29E49B, 'code', 0x2B1F24, 'code', 'walk2'), (0x2B1EDE, 'code', 0x2B1BC0, 'code', 'cell'),
         (0x2A636E, 'code', 0x2DDD70, 'ray', 'again'))
# The engine's pool, 1024 particles for all. When there is no room for a new effect the engine keeps 2 particles in 4 of EVERY
# system: a cloud lost half of itself in one picture, at each shot. `pool` instead thins the others as the engine did, up to
# four times, then the grenades' clouds by one particle in 16 and no lower than POOL['floor'], as many times as it takes. When
# clouds at the floor fill it all, POOL['least'] places are still made: an effect is never made with none.
POOL = dict(floor=96, least=8)


def cover(lang, v, at):
    """name -> source of what the game goes through instead of its own"""
    d = LANG[lang]; A = lambda a: hex(a + d['data'])
    rnd, root, dice = (hex(a + d[k]) for a, k in ((0x2DDD70, 'ray'), (0x2F0676, 'call'), (0x2DDDA4, 'ray')))
    ray, ask, debris, create, halve = (hex(b + d[k]) for _, _, b, k, _ in SITES[:5])
    switch, gen, ring = hex(SWITCH + d['low']), hex(0x35C274 + d['low']), hex(RING + d['low'])
    U = 768                                       # our unit of length: a world unit in 768 (the ray comes in 6 * 65536)
    site = [a + d[k] for a, k, _, _, _ in SITES]
    new = [struct.unpack('<I', struct.pack('<i', at[s[4]] - (a + 5)))[0] for a, s in zip(site, SITES)]
    own = f'cmp dword ptr [{switch}], {at["roll"]:#x}'
    return {
        # the engine's random numbers: first makes sure that the calls are ours
        'roll': f"""
            cmp dword ptr [{site[0] + 1:#x}], {new[0]:#x}
            jne r1
            jmp {dice}
        r1: """ + '\n'.join(f'mov dword ptr [{a + 1:#x}], {n:#x}' for a, n in zip(site, new)) + f"""
            call {at['wipe']:#x}
            call {at['stamp']:#x}
            jmp {dice}
        """,
        # does the cloud of handle eax stop the ray? the game's answer, or no for ours
        'ask': f"""
            {own}
            jne q1
            {P} edx
            mov edx, dword ptr [{A(0x421A18)}]
            mov edx, dword ptr [edx + eax*4]
            shl edx, 4
            add edx, dword ptr [{A(0x421A04)}]
            cmp byte ptr [edx + 14], 9
            pop edx
            jne q1
            xor eax, eax
            ret
        q1: jmp {ask}
        """,
        # the ray. eax, edx, ebx: from; ecx: direction; stack: length, where it ends, the ray's record
        'ray': f"""
            {own}
            jne r9
            cmp dword ptr [{A(0x421A0C)}], 0
            jne r2
        r9: jmp {ray}
        r2: pushad
            mov ebp, esp                              ; 0x10 ebx, 0x14 edx, 0x18 ecx, 0x1C eax; 0x24 length, 0x28 end, 0x2C record
            sub esp, 0x38                             ; -4 best, -8 its cloud, -0x0C length, -0x10 which, -0x14 along, -0x18 half, -0x24 to its centre (3), -0x28 a real shot, -0x30 a look, -0x34 the game's answer
            mov eax, dword ptr [ebp + 0x24]
            sar eax, 9
            mov dword ptr [ebp - 0x0C], eax
            mov dword ptr [ebp - 4], 0x7FFFFFFF
            and dword ptr [ebp - 0x10], 0
            mov ecx, dword ptr [ebp + 0x2C]
            mov eax, dword ptr [ecx + 0x2C]
            sub eax, 0x4000
            mov dword ptr [ebp - 0x30], eax           ; 0: a look
            mov eax, dword ptr [ecx - {CASTER['force']:#x}]
            mov eax, dword ptr [eax]
            mov dword ptr [ebp - 0x28], eax           ; 0: a look or a trial shot
            test eax, eax
            jz sys
            call {at['first']:#x}
        sys:
            mov esi, dword ptr [ebp - 0x10]
            shl esi, 4
            mov eax, dword ptr [{A(0x421A04)}]
            cmp byte ptr [esi + eax + 14], 9
            jne next
            add esi, dword ptr [{A(0x421A1C)}]
            imul eax, dword ptr [esi], 6
            sub eax, dword ptr [ebp + 0x1C]
            sar eax, 9
            mov dword ptr [ebp - 0x24], eax
            imul eax, dword ptr [esi + 4], 6
            sub eax, dword ptr [ebp + 0x14]
            sar eax, 9
            mov dword ptr [ebp - 0x20], eax
            imul eax, dword ptr [esi + 8], 6
            sub eax, dword ptr [ebp + 0x10]
            sar eax, 9
            mov dword ptr [ebp - 0x1C], eax
            lea edi, [ebp - 0x24]
            call {at['along']:#x}
            mov dword ptr [ebp - 0x14], ebx
            mov ebx, {round(COVER['r'] * U) ** 2}
        off:
            dec ecx
            mov eax, dword ptr [ebp - 0x14]
            imul dword ptr [esi + ecx*4]
            shrd eax, edx, 16
            sub eax, dword ptr [edi + ecx*4]
            lea edx, [eax + {round(COVER['r'] * U)}]
            cmp edx, {2 * round(COVER['r'] * U)}
            ja next                                   ; passes beside
            imul eax, eax
            sub ebx, eax
            jle next
            test ecx, ecx
            jnz off
            mov eax, ebx
            call {root}
            shr eax, 8
            mov dword ptr [ebp - 0x18], eax
            mov edi, dword ptr [ebp - 0x14]
            mov ecx, edi
            add ecx, eax                              ; where it goes out
            jle next                                  ; behind
            sub edi, eax                              ; where it goes in
            cmp dword ptr [ebp - 0x28], 0
            je seen
            jmp {at['way']:#x}
        seen:
            test edi, edi
            jle next                                  ; starts inside: goes out free
            cmp edi, dword ptr [ebp - 0x0C]
            jge next                                  ; ends before
            mov edx, dword ptr [ebp - 0x10]
            shl edx, 2
            add edx, dword ptr [{A(0x421A14)}]
            mov esi, dword ptr [edx + 4]
            sub esi, dword ptr [edx]                  ; its particles
            jle next
            cmp esi, {COVER['full']}
            jle some
            mov esi, {COVER['full']}
        some:
            mov eax, dword ptr [ebp - 0x10]
            call {at['fade']:#x}
            imul esi, edx
            sar esi, 12                             ; it clears: as for the eye
            jz next
            mov eax, {gen}
            mov edx, {round(COVER['a'] * U)}
            mov ebx, {round(COVER['b'] * U)}
            call {rnd}
            imul eax, eax, {COVER['full']}
            cdq
            idiv esi                                  ; the smoke it takes this time
            {P} eax
            call {at['open']:#x}
            pop ecx
            add eax, ecx                              ; and what the holes leave free
            mov ecx, dword ptr [ebp - 0x18]
            add ecx, ecx                              ; its way through: all of it for a trial shot
            add eax, edi
            cmp dword ptr [ebp - 0x30], 0
            jne trial
            cmp eax, dword ptr [ebp - 0x0C]           ; to what is looked at for a look
            jge next
        trial:
            add ecx, edi
            cmp eax, ecx
            jge next                                  ; goes through
            cmp eax, dword ptr [ebp - 4]
            jge next
            mov dword ptr [ebp - 4], eax
            mov eax, dword ptr [ebp - 0x10]
            mov dword ptr [ebp - 8], eax
        next:
            inc dword ptr [ebp - 0x10]
            mov eax, dword ptr [ebp - 0x10]
            cmp eax, dword ptr [{A(0x421A0C)}]
            jl sys
            jmp {at['after']:#x}
        """,
        # a real shot has flown a length [ebp-0x0C]: its hole where it went into this cloud (edi) and the one where it came out (ecx), .8
        # unit in, or in the middle of a shorter way (eax: half of it). A shot flies step by step: each is made by the step that goes
        # past the edge, and the 2 are for the rounding between two steps, or the smoke would sometimes stay closed. No hole where it
        # must have gone in: it was fired from inside, and opens a window there at once (`known`)
        'way': f"""
            cmp eax, {round(.8 * U)}
            jle v1
            mov eax, {round(.8 * U)}
        v1: {P} ecx
            {P} eax
            cmp edi, -2
            jl v3
            mov ecx, dword ptr [ebp - 0x0C]
            cmp edi, ecx
            jge v3
            add eax, edi
            cmp eax, ecx
            jle v2
            cmp byte ptr [ebp - 0x34], 0
            je v2                                     ; (it goes on: the next step gets there)
            mov eax, ecx                              ; it met something just inside: the hole is there
        v2: call {at['spot']:#x}
            mov ecx, {HOLE['shot'] | 32 << 8}
            call {at['punch']:#x}
        v3: pop edx
            pop edi
            mov ecx, dword ptr [ebp - 0x0C]
            add ecx, 2
            cmp edi, ecx
            jge v4
            sub edi, edx
            {P} edi
            mov eax, dword ptr [ebp - 0x14]
            sub eax, dword ptr [ebp - 0x18]
            add eax, edx
            call {at['spot']:#x}
            call {at['known']:#x}
            pop eax
            {P} ecx
            call {at['spot']:#x}
            pop ecx
            call {at['punch']:#x}
        v4: jmp {at['next']:#x}
        """,
        # what a shot's hole is where it comes out (ecx, for `punch`): eax, edx, ebx: where it must have gone in. A hole there: one more like
        # it. None there but every place taken: other shots may have had its place meanwhile, so the same ([ebp-0x24]: a free place was seen)
        'known': f"""
            mov esi, {ring}
            {P} {SLOTS}
            pop ecx
            and dword ptr [ebp - 0x24], 0
        n1: cmp byte ptr [esi + 6], 0
            jne n4
            mov dword ptr [ebp - 0x24], ecx
            jmp n2
        n4: movsx edi, word ptr [esi]
            sub edi, eax
            add edi, {HOLE['near']}
            cmp edi, {2 * HOLE['near']}
            ja n2
            movsx edi, word ptr [esi + 2]
            sub edi, edx
            add edi, {HOLE['near']}
            cmp edi, {2 * HOLE['near']}
            ja n2
            movsx edi, word ptr [esi + 4]
            sub edi, ebx
            add edi, {HOLE['near']}
            cmp edi, {2 * HOLE['near']}
            jbe n3
        n2: add esi, 12
            dec ecx
            jnz n1
            cmp dword ptr [ebp - 0x24], ecx
            mov ecx, {HOLE['widest'] | HOLE['limit'] << 8}
            jne n5
        n3: mov ecx, {HOLE['shot'] | 32 << 8}
        n5: ret
        """,
        # a real shot (frame ebp): nothing of ours stops it. The game's ray, then how far it came
        'first': f"""
            mov ebx, dword ptr [ebp + 0x24]
            call {at['cast']:#x}
            mov dword ptr [ebp - 0x34], eax
            test al, al
            jz z1
            mov esi, dword ptr [ebp + 0x28]           ; where it ended
            mov eax, dword ptr [esi]
            sub eax, dword ptr [ebp + 0x1C]
            sar eax, 9
            mov dword ptr [ebp - 0x24], eax
            mov eax, dword ptr [esi + 4]
            sub eax, dword ptr [ebp + 0x14]
            sar eax, 9
            mov dword ptr [ebp - 0x20], eax
            mov eax, dword ptr [esi + 8]
            sub eax, dword ptr [ebp + 0x10]
            sar eax, 9
            mov dword ptr [ebp - 0x1C], eax
            lea edi, [ebp - 0x24]
            call {at['along']:#x}
            mov dword ptr [ebp - 0x0C], ebx
        z1: ret
        """,
        # the game's ray, for the frame ebp and the length ebx -> eax, esi: its record
        'cast': f"""
            mov esi, dword ptr [ebp + 0x2C]
            {P} esi
            {P} dword ptr [ebp + 0x28]
            {P} ebx
            mov ebx, dword ptr [ebp + 0x10]
            mov edx, dword ptr [ebp + 0x14]
            mov ecx, dword ptr [ebp + 0x18]
            mov eax, dword ptr [ebp + 0x1C]
            call {ray}
            ret
        """,
        # once every cloud has been asked
        'after': f"""
            cmp dword ptr [ebp - 0x28], 0
            jne u9                                    ; a real shot: all is done
            mov ebx, dword ptr [ebp + 0x24]
            cmp dword ptr [ebp - 4], 0x7FFFFFFF
            je whole
            ; the object of that cloud, which the ray names as what it met (the game never asks who a look or a shot met without it)
            xor edi, edi
            mov esi, {A(0x3C3240)}
            mov edx, dword ptr [{A(0x421A18)}]
        obj:
            cmp word ptr [esi + 1], 0x1D06
            jne no
            cmp byte ptr [esi], 0
            je no
            movsx ecx, word ptr [esi + 3]
            imul ecx, ecx, 44
            mov ecx, dword ptr [ecx + {A(0x39A53A)}]
            test ecx, ecx
            js no
            mov ecx, dword ptr [edx + ecx*4]
            cmp ecx, dword ptr [ebp - 8]
            je found
        no: add esi, 0x25
            inc edi
            cmp edi, 300
            jb obj
            mov dword ptr [ebp - 4], 0x7FFFFFFF
            jmp whole
        found:
            mov eax, dword ptr [ebp - 4]
            shl eax, 9
            cmp eax, ebx
            jge whole
            mov ebx, eax
        whole:
            call {at['cast']:#x}                      ; anything before the smoke?
            cmp dword ptr [ebp - 4], 0x7FFFFFFF
            je u5
            test al, al
            jnz u5
            inc eax
            mov dword ptr [esi + 0x24], edi
        u5: mov dword ptr [ebp - 0x34], eax
        u9: mov eax, dword ptr [ebp - 0x34]
            mov dword ptr [ebp + 0x1C], eax           ; (only now: `spot` reads the shot's start there)
            mov esp, ebp
            popad
            ret 12
        """,
        # what is at eax of the way of a shot (frame ebp) -> eax, edx, ebx, in 1/64 of a unit. all lost but ebp
        'spot': f"""
            mov edi, eax
            mov esi, dword ptr [ebp + 0x18]
            imul dword ptr [esi + 8]
            shrd eax, edx, 7                          ; (768 a unit * 65536) -> 6 * 65536 a unit
            add eax, dword ptr [ebp + 0x10]
            call six
            mov ebx, eax
            mov eax, edi
            imul dword ptr [esi + 4]
            shrd eax, edx, 7
            add eax, dword ptr [ebp + 0x14]
            call six
            mov ecx, eax
            mov eax, edi
            imul dword ptr [esi]
            shrd eax, edx, 7
            add eax, dword ptr [ebp + 0x1C]
            call six
            mov edx, ecx
            ret
        six:
            {P} ecx
            sar eax, 10
            cdq
            mov ecx, 6
            idiv ecx
            pop ecx
            ret
        """,
        # the vector at edi along the ray (frame ebp) -> ebx; esi: the direction, ecx: 3
        'along': """
            mov esi, dword ptr [ebp + 0x18]
            xor ebx, ebx
            xor ecx, ecx
        d1: mov eax, dword ptr [edi + ecx*4]
            imul dword ptr [esi + ecx*4]
            shrd eax, edx, 16
            add ebx, eax
            inc ecx
            cmp ecx, 3
            jb d1
            ret
        """,
        # how much of its way through this cloud (from edi on, twice [ebp-0x18] long) the ray (frame ebp) is free of smoke because
        # of the holes -> eax, in 1/768 of a unit. The holes of another cloud on the way do not count
        'open': f"""
            {P} edi
            {P} esi
            xor eax, eax
            {P} eax                                   ; [esp + 0x14] the sum
            mov esi, {ring}
            {P} {SLOTS}                               ; [esp + 0x10]
            {P} eax                                   ; [esp + 0x0C] the strength
            sub esp, 12
        o1: cmp byte ptr [esi + 6], 0
            je o9
            call {at['live']:#x}
            test eax, eax
            je o9
            mov dword ptr [esp + 0x0C], eax
            movsx eax, word ptr [esi]
            mov edx, dword ptr [ebp + 0x1C]
            call sub3
            mov dword ptr [esp], eax
            movsx eax, word ptr [esi + 2]
            mov edx, dword ptr [ebp + 0x14]
            call sub3
            mov dword ptr [esp + 4], eax
            movsx eax, word ptr [esi + 4]
            mov edx, dword ptr [ebp + 0x10]
            call sub3
            mov dword ptr [esp + 8], eax
            mov edi, esp
            {P} esi
            call {at['along']:#x}
            pop esi
            test ebx, ebx
            js o9
            cmp dword ptr [ebp - 0x30], 0
            jne o2
            lea eax, [ebx*4]
            cmp eax, dword ptr [ebp - 0x0C]           ; a look that ends before
            jg o9
        o2: movzx ecx, byte ptr [esi + 6]
            lea ecx, [ecx + ecx*2]
            lea eax, [ebx*4]
            sub eax, dword ptr [esp + 0x1C]
            sub eax, dword ptr [ebp - 0x18]
            cdq
            xor eax, edx
            sub eax, edx                              ; from the middle of the way through
            lea edx, [ecx*4]
            add edx, dword ptr [ebp - 0x18]
            cmp eax, edx
            jg o9
            imul ebx, ebx
            imul ecx, ecx                             ; its radius, squared
            add ebx, ecx
        o3: mov eax, dword ptr [edi]
            imul eax, eax
            sub ebx, eax
            add edi, 4
            lea eax, [esp + 12]
            cmp edi, eax
            jb o3
            test ebx, ebx
            jle o9                                    ; what is left: radius - distance to its middle, squared
            cmp ebx, ecx
            jg o9                                     ; (so far that the squares went round)
            movzx eax, byte ptr [esi + 6]
            imul eax, dword ptr [esp + 0x0C]
            imul ebx
            idiv ecx
            lea eax, [eax + eax*8]
            shr eax, 2
            add dword ptr [esp + 0x14], eax
        o9: add esi, 12
            dec dword ptr [esp + 0x10]
            jnz o1
            add esp, 20
            pop eax
            pop esi
            pop edi
            ret
        sub3:                                         ; both in 1/192 of a unit
            lea eax, [eax + eax*2]
            sar edx, 11
            sub eax, edx
            ret
        """,
        # makes a hole. eax, edx, ebx: where, in 1/64 of a unit; ecx: radius, strength * 256. all lost but ebp
        'punch': f"""
            {P} ebp
            mov ebp, esp
            sub esp, 24                               ; -4 -8 -12 where, -16 what, -20 best score, -24 how many
            mov dword ptr [ebp - 12], eax
            mov dword ptr [ebp - 8], edx
            mov dword ptr [ebp - 4], ebx
            mov dword ptr [ebp - 16], ecx
            mov dword ptr [ebp - 20], 0x7FFFFFFF
            mov dword ptr [ebp - 24], {SLOTS}
            mov esi, {ring}
        c1: movzx ebx, byte ptr [esi + 6]
            mov eax, ebx
            test eax, eax
            jz c4
            call {at['live']:#x}
            test eax, eax
            jz c4
            cmp ebx, {HOLE['widest']}
            ja c4
            cmp byte ptr [ebp - 16], {HOLE['widest']}
            ja c4
            ; close to a shot's hole: the same one, deeper and wider
            xor ecx, ecx
        c2: movsx edx, word ptr [esi + ecx*2]
            sub edx, dword ptr [ebp + ecx*4 - 12]
            add edx, {HOLE['near']}
            cmp edx, {2 * HOLE['near']}
            ja c4
            inc ecx
            cmp ecx, 3
            jb c2
            mov ecx, dword ptr [ebp - 16]
            add al, ch
            cmp al, {HOLE['limit']}
            jbe c3
            mov al, {HOLE['limit']}
        c3: mov ah, al
            lea edx, [ebx + {HOLE['more']}]
            cmp edx, {HOLE['widest']}
            jle c5
            mov edx, {HOLE['widest']}
        c5: mov al, dl
            mov edi, esi
            jmp c8
        c4: imul eax, ebx
            cmp eax, dword ptr [ebp - 20]
            jge c6
            mov dword ptr [ebp - 20], eax
            mov edi, esi
        c6: add esi, 12
            dec dword ptr [ebp - 24]
            jnz c1
            mov eax, dword ptr [ebp - 12]
            mov word ptr [edi], ax
            mov eax, dword ptr [ebp - 8]
            mov word ptr [edi + 2], ax
            mov eax, dword ptr [ebp - 4]
            mov word ptr [edi + 4], ax
            mov eax, dword ptr [ebp - 16]
        c8: mov word ptr [edi + 6], ax
            mov eax, dword ptr [{A(CLOCK)}]
            mov dword ptr [edi + 8], eax
            mov esp, ebp
            pop ebp
            ret
        """,
        # no hole at all
        'wipe': f"""
            pushad
            xor eax, eax
            mov edi, {ring}
            lea ecx, [eax + {3 * SLOTS}]
            rep stosd
            popad
            ret
        """,
        # the debris of an explosion: edx + 2, + 6, + 10 is where. In or near a grenade's cloud it opens it
        'boom': f"""
            {own}
            jne b9
            pushad
            mov edi, eax
            mov esi, dword ptr [edx + 2]
            mov ebx, dword ptr [edx + 10]
            mov edx, dword ptr [edx + 6]
            sar esi, 10
            sar edx, 10
            sar ebx, 10
            mov ecx, dword ptr [{A(0x421A0C)}]
        b2: dec ecx
            js b8
            mov eax, ecx
            shl eax, 4
            mov ebp, eax
            add eax, dword ptr [{A(0x421A04)}]
            cmp byte ptr [eax + 14], 9
            jne b2
            add ebp, dword ptr [{A(0x421A1C)}]
            mov eax, dword ptr [ebp]
            sar eax, 10
            sub eax, esi
            add eax, 320
            cmp eax, 640
            ja b2
            mov eax, dword ptr [ebp + 4]
            sar eax, 10
            sub eax, edx
            add eax, 320
            cmp eax, 640
            ja b2
            mov ecx, {HOLE['big'] | HOLE['power'] << 8}
            cmp edi, {hex(0x35B7F0 + d['low'])}
            jne b3
            mov cl, {HOLE['small']}
        b3: mov eax, esi
            call {at['punch']:#x}
        b8: popad
        b9: jmp {debris}
        """,
        # the engine makes a system of record eax: the first cloud of all forgets the holes of before
        'make': f"""
            {own}
            jne m9
            cmp eax, 1
            jne m9
            pushad
            mov ecx, dword ptr [{A(0x421A0C)}]
            mov edx, dword ptr [{A(0x421A04)}]
        m1: dec ecx
            js m2
            mov eax, ecx
            shl eax, 4
            cmp byte ptr [eax + edx + 14], 9
            jne m1
            jmp m3
        m2: call {at['wipe']:#x}
        m3: popad
            jmp {at['born']:#x}
        m9: jmp {create}
        """,
        # makes it, and notes when: see LIFE
        'born': f"""
            call {create}
            test eax, eax
            jl t1
            {P} ecx
            {P} edx
            mov ecx, dword ptr [{A(0x421A18)}]
            mov ecx, dword ptr [ecx + eax*4]
            shl ecx, 4
            add ecx, dword ptr [{A(0x421A04)}]
            mov edx, dword ptr [{A(CLOCK)}]
            shr edx, 8
            mov byte ptr [ecx + 15], dl
            pop edx
            pop ecx
        t1: ret
        """,
        # the calls have just become ours, maybe in the middle of the making of a first cloud, which `born` will not see: all that is there begins now
        'stamp': f"""
            pushad
            mov ecx, dword ptr [{A(0x421A0C)}]
            mov edx, dword ptr [{A(0x421A04)}]
            mov eax, dword ptr [{A(CLOCK)}]
            shr eax, 8
        n5: dec ecx
            js n6
            mov byte ptr [edx + 15], al
            add edx, 16
            jmp n5
        n6: popad
            ret
        """,
        # a particle of record ecx is at the end of its life, in the system the engine is at: the number from 0 to 99 that says
        # whether it begins again (under `pc`: yes). For a cloud of ours that has had its time: no, with the option just turned off too
        'again': f"""
            cmp ecx, {hex(RECORD + d['low'])}
            jne g9
            mov eax, dword ptr [{A(0x421A10)}]
            call {at['hour']:#x}
            cmp edx, {v['stay']}
            jb g8
            {P} 100
            pop eax
            ret
        g8: xor edx, edx
            mov eax, {gen}
        g9: jmp {rnd}
        """,
        # how long ago the cloud of the system eax was made -> edx, in 256 ms. eax lost
        'hour': f"""
            shl eax, 4
            add eax, dword ptr [{A(0x421A04)}]
            mov edx, dword ptr [{A(CLOCK)}]
            shr edx, 8
            sub dl, byte ptr [eax + 15]
            movzx edx, dl
            ret
        """,
        # how thick the smoke of the system eax still is -> eax: 4096, then less and less from `thick` on, 0 at `gone`; edx: the same for
        # what it stops. With t the part of the time that is left: t ^ 3 for the eye, (t + t ^ 3) / 2 for the looks. The eye finds half of
        # the ground hidden with 1 / 20 of the thickness through the middle of a cloud and 1 / 3 at 2 units from it, a look is stopped one
        # time in two with 1 / 4 and 4 / 9 of COVER's there (all measured): with these two curves both come at the same time, 22 s and 18 s
        'fade': f"""
            call {at['hour']:#x}
            {P} {v['gone']}
            pop eax
            sub eax, edx
            jg y1
            xor eax, eax
        y1: cmp eax, {v['gone'] - v['thick']}
            jge y2
            mov edx, eax
            imul eax, eax
            imul eax, edx
            imul eax, eax, {round(2048 * 4096 / (v['gone'] - v['thick']) ** 3)}
            shr eax, 12
            imul edx, edx, {round(2048 / (v['gone'] - v['thick']))}
            add edx, eax
            add eax, eax
            ret
        y2: mov ax, 4096
            mov edx, eax
            ret
        """,
        # the pool has not edx places left: see POOL
        'pool': f"""
            {own}
            je e1
            jmp {halve}
        e1: pushad
            mov ebp, edx
            mov ebx, 4
        e2: xor eax, eax
            call {at['thin']:#x}
            jge e9
            dec ebx
            jnz e2
            mov ebx, 12
        e3: mov eax, {POOL['floor']}
            call {at['thin']:#x}
            jge e9
            dec ebx
            jnz e3
            mov ebp, {POOL['least']}
            mov ebx, ebp
        e4: mov eax, 1
            call {at['thin']:#x}
            jge e9
            dec ebx
            jnz e4
        e9: popad
            ret
        """,
        # eax 0: every other particle of what is not a grenade's cloud goes; else one in 16 of each cloud that has more than eax.
        # flags: the places left against ebp. ebx, ebp kept
        'thin': f"""
            {P} ebx
            {P} ebp
            {P} eax                                   ; [esp + 8] how many a cloud keeps
            mov ebx, dword ptr [{A(0x421A14)}]
            xor edx, edx                              ; which system
            mov eax, dword ptr [ebx]
            {P} eax                                   ; [esp + 4] where it starts
            imul edi, eax, 12
            add edi, dword ptr [{A(0x421A20)}]
            mov esi, edi
            {P} eax                                   ; [esp] how many are kept, all in all
        f1: cmp edx, dword ptr [{A(0x421A0C)}]
            jge f9
            mov ecx, edx
            shl ecx, 4
            add ecx, dword ptr [{A(0x421A04)}]
            xor ebp, ebp                              ; 0: leave it as it is
            cmp byte ptr [ecx + 14], 9
            mov ecx, dword ptr [ebx + 4]              ; where it ends
            je f2
            cmp dword ptr [esp + 8], 0
            jne f4
            mov ebp, 2                                ; keep those that have this bit
            jmp f4
        f2: mov eax, dword ptr [esp + 8]
            test eax, eax
            jz f4
            add eax, dword ptr [esp + 4]
            cmp ecx, eax
            jle f4
            mov ebp, 15                               ; leave out those that have all of these
        f4: mov eax, dword ptr [esp + 4]
        f5: cmp eax, ecx
            jge f8
            test ebp, ebp
            jz f7
            cmp ebp, 2
            jne f6
            test al, 2
            jnz f7
            jmp skip
        f6: {P} eax
            and eax, 15
            cmp eax, 15
            pop eax
            je skip
        f7: .byte 0xA5, 0xA5, 0xA5                    ; the particle, 12 bytes (movsd)
            inc dword ptr [esp]
            inc eax
            jmp f5
        skip:
            add esi, 12
            inc eax
            jmp f5
        f8: mov dword ptr [esp + 4], ecx
            mov eax, dword ptr [esp]
            mov dword ptr [ebx + 4], eax
            add ebx, 4
            inc edx
            jmp f1
        f9: pop eax
            pop ecx
            pop ecx
            pop ebp
            pop ebx
            mov dword ptr [{A(0x421A28)}], eax
            mov ecx, dword ptr [{A(0x421A24)}]
            sub ecx, eax
            cmp ecx, ebp
            ret
        """}


# --- when a cloud is drawn, and its foot -------------------------------------------------------------------------------
# The game drew a cloud when its walk came to the map cell of its middle: every cell of ground nearer than that was laid
# over its foot afterwards (straight lines, steps; from inside, a whole polygon), and with that cell out of the view there
# was no cloud at all. The walk (0x2B1DCC, and 0x2B1F24 when one looks straight down) goes ring after ring of cells, 1 unit
# each, from the farthest to the eye. So:
#  - `walk`, in place of the call to it, once a view (the small views have their own): lists the clouds that can be seen, by
#    their distance on the ground, wherever their middle is. The list is in the stack, its address in PEND while the walk goes.
#  - `cell`, in place of the walk's call for one cell: when it comes to the first ring nearer than the front of a cloud
#    (ORDER['front'] units before its middle), that cloud is drawn, by the game's own routine for its object (0x29DF38). What
#    stands nearer is drawn later, over it; its own ground is all there already. A cloud around the eye comes when the walk is
#    over. A thing in the front half of the cloud (nearer than ORDER['stand'] before its middle) stands before most of the
#    smoke: its ground is laid in its turn, the thing right after the cloud (`kept`). In a cloud, only what is nearer than
#    ORDER['self'] from the eye is not veiled. When a crest before the cloud hides the ground at its middle (`crest`), all from
#    that crest on is drawn over it.
#  - `gate`: the game's own call for a cloud during the walk draws nothing. Before the walk it draws the clouds that are beyond
#    the near ground (the game hides there what hills hide), and leaves a bit in PEND, so that `walk` does not draw them again.
#  - the foot (`foot`, once a cloud; `shade`, once a row of points): the ground is taken as a plane, through its heights at 4
#    places ORDER['around'] units from the middle. How far the ground is along the ray of a point is H / (a linear function of
#    the point: GROW, GX, GY), so no division is needed for a point: that function is compared with what it is where the
#    smoke begins (GN) and where it hides all (GQ further). Before the first the ground is nearer than the smoke: nothing is left there,
#    so the ground drawn later has no smoke to cut. It never goes from one to the other in less than a cell: no steps.
#    ORDER: dense, thickness for a unit of smoke; deepest, how far before the middle it begins, in thickness (2.6 units);
#    feet, the nearest ground that is looked at (1/3 unit); solid, what hides all (more than a mix needs: rim + 4096 / veil, 105); low, the least height of the eye over that plane.
# PEND: 0, or bits (clouds drawn before the walk), or 0x10000 (we call the game's routine for a cloud), or the frame of `turn`.
PEND = RING + 12 * SLOTS                          # 4 bytes, the end of record 6
assert not PEND - 4 < VAR < PEND + 4 and not RING - 4 < VAR < RECORD + 0x44 * 6, 'one place for two things'
ORDER = dict(front=3.4, stand=1.6, self=.7, crest=.08, beyond=1.5, around=2.5, reach=4.2, dense=37, deepest=96, feet=12, full=90, solid=116, low=.12)
assert B['inside'] == 13, 'the limit goes from it to 16 in one unit: 3 in `window`'
assert ORDER['solid'] > B['rim'] + 4096 / B['veil'], 'the ground would show as a line where the foot ends'
for p, q in (('fire', 'next1'), ('next1', 'kept'), ('far', 'far2'), ('cells', 'cells1'), ('cells1', 'cells2'), ('cells2', 'cells3')): assert any((p, q) in zip(r[3], r[3][1:]) for r in ROOMS), (p, 'goes on in', q)


def order(lang, v, at):
    """name -> source of what decides when a cloud is drawn, and of what the ground hides of it"""
    d = LANG[lang]; A = lambda a: hex(a + d['data']); C = lambda a: hex(a + d['code'])
    O = ORDER; pend = hex(PEND + d['low']); u16 = lambda x: round(x * 16)
    own = f'cmp dword ptr [{hex(SWITCH + d["low"])}], {at["roll"]:#x}'
    walks = C(0x2B1DCC), C(0x2B1F24); one, obj, cloud = C(0x2B1BC0), C(0x2A250C), C(0x29DF38)
    root, height = hex(0x2F0676 + d['call']), hex(0x2949C4)
    # the frame of `turn`, at ebp: how near the next cloud waits for (1/256 unit, squared), which one it is, then what is needed to fill it
    THR, OBJ, CUR, KEPT, TO, LIM, LEFT, NUM, EX, EY, EZ, VX, VY, VZ, DD, KEEP = [4 * k for k in range(16)]
    KEEPS = 40; ENT = KEEP + 4 * KEEPS
    FRAME = ENT + 8 * 65
    MAT = frame(v) + 12 + 0x24; S = O['around']
    axes = [A(a) for a in (0x41EB9A, 0x41EB92, 0x41EB96, 0x41EBB2, 0x41EBAA, 0x41EBAE)]
    b_ = lambda k: 'dword ptr [ebp + %d]' % L[k]
    begin = lambda walk: f"""
            {own}
            je w1
            and dword ptr [{pend}], 0
            jmp {walk}
        w1: pushad
            mov edi, {walk}
            jmp {at['turn']:#x}
        """
    heights = '\n'.join(f"""
            mov eax, dword ptr [esi]
            {sx} eax, dword ptr [esp + {ox}]
            mov edx, dword ptr [esi + 4]
            {sy} edx, dword ptr [esp + {oy}]
            call {height}
            mov dword ptr [esp + {to}], eax""" for sx, ox, sy, oy, to in (('add', 0, 'add', 4, 8), ('sub', 0, 'sub', 4, 12), ('sub', 4, 'add', 0, 16), ('add', 4, 'sub', 0, 20)))
    return {
        'walk': begin(walks[0]), 'walk2': begin(walks[1]),
        # edi: the walk to do; all the registers are saved
        'turn': f"""
            mov ecx, dword ptr [{A(0x421A0C)}]
            mov edx, dword ptr [{A(0x421A04)}]
        t0: dec ecx
            js t9
            cmp byte ptr [edx + 14], 9
            je t1
            add edx, 16
            jmp t0
        t9: and dword ptr [{pend}], 0             ; no cloud: the walk alone
            call edi
            popad
            ret
        t1: sub esp, {FRAME}
            mov ebp, esp
            mov dword ptr [ebp + {TO}], edi
            xor ecx, ecx
            mov dword ptr [ebp + {KEPT}], ecx
            mov dword ptr [ebp + {NUM}], ecx
        t2: mov eax, dword ptr [ecx*4 + {A(0x41EB68)}]      ; the eye, in 1/16 of a unit
            sar eax, 12
            mov dword ptr [ebp + ecx*4 + {EX}], eax
            inc ecx
            cmp ecx, 3
            jb t2
            ; how far the walk begins: its first cell
            movsx eax, word ptr [{A(0x427DE4)}]
            test eax, eax
            jle t3
            shl eax, 5
            add eax, dword ptr [{A(0x427DE0)}]
            sub eax, 32
            call {at['away']:#x}
            call {at['root']:#x}
        t3: mov dword ptr [ebp + {LIM}], eax
            mov dword ptr [ebp + {LEFT}], 300
            mov esi, {A(0x3C3240)}
        e1: cmp word ptr [esi + 1], 0x1D06
            jne e9
            cmp byte ptr [esi], 0
            je e9
            movsx eax, word ptr [esi + 3]
            imul eax, eax, 44
            mov eax, dword ptr [eax + {A(0x39A53A)}]
            test eax, eax
            js e9
            mov edx, dword ptr [{A(0x421A18)}]
            mov edi, dword ptr [edx + eax*4]      ; its system
            test edi, edi
            js e9
            mov eax, edi
            shl eax, 4
            mov edx, dword ptr [{A(0x421A04)}]
            cmp byte ptr [eax + edx + 14], 9
            jne e9
            add eax, dword ptr [{A(0x421A1C)}]
            xor ecx, ecx
        e2: mov edx, dword ptr [eax + ecx*4]
            sar edx, 12
            sub edx, dword ptr [ebp + ecx*4 + {EX}]
            mov dword ptr [ebp + ecx*4 + {VX}], edx
            inc ecx
            cmp ecx, 3
            jb e2
            mov eax, dword ptr [ebp + {VX}]
            imul eax, eax
            mov edx, dword ptr [ebp + {VY}]
            imul edx, edx
            add eax, edx
            call {at['root']:#x}
            mov dword ptr [ebp + {DD}], eax
            mov edx, dword ptr [ebp + {LIM}]
            lea ecx, [edx + {u16(3)}]
            cmp eax, ecx
            jg e9                                 ; far: the game's own way
            mov ecx, edx
            shr ecx, 3
            sub edx, ecx
            cmp eax, edx
            jl e3                                 ; (`gate` left it)
            mov ecx, edi
            and ecx, 15
            bt dword ptr [{pend}], ecx
            jc e9                                 ; and it is drawn
        e3: mov ebx, {axes[3]}
            call {at['dot']:#x}
            mov edi, ecx                          ; how deep in the view
            mov ebx, {axes[0]}
            call {at['dot']:#x}
            mov eax, ecx
            cdq
            xor eax, edx
            sub eax, edx
            cmp edi, {-u16(O['reach'])}
            jl e9                                 ; behind
            sub eax, edi                          ; (as wide as deep: the edge of the view)
            cmp eax, {u16(O['reach'] * 1.5)}
            jg e9                                 ; beside
            test eax, eax
            jg e4
            mov ecx, dword ptr [ebp + {LIM}]
            add ecx, {u16(O['beyond'])}
            cmp dword ptr [ebp + {DD}], ecx
            jg e9                                 ; its middle is in the view: the game found it hidden
        e4: mov eax, dword ptr [ebp + {DD}]
            mov ecx, dword ptr [ebp + {NUM}]
            cmp ecx, 64
            jae e9
            lea ebx, [ebp + ecx*8 + {ENT}]
        i1: lea edx, [ebp + {ENT}]                ; the farthest first
            cmp ebx, edx
            je i2
            mov edx, dword ptr [ebx - 8]
            cmp edx, eax
            jge i2
            mov dword ptr [ebx], edx
            mov edx, dword ptr [ebx - 4]
            mov dword ptr [ebx + 4], edx
            sub ebx, 8
            jmp i1
        i2: mov dword ptr [ebx], eax
            mov dword ptr [ebx + 4], esi
            inc dword ptr [ebp + {NUM}]
        e9: add esi, 0x25
            dec dword ptr [ebp + {LEFT}]
            jnz e1
            mov ecx, dword ptr [ebp + {NUM}]
            or dword ptr [ebp + ecx*8 + {ENT}], -1
            lea eax, [ebp + {ENT}]
            mov dword ptr [ebp + {CUR}], eax
            call {at['next1']:#x}
            mov dword ptr [{pend}], ebp
            call dword ptr [ebp + {TO}]
            ; the clouds that are left are around the eye
        g1: mov esi, dword ptr [ebp + {CUR}]
            cmp dword ptr [esi], 0
            jl g2
            call {at['fire']:#x}
            jmp g1
        g2: call {at['kept']:#x}
        g4: and dword ptr [{pend}], 0
            lea esp, [ebp + {FRAME}]
            popad
            ret
        """,
        # one cell of the walk. eax: the cell, edx: what fills its ground
        'cell': f"""
            cmp dword ptr [{pend}], 0xFFFF
            ja ce1
        c0: jmp {one}
            ; most cells wait for nothing: told here without `pushad` nor a call (`away` and `thing`, written out). Else the long way
        ce1: lea esp, [esp - 12]
            mov dword ptr [esp], ebx
            mov dword ptr [esp + 4], ecx
            mov dword ptr [esp + 8], ebp
            mov ebp, dword ptr [{pend}]
            movsx ebx, word ptr [eax + 0x10]
            movsx ecx, word ptr [eax + 0x12]
            shl ebx, 4
            shl ecx, 4
            sub ebx, dword ptr [ebp + {EX}]
            sub ecx, dword ptr [ebp + {EY}]
            add ebx, 8
            add ecx, 8
            imul ebx, ebx
            imul ecx, ecx
            add ebx, ecx
            cmp ebx, dword ptr [ebp + {THR}]
            jb ce3
            mov ecx, dword ptr [eax]
            test ecx, ecx
            jz ce2
            movsx ecx, word ptr [ecx]
            test ecx, ecx
            jle ce4
            imul ecx, ecx, 0x25
            mov ebx, dword ptr [ecx + {A(0x3C324F)}]
            mov ecx, dword ptr [ecx + {A(0x3C3253)}]
            sar ebx, 12
            sar ecx, 12
            sub ebx, dword ptr [ebp + {EX}]
            sub ecx, dword ptr [ebp + {EY}]
            imul ebx, ebx
            imul ecx, ecx
            add ebx, ecx
        ce4: cmp ebx, dword ptr [ebp + {OBJ}]
            jb ce3
        ce2: mov ebx, dword ptr [esp]
            mov ecx, dword ptr [esp + 4]
            mov ebp, dword ptr [esp + 8]
            lea esp, [esp + 12]
            jmp {one}
        ce3: mov ebx, dword ptr [esp]
            mov ecx, dword ptr [esp + 4]
            mov ebp, dword ptr [esp + 8]
            lea esp, [esp + 12]
            pushad
            mov ebp, dword ptr [{pend}]
            mov edi, eax
            call {at['away']:#x}
            mov ebx, eax
        c2: cmp ebx, dword ptr [ebp + {THR}]
            jae c3
            call {at['fire']:#x}
            jmp c2
        c3: cmp dword ptr [edi], 0
            je c8
            call {at['thing']:#x}
            cmp eax, dword ptr [ebp + {OBJ}]
            jae c8
            mov ecx, dword ptr [ebp + {KEPT}]
            cmp ecx, {KEEPS}
            jae c8
            ; its ground now, what stands there after the smoke
            mov dword ptr [ebp + ecx*4 + {KEEP}], edi
            inc dword ptr [ebp + {KEPT}]
            mov edx, dword ptr [esp + 20]
            {P} dword ptr [edi]
            and dword ptr [edi], 0
            mov eax, edi
            call {one}
            pop dword ptr [edi]
            popad
            ret
        c8: popad
            jmp c0
        """,
        # the next cloud of the list of ebp. eax, ecx, edx, esi lost (it goes on in `next1`, and that in `kept`: they stay in this order)
        'fire': f"""
            mov esi, dword ptr [ebp + {CUR}]
            mov eax, dword ptr [esi + 4]
            mov dword ptr [{pend}], 0x10000
            call {cloud}
            mov dword ptr [{pend}], ebp
            add dword ptr [ebp + {CUR}], 8
        """,
        'next1': f"""
            mov esi, dword ptr [ebp + {CUR}]
            mov eax, dword ptr [esi]
            mov ecx, eax
            sub eax, {u16(O['front'])}
            jns n1
            xor eax, eax
        n1: imul eax, eax
            mov dword ptr [ebp + {THR}], eax
            xor eax, eax
            test ecx, ecx
            js n3                                 ; no more cloud
            call {at['crest']:#x}
            sub ecx, {u16(O['stand'])}
            cmp ecx, {u16(O['self'])}
            jge n2
            mov ecx, {u16(O['self'])}
        n2: imul ecx, ecx
            mov eax, ecx
        n3: mov dword ptr [ebp + {OBJ}], eax
        """,
        # the cloud esi of the list, ecx away: does the ground before it hide its foot? Then that ground is drawn over it, from
        # the crest on. eax, edx lost
        'crest': f"""
            cmp ecx, {u16(2)}
            jl q9
            pushad
            mov edi, ecx                          ; the distance that is looked at, in 1/16 unit: the middle, then a unit nearer each time
            call {at['rise']:#x}
            lea ebx, [eax + {round(O['crest'] * 65536 / 16)}]      ; the steepest so far
            mov edx, 4
        q1: sub edi, 16
            cmp edi, 12
            jl q8
            {P} edx
            call {at['rise']:#x}
            pop edx
            cmp eax, ebx
            jle q2
            mov ebx, eax
            lea eax, [edi + 8]
            imul eax, eax
            cmp eax, dword ptr [ebp + {THR}]
            jle q2
            mov dword ptr [ebp + {THR}], eax
        q2: dec edx
            jnz q1
        q8: popad
        q9: ret
        """,
        # how steep the eye sees the ground at edi toward the cloud esi, which is ecx away -> eax (for 1/16 unit). edx lost
        'rise': f"""
            {P} ebx
            mov ebx, dword ptr [esi + 4]
            mov eax, dword ptr [ebx + 19]
            sub eax, dword ptr [{A(0x41EB6C)}]
            imul edi
            idiv ecx
            add eax, dword ptr [{A(0x41EB6C)}]
            {P} eax
            mov eax, dword ptr [ebx + 15]
            sub eax, dword ptr [{A(0x41EB68)}]
            imul edi
            idiv ecx
            add eax, dword ptr [{A(0x41EB68)}]
            pop edx
            call {height}
            sub eax, dword ptr [{A(0x41EB70)}]
            cdq
            idiv edi
            pop ebx
            ret
        """,
        # what was kept, and does not wait for the next cloud too. eax, ecx, edx, esi lost
        'kept': f"""
            {P} edi
            {P} ebx
            xor edi, edi
            xor ebx, ebx
        v3: cmp edi, dword ptr [ebp + {KEPT}]
            jge v9
            mov esi, dword ptr [ebp + edi*4 + {KEEP}]
            inc edi
            {P} edi
            mov edi, esi
            call {at['thing']:#x}
            pop edi
            cmp eax, dword ptr [ebp + {OBJ}]
            jae v8
            mov dword ptr [ebp + ebx*4 + {KEEP}], esi
            inc ebx
            jmp v3
        v8: mov eax, esi
            mov edx, 3
            call {obj}
            jmp v3
        v9: mov dword ptr [ebp + {KEPT}], ebx
            pop ebx
            pop edi
            ret
        """,
        # from the eye to the middle of the cell eax, squared -> eax. ecx lost
        'away': f"""
            movsx ecx, word ptr [eax + 0x10]
            movsx eax, word ptr [eax + 0x12]
            shl ecx, 4
            shl eax, 4
            add ecx, 8
            add eax, 8
            sub ecx, dword ptr [ebp + {EX}]
            sub eax, dword ptr [ebp + {EY}]
            imul ecx, ecx
            imul eax, eax
            add eax, ecx
            ret
        """,
        # from the eye to what stands in the cell edi (the first thing: one that is wider than a cell is in the nearest), squared -> eax. ecx lost
        'thing': f"""
            mov eax, dword ptr [edi]
            movsx eax, word ptr [eax]
            test eax, eax
            jg y1
            mov eax, edi                          ; a plant: the cell's own
            jmp {at['away']:#x}
        y1: imul eax, eax, 0x25
            mov ecx, dword ptr [eax + {A(0x3C324F)}]
            sar ecx, 12
            sub ecx, dword ptr [ebp + {EX}]
            mov eax, dword ptr [eax + {A(0x3C3253)}]
            sar eax, 12
            sub eax, dword ptr [ebp + {EY}]
            imul ecx, ecx
            imul eax, eax
            add eax, ecx
            ret
        """,
        # square root of eax
        'root': f"""
            pushad
            test eax, eax
            jz o1
            call {root}
            shr eax, 8
        o1: mov dword ptr [esp + 28], eax
            popad
            ret
        """,
        # the vector of the frame ebp along the row of the camera at ebx (its three numbers are at + 0, - 8, - 4, the last one 24
        # times smaller) -> ecx. eax, edx lost
        'dot': f"""
            mov eax, dword ptr [ebx - 4]
            imul eax, dword ptr [ebp + {VZ}]
            sar eax, 13
            lea ecx, [eax + eax*2]
            mov eax, dword ptr [ebx]
            imul eax, dword ptr [ebp + {VX}]
            sar eax, 16
            add ecx, eax
            mov eax, dword ptr [ebx - 8]
            imul eax, dword ptr [ebp + {VY}]
            sar eax, 16
            add ecx, eax
            ret
        """,
        # the engine wants the cloud drawn. ebx, edx: what `main` needs
        'gate': f"""
            {own}
            jne z1
            cmp dword ptr [{pend}], 0x10000
            ja z2                                 ; the walk goes on: we do it
            je z1                                 ; we do
            pushad
            call {at['far']:#x}
            mov ebx, eax
            movsx ecx, word ptr [{A(0x427DE4)}]
            test ecx, ecx
            jle z3
            shl ecx, 5
            add ecx, dword ptr [{A(0x427DE0)}]    ; (behind the cell where the walk begins)
            movsx eax, word ptr [ecx - 16]
            shl eax, 16
            movsx edx, word ptr [ecx - 14]
            shl edx, 16
            call {at['far2']:#x}
            imul eax, eax, 225
            shr eax, 8
            cmp ebx, eax
            jb z4                                 ; nearer: `walk` finds it
        z3: mov ecx, dword ptr [{A(0x421A10)}]
            and ecx, 15
            bts dword ptr [{pend}], ecx
            popad
        z1: jmp {at['main']:#x}
        z4: popad
        z2: ret
        """,
        # from the eye to the middle of the cloud that is drawn, on the ground, in 1/16 unit, squared -> eax. ecx, edx lost
        'far': f"""
            mov ecx, dword ptr [{A(0x421A10)}]
            shl ecx, 4
            add ecx, dword ptr [{A(0x421A1C)}]
            mov eax, dword ptr [ecx]
            mov edx, dword ptr [ecx + 4]
        """,
        'far2': f"""
            sub eax, dword ptr [{A(0x41EB68)}]
            sar eax, 12
            imul eax, eax
            sub edx, dword ptr [{A(0x41EB6C)}]
            sar edx, 12
            imul edx, edx
            add eax, edx
            ret
        """,
        # how far the cloud is, on the ground -> DIST, 16.16; and how many of its puffs are drawn for that -> eax
        'few': f"""
            call {at['far']:#x}
            call {at['root']:#x}
            shl eax, 12
            mov {m('DIST', 4)}, eax
            sar eax, 17
            add eax, {v['few']}
            cmp eax, 7
            jle few2
            mov al, 7
        few2:
            ret
        """,
        # the ground as a plane near the cloud, and what `shade` needs of it
        'foot': f"""
            lea ebp, [esp + 4]
            sub esp, 48                           ; 0, 4: a step toward the eye; 8 to 20: heights before, behind, on both sides; 24, 28: the slope; 32 to 40: the plane in the view; 44: how high the eye is
            mov esi, dword ptr [{A(0x421A10)}]
            shl esi, 4
            add esi, dword ptr [{A(0x421A1C)}]
            mov ebx, {b_('DIST')}
            mov edi, 0x4000
            xor ecx, ecx
            cmp ebx, 0x8000
            jl p1
            mov eax, dword ptr [{A(0x41EB68)}]
            sub eax, dword ptr [esi]
            cdq
            shld edx, eax, 14
            shl eax, 14
            idiv ebx
            mov edi, eax
            mov eax, dword ptr [{A(0x41EB6C)}]
            sub eax, dword ptr [esi + 4]
            cdq
            shld edx, eax, 14
            shl eax, 14
            idiv ebx
            mov ecx, eax
        p1: imul eax, edi, {round(S * 4)}
            mov dword ptr [esp], eax
            imul eax, ecx, {round(S * 4)}
            mov dword ptr [esp + 4], eax
            {heights}
            sar edi, 2
            sar ecx, 2
            mov ebx, dword ptr [esp + 8]
            sub ebx, dword ptr [esp + 12]
            imul ebx, ebx, {round(65536 / (2 * S)) >> 2}
            sar ebx, 14                           ; how much it rises toward the eye, a unit
            mov edx, dword ptr [esp + 16]
            sub edx, dword ptr [esp + 20]
            imul edx, edx, {round(65536 / (2 * S)) >> 2}
            sar edx, 14                           ; and aside
            mov dword ptr [esp + 44], edx
            mov eax, ebx
            imul eax, edi
            imul edx, ecx
            sub eax, edx
            sar eax, 12
            mov dword ptr [esp + 24], eax
            mov eax, ebx
            imul eax, ecx
            mov edx, dword ptr [esp + 44]
            imul edx, edi
            add eax, edx
            sar eax, 12
            mov dword ptr [esp + 28], eax
            ; the eye above the plane
            mov eax, dword ptr [esp + 8]
            add eax, dword ptr [esp + 12]
            add eax, dword ptr [esp + 16]
            add eax, dword ptr [esp + 20]
            sar eax, 2
            mov ecx, dword ptr [{A(0x41EB70)}]
            sub ecx, eax
            mov eax, {b_('DIST')}
            imul ebx
            shrd eax, edx, 16
            sub ecx, eax
            ; from near and from inside: above the ground at its own feet, which that plane can miss
            mov ebx, 0x38000
            sub ebx, {b_('DIST')}
            jle p3
            cmp ebx, 0x20000
            jle p9
            mov ebx, 0x20000
        p9: mov eax, dword ptr [{A(0x41EB68)}]
            mov edx, dword ptr [{A(0x41EB6C)}]
            call {height}
            neg eax
            add eax, dword ptr [{A(0x41EB70)}]
            sub eax, ecx
            imul ebx
            shrd eax, edx, 17
            add ecx, eax
        p3: cmp ecx, {round(O['low'] * 65536)}
            jge p2
            mov ecx, {round(O['low'] * 65536)}
        p2: mov dword ptr [esp + 44], ecx
            ; how fast the ray of a point goes down to it: for each of the view's three axes, against its length squared
            lea esi, [ebp + {MAT}]
            xor edi, edi
        r1: xor ebx, ebx
            xor ecx, ecx
        r2: mov eax, dword ptr [esi + ecx*4]
            sar eax, 4
            imul eax, eax
            shr eax, 8
            add ebx, eax
            inc ecx
            cmp ecx, 3
            jb r2
            inc ebx
            mov eax, dword ptr [esi]
            imul dword ptr [esp + 24]
            shrd eax, edx, 16
            mov ecx, eax
            mov eax, dword ptr [esi + 4]
            imul dword ptr [esp + 28]
            shrd eax, edx, 16
            add eax, ecx
            sub eax, dword ptr [esi + 8]
            cdq
            shld edx, eax, 16
            shl eax, 16
            idiv ebx
            mov dword ptr [esp + edi*4 + 32], eax
            add esi, 12
            inc edi
            cmp edi, 3
            jb r1
            ; at the first point, then from one to the next, aside and down
            mov ecx, dword ptr [{A(0x4219F0)}]
            sar ecx, 16
            sub ecx, {b_('X0')}
            neg ecx
            mov ebx, dword ptr [{A(0x4219EC)}]
            sar ebx, 16
            sub ebx, {b_('Y')}
            neg ebx
            mov eax, dword ptr [esp + 32]
            imul ecx
            idiv dword ptr [{A(0x4219FC)}]
            add dword ptr [esp + 40], eax
            mov eax, dword ptr [esp + 36]
            imul ebx
            idiv dword ptr [{A(0x4219F8)}]
            add eax, dword ptr [esp + 40]
            mov {b_('GROW')}, eax
            mov eax, dword ptr [esp + 32]
            imul {b_('CW')}
            idiv dword ptr [{A(0x4219FC)}]
            mov {b_('GX')}, eax
            mov eax, dword ptr [esp + 36]
            imul {b_('CW')}
            idiv dword ptr [{A(0x4219F8)}]
            mov {b_('GY')}, eax
            ; the distances are along the view's axis: longer for a cloud aside
            mov ecx, {b_('DIST')}
            mov eax, 256
            cmp ecx, 0x18000
            jl p5
            mov ebx, dword ptr [{A(0x42195C)}]
            mov eax, 360
            cmp ebx, 0x4000
            jl p5
            mov eax, ecx
            shl eax, 8
            cdq
            idiv ebx
            cmp eax, 256
            jge p4
            mov eax, 256
        p4: cmp eax, 360
            jle p5
            mov eax, 360
        p5: imul ecx, ecx, {O['dense']}
            shr ecx, 16
            mov esi, ecx                          ; the middle, in thickness
            imul ecx, dword ptr [esp + 44], {O['dense']}
            mul ecx
            shrd eax, edx, 8
            mov ebx, eax                          ; (over a point's number: how far the ground is there)
            ; that number where the smoke begins, half way to its middle (thin smoke begins there), where it hides all
            lea ecx, [esi - {O['deepest']}]
            mov eax, {O['feet']}
            call share
            mov {b_('GN')}, eax
            mov edi, eax
            lea ecx, [esi - {O['deepest'] // 2}]
            mov eax, {O['feet'] + 2}
            call share
            sub eax, edi
            neg eax
            mov dword ptr [esp], eax
            lea ecx, [esi + 10]
            mov eax, {O['full']}
            call share
            sub edi, eax
            mov eax, {b_('GX')}
            cdq
            xor eax, edx
            sub eax, edx
            mov ecx, eax
            mov eax, {b_('GY')}
            cdq
            xor eax, edx
            sub eax, edx
            lea eax, [eax + ecx + 1]
            cmp edi, eax                          ; not in less than a cell
            jge p6
            mov edi, eax
        p6: mov eax, {b_('GN')}
            sub eax, edi
            jns p7
            xor eax, eax
        p7: cmp eax, dword ptr [esp]              ; (at the ground's horizon every ray is full)
            jge p8
            mov dword ptr [esp], eax
        p8: lea eax, [edi + edi]
            mov {b_('GQ')}, eax
            mov eax, {O['solid'] << 16}
            xor edx, edx
            div edi
            mov {b_('GSL')}, eax
            mul dword ptr [esp]
            shrd eax, edx, 16
            mov {b_('GLO')}, eax
            add esp, 48
            ret
        share:
            cmp ecx, eax
            jge s1
            mov ecx, eax
        s1: mov eax, ebx
            xor edx, edx
            div ecx
            ret
        """,
        # one row of points: only the smoke that is before the ground
        'shade': f"""
            lea ebp, [esp + 4]
            lea edi, [ebp + {ACC}]
            mov ecx, {b_('NC')}
            mov ebx, {b_('GN')}
            sub ebx, {b_('GROW')}                 ; how much more than at the front of the smoke, at the first point
            mov eax, {b_('GY')}
            add {b_('GROW')}, eax
            mov eax, {b_('GX')}
            imul eax, ecx
            neg eax
            add eax, ebx
            cmp eax, {b_('GQ')}
            jl h0
            cmp ebx, {b_('GQ')}
            jge h8                                ; the whole row is above the ground
        h0: inc ecx
        h1: mov esi, dword ptr [edi]
            test esi, esi
            jle h9
            cmp ebx, {b_('GQ')}
            jge h9
            xor edx, edx
            test ebx, ebx
            jle h4                                ; the ground is nearer than the smoke
            mov eax, 1024                         ; a ray that goes through less smoke meets it later
            sub eax, esi
            jns h2
            xor eax, eax
        h2: imul eax, {b_('GLO')}
            sar eax, 10
            mov edx, ebx
            imul edx, {b_('GSL')}
            shr edx, 16
            sub edx, eax
            jns h3
            xor edx, edx
        h3: cmp edx, esi
            jge h9
        h4: mov dword ptr [edi], edx
        h9: add edi, 12
            sub ebx, {b_('GX')}
            dec ecx
            jnz h1
        h8: ret
                """}


def call(a, to): return b'\xE8' + struct.pack('<i', to - a - 5)


_built = {}


def build(lang, v, ks=None):
    """[(address, bytes)] of the rooms' contents, and name -> address of everything in them"""
    key = (lang, repr(sorted(v.items())), repr(sorted(COVER.items())), repr(sorted(HOLE.items())), repr(sorted(POOL.items())))
    if key in _built: return _built[key]
    from keystone import Ks, KS_ARCH_X86, KS_MODE_32
    ks = ks or Ks(KS_ARCH_X86, KS_MODE_32)
    names = [n for r in ROOMS for n in r[3]]; at = dict.fromkeys(names, 0x2A0000); last = None; asm = {}

    def go(src, base):
        src = '\n'.join(x.split(';')[0] for x in src.splitlines())
        if (src, base) not in asm:
            try: asm[src, base] = bytes(ks.asm(src, base)[0])
            except Exception as x: raise SystemExit('%s\n%s' % (x, src))
        return asm[src, base]
    at['next'] = 0x2A0000
    for _ in range(8):
        S = dict(drawer(lang, v, at)); S.update(cover(lang, v, at)); S.update(order(lang, v, at)); out = []
        for en, fr, size, what in ROOMS:
            base = a = en if lang == 'en' else fr; b = b''
            for n in what:
                if n == 'VT': b += bytes(-(a + len(b)) % 8)
                p = at[n] = a + len(b)
                if n[0] == 'V' and n[1:].isdigit(): b += grain(int(n[1:]))
                elif n == 'VT': b += struct.pack('<16I', *[at['V%d' % (k % 8)] - 32 + k // 8 * 4 for k in range(16)]) + GREYS
                elif n == 'solid': b += b'\xFF' * 32
                else: b += go(S[n], p)
            out.append((base, b))
        # `way` jumps back into `ray`: where its "next" is, told by the bytes of inc [ebp-0x10]
        r = [b for a, b in out if a == (ROOMS[3][0] if lang == 'en' else ROOMS[3][1])][0]
        k = r.rfind(b'\xFF\x45\xF0'); assert k > 0 and r.count(b'\xFF\x45\xF0') == 1
        at['next'] = (ROOMS[3][0] if lang == 'en' else ROOMS[3][1]) + k
        if out == last: break
        last = out
    else: raise SystemExit('the addresses do not settle')
    for (a, b), r in zip(out, ROOMS): assert len(b) <= r[2], (hex(a), r[3], len(b), 'of', r[2])
    assert at['VT'] % 8 == 0
    _built[key] = out, at
    return _built[key]


def pieces(lang, v):
    """[(address, bytes)] in the order they are written: the code, then what makes the engine use it"""
    low = LANG[lang]['low']; code, at = build(lang, v)
    return (code + [(BEHAV + low, BEHAVIOUR), (RECORD + low, record(v))]
            + [(SWITCH + low, struct.pack('<I', at['roll']))] + [(e + low, b'\x01') for e in EFFECTS])


def sites(lang):
    """the calls the game rewrites itself: [(address, the game's bytes, ours)]"""
    d = LANG[lang]; at = build(lang, B)[1]
    return [(a + d[k], call(a + d[k], b + d[kb]), call(a + d[k], at[n])) for a, k, b, kb, n in SITES]


def cs(images):
    """the C# table; images: the two games' programs as they sit in memory from 0x1AB000 on, to tell their bytes"""
    q = lambda l: 'new string[] { ' + ', '.join('"%s"' % x for x in l) + ' }'
    PC = {l: pieces(l, B) for l in ('en', 'fr')}; sha = {}; off = {}
    for l in PC:
        img = open(images[l], 'rb').read()
        old = [img[a - 0x1AB000:a - 0x1AB000 + len(b)] for a, b in PC[l]]
        k = MALLOC[l][0] - 0x1AB000; assert img[k:k + 4].hex().upper() == MALLOC[l][1] and not any(img[VAR + LANG[l]['low'] - 0x1AB000:][:4]), (l, 'not the C library\'s malloc, or the word is taken')
        assert old[-1] == old[-2] == b'\x0B' and not any(old[len(ROOMS)]), (l, 'not the game\'s own bytes')
        assert old[-3] == struct.pack('<I', 0x2DDDA4 + LANG[l]['ray']) and all(img[a - 0x1AB000:a - 0x1AB000 + 5] == o for a, o, _ in sites(l)), (l, 'not the game\'s own calls')
        for a, w in zip(CASTER[l], (CASTER['frame'], CASTER['record'])): assert img[a - 0x1AB000:][:len(w) // 2].hex().upper() == w, (l, 'not the routine that casts')
        sha[l] = [hashlib.sha256(o).hexdigest() for o in old]; off[l] = old[-3:]
    out = ["// Generated by tools/smoke_cloud.py (python smoke_cloud.py cs EN_IMAGE FR_IMAGE): do not edit.",
           "// Thicker smoke: the drawing of a smoke grenade's cloud, what it stops, the holes that shots make in it, and who gives",
           "// way when the particle engine has no place left. Pieces of code and tables in routines of the game nothing calls, then",
           "// a behaviour (8 bytes) and a record (0x44) of the engine nothing uses. Then the switches: where the engine's random",
           "// numbers come from (the cover, the holes and the rest are on while it is ours) and, for each of the grenade's two",
           "// effects, the number of its record (1 = ours, 0B = the game's). English, then French.",
           "static class SmokeCloud", "{",
           "    public const int Switches = %d;                  // the last pieces" % (1 + len(EFFECTS)),
           "    public static readonly string[][] Off = { %s };        // what the game has there" % ', '.join(q(o.hex().upper() for o in off[l]) for l in PC),
           "    // the calls that the game itself makes ours, when the cover is on and a cloud is made: where, its bytes, ours",
           "    public static readonly uint[][] SiteAt = { %s };" % ', '.join('new uint[] { ' + ', '.join('0x%X' % x[0] for x in sites(l)) + ' }' for l in PC),
           "    public static readonly string[][] SiteOld = { %s };" % ', '.join(q(x[1].hex().upper() for x in sites(l)) for l in PC),
           "    public static readonly string[][] SiteNew = { %s };" % ', '.join(q(x[2].hex().upper() for x in sites(l)) for l in PC),
           "    public static readonly uint[][] At = { %s };" % ', '.join('new uint[] { ' + ', '.join('0x%X' % a for a, _ in PC[l]) + ' }' for l in PC),
           "    // the open holes: the game's own data, written by our code only (%d of 12 bytes, in the engine's records 5 and 6)" % SLOTS,
           "    public static readonly uint[] Holes = { %s };" % ', '.join('0x%X' % (RING + LANG[l]['low']) for l in PC),
           "    // where our drawer keeps the address of the block it asked the game for: 0 not yet, 1 the game had no room (TNPlusBlend.cs)",
           "    public static readonly uint[] Blend = { %s };" % ', '.join('0x%X' % (VAR + LANG[l]['low']) for l in PC),
           "    public static readonly string[][] Sha = {        // of the game's own bytes there", ",\n".join('        ' + q(sha[l]) for l in PC), "    };",
           "    public static readonly string[][] New = {", ",\n".join('        ' + q(b.hex().upper() for _, b in PC[l]) for l in PC), "    };", "}"]
    open(os.path.join(HERE, '..', 'src', 'TNPlusSmoke.cs'), 'w', encoding='ascii', newline='\r\n').write('\n'.join(out) + '\n')


if __name__ == '__main__':
    if sys.argv[1:] == ['size']:
        for l in LANG:
            for k in VERSIONS:
                for (a, b), r in zip(build(l, VERSIONS[k])[0], ROOMS): print(l, k, hex(a), len(b), 'of', r[2], *r[3])
    elif sys.argv[1:2] == ['cs']: cs(dict(en=sys.argv[2], fr=sys.argv[3]))
