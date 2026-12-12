# The French exe's row of the coop build's pieces (src/TNPlusCoop.cs, class CoopFix). The English row is made by
# TerraNovaCoop/coop_cave.py; this takes its bytes and moves every game address in them to the French exe's, from
# the table below (each one checked on both executables: code by its bytes around it, data by the game's own code
# that uses it; the French data are not all +0xB0 from the English, see the notes). The cave stays where it is
# (0x46B040, TN+'s own zone: the same address in both exes) and only its 4-byte operands change; its calls into the
# game and the hooks' calls into the cave are encoded again for their French places. TN+'s TryPieces then tries the
# English row, then the French one, by the bytes it finds at each site.
#   python tools/coop_fr_row.py          checks, prints the French row
#   python tools/coop_fr_row.py --write  checks, writes both rows into src/TNPlusCoop.cs (the English row as it was)
# Needs capstone (pip install capstone).
import os, re, struct, sys
import capstone

ZONE = (0x465024, 0x46D024)          # TN+'s zone (HD data, keys, the coop cave 0x46B040 and data page 0x46C000)
CAVE = 0x46B040

# English -> French: the hook sites, then every game address the cave's code holds
FR = {
    # hook sites (TNPlusCoop.cs At)
    0x2D390B: 0x2D399B,   # control pass call (call APPLY)
    0x249EFC: 0x249EFC,   # AI loop call (call AI)
    0x29055D: 0x29055D,   # shot sound (mov bx, [player entity word])
    0x28F7CA: 0x28F7CA,   # "... depleted" voice call (call VOICE)
    # routines the cave calls
    0x24DF10: 0x24DF10,   # AI: a soldier's update
    0x28A878: 0x28A878,   # FIRE
    0x2CEC20: 0x2CECB0,   # VOICE: the suit's voice
    0x2D64E8: 0x2D6578,   # HIT: the game's damage queue
    0x2D7960: 0x2D79F0,   # APPLY: the player control pass
    0x2EC820: 0x2ECA00,   # DRAIN: a key's messages
    0x2F0CA5: 0x2F0E95,   # JUMP (three identical wrappers there: this one by its table 0x44B9E4 and callee 0x313B30)
    # data
    0x35ED3C: 0x35ED5C,   # TIM, 0x10 bytes (+0x20: this part of the French data is not +0xB0)
    0x3832F1: 0x3833A1,   # BRAINS + 1
    0x3C3240: 0x3C32F0,   # the entity table (master)
    0x3C3241: 0x3C32F1,
    0x3C3243: 0x3C32F3,
    0x3C3261: 0x3C3311,   # entity + 0x21: its brain
    0x3C3262: 0x3C3312,   # entity + 0x22: its body
    0x44134E: 0x4413FE,   # IDV (the player entity is its high word)
    0x441350: 0x441400,   # the player entity word
    0x441352: 0x441402,   # the driven suit's word
    0x4465F0: 0x4466A0,   # SUM, 0x28 bytes
    0x446690: 0x446740,   # SLOTS, 0x78 bytes
}

# the French game's bytes at each site before TN+ (its RAM at the main menu, and __FF.EXE), for the check
FR_OLD = {0x2D399B: 'E850400000', 0x249EFC: 'E80F400000', 0x29055D: '668B1D00144400', 0x28F7CA: 'E8E1F40300'}

HERE = os.path.dirname(os.path.abspath(__file__))
CS = os.path.join(HERE, '..', 'src', 'TNPlusCoop.cs')
md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_32)
md.detail = True


def fr(v):
    if ZONE[0] <= v < ZONE[1]:
        return v
    if v not in FR:
        raise SystemExit('no French address for %#x' % v)
    return FR[v]


def rows(text):
    """the rows of At, Old, New in TNPlusCoop.cs: [[...], ...] each"""
    out = []
    for name in ('At', 'Old', 'New'):
        m = re.search(r'public static readonly \w+\[\]\[\] %s = \{(.*?)\};\n' % name, text, re.S)
        rs = re.findall(r'new \w+\[\] \{([^}]*)\}', m.group(1))
        if name == 'At':
            out.append([[int(x, 16) for x in re.findall(r'0x[0-9A-Fa-f]+', r)] for r in rs])
        else:
            out.append([re.findall(r'"([0-9A-Fa-f]*)"', r) for r in rs])
    return out


def move(at, hexs, site):
    """the bytes hexs (at the English address at) for the French address site"""
    b = bytearray(bytes.fromhex(hexs))
    n = 0
    for ins in md.disasm(bytes(b), at):
        off = ins.address - at
        if ins.bytes[0] in (0xE8, 0xE9) and ins.size == 5:
            t = (ins.address + 5 + struct.unpack_from('<i', bytes(ins.bytes), 1)[0]) & 0xFFFFFFFF
            b[off + 1:off + 5] = struct.pack('<i', fr(t) - (site + off + 5))
            n += fr(t) != t or site != at
            continue
        if ins.group(capstone.CS_GRP_JUMP) and ins.size >= 5:          # a rel32 jump: it must stay in the cave
            t = int(ins.op_str, 16)
            if not ZONE[0] <= t < ZONE[1] or site != at:
                raise SystemExit('a far jump at %#x to %#x: not handled' % (ins.address, t))
            continue
        for k, size in ((ins.disp_offset, ins.disp_size), (ins.imm_offset, ins.imm_size)):
            if size == 4 and k:
                v = struct.unpack_from('<I', bytes(ins.bytes), k)[0]
                if 0x200000 <= v < ZONE[1]:
                    b[off + k:off + k + 4] = struct.pack('<I', fr(v))
                    n += fr(v) != v
    if sum(ins.size for ins in md.disasm(bytes(b), site)) != len(b):
        raise SystemExit('%#x: the bytes do not disassemble whole' % at)
    return bytes(b).hex().upper(), n


def french_row(at, old, new):
    fat, fold, fnew, moved = [], [], [], 0
    for a, o, n in zip(at, old, new):
        site = fr(a)
        nb, k = move(a, n, site)
        ob = o if a == CAVE else move(a, o, site)[0]
        if a != CAVE and ob != FR_OLD[site]:
            raise SystemExit('%#x: the French old bytes %s are not the game\'s %s' % (site, ob, FR_OLD[site]))
        fat.append(site); fold.append(ob); fnew.append(nb); moved += k
    return fat, fold, fnew, moved


def main():
    text = open(CS, encoding='utf-8').read()
    at, old, new = rows(text)
    en = (at[0], old[0], new[0])
    fat, fold, fnew, moved = french_row(*en)
    # the same instructions, only their addresses differ
    for a, s, e, f in zip(en[0], fat, en[2], fnew):
        x = list(md.disasm(bytes.fromhex(e), a)); y = list(md.disasm(bytes.fromhex(f), s))
        assert [i.mnemonic for i in x] == [i.mnemonic for i in y] and [i.size for i in x] == [i.size for i in y]
    print('French row: %d operands moved; sites %s' % (moved, ', '.join('%#x' % s for s in fat)))
    if '--write' not in sys.argv:
        print('At  = %s' % ['%#x' % s for s in fat]); print('Old = %s' % fold); print('New = %s' % fnew)
        return
    def arr(name, typ, rs, fmt):
        return 'public static readonly %s[][] %s = { %s };' % (typ, name, ', '.join(
            'new %s[] { %s }' % (typ, ', '.join(fmt(v) for v in r)) for r in rs))
    rep = {'At': arr('At', 'uint', [en[0], fat], lambda v: '0x%X' % v),
           'Old': arr('Old', 'string', [en[1], fold], lambda v: '"%s"' % v),
           'New': arr('New', 'string', [en[2], fnew], lambda v: '"%s"' % v)}
    for name, line in rep.items():
        text, k = re.subn(r'public static readonly \w+\[\]\[\] %s = \{.*?\};' % name, lambda m: line, text, count=1, flags=re.S)
        assert k == 1
    open(CS, 'w', encoding='utf-8', newline='\r\n').write(text)
    a2 = rows(text)
    assert a2[0][0] == en[0] and a2[1][0] == en[1] and a2[2][0] == en[2], 'the English row changed'
    print('written: %s (English row unchanged, French row added)' % CS)


if __name__ == '__main__':
    main()
