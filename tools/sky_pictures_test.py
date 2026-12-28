# python sky_pictures_test.py      checks sky_pictures_fix.py in Unicorn, both games, without a game: the sines and the turn by
# the 3D view's matrix are played here from their definitions. In each display, at each zoom, turned from -45 to 45 degrees and
# tilted: the picture's middle within a point of where the 3D view draws a far point in that direction, its size the angle it
# has in the game's 320x400 view times 1 / cos of the angle off the middle, round on the screen; nothing drawn behind the eye.
import math
import struct
import sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as EAX, UC_X86_REG_EBX as EBX, UC_X86_REG_ECX as ECX, UC_X86_REG_EDX as EDX, UC_X86_REG_ESI as ESI,
                               UC_X86_REG_EDI as EDI, UC_X86_REG_EBP as EBP, UC_X86_REG_ESP as ESP, UC_X86_REG_EIP as EIP)
import sky_pictures_fix as sp

F = 65536
# half the 3D window's width and height, its scales at the normal field of view (read in the game), the shape of a point (wide / tall)
MODES = {'320x400': (149, 99.5, .4007, 5 / 3), '640x400': (298, 99.5, .4007, 5 / 6), '848x480': (424, 99.5, .2794, .8386), '1280x720': (640, 149, .2794, 5 / 6)}
MSZ = .3642
W, H = 51, 41                                 # the moon's and the Earth's picture


def s32(v):
    return (int(v) + 2**31) % 2**32 - 2**31


class Run:
    def __init__(self, exe):
        self.e = e = sp.EXES[exe]
        self.uc = u = Uc(UC_ARCH_X86, UC_MODE_32)
        u.mem_map(0, 0x500000)
        at, new = sp.build(exe)
        self.at, self.end, self.out = at, e['base'] + sp.END, e['base'] + sp.SKIP
        u.mem_write(at, new)
        for n in ('sin', 'cos', 'rotate'):
            u.mem_write(e[n], b'\xc3')
            u.hook_add(UC_HOOK_CODE, self.stub, n, e[n], e[n])

    def stub(self, u, a, n, what):
        r = lambda x: s32(u.reg_read(x))
        if what == 'rotate':
            v = r(ESI), r(EDI), r(EBP)
            o = [s32(sum(v[i] * self.M[i][j] for i in range(3)) >> 16) for j in range(3)]
            for reg, x in ((ECX, o[0]), (ESI, o[1]), (EAX, o[2]), (EBX, 0x1234), (EDX, 0x4321)):       # (it keeps edi and ebp only)
                u.reg_write(reg, x & 0xffffffff)
        else:
            u.reg_write(EAX, s32(round(getattr(math, what)((r(EAX) & 0xffff) * math.tau / F) * F)) & 0xffffffff)

    def go(self, mode, heading, pitch, zoom, az, el, low, eye):
        """(x, y, width, height) or None; and where a far point is"""
        e, u = self.e, self.uc
        sw, sh, mx, _ = MODES[mode]
        ms = [mx, 1.0, MSZ / zoom]
        h, p = heading * math.tau / F, pitch * math.tau / F                     # (the pitch: down; the 3D's y: down in the world, up in the view)
        ax = (math.cos(h), 0, -math.sin(h)), (math.sin(h) * math.sin(p), -math.cos(p), math.cos(h) * math.sin(p)), (math.sin(h) * math.cos(p), math.sin(p), math.cos(h) * math.cos(p))
        self.M = [[round(ax[j][i] * ms[j] * F) for j in range(3)] for i in range(3)]
        w32 = lambda a, v: u.mem_write(a, struct.pack('<i', s32(v)))
        for n, v in (('scrw', sw), ('biasx', sw), ('scrh', sh), ('biasy', sh), ('msx', ms[0]), ('msy', ms[1]), ('eye', eye)):
            w32(e[n], round(v * F))
        u.mem_write(e['heading'], struct.pack('<HH', heading & 0xffff, 0x7777))
        u.mem_write(e['pitch'], struct.pack('<HH', pitch & 0xffff, 0x7777))
        sp0 = 0x4F0000
        for r, v in ((EAX, 0xABCDEF), (EDX, (az - heading) & 0xffff), (EBX, (-el - pitch) & 0xffff), (ECX, 0x99990000 | low), (ESP, sp0)):
            u.reg_write(r, v)
        seen = []
        k = [u.hook_add(UC_HOOK_CODE, lambda uc, a, n, x: (seen.append(a), uc.emu_stop()), None, a, a) for a in (self.end, self.out)]
        u.emu_start(self.at, self.end, count=2000)
        for x in k:
            u.hook_del(x)
        a = az * math.tau / F
        t = (-math.tan(el * math.tau / F) + (low and (eye + 64) / 384)) / sp.K
        v = math.sin(a), t, math.cos(a)
        z = sum(v[i] * ax[2][i] for i in range(3))
        fx, fy = sw * ms[0] / ms[2], sh / ms[2]
        x, y = sum(v[i] * ax[0][i] for i in range(3)), sum(v[i] * ax[1][i] for i in range(3))
        want = (sw + fx * x / z, sh - fy * y / z, fx, fy, math.sqrt(1 + t * t) / z) if z > 0 else None
        if (seen or [u.reg_read(EIP)])[0] == self.out:
            return None, want
        assert u.reg_read(ESI) == 0xABCDEF and u.reg_read(ESP) == sp0, 'the picture and the stack kept'
        r = lambda x: s32(u.reg_read(x))
        return (r(EDI), r(EBX), W * r(EBP) / F, H * r(ECX) / F), want


def main():
    n = 0
    worst = [0, 0, 0]
    for exe in range(2):
        g = Run(exe)
        for mode, (sw, sh, mx, shape) in list(MODES.items()):
            for zoom in (.6, 1, 3.375):
                for off in range(-45, 46, 5):
                    for tilt in (-20, 0, 20):
                        for eye, el, low in ((6, 0x700, 1), (-60, 0x700, 1), (6, -0x100, 0)):
                            got, w = g.go(mode, 0x9000, tilt * F // 360, zoom, 0x9000 + off * F // 360, el, low, eye)
                            if not got:                             # far off the screen, and only then
                                assert max(abs(w[0] - sw) / sw, abs(w[1] - sh) / sh) > 3.9, (mode, zoom, off, tilt, w)
                                continue
                            d = max(abs(got[0] + .5 - w[0]), abs(got[1] + .5 - w[1]))
                            size = W * w[2] / (sp.FX * sp.K) * w[4]
                            q = abs(got[2] / size - 1)
                            r = abs(got[2] * shape / got[3] / (W * 5 / 3 / (2 * H)) - 1)
                            worst = [max(a, b) for a, b in zip(worst, (d, q, r))]
                            assert d < 1 and q < .006 and r < .012, (sp.EXES[exe]['lang'], mode, 'zoom', zoom, 'turn', off, 'tilt', tilt, got, w)
                            n += 1
            for az in (0x4000, 0x8000, 0xC000):                                 # beside and behind: nothing, and no wrap round
                assert g.go(mode, 0, 0, 1, az, 0, 0, 0)[0] is None, (mode, hex(az))
            for off in range(-55, 56, 11):                                      # the clouds of a day sky, up to 45 degrees high
                for tilt in (-40, 0, 25):
                    got, w = g.go(mode, 0x9000, tilt * F // 360, 1, 0x9000 + off * F // 360, 0x2000, 1, 6)
                    assert not got or max(abs(got[0] + .5 - w[0]), abs(got[1] + .5 - w[1])) < 1.5, (mode, off, tilt, got, w)
                    assert got or not w or max(abs(w[0] - sw) / sw, abs(w[1] - sh) / sh) > 3.9, (mode, off, tilt, w)
            seen = None
            for k in range(1, 40):                                              # a window of a few points: never a picture 0 wide or tall,
                MODES['tiny'] = (k / 2, k / 3, mx, shape)                       # by which the scaled draw would divide
                got = g.go('tiny', 0, 0, 1, 0, 0x700, 1, 6)[0]
                assert not got or min(got[2], got[3]) >= .5, (mode, k, got)
                seen = got or seen
            del MODES['tiny']
            assert seen, 'and drawn once it is large enough'
    print('%d places right: at most %.2f points off, size within %.2f %%, round within %.2f %%' % (n, worst[0], 100 * worst[1], 100 * worst[2]))


if __name__ == '__main__':
    sys.exit(main())
