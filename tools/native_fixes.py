# Original bugs fixed in place (same length, no cave), the first two after TNova Native (Callemann, MIT):
#  - sky: the clouds jump up and down while walking (engine/features/terrain_raster.py, sky_row_body). Each screen
#    row of the sky ray (EN 0x2A73DE-0x2A7423) was the previous row's plus a rounded step, so the rounding piled up
#    from row to row and a small tilt of the walk moved the cloud layer by a visible step. Each row is now worked out
#    directly from the view coefficients (EN 0x41EB9E-0x41EBB2).
#  - drone readiness: the damage test of a drone's weapons reads the energy record of the weapon as null and then
#    reads low memory (EN 0x28F05F, engine/features/weapon_timing.py, readiness_body). A null record now answers
#    "not enough charge", which the damage code counts as an intact weapon.
#  - stereo sounds: a sound played on two channels takes two of the game's 16 sound slots and links them. When none is
#    left the slot is -1, and the game linked it all the same: it wrote in front of its tables, then over its own code,
#    and closed (DOSBox's log: "Illegal read from ..., CS:IP 180:31ee27" first). With a slot missing, the sound that
#    did start plays alone, and the caller gets its slot (-1, "no sound", when neither did): the game follows and stops
#    it like any other. (Found by skw's tests, 08/12 and 22/12/2026.)
#  - pause: a question of the game ("Abort mission?", "Exit Terra Nova?") stops the clock, and starts it again once
#    answered, even when the game was stopped before it came: by P, or by the options screen, which asks them too. After
#    a No the clock ran on with "Paused" on the screen and the physics off, P had to be pressed twice, and the physics
#    then played all that time in one turn: the units stood up to hundreds of metres further. Now the clock stops again
#    after a No when the mission's physics is still off (EN 0x446AEC, bit 9): only a pause takes that task out of a
#    running mission. The two places that answer No (a key, a click) become one, spread over both.
#  - by the clock (all three with the jets by the clock, ini jets; the first two alone with ini armour_back): the armour
#    that comes back to a suit, the health that comes back to a tank and the fuel that the jets burn are worked out at each
#    turn of the game in whole points, and what is left of a point is lost. 45 points of armour a second are 1 a turn at 25
#    turns a second, and none at all above 45: on a fast PC no plate ever comes back, to the player or to anybody else, and
#    a second of jets burns 125 points at 8 ms a turn for 200 at 40 ms. A turn now counts the whole points that the
#    mission's clock has passed since the turn before: the figures of the game's own tables at any pace, and nothing to
#    remember from one turn to the next. (The fuel's place is the same code in both executables: the armour's and the
#    health's tell them apart, so it is never looked for alone.)
# French exe: the same code (sky 0x10 earlier, its variables 0xB0 further; drone readiness and what goes by the clock at the
# same addresses, their tables 0xB0 further), found by code signature against the English one.
#   python native_fixes.py         prints the pieces
#   python native_fixes.py test    runs the stereo sounds' piece (every answer of the two slots), the pause's (every state
#                                  the question can find) and what goes by the clock (turns of 1 to 120 ms) in unicorn, both exes
#   python native_fixes.py cs      C# table for TN+ (src/TNPlusNative.cs)
import sys
from keystone import Ks, KS_ARCH_X86, KS_MODE_32

# per exe: sky site, its variables (9E, A2, A6, AA, AE, B2 in the English exe), drone site, energy table
EXES = [('en', 0x2A73DE, 0x41EB9E, 0x28F05F, 0x395118, 0x2EFFFA, (0x2F00E8, 0x2F02A8, 0x35FB5C), 0x44B640),
        ('fr', 0x2A73CE, 0x41EC4E, 0x28F05F, 0x3951C8, 0x2F01EA, (0x2F02D8, 0x2F0498, 0x35FC04), 0x44B6F0)]
SKY_LEN = 0x45
SKY_OLD = ('8b54245489c18944245429d1a1{aa}89ca8b5c240cf7ea0facd01089ca01c3a1{b2}8b742410f7ea0facd01089ca01c6'
           'a1{ae}f7ea0facd0108b54241429c2')
DRONE_OLD = '31ffbb01000000668bb8{tab}'
SOUND_OLD = ('8b4df9c1f9188845f88d048d0000000001c8ba{r1}bb{r0}891485{t1}be{r2}891c85{t0}893485{t2}')


# per exe: No by a key, No by a click, the routine that closes the box, "answered", the answer, the mission's flag, the main
# loop's tasks, the flag of a game held, the clock's reset (nothing to make up) and its pause
PAUSE = [(0x245804, 0x24589E, 0x2461B0, 0x35979E, 0x35979F, 0x35972E, 0x446AEC, 0x35F3FC, 0x2DEAE0, 0x2DEB80),
         (0x24586F, 0x245909, 0x2461B0, 0x3597BA, 0x3597BD, 0x35974A, 0x446B9C, 0x35F4A4, 0x2DEC30, 0x2DECD0)]
PAUSE_OLD = ('e8{rel}b40130d28825{done}8815{answer}88e05e5a595bc3',      # by a key
             'e8{rel}b70130c9883d{done}880d{answer}88f85e5a595bc3')      # by a click
PAUSE_LEN = 28                   # each; the click's is followed by the handler's end: mov al, 1 / pop ... / ret

# per exe: the units' type byte, the points a second of the suits' types and of the vehicles' types, the mission's clock (ms)
CLOCK = [(0x3C3242, 0x395BDC, 0x39585D, 0x446AE8), (0x3C32F2, 0x395C8C, 0x39590D, 0x446B98)]
PLATES, HEALTH, FUEL = 0x289FFF, 0x28E95B, 0x28911E
PLATES_OLD = ('b9e803000089eb83c51c8b4424fec1f8106bc0258a80{kind}25ff0000006bc0468a80{suits}25ff0000000fafc731d2f7f18b530dc1fa10'
              '01c28b4311c1f81039c27d0289d083c3076689430839eb75b7')
HEALTH_OLD = ('8b5c24fec1fb108d04dd0000000001d8c1e00201d831db8a98{kind}8d04dd0000000029d8c1e00229d889cf8a0445{tanks}25ff000000'
              '0fafc6bbe803000031d2f7f38b5904c1fb1001c38b4108c1f81039c37d0289d866894706')
FUEL_OLD = '31c031d2668b4606668b542410c1e009f7ea0facd0108b14248b5a0788c183fb04750f31d288c289d0c1fa1f2bc2d1f888c1'

SOUND_OUT = 0xE3                 # from the site to the routine's end (mov esp, ebp ...), the slot to give back in al


def asm(src, at):
    return bytes(Ks(KS_ARCH_X86, KS_MODE_32).asm(src, at)[0])


def le(v):
    return v.to_bytes(4, 'little').hex()


def build(exe=0):
    _, sky, v, drone, tab, snd, rout, row = EXES[exe]
    sky_old = bytes.fromhex(SKY_OLD.format(aa=le(v + 0xC), b2=le(v + 0x14), ae=le(v + 0x10)))
    sky_new = asm('''
        mov ecx, eax
        mov eax, [{aa}]
        imul ecx
        shrd eax, edx, 16
        sub eax, [{v9e}]
        mov ebx, eax
        mov eax, [{b2}]
        imul ecx
        shrd eax, edx, 16
        sub eax, [{a6}]
        mov esi, eax
        mov eax, [{ae}]
        imul ecx
        shrd eax, edx, 16
        mov edx, [{a2}]
        sub edx, eax
    '''.format(aa=v + 0xC, v9e=v, b2=v + 0x14, a6=v + 8, ae=v + 0x10, a2=v + 4), sky)
    assert len(sky_old) == SKY_LEN and len(sky_new) <= SKY_LEN
    sky_new = sky_new.ljust(SKY_LEN, b'\x90')
    drone_old = bytes.fromhex(DRONE_OLD.format(tab=le(tab)))
    drone_new = asm('''
        test edx, edx
        jz 0x28F07F
        push 1
        pop ebx
        movzx edi, word ptr [eax + {tab}]
    '''.format(tab=tab), drone)
    assert len(drone_new) == len(drone_old)
    snd_old = bytes.fromhex(SOUND_OLD.format(r0=le(rout[0]), r1=le(rout[1]), r2=le(rout[2]), t0=le(row), t1=le(row + 4), t2=le(row + 8)))
    # al: the second sound's slot, [ebp-4]: the first one's (bytes, 0 to 15 or -1). One of the two at -1: straight to the
    # routine's end with the other one in al (x and -1 = x), nothing linked. edx, ebx and esi are free here: the code
    # that follows sets them again
    snd_new = asm('''
        mov [ebp - 8], al
        movsx ecx, byte ptr [ebp - 4]
        mov dl, al
        and al, cl
        or dl, cl
        js {out}
        lea eax, [ecx + ecx * 4]
        lea eax, [eax * 4 + {t0}]
        mov dword ptr [eax], {r0}
        mov dword ptr [eax + 4], {r1}
        mov dword ptr [eax + 8], {r2}
    '''.format(out=snd + SOUND_OUT, t0=row, r0=rout[0], r1=rout[1], r2=rout[2]), snd)
    assert len(snd_new) <= len(snd_old)
    snd_new += b'\x90' * (len(snd_old) - len(snd_new))
    return [(sky, sky_old, sky_new)], [(drone, drone_old, drone_new)], [(snd, snd_old, snd_new)], pause(exe), clock(exe)


def clock(exe):
    kind, suits, tanks, now = CLOCK[exe]
    # what a turn gives, in thousandths of a point, + 999 - the thousandths the clock stands past a whole point: / 1000 = the
    # whole points passed in this turn. (ebp: the suit, edi: the turn's ms; ecx: the vehicle, esi: the ms. The routines end
    # right after and restore all of them)
    passed = '''
        mul dword ptr [{now}]
        mov ebx, 1000
        div ebx
        lea eax, [{ms} + 999]
        sub eax, edx
        xor edx, edx
        div ebx
    '''
    plates = asm(('''
        movsx eax, word ptr [esp]
        imul eax, eax, 0x25
        movzx eax, byte ptr [eax + {kind}]
        imul eax, eax, 0x46
        movzx eax, byte ptr [eax + {suits}]
        imul edi, eax
    ''' + passed + '''
        push 4
        pop ecx
    plate:
        movsx edx, word ptr [ebp + 0xF]
        movsx ebx, word ptr [ebp + 0x13]
        add edx, eax
        cmp edx, ebx
        jle keep
        mov edx, ebx
    keep:
        mov [ebp + 0xF], dx
        add ebp, 7
        loop plate
    ''').format(kind=kind, suits=suits, now=now, ms='edi'), PLATES)
    health = asm(('''
        movsx eax, word ptr [esp]
        imul eax, eax, 0x25
        movzx eax, byte ptr [eax + {kind}]
        imul eax, eax, 0x36
        movzx eax, byte ptr [eax + {tanks}]
        imul esi, eax
    ''' + passed + '''
        movsx edx, word ptr [ecx + 6]
        movsx ebx, word ptr [ecx + 0xA]
        add edx, eax
        cmp edx, ebx
        jle keep
        mov edx, ebx
    keep:
        mov [ecx + 6], dx
        jmp {out}
    ''').format(kind=kind, tanks=tanks, now=now, ms='esi', out=HEALTH + len(bytes.fromhex(HEALTH_OLD.format(kind=le(0), tanks=le(0))))), HEALTH)
    # the jets burn [esi+6] points in 128 ms (esi: their record), half with the device that spares them ([esp] + 7 = 4): the
    # mission's points up to now less those up to the turn before, as whole ones, in cl like the game's own code
    fuel = asm('''
        mov edx, [esp]
        mov cl, 7
        cmp dword ptr [edx + 7], 4
        jne burn
        inc cl
    burn:
        movzx eax, word ptr [esi + 6]
        movzx edx, word ptr [esp + 0x10]
        imul edx, eax
        imul eax, dword ptr [{now}]
        neg edx
        add edx, eax
        shr eax, cl
        shr edx, cl
        sub eax, edx
        mov cl, al
    '''.format(now=now), FUEL)
    out = []
    for at, old, new in ((PLATES, PLATES_OLD, plates), (HEALTH, HEALTH_OLD, health), (FUEL, FUEL_OLD, fuel)):
        old = bytes.fromhex(old.format(kind=le(kind), suits=le(suits), tanks=le(tanks)))
        assert len(new) <= len(old), (hex(at), len(new), len(old))
        out.append((at, old, new.ljust(len(old), b'\x90')))
    return out


def pause(exe):
    key, click, close, done, answer, mission, tasks, held, reset, stop = PAUSE[exe]
    old = [bytes.fromhex(t.format(rel=le((close - at - 5) & 0xFFFFFFFF), done=le(done), answer=le(answer)))
           for t, at in zip(PAUSE_OLD, (key, click))]
    # (the answer itself is 0 since the box came. al: the mission's flag, 1; ah: 2 while its physics runs)
    new = [asm(f'''
        call {close}
        mov byte ptr [{done}], 1
        mov al, byte ptr [{mission}]
        mov ah, byte ptr [{tasks + 1}]
        jmp {click + 5}
    ''', key), asm(f'''
        jmp {key}
        and ah, 2
        cmp al, ah
        jbe {click + PAUSE_LEN}
        mov byte ptr [{held}], al
        call {reset}
        call {stop}
        nop
    ''', click)]
    assert [len(b) for b in old + new] == [PAUSE_LEN] * 4, [len(b) for b in old + new]
    return [(key, old[0], new[0]), (click, old[1], new[1])]


def test():
    """the stereo sounds' piece as the routine reaches it: with two slots, the same registers and memory as the game's own
    code; with one or none, nothing written but its own copy of the second slot, and al = the slot that did start or -1"""
    from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_MEM_WRITE
    from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EBX, UC_X86_REG_ECX, UC_X86_REG_EDI, UC_X86_REG_EBP, \
        UC_X86_REG_ESP, UC_X86_REG_EIP
    FRAME, bad, runs = 0x9000, 0, 0
    for exe in range(len(EXES)):
        (site, old, new), = build(exe)[2]
        row = EXES[exe][7]
        for first in range(-1, 16):
            for second in range(-1, 16):
                seen = []
                for code in (old, new):
                    u = Uc(UC_ARCH_X86, UC_MODE_32)
                    u.mem_map(0, 0x500000)
                    u.mem_write(site, code)
                    u.mem_write(FRAME - 0x18, bytes([0xA5]) * 0x18)
                    u.mem_write(FRAME - 4, bytes([first & 0xFF]))
                    wrote = set()
                    u.hook_add(UC_HOOK_MEM_WRITE, lambda uc, kind, at, size, value, w: w.update(range(at, at + size)), wrote)
                    for r, v in ((UC_X86_REG_EBP, FRAME), (UC_X86_REG_ESP, FRAME - 0x18), (UC_X86_REG_EDI, 0x55),
                                 (UC_X86_REG_EAX, 0x11223300 | second & 0xFF), (UC_X86_REG_EBX, 0x55), (UC_X86_REG_ECX, 2)):
                        u.reg_write(r, v)
                    stop = [site + len(code), site + SOUND_OUT]
                    n = 0
                    while u.reg_read(UC_X86_REG_EIP) not in stop and n < 40:
                        u.emu_start(u.reg_read(UC_X86_REG_EIP) or site, 0, count=1)
                        n += 1
                    seen.append((u.reg_read(UC_X86_REG_EIP), u.reg_read(UC_X86_REG_EAX) & 0xFF, u.reg_read(UC_X86_REG_ECX),
                                 u.reg_read(UC_X86_REG_EDI), u.reg_read(UC_X86_REG_ESP), {a: u.mem_read(a, 1)[0] for a in wrote}))
                (o_ip, _, o_ecx, o_edi, o_esp, o_mem), (ip, al, ecx, edi, esp, mem) = seen
                if first >= 0 and second >= 0:
                    good = (ip, ecx, edi, esp, mem) == (site + len(new), o_ecx, o_edi, o_esp, o_mem) and o_ip == ip and ecx == first \
                        and all(row <= a < row + 20 * 16 or a == FRAME - 8 for a in mem)
                else:
                    good = (ip, al, esp) == (site + SOUND_OUT, (second if first < 0 else first) & 0xFF, FRAME - 0x18) \
                        and set(mem) <= {FRAME - 8}
                runs += 1
                if not good:
                    bad += 1
                    print('%s first %d second %d: WRONG %s' % (EXES[exe][0], first, second, seen))
    print('stereo sounds: %d runs, %d wrong' % (runs, bad))
    return bad == 0


def test_pause():
    """the two places that answer No, from every state a question can find: the box closed once, "answered" set, al = 1 and
    the stack as with the game's own code; the clock stopped again, with nothing to make up, and the game held only in a
    mission whose physics is off"""
    from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
    from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EBX, UC_X86_REG_ECX, UC_X86_REG_EDX, UC_X86_REG_ESI, \
        UC_X86_REG_ESP, UC_X86_REG_EIP
    SP, bad, runs = 0x9000, 0, 0
    keep = (UC_X86_REG_EBX, UC_X86_REG_ECX, UC_X86_REG_EDX, UC_X86_REG_ESI)
    for exe in range(len(EXES)):
        key, click, close, done, answer, mission, tasks, held, reset, stop = PAUSE[exe]
        for site in (key, click):
            for inside in (0, 1):
                for mask in (0x70FAF, 0x701A3, 0x70DAF, 0x180, 0x380, 0, 0x7FFFFF):
                    seen = []
                    for new in (0, 1):
                        u = Uc(UC_ARCH_X86, UC_MODE_32)
                        u.mem_map(0, 0x500000)
                        for at, *code in pause(exe):
                            u.mem_write(at, code[new])
                        u.mem_write(click + PAUSE_LEN, bytes.fromhex('b0015e5a595bc3'))
                        for at in (close, reset, stop):
                            u.mem_write(at, b'\xc3')
                        u.mem_write(mission, bytes([inside]))
                        u.mem_write(tasks, mask.to_bytes(4, 'little'))
                        u.mem_write(SP, b''.join(v.to_bytes(4, 'little') for v in (4, 3, 2, 1, 0x1234)))   # esi edx ecx ebx, back
                        u.reg_write(UC_X86_REG_ESP, SP)
                        calls = []
                        u.hook_add(UC_HOOK_CODE, lambda uc, at, size, c: c.append(at) if at in (close, reset, stop) else None, calls)
                        u.emu_start(site, 0x1234, count=60)
                        r = u.reg_read
                        seen.append((r(UC_X86_REG_EIP), r(UC_X86_REG_ESP), r(UC_X86_REG_EAX) & 0xFF, [r(k) for k in keep],
                                     u.mem_read(done, 1)[0], u.mem_read(answer, 1)[0], u.mem_read(held, 1)[0], calls))
                    again = inside == 1 and not mask & 0x200
                    good = seen[0] == (0x1234, SP + 20, 1, [1, 2, 3, 4], 1, 0, 0, [close]) and \
                        seen[1] == seen[0][:6] + ((1, [close, reset, stop]) if again else (0, [close]))
                    runs += 1
                    if not good:
                        bad += 1
                        print('%s 0x%X mission %d tasks 0x%X: WRONG %s' % (EXES[exe][0], site, inside, mask, seen))
    print('pause: %d runs, %d wrong' % (runs, bad))
    return bad == 0


def test_clock():
    """a suit, a vehicle and a pair of jets during 20 s cut in turns of 1 to 120 ms, even and uneven ones, early and late in a
    mission: the game's own code gives whole points a turn and loses the rest, ours gives the table's points a second to
    within one point at every pace, never above the most, and writes nothing else"""
    import random
    from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_MEM_WRITE
    from unicorn.x86_const import UC_X86_REG_EBP, UC_X86_REG_ECX, UC_X86_REG_EDI, UC_X86_REG_EIP, UC_X86_REG_ESI, UC_X86_REG_ESP
    SP, REC, bad, runs, dice = 0x9000, 0x20000, 0, 0, random.Random(7)
    paces = [[ms] for ms in (1, 3, 4, 7, 8, 9, 12, 16, 17, 20, 25, 33, 40, 66, 120)] + [[8, 8, 8, 12], [4, 8, 16, 31], [14, 15, 16, 17, 18]]

    def ran(exe, new, at, regs, turns, start, setup, look):
        nonlocal bad
        u = Uc(UC_ARCH_X86, UC_MODE_32); u.mem_map(0, 0x500000); wrote = set()
        for a, *code in clock(exe): u.mem_write(a, code[new])
        setup(u); u.hook_add(UC_HOOK_MEM_WRITE, lambda uc, kind, a, size, value, w: w.update(range(a, a + size)), wrote)
        end = at + len(next(c for a, *c in clock(exe) if a == at)[new]); now, got = start, []
        for ms in turns:
            now += ms; u.mem_write(CLOCK[exe][3], (now & 0xFFFFFFFF).to_bytes(4, 'little'))
            for r, v in regs(ms): u.reg_write(r, v)
            u.reg_write(UC_X86_REG_ESP, SP); u.mem_write(SP + 0x10, ms.to_bytes(4, 'little')); u.emu_start(at, end, count=200)
            assert u.reg_read(UC_X86_REG_EIP) == end and u.reg_read(UC_X86_REG_ESP) == SP, hex(at)
            got.append(look(u))
        return got, wrote

    for exe in range(len(EXES)):
        kind, suits, tanks, _ = CLOCK[exe]
        for pace in paces:
            turns, rate, start = [], dice.choice((3, 7, 8, 10, 20, 25, 30, 35, 40, 45, 50, 55, 255)), dice.choice((0, 7777, 654321, 9999999, 0xFFFFF000))
            while sum(turns) < 20000: turns.append(dice.choice(pace))
            secs, unit, sort, half = sum(turns) / 1000, dice.randrange(1, 500), dice.randrange(17), dice.randrange(2)
            word = lambda u, a: int.from_bytes(u.mem_read(a, 2), 'little', signed=True)
            most = dice.sample((30000, 20000, 100, 0), 4)   # some are full before the end, or cannot hold anything

            def suit(u):
                u.mem_write(SP, unit.to_bytes(2, 'little')); u.mem_write(kind + 0x25 * unit, bytes([sort])); u.mem_write(suits + 0x46 * sort, bytes([rate]))
                for i, m in enumerate(most): u.mem_write(REC + 0xF + 7 * i, b'\0\0\x11\x22' + m.to_bytes(2, 'little') + b'\x33')

            def tank(u):
                u.mem_write(SP, unit.to_bytes(2, 'little')); u.mem_write(kind + 0x25 * unit, bytes([sort])); u.mem_write(tanks + 0x36 * sort, bytes([rate]))
                u.mem_write(REC + 6, b'\0\0\x11\x22' + most[0].to_bytes(2, 'little'))

            def jets(u):
                u.mem_write(SP, (REC + 0x100).to_bytes(4, 'little')); u.mem_write(REC + 0x107, (4 if half else 1).to_bytes(4, 'little'))
                u.mem_write(REC + 6, (rate // 2).to_bytes(2, 'little'))
            for new in (0, 1):
                # (at the wrap of the clock's 32 bits, 49 days, a turn may give one whole point too many or too few: allowed 2 there)
                slack = 2 if start == 0xFFFFF000 else 1
                got, wrote = ran(exe, new, PLATES, lambda ms: ((UC_X86_REG_EBP, REC), (UC_X86_REG_EDI, ms)), turns, start, suit,
                                 lambda u: [word(u, REC + 0xF + 7 * i) for i in range(4)])
                want = rate * secs if new else sum(rate * ms // 1000 for ms in turns)
                good = all(abs(g - min(want, m)) <= (slack if new else 0) for g, m in zip(got[-1], most)) and \
                    wrote <= {REC + 0xF + 7 * i + k for i in range(4) for k in (0, 1)} | (set(range(SP - 4, SP)) if new else set())
                got, wrote = ran(exe, new, HEALTH, lambda ms: ((UC_X86_REG_ECX, REC), (UC_X86_REG_ESI, ms)), turns, start, tank, lambda u: word(u, REC + 6))
                good = good and abs(got[-1] - min(want, most[0])) <= (slack if new else 0) and wrote <= {REC + 6, REC + 7}
                got, wrote = ran(exe, new, FUEL, lambda ms: ((UC_X86_REG_ESI, REC), (UC_X86_REG_ECX, 0x12345678)), turns, start, jets, lambda u: u.reg_read(UC_X86_REG_ECX) & 0xFF)
                burn = rate // 2
                want = burn * secs * 1000 / 128 / (1 + half) if new else sum((burn * ms // 128 & 0xFF) >> half for ms in turns)
                good = good and (abs(sum(got) - want) <= 1 if new else sum(got) == want) and not wrote
                runs += 1
                if not good: bad += 1; print('%s turns of %s ms, %d points a second, from %d, %s: WRONG' % (EXES[exe][0], pace, rate, start, 'ours' if new else "the game's"))
    print('by the clock: %d runs, %d wrong' % (runs, bad))
    return bad == 0


def cs():
    out = ['// Generated by tools/native_fixes.py (python native_fixes.py cs > ../src/TNPlusNative.cs): do not edit.',
           '// Clouds that jump while walking, null energy record in the drone damage test, stereo sounds without a free slot, the pause',
           '// lost after a question answered No, what comes back and what burns by the clock: in place, English then French exe (see',
           '// native_fixes.py).', 'static class NativeFixes', '{']
    for k, name in enumerate(('Sky', 'Drone', 'Sound', 'Pause', 'Clock')):
        ps = [build(e)[k] for e in range(len(EXES))]
        row = lambda typ, f: ', '.join('new %s[] { %s }' % (typ, ', '.join(f(x) for x in p)) for p in ps)
        out += ['    public static readonly uint[][] %sAt = { %s };' % (name, row('uint', lambda x: '0x%X' % x[0])),
                '    public static readonly string[][] %sOld = { %s };' % (name, row('string', lambda x: '"%s"' % x[1].hex().upper())),
                '    public static readonly string[][] %sNew = { %s };' % (name, row('string', lambda x: '"%s"' % x[2].hex().upper()))]
    return '\n'.join(out + ['}', ''])


if __name__ == '__main__':
    if len(sys.argv) > 1 and sys.argv[1] == 'test':
        sys.exit(0 if test() & test_pause() & test_clock() else 1)
    if len(sys.argv) > 1 and sys.argv[1] == 'cs':
        sys.stdout.write(cs())
    else:
        for e in range(len(EXES)):
            for part in build(e):
                for at, old, new in part:
                    print('%s 0x%X  %s -> %s' % (EXES[e][0], at, old.hex(), new.hex()))
