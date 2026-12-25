"""Clothes, bodies and gear of the soldiers. Soft things are sculpted as volumes (distance fields turned into a mesh),
hard things are built from the shapes of blender_kit. Metres, facing +Y, right hand at +X, arms spread in the rest pose."""
import bpy, bmesh, math
import numpy as np
import openvdb
from mathutils import Vector, Matrix
from blender_kit import Shape, E

SIDES = (('L', -1), ('R', 1))
DETAIL = 1.      # larger makes coarser volumes: lighter to animate
A = math.radians(35)
J = dict(hips=(0, 0, .97), spine=(0, 0, 1.09), chest=(0, -.01, 1.24), neck=(0, -.015, 1.49), head=(0, -.005, 1.58), top=(0, 0, 1.80))
for s, k in SIDES:
    d = Vector((k * math.sin(A), 0, -math.cos(A))); a = Vector((k * .185, -.01, 1.435))
    J['arm' + s], J['fore' + s], J['hand' + s], J['tip' + s] = a, a + d * .285, a + d * .54, a + d * .64
    J['leg' + s], J['shin' + s], J['foot' + s], J['toe' + s] = Vector((k * .098, 0, .93)), Vector((k * .115, .012, .50)), Vector((k * .122, -.02, .095)), Vector((k * .135, .15, .035))
J = {k: Vector(v) for k, v in J.items()}


# ---- volumes
class Volume:
    def __init__(self, low, high, voxel, seed=0):
        voxel *= DETAIL; self.low, self.voxel = np.array(low, np.float32), voxel
        n = np.ceil((np.array(high) - low) / voxel).astype(int) + 1
        self.p = np.stack(np.meshgrid(*[np.arange(k, dtype=np.float32) * voxel for k in n], indexing='ij'), -1) + self.low
        self.r = np.random.default_rng(seed); self.d = np.full(self.p.shape[:3], 9, np.float32)

    @property
    def x(self): return self.p[..., 0]
    @property
    def y(self): return self.p[..., 1]
    @property
    def z(self): return self.p[..., 2]

    def cone(self, a, b, ra, rb, squash=1.):
        k = np.array((1, 1 / squash, 1), np.float32); p = self.p * k; a = np.array(a, np.float32) * k; b = np.array(b, np.float32) * k; ab = b - a
        t = np.clip(((p - a) @ ab) / max(ab @ ab, 1e-9), 0, 1)
        return (np.linalg.norm(p - a - t[..., None] * ab, axis=-1) - (ra + (rb - ra) * t)) * (squash if squash < 1 else 1)

    def ball(self, c, r):
        r = np.array(r if hasattr(r, '__len__') else (r,) * 3, np.float32); q = (self.p - np.array(c, np.float32)) / r
        k0 = np.linalg.norm(q, axis=-1); return k0 * (k0 - 1) / np.maximum(np.linalg.norm(q / r, axis=-1), 1e-6)

    def box(self, c, size, round_=.01, rot=None):
        q = self.p - np.array(c, np.float32)
        if rot is not None: q = q @ np.array(rot, np.float32)
        q = np.abs(q) - (np.array(size, np.float32) / 2 - round_)
        return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - round_

    def noise(self, scale, octaves=2):
        """Smooth waves from -1 to 1 whose size is about 1/scale."""
        total = 0
        for o in range(octaves):
            for _ in range(5):
                k = self.r.normal(size=3); k = k / np.linalg.norm(k) * scale * 2 ** o * self.r.uniform(3.5, 7)
                total = total + np.sin(self.p @ k.astype(np.float32) + self.r.uniform(0, 6.28)) / 5 * .6 ** o
        return total

    def add(self, d, k=0.): self.d = smin(self.d, d, k); return self
    def cut(self, d, k=0.): self.d = -smin(-self.d, d, k); return self
    def keep(self, d): self.d = np.maximum(self.d, d); return self

    def done(self, name, mat, bones):
        g = openvdb.FloatGrid(9.); g.copyFromArray(self.d.astype(np.float32)); g.transform = openvdb.createLinearTransform(self.voxel)
        points, tris, quads = g.convertToPolygons(0., 0.)
        me = bpy.data.meshes.new(name); me.from_pydata((points + self.low).tolist(), [], tris.tolist() + quads.tolist())
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True); bm.to_mesh(me); bm.free()
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
        return place(name, me, mat, bones)


def smin(a, b, k):
    if k <= 0: return np.minimum(a, b)
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k / 4


LOW = -.024      # the head sits this much lower than it is drawn
def place(name, me, mat, bones):
    if bones in ('head', 'head neck'): me.transform(Matrix.Translation((0, 0, LOW)))
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.clear(); me.materials.append(mat)
    o['bones'] = bones; return o


class Gear(Shape):
    """Hard pieces that follow one bone (or several, blended by distance)."""
    def pack(self, c, s, r=.012, rot=None):
        """A sewn box with rounded edges."""
        m = Matrix.Translation(c) @ (rot.to_4x4() if rot else Matrix()) @ Matrix.Diagonal((*s, 1))
        made = bmesh.ops.create_cube(self.bm, size=1, matrix=m)
        edges = {e for v in made['verts'] for e in v.link_edges}
        bmesh.ops.bevel(self.bm, geom=list(edges), offset=min(r, min(s) * .45), segments=2, profile=.6, affect='EDGES'); return self

    def orb(self, c, r, n=12):
        bmesh.ops.create_uvsphere(self.bm, u_segments=n, v_segments=max(6, n * 2 // 3), radius=1, matrix=Matrix.Translation(c) @ Matrix.Diagonal((*(r if hasattr(r, '__len__') else (r,) * 3), 1))); return self

    def plate(self, points, thick, r=.003, turn=None, at=(0, 0, 0)):
        """A side outline (y, z) with thickness: receivers, stocks, magazines."""
        q = turn or Matrix(((0, 0, 1), (1, 0, 0), (0, 1, 0))); at = Vector(at); lay = [[self.bm.verts.new(at + q @ Vector((a, b, x))) for a, b in points] for x in (-thick / 2, thick / 2)]; n = len(points)
        made = [self.bm.faces.new(lay[0][::-1]), self.bm.faces.new(lay[1])] + [self.bm.faces.new((lay[0][i], lay[0][(i + 1) % n], lay[1][(i + 1) % n], lay[1][i])) for i in range(n)]
        bmesh.ops.recalc_face_normals(self.bm, faces=made); least = min((Vector(points[i]) - Vector(points[i - 1])).length for i in range(n)); bmesh.ops.bevel(self.bm, geom=list({e for f in made for e in f.edges}), offset=min(r, thick * .4, least * .35), segments=2, profile=.6, affect='EDGES', clamp_overlap=True); return self

    def end(self, name, mat, bones):
        o = Shape.done(self, name, mat); o['bones'] = bones
        if bones == 'head': o.data.transform(Matrix.Translation((0, 0, LOW)))
        return o


# ---- the man
def arm_axis(s, t): return J['arm' + s].lerp(J['hand' + s], t)

def uniform(M, seed=1, stout=1., rolled=False):
    """Jacket and trousers apart. Cloth hangs: soft ridges, sharp valleys, deepest where the joints bend."""
    w = stout; ridge = lambda q: 1 - 2 * np.abs(np.sin(q)) ** .7
    v = Volume((-.60, -.24, .86), (.60, .24, 1.57), .0078, seed); n1, n2 = v.noise(5), v.noise(12); w1 = 1 + (w - 1) * .5
    torso = v.cone((0, 0, .95), (0, 0, 1.16), .182 * w, .166 * w, .72)
    torso = smin(torso, v.cone((0, -.002, 1.16), (0, -.008, 1.34), .160 * w, .176 * w1, .66), .05)
    torso = smin(torso, v.cone((-.120, -.012, 1.415), (.120, -.012, 1.415), .056, .056), .05)
    for k in (-1, 1): torso = smin(torso, v.cone((k * .035, -.022, 1.500), (k * .150, -.014, 1.442), .040, .042), .04)      # the slope from the neck
    torso = torso - .006 * np.exp(-((v.z - 1.01) / .08) ** 2) * ridge(v.z * 60 + v.x * 14 + n1 * 2.4) - .0025 * n1
    for s, k in SIDES:
        a, h = np.array(J['arm' + s]), np.array(J['hand' + s]); e = np.array(J['fore' + s])
        arm = smin(v.cone(a, e, .060 * w1, .050 * w1), v.cone(e, a + (h - a) * (.72 if rolled else .97), .049 * w1, .045 if rolled else .036), .03)
        d = ((h - a) / np.linalg.norm(h - a)).astype(np.float32); t = (v.p - a) @ d; side = v.y * 34 * k
        near = 1.0 * np.exp(-((t - .285) / .075) ** 2) + .55 * np.exp(-((t - .08) / .06) ** 2) + .75 * np.exp(-((t - .47) / .055) ** 2) + .22
        arm = arm - near * .0078 * ridge(t * 62 + side + n1 * 2.6) - .0018 * n2
        if rolled: arm = np.minimum(arm, np.maximum(v.cone(a, h, .064, .050), np.abs(t - .375) - .022))
        else: arm = np.minimum(arm, np.maximum(v.cone(a, h, .062, .0395), np.abs(t - .510) - .014))      # cuff
        torso = smin(torso, arm, .026)
    torso = np.maximum(torso, .905 + .010 * n1 - v.z)
    collar = np.maximum(np.abs(v.cone((0, -.020, 1.45), (0, -.010, 1.545), .078, .069)) - .006, np.maximum(v.z - 1.540 + .10 * np.maximum(v.y, 0), 1.45 - v.z))
    v.add(torso); v.add(collar, .012); v.done('jacket', M['shirt'], 'body')
    v = Volume((-.28, -.24, .13), (.28, .24, 1.03), .0080, seed + 40); n1, n2 = v.noise(5), v.noise(12)
    legs = v.cone((0, -.008, .94), (0, -.008, 1.02), .162 * w, .155 * w, .74)
    for s, k in SIDES:
        hip, kn, an = (np.array(J[q + s]) for q in ('leg', 'shin', 'foot'))
        leg = smin(v.cone(hip, kn, .092 * w, .070), v.cone(kn, (an[0], an[1] + .008, .24), .070, .066), .04); leg = smin(leg, v.cone((an[0], an[1] + .006, .255), (an[0], an[1] + .006, .225), .074, .066), .025)      # bloused over the boot
        round_ = (v.y * 26 + (v.x - kn[0]) * 18 * k); near = np.exp(-((v.z - .50) / .085) ** 2) + 1.1 * np.exp(-((v.z - .27) / .07) ** 2) + .7 * np.exp(-((v.z - .88) / .06) ** 2) + .25
        leg = leg - near * .0062 * ridge(v.z * 52 + round_ + n1 * 2.6) - .002 * n2
        x = k * (.098 + .092 * w); leg = smin(leg, v.box((x, -.005, .69), (.034, .140, .185), .014), .012); leg = np.minimum(leg, v.box((x + k * .002, -.005, .772), (.038, .148, .040), .007))
        leg = np.minimum(leg, np.maximum(leg - .0035, np.maximum(np.abs(v.z - .505) - .085, .02 - v.y)))      # second layer on the knee
        legs = smin(legs, leg, .03)
    v.add(legs); v.keep(.135 - v.z); v.done('trousers', M['uniform'], 'body')

def boots(M):
    for s, k in SIDES:
        a, t = np.array(J['foot' + s]), np.array(J['toe' + s]); v = Volume((a[0] - .08, -.12, -.005), (a[0] + .10, .22, .30), .0055, 3)
        v.add(v.cone((a[0], a[1] + .004, .27), (a[0], a[1], .11), .054, .045)); v.add(v.cone((a[0], a[1] - .034, .048), (t[0], t[1] - .012, .040), .040, .038), .03); v.add(v.cone((a[0], .02, .105), (t[0], .10, .055), .036, .031), .03)
        shell = v.d.copy(); front = np.maximum(np.abs(v.x - a[0]) - .016, .015 - v.y); up = v.z - .4 * v.y
        v.d = v.d - .0022 * np.sin(up * 330) * np.clip(1 - np.maximum(front, 0) / .010, 0, 1) * (v.z > .075)      # laces
        v.d = np.minimum(v.d, np.maximum(shell - .0045, np.minimum(np.abs(v.z - .262) - .010, np.maximum(v.z - .075, v.y * -1 + .085))))      # padded top, toe cap
        v.keep(.022 - v.z); v.done('boot', M['boot'], 'shin' + s + ' foot' + s)
        v.d = np.maximum(np.maximum(shell - .0055, v.z - .027), np.maximum(-v.z, np.abs(np.sin(v.y * 130)) ** 4 * .004 - v.z)); v.done('sole', M['rubber'], 'foot' + s)

def helmet(M, cover='uniform', ears=True, nvg=False, band=True, full=False, goggles=False):
    """High cut with a headset, or a full one down over the ears. Both wear a sewn cloth cover."""
    c = (0, -.008, 1.702); v = Volume((-.17, -.19, 1.56), (.17, .18, 1.87), .0050, 9); shell = v.ball(c, (.118, .141, .127)); n, n2 = v.noise(9), v.noise(26); y = v.y
    edge = 1.703 + .008 * np.clip(y / .05, 0, 1) - (.052 if full else .080) * np.clip(((.035 if full else -.045) - y) / .035, 0, 1); inner = -(shell + .015)
    seam = np.exp(-(np.minimum(np.abs(np.abs(v.x) - .052 - .12 * np.maximum(1.80 - v.z, 0) * .3), 1) / .0028) ** 2) + np.exp(-((v.z - 1.752 + .05 * y) / .0028) ** 2)
    v.d = np.maximum(np.maximum(shell - .0028 * n - .0011 * n2 + .0030 * seam, inner), edge - v.z); v.done('helmet', M[cover], 'head')
    v.d = np.maximum(np.maximum(shell - .0050, inner), np.maximum(edge - v.z, v.z - edge - .011)); v.done('rim', M[cover], 'head')
    if not full:
        g = Gear().plate([(-.024, 0), (.024, 0), (.030, .020), (.014, .052), (-.014, .052), (-.030, .020)], .012, .003, Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0))), (0, .128, 1.742)); g.pack((0, .140, 1.765), (.022, .010, .022), .003).end('shroud', M['black'], 'head')
        for k in (-1, 1): Gear().pack((k * .119, -.012, 1.728), (.009, .110, .014), .003).pack((k * .121, .030, 1.722), (.012, .020, .022), .004).pack((k * .121, -.050, 1.718), (.012, .020, .022), .004).end('rail', M['black'], 'head')
    for x, yy, z, q in ((0, -.112, 1.782, (.066, .006, .032)), (-.079, .010, 1.796, (.006, .056, .030))): Gear().pack((x, yy, z), q, .002, E(-38 if yy < -.1 else 0, 0 if yy < -.1 else 47)).end('velcro', M['strap'], 'head')
    if band: v.d = np.maximum(np.maximum(shell - .0062 - .0015 * n, -shell + .0005), np.abs(v.z - 1.752 + .05 * y) - .0095); v.done('helmet band', M['team'], 'head')
    if goggles:
        v.d = np.maximum(np.maximum(shell - .0085, -shell), np.abs(v.z - 1.772 + .10 * y) - .011); v.keep(y - .075); v.done('goggle strap', M['strap'], 'head')
        w = Volume((-.12, .02, 1.70), (.12, .22, 1.84), .0045, 2); q = w.ball((0, .012, 1.765), (.098, .158, .10)); f = np.maximum(np.maximum(q, -(q + .040)), np.maximum(np.abs(w.z - 1.768) - .034 + .5 * w.x ** 2 * 8, .075 - w.y)); w.d = np.maximum(f, -np.maximum(np.maximum(np.abs(w.z - 1.768) - .023, np.abs(w.x) - .070), -(q + .016))); w.done('goggle frame', M['strap'], 'head'); w.d = np.maximum(np.maximum(q + .006, -(q + .012)), np.maximum(np.abs(w.z - 1.768) - .026, .085 - w.y)); w.done('goggle glass', M['glass'], 'head')
    if ears and not full:
        for k in (-1, 1):
            Gear().pack((k * .103, -.004, 1.657), (.034, .064, .084), .016).end('ear cup', M['ear'], 'head'); Gear().pack((k * .122, -.004, 1.657), (.010, .046, .062), .005).end('ear shell', M['black'], 'head'); Gear().beam((k * .118, -.010, 1.690), (k * .120, -.012, 1.728), .008, .014, .008, .012).end('ear arm', M['black'], 'head')
        Gear().pipe([(.112, .03, 1.632), (.090, .085, 1.600), (.052, .106, 1.600)], .0030, 6).orb((.046, .108, 1.600), (.010, .007, .007), 10).end('mike', M['black'], 'head')
    for k in (-1, 1): Gear().pipe([(k * .100, .045, 1.712), (k * .082, .050, 1.62), (k * .035, .070, 1.560), (0, .076, 1.552)], .0045, 5).pipe([(k * .100, -.055, 1.70), (k * .082, .043, 1.622)], .004, 5).end('strap', M['strap'], 'head')
    if nvg:
        g = Gear().pack((0, .146, 1.795), (.026, .030, .036), .006).pack((0, .150, 1.822), (.070, .022, .018), .005)
        for k in (-1, 1): g.cyl((k * .034, .118, 1.846), (k * .034, .165, 1.852), .019, .021, 16).cyl((k * .034, .165, 1.852), (k * .034, .205, 1.857), .024, .025, 16)
        g.end('night vision', M['black'], 'head')

def molle(g, c, wide, rows, step=.026, h=.017, y=1, count=None):
    """Rows of webbing sewn down every few centimetres."""
    n = count or max(2, round(wide / .038)); q = wide / n
    for r in range(rows):
        for i in range(n): g.pack((c[0] + (i - (n - 1) / 2) * q, c[1], c[2] - r * step), (q - .0035, .0050, h), .0018)
    return g

def ak_magazine(g, c, lean=0, size=1., turn=0):
    """The upper part of a curved magazine standing in a pouch."""
    m = Matrix.Rotation(math.radians(turn), 3, 'Z'); return g.plate([(-.030 * size, -.05), (.030 * size, -.05), (.026 * size, .030), (.018 * size, .056), (-.036 * size, .064), (-.032 * size, .03)], .024, .003, m @ Matrix(((0, 0, 1), (1, 0, 0), (0, 1, 0))) if turn else Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0))), c)

def vest(M, pouches='rifle', radio=True, armour=False, stout=1.):
    w = stout; w1 = 1 + (w - 1) * .5; v = Volume((-.30, -.27, .98), (.30, .27, 1.55), .0068, 12); n, n2 = v.noise(6), v.noise(18); f, b = .128 * w, -.146 * w
    body = v.cone((0, 0, 1.05), (0, 0, 1.16), .172 * w, .172 * w, .72); body = smin(body, v.cone((0, -.004, 1.16), (0, -.008, 1.36), .170 * w, .186 * w1, .70), .05)
    v.add(np.maximum(body - .017 - .002 * n, np.abs(v.z - 1.165) - .078))
    front = v.box((0, f, 1.262), (.292, .058, .345), .022); front = np.maximum(front, np.abs(v.x) * .80 + v.z - 1.512); back = v.box((0, b, 1.270), (.300, .056, .360), .022); back = np.maximum(back, np.abs(v.x) * .75 + v.z - 1.528)
    v.add(front, .012); v.add(back, .012); top = 1.496 + .10 * (w - 1)
    for k in (-1, 1):
        for a, c in (((k * .092, f + .004, 1.385), (k * .100, .044, top)), ((k * .100, .044, top), (k * .100, -.064, top + .002)), ((k * .100, -.064, top + .002), (k * .092, b, 1.395))): v.add(np.maximum(v.cone(a, c, .030, .030), np.abs(v.x - k * .097) - .030), .010)
    v.d -= .0022 * n + .0008 * n2; v.done('plate carrier', M['vest'], 'chest spine'); y = f + .032
    g = Gear(); molle(g, (0, y, 1.372), .160, 1); molle(g, (0, y + .001, 1.345), .228, 6); molle(g, (0, b - .031, 1.400), .230, 10, .028)
    for k in (-1, 1):
        for r in range(4): g.pack((k * (.176 * w + .015), -.004, 1.215 - r * .030), (.005, .150, .018), .0018)
        g.pack((k * .098, .060, top - .006), (.030, .012, .050), .004, E(55))
    g.end('webbing', M['vest'], 'chest spine'); p = y + .022
    # Drag handle and a hose along the shoulder.
    Gear().pipe([(-.045, b - .02, 1.452), (-.035, b - .045, 1.475), (.035, b - .045, 1.475), (.045, b - .02, 1.452)], .008, 6).end('drag handle', M['strap'], 'chest'); Gear().pipe([(.098, .050, top + .030), (.080, f + .02, 1.40), (.055, y + .008, 1.33)], .0055, 6).pack((.055, y + .012, 1.318), (.030, .016, .045), .005).end('talk button', M['black'], 'chest')
    if pouches in ('rifle', 'command'):
        slots = (-.086, 0, .086) if pouches == 'rifle' else (-.086, .086)
        for i, x in enumerate(slots):
            g = Gear().pack((x, p, 1.150), (.078, .044, .118), .010).pack((x, p + .020, 1.120), (.060, .010, .046), .006); g.end('pouch', M['pouch'], 'chest'); q = Gear(); ak_magazine(q, (x, p + .004, 1.222)); ak_magazine(q, (x, p - .016, 1.228)) if i != 1 else None; q.end('magazine', M['bakelite'] if i == 1 and pouches == 'rifle' else M['black'], 'chest')
            Gear().pipe([(x - .030, p + .018, 1.205), (x, p + .026, 1.268), (x + .030, p + .018, 1.205)], .0028, 5).end('bungee', M['strap'], 'chest')
        if pouches == 'command': Gear().pack((0, y + .014, 1.300), (.176, .018, .112), .006, E(-14)).end('tablet case', M['black'], 'chest'); Gear().pack((0, y + .0245, 1.302), (.150, .003, .088), .001, E(-14)).end('screen', M['screen'], 'chest')
    elif pouches == 'gunner':
        for i in (-1, 1): Gear().pack((i * .076, p + .014, 1.150), (.138, .078, .150), .014).end('box pouch', M['pouch'], 'chest'); Gear().pack((i * .076, p + .018, 1.222), (.143, .084, .030), .008).pack((i * .076, p + .058, 1.200), (.026, .006, .070), .002).end('flap', M['vest'], 'chest')
    elif pouches == 'medic':
        Gear().pack((0, p + .010, 1.165), (.220, .064, .145), .016).pack((0, p + .012, 1.225), (.226, .070, .030), .008).end('kit', M['pouch'], 'chest'); Gear().pack((0, p + .044, 1.160), (.050, .004, .016), .001).pack((0, p + .044, 1.160), (.016, .004, .050), .001).end('cross', M['cross'], 'chest')
        for i, x in enumerate((-.075, -.045, .060)): Gear().cyl((x, p + .008, 1.255), (x, p + .008, 1.330), .010, n=10).end('tourniquet', M['black'], 'chest')
    Gear().pack((.062, y + .006, 1.398), (.078, .006, .026), .002).end('name', M['strap'], 'chest'); Gear().pack((-.058, y + .006, 1.406), (.054, .004, .0165), .001).end('flag blue', M['blue'], 'chest'); Gear().pack((-.058, y + .006, 1.3895), (.054, .004, .0165), .001).end('flag yellow', M['yellow'], 'chest')
    # Tourniquet under rubber bands, always within reach.
    Gear().cyl((-.035, y + .012, 1.360), (.045, y + .012, 1.360), .0095, n=10).end('tourniquet', M['black'], 'chest'); Gear().pack((.050, y + .012, 1.360), (.016, .016, .021), .003).end('tourniquet tip', M['orange'], 'chest')
    if radio:
        x = -.176 * w - .030; Gear().pack((x, .072, 1.235), (.046, .066, .135), .010).end('radio pouch', M['pouch'], 'chest'); Gear().pack((x, .072, 1.318), (.034, .046, .066), .005).cyl((x + .006, .060, 1.35), (x + .006, .060, 1.366), .008, n=10).end('radio', M['black'], 'chest'); Gear().pipe([(x - .006, .082, 1.35), (x - .012, .078, 1.40), (x - .022, .050, 1.53), (x - .040, .010, 1.66)], .0036, 6).end('antenna', M['black'], 'chest')
        for i in (-1, 1): Gear().cyl((-x, .070 + i * .034, 1.150), (-x, .070 + i * .034, 1.215), .027, n=14).cyl((-x, .070 + i * .034, 1.215), (-x, .070 + i * .034, 1.245), .010, n=8).end('grenade', M['greenmetal'], 'chest'); Gear().pack((-x, .070 + i * .034, 1.165), (.062, .062, .070), .012).end('grenade pouch', M['pouch'], 'chest')
    Gear().pack((.176 * w + .040, -.070, 1.130), (.070, .115, .120), .016).pack((.176 * w + .077, -.070, 1.140), (.006, .030, .110), .002).end('first aid', M['pouch'], 'spine chest')
    v = Volume((-.27, -.22, .90), (.27, .22, 1.06), .0075, 2); v.d = np.maximum(v.cone((0, -.005, .93), (0, -.005, 1.04), .190 * w, .184 * w, .76), np.abs(v.z - .985) - .024); v.done('belt', M['strap'], 'hips')
    Gear().pack((0, .152 * w, .985), (.052, .014, .044), .004).end('buckle', M['black'], 'hips')
    for x, yy, s, m in ((.180, .070, (.052, .080, .115), 'pouch'), (-.150, -.105, (.075, .070, .125), 'pouch'), (.030, -.168, (.150, .055, .105), 'vest')):
        Gear().pack((x * w, yy, .950), s, .013).pack((x * w, yy, .950 + s[2] * .40), (s[0] + .006, s[1] + .006, .026), .007).end('belt pouch', M[m], 'hips')
    # A knife on the left, an empty bag for used magazines behind the right hip.
    Gear().beam((-.196 * w, .040, .955), (-.205 * w, .036, .770), .012, .040, .010, .026).beam((-.194 * w, .040, 1.050), (-.196 * w, .040, .955), .018, .024, .018, .028).end('knife', M['black'], 'hips')
    d = Volume((.10, -.24, .72), (.26, -.06, 1.0), .0075, 8); d.d = d.box((.172 * w, -.145, .870), (.085, .115, .170), .035) - .006 * d.noise(16) + .10 * np.maximum(d.z - .92, 0); d.done('dump bag', M['black'], 'hips')
    if armour:
        for s, k in SIDES:
            c = arm_axis(s, .20); g = Volume(np.array(c) - .13, np.array(c) + .13, .0065, 3); a, e = np.array(arm_axis(s, -.05)), np.array(arm_axis(s, .36)); d = g.cone(a, e, .068, .074) - .002 * g.noise(12); g.d = np.maximum(np.maximum(d, -(d + .016)), (g.p - np.array(c)) @ np.array((-k * math.cos(A), 0, -math.sin(A)), np.float32) - .025); g.done('shoulder armour', M['vest'], 'arm' + s)
        g = Volume((-.13, .06, .74), (.13, .24, .97), .0065, 3); g.d = np.maximum(g.box((0, .160, .87), (.185, .030, .19), .013) - .002 * g.noise(14), np.abs(g.x) * .8 - (g.z - .74)); g.done('groin armour', M['vest'], 'hips'); molle(Gear(), (0, .178, .925), .150, 3).end('webbing', M['vest'], 'hips')

def sling(M, stout=1.):
    """The strap of the weapon goes over the left shoulder and around the back."""
    w = stout; p = [(.075, .185 * w, 1.215), (.010, .182 * w, 1.300), (-.070, .166 * w, 1.420), (-.112, .060, 1.512 + .1 * (w - 1)), (-.105, -.060, 1.515 + .1 * (w - 1)), (-.050, -.190 * w, 1.400), (.080, -.192 * w, 1.260), (.185 * w, -.090, 1.150)]; g = Gear()
    for a, b in zip(p, p[1:]): g.beam(a, b, .026, .005, .026, .005)
    g.end('sling', M['strap'], 'chest')

def backpack(M, size=(.27, .15, .40), y=-.262, z=1.26, medic=False, roll=False):
    v = Volume((-.24, -.42, .94), (.24, -.14, 1.60), .0072, 21); n, n2 = v.noise(6), v.noise(16); s = size; d = v.box((0, y, z), s, .050); d = smin(d, v.box((0, y - s[1] * .50, z - .06), (s[0] * .78, .080, s[2] * .52), .030), .010)
    for k in (-1, 1): d = smin(d, v.box((k * s[0] * .54, y, z - .07), (.055, .110, .21), .024), .008)
    v.d = d - .0055 * n - .0020 * n2; v.done('backpack', M['pack'], 'chest'); g = Gear()
    for k in (-1, 1): g.pack((k * s[0] * .30, y - .010, z), (.024, s[1] + .012, s[2] + .014), .004).pack((k * s[0] * .30, y - s[1] * .5 - .046, z - .06), (.024, .010, s[2] * .54), .003).pipe([(k * .080, y - s[1] * .5, z - s[2] * .5 + .01), (k * .085, y - s[1] * .5 - .01, z - s[2] * .5 - .09)], .006, 4)
    molle(g, (0, y - s[1] * .5 - .044, z + .015), s[0] * .66, 4, .032); g.pipe([(-.04, y + .02, z + s[2] * .5), (-.03, y + .02, z + s[2] * .5 + .03), (.03, y + .02, z + s[2] * .5 + .03), (.04, y + .02, z + s[2] * .5)], .007, 6); g.end('pack straps', M['strap'], 'chest'); q = y - s[1] * .5 - .050
    if medic: Gear().pack((0, q, z - .06), (.115, .006, .115), .002).end('patch', M['white'], 'chest'); Gear().pack((0, q - .004, z - .06), (.088, .005, .027), .001).pack((0, q - .004, z - .06), (.027, .005, .088), .001).end('cross', M['cross'], 'chest')
    if roll:
        a, c = Vector((.165, y - .03, z - .20)), Vector((.115, y - .05, z + .33)); g = Gear()
        for r in (.058, .046, .033, .020): g.cyl(a, c.lerp(a, -.004 * (.058 - r) / .012), r, n=22)
        g.end('mat', M['mat'], 'chest'); [Gear().hoop(a.lerp(c, t), (c - a).normalized(), .060, .006, 20).end('mat strap', M['strap'], 'chest') for t in (.22, .75)]


# ---- things in the hands. Zero is the pistol grip, +Y is the muzzle; returns where the left hand goes.
def weapon(M, kind):
    B, S_, W = M['black'], M['steel'], M['wood']; end = lambda g, n, m: g.end(n, m, 'weapon')
    def grip(m, back=.045, long=.095): end(Gear().plate([(.022, .030), (.012, -.030), (-.012, -.015 - long * .7), (-.052, -.015 - long * .7 + .006), (-.034, -.010), (-.026, .030)], .029, .008), 'grip', m)
    def trigger(y=.045): end(Gear().pipe([(0, y - .022, .026), (0, y - .014, .000), (0, y + .030, .000), (0, y + .040, .026)], .0030, 5).beam((0, y + .010, .028), (0, y + .004, .006), .006, .008, .005, .005), 'trigger', S_)
    def curved(y, z, long, bend, wide, thick, ribs, m, steps=6):
        """A curved magazine with ribs."""
        g = Gear(); r = []; ang = 0; p = Vector((0, y, z))
        for i in range(steps + 1):
            f = Vector((0, math.cos(ang), math.sin(ang))); r.append((p + f * wide / 2, p - f * wide / 2)); d = Vector((0, math.sin(ang), -math.cos(ang))); p = p + d * long / steps; ang += math.radians(bend) / steps
        side = [q[0] for q in r] + [q[1] for q in reversed(r)]; g.plate([(q.y, q.z) for q in side], thick, .003)
        for i in range(1, steps):
            if ribs: a, c = r[i]; g.beam(a.lerp(c, .12), a.lerp(c, .88), thick + .004, .005, thick + .004, .005)
        a, c = r[-1]; g.beam(a.lerp(c, -.05), a.lerp(c, 1.05), thick + .005, .010, thick + .005, .010); end(g, 'magazine', m)
    def rail(g, y0, y1, z, x=0., side=0, tooth=.0105):
        up = Vector((side, 0, 0)) if side else Vector((0, 0, 1)); c = Vector((x, (y0 + y1) / 2, z)); s = (.006, y1 - y0, .015) if side else (.015, y1 - y0, .006); g.box(c, s); n = int((y1 - y0) / tooth)
        for i in range(n): q = Vector((x, y0 + (i + .5) * tooth, z)) + up * .0045; g.box(q, (.005, tooth * .52, .021) if side else (.021, tooth * .52, .005))
        return g
    def red_dot(y, z): end(Gear().pack((0, y, z + .010), (.030, .062, .016), .004).cyl((0, y - .034, z + .040), (0, y + .034, z + .040), .0205, n=20).cyl((0, y + .034, z + .040), (0, y + .040, z + .040), .0225, n=20).cyl((0, y - .040, z + .040), (0, y - .034, z + .040), .0225, n=20).cyl((.018, y, z + .040), (.032, y, z + .040), .009, n=12), 'optic', B); end(Gear().cyl((0, y - .0405, z + .040), (0, y + .0405, z + .040), .0175, n=18), 'lens', M['glass'])
    if kind == 'ak':
        end(Gear().plate([(-.030, .030), (-.030, .072), (-.020, .080), (.205, .080), (.205, .030)], .034, .004).plate([(.075, .034), (.148, .034), (.148, .020), (.080, .024)], .036, .003), 'receiver', B); end(Gear().plate([(-.018, .078), (-.012, .100), (.000, .104), (.150, .104), (.160, .096), (.160, .078)], .031, .008).pack((0, .070, .1045), (.012, .140, .004), .001), 'cover', B)
        g = Gear().cyl((0, .20, .060), (0, .600, .060), .0078, n=14).cyl((0, .185, .094), (0, .375, .094), .0105, n=14).plate([(.365, .050), (.365, .104), (.385, .104), (.400, .070), (.400, .050)], .022, .004).plate([(.545, .045), (.545, .074), (.553, .112), (.566, .112), (.576, .074), (.576, .045)], .016, .003).pipe([(0, .558, .106), (0, .558, .122)], .0022, 5)
        g.pipe([(-.007, .560, .108), (-.0085, .560, .124)], .002, 4).pipe([(.007, .560, .108), (.0085, .560, .124)], .002, 4).cyl((0, .592, .060), (0, .618, .060), .0112, n=16).cyl((0, .618, .060), (0, .662, .060), .0125, n=16).cyl((0, .626, .060), (0, .632, .060), .0136, n=16).cyl((0, .646, .060), (0, .652, .060), .0136, n=16).cyl((0, .385, .0485), (0, .570, .0485), .0028, n=8); end(g, 'barrel', S_)
        end(Gear().plate([(.165, .078), (.165, .110), (.190, .116), (.205, .104), (.205, .078)], .026, .003).pack((0, .150, .112), (.012, .045, .006), .002).pipe([(.017, .060, .083), (.040, .064, .086)], .0045, 8).beam((.019, .020, .066), (.019, .090, .058), .003, .010, .003, .016), 'sights', S_)
        g = Gear().plate([(.205, .034), (.205, .080), (.355, .078), (.360, .046), (.345, .036)], .044, .010).plate([(.208, .082), (.208, .108), (.345, .106), (.345, .082)], .030, .009)
        for i in range(5): g.pack((0, .235 + i * .024, .058), (.0465, .008, .022), .003)
        end(g, 'handguard', B); end(Gear().plate([(-.028, .038), (-.028, .074), (-.200, .070), (-.262, .072), (-.270, -.050), (-.246, -.054), (-.130, .018)], .030, .008).pack((0, -.268, .010), (.032, .010, .120), .004).plate([(-.10, .040), (-.10, .058), (-.21, .056), (-.215, .010)], .034, .003), 'stock', B)
        grip(B); trigger(); curved(.112, .034, .178, 36, .058, .023, True, M['bakelite']); end(rail(Gear(), -.005, .145, .108), 'rail', B); red_dot(.075, .112); end(Gear().cyl((.032, .290, .070), (.032, .370, .070), .012, n=14).cyl((.032, .365, .070), (.032, .388, .070), .016, n=14), 'lamp', B); return (0, .275, .036)
    if kind == 'ar':
        end(Gear().plate([(-.032, .030), (-.032, .064), (.140, .064), (.140, .010), (.075, .010), (.070, .030)], .026, .005).plate([(-.030, .064), (-.030, .092), (.145, .092), (.150, .064)], .030, .005).cyl((.016, .012, .072), (.026, .004, .072), .007, n=10).pack((.0155, .070, .074), (.003, .055, .014), .001), 'receiver', B); g = rail(Gear(), -.025, .400, .094); end(rail(g, .29, .385, .068, .022, 1), 'rail', B)
        g = Gear().plate([(.150, .040), (.150, .090), (.405, .090), (.405, .040)], .040, .010)
        for i in range(6): g.pack((0, .185 + i * .036, .066), (.0425, .024, .008), .003)
        end(g, 'handguard', M['tan']); end(Gear().cyl((0, .39, .066), (0, .455, .066), .0088, n=14).cyl((0, .445, .066), (0, .600, .066), .0185, n=20).cyl((0, .452, .066), (0, .462, .066), .0200, n=20).cyl((0, .585, .066), (0, .594, .066), .0195, n=20), 'barrel', S_)
        grip(M['tan']); trigger(); end(Gear().cyl((0, -.03, .066), (0, -.215, .066), .0145, n=14), 'tube', B); end(Gear().plate([(-.115, .046), (-.115, .086), (-.225, .086), (-.235, -.040), (-.215, -.044), (-.170, .034)], .034, .007).pack((0, -.232, .022), (.036, .010, .125), .004), 'stock', M['tan'])
        curved(.107, .018, .165, 16, .060, .024, True, B); red_dot(.085, .100); end(Gear().pack((0, .345, .114), (.052, .072, .024), .005).cyl((-.014, .38, .116), (-.014, .386, .116), .007, n=10).cyl((.014, .38, .116), (.014, .386, .116), .007, n=10), 'laser', M['tan']); end(Gear().plate([(.275, .040), (.310, .040), (.300, -.036), (.278, -.036)], .026, .008), 'fore grip', B); return (0, .285, .024)
    if kind == 'malyuk':
        # By the photo: sloping rear cover, angular butt, a row of vents, a loop around the grip.
        end(Gear().plate([(-.300, .004), (-.305, .096), (-.250, .112), (-.120, .118), (.090, .104), (.180, .100), (.180, .044), (.050, .034), (-.060, .034), (-.150, .030), (-.215, -.006)], .044, .007).plate([(-.290, -.040), (-.300, .040), (-.200, .036), (-.225, -.010)], .040, .006), 'body', B); end(Gear().plate([(-.303, -.046), (-.312, .092), (-.298, .098), (-.288, -.040)], .048, .005), 'butt', M['rubber']); end(Gear().plate([(.090, .040), (.090, .102), (.285, .100), (.300, .080), (.290, .040)], .052, .010), 'fore end', B); g = Gear()
        for i in range(8): [g.pack((k * .0262, .110 + i * .022, .088), (.003, .013, .008), .001) for k in (-1, 1)]
        for i in range(6): [g.pack((k * .0265, .130 + i * .012, .058), (.003, .005, .020), .001, E(25)) for k in (-1, 1)]
        for q in ((-.10, .088), (-.17, .060), (-.06, .058), (-.24, .080)): g.cyl((-.0232, *q), (.0232, *q), .005, n=10)
        end(g, 'vents', S_); end(rail(Gear(), -.080, .285, .112), 'rail', B); grip(B, long=.105); end(Gear().pipe([(0, -.040, -.080), (0, .030, -.086), (0, .062, -.060), (0, .074, .034)], .0060, 6).beam((0, .046, .032), (0, .040, .004), .008, .012, .006, .006), 'loop', B)
        curved(-.118, .036, .185, 40, .066, .027, True, B); end(Gear().cyl((0, .29, .070), (0, .345, .070), .011, n=14).cyl((0, .335, .070), (0, .515, .070), .0225, n=24).cyl((0, .340, .070), (0, .366, .070), .0240, n=24).cyl((0, .500, .070), (0, .512, .070), .0235, n=24), 'silencer', S_)
        g = Gear().cyl((0, .235, .040), (0, .235, -.060), .0135, n=14); [g.cyl((0, .235, .022 - i * .015), (0, .235, .015 - i * .015), .0155, n=14) for i in range(5)]; end(g, 'fore grip', B); red_dot(.110, .112); end(Gear().cyl((0, -.010, .152), (0, .050, .152), .017, n=18).cyl((0, -.016, .152), (0, .000, .152), .020, n=18).pack((0, .020, .127), (.022, .034, .026), .004), 'magnifier', B); end(Gear().cyl((.034, .200, .072), (.034, .285, .072), .012, n=14).cyl((.034, .280, .072), (.034, .302, .072), .0155, n=14), 'lamp', B); return (0, .205, .030)
    if kind == 'pkm':
        end(Gear().plate([(-.050, .020), (-.050, .076), (.275, .076), (.290, .030), (.250, .016)], .050, .005), 'receiver', B); end(Gear().plate([(-.045, .078), (-.035, .098), (.060, .112), (.200, .112), (.225, .080)], .056, .007).plate([(.060, .074), (.060, .096), (.180, .096), (.180, .074)], .090, .005).cyl((.030, .060, .050), (.052, .056, .050), .006, n=10), 'cover', B)
        g = Gear().cyl((0, .27, .070), (0, .800, .070), .0105, n=16).cyl((0, .275, .036), (0, .610, .036), .0100, n=14).plate([(.590, .022), (.590, .088), (.625, .088), (.635, .050), (.625, .022)], .026, .005).cyl((0, .790, .070), (0, .815, .070), .013, n=16).cyl((0, .815, .070), (0, .895, .070), .0125, .0185, 16).plate([(.735, .076), (.741, .125), (.750, .125), (.760, .076)], .010, .002)
        for i in range(6): g.beam((-.0062 + .0124 * (i % 2), .34, .0795 - .019 * (i // 2 % 2)), (-.0062 + .0124 * (i % 2), .58, .0795 - .019 * (i // 2 % 2)), .004, .004, .004, .004)
        end(g, 'barrel', S_); end(Gear().pack((0, .175, .114), (.022, .060, .010), .003).pipe([(0, .160, .117), (0, .160, .138)], .0028, 5), 'rear sight', S_); end(Gear().pipe([(0, .300, .080), (0, .292, .120), (0, .305, .150)], .0065, 8).cyl((0, .305, .152), (0, .415, .152), .0125, n=14), 'handle', B)
        grip(M['bakelite']); trigger(); end(Gear().plate([(-.045, .072), (-.045, .040), (-.105, .028), (-.215, .000), (-.262, -.050), (-.290, -.050), (-.292, .064), (-.270, .072)], .036, .008), 'stock', M['bakelite']); end(Gear().plate([(-.125, .052), (-.140, .036), (-.225, .012), (-.250, .010), (-.250, .054)], .0385, .003), 'stock opening', S_)
        end(Gear().pack((.004, .135, -.060), (.098, .185, .130), .010).pack((.004, .135, .008), (.104, .192, .012), .004).pack((.004, .040, -.050), (.040, .008, .050), .002), 'ammunition box', M['greenmetal']); g = Gear(); [g.cyl((.050 - .004 * i, .100, .004 + i * .013), (.050 - .004 * i, .165, .004 + i * .013), .0055, n=8) for i in range(6)]; end(g, 'belt', M['brass'])
        end(Gear().beam((-.024, .600, .026), (-.030, .330, .010), .012, .010, .010, .010).beam((.024, .600, .026), (.030, .330, .010), .012, .010, .010, .010).pack((-.030, .325, .010), (.018, .030, .008), .002).pack((.030, .325, .010), (.018, .030, .008), .002), 'bipod', S_); return (0, .290, .008)
    if kind == 'sniper':
        end(Gear().plate([(-.060, .020), (-.050, .072), (.330, .072), (.350, .048), (.330, .028), (.150, .012), (.060, .024)], .046, .010).plate([(-.050, .030), (-.050, .066), (-.140, .066), (-.140, .040)], .032, .006).plate([(-.135, .030), (-.135, .096), (-.255, .100), (-.265, -.045), (-.235, -.045), (-.190, .010)], .038, .008).pack((0, -.272, .025), (.040, .014, .140), .005), 'chassis', M['tan']); end(Gear().plate([(-.055, .070), (-.055, .096), (.180, .096), (.190, .070)], .034, .009).cyl((.016, -.030, .080), (.060, -.044, .060), .0055, n=10).orb((.064, -.046, .058), .011, 12), 'action', B); end(rail(Gear(), -.05, .20, .100), 'rail', B)
        end(Gear().cyl((0, .180, .082), (0, .760, .082), .0140, .0110, 16).cyl((0, .745, .082), (0, .920, .082), .0215, n=22).cyl((0, .75, .082), (0, .765, .082), .0230, n=22), 'barrel', B); grip(B); trigger(); curved(.120, .018, .085, 0, .080, .026, False, B, 2)
        end(Gear().cyl((0, -.045, .150), (0, .235, .150), .0165, n=18).cyl((0, .200, .150), (0, .240, .150), .0165, .029, 22).cyl((0, .240, .150), (0, .345, .150), .029, n=22).cyl((0, -.105, .150), (0, -.045, .150), .0225, n=20).cyl((0, .07, .150), (0, .07, .184), .0135, n=14).cyl((0, .07, .150), (.034, .07, .150), .0135, n=14).pack((0, .010, .125), (.028, .022, .042), .004).pack((0, .150, .125), (.028, .022, .042), .004), 'scope', B); end(Gear().cyl((0, .3445, .150), (0, .3455, .150), .026, n=22), 'lens', M['glass'])
        end(Gear().beam((-.018, .345, .030), (-.024, .160, .008), .011, .011, .010, .010).beam((.018, .345, .030), (.024, .160, .008), .011, .011, .010, .010).pack((0, .340, .028), (.050, .030, .020), .004), 'bipod', S_); g = Gear(); [g.hoop((0, y, .082), (0, 1, 0), .017 + .003 * (i % 2), .006, 10) for i, y in enumerate(np.linspace(.42, .70, 11))]; end(g, 'wrap', M['rags']); return (0, .270, .014)
    # A control pad of an FPV drone held with both hands.
    end(Gear().pack((0, 0, 0), (.175, .105, .045), .016).pack((-.062, -.052, .0), (.050, .060, .042), .014).pack((.062, -.052, .0), (.050, .060, .042), .014), 'pad', B)
    g = Gear(); [g.cyl((k * .048, .010, .020), (k * .048, .010, .050), .006, n=8).orb((k * .048, .010, .052), .010, 10) for k in (-1, 1)]; end(g, 'sticks', S_); end(Gear().pack((0, -.028, .024), (.060, .026, .003), .001), 'screen', M['screen'])
    end(Gear().cyl((-.05, .050, .012), (-.07, .125, .075), .006, n=8).cyl((.05, .050, .012), (.07, .125, .075), .006, n=8), 'antennas', B); return None

def launcher(M):
    """The RPG-7 across the back with a loaded round."""
    a, b = Vector((-.33, -.235, .985)), Vector((.255, -.235, 1.600)); d = (b - a).normalized(); at = lambda t: a + d * t; L = (b - a).length; side = Vector((0, -1, 0)); down = d.cross(side)
    Gear().cyl(at(0), at(L), .0225, n=22).cyl(at(0), at(.09), .046, .0225, 22).cyl(at(L - .02), at(L), .026, n=22).cyl(at(.12), at(.15), .028, n=22).end('tube', M['steel'], 'chest'); Gear().cyl(at(.24), at(.47), .036, n=22).cyl(at(.23), at(.245), .038, n=22).cyl(at(.465), at(.48), .038, n=22).end('heat guard', M['redwood'], 'chest')
    for t in (.52, .63): Gear().beam(at(t) + down * .02, at(t - .025) + down * .12, .026, .036, .024, .030).end('grip', M['black'], 'chest')
    Gear().cyl(at(.50) + side * .055, at(.62) + side * .055, .020, n=16).beam(at(.55) + side * .02, at(.55) + side * .055, .03, .03, .03, .03).end('sight', M['black'], 'chest')
    Gear().cyl(at(L), at(L + .07), .020, .0425, 22).cyl(at(L + .07), at(L + .12), .0425, n=22).cyl(at(L + .12), at(L + .29), .0425, .011, 22).end('round', M['greenmetal'], 'chest'); Gear().cyl(at(L + .29), at(L + .335), .010, .006, 12).end('fuse', M['steel'], 'chest')


def hands(M, bare=False):
    """Hands half closed, ready to hold something. Palm looks at the body, fingers curl towards it."""
    for s, k in SIDES:
        w = J['hand' + s]; d = (J['tip' + s] - w).normalized(); palm = Vector((-k, 0, 0)); palm = (palm - d * palm.dot(d)).normalized(); side = Vector((0, 1, 0))   # thumb side looks forward
        P = lambda along, out, across: np.array(w + d * along + palm * out + side * across)
        c = np.array(w + d * .05); v = Volume(c - .115, c + .115, .0042, 5)
        v.add(v.cone(P(-.045, 0, 0), P(.01, 0, 0), .034, .029)); v.add(v.cone(P(.015, 0, .012), P(.075, .004, .022), .021, .019), .015); v.add(v.cone(P(.015, 0, -.012), P(.072, .004, -.024), .021, .018), .015)
        for i, across in enumerate((.030, .010, -.010, -.029)):
            n = .032 - .003 * (i == 3)
            v.add(v.cone(P(.080, .004, across), P(.092, .034, across), .0115, .0105), .006); v.add(v.cone(P(.092, .034, across), P(.066, .050, across), .0105, .0095), .005)
        v.add(v.cone(P(.020, .006, .030), P(.045, .026, .046), .014, .012), .012); v.add(v.cone(P(.045, .026, .046), P(.070, .046, .036), .012, .010), .006)
        v.done('hand', M['skin' if bare else 'glove'], 'hand' + s)

def head(M, beard=0, mask=False, glasses=False, paint=False, seed=1):
    v = Volume((-.12, -.13, 1.46), (.12, .15, 1.80), .0031, seed); r = v.r
    wide = r.uniform(.94, 1.06); jaw = r.uniform(.93, 1.08); nose = r.uniform(.85, 1.25)
    v.add(v.ball((0, -.006, 1.692), (.078 * wide, .098, .092))); v.add(v.ball((0, .030, 1.628), (.060 * jaw, .068, .074)), .03)
    v.add(v.cone((0, -.018, 1.45), (0, -.010, 1.60), .062, .056), .03); v.add(v.cone((-.012, .080, 1.576), (.012, .080, 1.576), .017, .017), .025)
    v.add(v.cone((-.034, .083, 1.690), (.034, .083, 1.690), .011, .011), .018)
    for k in (-1, 1): v.add(v.ball((k * .043, .062, 1.645), .021), .022); v.cut(v.ball((k * .031, .101, 1.671), (.0155, .012, .0085)), .012)
    v.add(v.cone((0, .090, 1.680), (0, .104 + .005 * nose, 1.645), .007, .0115), .012)
    for k in (-1, 1): v.add(v.ball((k * .010, .099, 1.641), .0075), .006); v.add(v.ball((k * .080 * wide, -.006, 1.660), (.010, .018, .030)), .008)
    v.add(v.cone((-.017, .0915, 1.6135), (.017, .0915, 1.6135), .0072, .0072), .006); v.add(v.cone((-.014, .0905, 1.6035), (.014, .0905, 1.6035), .0080, .0080), .006); v.cut(v.cone((-.020, .0995, 1.6085), (.020, .0995, 1.6085), .0030, .0030), .003)
    for k in (-1, 1):
        # Lids: a shell over the eye, open in a narrow slit.
        c = (k * .031, .0785, 1.671); lid = np.maximum(np.maximum(v.ball(c, .0150), .0112 - np.linalg.norm(v.p - np.array(c, np.float32), axis=-1)), np.where(v.z > 1.671, 1.6735 - v.z, v.z - 1.6665)); v.add(lid, .004)
    face = v.d.copy(); v.done('face', M['skin'], 'head neck')
    for k in (-1, 1):
        Gear().orb((k * .031, .0785, 1.671), .0125, 16).end('eye', M['eye'], 'head'); Gear().orb((k * .031, .0880, 1.6705), (.0060, .0036, .0060), 12).end('iris', M['iris'], 'head')
    if beard:
        v.d = face - .004 - beard * (.010 + .006 * np.clip(-(v.z - 1.60) / .05, 0, 1)) - .0022 * v.noise(55, 1)
        v.keep(np.maximum(v.z - (1.632 - .9 * np.maximum(v.y - .062, 0) - 0.0 * v.y), np.maximum(-.012 - v.y, 1.545 - .01 - v.z)))
        v.cut(v.ball((0, .108, 1.608), (.017, .025, .0068))); v.done('beard', M['hair'], 'head')
        v.d = face - .0055 - .0012 * v.noise(70, 1); v.keep(np.maximum(np.abs(v.z - 1.6215 + np.abs(v.x) * .38) - .0055, np.maximum(np.abs(v.x) - .029, .06 - v.y))); v.done('moustache', M['hair'], 'head')
    v.d = face - .0032 - .0008 * v.noise(80, 1); v.keep(np.maximum(np.abs(v.z - 1.6925 + np.abs(np.abs(v.x) - .028) * .22) - .0036, np.maximum(np.abs(np.abs(v.x) - .029) - .0165, .05 - v.y))); v.done('brows', M['hair'], 'head')
    v.d = face - .0010; v.keep(np.maximum(np.abs(v.z - 1.6085) - .0085 + np.abs(v.x) * .25, np.maximum(np.abs(v.x) - .021, .06 - v.y))); v.done('lips', M['lips'], 'head')
    hair = face - .006 - .001 * v.noise(60, 1); v.d = hair; v.keep(np.maximum(1.655 - v.z + np.maximum(v.y + .02, 0) * 1.2, v.y - .078)); v.done('hair', M['hair'], 'head')
    if mask:
        v.d = face - .0055 - .0012 * v.noise(22); v.keep(np.maximum(v.z - 1.652 + np.maximum(.045 - v.y, 0) * -.4, 1.47 - v.z)); v.done('balaclava', M['mask'], 'head neck')
    else:
        # A buff around the neck.
        n = v.noise(9); v.d = v.cone((0, -.016, 1.505), (0, -.008, 1.548), .074, .066) - .005 * np.sin(v.z * 210 + n * 3); v.keep(np.maximum(1.49 - v.z, v.z - 1.562)); v.done('buff', M['mask'], 'neck')
    if glasses:
        v.d = np.abs(v.ball((0, .010, 1.668), (.088, .101, .10)) ) - .0022; v.keep(np.maximum(np.abs(v.z - 1.668) - (.019 - np.maximum(.006 - np.abs(v.x), 0) * .9), .035 - v.y)); v.done('glasses', M['glass'], 'head')
        for k in (-1, 1): Gear().beam((k * .083, .040, 1.676), (k * .083, -.012, 1.668), .004, .009, .004, .007).end('temple', M['black'], 'head')

def soft_hat(M, brim=True):
    v = Volume((-.20, -.21, 1.66), (.20, .21, 1.84), .006, 4); n = v.noise(12)
    top = v.ball((0, -.006, 1.708), (.096, .115, .104)) - .002 * n; v.d = np.maximum(top, 1.708 - v.z)
    if brim: q = np.hypot(v.x / .155, (v.y + .004) / .172); v.add(np.maximum((q - 1) * .15, np.abs(v.z - 1.712 + .030 * q ** 2 + .008 * n * q) - .0045), .008)
    v.done('hat', M['uniform'], 'head')
    v.d = np.maximum(np.maximum(top - .0045, -top), np.abs(v.z - 1.735) - .011); v.done('hat band', M['team'], 'head')

def cap(M):
    v = Volume((-.13, -.15, 1.68), (.13, .22, 1.84), .0055, 4)
    top = v.ball((0, -.006, 1.706), (.094, .112, .092)); v.d = np.maximum(top, 1.712 - v.z)
    v.add(np.maximum((np.hypot(v.x / .082, (v.y - .085) / .105) - 1) * .08, np.maximum(np.abs(v.z - 1.722 + v.x ** 2 * 3.2 + (v.y - .08) * .16) - .004, .07 - v.y)), .006); v.done('cap', M['vest'], 'head')
    v.d = np.maximum(np.maximum(top - .004, -top), np.abs(v.z - 1.732) - .010); v.keep(v.y - .045); v.done('hat band', M['team'], 'head')

def hood(M):
    """Camouflage cape of rags for the sniper."""
    v = Volume((-.30, -.27, 1.18), (.30, .20, 1.86), .008, 6); n, f = v.noise(9), v.noise(26)
    out = v.ball((0, -.018, 1.700), (.122, .140, .132)); out = smin(out, v.cone((0, -.03, 1.62), (0, -.03, 1.47), .115, .135), .06); out = smin(out, v.cone((-.15, -.03, 1.435), (.15, -.03, 1.435), .100, .100), .09)
    out = smin(out, v.cone((0, -.10, 1.40), (0, -.12, 1.27), .15, .11, .7), .06)
    out = out - .006 * n - .010 * np.maximum(f, 0); v.d = np.maximum(out, -(out + .012)); v.cut(v.ball((0, .115, 1.655), (.068, .10, .085)), .02); v.done('hood', M['rags'], 'chest neck head')
    g = Gear(); r = np.random.default_rng(8)
    for _ in range(230):
        a, h = r.uniform(.6, 5.7) + math.pi / 2, r.uniform(1.30, 1.84); q = max(0., min(1., (1.84 - h) / .16)); R = (.05 + .085 * q ** .6) if h > 1.56 else .13 + .10 * min(1, (1.56 - h) / .10)
        c = Vector((math.cos(a) * R, math.sin(a) * R * .9 - .035, h)); d = Vector((math.cos(a) * .4, math.sin(a) * .4, -1)).normalized()
        g.beam(c, c + d * r.uniform(.035, .08), r.uniform(.006, .014), .003, .004, .002)
    g.end('leaves', M['leaf'], 'chest neck head')

def bands(M, stout=1.):
    """The coloured tape on the sleeves: soldiers know their own by it, and so does the player."""
    for s, k in SIDES:
        a, b = arm_axis(s, .235), arm_axis(s, .33); c = np.array(a.lerp(b, .5)); v = Volume(c - .11, c + .11, .006, 7); d = np.array((b - a).normalized(), np.float32); t = (v.p - c) @ d
        v.d = np.maximum(v.cone(arm_axis(s, 0), arm_axis(s, .53), .0725 * (1 + (stout - 1) * .5), .0625 * (1 + (stout - 1) * .5)) - .0025 * v.noise(20), np.abs(t) - .022); v.done('tape', M['team'], 'arm' + s)
        out = Vector((k * math.cos(A), 0, math.sin(A))); r = Matrix((out, Vector((0, 1, 0)) * k, Vector((0, 0, 1)))); r = Matrix.Rotation(-k * A, 3, 'Y')
        p = arm_axis(s, .145) + out * (.058 + .05 * (stout - 1))
        if s == 'L': Gear().pack(p + r @ Vector((0, 0, .009)), (.004, .056, .018), .001, r).end('flag blue', M['blue'], 'arm' + s); Gear().pack(p - r @ Vector((0, 0, .009)), (.004, .056, .018), .001, r).end('flag yellow', M['yellow'], 'arm' + s)
        else: Gear().pack(p, (.006, .056, .056), .002, r).end('patch', M['strap'], 'arm' + s)

def knees(M):
    for s, k in SIDES:
        c = J['shin' + s]; v = Volume(np.array(c) - .12, np.array(c) + .12, .0065, 5); d = v.ball((c.x, c.y - .012, c.z + .012), (.078, .092, .100)); v.d = np.maximum(np.maximum(d, -(d + .016)), c.y + .030 - v.y); v.done('knee pad', M['pouch'], 'shin' + s)
        v.d = np.maximum(v.box((c.x, c.y + .072, c.z + .012), (.080, .028, .110), .013), -9); v.done('knee cap', M['black'], 'shin' + s)
        for dz in (-.045, .055): Gear().hoop((c.x, c.y - .004, c.z + dz), (0, 0, 1), .077, .006, 20).end('knee strap', M['strap'], 'shin' + s)

def shovel(M): Gear().cyl((.13, -.215, 1.02), (.17, -.215, 1.45), .013, n=10).end('shovel handle', M['wood'], 'chest'); Gear().pack((.125, -.215, .945), (.13, .012, .18), .005, E(0, 5)).end('blade', M['steel'], 'chest')
def rifle_on_back(M):
    a = [o.name for o in bpy.context.scene.collection.objects]; weapon(M, 'malyuk'); m = Matrix.Translation((.02, -.205, 1.24)) @ E(0, 0, 0).to_4x4() @ Matrix(((.0, 0.62, .785), (-1, 0, 0), (0, -.785, .62))).to_4x4()
    for o in bpy.context.scene.collection.objects:
        if o.name not in a: o.data.transform(m); o['bones'] = 'chest'

def goggles(M):
    Gear().pack((0, .128, 1.672), (.172, .078, .094), .020).end('goggles', M['black'], 'head'); Gear().pack((0, .168, 1.672), (.120, .006, .050), .004).end('goggles front', M['ear'], 'head')
    for k in (-1, 1): Gear().cyl((k * .070, .150, 1.715), (k * .105, .140, 1.800), .0055, n=8).pack((k * .088, .130, 1.672), (.008, .060, .050), .003).end('goggles antenna', M['black'], 'head')
    v = Volume((-.13, -.14, 1.62), (.13, .13, 1.73), .0055, 2); d = v.ball((0, -.004, 1.690), (.094, .112, .105)); v.d = np.maximum(np.maximum(d, -(d + .006)), np.abs(v.z - 1.676) - .017); v.keep(v.y - .095); v.done('goggles strap', M['strap'], 'head')
