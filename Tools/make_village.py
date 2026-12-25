"""Buildings, ruins, bridges and small things of a Ukrainian village. Sizes are in metres.
  Blender -b --python Tools/make_village.py -- <folder> <scans> [final]
<scans> holds models and materials of Poly Haven (CC0) at 1K, every one in a folder of its own; Assets/Textures/README.md lists them.
Pictures for judging go to <folder>. With "final" also Assets/Models/Village/Village.fbx and Materials.png are written.
Materials.png holds 32 materials (8 x 4, the first is top left; from the 17th on they are pictures of single scans), alpha is their height.
The first UV repeats inside a material, the second one says which material it is. Vertex colour is a tint."""
import math, os, random, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index('--') + 1:]
FOLDER, SCANS, FINAL = args[0], args[1], 'final' in args
N = 512
PLASTER, BRICK, SILICATE, TILES, SLATE, METAL, PLANKS, BARK, LOGEND, WINDOW, DOOR, CONCRETE, STRAW, RUBBLE, STEEL, HOLE, ROCKS, BOULDER, TRUNK, TRUNK2, STUMP, COVER, TYRE, BARREL, BARRIER, CRATE, RUST, BURNT, PAINT, GLASS, CRACKED, HUB = range(32)
METRES = {PLASTER: 4, BRICK: 2, SILICATE: 2, TILES: 2.4, SLATE: 2.4, METAL: 2.4, PLANKS: 2, BARK: 1.6, CONCRETE: 4, STRAW: 2, RUBBLE: 2.5, STEEL: 3, RUST: 2, BURNT: 2.2, PAINT: 3}
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

# ---------- materials ----------

yy, xx = np.mgrid[0:N, 0:N] / N   # yy grows upwards, as v does


def noise(seed, low, high, stretch=(1, 1)):
    """Repeating noise with waves between low and high per tile, 0..1."""
    dice = np.random.default_rng(seed); f = np.fft.fft2(dice.standard_normal((N, N)))
    fy, fx = np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N, indexing='ij')
    r = np.hypot(fx * stretch[0], fy * stretch[1]); keep = (r >= low) * (r <= high) / np.maximum(r, 1) ** 1.1
    v = np.fft.ifft2(f * keep).real; v = (v - v.mean()) / (v.std() * 5) + .5
    return np.clip(v, 0, 1)


def col(*c): return np.ones((N, N, 3)) * np.array(c)
def mix(a, b, t): return a + (b - a) * np.clip(t, 0, 1)[..., None]
def step(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def cells(columns, rows, shift, gap_x, gap_y, seed):
    """Bricks: a random number for each one, and 1 inside / 0 in the joint."""
    row = np.floor(yy * rows).astype(int); at = xx * columns + (row % 2) * shift; column = np.floor(at).astype(int) % columns
    u, v = at % 1, yy * rows % 1
    value = np.random.default_rng(seed).random((rows, columns))[row, column]
    inside = step(0, gap_x, np.minimum(u, 1 - u)) * step(0, gap_y, np.minimum(v, 1 - v))
    return value, inside, u, v


def materials():
    big, mid, fine = noise(1, 1, 6), noise(2, 4, 24), noise(3, 20, 160); drip = noise(4, 2, 60, (.6, 6))
    out = [None] * 32
    c = mix(col(.80, .77, .70), col(.60, .56, .48), step(.45, .8, big) * .7); c = mix(c, col(.46, .41, .34), step(.62, .8, drip) * .45)
    chips = step(.70, .74, mid * .6 + big * .4); c = mix(c, col(.52, .30, .21), chips * .8)
    out[PLASTER] = (c * (.92 + .16 * fine[..., None]), .6 + .15 * fine - chips * .35)
    for index, base, other, joint in ((BRICK, (.42, .21, .15), (.30, .15, .115), (.50, .47, .43)), (SILICATE, (.72, .69, .63), (.58, .55, .50), (.47, .45, .42))):
        value, inside, _, _ = cells(8, 26, .5, .05, .12, index)
        c = mix(col(*base), col(*other), value * .9 + (mid - .5)); c = mix(col(*joint), c, inside); c = mix(c, col(.25, .22, .19), step(.6, .85, drip) * .35)
        out[index] = (c * (.88 + .24 * fine[..., None]), inside * .5 + .3 + fine * .12)
    value, _, u, v = cells(10, 7, .5, .05, .05, 9); wave = np.sin(u * math.pi) ** .7
    c = mix(col(.33, .205, .155), col(.215, .15, .12), value + (big - .5)); c = mix(c, col(.30, .29, .20), step(.6, .85, mid) * .5)
    c = c * (.45 + .55 * step(0, .16, 1 - v)[..., None]) * (.70 + .3 * wave[..., None])
    out[TILES] = (c * (.9 + .2 * fine[..., None]), np.clip(wave * .55 + (1 - v) * .35, 0, 1))
    wave = .5 + .5 * np.cos(xx * 2 * math.pi * 14); v = yy * 2 % 1
    c = mix(col(.52, .52, .50), col(.36, .36, .34), big * .9); c = mix(c, col(.33, .34, .22), step(.58, .85, mid) * .6)
    c = c * (.62 + .38 * wave[..., None]) * (.55 + .45 * step(0, .05, 1 - v)[..., None])
    out[SLATE] = (c * (.9 + .2 * fine[..., None]), wave * .7 + .15)
    seam = np.abs(xx * 5 % 1 - .5) * 2; rust = step(.52, .80, big * .5 + drip * .5)
    c = mix(col(.62, .62, .62), col(.40, .22, .12), rust * .8) * (.75 + .25 * step(0, .12, 1 - seam))[..., None]
    out[METAL] = (c * (.92 + .16 * fine[..., None]), .3 + .6 * step(.86, .96, seam))
    board = np.floor(xx * 12).astype(int); u = xx * 12 % 1; grain = noise(5, 6, 200, (.25, 5)); tone = np.random.default_rng(6).random(12)[board]
    c = mix(col(.41, .36, .29), col(.25, .22, .185), tone * .8 + (grain - .5) * 1.5); gap = step(0, .07, np.minimum(u, 1 - u))
    out[PLANKS] = (c * (.3 + .7 * gap[..., None]), gap * .6 + grain * .3)
    crack = np.abs(noise(7, 4, 40, (1, .32)) - .5) * 2; rough = step(.02, .4, crack)
    out[BARK] = (mix(col(.13, .10, .075), col(.40, .33, .26), rough * .8 + (fine - .5) * .5), rough * .8 + fine * .2)
    r = np.hypot(xx - .5, yy - .5) * 2; rings = .5 + .5 * np.sin(r * 60 + mid * 9)
    c = mix(col(.72, .55, .35), col(.52, .36, .20), rings * .7); c = mix(c, col(.20, .15, .11), step(.88, .94, r))
    out[LOGEND] = (c * (.9 + .2 * fine[..., None]), .5 + rings * .1)
    # A window with a frame, a cross and a curtain behind the glass that mirrors the sky.
    edge = np.minimum(np.minimum(xx, 1 - xx), np.minimum(yy, 1 - yy)); cross = np.minimum(np.abs(xx - .5), np.where(xx > .5, np.abs(yy - .68), 1))
    frame = np.maximum(1 - step(.085, .095, edge), 1 - step(.022, .030, cross))
    glass = mix(col(.05, .06, .075), col(.30, .37, .44), step(.2, 1.1, yy + (xx - .5) * .6) * .75); glass = mix(glass, col(.48, .46, .42), step(.8, .86, np.abs(xx - .5) * 2) * .35)
    out[WINDOW] = (mix(glass, col(.78, .76, .70) * (.85 + .3 * fine[..., None]), frame), .25 + frame * .6)
    panel = step(.06, .09, np.minimum(np.abs(xx * 2 % 1 - .5) * -1 + .5, np.abs(yy * 3 % 1 - .5) * -1 + .5))
    out[DOOR] = (mix(col(.20, .16, .12), col(.36, .27, .18), panel * .8 + (grain - .5)), .4 + panel * .4)
    c = mix(col(.56, .55, .52), col(.38, .37, .35), big); c = mix(c, col(.25, .24, .22), step(.58, .82, drip) * .5)
    seam = step(0, .012, np.minimum(np.minimum(xx, 1 - xx), np.minimum(yy, 1 - yy)))
    out[CONCRETE] = (c * (.9 + .2 * fine[..., None]) * (.55 + .45 * seam[..., None]), .4 + seam * .3 + fine * .15)
    stalk = noise(8, 10, 220, (.35, 2.2)); other = noise(9, 10, 220, (2.2, .35)); s = np.maximum(stalk, other)
    out[STRAW] = (mix(col(.34, .25, .12), col(.80, .66, .37), step(.45, .78, s)), step(.4, .8, s))
    lump = noise(10, 5, 60); value, inside, _, _ = cells(9, 14, .5, .1, .15, 12)
    c = mix(col(.10, .09, .085), col(.42, .37, .32), step(.35, .75, lump)); c = mix(c, col(.42, .19, .13), step(.72, .78, value) * inside * step(.4, .55, lump))
    out[RUBBLE] = (c * (.8 + .4 * fine[..., None]), step(.3, .8, lump))
    c = mix(col(.60, .60, .58), col(.36, .20, .11), step(.58, .85, drip * .6 + mid * .4)); out[STEEL] = (c * (.93 + .14 * fine[..., None]), .5 + fine * .1)
    c = mix(col(.03, .028, .026), col(.10, .09, .08), big); out[HOLE] = (mix(c, col(.30, .25, .20), 1 - step(.05, .08, edge)), .1 + (1 - step(.05, .08, edge)) * .6)
    # ----- scans -----
    def scan(path, crop=None, size=N):
        image = bpy.data.images.load(os.path.join(SCANS, path)); w, h = image.size; a = np.empty(w * h * 4, np.float32); image.pixels.foreach_get(a); a = a.reshape(h, w, 4)[..., :3]
        if crop: a = a[int(crop[1] * h):int(crop[3] * h), int(crop[0] * w):int(crop[2] * w)]
        k = max(1, a.shape[0] // size); a = a[:a.shape[0] // k * k, :a.shape[1] // k * k].reshape(a.shape[0] // k, k, a.shape[1] // k, k, 3).mean((1, 3))
        return a[np.linspace(0, a.shape[0] - 1, size).astype(int)][:, np.linspace(0, a.shape[1] - 1, size).astype(int)]
    def bright(a): v = a.mean(-1); return np.clip((v - v.mean()) / (v.std() * 4 + 1e-4) + .5, 0, 1)
    for index, name in ((ROCKS, 'rock_moss_set_01'), (BOULDER, 'namaqualand_boulder_02'), (TRUNK, 'dead_tree_trunk'), (TRUNK2, 'dead_tree_trunk_02'), (STUMP, 'tree_stump_01'), (COVER, 'covered_car'), (TYRE, 'old_tyre'), (BARREL, 'barrel_03'), (BARRIER, 'concrete_road_barrier'), (CRATE, 'old_military_crate')):
        c = scan(f'{name}/textures/{name}_diff_1k.jpg'); out[index] = (c, bright(c))
    c = out[ROCKS][0]; out[ROCKS] = (c * .4 + c.mean(-1, keepdims=True) * np.array([1.04, 1., .92]) * .65, out[ROCKS][1])
    # Sandstone of the scan becomes the grey rock of the Carpathians.
    c = out[BOULDER][0]; out[BOULDER] = (c.mean(-1, keepdims=True) * np.array([1.02, .98, .90]), out[BOULDER][1])
    # Pine bark from the sheet of the trees, where the trunk lies along the strip.
    c = scan(os.path.abspath('Assets/Models/Trees/Foliage.png'), (.75, 0, 1, .125), 256).transpose(1, 0, 2); c = np.repeat(np.repeat(c, 2, 0), 2, 1); c[:, N // 2:] = c[:, :N // 2][:, ::-1]; c = c * .45 + c.mean(-1, keepdims=True) * np.array([1.05, .95, .84]) * .45; out[BARK] = (c, bright(c))
    c = scan('rusty_metal_02/Diffuse.jpg'); out[RUST] = (c * np.array([.86, .82, .80]), bright(c))
    straw = scan('withered_grass/Diffuse.jpg'); out[STRAW] = (np.clip(straw * np.array([.92, .82, .62]), 0, 1), bright(straw))
    ash = noise(21, 2, 30); red = noise(22, 1, 12)
    b = mix(col(.27, .145, .085), col(.10, .085, .08), step(.35, .7, ash)); b = mix(b, col(.42, .39, .36), step(.62, .85, red) * .6); b = mix(b, c * .55, .35); out[BURNT] = (b * (.8 + .4 * fine[..., None]), .4 + ash * .3)
    dirt = step(.45, .85, drip * .6 + big * .4); p = mix(col(.80, .80, .79), col(.42, .37, .30), dirt * .55); p = mix(p, c, step(.74, .82, mid * .5 + red * .5)); out[PAINT] = (p, .5 + fine * .04)
    edge = np.minimum(np.minimum(xx, 1 - xx), np.minimum(yy, 1 - yy)); g = mix(col(.035, .045, .05), col(.25, .32, .38), step(.1, 1.1, yy + (xx - .5) * .5) * .8); rim = 1 - step(.03, .045, edge)
    out[GLASS] = (mix(g, col(.05, .05, .05), rim), .3 + rim * .5)
    t = np.arctan2(yy - .45, xx - .55); d = np.hypot(yy - .45, xx - .55); star = np.maximum(1 - step(0, .05, np.abs(np.sin(t * 7 + ash * 3)) * d * 3), 1 - step(0, .012, np.abs(d % .16 - .08 + (mid - .5) * .05)) * .35)
    out[CRACKED] = (mix(mix(g, col(.62, .66, .68), star * .75), col(.02, .02, .02), step(.17, .15, d + (mid - .5) * .25)), .3 + star * .4)
    d = np.hypot(xx - .5, yy - .5) * 2; a = np.arctan2(yy - .5, xx - .5); hub = mix(col(.055, .053, .05), col(.42, .41, .39), step(.60, .57, d)); hub = mix(hub, col(.05, .05, .05), step(.3, .34, d) * step(.5, .46, d) * step(.2, .6, np.sin(a * 5))); out[HUB] = (mix(hub, col(.33, .28, .22), step(.5, .8, mid) * .5), .3 + .4 * step(.60, .57, d))
    return out


def save(array, path):
    h, w = array.shape[:2]; image = bpy.data.images.new(os.path.basename(path), w, h, alpha=True); image.alpha_mode = 'CHANNEL_PACKED'
    image.pixels.foreach_set(array.astype(np.float32).ravel()); image.filepath_raw = path; image.file_format = 'PNG'; image.save(); return image


# ---------- shapes ----------

class Shape:
    def __init__(self, seed=1): self.points, self.faces, self.uvs, self.kinds, self.tints, self.dice = [], [], [], [], [], random.Random(seed); self.lengthwise = False
    def r(self, low, high): return self.dice.uniform(low, high)

    def face(self, corners, kind, tint=1., uvs=None):
        """Corners go against the clock seen from outside. Without uvs the material lies in its real size."""
        corners = [Vector(c) for c in corners]
        if uvs is None:
            along = (corners[1] - corners[0]).normalized(); normal = along.cross(corners[2] - corners[0]).normalized(); up = normal.cross(along); m = METRES.get(kind, 1)
            # Neighbours of one wall continue each other, so the place on the plane decides.
            uvs = [(c.dot(along) / m, c.dot(up) / m) for c in corners]
            # Boards of one material run up a wall, but along a beam.
            if self.lengthwise and kind == PLANKS: uvs = [(v, u) for u, v in uvs]
        tint = (tint,) * 3 if isinstance(tint, (int, float)) else tint; start = len(self.points)
        self.points += corners; self.uvs += uvs; self.kinds += [kind] * len(corners); self.tints += [tint if not callable(tint) else tint(c) for c in corners]
        self.faces.append(tuple(range(start, start + len(corners))))

    def box(self, middle, size, kind, tint=1., turn=Matrix.Identity(3), skip=''):
        middle = Vector(middle); a, b, c = (turn @ (axis * s / 2) for axis, s in zip((X, Y, Z), size))
        for name, n, u, v in (('+x', a, b, c), ('-x', -a, -b, c), ('+y', b, -a, c), ('-y', -b, a, c), ('+z', c, a, b), ('-z', -c, a, -b)):
            if name not in skip: self.face([middle + n - u - v, middle + n + u - v, middle + n + u + v, middle + n - u + v], kind, tint)

    def beam(self, a, b, width, height, kind, tint=1.):
        a, b = Vector(a), Vector(b); along = (b - a).normalized(); side = along.cross(Z); side = X if side.length < .01 else side.normalized(); up = side.cross(along); self.lengthwise = True
        self.box((a + b) / 2, ((b - a).length, width, height), kind, tint, Matrix((along, side, up)).transposed()); self.lengthwise = False

    def tube(self, a, b, r0, r1, sides, kind, tint=1., cap=None):
        a, b = Vector(a), Vector(b); along = (b - a).normalized(); side = along.cross(Vector((.3, 1, .1))).normalized(); other = along.cross(side); m = METRES.get(kind, 1)
        ring = [side * math.cos(t) + other * math.sin(t) for t in (2 * math.pi * k / sides for k in range(sides + 1))]; around = max(1, round(2 * math.pi * max(r0, r1) / m)); long = (b - a).length / m
        for k in range(sides):
            self.face([a + ring[k] * r0, a + ring[k + 1] * r0, b + ring[k + 1] * r1, b + ring[k] * r1], kind, tint, [(around * k / sides, 0), (around * (k + 1) / sides, 0), (around * (k + 1) / sides, long), (around * k / sides, long)])
        for at, r, flip in ((a, r0, True), (b, r1, False)):
            if cap is None or r < .02: continue
            corners = [at + ring[k] * r for k in range(sides)]; uvs = [(.5 + .5 * math.cos(2 * math.pi * k / sides), .5 + .5 * math.sin(2 * math.pi * k / sides)) for k in range(sides)]
            self.face(corners[::-1] if flip else corners, cap, tint, uvs[::-1] if flip else uvs)

    def opening(self, at, out, width, height, kind, tint=1., sill=True):
        """A window or a door standing on 'at', with a raised surround."""
        at, out = Vector(at), Vector(out); side = Z.cross(out); f = at + out * .04
        self.face([f - side * width / 2, f + side * width / 2, f + side * width / 2 + Z * height, f - side * width / 2 + Z * height], kind, tint, [(0, 0), (1, 0), (1, 1), (0, 1)])
        if not sill: return
        turn = Matrix((side, out, Z)).transposed()
        for middle, size in ((at + Z * (height + .06), (width + .3, .16, .14)), (at - Z * .06, (width + .3, .26, .12))): self.box(middle + out * .05, size, PLASTER, 1.1, turn)

    def gable(self, width, length, foot, rise, kind, tint, wall, wall_tint, over=.45):
        """A roof along y over a house of this size."""
        half, end = width / 2, length / 2; slope = rise / half
        for s in (-1, 1):
            low, high = Vector((s * (half + over), 0, foot - over * slope)), Vector((0, 0, foot + rise)); a, b = Y * (end + over) * s, Y * -(end + over) * s; t = Z * .14
            corners = [low + b, low + a, high + a, high + b]; self.face([p + t for p in corners], kind, tint); self.face([p for p in corners[::-1]], PLANKS, .55)
            for p, q in ((low + b, low + a), (low + a, high + a), (high + b, low + b)): self.face([p, q, q + t, p + t], PLANKS, .7)
            self.face([Vector((half * s, end * s, foot)), Vector((-half * s, end * s, foot)), Vector((0, end * s, foot + rise))], wall, wall_tint)
        self.beam((0, -end - over, foot + rise + .16), (0, end + over, foot + rise + .16), .34, .1, kind, tuple(.8 * c for c in tint) if isinstance(tint, tuple) else tint * .8)

    def chimney(self, x, y, low, top, w=.6): self.box((x, y, (low + top) / 2), (w, w, top - low), BRICK, .9, skip='-z'); self.box((x, y, top), (w + .2, w + .2, .16), CONCRETE, .8)

    def walls(self, width, length, height, kind, tint, plinth=.5):
        self.box((0, 0, height / 2), (width, length, height), kind, tint, skip='+z-z'); self.box((0, 0, plinth / 2 - 1.7), (width + .16, length + .16, plinth + 3.4), CONCRETE, .72, skip='-z')

    def mound(self, width, length, height, kind, tint=1., steps=9):
        """A heap of rubble, highest in the middle."""
        grid = [[Vector(((i / steps - .5) * width, (j / steps - .5) * length, height * max(0, 1 - ((i / steps * 2 - 1) ** 2 + (j / steps * 2 - 1) ** 2) * .8) * self.r(.45, 1.2) - (.25 if i in (0, steps) or j in (0, steps) else -.04))) for i in range(steps + 1)] for j in range(steps + 1)]
        for j in range(steps):
            for i in range(steps): self.face([grid[j][i], grid[j][i + 1], grid[j + 1][i + 1]], kind, tint * self.r(.75, 1.15)); self.face([grid[j][i], grid[j + 1][i + 1], grid[j + 1][i]], kind, tint * self.r(.75, 1.15))

    def broken(self, a, b, height, thick, kind, tint, holes=(), low=.25):
        """A wall that shells have left: columns of different height, empty windows and soot above them."""
        a, b = Vector(a), Vector(b); long = (b - a).length; along = (b - a) / long; side = Z.cross(along); turn = Matrix((along, side, Z)).transposed(); count = max(3, round(long / .7)); level = self.r(low, 1)
        for i in range(count):
            level = min(1, max(low, level + self.r(-.33, .33))); top = height * level; at = (i + .5) / count; middle = a + along * long * at; soot = lambda c: (max(.28, 1 - c.z / height * .6),) * 3
            parts = [(-.6, top)]
            for h0, h1 in ((.9 + 3 * k, 2.3 + 3 * k) for k in range(int(height // 3 + 1))):
                if any(abs(at - hole) < .5 * 1.4 / long for hole in holes): parts = [piece for p, q in parts for piece in ((p, min(q, h0)), (max(p, h1), q)) if piece[1] - piece[0] > .15]
            for p, q in parts:
                start = len(self.points); self.box(middle + Z * (p + q) / 2, (long / count, thick, q - p), kind, tint, turn)
                self.tints[start:] = [tuple(t * s for t, s in zip(self.tints[k], soot(self.points[k]))) for k in range(start, len(self.points))]

    def charred(self, count, width, length, height):
        for _ in range(count):
            p = Vector((self.r(-.5, .5) * width, self.r(-.5, .5) * length, self.r(.2, .7))); t = self.r(0, 6.28); self.beam(p, p + Vector((math.cos(t) * self.r(1.5, 3.5), math.sin(t) * self.r(1.5, 3.5), self.r(.1, height))), .18, .16, PLANKS, .22)


BLUE, GREEN, WHITE, OCHRE = (.45, .62, .85), (.55, .75, .55), (1.12, 1.12, 1.1), (1.1, .93, .66)


def hut(s, wall=WHITE, strip=BLUE, roof=SLATE, tint=1.):
    w, l, h = 6.4, 9.4, 3.0; s.walls(w, l, h, PLASTER, wall); s.box((0, 0, .75), (w + .06, l + .06, .5), PLASTER, strip, skip='+z-z'); s.gable(w, l, h, 2.7, roof, tint, PLANKS, .9, .6); s.chimney(.9, 1, h, 6.7)
    for y in (-3.1, -.6, 2.9): s.opening((w / 2, y, 1.05), X, 1.0, 1.25, WINDOW)
    for y in (-2.4, 2.4): s.opening((-w / 2, y, 1.05), -X, 1.0, 1.25, WINDOW)
    for d in (-1, 1): s.opening((d * 1.3, l / 2 * d, 1.05), Y * d, 1.0, 1.25, WINDOW)
    s.box((w / 2 + .8, 1.2, 1.25), (1.7, 2.0, 2.5), PLANKS, strip, skip='-x-z'); s.opening((w / 2 + 1.65, 1.2, .1), X, .95, 2.05, DOOR, sill=False)
    s.face([(w / 2 + 2, .0, 2.45), (w / 2 + 2, 2.4, 2.45), (w / 2 - .1, 2.4, 3.05), (w / 2 - .1, .0, 3.05)], roof, tint); s.box((w / 2 + 2.1, 1.2, .1), (.9, 1.4, .3), CONCRETE)


def brick_house(s):
    w, l, h = 8.4, 10.4, 3.2; s.walls(w, l, h, BRICK, 1.); s.gable(w, l, h, 3.4, TILES, 1., BRICK, 1., .6); s.chimney(-1.2, -2, h, 7.7, .8)
    for d in (-1, 1):
        for y in (-3.6, 0, 3.6): s.opening((w / 2 * d, y, 1.0), X * d, 1.4, 1.45, WINDOW)
        s.opening((0, l / 2 * d, 3.7), Y * d, 1.3, 1.3, WINDOW)
        if d > 0:
            for x in (-2.2, 2.2): s.opening((x, l / 2, 1.0), Y, 1.4, 1.45, WINDOW)
    s.opening((-1.6, -l / 2, .3), -Y, 1.1, 2.15, DOOR); s.opening((2.1, -l / 2, 1.0), -Y, 1.4, 1.45, WINDOW); s.box((-1.6, -l / 2 - .9, .05), (2.4, 1.8, .5), CONCRETE); s.box((-1.6, -l / 2 - .9, 2.75), (2.6, 2.0, .14), METAL, (.55, .75, .6))
    for x in (-2.7, -.5): s.beam((x, -l / 2 - 1.7, .3), (x, -l / 2 - 1.7, 2.7), .12, .12, STEEL)


def two_floors(s):
    w, l, h = 9, 11, 6; s.walls(w, l, h, SILICATE, 1.); s.box((0, 0, 3.05), (w + .1, l + .1, .22), BRICK, 1., skip='+z-z'); s.gable(w, l, h, 3.2, METAL, (.62, .30, .24), SILICATE, 1., .6); s.chimney(1.4, 2.4, h, 10, .9)
    for d in (-1, 1):
        for z in (1.0, 4.0):
            for y in (-3.8, 0, 3.8): s.opening((w / 2 * d, y, z), X * d, 1.5, 1.5, WINDOW)
            for x in (-2.6, 2.6): s.opening((x, l / 2 * d, z), Y * d, 1.4, 1.5, WINDOW)
    s.opening((0, -l / 2, .2), -Y, 1.2, 2.2, DOOR); s.box((0, -l / 2 - .8, 0), (3, 1.6, .5), CONCRETE); s.box((0, -l / 2 - .75, 3.1), (3.4, 1.5, .18), CONCRETE)
    for x in (-1.65, 1.65): s.beam((x, -l / 2 - 1.4, 3.2), (x, -l / 2 - .05, 3.2 + .001), .06, 1.9, METAL, (.5, .6, .7))
    s.beam((-1.65, -l / 2 - 1.45, 3.65), (1.65, -l / 2 - 1.45, 3.65), .06, .95, METAL, (.5, .6, .7))


def wood_house(s):
    w, l, h = 6, 8, 2.9; s.walls(w, l, h, PLANKS, (1.25, 1.05, .8)); s.gable(w, l, h, 2.8, METAL, (.72, .60, .52), PLANKS, (1.1, .95, .75), .7); s.chimney(-.8, .5, h, 6.6)
    for d in (-1, 1):
        for y in (-2.2, 2.0): s.opening((w / 2 * d, y, 1.0), X * d, 1.0, 1.25, WINDOW, GREEN)
        s.opening((-1.3 * d, l / 2 * d, 1.0), Y * d, 1.0, 1.25, WINDOW, GREEN)
    # A veranda along the front.
    s.box((w / 2 + 1, 0, .1), (2, l, .3), PLANKS, .9); s.face([(w / 2 + 2.3, -l / 2 - .3, 2.3), (w / 2 + 2.3, l / 2 + .3, 2.3), (w / 2, l / 2 + .3, 2.95), (w / 2, -l / 2 - .3, 2.95)], METAL, (.72, .60, .52))
    for y in (-3.9, -1.3, 1.3, 3.9): s.beam((w / 2 + 1.9, y, .1), (w / 2 + 1.9, y, 2.4), .14, .14, PLANKS, 1.2)
    s.beam((w / 2 + 1.9, -3.9, 1.0), (w / 2 + 1.9, -.9, 1.0), .06, .7, PLANKS, 1.1); s.opening((w / 2, -.1, .25), X, .95, 2.05, DOOR, sill=False)


def barn(s):
    w, l, h = 8.5, 17, 3.6; s.walls(w, l, h, SILICATE, .92); s.gable(w, l, h, 2.9, SLATE, .92, PLANKS, .85, .5)
    for d in (-1, 1):
        s.opening((0, l / 2 * d, 0), Y * d, 3.4, 3.3, PLANKS, (.8, .75, .65))
        for y in (-6, -2, 2, 6): s.opening((w / 2 * d, y, 2.0), X * d, 1.3, .8, HOLE if (y + d) % 5 > 2.5 else WINDOW)
    for y in (-4, 0, 4): s.beam((0, y - .4, h + 3.2), (0, y + .4, h + 3.2), .8, .5, METAL, .8)


def shed(s):
    s.box((0, 0, 1.0), (3, 4, 2.8), PLANKS, .85, skip='+z-z'); s.opening((1.5, .4, .1), X, 1, 1.9, DOOR, sill=False)
    for a, b in ((0, .12),): s.face([(1.9, -2.4, 2.35), (1.9, 2.4, 2.35), (-1.8, 2.4, 3.0), (-1.8, -2.4, 3.0)], METAL, (.75, .55, .45)); s.face([(1.9, -2.4, 2.3), (-1.8, -2.4, 2.95), (-1.8, 2.4, 2.95), (1.9, 2.4, 2.3)], PLANKS, .5)
    for y in (-2, 2): s.face([(-1.5, y, 2.4), (1.5, y, 2.4), (-1.5, y, 2.93)][::1 if y < 0 else -1], PLANKS, .85)
    s.face([(-1.5, 2, 2.4), (-1.5, -2, 2.4), (-1.5, -2, 2.93), (-1.5, 2, 2.93)], PLANKS, .85)


def flats(s):
    w, l, h = 9, 18, 9.2; s.walls(w, l, h, CONCRETE, 1.15); s.box((0, 0, h + .1), (w + .3, l + .3, .5), CONCRETE, .85, skip='-z'); s.box((0, 0, h + .36), (w - .3, l - .3, .06), CONCRETE, (.62, .60, .58), skip='-z')
    for z in (3.1, 6.1): s.box((0, 0, z), (w + .06, l + .06, .1), CONCRETE, .6, skip='+z-z')
    for z in (.9, 3.9, 6.9):
        for y in (-7.4, -4.5, -1.5, 1.5, 4.5, 7.4):
            s.opening((-w / 2, y, z), -X, 1.5, 1.5, WINDOW, sill=False)
            if abs(abs(y) - 1.5) > .1 or z > 1: s.opening((w / 2, y, z), X, 1.5, 1.5, WINDOW, sill=False)
        for x in (-2.2, 2.2): s.opening((x, l / 2, z), Y, 1.3, 1.5, WINDOW, sill=False)
        if z > 1:
            for y in (-4.5, 4.5): s.box((-w / 2 - .55, y, z - .35), (1.1, 2.8, 1.1), METAL, ((.55, .68, .8), (.8, .74, .55))[int(z) % 2]); s.box((-w / 2 - .55, y, z - .95), (1.15, 2.9, .15), CONCRETE, .8)
    for y in (-1.5, 1.5): s.opening((w / 2, y, 0), X, 1.3, 2.2, DOOR, sill=False); s.box((w / 2 + .8, y, 2.5), (1.7, 2.2, .14), CONCRETE, .8)
    for y in (-5, 0, 5): s.box((.8, y, h + .8), (.8, 1.1, 1.1), BRICK, .8); s.beam((1.6, y + 1, h + .3), (1.6, y + 1, h + 2.6), .05, .05, STEEL, .6)


def ruin_house(s, kind, tint, seed):
    w, l, h = 7.4, 9.6, 3.3
    for a, b, holes in (((-w / 2, -l / 2, 0), (w / 2, -l / 2, 0), (.3, .72)), ((w / 2, -l / 2, 0), (w / 2, l / 2, 0), (.22, .5, .8)), ((w / 2, l / 2, 0), (-w / 2, l / 2, 0), (.5,)), ((-w / 2, l / 2, 0), (-w / 2, -l / 2, 0), (.25, .7))): s.broken(a, b, h, .38, kind, tint, holes, .12)
    s.broken((-w / 2, .8, 0), (w / 2, .8, 0), h, .25, BRICK, .8, (.6,), .1); s.mound(w * 1.35, l * 1.3, 1.3, RUBBLE, .9); s.charred(9, w, l, 2.4); s.chimney(-1, 1.4, 0, 5.6, .8)
    if seed % 2: s.face([(-w / 2 - .4, 1.4, 3.1), (-w / 2 - .4, l / 2, 2.7), (-.6, l / 2 - .8, .9), (-.2, 1.7, 1.4)][::-1], SLATE, .6)
    for _ in range(26): t = s.r(0, 6.28); d = s.r(.9, 1.35); s.box((math.cos(t) * w / 2 * d, math.sin(t) * l / 2 * d, .05), (s.r(.25, .8), s.r(.2, .6), s.r(.15, .4)), kind, s.r(.45, .9), Matrix.Rotation(s.r(0, 3), 3, 'Z'))


def ruin_flats(s):
    w, l, h = 9, 18, 9.2; n = lambda z: [.1 + .16 * k for k in range(6)]
    for a, b, holes, low in (((-w / 2, l / 2, 0), (-w / 2, -l / 2, 0), n(0), .3), ((w / 2, -l / 2, 0), (w / 2, l / 2, 0), n(0), .12), ((-w / 2, -l / 2, 0), (w / 2, -l / 2, 0), (.27, .73), .55), ((w / 2, l / 2, 0), (-w / 2, l / 2, 0), (.27, .73), .1)): s.broken(a, b, h, .4, CONCRETE, .95, holes, low)
    for z, depth in ((3.05, 9), (6.1, 6)): s.box((0, -l / 2 + depth / 2, z), (w - .3, depth, .22), CONCRETE, .5); s.broken((0, -l / 2, z), (0, -l / 2 + depth * .8, z), 2.8, .2, PLASTER, .6, (.5,), .3)
    s.face([(-4, 0, 3.1), (4, 0, 3.1), (3.4, 5.4, .5), (-4, 5, .6)], CONCRETE, .55); s.mound(w * 1.4, l * 1.15, 2.3, RUBBLE, .9, 13); s.charred(10, w, l, 2)
    for _ in range(34): t = s.r(0, 6.28); d = s.r(.95, 1.4); s.box((math.cos(t) * w / 2 * d, math.sin(t) * l / 2 * d, .1), (s.r(.3, 1.6), s.r(.3, 1.1), s.r(.15, .5)), CONCRETE, s.r(.45, .85), Matrix.Rotation(s.r(0, 3), 3, 'Z') @ Matrix.Rotation(s.r(-.5, .5), 3, 'X'))


def ruin_barn(s):
    w, l, h = 8.5, 17, 3.6
    for a, b, holes in (((-w / 2, -l / 2, 0), (w / 2, -l / 2, 0), (.5,)), ((w / 2, -l / 2, 0), (w / 2, l / 2, 0), (.15, .4, .62, .85)), ((w / 2, l / 2, 0), (-w / 2, l / 2, 0), (.5,)), ((-w / 2, l / 2, 0), (-w / 2, -l / 2, 0), (.15, .4, .62, .85))): s.broken(a, b, h, .4, SILICATE, .85, holes, .2)
    # Bare rafters still stand over one end.
    for y in (-7.6, -6, -4.4, -2.8, -1.2):
        for d in (-1, 1): s.beam((d * w / 2, y, h * .95), (0, y + s.r(-.2, .2), h + 2.8), .16, .2, PLANKS, .25)
    s.beam((0, -7.8, h + 2.8), (0, -1, h + 2.7), .16, .2, PLANKS, .25); s.mound(w * 1.2, l * 1.05, 1.1, RUBBLE, .9, 11); s.charred(9, w, l, 1.6)


def water_tower(s):
    s.tube((0, 0, -1), (0, 0, 9.5), .75, .75, 14, STEEL, (.78, .82, .84)); s.tube((0, 0, 9.5), (0, 0, 10.6), .75, 1.6, 14, STEEL, (.7, .74, .76)); s.tube((0, 0, 10.6), (0, 0, 15.2), 1.6, 1.6, 14, STEEL, (.82, .86, .88)); s.tube((0, 0, 15.2), (0, 0, 16.3), 1.6, .05, 14, STEEL, (.7, .74, .76))
    for d in (-.22, .22): s.beam((.95, d, 0), (.95, d, 10.4), .05, .05, STEEL, .6)
    for k in range(20): s.beam((.95, -.22, .4 + k * .5), (.95, .22, .4 + k * .5), .04, .04, STEEL, .6)
    for k in range(3): t = k * 2.09; s.beam((math.cos(t) * 4.2, math.sin(t) * 4.2, 0), (math.cos(t) * .8, math.sin(t) * .8, 9), .04, .04, STEEL, .5)


def church(s):
    w, l, h = 8, 14, 6; s.walls(w, l, h, PLASTER, (1.15, 1.14, 1.08)); s.gable(w, l, h, 3, METAL, (.36, .55, .45), PLASTER, 1.15, .5); gold = (1.7, 1.25, .42)
    for d in (-1, 1):
        for y in (-4.6, -1.5, 1.6, 4.7): s.opening((w / 2 * d, y, 1.7), X * d, 1.0, 2.4, WINDOW)
    s.box((0, -l / 2 - 1.6, 5), (4.6, 4.6, 11), PLASTER, (1.15, 1.14, 1.08), skip='-z'); s.opening((0, -l / 2 - 3.9, 0), -Y, 1.7, 2.9, DOOR)
    for d in (X, -X, -Y): s.opening(Vector((0, -l / 2 - 1.6, 7.2)) + d * 2.3, d, 1.2, 2.0, HOLE)
    for y, z, r in ((-l / 2 - 1.6, 10.5, 1.9), (1, 9, 1.6)):
        s.tube((0, y, z - 1.2), (0, y, z + 1), r * .8, r * .8, 12, PLASTER, 1.15); last = (z + 1, r * .85)
        for dz, k in ((.7, 1.12), (1.3, 1.0), (1.9, .62), (2.5, .28), (3.1, .1), (3.6, .04)): s.tube((0, y, last[0]), (0, y, z + 1 + dz * r / 1.9), last[1], r * k, 12, STEEL, gold); last = (z + 1 + dz * r / 1.9, r * k)
        s.beam((0, y, last[0] - .2), (0, y, last[0] + 1.5), .1, .1, STEEL, gold); s.beam((-.42, y, last[0] + 1), (.42, y, last[0] + 1), .1, .1, STEEL, gold)


def fence(s):
    for x in (-3, 0, 3): s.box((x, .06, .4), (.14, .14, 1.9), PLANKS, .7)
    for z in (.35, 1.0): s.box((0, .02, z), (6, .05, .1), PLANKS, .8)
    for i in range(24):
        if s.r(0, 1) < .93: s.box((-2.88 + i * .25, -.03, .55 + s.r(-.06, .06)), (.15, .03, 1.45), PLANKS, tuple(s.r(.75, 1.15) * c for c in (1, .97, .9)), Matrix.Rotation(s.r(-.04, .04), 3, 'Y'))


def well(s):
    s.box((0, 0, .3), (1.5, 1.5, 1.4), PLANKS, 1.); s.face([(-.6, -.6, 1.02), (.6, -.6, 1.02), (.6, .6, 1.02), (-.6, .6, 1.02)], HOLE)
    for d in (-1, 1): s.beam((d * .85, 0, 0), (d * .85, 0, 2.3), .14, .14, PLANKS, .9); s.face([(d * -1.3, d * -.05, 2.9), (d * 1.3, d * -.05, 2.9), (d * 1.3, d * 1.1, 2.1), (d * -1.3, d * 1.1, 2.1)][::-1], PLANKS, .8)
    s.tube((-.8, 0, 1.6), (.8, 0, 1.6), .13, .13, 8, BARK, 1.)


def log(s, x, y, z, length, radius, turn, sides=9, stubs=0):
    along = Vector((math.cos(turn), math.sin(turn), 0)); a, b = Vector((x, y, z)) - along * length / 2, Vector((x, y, z)) + along * length / 2; s.tube(a, b, radius, radius * .86, sides, BARK, s.r(.85, 1.2), LOGEND)
    for _ in range(stubs): p = a.lerp(b, s.r(.25, .95)); d = Vector((s.r(-1, 1), s.r(-1, 1), s.r(.1, 1))).normalized(); s.tube(p, p + d * radius * s.r(1.8, 3.6), radius * .28, radius * .16, 5, BARK, 1., LOGEND)


def logs(s):
    for row, count in enumerate((5, 4, 3)):
        for i in range(count): log(s, s.r(-.25, .25), (i - (count - 1) / 2) * .62, .3 + row * .53, 6 + s.r(-.5, .5), .30, s.r(-.02, .02), 9)
    for x in (-2, 2):
        for d in (-1, 1): s.beam((x, d * 1.75, -.3), (x, d * 1.68, 1.1), .12, .12, PLANKS, .9)
def firewood(s):
    for row in range(5):
        for i in range(12): log(s, s.r(-.04, .04), (i - 5.5) * .24 + (row % 2) * .12, .14 + row * .21, .5, .12, s.r(-.05, .05), 6)
def bale(s): s.tube((-.75, 0, .72), (.75, 0, .72), .78, .78, 16, STRAW, 1., STRAW)
def stack(s):
    last = (0, 1.7)
    for z, r in ((1.2, 1.95), (2.4, 1.6), (3.4, .9), (4.0, .15)): s.tube((0, 0, last[0]), (0, 0, z), last[1], r, 14, STRAW, s.r(.85, 1.05)); last = (z, r)
    s.beam((0, 0, 3.8), (.05, 0, 4.7), .09, .09, PLANKS)
def pole(s):
    s.tube((0, 0, -1), (0, 0, 9), .17, .12, 7, BARK, (1.25, 1.1, .95), LOGEND); s.beam((-1, 0, 8.3), (1, 0, 8.3), .13, .13, PLANKS, .8); s.beam((-.75, 0, 7.6), (0, 0, 8.25), .08, .08, PLANKS, .7); s.beam((.75, 0, 7.6), (0, 0, 8.25), .08, .08, PLANKS, .7)
    for x in (-.9, 0, .9): s.tube((x, 0, 8.36 if x else 9), (x, 0, 8.62 if x else 9.26), .07, .05, 6, PLASTER, 1.2, PLASTER)


# ---------- cars ----------

def lofted(s, rings, kind, tint, closed=True):
    """A skin over cross-sections. Every ring lists points from the right sill over the top to the left one."""
    for a, b in zip(rings, rings[1:]):
        for k in range(len(a) - 1): s.face([a[k], b[k], b[k + 1], a[k + 1]], kind, tint)
    if closed: s.face(rings[0], kind, tint); s.face(rings[-1][::-1], kind, tint)


def ring(y, half, low, belt, shoulder=.94):
    right = [(half * .90, y, low), (half, y, low + (belt - low) * .35), (half * .99, y, belt - .07), (half * shoulder, y, belt)]
    return right + [(-x, y, z) for x, y, z in right[::-1]]


def wheel(s, x, y, radius, width, state):
    out = 1 if x > 0 else -1; a, b = Vector((x - out * width, y, radius)), Vector((x, y, radius))
    if state == 'burnt': s.tube(a, b, radius * .62, radius * .62, 12, RUST, .5, RUST); return
    s.tube(a, b, radius, radius, 14, STEEL, .10, HUB)


def pane(s, corners, state, inset=.06):
    """Glass in the frame of a window, a little above the skin."""
    c = [Vector(p) for p in corners]; m = sum(c, Vector()) / 4; n = (c[1] - c[0]).cross(c[2] - c[0]).normalized() * .012
    s.face([p + (m - p) * inset + n for p in c], dict(ok=GLASS, broken=CRACKED, burnt=HOLE)[state], .6 if state == 'burnt' else 1., [(0, 0), (1, 0), (1, 1), (0, 1)])


def sedan(s, state, paint):
    drop = dict(ok=0, broken=-.03, burnt=-.20)[state]; kind = BURNT if state == 'burnt' else PAINT; paint = 1. if state == 'burnt' else paint; h = .82; o = Vector((0, 0, drop)); start = len(s.points)
    lofted(s, [ring(-2.06, h * .90, .42, .66), ring(-2.0, h * .96, .32, .76), ring(-1.3, h, .26, .84), ring(-.78, h, .24, .92), ring(.95, h, .24, .94), ring(1.45, h, .26, .95), ring(1.98, h * .97, .32, .90), ring(2.06, h * .92, .44, .74)], kind, paint)
    low, high, w, t = .92, 1.42, h * .93, h * .74; A, B, C, D = -.80, -.22, .82, 1.36
    cabin = lambda y, x, z: [(x, y, z), (-x, y, z)]
    for y0, z0, x0, y1, z1, x1 in ((A, low, w, B, high, t), (C, high, t, D, low, w)): q = [(x0, y0, z0), (-x0, y0, z0), (-x1, y1, z1), (x1, y1, z1)]; q = q[::-1] if y0 == A else [q[1], q[0], q[3], q[2]][::-1]; s.face(q, kind, paint); pane(s, [q[3], q[2], q[1], q[0]][::-1] if False else q, state, .10)
    s.face([(t, B, high), (t, C, high), (-t, C, high), (-t, B, high)], kind, paint)
    for d in (1, -1):
        q = [(d * w, A, low), (d * w, D, low), (d * t, C, high), (d * t, B, high)]; q = q if d > 0 else q[::-1]; s.face(q, kind, paint)
        at = lambda y, k: (d * (w + (t - w) * k), y, low + (high - low) * k)
        for y0, y1, y2, y3 in ((A + .22, .22, .22, B + .10), (.30, D - .36, C - .06, .30)):
            q = [at(y0, .1), at(y1, .1), at(y2, .88), at(y3, .88)]; pane(s, q if d > 0 else [q[1], q[0], q[3], q[2]], state, .02)
        s.box((d * h * .985, .26, .62), (.02, .02, .55), HOLE, 1.); s.box((d * h * .985, -.72, .60), (.02, .02, .5), HOLE, 1.)
        for y in (-1.98, 2.02): s.face([(x * d, y * 1.025, z) for x, z in (((.44, .55), (.74, .55), (.74, .70), (.44, .70)) if (d > 0) == (y < 0) else ((.74, .55), (.44, .55), (.44, .70), (.74, .70)))], STEEL if state != 'burnt' else HOLE, (1.7, 1.65, 1.5) if y < 0 else (1.1, .18, .12))
        # Wheel arches.
        for y in (-1.25, 1.28): s.tube((d * h * .80, y, .34), (d * h * 1.012, y, .34), .37, .37, 14, HOLE, .8, HOLE)
    for y in (-2.10, 2.10): s.box((0, y, .46), (1.62, .10, .14), STEEL if state != 'burnt' else BURNT, .75)
    if state != 'ok': s.beam((0, -.9, 1.0), (0, -1.55, 1.62), 1.35, .03, kind, paint)
    if state == 'burnt': s.box((.95, -.35, .62), (.9, .05, .75), BURNT, .8, Matrix.Rotation(.5, 3, 'Z')); s.box((0, 0, .70), (1.3, 2.6, .1), BURNT, .4)
    for k in range(start, len(s.points)): s.points[k] = s.points[k] + o
    for x in (h, -h):
        for y in (-1.25, 1.28):
            if state == 'broken' and x > 0 and y < 0: continue
            wheel(s, x, y, .31, .19, state)
    if state == 'broken':
        turn = Matrix.Rotation(.075, 3, 'Y') @ Matrix.Rotation(-.05, 3, 'X')
        for k in range(start, len(s.points)): s.points[k] = turn @ s.points[k]
        s.tube((1.5, -1.5, .05), (1.55, -1.5, .24), .31, .31, 14, STEEL, .10, HUB)


def van(s, state, paint):
    kind = BURNT if state == 'burnt' else PAINT; paint = 1. if state == 'burnt' else paint; h = .95; drop = -.24 if state == 'burnt' else 0; start = len(s.points)
    def hoop(y, half, low, top, round_=.28):
        right = [(half * .95, y, low), (half, y, low + .25), (half, y, top - round_ * 1.9), (half * .93, y, top - round_ * .7), (half * .72, y, top)]
        return right + [(-x, y, z) for x, y, z in right[::-1]]
    lofted(s, [hoop(-2.15, h * .86, .62, 1.35), hoop(-2.05, h * .95, .46, 1.95), hoop(-1.7, h, .42, 2.12), hoop(1.9, h, .42, 2.12), hoop(2.1, h * .95, .46, 2.04), hoop(2.16, h * .88, .60, 1.85)], kind, paint)
    for d in (1, -1):
        for y0, y1 in ((-1.65, -.85), (-.62, .35), (.50, 1.55)): q = [(d * h * 1.004, y0, 1.22), (d * h * 1.004, y1, 1.22), (d * h * .985, y1, 1.72), (d * h * .985, y0, 1.72)]; pane(s, q if d > 0 else [q[1], q[0], q[3], q[2]], state, .03)
        x = d * .42; pane(s, [(x - .36, -2.17, 1.22), (x + .36, -2.17, 1.22), (x + .34, -2.06, 1.82), (x - .34, -2.06, 1.82)], state, .02); s.tube((d * .66, -2.12, .92), (d * .66, -2.20, .92), .12, .12, 10, *((HOLE, 1., HOLE) if state == 'burnt' else (STEEL, 1.5, STEEL)))
        for y in (-1.25, 1.15): s.tube((d * h * .8, y, .42), (d * h * 1.01, y, .42), .45, .45, 14, HOLE, .8, HOLE)
        s.box((d * h, -.74, 1.05), (.02, .02, 1.1), HOLE, 1.); s.box((d * h, .42, 1.05), (.02, .02, 1.1), HOLE, 1.)
    [s.box((0, y, .56), (1.8, .12, .16), RUST if state == 'burnt' else STEEL, .6) for y in (-2.24, 2.22)]
    for k in range(start, len(s.points)): s.points[k] = s.points[k] + Vector((0, 0, drop))
    for x in (h, -h):
        for y in (-1.25, 1.15): wheel(s, x, y, .40, .24, state)


def truck(s, state, paint):
    kind = BURNT if state == 'burnt' else PAINT; paint = 1. if state == 'burnt' else paint; drop = Vector((0, 0, -.3 if state == 'burnt' else 0)); start = len(s.points); h = 1.05
    lofted(s, [ring(-3.35, .62, .95, 1.55), ring(-3.25, .72, .85, 1.72), ring(-1.95, .80, .85, 1.85)], kind, paint)
    lofted(s, [ring(-1.95, h, .85, 1.85), ring(-.55, h, .85, 1.85)], kind, paint); low, high, t = 1.84, 2.62, h * .86
    for d in (1, -1):
        q = [(d * h * .94, -1.95, low), (d * h * .94, -.55, low), (d * t, -.60, high), (d * t, -1.70, high)]; s.face(q if d > 0 else q[::-1], kind, paint); q = [(d * h * .945, -1.72, low + .08), (d * h * .945, -.75, low + .08), (d * t * 1.01, -.78, high - .1), (d * t * 1.01, -1.58, high - .1)]; pane(s, q if d > 0 else [q[1], q[0], q[3], q[2]], state, .02)
        s.box((d * .93, -2.75, 1.22), (.42, 1.45, .10), kind, paint); s.tube((d * .92, -3.40, 1.28), (d * .92, -3.48, 1.28), .14, .14, 10, *((HOLE, 1., HOLE) if state == 'burnt' else (STEEL, 1.5, STEEL)))
    q = [(-h * .94, -1.95, low), (h * .94, -1.95, low), (t, -1.70, high), (-t, -1.70, high)]; s.face(q, kind, paint); pane(s, q, state, .1); s.face([(h * .94, -.55, low), (-h * .94, -.55, low), (-t, -.60, high), (t, -.60, high)], kind, paint); s.face([(t, -1.70, high), (t, -.60, high), (-t, -.60, high), (-t, -1.70, high)], kind, paint)
    s.box((0, .1, .88), (.9, 6.4, .22), STEEL if state != 'burnt' else BURNT, .3); s.box((0, -3.5, .85), (2.2, .14, .26), RUST if state == 'burnt' else STEEL, .4)
    s.box((0, 1.55, 1.28), (2.35, 3.9, .14), PLANKS if state != 'burnt' else BURNT, .8)
    for d in (1, -1): s.box((d * 1.15, 1.55, 1.6), (.06, 3.9, .55), kind, paint)
    for y in (-.38, 3.48): s.box((0, y, 1.6), (2.35, .06, .55), kind, paint)
    hoops = [(-.35 + .97 * k) for k in range(5)]; arch = lambda y, r: [(1.16 * r, y, 1.85), (1.16 * r, y, 2.75), (.85 * r, y, 3.05), (-.85 * r, y, 3.05), (-1.16 * r, y, 2.75), (-1.16 * r, y, 1.85)]
    if state == 'ok': lofted(s, [arch(y, 1) for y in hoops], COVER, (.75, .80, .55))
    else:
        for y in hoops[:5 if state == 'broken' else 3]:
            for a, b in zip(arch(y, 1), arch(y, 1)[1:]): s.beam(a, b, .05, .05, RUST, .6)
    for k in range(start, len(s.points)): s.points[k] = s.points[k] + drop
    for x in (h * 1.05, -h * 1.05):
        for y in (-2.75, 1.15, 2.55):
            if not (state == 'broken' and x > 0 and y < 2 and y > 0): wheel(s, x, y, .56, .32, state)


# ---------- the war ----------

def hedgehog(s):
    for a in ((1, .25, .1), (-.35, 1, .3), (.1, -.35, 1)): v = Vector(a).normalized() * .95; c = Vector((0, 0, .72)); s.beam(c - v, c + v, .16, .16, RUST, .7); s.beam(c - v, c + v, .05, .24, RUST, .55)
def sandbags(s):
    """A low curved wall of bags."""
    for row in range(4):
        n = 9 - (row > 2) * 2
        for i in range(n):
            t = -1.15 + 2.3 * (i + .5 * (row % 2) + .25) / n; at = Vector((math.sin(t) * 1.75, 1.75 - math.cos(t) * 1.75, .12 + row * .21)); turn = Matrix.Rotation(t + s.r(-.08, .08), 3, 'Z'); f = s.r(.8, 1.1)
            rings = [[turn @ Vector((x, y * w, z * w)) + at for y, z in ((.17, 0), (.12, .10), (-.12, .10), (-.17, 0), (-.12, -.10), (.12, -.10), (.17, 0))] for x, w in ((-.30, .5), (-.22, .95), (.22, .95), (.30, .5))]
            lofted(s, rings, STRAW, (.60 * f, .71 * f, .95 * f))
def bus_stop(s):
    s.box((0, 0, .05), (4.6, 2.2, .3), CONCRETE, .9); s.box((0, .95, 1.4), (4.4, .18, 2.6), PLASTER, (.55, .75, .95)); s.box((0, .84, .9), (3.4, .06, .5), BRICK, 1.)
    for d in (-1, 1): s.box((d * 2.1, .15, 1.4), (.18, 1.6, 2.6), PLASTER, (1.05, .95, .6))
    s.box((0, 0, 2.78), (4.9, 2.6, .2), CONCRETE, .9); s.box((0, .55, .6), (3.4, .4, .08), PLANKS, 1.2)
def booth(s):
    s.walls(2.6, 3.0, 3.1, SILICATE, .95, .3); s.box((0, 0, 3.15), (3.0, 3.4, .22), CONCRETE, .8); s.opening((1.3, 0, .1), X, 1.2, 2.1, METAL, (.45, .55, .5), sill=False)
    for x in (-.6, 0, .6): s.tube((x, 1.5, 2.7), (x, 1.9, 2.85), .07, .05, 6, PLASTER, 1.2)
def dump(s):
    """Broken boards, bricks and sheets thrown together."""
    s.mound(3.2, 2.6, .55, RUBBLE, .95, 8); s.charred(5, 2.4, 2, .6)
    for _ in range(9): s.box((s.r(-1.4, 1.4), s.r(-1.1, 1.1), s.r(.15, .5)), (s.r(.4, 1.5), s.r(.2, .7), .05), s.dice.choice((PLANKS, METAL, RUST)), s.r(.5, .9), Matrix.Rotation(s.r(0, 3), 3, 'Z') @ Matrix.Rotation(s.r(-.5, .5), 3, 'X'))


def wood_bridge(s, width=8.6, length=29):
    n = int(length / .34); s.lengthwise = True
    for i in range(n): s.box((s.r(-.07, .07), (i + .5 - n / 2) * length / n, -.08), (width, .30, .13), PLANKS, tuple(s.r(.72, 1.1) * c for c in (1.05, 1, .92)))
    s.lengthwise = False
    for x in (-3.2, -1.1, 1.1, 3.2): s.box((x, 0, -.38), (.34, length, .45), PLANKS, .6)
    for d in (-1, 1):
        x = d * (width / 2 - .25); s.box((x, 0, .12), (.22, length, .24), PLANKS, .85); s.box((x, 0, 1.15), (.13, length, .15), PLANKS, 1.); s.box((x, 0, .7), (.08, length, .13), PLANKS, .95)
        for i in range(13): s.box((x, (i - 6) * length / 12.6, .5), (.16, .16, 1.4), PLANKS, .8)
    for y in (-9, -3, 3, 9):
        s.box((0, y, -.75), (width + .5, .4, .4), PLANKS, .6)
        for x in (-3.8, -1.3, 1.3, 3.8): s.tube((x * 1.08, y, -8), (x, y, -.7), .26, .22, 8, BARK, .8)
        s.beam((-3.9, y + .2, -4), (3.9, y + .2, -1), .12, .22, PLANKS, .6); s.beam((3.9, y - .2, -4), (-3.9, y - .2, -1), .12, .22, PLANKS, .6)


def road_bridge(s, width=10.6, length=29, spans=2):
    s.box((0, 0, -.32), (width, length, .6), CONCRETE, .95, skip='+z'); s.box((0, 0, -.03), (width - 2, length, .06), CONCRETE, (.52, .52, .55)); beams = max(3, int(width / 2.4))
    for i in range(beams): s.box(((i - (beams - 1) / 2) * (width - 1.4) / (beams - 1), 0, -1.05), (.55, length - 1, .95), CONCRETE, .7)
    for d in (-1, 1):
        x = d * (width / 2 - .5); s.box((x, 0, .1), (1.0, length, .26), CONCRETE, 1.1); s.box((x + d * .35, 0, 1.2), (.12, length, .12), STEEL, (.72, .80, .86)); s.box((x + d * .35, 0, .72), (.06, length, .06), STEEL, (.72, .80, .86)); posts = int(length / 2)
        for i in range(posts + 1): s.box((x + d * .35, (i / posts - .5) * (length - .4), .7), (.12, .12, 1.0), STEEL, (.72, .80, .86))
        for y in (-length / 2, length / 2): s.box((d * (width / 2 - .1), y, .5), (.5, .6, 1.7), CONCRETE, 1.1)
        s.box((0, d * (length / 2 - .8), -3), (width + .6, 1.8, 5), CONCRETE, .75)
    for k in range(1, spans):
        y = (k / spans - .5) * length; s.box((0, y, -1.8), (width + .4, 1.3, .7), CONCRETE, .8); count = max(2, int(width / 5))
        for i in range(count): s.tube(((i - (count - 1) / 2) * (width - 2.5) / max(1, count - 1), y, -9), ((i - (count - 1) / 2) * (width - 2.5) / max(1, count - 1), y, -2), .65, .65, 12, CONCRETE, .8)


def big_bridge(s):
    road_bridge(s, 34, 50, 4)
    s.box((0, 0, .1), (1.2, 50, .3), CONCRETE, 1.05)
    for x in (-8, 8):
        for i in range(12): s.box((x, (i - 5.5) * 4.1, .005), (.22, 2.2, .02), PLASTER, 1.15, skip='-z')
    for y in (-18, -6, 6, 18):
        s.tube((0, y, 0), (0, y, 7), .12, .08, 7, STEEL, .8)
        for d in (-1, 1): s.beam((0, y, 7), (d * 1.8, y, 7.4), .08, .08, STEEL, .8); s.box((d * 2, y, 7.38), (.7, .28, .14), STEEL, 1.1)


# ---------- a town ----------

def tower_block(s, width, length, floors, wall, tint, trim, balconies, seams=True):
    """A Soviet block of flats of large panels: seams, rows of windows, balconies glazed by the tenants, lift houses on the roof."""
    h = floors * 2.9 + 1.0; s.walls(width, length, h, wall, tint); s.box((0, 0, h + .25), (width + .35, length + .35, .7), CONCRETE, .85, skip='-z'); s.box((0, 0, h + .62), (width - .3, length - .3, .06), CONCRETE, (.46, .45, .44), skip='-z')
    count = round(length / 3.3); ys = [(i - (count - 1) / 2) * length / count for i in range(count)]; entrances = [i for i in range(count) if i % 3 == 1]
    for floor in range(floors):
        z = 1.75 + floor * 2.9
        if seams and floor: s.box((0, 0, z - 1.0), (width + .05, length + .05, .09), CONCRETE, .55, skip='+z-z')
        for i, y in enumerate(ys):
            if i in entrances: s.opening((width / 2, y, z + (1.2 if floor else 1.6)), X, 1.0, 1.0, WINDOW, sill=False)
            else: s.opening((width / 2, y, z), X, 1.7 if i % 2 else 1.3, 1.45, WINDOW, sill=False)
            if i in balconies and floor:
                glazed = s.r(0, 1) < .6; paint = s.dice.choice([trim, trim, (.62, .70, .78), (.80, .76, .62), (.66, .56, .46)])
                s.box((-width / 2 - .6, y, z - .42), (1.2, length / count * .94, 1.05), METAL, paint); s.box((-width / 2 - .6, y, z - 1.0), (1.28, length / count * .98, .14), CONCRETE, .8)
                if glazed: s.box((-width / 2 - .6, y, z + .78), (1.12, length / count * .92, 1.34), CONCRETE, .75, skip='-x'); s.face([(-width / 2 - 1.17, y + d * length / count * .46, z + .11 + e * 1.34) for d, e in ((1, 0), (-1, 0), (-1, 1), (1, 1))], WINDOW, .9, [(0, 0), (2, 0), (2, 1), (0, 1)])
                else: s.opening((-width / 2, y, z), -X, 1.9, 1.45, WINDOW, .9, sill=False)
            else: s.opening((-width / 2, y, z), -X, 1.5, 1.45, WINDOW, sill=False)
        for d in (-1, 1):
            for x in (-width * .2, width * .2): s.opening((x, length / 2 * d, z), Y * d, 1.3, 1.4, WINDOW, sill=False)
    for i in entrances: s.opening((width / 2, ys[i], .1), X, 1.5, 2.3, DOOR, sill=False); s.box((width / 2 + 1, ys[i], 2.75), (2.1, 2.8, .18), CONCRETE, .8); s.box((width / 2 + 1, ys[i], .02), (2.1, 2.6, .3), CONCRETE, .9); s.box((0, ys[i], h + 1.6), (4.2, 3.4, 2.1), wall, .85 if isinstance(tint, float) else tint, skip='-z'); s.box((0, ys[i], h + 2.7), (4.5, 3.7, .14), CONCRETE, .6)
    for y in (-length * .36, length * .1, length * .42): s.beam((width * .3, y, h + .6), (width * .3, y, h + 3.6), .06, .06, STEEL, .6); s.beam((width * .3 - .6, y, h + 3.2), (width * .3 + .6, y, h + 3.2), .04, .04, STEEL, .6)


def ruined_block(s, width, length, floors):
    """Shells have opened the block: floors hang between broken walls, a heap of panels lies below."""
    h = floors * 2.9; n = [(k + .5) / 6 for k in range(6)]; a, b, c, d = (Vector(p) for p in ((-width / 2, -length / 2, 0), (width / 2, -length / 2, 0), (width / 2, length / 2, 0), (-width / 2, length / 2, 0)))
    s.broken(a, b, h, .4, CONCRETE, .95, (.3, .7), .8); s.broken(b, b + (c - b) * .55, h, .4, CONCRETE, .95, n, .6); s.broken(b + (c - b) * .55, c, h * .45, .4, CONCRETE, .9, n, .15); s.broken(d + (a - d) * .5, a, h, .4, CONCRETE, .95, n, .5); s.broken(d, d + (a - d) * .5, h * .4, .4, CONCRETE, .9, n, .12); s.broken(c, d, h * .35, .4, CONCRETE, .9, (.3, .7), .2)
    for k in range(1, floors):
        depth = length * (.62 - .035 * k + s.r(-.05, .05)); s.box((0, -length / 2 + depth / 2, k * 2.9), (width - .4, depth, .24), CONCRETE, .5)
        s.broken((-width / 2 + .3, -length / 2 + depth * .62, k * 2.9), (width / 2 - .3, -length / 2 + depth * .62, k * 2.9), 2.6, .2, PLASTER, .6, (.3, .75), .3); s.broken((0, -length / 2, k * 2.9), (0, -length / 2 + depth * .8, k * 2.9), 2.6, .2, PLASTER, .55, (.5,), .35)
        for _ in range(3): x = s.r(-.45, .45) * width; y = -length / 2 + depth; s.beam((x, y - .2, k * 2.9), (x + s.r(-.4, .4), y + s.r(.6, 1.5), k * 2.9 + s.r(-1.2, .2)), .05, .05, STEEL, .4)
    for x, y, t in ((-2.5, length * .18, .5), (2.6, length * .26, -.4), (0, length * .33, .25)): s.box((x, y, 2.4), (3.0, 5.4, .22), CONCRETE, .55, Matrix.Rotation(t, 3, 'Z') @ Matrix.Rotation(-.6, 3, 'X'))
    start = len(s.points); s.mound(width * 1.5, length * .8, 4.2, RUBBLE, .9, 13); s.points[start:] = [p + Y * length * .22 for p in s.points[start:]]; s.charred(8, width, length, 2)
    for _ in range(46): t = s.r(0, 6.28); e = s.r(.95, 1.35); s.box((math.cos(t) * width / 2 * e, length * .12 + math.sin(t) * length * .42 * e, .1), (s.r(.4, 2.2), s.r(.3, 1.4), s.r(.15, .4)), CONCRETE, s.r(.45, .85), Matrix.Rotation(s.r(0, 3), 3, 'Z') @ Matrix.Rotation(s.r(-.5, .5), 3, 'X'))


def shop(s):
    w, l, h = 10, 16, 4.2; s.walls(w, l, h, SILICATE, 1.05); s.box((0, 0, h + .15), (w + .8, l + .8, .55), CONCRETE, .8, skip='-z'); s.box((0, 0, h + .44), (w, l, .06), CONCRETE, (.42, .41, .40), skip='-z')
    for y in (-6, -3.6, 3.6, 6): s.opening((w / 2, y, .7), X, 2.1, 2.4, GLASS, sill=False)
    s.opening((w / 2, 0, .1), X, 3.2, 2.8, DOOR, sill=False); s.box((w / 2 + 1.2, 0, 3.2), (2.5, 9, .22), METAL, (.55, .68, .8)); s.box((w / 2 + .15, 0, 3.75), (.2, 7, .8), PAINT, (.75, .25, .2)); s.box((w / 2 + 1.1, 0, .0), (2.2, 10, .3), CONCRETE, .9)
    for x in (-1, 1): s.beam((w / 2 + 2.2, x * 4.2, .1), (w / 2 + 2.2, x * 4.2, 3.1), .12, .12, STEEL)
    for y in (-5, 0, 5): s.opening((-w / 2, y, 1.6), -X, 1.6, 1.0, WINDOW, sill=False); s.box((1.5, y, h + .9), (1.3, 1.3, .9), METAL, .8)


def hangar(s, tint=(.62, .68, .62)):
    w, l, n = 13, 24, 12; arc = [Vector((math.cos(math.pi * k / n) * w / 2, 0, .4 + math.sin(math.pi * k / n) * w * .43)) for k in range(n + 1)]; m = 2.4; run = [0]
    for a, b in zip(arc, arc[1:]): run.append(run[-1] + (b - a).length)
    for k in range(n):
        a, b = arc[k], arc[k + 1]; f, r = -Y * l / 2, Y * l / 2; s.face([a + f, a + r, b + r, b + f], METAL, tint, [(-l / 2 / m, run[k] / m), (l / 2 / m, run[k] / m), (l / 2 / m, run[k + 1] / m), (-l / 2 / m, run[k + 1] / m)])
    for d in (-1, 1): s.face([p + Y * l / 2 * d for p in (arc if d < 0 else arc[::-1])], METAL, tuple(.85 * t for t in tint)); s.box((0, l / 2 * d, 2.1), (6.4, .16, 4.2), METAL, (.45, .50, .46)); s.box((0, l / 2 * d, 2.1), (.14, .3, 4.2), STEEL, .6)
    for d in (-1, 1): s.box((d * w / 2, 0, -.8), (.7, l + .4, 2.8), CONCRETE, .75)


def container(s, tint):
    s.box((0, 0, 1.33), (2.44, 6.06, 2.6), METAL, tint)
    for x in (-1.2, 1.2):
        for y in (-3.0, 3.0): s.box((x, y, 1.33), (.16, .16, 2.68), PAINT, tuple(.8 * t for t in tint))
    for x in (-.6, -.15, .15, .6): s.beam((x, 3.06, .2), (x, 3.06, 2.5), .05, .05, STEEL, .8)


def crane(s):
    """A gantry crane of a small port: four legs, a cabin, a long lattice jib."""
    y = (.86, .70, .30)
    for x in (-4, 4):
        for d in (-4, 4): s.beam((x, d, 0), (x * .55, d * .55, 11), .7, .7, PAINT, y); s.box((x, d, .4), (1.1, 1.9, .8), STEEL, .5)
        s.beam((x, -4, 2.2), (x, 4, 2.2), .5, .5, PAINT, y); s.beam((-4, x, 5), (4, x, 5), .3, .3, PAINT, y)
    s.box((0, 0, 11.3), (6, 6, .7), PAINT, y); s.tube((0, 0, 11.6), (0, 0, 12.8), 1.6, 1.6, 14, STEEL, .6); s.box((-.6, 0, 14.6), (4, 7, 3.6), PAINT, y); s.box((-2.7, 2.2, 14.4), (.1, 2, 1.6), GLASS); s.box((1.4, 4.2, 14.8), (1.8, 1.6, 2.2), GLASS, .9); s.box((0, -4.6, 14), (4, 2.4, 2.6), CONCRETE, .6)
    s.beam((0, 0, 16), (0, -2.5, 21.5), .5, .5, PAINT, y); a, b = Vector((0, 3, 15.4)), Vector((0, 24, 27)); s.beam((0, -2.5, 21.5), b, .09, .09, STEEL, .4)
    for x, z in ((-.8, 0), (.8, 0), (0, 1.3)): s.beam(a + Vector((x, 0, z)), b + Vector((x * .4, 0, z * .4)), .22, .22, PAINT, y)
    for k in range(12): p, q = a.lerp(b, k / 12), a.lerp(b, (k + 1) / 12); f = 1 - .05 * k; s.beam(p + X * .8 * f, q + Z * 1.3 * f, .1, .1, PAINT, y); s.beam(p - X * .8 * f, q + Z * 1.3 * f, .1, .1, PAINT, y); s.beam(p + X * .8 * f, q - X * .8 * f, .1, .1, PAINT, y)
    s.beam(b, b - Z * 17, .07, .07, STEEL, .3); s.box(b - Z * 17.4, (.6, .6, 1.0), STEEL, .5)


SHAPES = [('hut0', hut, {}), ('hut1', hut, dict(wall=OCHRE, strip=GREEN, roof=TILES)), ('brick', brick_house, {}), ('twofloors', two_floors, {}), ('wooden', wood_house, {}), ('barn', barn, {}), ('shed', shed, {}), ('flats', flats, {}), ('church', church, {}), ('watertower', water_tower, {}),
          ('ruin0', ruin_house, dict(kind=BRICK, tint=.95, seed=0)), ('ruin1', ruin_house, dict(kind=PLASTER, tint=.95, seed=1)), ('ruin2', ruin_house, dict(kind=SILICATE, tint=.9, seed=2)), ('ruinflats', ruin_flats, {}), ('ruinbarn', ruin_barn, {}),
          ('fence', fence, {}), ('well', well, {}), ('logs', logs, {}), ('firewood', firewood, {}), ('bale', bale, {}), ('stack', stack, {}), ('pole', pole, {}),
          ('bridgewood', wood_bridge, {}), ('bridgeroad', road_bridge, {}), ('bridgebig', big_bridge, {}),
          ('sedan0', sedan, dict(state='ok', paint=(.95, .92, .82))), ('sedan1', sedan, dict(state='ok', paint=(.42, .10, .08))), ('sedan2', sedan, dict(state='broken', paint=(.30, .42, .55))), ('sedan3', sedan, dict(state='burnt', paint=1.)),
          ('van0', van, dict(state='ok', paint=(.42, .50, .38))), ('van1', van, dict(state='broken', paint=(.62, .66, .66))), ('van2', van, dict(state='burnt', paint=1.)),
          ('truck0', truck, dict(state='ok', paint=(.26, .32, .20))), ('truck1', truck, dict(state='broken', paint=(.30, .36, .24))), ('truck2', truck, dict(state='burnt', paint=1.)),
          ('hedgehog', hedgehog, {}), ('sandbags', sandbags, {}), ('busstop', bus_stop, {}), ('booth', booth, {}), ('dump', dump, {}),
          ('panel9', tower_block, dict(width=12, length=21, floors=9, wall=CONCRETE, tint=1.2, trim=(.55, .68, .80), balconies=(0, 2, 3, 5))), ('panel9b', tower_block, dict(width=12, length=21, floors=9, wall=SILICATE, tint=1.05, trim=(.80, .70, .52), balconies=(1, 4), seams=False)), ('panel5', tower_block, dict(width=11, length=21, floors=5, wall=BRICK, tint=1.15, trim=(.60, .72, .62), balconies=(0, 2, 4), seams=False)),
          ('ruin9', ruined_block, dict(width=12, length=21, floors=7)), ('ruin5', ruined_block, dict(width=11, length=21, floors=4)), ('shop', shop, {}), ('hangar', hangar, {}), ('container0', container, dict(tint=(.62, .26, .20))), ('container1', container, dict(tint=(.28, .42, .58))), ('container2', container, dict(tint=(.48, .52, .42))), ('crane', crane, {})]
# Scans made light: name, folder, parts of it (start of the name), triangles, material, turn round z.
SCANNED = [('rock0', 'rock_moss_set_01', 'rock_moss_set_01_rock01', 260, ROCKS), ('rock1', 'rock_moss_set_01', 'rock_moss_set_01_rock02', 260, ROCKS), ('rock2', 'rock_moss_set_01', 'rock_moss_set_01_rock04', 260, ROCKS), ('rock3', 'rock_moss_set_01', 'rock_moss_set_01_rock05', 260, ROCKS), ('rock4', 'rock_moss_set_01', 'rock_moss_set_01_rock06', 200, ROCKS), ('pebble0', 'rock_moss_set_01', 'rock_moss_set_01_rock03', 44, ROCKS), ('pebble1', 'rock_moss_set_01', 'rock_moss_set_01_rock04', 40, ROCKS), ('boulder', 'namaqualand_boulder_02', 'boulder', 420, BOULDER),
           ('fallen0', 'dead_tree_trunk', 'dead', 420, TRUNK), ('fallen1', 'dead_tree_trunk_02', 'dead', 760, TRUNK2), ('stump', 'tree_stump_01', 'tree', 420, STUMP), ('coveredcar', 'covered_car', 'covered', 2600, COVER), ('tyre', 'old_tyre', 'old', 260, TYRE), ('barrel', 'barrel_03', 'barrel', 420, BARREL), ('barrier', 'concrete_road_barrier', 'concrete', 260, BARRIER), ('crate', 'old_military_crate', 'old_military_crate_a|old_military_crate_lid_a|old_military_crate_latch_a', 620, CRATE)]

bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene
looks = []
for i, (color, height) in enumerate(materials()):
    tile = np.dstack([np.clip(color, 0, 1), np.clip(height, 0, 1)]); looks.append(tile)
sheet = np.vstack([np.hstack(looks[r * 8:r * 8 + 8]) for r in (3, 2, 1, 0)])
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Models', 'Village')
save(sheet, os.path.join(FOLDER, 'Materials.png'))
if FINAL: os.makedirs(root, exist_ok=True); save(sheet, os.path.join(root, 'Materials.png'))

mats = []
for i, tile in enumerate(looks):
    opaque = tile.copy(); opaque[..., 3] = 1; image = save(opaque, os.path.join(FOLDER, f'tile{i}.png')); m = bpy.data.materials.new(f'm{i}'); m.use_nodes = True; n = m.node_tree.nodes; k = m.node_tree.links
    t = n.new('ShaderNodeTexImage'); t.image = image; a = n.new('ShaderNodeVertexColor'); a.layer_name = 'Color'; x = n.new('ShaderNodeMixRGB'); x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1
    k.new(t.outputs[0], x.inputs[1]); k.new(a.outputs[0], x.inputs[2]); k.new(x.outputs[0], n['Principled BSDF'].inputs['Base Color']); n['Principled BSDF'].inputs['Roughness'].default_value = .2 if i in (WINDOW, GLASS) else .9; mats.append(m)

objects = []
for number, (name, build, options) in enumerate(SHAPES):
    s = Shape(number + 5); build(s, **options); mesh = bpy.data.meshes.new(name); mesh.from_pydata(s.points, [], s.faces)
    first, second = mesh.uv_layers.new(name='UVMap'), mesh.uv_layers.new(name='Kind'); tint = mesh.color_attributes.new('Color', 'FLOAT_COLOR', 'CORNER')
    for loop in mesh.loops: i = loop.vertex_index; first.data[loop.index].uv = s.uvs[i]; second.data[loop.index].uv = (s.kinds[i] + .5, 0); tint.data[loop.index].color = (*[t * .5 for t in s.tints[i]], 1)
    for m in mats: mesh.materials.append(m)
    for face in mesh.polygons: face.material_index = s.kinds[face.vertices[0]]
    o = bpy.data.objects.new(name, mesh); scene.collection.objects.link(o); objects.append(o); print('SHAPE', name, 'triangles', sum(len(f) - 2 for f in s.faces))


def add_scan(name, folder, wanted, limit, kind):
    """Joins the wanted parts, stands them on the ground, thins them out and gives them the layout of our own shapes."""
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(SCANS, folder, folder + '_1k.gltf')); new = [o for o in bpy.data.objects if o not in before]
    parts = [o for o in new if o.type == 'MESH' and any(o.name.startswith(w) for w in wanted.split('|'))]
    for o in list(new):
        if o not in parts and o.type == 'MESH': bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]; bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    if len(parts) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); o.name = name; o.data.name = name
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.0004); bpy.ops.object.mode_set(mode='OBJECT')
    count = sum(len(p.vertices) - 2 for p in o.data.polygons); m = o.modifiers.new('thin', 'DECIMATE'); m.ratio = min(1, limit / count); bpy.ops.object.modifier_apply(modifier='thin')
    points = [v.co for v in o.data.vertices]; low = min(p.z for p in points); cx, cy = (sum((max, min)[k](p[i] for p in points) for k in (0, 1)) / 2 for i in (0, 1)); sink = .10 * (max(p.z for p in points) - low) if kind in (ROCKS, BOULDER, STUMP, TRUNK2) else 0
    for v in o.data.vertices: v.co -= Vector((cx, cy, low + sink))
    uv = o.data.uv_layers[0]; uv.name = 'UVMap'; second = o.data.uv_layers.new(name='Kind')
    for a in list(o.data.color_attributes): o.data.color_attributes.remove(a)
    tint = o.data.color_attributes.new('Color', 'FLOAT_COLOR', 'CORNER')
    for loop in o.data.loops: second.data[loop.index].uv = (kind + .5, 0); tint.data[loop.index].color = (.5, .5, .5, 1)
    o.data.materials.clear()
    for one in mats: o.data.materials.append(one)
    for face in o.data.polygons: face.material_index = kind; face.use_smooth = True
    for other in new:
        try:
            if other.name in bpy.data.objects and other is not o and other.type != 'MESH': bpy.data.objects.remove(other, do_unlink=True)
        except ReferenceError: pass
    objects.append(o); print('SCAN', name, 'triangles', sum(len(p.vertices) - 2 for p in o.data.polygons), 'size', [round(d, 2) for d in o.dimensions])


for one in SCANNED: add_scan(*one)

if FINAL:
    bpy.ops.object.select_all(action='DESELECT')
    kept = [list(o.data.materials) for o in objects]; index = [[f.material_index for f in o.data.polygons] for o in objects]
    for o in objects: o.data.materials.clear(); o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(root, 'Village.fbx'), use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', bake_anim=False, colors_type='LINEAR')
    for o, m, f in zip(objects, kept, index):
        for one in m: o.data.materials.append(one)
        for face, i in zip(o.data.polygons, f): face.material_index = i

# Tints are stored halved, so that they fit into 0..1; the pictures double the light instead.
rows = [(['sedan0', 'sedan1', 'sedan2', 'sedan3', 'van0', 'van1', 'van2', 'coveredcar'], 0), (['truck0', 'truck1', 'truck2', 'busstop', 'booth', 'dump', 'sandbags', 'hedgehog'], -26), (['rock0', 'rock1', 'rock2', 'rock3', 'rock4', 'boulder', 'fallen0', 'fallen1', 'stump', 'logs', 'tyre', 'barrel', 'barrier', 'crate'], -52), (['hut0', 'brick', 'twofloors', 'flats', 'barn', 'ruin0', 'church'], -100), (['panel9', 'panel9b', 'panel5', 'ruin9', 'ruin5', 'shop', 'hangar', 'container0', 'container1', 'container2', 'crane'], -200)]
for names, y in rows:
    x = 0
    for name in names:
        o = bpy.data.objects[name]; half = max(abs(v.co.x) for v in o.data.vertices) + .5; x += half; o.location = (x, y, 0); x += half
    for name in names: bpy.data.objects[name].location.x -= x / 2
scene.render.engine = 'CYCLES'; scene.cycles.device = 'CPU'; scene.render.threads_mode = 'FIXED'; scene.render.threads = 8; scene.cycles.samples = 12; scene.cycles.use_denoising = True; scene.view_settings.view_transform = 'AgX'
bpy.ops.mesh.primitive_plane_add(size=600); g = bpy.data.materials.new('g'); g.use_nodes = True; g.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.10, .13, .04, 1); bpy.context.object.data.materials.append(g)
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); sun.data.energy = 9; sun.data.angle = .02; sun.rotation_euler = (math.radians(50), 0, math.radians(35)); scene.collection.objects.link(sun)
world = bpy.data.worlds.new('sky'); scene.world = world; world.use_nodes = True; world.node_tree.nodes['Background'].inputs[0].default_value = (.45, .58, .75, 1); world.node_tree.nodes['Background'].inputs[1].default_value = 1.5
camera = bpy.data.objects.new('camera', bpy.data.cameras.new('camera')); scene.collection.objects.link(camera); scene.camera = camera
for name, back, height, lens, y in (('cars', 15, 7.5, 30, 0), ('front', 21, 10, 30, -26), ('scans', 17, 8, 30, -52), ('houses', 62, 30, 30, -100), ('town', 95, 42, 30, -200)):
    if len(args) > 2 and args[-1].startswith('only=') and args[-1] != 'only=' + name: continue
    for o in objects: o.hide_render = o.name not in next(names for names, at in rows if at == y)
    camera.location = (0, y - back, height); camera.data.lens = lens; camera.rotation_euler = (Vector((0, y, 1)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 1500, 560; scene.render.filepath = os.path.join(FOLDER, name + '.png'); bpy.ops.render.render(write_still=True)
