# ============================================================
#  free_rooms.py - can this place of the game's program ever run?
#
#  python free_rooms.py EN_EXE FR_EXE              every piece of code of src/*.cs (tables At / New): free, or not
#  python free_rooms.py EN_EXE FR_EXE list 400     the stretches of 400 bytes and more that nothing reaches
#
#  EN_EXE, FR_EXE: the games' own __FF.EXE, unchanged (TN+ keeps one beside the game: __FF.EXE.tnplus-original).
#
#  Code of ours goes in routines of the game that nothing calls. To know that nothing does, the program is followed from
#  its entry point and from every address its relocations name (tables of routines, callbacks), through every call and every
#  jump, short ones too. A picture of the memory is not enough: it says nothing of the relocations, and a search that began
#  one page too late missed the game's own main(), which calls two of the places the smoke had taken: the game stopped at
#  its start, one time in two (26/12/2026). Only a jump whose address is computed can escape this, so take whole routines.
# ============================================================
import glob, os, re, struct, sys
from capstone import Cs, CS_ARCH_X86, CS_MODE_32

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = (0x244000, 0, 0x355000)                     # where DOS/4GW loads the three objects, in both games
# routines of the game that ours replaces on purpose: the particles' lines (nothing asks for lines) and what only they call
OURS = {'SmokeCloud': ((0x2A538C, 0x2A56A7), (0x2A5BF4, 0x2A5C8A))}
FRENCH_FIRST = 'StripsFast', 'WalksFast'          # their tables: French, then English (the others: English, then French)
END = ('ret', 'retf', 'iretd', 'jmp', 'hlt', 'ljmp')


def program(path):
    """(the code object, the entry point, [(where, target)] of the relocations)"""
    d = open(path, 'rb').read(); le = d.find(b'LE\0\0'); assert le > 0, path + ': not the game\'s program'
    u = lambda o: struct.unpack_from('<I', d, le + o)[0]
    n, size, last, nobj, objs, pages = u(0x14), u(0x28), u(0x2C), u(0x44), le + u(0x40), le + u(0x48)
    fpages, frecs, mz = le + u(0x68), le + u(0x6C), -1
    while True:                                    # the pages count from the program's own MZ, after the extender's
        mz = d.find(b'MZ', mz + 1); assert 0 <= mz < le
        if struct.unpack_from('<I', d, mz + 0x3C)[0] == le - mz: break
    code, rel = None, []
    for o in range(nobj):
        vsize, _, flags, first, count, _ = struct.unpack_from('<6I', d, objs + 24 * o); b = bytearray()
        for p in range(first - 1, first - 1 + count):
            e = d[pages + 4 * p:pages + 4 * p + 3]; k = mz + u(0x80) + ((e[0] << 16 | e[1] << 8 | e[2]) - 1) * size
            b += d[k:k + (last if p == n - 1 else size)].ljust(size, b'\0')
            k, end = (frecs + x for x in struct.unpack_from('<2I', d, fpages + 4 * p)); at = BASE[o] + (p - first + 1) * size
            while k < end:
                kind, fl = d[k], d[k + 1]; k += 2; many = kind & 0x20; assert not fl & 7
                if many: c = d[k]; k += 1
                else: where = [struct.unpack_from('<h', d, k)[0]]; k += 2
                to = struct.unpack_from('<H', d, k)[0] if fl & 0x40 else d[k]; k += 2 if fl & 0x40 else 1; off = 0
                if kind & 15 != 2: off = struct.unpack_from('<I' if fl & 0x10 else '<H', d, k)[0]; k += 4 if fl & 0x10 else 2
                if many: where = struct.unpack_from('<%dh' % c, d, k); k += 2 * c
                if kind & 15 in (5, 6, 7, 8): rel += [(at + w, BASE[to - 1] + off) for w in where]
        if flags & 4 and o == 0: code = bytes(b[:vsize].ljust(vsize, b'\0'))
    return code, BASE[u(0x18) - 1] + u(0x1C), rel


def reached(path, skip=()):
    """a map of the code: not 0 = can run. skip: places [(from, to)] whose own relocations do not count"""
    code, entry, rel = program(path); lo, hi = BASE[0], BASE[0] + len(code); seen = bytearray(len(code)); md = Cs(CS_ARCH_X86, CS_MODE_32)
    todo = [entry] + [t for w, t in rel if lo <= t < hi and not any(a <= w < b for a, b in skip)]
    while todo:
        a = todo.pop()
        while lo <= a < hi and seen[a - lo] != 1:
            i = next(md.disasm(code[a - lo:a - lo + 16], a, 1), None)
            if i is None: break
            seen[a - lo] = 1
            for k in range(a - lo + 1, min(len(code), a - lo + i.size)): seen[k] = seen[k] or 2
            if (i.mnemonic == 'call' or i.mnemonic[0] == 'j' or i.mnemonic.startswith('loop')) and i.op_str.startswith('0x'): todo.append(int(i.op_str, 16))
            if i.mnemonic in END: break
            a += i.size
    return seen


def tables():
    """[(class, 0 = English 1 = French, address, length)] of the pieces of code in src/*.cs"""
    out = []; row = r'new ?(?:string|uint)?\[\] *\{([^}]*)\}'
    for f in sorted(glob.glob(os.path.join(HERE, '..', 'src', '*.cs'))):
        t = open(f, encoding='utf-8-sig').read()
        for m in re.finditer(r'static class (\w+)(.*?)(?=\n(?:static |sealed |public |internal )?(?:static |sealed )?class |\Z)', t, re.S):
            a, n = (re.search(r'\[\]\[\] %s = \{(.*?)\};\s' % k, m[2], re.S) for k in ('At', 'New'))
            if not a or not n: continue
            a, n = re.findall(row, a[1]), re.findall(row, n[1])
            if len(a) == 2 and len(n) == 4: a = [a[0], a[0], a[1], a[1]]      # (each game in two sizes: the rain)
            elif len(a) != 2 or len(n) != 2: continue      # (not English and French: a table of another kind)
            if m[1] in FRENCH_FIRST: a, n = a[::-1], n[::-1]
            n = [re.sub(r'"\s*\+\s*"', '', y) for y in n]       # (a long piece is cut in several strings)
            for l, (x, y) in enumerate(zip(a, n)):
                out += [(m[1], l * 2 // len(n), int(p, 16), len(q) // 2) for p, q in zip(re.findall(r'0x[0-9A-Fa-f]+', x), re.findall(r'"([0-9A-Fa-f]*)"', y))]
    return out


if __name__ == '__main__':
    exes, wrong = sys.argv[1:3], 0
    if sys.argv[3:4] == ['list']:
        for p in exes:
            s = reached(p); print(os.path.basename(p), ' '.join('%X+%d' % (BASE[0] + m.start(), len(m[0])) for m in re.finditer(rb'\0{%d,}' % int(sys.argv[4]), bytes(s))))
        sys.exit()
    T = tables(); maps = [reached(p, [(a, a + n) for c, l, a, n in T if l == k and c in OURS]) for k, p in enumerate(exes)]
    for c, l, a, n in T:
        if not BASE[0] <= a < BASE[0] + len(maps[l]): continue
        run = sum(1 for x in maps[l][a - BASE[0]:a - BASE[0] + n] if x); d = -16 if l else 0
        mine = any(x + d <= a and a + n <= y + d for x, y in OURS.get(c, ()))
        if run and c in OURS and not mine: wrong += 1
        print('%-16s %s %X %5d  %s' % (c, 'EN FR'.split()[l], a, n, 'free' if not run else 'takes the place of a routine, on purpose' if mine else 'RUNS (%d bytes)' % run))
    sys.exit(1 if wrong else 0)
