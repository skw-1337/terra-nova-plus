# Two original bugs fixed in place (same length, no cave), after TNova Native (Callemann, MIT):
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
# French exe: the same code (sky 0x10 earlier, its variables 0xB0 further; drone readiness at the same address, its
# table 0xB0 further), found by code signature against the English one.
#   python native_fixes.py         prints the pieces
#   python native_fixes.py test    runs the stereo sounds' piece in unicorn, every answer of the two slots, both exes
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
    return [(sky, sky_old, sky_new)], [(drone, drone_old, drone_new)], [(snd, snd_old, snd_new)]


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


def cs():
    out = ['// Generated by tools/native_fixes.py (python native_fixes.py cs > ../src/TNPlusNative.cs): do not edit.',
           '// Clouds that jump while walking, null energy record in the drone damage test, stereo sounds without a free slot: in place, English then French',
           '// exe (see native_fixes.py).', 'static class NativeFixes', '{']
    for k, name in enumerate(('Sky', 'Drone', 'Sound')):
        ps = [build(e)[k] for e in range(len(EXES))]
        row = lambda typ, f: ', '.join('new %s[] { %s }' % (typ, ', '.join(f(x) for x in p)) for p in ps)
        out += ['    public static readonly uint[][] %sAt = { %s };' % (name, row('uint', lambda x: '0x%X' % x[0])),
                '    public static readonly string[][] %sOld = { %s };' % (name, row('string', lambda x: '"%s"' % x[1].hex().upper())),
                '    public static readonly string[][] %sNew = { %s };' % (name, row('string', lambda x: '"%s"' % x[2].hex().upper()))]
    return '\n'.join(out + ['}', ''])


if __name__ == '__main__':
    if len(sys.argv) > 1 and sys.argv[1] == 'test':
        sys.exit(0 if test() else 1)
    if len(sys.argv) > 1 and sys.argv[1] == 'cs':
        sys.stdout.write(cs())
    else:
        for e in range(len(EXES)):
            for part in build(e):
                for at, old, new in part:
                    print('%s 0x%X  %s -> %s' % (EXES[e][0], at, old.hex(), new.hex()))
