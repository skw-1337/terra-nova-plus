# Sky pictures (the Earth over the moon base, SKY3; the night planet's moon, SKY4): held at their place in the sky, with
# the land and the stars, at the size and shape they have in the game's own 320x400 display, in every display. In place.
# The game's routine (EN 0x2A80FC: eax = picture, edx = azimuth and ebx = elevation from the view's axis, cl = 1: lower as
# the eye goes up, stack: x then y scale) puts the picture's middle at fx tan(azimuth) across and fy tan(elevation) down.
# Two faults: fx and fy are 1.1 times shorter than those of its 3D view (EN 0x29E766), which draws the land and the
# stars; and the two angles are taken one apart from the other. So the picture slid against the land when the view turned
# and tilted. Its size was a number of pixels, the same in every display (small and narrow in HD), at every zoom, and
# towards the sides, where the land is drawn wider.
# Here the picture's direction is turned by the 3D view's own matrix (EN 0x2F450D) and put on the screen as g3_project_point
# does (EN 0x2F4323), as the stars and the objects are. The direction is the one the game shows it in when the view is level
# and turned to it. Its size follows the 3D view: the pixels per unit of tangent of this very picture, so the display, the
# field of view and the zoom are in it, over those of the game's 320x400 mission view, times 1 / cos of the angle off the
# view's middle (the land grows wider, too; a round disc stays round).
# A picture less than 1/32 of its size is not drawn: the game's scaled draw divides by its width and height in points, and a
# window a few points wide would stop the game there.
# The clouds of the day skies (SKY1, SKY2, SKY0S) are pictures of the same list, drawn by the same routine when the game's
# clouds option is off: they are held and sized the same way.
# The rest of the routine, its scaled draw (EN 0x2A8244), is used as it is.
# No byte of the game is kept here: the routine is known by its length and its SHA-256.
#   python sky_pictures_fix.py              prints the pieces
#   python sky_pictures_fix.py cs           C# table for TN+ (src/TNPlusSkyPictures.cs)
#   python sky_pictures_fix.py sum EN FR    the SHA-256 of the routine in a memory picture of each game
import hashlib
import sys

SIZE = 0x1D3                                  # the whole routine
AT, END = 6, 0x148                            # what is written: after its entry, up to its scaled draw; SKIP: its way out
SKIP = 0x1CA
EXES = [dict(lang='en', base=0x2A80FC, heading=0x41EB74, pitch=0x41EB7E, eye=0x41EB70, sin=0x2ECA98, cos=0x2ECAE0, rotate=0x2F450D,
             scrw=0x3622E2, scrh=0x3622E6, biasx=0x3622EA, biasy=0x3622EE, msx=0x3622F2, msy=0x3622F6,
             sha='476b87a6d1798926e4abaf5c5e2f1babe92af8be22250d26e5494bd3217d70e1'),
        dict(lang='fr', base=0x2A80EC, heading=0x41EC24, pitch=0x41EC2E, eye=0x41EC20, sin=0x2ECC78, cos=0x2ECCC0, rotate=0x2F46FD,
             scrw=0x36238A, scrh=0x36238E, biasx=0x362392, biasy=0x362396, msx=0x36239A, msy=0x36239E,
             sha='97cc133074cefa605f2cf2be79e38621a8f439db5cd46ea4ab05004b4334204e')]
K = 0x11999 / 65536                           # the 3D view's 1.1
FX, FY = 149.0, 247.6                         # the game's 320x400 mission view: pixels per unit of tangent of its sky routine
KX = round(16 * 2**32 / (FX * K))             # (the direction is 16 long)
KY = round(2 * 16 * 2**32 / (FY * K))         # (twice the picture's rows in the 400 lines)

SRC = '''
    mov [esp+0x1c], eax
    add edx, [{heading}]
    movzx edi, dx
    add ebx, [{pitch}]
    movzx ebx, bx
    mov eax, ebx
    call {cos}
    mov ebp, eax
    mov eax, ebx
    call {sin}
    mov edx, eax
    sar edx, 16
    shl eax, 16
    idiv ebp
    test cl, cl
    je flat
    mov ebx, eax
    mov eax, [{eye}]
    add eax, 0x400000
    cdq
    mov ecx, 0x180
    idiv ecx
    add eax, ebx
flat:
    mov edx, {inv}
    imul edx
    shrd eax, edx, 16
    mov ebx, eax
    imul eax
    shrd eax, edx, 17
    add eax, 0x10000
    mov [esp+0x10], eax
    mov eax, edi
    call {cos}
    mov ebp, eax
    mov eax, edi
    call {sin}
    mov esi, eax
    mov edi, ebx
    shl esi, 4
    shl edi, 4
    shl ebp, 4
    call {rotate}
    mov ebp, eax
    mov eax, ecx
    cdq
    xor eax, edx
    sub eax, edx
    sar eax, 2
    cmp eax, ebp
    jge out
    mov eax, esi
    cdq
    xor eax, edx
    sub eax, edx
    sar eax, 2
    cmp eax, ebp
    jge out
    mov eax, ecx
    imul dword ptr [{scrw}]
    idiv ebp
    add eax, [{biasx}]
    sar eax, 16
    mov edi, eax
    mov eax, esi
    imul dword ptr [{scrh}]
    idiv ebp
    mov ebx, [{biasy}]
    sub ebx, eax
    sar ebx, 16
    mov eax, [{scrh}]
    imul dword ptr [{msy}]
    shrd eax, edx, 16
    imul dword ptr [esp+0x10]
    idiv ebp
    mov edx, {ky}
    imul edx
    mov ecx, edx
    mov eax, [{scrw}]
    imul dword ptr [{msx}]
    shrd eax, edx, 16
    imul dword ptr [esp+0x10]
    idiv ebp
    mov edx, {kx}
    imul edx
    mov ebp, edx
    mov eax, 0x800
    cmp ebp, eax
    jl out
    cmp ecx, eax
    jl out
    mov esi, [esp+0x1c]
    jmp {draw}
out:
    jmp {skip}
'''


def asm(src, at):
    from keystone import Ks, KS_ARCH_X86, KS_MODE_32
    return bytes(Ks(KS_ARCH_X86, KS_MODE_32).asm(src, at)[0])


def build(exe=0):
    """(address, new bytes)"""
    e = EXES[exe]
    b = e['base']
    new = asm(SRC.format(inv=round(65536 / K), kx=KX, ky=KY, draw=b + END, skip=b + SKIP, **{k: v for k, v in e.items() if isinstance(v, int)}), b + AT)
    assert len(new) <= END - AT, len(new)
    return b + AT, new


def cs():
    ps = [build(e) for e in range(len(EXES))]
    return '\n'.join([
        '// Generated by tools/sky_pictures_fix.py (python sky_pictures_fix.py cs > ../src/TNPlusSkyPictures.cs): do not edit.',
        '// The Earth and the moon held with the land and the stars, in every display: in place, English then French exe. Ours only,',
        "// no game code in it: the game's routine is known by its length and its SHA-256.",
        'static class SkyPictures', '{',
        '    public static readonly uint[] SeenAt = { %s };' % ', '.join('0x%X' % e['base'] for e in EXES),
        '    public const int SeenSize = %d;' % SIZE,
        '    public static readonly string[] SeenSum = { %s };' % ', '.join('"%s"' % e['sha'] for e in EXES),
        '    public static readonly uint[] At = { %s };' % ', '.join('0x%X' % p[0] for p in ps),
        '    public static readonly string[] New = {'] + ['        "%s"%s' % (p[1].hex().upper(), ',' if i == 0 else ' };') for i, p in enumerate(ps)] + [
        '}', ''])


if __name__ == '__main__':
    if len(sys.argv) > 1 and sys.argv[1] == 'cs':
        sys.stdout.write(cs())
    elif len(sys.argv) > 3 and sys.argv[1] == 'sum':
        for e, f in zip(EXES, sys.argv[2:4]):
            print(e['lang'], hashlib.sha256(open(f, 'rb').read()[e['base']:e['base'] + SIZE]).hexdigest())
    else:
        for e in range(len(EXES)):
            at, new = build(e)
            print('%s 0x%X  %d bytes  %s' % (EXES[e]['lang'], at, len(new), new.hex()))
