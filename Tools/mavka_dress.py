"""Mavka's clothes: linen shirt with embroidery, bodice, skirt with leaves, sash, coral beads, wreath, vines. After Matvii Drak's sketch of 1922: green layers and geometric borders."""
from mavka_body import *
from mathutils.kdtree import KDTree
TAU = 2 * math.pi; CHAINS, SEGS = 12, 3; LEVELS = (.03, .34, .67, 1.)

class Skin:
    """Weights of all bones as one table; clothes take theirs from the body or from the skirt."""
    def __init__(self, body, extra):
        self.names = [b[0] for b in bones() if not b[0].startswith(('eye', 'look'))] + [e[0] for e in extra]; self.at = {n: i for i, n in enumerate(self.names)}; me = body.data; self.v = coords(me); self.w = np.zeros((len(self.v), len(self.names)))
        gi = {g.index: self.at[g.name] for g in body.vertex_groups if g.name in self.at}
        for q in me.vertices:
            for g in q.groups:
                if g.group in gi: self.w[q.index, gi[g.group]] = g.weight
        self.w /= np.maximum(self.w.sum(1, keepdims=True), 1e-6); self.kd = KDTree(len(self.v)); [self.kd.insert(p, i) for i, p in enumerate(self.v)]; self.kd.balance()
    def near(self, pts, drop=()):
        out = np.zeros((len(pts), len(self.names))); kd = self.kd
        if drop:       # only the places that belong to other bones
            bad = self.w[:, [i for i, n in enumerate(self.names) if n.startswith(tuple(drop))]].sum(1); ok = np.nonzero(bad < .35)[0]; kd = KDTree(len(ok)); [kd.insert(self.v[i], int(i)) for i in ok]; kd.balance()
        for k, p in enumerate(pts):
            for _, i, d in kd.find_n(p, 6): out[k] += self.w[i] / (d + .002)
        for n in self.names:
            if n.startswith(tuple(drop)) and drop: out[:, self.at[n]] = 0
        return out / np.maximum(out.sum(1, keepdims=True), 1e-6)
    def one(self, name, n): w = np.zeros((n, len(self.names))); w[:, self.at[name]] = 1; return w
    def give(self, o, w):
        """No more than four bones for a vertex, as the game wants."""
        w = np.asarray(w).copy(); cut = np.sort(w, 1)[:, -4][:, None]; w[w < np.maximum(cut, .004)] = 0; w /= np.maximum(w.sum(1, keepdims=True), 1e-6); o.vertex_groups.clear()
        for j in np.nonzero(w.any(0))[0]:
            g = o.vertex_groups.new(name=self.names[j]); [g.add([int(i)], float(w[i, j]), 'REPLACE') for i in np.nonzero(w[:, j])[0]]

class Grid:
    """A closed piece of cloth: rows from top to bottom, columns around. Other things lie on it by (u, v) and move with it."""
    def __init__(self, P, W=None): self.P, self.W = np.asarray(P, float), W; self.nv, self.nu = self.P.shape[:2]; self.normals()
    def normals(self):
        P = self.P; du = np.roll(P, -1, 1) - np.roll(P, 1, 1); dv = np.gradient(P, axis=0); n = np.cross(dv, du); n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9); c = P.mean(1, keepdims=True)
        if ((P - c) * n).sum() < 0: n = -n
        self.Nn = n
    def soft(self, k=6):
        g = Grid(self.P.copy(), self.W)
        for _ in range(k): g.P = (np.roll(g.P, 1, 1) + np.roll(g.P, -1, 1) + g.P * 2) / 4
        g.normals(); return g
    def hull(self, k=4, m=10):
        """The same cloth without folds, touching their tops: leaves lie on it."""
        c = self.P.mean(1, keepdims=True); d = self.P - c; d[..., 2] = 0; r = np.linalg.norm(d, axis=2); far = np.max([np.roll(r, i, 1) for i in range(-k, k + 1)], 0); g = Grid(self.P + d * (far / r - 1)[..., None], self.W); return g.soft(m)
    def take(self, A, u, v):
        u = np.asarray(u) % 1 * self.nu; v = np.clip(np.asarray(v), 0, 1) * (self.nv - 1); i, j = np.floor(u).astype(int), np.minimum(np.floor(v).astype(int), self.nv - 2); a, b = (u - i)[..., None], (v - j)[..., None]; i %= self.nu; i2 = (i + 1) % self.nu
        return (A[j, i] * (1 - a) + A[j, i2] * a) * (1 - b) + (A[j + 1, i] * (1 - a) + A[j + 1, i2] * a) * b
    def at(self, u, v, h=0.): return self.take(self.P, u, v) + self.take(self.Nn, u, v) * np.asarray(h)[..., None]
    def bones(self, u, v): return self.take(self.W, u, v)
    def mesh(self, name, *mats, rows=None):
        P = self.P; nv, nu = self.nv, self.nu; Q = np.concatenate([P, P[:, :1]], 1); n1 = nu + 1; f = [(j * n1 + i, j * n1 + i + 1, (j + 1) * n1 + i + 1, (j + 1) * n1 + i) for j in range(nv - 1) for i in range(nu)]
        U, V = np.meshgrid(np.linspace(0, 1, n1), np.linspace(0, 1, nv)); me = mesh(name, Q.reshape(-1, 3), f, np.stack([U.ravel(), 1 - V.ravel()], 1)); o = link(name, me, *mats); attr(me, 'rest', coords(me)); W = np.concatenate([self.W, self.W[:, :1]], 1).reshape(-1, self.W.shape[2]); return o, W

# ---- patterns
def ornament(kind='shirt', cell=14):
    """Cross stitch: rhombs and hooks as on Volyn shirts. Colour and, in the fourth channel, where the thread is."""
    w, h = 24, 19; red, dark, green, gold = (.47, .035, .03), (.045, .025, .02), (.055, .19, .045), (.60, .34, .055); a = np.zeros((h, w, 4)); 
    for j in range(h):
        for i in range(w):
            x, y = abs(i - 11.5), abs(j - 9); d = x + y; c = None
            x2 = 11.5 - x + .5; e = x2 + y
            if j in (0, 18): c = red if (i // 2) % 2 else dark
            elif j in (2, 16): c = green
            elif d <= 1.5: c = gold
            elif d <= 2.5: c = dark
            elif 4 <= d <= 5.5: c = red
            elif 7 <= d <= 7.6 and y > .5: c = green
            elif e <= 1.6: c = gold
            elif 2.5 <= e <= 3.6: c = red
            elif 9 <= d < 10 and y >= 5: c = dark
            if c: a[j, i] = (*c, 1)
    k = np.linspace(-1, 1, cell); X, Y = np.meshgrid(k, k); cross = np.minimum(abs(X - Y), abs(X + Y)); st = (ss(cross, .85, .55) * ss(np.maximum(abs(X), abs(Y)), 1., .88))[..., None]; shade = (.72 + .28 * ss(cross, .4, 0))[..., None]
    if kind == 'sash':
        for j in range(h):
            for i in range(w):
                if a[j, i, 3] == 0: a[j, i] = (.055, .12, .035, 1) if (i + j) % 2 else (.075, .15, .045, 1)
    big = a.repeat(cell, 0).repeat(cell, 1); T = np.tile(np.concatenate([np.ones(st.shape[:2] + (3,)) * shade, st], 2), (h, w, 1)); return picture('orn_' + kind, np.clip(np.concatenate([big[..., :3] ** (1 / 2.2) * T[..., :3], big[..., 3:] * T[..., 3:]], 2), 0, 1).astype(np.float32))

IM = {}
def orn(kind):
    if kind not in IM: IM[kind] = ornament(kind)
    return IM[kind]

def linen(name, bands, size, color=((.50, .44, .33), (.66, .60, .48)), green=0.):
    """bands: (v from, v to, repeats around). size: length around and down in metres, for the threads. v counts from the bottom."""
    q = Mat(name, color[1]); M, mul, rg, mix = q.M, q.mul, q.rg, q.mix; u, v, _ = q.uv(); x, y, z = q.split(q.rest)
    c = mix(rg(q.noise(11, 5), .3, .7), *color); slub = q.noise(1, 3, .6, q.vec(mul(u, size[0] * 60), mul(v, size[1] * 900), 0.)); slub2 = q.noise(1, 3, .6, q.vec(mul(u, size[0] * 900), mul(v, size[1] * 60), 3.)); c = mix(rg(M('ADD', slub, slub2), .8, 1.25, .45, 0.), c, mix(.5, c, (.25, .20, .12)))
    if green: c = mix(mul(rg(M('ADD', v, mul(M('SUBTRACT', q.noise(9, 5), .5), .5)), .42, -.05), green), c, (.10, .17, .055))
    th = M('ADD', M('SINE', mul(u, size[0] * TAU * 700)), M('SINE', mul(v, size[1] * TAU * 700))); h = M('ADD', mul(th, .22), M('ADD', slub, slub2))
    for a, b, n in bands:
        im = q.image(orn('shirt'), q.vec(mul(u, n), M('DIVIDE', M('SUBTRACT', v, a), b - a), 0.)); inside = mul(M('GREATER_THAN', v, a), M('LESS_THAN', v, b)); k = mul(im[1], inside); c = mix(k, c, im[0]); h = M('ADD', h, mul(k, 2.2))
    q.set(Base_Color=c, Roughness=.86, Sheen_Weight=.25, Sheen_Roughness=.5, Specular_IOR_Level=.25); return q.bump(h, .0006, .55).m

def velvet():
    q = Mat('Bodice', (.06, .15, .05)); M, mul, rg, mix = q.M, q.mul, q.rg, q.mix; u, v, _ = q.uv(); c = mix(rg(q.noise(14, 6), .3, .7), (.022, .060, .020), (.060, .125, .035))
    # A climbing vine in gold thread, mirrored about the middle of the front.
    s = M('PINGPONG', mul(u, 10.), .5); wave = M('ADD', .25, mul(M('SINE', mul(v, TAU * 2.5)), .13)); d = M('ABSOLUTE', M('SUBTRACT', s, wave)); line = rg(d, .030, .018)
    t = M('FRACT', mul(v, 10.)); side = M('SUBTRACT', M('ABSOLUTE', M('SUBTRACT', s, wave)), .10); leaf = rg(M('ADD', M('MULTIPLY', M('ABSOLUTE', side), 1.6), M('ABSOLUTE', M('SUBTRACT', t, .5))), .20, .15); edge = M('MAXIMUM', rg(v, .045, .035), rg(v, .955, .965))
    g = M('MAXIMUM', M('MAXIMUM', line, leaf), edge); th = q.noise(1, 2, .5, q.vec(mul(u, 900.), mul(v, 120.), 0.)); c = mix(g, c, mix(rg(th, .35, .65), (.30, .16, .025), (.68, .44, .10)))
    q.set(Base_Color=c, Roughness=rg(g, 0., 1., .88, .45), Sheen_Weight=.35, Sheen_Tint=(.5, .8, .3, 1), Specular_IOR_Level=.3); return q.bump(M('ADD', mul(g, 3.), M('ADD', mul(th, g), q.noise(300, 3))), .0007, .6).m

def leaf_material(name, dark, light, back, veins=11, rough=.5, trans=.08):
    """u runs from the stalk to the tip, v across."""
    q = Mat(name, light); M, mul, rg, mix = q.M, q.mul, q.rg, q.mix; u, v, _ = q.uv(); w = M('ABSOLUTE', M('SUBTRACT', mul(v, 2.), 1.)); tone = q.a('tone', 2); c = mix(rg(M('ADD', mul(tone, .75), mul(q.noise(35, 5), .45)), .2, .95), dark, light)
    mid = rg(w, .09, .035); side = M('PINGPONG', M('SUBTRACT', mul(u, float(veins)), mul(w, 2.1)), .5); side = mul(rg(side, .11, .03), rg(w, .95, .6)); vein = M('MAXIMUM', mid, mul(side, .7)); c = mix(mul(vein, .55), c, mix(.6, light, (.45, .55, .20)))
    c = mix(mul(rg(M('ADD', w, mul(q.noise(60, 5), .7)), 1.12, 1.45), rg(tone, .55, .9), .8), c, (.24, .12, .03)); spots = rg(q.noise(140, 3), .70, .76); c = mix(mul(spots, .5), c, (.10, .06, .02))
    g = q.n('ShaderNodeNewGeometry'); c = mix(g.outputs['Backfacing'], c, back)
    q.set(Base_Color=c, Roughness=rough, Transmission_Weight=0., Subsurface_Weight=trans, Subsurface_Scale=.004, Subsurface_Radius=(.5, 1., .2), Specular_IOR_Level=.3); return q.bump(M('ADD', mul(vein, -1.2), q.noise(180, 3)), .0006, .6).m

def simple(name, a, b, rough, scale=30, bump=.4, coat=0., metal=0., sc=(1, 1, 1)):
    q = Mat(name, b); n = q.noise(scale, 5, .65, sc=sc); q.set(Base_Color=q.mix(q.rg(n, .3, .7), a, b), Roughness=rough, Coat_Weight=coat, Coat_Roughness=.08, Metallic=metal); return q.bump(n, .0012, bump).m

def beads():
    q = Mat('Coral', (.5, .05, .03)); t = q.a('tone', 2); q.set(Base_Color=q.mix(t, (.30, .018, .014), (.58, .060, .030)), Roughness=.25, Coat_Weight=.6, Coat_Roughness=.05); return q.bump(q.noise(500, 3), .0003, .3).m

MAT = {}
def mats():
    MAT.update(leaf=leaf_material('Leaf', (.007, .030, .006), (.030, .095, .013), (.055, .11, .035), 13), willow=leaf_material('Leaf_Light', (.028, .075, .010), (.095, .185, .024), (.10, .16, .055), 15), oak=leaf_material('Leaf_Gold', (.085, .070, .010), (.30, .170, .020), (.18, .13, .045), 8),
        bark=simple('Vine', (.050, .032, .016), (.17, .115, .055), .85, 90, 1., sc=(1, 1, .25)), green=simple('Stem', (.045, .11, .020), (.12, .22, .05), .55, 60), coral=beads(), gold=simple('Gold', (.55, .32, .08), (.90, .62, .22), .30, 90, .5, metal=1.), petal=simple('Petal', (.74, .72, .64), (.90, .88, .80), .55, 200, .3), blue=simple('Cornflower', (.045, .070, .38), (.13, .19, .68), .55, 200, .3),
        yolk=simple('Yolk', (.50, .24, .012), (.85, .50, .04), .8, 900, 1.), berry=simple('Kalyna', (.45, .010, .010), (.72, .045, .020), .14, 40, .05, coat=1.), cord=simple('Cord', (.28, .035, .025), (.50, .08, .05), .8, 500, 1.), bodice=velvet())

# ---- small things
class Pile:
    """Many small pieces of one mesh, each vertex with its own weights and tone."""
    def __init__(self, nb): self.V, self.F, self.U, self.M, self.T, self.W, self.nb = [], [], [], [], [], [], nb; self.n = 0
    def add(self, v, f, uv, mat, tone, w):
        v = np.asarray(v, float); k = len(v); self.V.append(v); self.F += [tuple(i + self.n for i in q) for q in f]; self.M += [mat] * len(f); self.U.append(np.zeros((k, 2)) if uv is None else np.asarray(uv)); self.T.append(np.full(k, tone)); w = np.asarray(w); self.W.append(np.broadcast_to(w, (k, self.nb)) if w.ndim == 1 else w); self.n += k
    def done(self, name, skin):
        names = list(dict.fromkeys(self.M)); v = np.concatenate(self.V); me = mesh(name, v, self.F, np.concatenate(self.U)); o = link(name, me, *[MAT[m] for m in names]); me.polygons.foreach_set('material_index', [names.index(m) for m in self.M]); attr(me, 'rest', v); t = me.attributes.new('tone', 'FLOAT', 'POINT'); t.data.foreach_set('value', np.concatenate(self.T).astype(np.float32)); skin.give(o, np.concatenate(self.W)); return o

def leaf(kind, L, B, curl=.25, fold=.25, seg=None):
    """A leaf along +X, face up along +Z. Returns points, faces and uv."""
    seg = seg or dict(willow=9, oak=21, long=16, simple=7)[kind]; t = np.linspace(0, 1, seg + 1); across = np.array([-1, -.5, 0, .5, 1.])
    if kind == 'oak': w = np.sin(np.pi * t ** .62) ** .8 * (.62 + .38 * np.abs(np.sin(t * math.pi * 3.5 + .3)) ** .8)
    elif kind == 'long': w = np.sin(np.pi * np.clip(t * .97 + .03, 0, 1) ** .55) ** .75 * (1 + .05 * np.where(np.arange(seg + 1) % 2, 1, -1))
    else: w = np.sin(np.pi * t ** .72) ** .9 * (1 + .09 * np.where(np.arange(seg + 1) % 2, 1, -1))
    w[0] = .05; w[-1] = 0.004; ang = curl * t * 2; x = np.cumsum(np.concatenate([[0], np.cos(ang[1:]) / seg])) * L; z = -np.cumsum(np.concatenate([[0], np.sin(ang[1:]) / seg])) * L
    V = np.array([(x[i] - abs(a) * .12 * B * w[i], a * w[i] * B, z[i] + abs(a) * w[i] * B * fold) for i in range(seg + 1) for a in across]); F = [(i * 5 + j, (i + 1) * 5 + j, (i + 1) * 5 + j + 1, i * 5 + j + 1) for i in range(seg) for j in range(4)]; UV = np.array([(t[i], .5 + a / 2) for i in range(seg + 1) for a in across]); return V, F, UV

def pose(V, at, way, up):
    """Turns +X to `way` and +Z near `up`."""
    x = np.array(way, float); x /= np.linalg.norm(x); y = np.cross(up, x); y /= max(np.linalg.norm(y), 1e-9); z = np.cross(x, y); return np.asarray(V) @ np.stack([x, y, z]) + np.asarray(at)

def tube(pts, r, n=6):
    pts = np.asarray(pts, float); r = np.broadcast_to(r, len(pts)); t = np.gradient(pts, axis=0); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9); s = np.cross(t[0], (0, 0, 1.) if abs(t[0][2]) < .9 else (1., 0, 0)); V, U = [], []
    for i, (p, d) in enumerate(zip(pts, t)):
        s = s - d * s.dot(d); s /= np.linalg.norm(s); b = np.cross(d, s)
        for k in range(n): a = TAU * k / n; V.append(p + r[i] * (s * math.cos(a) + b * math.sin(a))); U.append((i / len(pts), k / n))
    return np.array(V), [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(pts) - 1) for k in range(n)] + [tuple(range(n))[::-1], tuple((len(pts) - 1) * n + k for k in range(n))], np.array(U)

def ball(c, r, n=8, m=5, sq=(1, 1, 1)):
    V = [(0, 0, 1)] + [(math.sin(math.pi * j / m) * math.cos(TAU * i / n), math.sin(math.pi * j / m) * math.sin(TAU * i / n), math.cos(math.pi * j / m)) for j in range(1, m) for i in range(n)] + [(0, 0, -1)]; e = len(V) - 1
    F = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)] + [(1 + j * n + i, 1 + (j + 1) * n + i, 1 + (j + 1) * n + (i + 1) % n, 1 + j * n + (i + 1) % n) for j in range(m - 2) for i in range(n)] + [(e, e - n + (i + 1) % n, e - n + i) for i in range(n)]; return np.array(V) * r * np.array(sq) + np.asarray(c), F

def flower(P, kind, at, way, r, w):
    """daisy or cornflower, facing `way`."""
    way = np.array(way) / np.linalg.norm(way); s = np.cross(way, (0, 0, 1.)); s /= np.linalg.norm(s); b = np.cross(way, s); at = np.asarray(at)
    for ring, n in ((0, 13), (1, 11)) if kind == 'petal' else ((0, 9), (1, 7)):
        for i in range(n):
            a = TAU * (i + ring * .5) / n + rng.normal(0, .06); d = s * math.cos(a) + b * math.sin(a); lift = .18 + .35 * ring + rng.normal(0, .08); L = r * (1 - .18 * ring) * rng.uniform(.92, 1.06); V, F, U = leaf('simple', L, L * (.17 if kind == 'petal' else .27), .28, .3, 4); P.add(pose(V, at + way * .001 * ring, d + way * lift, way), F, U, kind, rng.random(), w)
    if kind == 'petal': V, F = ball(at + way * .002, r * .30, 10, 6); V = at + (V - at) - np.outer((V - at) @ way, way) * .35; P.add(V, F, None, 'yolk', .5, w)
    else:
        for i in range(12): a = rng.uniform(0, TAU); d = (s * math.cos(a) + b * math.sin(a)) * rng.uniform(.1, .5) + way; V, F, U = tube([at, at + d * r * .35, at + d * r * .5], [.0007, .0006, .0002], 4); P.add(V, F, U, 'blue', .2, w)

def berries(P, at, way, w, n=13, r=.0052):
    """A bunch of kalyna hanging from its stalks."""
    way = np.array(way, float); way /= np.linalg.norm(way); at = np.asarray(at, float)
    for i in range(n):
        q = rng.normal(0, 1, 3); q /= np.linalg.norm(q); c = at + way * .019 + q * np.array([.0125, .0125, .0105]) * rng.uniform(.75, 1.05); V, F, U = tube([at, (at + c) / 2 + way * .003, c], .0006, 4); P.add(V, F, U, 'green', .4, w); V, F = ball(c, r * rng.uniform(.88, 1.08), 10, 7); P.add(V, F, None, 'berry', rng.random(), w)

# ---- cloth
def shell(body_tree, rows, nu, off, side=.158, smooth=5):
    """Rays from the middle of the body outwards. rows: ('z', height) or ('up', degrees or a function of the angle)."""
    P = np.zeros((len(rows), nu, 3)); O = Vector((0, .022, 1.20))
    for j, (k, a) in enumerate(rows):
        for i in range(nu):
            th = TAU * i / nu; f = a(th) if callable(a) else a; e = math.radians(f) if k == 'up' else 0; o = Vector((0, .030 if a > 1.0 else .010, a)) if k == 'z' else O; o = o if k == 'up' else Vector((0, .022 + (.012 if a < 1.1 else 0), a)); d = Vector((math.sin(th) * math.cos(e), math.cos(th) * math.cos(e), math.sin(e)))
            far = o + d * .6; h = body_tree.ray_cast(o, d, .6)
            last = None
            while h[0] is not None and (h[0] - o).length < .5:
                if abs(h[0].x) > side: break
                last = h[0].copy(); h = body_tree.ray_cast(h[0] + d * .001, d, .3)
            p = last if last is not None else o + d * (side / max(abs(d.x), .2)); 
            if h[0] is not None and abs(h[0].x) > side: t = side / abs(d.x); q = o + d * t; p = q if last is None or (q - o).length > (last - o).length else last
            P[j, i] = p
    base = P.copy()
    for _ in range(smooth):
        Q = np.pad(P, ((1, 1), (0, 0), (0, 0)), 'edge'); m = (np.roll(P, 1, 1) + np.roll(P, -1, 1) + Q[:-2] + Q[2:]) / 4; m[0] = (np.roll(P[0], 1, 0) + np.roll(P[0], -1, 0) + 2 * P[0]) / 4; m[-1] = (np.roll(P[-1], 1, 0) + np.roll(P[-1], -1, 0) + 2 * P[-1]) / 4
        g = Grid(P); keep = ((base - m) * g.Nn).sum(2, keepdims=True); P = m + g.Nn * np.maximum(keep, 0)
    g = Grid(P); o = off if np.ndim(off) == 0 else np.asarray(off)[:, None, None]; g.P = P + g.Nn * o; return g

def hang_skirt(body, waist, nu=168, nv=50, length=.76, cache=None):
    """Blender's cloth: a gathered cone falls over the legs."""
    if cache and os.path.exists(cache): return np.load(cache)
    P = np.zeros((nv, nu, 3)); c = waist.mean(0)
    for i in range(nu):
        a = i / nu; k = a * len(waist); i0 = int(k) % len(waist); p = waist[i0] * (1 - k % 1) + waist[(i0 + 1) % len(waist)] * (k % 1); d = p - c; d[2] = 0; d /= np.linalg.norm(d); fold = math.sin(TAU * 21 * a) + .5 * math.sin(TAU * 34 * a + 1)
        for j in range(nv): t = j / (nv - 1); P[j, i] = p + d * (.20 * t + .034 * ss(t, 0, .20) + .017 * fold * ss(t, 0, .3)) - np.array([0, 0, length * t * .97])
    f = [(j * nu + i, j * nu + (i + 1) % nu, (j + 1) * nu + (i + 1) % nu, (j + 1) * nu + i) for j in range(nv - 1) for i in range(nu)]; o = link('sim', mesh('sim', P.reshape(-1, 3), f)); g = o.vertex_groups.new(name='pin'); g.add(range(nu * 2), 1, 'REPLACE')
    b = link('solid', body.data.copy()); bm = bmesh.new(); bm.from_mesh(b.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if (lambda c: (abs(c.x) > .205 and c.z > .6) or (abs(c.x) > .150 and c.z > .97))(f.calc_center_median())], context='FACES'); bm.to_mesh(b.data); bm.free(); m = b.modifiers.new('c', 'COLLISION'); b.collision.thickness_outer = .012; b.collision.cloth_friction = 6
    m = o.modifiers.new('cloth', 'CLOTH'); s = m.settings; s.quality = 7; s.mass = .22; s.vertex_group_mass = 'pin'; s.tension_stiffness = s.compression_stiffness = 14; s.shear_stiffness = 6; s.bending_stiffness = .6; s.air_damping = 2.2; m.collision_settings.distance_min = .008; m.collision_settings.collision_quality = 2; m.point_cache.frame_end = 60
    sc = bpy.context.scene
    for k in range(1, 56): sc.frame_set(k)
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = e.to_mesh(); out = coords(me).reshape(nv, nu, 3); e.to_mesh_clear(); [bpy.data.objects.remove(x) for x in (o, b)]; sc.frame_set(1); cache and np.save(cache, out); return out

def skirt_bones(g):
    """Chains of bones round the skirt, from the sim'd shape."""
    s = g.soft(14); out = []
    for c in range(CHAINS):
        p = [Vector(s.at(np.array(c / CHAINS), np.array(v))) for v in LEVELS]; out += [(f'skirt{c}_{k}', p[k], p[k + 1], f'skirt{c}_{k - 1}' if k else 'hips') for k in range(SEGS)]
    return out

def skirt_weights(skin, nv, nu):
    W = np.zeros((nv, nu, len(skin.names)))
    for j in range(nv):
        v = j / (nv - 1); seg = np.zeros(SEGS + 1); x = np.interp(v, (0, .10, .34, .52, .67, .84, 1), (0, .7, 1.45, 2, 2.5, 3, 3)); k = min(int(x), SEGS - 1); seg[k] = 1 - (x - k); seg[k + 1] = x - k     # 0 is the hips
        for i in range(nu):
            a = i / nu * CHAINS; c = int(a); f = a - c; f = f * f * (3 - 2 * f); W[j, i, skin.at['hips']] += seg[0]
            for s in range(SEGS): W[j, i, skin.at[f'skirt{c % CHAINS}_{s}']] += seg[s + 1] * (1 - f); W[j, i, skin.at[f'skirt{(c + 1) % CHAINS}_{s}']] += seg[s + 1] * f
    return W

def sleeve(skin, s, m, nu=56):
    """Wide gathered sleeve with an embroidered cuff below the elbow."""
    a, e, h = (np.array(J[k + s]) for k in ('arm', 'fore', 'hand')); path = [a + (-m * .026, 0, -.004), a + (m * .020, 0, -.030), a * .5 + e * .5, e, e * .60 + h * .40]; key = np.array([0, .13, .45, .72, 1.]); T = np.linspace(0, 1, 40); C = np.stack([np.interp(T, key, [p[k] for p in path]) for k in range(3)], 1)
    for _ in range(6): C[1:-1] = (C[:-2] + C[2:] + 2 * C[1:-1]) / 4
    R = np.interp(T, (0, .06, .14, .35, .60, .76, .86, .885, .94, .955, 1), (.056, .066, .066, .064, .070, .075, .058, .0410, .0400, .0405, .062)); fold = np.interp(T, (0, .05, .2, .6, .84, .885, .945, .96, 1), (.05, .16, .07, .07, .17, .0, .0, .06, .17)); D = np.gradient(C, axis=0); D[:5] = np.array([m * 1., 0, -.45]) * np.linspace(1, 0, 5)[:, None] * .01 + D[:5] * np.linspace(0, 1, 5)[:, None]; P = np.zeros((40, nu, 3)); W = np.zeros((40, nu, len(skin.names)))
    for j in range(40):
        d = D[j] / np.linalg.norm(D[j]); y = np.array([0, 1., 0]); y -= d * y.dot(d); y /= np.linalg.norm(y); x = np.cross(y, d) * m
        for i in range(nu):
            t = TAU * i / nu; f = math.sin(t * 14 + 1.5 * math.sin(T[j] * 5)) * .7 + .4 * math.sin(t * 9 + T[j] * 6); r = R[j] * (1 + fold[j] * f); low = max(0, -(x * math.cos(t) + y * math.sin(t))[2]); P[j, i] = C[j] + r * (x * math.cos(t) + y * math.sin(t)) + np.array([0, 0, -.018 * low * math.sin(math.pi * min(T[j] / .86, 1))])
        k = ss(T[j], .0, .16); b = ss(T[j], .58, .86); W[j, :, skin.at['chest']] = 1 - k; W[j, :, skin.at['arm' + s]] = k * (1 - b); W[j, :, skin.at['fore' + s]] = k * b
    return Grid(P, W)

def build_dress(body, cache=None, hair=None):
    """Returns objects, the skin table and what the hair must not go through. hair(body, grids) combs the hair before the bone table is made."""
    mats(); bt = tree(body); out = []; low = [('z', z) for z in np.linspace(.985, 1.19, 13)]; neck = lambda t: 60.5 - 5.5 * max(0, math.cos(t)) ** 3
    shirt = shell(bt, low + [('up', (lambda t, k=k: neck(t) * k)) for k in np.linspace(.04, 1, 30)], 120, np.interp(np.linspace(0, 1, 43), (0, .5, .9, 1), (.004, .0055, .006, .005)), smooth=9)
    shirt.P = shirt.P[::-1]; shirt.normals(); waist = shell(bt, [('z', 1.030)], 120, 0., smooth=0) if False else None
    ring = shirt.P[-3] * np.array([1.05, 1.05, 1]) + np.array([0, -.0011, 0]); S = hang_skirt(body, ring, cache=cache); skirt = Grid(S); extra = skirt_bones(skirt); G = {}
    if hair:
        plain = Skin(body, []); G = dict(shirt=shirt, vest=shell(bt, [('z', z) for z in np.linspace(.992, 1.19, 14)][::-1], 120, .0135, side=.150), soft=skirt.hull(), sleeveL=sleeve(plain, 'L', -1), sleeveR=sleeve(plain, 'R', 1)); H = hair(body, G); extra = extra + H['extra']; G['hair'] = H
    skin = Skin(body, extra); nb = len(skin.names); skirt.W = skirt_weights(skin, *S.shape[:2])
    q = shirt.P.reshape(-1, 3); k = (ss(q[:, 2], 1.26, 1.34) * .35)[:, None]; shirt.W = (skin.near(q, ('arm', 'fore', 'hand')) * (1 - k) + skin.near(q, ('fore', 'hand')) * k).reshape(*shirt.P.shape[:2], nb)
    def cloth(name, g, mat): o, w = g.mesh(name, mat); skin.give(o, w); out.append(o); return o
    # the gathered neck of the shirt
    t = np.linspace(0, 1, 43)[:, None]; u = np.arange(120)[None] / 120; shirt.P += shirt.Nn * (.0016 * np.sin(TAU * u * 40) * ss(t, .30, .06) * ss(t, .0, .05))[..., None]; shirt.normals()
    cloth('Mavka_Shirt', shirt, linen('Linen_Shirt', [(.895, .992, 24)], (.8, .42))); cloth('Mavka_Skirt', skirt, linen('Linen_Skirt', [(.045, .150, 38), (.185, .205, 90)], (2.4, .76), green=.55))
    for s, m in SIDES: g = sleeve(skin, s, m); cloth('Mavka_Sleeve' + s, g, linen('Linen_Sleeve' + s, [(.060, .118, 9), (.50, .585, 14)], (.5, .40)))
    # bodice over the shirt, lower in front
    top = lambda t: 17 + 9 * abs(math.sin(t)) - 5 * max(0, math.cos(t)) ** 6 + 14 * max(0, -math.cos(t)) ** 2; rows = [('z', z) for z in np.linspace(.992, 1.19, 14)] + [('up', (lambda t, k=k: top(t) * k)) for k in np.linspace(.08, 1, 12)]
    vest = shell(bt, rows, 120, np.linspace(.0135, .0125, 26), side=.150, smooth=9); vest.P = vest.P[::-1]; vest.normals(); vest.W = skin.near(vest.P.reshape(-1, 3), ('fore', 'hand', 'arm')).reshape(26, 120, nb); vo = cloth('Mavka_Bodice', vest, MAT['bodice']); vo.modifiers.new('thick', 'SOLIDIFY').thickness = .003; vo.modifiers['thick'].offset = -1
    P = Pile(nb)
    # lacing
    for k in range(8):
        v0, v1 = .10 + k * .10, .10 + (k + 1) * .10
        for sg in (-1, 1):
            q = np.linspace(0, 1, 7); uu = sg * (.024 - .048 * q); vv = v0 + (v1 - v0) * q
            if k < 7: V, F, U = tube(vest.at(uu, vv, .0030 + .0012 * (sg > 0) + 0 * q), .0014, 5); P.add(V, F, U, 'cord', .5, np.repeat(vest.bones(uu, vv), 5, 0))
            V, F = ball(vest.at(np.array(sg * .0245), np.array(v0), .002), .0030, 8, 5); P.add(V, F, None, 'gold', .5, vest.bones(np.array(sg * .0245), np.array(v0)))
    # sash
    zs = np.linspace(0, 1, 9); wring = shell(bt, [('z', z) for z in np.linspace(1.043, .996, 9)], 120, .0205 + .0025 * np.sin(np.pi * zs), smooth=6); wring.P[-3:] += wring.Nn[-3:] * np.array([.002, .005, .008])[:, None, None]; wring.W = skin.near(wring.P.reshape(-1, 3), ('arm', 'fore', 'hand', 'leg', 'shin')).reshape(9, 120, nb)
    q = Mat('Sash', (.2, .1, .05)); u, v, _ = q.uv(); im = q.image(orn('sash'), q.vec(q.mul(u, 15.), v, 0.)); q.set(Base_Color=im[0], Roughness=.85); q.bump(q.M('ADD', im[1], q.noise(400, 2)), .0006, .7); MAT['sash'] = q.m; so = cloth('Mavka_Sash', wring, q.m); so.modifiers.new('thick', 'SOLIDIFY').thickness = .004
    soft = skirt.hull()
    def panel(u0, v0, L, B, kind, mat, h, turn=0., lift=0.):
        """A leaf that lies on the skirt. L and B are shares of its length and girth."""
        V, F, U = leaf(kind, 1., 1., 0., 0.); t = V[:, 0]; w = V[:, 1]; uu = u0 + w * B + turn * t; vv = v0 + L * t + rng.normal(0, .0); hh = h + .004 * np.abs(w) + lift * t ** 2 + .0035 * np.sin(t * 9 + u0 * 40) * np.sign(w) * np.abs(w); P.add(soft.at(uu, vv, hh), F, U, mat, rng.random(), soft.bones(uu, vv))
    for n, v0, L, B, kind, kinds, h in ((22, .22, .46, .024, 'long', ('leaf',), .008), (26, .12, .42, .021, 'long', ('leaf', 'leaf', 'willow'), .013), (28, .04, .34, .020, 'oak', ('oak', 'leaf', 'willow', 'leaf'), .018), (36, .0, .25, .015, 'long', ('willow', 'leaf', 'leaf'), .023), (44, .0, .15, .011, 'long', ('leaf', 'willow'), .027)):
        for i in range(n): panel((i + .5 * (n % 4 == 0)) / n + rng.normal(0, .10 / n), v0 + rng.uniform(-.0, .03), L * rng.uniform(.82, 1.12), B * rng.uniform(.85, 1.1), kind, kinds[i % len(kinds)], h * .8 + .003 * (i % 2), rng.normal(0, .009), rng.uniform(.002, .012))
    # leaves along the upper edge of the bodice
    for i in range(46):
        u0 = (i + .5) / 46 + rng.normal(0, .002); c = abs(((u0 + .5) % 1) - .5)
        if c < .012: continue
        at = vest.at(np.array(u0), np.array(.03), .0035); n = vest.take(vest.Nn, np.array(u0), np.array(.03)); dn = vest.at(np.array(u0 + rng.normal(0, .010)), np.array(.22), .0035) - at; V, F, U = leaf('willow', rng.uniform(.038, .050), .0085, .10, .2); P.add(pose(V, at, dn + n * .008, n), F, U, 'leaf' if i % 3 else 'willow', rng.random(), vest.bones(np.array(u0), np.array(.06)))
    # sash ends with tassels, on the left hip
    for k, (u0, L) in enumerate(((-.150, .50), (-.172, .40))):
        q = np.linspace(0, 1, 18); V = []; W = []; F = [(i * 3 + j, (i + 1) * 3 + j, (i + 1) * 3 + j + 1, i * 3 + j + 1) for i in range(17) for j in range(2)]; UV = []
        for i, t in enumerate(q):
            for j in range(3): uu, vv = u0 + (j - 1) * .0085 + .006 * math.sin(t * 5 + k), t * L; V.append(soft.at(np.array(uu), np.array(vv), .040 + .004 * k - .006 * t)); W.append(soft.bones(np.array(uu), np.array(vv))); UV.append((t * 2.2, j / 2))
        P.add(V, F, UV, 'sash', .5, np.array(W)); e, w = V[-2], W[-2]
        for i in range(16): d = np.array([rng.normal(0, .16), rng.normal(0, .16), -1]); V2, F2, U2 = tube([e + (rng.normal(0, .005), rng.normal(0, .005), 0), e + d * .025, e + d * .052], [.0011, .0013, .0009], 4); P.add(V2, F2, U2, 'cord', .5, w)
    hip = lambda u, h: (soft.at(np.array(u), np.array(.0), h), soft.bones(np.array(u), np.array(.02)))
    for u0, h in ((-.150, .036), (-.128, .034), (-.182, .034)): at, w = hip(u0, h); berries(P, at, soft.take(soft.Nn, np.array(u0), np.array(.05)) * .7 + (0, 0, -.8), w, 14, .0056)
    for u0 in (-.200, -.105): at, w = hip(u0, .034); flower(P, 'petal', at, soft.take(soft.Nn, np.array(u0), np.array(.05)), .021, w)
    # coral beads: three strings and a gold coin
    for k, (drop, r) in enumerate(((1.338, .0042), (1.313, .0050), (1.282, .0060))):
        uu = np.linspace(-.5, .5, 240); f = ss(np.cos(uu * TAU), -.75, 1.); vv = .012 + .012 * k + (.030 + .075 * k + .012 * k * k) * f ** 1.6; pts = shirt.soft(8).at(uu, vv, r * .95 + .0015)
        ln = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]); n = int(ln[-1] / (r * 1.86)); q = np.linspace(0, ln[-1], n, endpoint=False); at = np.stack([np.interp(q, ln, pts[:, c]) for c in range(3)], 1); w = shirt.bones(np.interp(q, ln, uu), np.interp(q, ln, vv))
        for p, ww in zip(at, w): V, F = ball(p, r * rng.uniform(.93, 1.04), 9, 6, (1, 1, .92)); P.add(V, F, None, 'coral', rng.random(), ww)
        if k == 2:
            i = n // 2; c = at[i] + (0, .003, -.019); V = [c + (0, y, 0) + np.array([math.sin(a), 0, math.cos(a)]) * rr for y, rr in ((-.0012, .0145), (.0006, .0145), (.0016, .0125), (.0008, .0118)) for a in np.linspace(0, TAU, 24, endpoint=False)] + [c + (0, .0012, 0)]; F = [(j * 24 + q, j * 24 + (q + 1) % 24, (j + 1) * 24 + (q + 1) % 24, (j + 1) * 24 + q) for j in range(3) for q in range(24)] + [(72 + q, 72 + (q + 1) % 24, 96) for q in range(24)]; P.add(V, F, None, 'gold', .5, w[i])
            for a in np.linspace(0, TAU, 8, endpoint=False): V, F, U = leaf('simple', .0085, .0022, 0, .3, 4); P.add(pose(V, c + (0, .0022, 0), (math.sin(a), 0, math.cos(a)), (0, 1, 0)), F, U, 'gold', .5, w[i])
    # vines round the forearms and the shins
    for s, m in SIDES:
        for A, B, turns, t0, t1, r in ((J['fore' + s], J['hand' + s], 2.6 if m < 0 else 1.9, .50, .98, .0023), (J['shin' + s], J['foot' + s], 2.4 if m > 0 else 1.8, .50, .97, .0028)):
            for ph in (0, .55):
                pts, up = [], []; n = 70
                for i in range(n):
                    t = i / (n - 1); c = A.lerp(B, t0 + (t1 - t0) * t); d = (B - A).normalized(); y = Vector((0, 1, 0)); y = (y - d * y.dot(d)).normalized(); x = d.cross(y); a = TAU * turns * t * m + ph * TAU + (.5 * math.sin(t * 9) if ph else 0); dr = x * math.cos(a) + y * math.sin(a); h = bt.ray_cast(c, dr, .12); p = h[0] if h[0] is not None else c + dr * .035; pts.append(np.array(p) + np.array(dr) * r * .8); up.append(np.array(dr))
                pts = np.array(pts); w = skin.near(pts); V, F, U = tube(pts, r * (1 - .35 * np.linspace(0, 1, n)) * (1 if not ph else .65), 6); P.add(V, F, U, 'bark' if not ph else 'green', .5, np.repeat(w, 6, 0))
                for i in range(4 if ph else 7, n - 2, 5 if ph else 9): d = pts[i + 1] - pts[i]; d /= np.linalg.norm(d); V, F, U = leaf('simple', rng.uniform(.015, .025), .0052, .25, .25); P.add(pose(V, pts[i], d * .8 + up[i] * .45 + np.cross(d, up[i]) * rng.choice((-.8, .8)), up[i]), F, U, 'willow' if ph else 'leaf', rng.random(), w[i])
    out.append(P.done('Mavka_Leaves', skin)); return out, skin, extra, {**G, **dict(shirt=shirt, skirt=skirt, soft=soft, vest=vest, sash=wring)}

def wreath(skin, surface):
    """surface(direction) gives the point on the hair where the wreath lies. Vines, sharp leaves, daisies, cornflowers and kalyna."""
    P = Pile(len(skin.names)); w = skin.one('head', 1)[0]; n = 96; ring = []
    for i in range(n): ring.append(surface(TAU * i / n))
    ring = np.array(ring)
    for _ in range(10): ring = (np.roll(ring, 1, 0) + np.roll(ring, -1, 0) + 2 * ring) / 4
    c = ring.mean(0); nr = ring - c; nr /= np.linalg.norm(nr, axis=1, keepdims=True); tg = np.roll(ring, -1, 0) - np.roll(ring, 1, 0); tg /= np.linalg.norm(tg, axis=1, keepdims=True); up = np.cross(nr, tg); up *= np.sign(up[:, 2:3]); g = lambda A, a: A[int(round(a / TAU * n)) % n]
    for k in range(4):
        a = np.arange(n + 1) % n; ph = TAU * (np.arange(n + 1) / n * (5 + k % 2) + k / 4); r = .0062 + .0012 * (k % 2); V, F, U = tube(ring[a] + nr[a] * (np.cos(ph) * r + .004)[:, None] + up[a] * (np.sin(ph) * r)[:, None], .0032 - .0006 * k, 6); P.add(V, F, U, 'bark' if k < 3 else 'green', .5, w)
    for i in range(128):
        a = rng.uniform(0, TAU) if i > 70 else TAU * i / 71; f = abs(((a / TAU + .5) % 1) - .5) * 2; L = rng.uniform(.034, .060) * (1.12 - .3 * f); sg = rng.choice((-1, 1)); d = g(tg, a) * sg * rng.uniform(.5, 1.) + g(up, a) * rng.uniform(-.25, 1.0) + g(nr, a) * rng.uniform(.25, .75); V, F, U = leaf('willow', L, L * rng.uniform(.13, .19), rng.uniform(-.1, .35), .25); P.add(pose(V, g(ring, a) + g(nr, a) * .005, d, g(nr, a) + g(up, a) * .3), F, U, ('leaf', 'leaf', 'willow', 'oak')[i % 4 if i % 8 else 3], rng.random(), w)
    for a, kind, r in ((.62, 'petal', .0225), (.90, 'blue', .0150), (1.22, 'petal', .0190), (-.85, 'petal', .0200), (-.55, 'blue', .0155), (-1.25, 'blue', .0145), (2.1, 'petal', .0200), (-2.2, 'petal', .0205), (2.9, 'blue', .0150), (3.6, 'petal', .0180), (.32, 'blue', .0135)): flower(P, kind, g(ring, a) + g(nr, a) * .016 + g(up, a) * .003, g(nr, a) + g(up, a) * .35 + (0, .2, 0), r, w)
    for a in (.76, 1.05, -.70, -1.05, 1.9, -1.9, -2.7): berries(P, g(ring, a) + g(nr, a) * .010 - g(up, a) * .004, g(nr, a) * .8 - g(up, a) * .5, w, 9, .0046)
    return P.done('Mavka_Wreath', skin)

def hide(body, grids):
    """What the clothes cover is cut away, so nothing pokes through."""
    v = coords(body.data); a = np.abs(v[:, 0]); gone = (v[:, 2] > .50) & (v[:, 2] < 1.285) & (a < .19) & ~((a > .150) & (v[:, 2] > 1.0)); 
    for s, m in SIDES:
        A, B, H = (np.array(J[k + s]) for k in ('arm', 'fore', 'hand')); d = B - A; t = ((v - A) @ d) / (d @ d); r = np.linalg.norm(v - A - np.outer(np.clip(t, 0, 1), d), axis=1); gone |= (t > -.3) & (t < 1.) & (r < .075) & (v[:, 0] * m > .118) & (v[:, 2] < 1.362); d = H - B; t = ((v - B) @ d) / (d @ d); r = np.linalg.norm(v - B - np.outer(np.clip(t, 0, 1), d), axis=1); gone |= (t > -.1) & (t < .20) & (r < .07)
    bm = bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(gone[q.index] for q in f.verts)], context='FACES'); bm.to_mesh(body.data); bm.free(); body.data.update()
