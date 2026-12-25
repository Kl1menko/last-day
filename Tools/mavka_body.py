"""Mavka: face, skin, eyes, lashes and skeleton. The anatomy is Blender Studio's CC0 base mesh, Art/Mavka/base_body.blend.
Metres, +Y forward, Z up, left hand at -X. Every mesh keeps its first position in the attribute 'rest', so textures do not swim when it moves."""
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__)); BASE = os.path.join(HERE, '..', 'Art', 'Mavka', 'base_body.blend')
EYE = np.array([.0329, .1219, 1.5345]); EYE_R = .012 * 1.14
rng = np.random.default_rng(7)

def ss(v, a, b):
    t = np.clip((np.asarray(v, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def coords(me): a = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', a); return a.reshape(-1, 3).astype(float)
def put(me, a): me.vertices.foreach_set('co', np.asarray(a, np.float32).ravel()); me.update()
def attr(me, name, a, kind='FLOAT_VECTOR'):
    at = me.attributes.get(name) or me.attributes.new(name, kind, 'POINT'); at.data.foreach_set('vector' if kind == 'FLOAT_VECTOR' else 'color', np.asarray(a, np.float32).ravel())
def link(name, me, *mats):
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); [me.materials.append(m) for m in mats]; return o
def mesh(name, v, f, uv=None, smooth=True):
    """uv: one pair for every vertex."""
    me = bpy.data.meshes.new(name); me.from_pydata(np.asarray(v).tolist(), [], np.asarray(f).tolist() if isinstance(f, np.ndarray) else f); me.update()
    if uv is not None:
        i = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', i); me.uv_layers.new(name='UVMap').data.foreach_set('uv', np.asarray(uv, np.float32)[i].ravel())
    if smooth: me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    return me
def only(objects):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objects]; bpy.context.view_layer.objects.active = objects[0]
def tree(o): return BVHTree.FromPolygons([tuple(v) for v in coords(o.data)], [tuple(p.vertices) for p in o.data.polygons])

# ---- shaders
class Mat:
    """Small language over shader nodes; positions come from 'rest'."""
    def __init__(self, name, view=(.5, .5, .5)):
        m = self.m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = (*view, 1); self.N, self.K = m.node_tree.nodes, m.node_tree.links
        self.p = next(x for x in self.N if x.type == 'BSDF_PRINCIPLED'); self.rest = self.a('rest', 1)
    def n(self, t, **k):
        x = self.N.new(t); [setattr(x, a, b) for a, b in k.items()]; return x
    def put(self, v, s):
        if hasattr(v, 'is_linked'): self.K.new(v, s)
        else: s.default_value = v
    def set(self, **k):
        for a, v in k.items(): self.put(v, self.p.inputs[a.replace('_', ' ')])
        return self
    def a(self, name, out=0): return self.n('ShaderNodeAttribute', attribute_name=name).outputs[out]
    def uv(self): return self.split(self.n('ShaderNodeUVMap').outputs[0])
    def split(self, v): x = self.n('ShaderNodeSeparateXYZ'); self.K.new(v, x.inputs[0]); return x.outputs
    def vec(self, *v): x = self.n('ShaderNodeCombineXYZ'); [self.put(q, x.inputs[i]) for i, q in enumerate(v)]; return x.outputs[0]
    def M(self, op, a, b=0., c=None):
        x = self.n('ShaderNodeMath', operation=op); self.put(a, x.inputs[0]); self.put(b, x.inputs[1]); c is None or self.put(c, x.inputs[2]); return x.outputs[0]
    def mul(self, *v):
        r = v[0]
        for q in v[1:]: r = self.M('MULTIPLY', r, q)
        return r
    def rg(self, v, a, b, c=0., d=1., soft=True):
        x = self.n('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP' if soft else 'LINEAR'); [self.put(q, x.inputs[i]) for i, q in enumerate((v, a, b, c, d))]; return x.outputs[0]
    def mix(self, f, a, b, mode='MIX'):
        x = self.n('ShaderNodeMix', data_type='RGBA', blend_type=mode); fix = lambda c: (*c, 1) if isinstance(c, tuple) and len(c) == 3 else c
        self.put(f, x.inputs[0]); self.put(fix(a), x.inputs[6]); self.put(fix(b), x.inputs[7]); return x.outputs[2]
    def noise(self, s, d=4, r=.6, at=None, sc=(1, 1, 1)):
        mp = self.n('ShaderNodeMapping'); mp.inputs['Scale'].default_value = sc; self.K.new(at or self.rest, mp.inputs[0])
        t = self.n('ShaderNodeTexNoise'); t.inputs['Scale'].default_value = s; t.inputs['Detail'].default_value = d; t.inputs['Roughness'].default_value = r; self.K.new(mp.outputs[0], t.inputs['Vector']); return t.outputs[0]
    def image(self, im, at, **k): x = self.n('ShaderNodeTexImage', image=im, **k); self.K.new(at, x.inputs[0]); return x.outputs
    def bump(self, h, dist=.0005, strength=1.):
        b = self.n('ShaderNodeBump'); b.inputs['Strength'].default_value = strength; b.inputs['Distance'].default_value = dist; self.K.new(h, b.inputs['Height']); self.K.new(b.outputs[0], self.p.inputs['Normal']); return self

def picture(name, a, data=False):
    """An image from a numpy array of rows from the bottom up."""
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h, alpha=True); full = np.ones((h, w, 4), np.float32); full[..., :a.shape[2]] = a
    im.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(full.ravel()); im.pack(); return im

def markings():
    """Pale green sprigs beside the eyes and a sign on the forehead; x is |x| from 0 to .1, y is z from 1.45 to 1.65."""
    w, h = 1024, 2048; X, Z = np.meshgrid((np.arange(w) + .5) / w * .1, 1.45 + (np.arange(h) + .5) / h * .2); out = np.zeros((h, w))
    def leaf(x, z, ang, l, b):
        c, s = math.cos(ang), math.sin(ang); u = ((X - x) * c + (Z - z) * s) / l; v = (-(X - x) * s + (Z - z) * c) / b; k = np.clip(u, 0, 1); edge = np.sin(np.pi * k ** .75); d = np.where((u > 0) & (u < 1), edge - abs(v), -1)
        out[:] = np.maximum(out, ss(d, 0, .25) * (1 - .75 * ss(.16 - abs(v), 0, .1) * (u < .85)))
    def stem(pts, r):
        for (a, b), (c, d) in zip(pts, pts[1:]):
            L = (c - a) ** 2 + (d - b) ** 2; t = np.clip(((X - a) * (c - a) + (Z - b) * (d - b)) / L, 0, 1); out[:] = np.maximum(out, ss(r - np.hypot(X - a - t * (c - a), Z - b - t * (d - b)), -.0001, .0002))
    q = [(.0555 + .010 * math.sin(t * 1.7), 1.518 + .040 * t) for t in np.linspace(0, 1, 14)]; stem(q, .00055)
    for i in range(1, 14, 2):
        a = math.atan2(q[i][1] - q[i - 1][1], q[i][0] - q[i - 1][0]); l = .0085 - .0003 * i
        leaf(*q[i], a + .85, l, l * .24); leaf(*q[i], a - .85, l, l * .24)
    leaf(*q[-1], 1.4, .010, .0024)
    leaf(0, 1.5745, math.pi / 2, .014, .0030); leaf(.0022, 1.5755, .95, .0095, .0021); leaf(.0036, 1.5735, .35, .0070, .0016)
    for x, z, r in ((0, 1.5705, .0011), (.0068, 1.5705, .0008), (0, 1.5665, .0008), (.030, 1.5195, .0008), (.0355, 1.5180, .0009), (.041, 1.5178, .0010), (.0465, 1.5192, .0009)): out[:] = np.maximum(out, ss(r - np.hypot(X - x, Z - z), 0, .0002))
    return picture('mavka_marks', out[..., None].repeat(3, 2).astype(np.float32), True)

def skin():
    q = Mat('Skin', (.75, .55, .45)); M, mul, rg, mix, noise = q.M, q.mul, q.rg, q.mix, q.noise; x, y, z = q.split(q.rest); s = q.n('ShaderNodeSeparateColor'); q.K.new(q.a('mask'), s.inputs[0]); lips, blush, scalp = s.outputs
    ax = M('ABSOLUTE', x)
    c = mix(rg(noise(28, 5), .35, .65), (.60, .39, .295), (.68, .47, .365)); c = mix(rg(noise(9, 3), .45, .7, 0., .30), c, (.52, .47, .32))
    c = mix(mul(blush, .42), c, (.62, .20, .16))
    # The forest shows through: fingers, feet and ears turn green, thin veins run under the skin.
    far = M('MAXIMUM', M('MAXIMUM', rg(z, .22, .02, 0., .55), rg(ax, .34, .42, 0., .60)), mul(rg(ax, .078, .098), rg(z, 1.48, 1.52), .55)); c = mix(far, c, (.27, .36, .17))
    v = q.n('ShaderNodeTexVoronoi', feature='DISTANCE_TO_EDGE'); v.inputs['Scale'].default_value = 26; w = q.n('ShaderNodeVectorMath', operation='ADD'); q.K.new(q.rest, w.inputs[0]); q.K.new(q.vec(mul(noise(14), .05), mul(noise(17), .05), 0.), w.inputs[1]); q.K.new(w.outputs[0], v.inputs['Vector'])
    c = mix(mul(rg(v.outputs[0], .07, .0), rg(noise(5), .45, .6), M('MAXIMUM', far, .06), .55), c, (.12, .26, .11))
    fr = q.n('ShaderNodeTexVoronoi'); fr.inputs['Scale'].default_value = 300; q.K.new(q.rest, fr.inputs['Vector']); sp = q.n('ShaderNodeSeparateColor'); q.K.new(fr.outputs['Color'], sp.inputs[0])
    face = mul(rg(y, .11, .14), rg(M('ABSOLUTE', M('SUBTRACT', z, 1.514)), .026, .006), rg(ax, .062, .035)); c = mix(mul(rg(fr.outputs['Distance'], .30, .10), rg(sp.outputs[0], .45, .5), face, .42), c, (.30, .15, .065))
    c = mix(mul(lips, .85), c, mix(rg(noise(60, 4, .6, sc=(4, 1, 1)), .3, .7), (.36, .085, .075), (.50, .16, .13)))
    mk = q.image(q_marks(), q.vec(M('MULTIPLY', ax, 10.), M('MULTIPLY', M('SUBTRACT', z, 1.45), 5.), 0.), extension='CLIP')[0]; front = mul(mk, rg(y, .05, .075)); c = mix(mul(front, .88), c, (.065, .20, .055))
    c = mix(scalp, c, (.018, .024, .012))
    q.set(Base_Color=c, Roughness=M('ADD', M('SUBTRACT', rg(noise(40), .3, .7, .42, .56), mul(lips, .16)), mul(scalp, .4)), Subsurface_Weight=M('SUBTRACT', .22, mul(scalp, .22)), Subsurface_Radius=(1., .35, .2), Subsurface_Scale=.006, Specular_IOR_Level=M('SUBTRACT', .42, mul(scalp, .36)), Emission_Color=(.25, .9, .2, 1), Emission_Strength=mul(front, .06))
    pores = q.n('ShaderNodeTexVoronoi'); pores.inputs['Scale'].default_value = 900; q.K.new(q.rest, pores.inputs['Vector'])
    return q.bump(M('ADD', mul(pores.outputs[0], .5), M('ADD', noise(260, 3), mul(lips, noise(420, 2, .5, sc=(1, .2, .2)), 2.))), .00022, .55).m

_marks = []
def q_marks():
    if not _marks: _marks.append(markings())
    return _marks[0]

def eye_material():
    """'rest' here is the direction from the middle of the eyeball."""
    q = Mat('Eye', (.8, .8, .75)); M, mul, rg, mix = q.M, q.mul, q.rg, q.mix; x, y, z = q.split(q.rest); r = M('SQRT', M('ADD', mul(x, x), mul(z, z))); r = M('ADD', r, mul(M('LESS_THAN', y, 0.), 2.))
    a = M('ARCTAN2', z, x); ray = q.noise(1., 5, .7, q.vec(M('MULTIPLY', M('COSINE', a), 7.), M('MULTIPLY', M('SINE', a), 7.), mul(r, 2.5))); R0 = .535
    iris = mix(rg(ray, .35, .68), (.030, .115, .030), (.26, .43, .075)); iris = mix(mul(rg(r, .36, .19), rg(ray, .3, .6, .4, 1.)), iris, (.62, .42, .06)); iris = mix(rg(r, R0 - .11, R0 - .01), iris, (.008, .025, .010))
    iris = mix(rg(r, .200, .175), iris, (.002, .002, .002)); white = mix(rg(r, .6, 1.), (.72, .70, .64), (.60, .42, .36)); vein = q.noise(5, 6, .75); white = mix(mul(rg(M('ABSOLUTE', M('SUBTRACT', vein, .5)), .018, .0), rg(r, .65, .95), .5), white, (.50, .10, .08))
    f = rg(r, R0 + .015, R0 - .02); c = mix(f, white, iris)
    q.set(Base_Color=c, Roughness=.22, Coat_Weight=1., Coat_Roughness=.02, Emission_Color=iris, Emission_Strength=mul(f, rg(r, .18, .24), .09), Specular_IOR_Level=.5); return q.m

def hair_solid(name='Lash', c=(.010, .010, .006)): return Mat(name, c).set(Base_Color=(*c, 1), Roughness=.55).m

# ---- shape of the face
def sculpt(v):
    v = v.copy(); m = np.sign(v[:, 0]); a = np.abs(v[:, 0]); y, z = v[:, 1].copy(), v[:, 2].copy(); head = ss(z, 1.40, 1.44); front = ss(y, .02, .09)
    # jaw and chin narrower, cheekbones a little out
    a *= 1 - .115 * ss(z, 1.500, 1.440) * front * ss(z, 1.405, 1.425); a += .0020 * np.exp(-(((a - .052) / .016) ** 2 + ((z - 1.512) / .012) ** 2)) * front
    z += -.0030 * np.exp(-((a / .02) ** 2 + ((z - 1.428) / .014) ** 2)) * ss(y, .09, .13)
    # nose: slimmer and shorter
    n = np.exp(-((a / .022) ** 4)) * ss(y, .138, .150) * ss(z, 1.484, 1.492) * ss(z, 1.545, 1.525); a *= 1 - .17 * n; z += .0022 * n * ss(z, 1.530, 1.500); y -= .0022 * n * ss(y, .15, .167)
    # lips fuller
    l = np.exp(-((a / .024) ** 4 + ((z - 1.4662) / .0125) ** 4)) * ss(y, .115, .140); z += (z - 1.4662) * .20 * l; y += .0013 * l * ss(np.abs(z - 1.4662), .001, .004); a *= 1 - .05 * l
    p = np.stack([a, y, z], 1); d = np.linalg.norm(p - EYE, axis=1); w = ss(d, .036, .017); p += (p - EYE) * (.14 * w)[:, None]
    k = np.exp(-(((p[:, 0] - .0475) / .009) ** 2 + ((p[:, 2] - 1.5335) / .010) ** 2)) * front; p[:, 2] += .0021 * k
    # ears drawn to a point, up and back
    e = ss(a, .066, .074) * ss(p[:, 2], 1.505, 1.538) * (y > .02) * (y < .065) * (p[:, 2] < 1.545); e = e ** 1.3; p += e[:, None] * np.array([.0060, -.0170, .0300])
    p[:, 0] *= np.where(m == 0, 1, m); return p

def edges_of_eyes(body, eyes):
    """Where the lids end: for every x of the right eye the lowest and the highest z at which the eyeball is seen from the front."""
    b, e = tree(body), tree(eyes); out = []
    for x in np.linspace(EYE[0] - .017, EYE[0] + .017, 69):
        seen = []
        for z in np.arange(EYE[2] - .012, EYE[2] + .013, .00025):
            h, g = e.ray_cast((x, .3, z), (0, -1, 0))[0], b.ray_cast((x, .3, z), (0, -1, 0))[0]
            if h and (not g or h.y > g.y): seen.append((z, h.y))
        if len(seen) > 3: out.append((x, *seen[0], *seen[-1]))
    # The corners, where both lids meet.
    a = np.array(out); c = lambda q, dx: [q[0] + dx, (q[1] + q[3]) / 2, q[2] - .002, (q[1] + q[3]) / 2, q[2] - .002]
    return np.array([c(a[0], -.0035)] + a.tolist() + [c(a[-1], .0040)])

def hairs(roots, ways, ends, l, r, seg=4):
    """Thin pointed hairs: start, first direction, last direction."""
    V, F = [], []
    for a, d, e, ln, rr in zip(roots, ways, ends, l, r):
        p = np.array(a, float); base = len(V); side = np.cross(d, (0, 0, 1.)) if abs(d[2]) < .9 else np.cross(d, (1., 0, 0)); side /= np.linalg.norm(side)
        for i in range(seg + 1):
            t = i / seg; w = np.array(d) * (1 - t) + np.array(e) * t; w /= np.linalg.norm(w); up = np.cross(side, w); up /= np.linalg.norm(up); k = rr * (1 - t) ** .7 + 1e-5
            V += [p + side * k, p - side * k * .5 + up * k * .87, p - side * k * .5 - up * k * .87]; p = p + w * ln / seg
        for i in range(seg):
            for j in range(3): a0 = base + i * 3; F.append((a0 + j, a0 + (j + 1) % 3, a0 + 3 + (j + 1) % 3, a0 + 3 + j))
    return V, F

def lashes_and_brows(body, lid):
    V, F = [], []
    def add(v, f): n = len(V); V.extend(v); F.extend([tuple(i + n for i in q) for q in f])
    x0, x1 = lid[1, 0], lid[-2, 0]
    for top, n, L in ((True, 78, .0092), (False, 40, .0042)):
        t = np.sort(rng.uniform(.03 if top else .2, .99, n)); x = x0 + (x1 - x0) * t; j = (4, 3) if top else (2, 1); y, z = np.interp(x, lid[:, 0], lid[:, j[0]]), np.interp(x, lid[:, 0], lid[:, j[1]])
        out = (t - .42) * 1.5 + rng.normal(0, .09, n); s = 1 if top else -1; way = np.stack([out * .7, np.full(n, 1.), s * np.full(n, .12)], 1); end = np.stack([out, np.full(n, .55), s * (1.15 if top else .8) * np.ones(n)], 1)
        ln = L * (.55 + .55 * np.sin(np.pi * np.clip(t * .8 + .12, 0, 1))) * rng.uniform(.8, 1.1, n); roots = np.stack([x, y + .0004, z + s * .0002], 1)
        add(*hairs(roots, way / np.linalg.norm(way, axis=1)[:, None], end / np.linalg.norm(end, axis=1)[:, None], ln, np.full(n, .00016 if top else .00010)))
    b = tree(body); R, W, E_, Ls = [], [], [], []
    for _ in range(330):
        t = rng.uniform(0, 1) ** .9; mid = 1.5520 + .0078 * math.sin(math.pi * min(t * .72 + .06, 1)) - .0035 * t ** 3; thick = .0036 * (1 - t) ** .5 * min(1, t * 6 + .45); x = .0125 + .0440 * t; u = rng.uniform(-1, 1); z = mid + u * thick
        h = b.ray_cast((x, .3, z), (0, -1, 0))
        if h[0] is None: continue
        n = np.array(h[1]); ang = (1.15 * (1 - t) ** 2.2 + .22 - .55 * t) - u * .35 + rng.normal(0, .10); d = np.array([math.cos(ang), 0, math.sin(ang)]); d = d - n * d.dot(n) + n * .16; d /= np.linalg.norm(d); e = d - n * .22; R.append(np.array(h[0])); W.append(d); E_.append(e / np.linalg.norm(e)); Ls.append(rng.uniform(.0050, .0078) * (1 - .3 * t))
    add(*hairs(R, W, E_, Ls, [.00013] * len(R), 3)); V = np.array(V); F2 = [tuple(i + len(V) for i in q[::-1]) for q in F]
    return np.concatenate([V, V * (-1, 1, 1)]), F + F2

def close_lids(v, lid, k=1.):
    """The upper lid turns about the middle of the eye down to the lower one."""
    v = v.copy(); m = np.where(v[:, 0] < 0, -1, 1); p = v * np.stack([m, 0 * m + 1, 0 * m + 1], 1); q = p - EYE; ang = np.arctan2(q[:, 2], q[:, 1]); rad = np.hypot(q[:, 1], q[:, 2]); f = lambda i, j: np.arctan2(np.interp(p[:, 0], lid[:, 0], lid[:, i], 0, 0) - EYE[2], np.interp(p[:, 0], lid[:, 0], lid[:, j]) - EYE[1])
    top, low = f(3, 4), f(1, 2); inside = (p[:, 0] > lid[0, 0]) & (p[:, 0] < lid[-1, 0]); gap = np.where(inside, top - low, 0); mid = (top + low) / 2
    near = ss(np.linalg.norm(q, axis=1), .0245, .0175) * (q[:, 1] > .001); up = near * (ang > mid) * ss(ang, top + .75, top + .12); dn = near * (ang <= mid) * ss(ang, low - .5, low - .05)
    ang2 = ang - up * gap * .90 * k + dn * gap * .07 * k; out = p.copy(); push = 1 + .012 * up * k; out[:, 1] = EYE[1] + rad * push * np.cos(ang2); out[:, 2] = EYE[2] + rad * push * np.sin(ang2); return out * np.stack([m, 0 * m + 1, 0 * m + 1], 1)

def smile(v, k=1.):
    a = np.abs(v[:, 0]); m = np.sign(v[:, 0]); c = np.exp(-(((a - .0235) / .013) ** 2 + ((v[:, 2] - 1.4655) / .012) ** 2)) * ss(v[:, 1], .09, .12); ch = np.exp(-(((a - .040) / .015) ** 2 + ((v[:, 2] - 1.496) / .013) ** 2)) * ss(v[:, 1], .08, .11)
    return v + k * np.stack([m * (.0036 * c + .0010 * ch), -.0022 * c + .0020 * ch, .0048 * c + .0026 * ch], 1)

# ---- skeleton
SIDES = (('L', -1), ('R', 1)); FINGERS = dict(thumb=(84, 85, 86, 87), index=(88, 89, 90, 91), middle=(92, 93, 94, 95), ring=(96, 97, 98, 99), pinky=(100, 101, 102, 103)); J = {}
def joints(me, v):
    fs = np.empty(len(me.polygons), int); me.attributes['.sculpt_face_set'].data.foreach_get('value', fs); sets = {}
    for p, k in zip(me.polygons, fs): sets.setdefault(int(k), set()).update(p.vertices)
    right = dict(arm=(.150, -.022, 1.325), fore=(.2345, -.034, 1.080), hand=(.345, .040, .862), leg=(.088, .010, .885), shin=(.108, .000, .475), foot=(.128, -.040, .085), ball=(.160, .072, .022), toe=(.172, .125, .014))
    for k, p in right.items():
        for s, m in SIDES: J[k + s] = Vector((m * p[0], p[1], p[2]))
    for f, ids in FINGERS.items():
        ring = lambda a, b: v[list(sets[a] & sets[b])].mean(0); hand = set().union(*(sets[i] for i in (10,)))
        pts = [v[list(sets[ids[0]] & hand)].mean(0) if sets[ids[0]] & hand else v[list(sets[ids[0]])].mean(0), ring(ids[0], ids[1]), ring(ids[1], ids[2])]; pts.append(pts[2] + (v[list(sets[ids[2]])].mean(0) - pts[2]) * 1.9)
        for i, p in enumerate(pts):
            for s, m in SIDES: J[f'{f}{i}{s}'] = Vector((m * p[0], p[1], p[2]))
    J.update(hips=Vector((0, .015, .945)), spine=Vector((0, .030, 1.045)), chest=Vector((0, .020, 1.180)), neck=Vector((0, -.012, 1.372)), head=Vector((0, .022, 1.455)), top=Vector((0, .030, 1.640)))
    for s, m in SIDES: J['eye' + s] = Vector((m * EYE[0], EYE[1], EYE[2])); J['look' + s] = J['eye' + s] + Vector((0, .03, 0))

def bones():
    B = [('hips', 'hips', 'spine', None), ('spine', 'spine', 'chest', 'hips'), ('chest', 'chest', 'neck', 'spine'), ('neck', 'neck', 'head', 'chest'), ('head', 'head', 'top', 'neck')]
    for s, _ in SIDES:
        B += [(b + s, b + s, z + s, p if p in ('chest', 'hips') else p + s) for b, z, p in (('arm', 'fore', 'chest'), ('fore', 'hand', 'arm'), ('hand', 'middle0', 'fore'), ('leg', 'shin', 'hips'), ('shin', 'foot', 'leg'), ('foot', 'ball', 'shin'), ('ball', 'toe', 'foot'))]
        for f in FINGERS: B += [(f'{f}{i}{s}', f'{f}{i}{s}', f'{f}{i + 1}{s}', f'{f}{i - 1}{s}' if i else 'hand' + s) for i in range(3)]
        B.append(('eye' + s, 'eye' + s, 'look' + s, 'head'))
    return B

def armature(extra=()):
    """extra: (bone, head, tail, parent) for hair and skirt."""
    data = bpy.data.armatures.new('Mavka_Rig'); o = bpy.data.objects.new('Mavka_Rig', data); bpy.context.scene.collection.objects.link(o); only([o]); bpy.ops.object.mode_set(mode='EDIT')
    for b, a, z, p in [(b, J[a], J[z], p) for b, a, z, p in bones()] + list(extra):
        e = data.edit_bones.new(b); e.head, e.tail = a, z; e.roll = 0
        if p: e.parent = data.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT'); data.display_type = 'STICK'; o.show_in_front = True
    for b in o.pose.bones: b.rotation_mode = 'QUATERNION'
    return o

def build_body(level=1):
    with bpy.data.libraries.load(BASE) as (_, b): b.objects = ['GEO-body_female_realistic', 'GEO-body_female_realistic.eye.L', 'GEO-body_female_realistic.eye.R']
    body, *eyes = b.objects; [bpy.context.scene.collection.objects.link(o) for o in b.objects]; body.name = 'Mavka_Body'; body.data.materials.clear()
    # The shape is changed on the coarse mesh; the fine detail rides on it.
    v = sculpt(coords(body.data)); put(body.data, v); joints(body.data, v); lipset = np.zeros(len(v))
    rig = armature(); only([body, rig]); bpy.context.view_layer.objects.active = rig; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    empty = sum(1 for q in body.data.vertices if not q.groups); print('WEIGHTS: vertices without a bone', empty, 'of', len(v)); body.modifiers.remove(next(m for m in body.modifiers if m.type == 'ARMATURE')); body.parent = None
    mr = next(m for m in body.modifiers if m.type == 'MULTIRES'); mr.levels = level; only([body]); bpy.ops.object.modifier_apply(modifier=mr.name)
    for g in [g for g in body.vertex_groups if g.name.startswith('eye')]: body.vertex_groups.remove(g)
    if 'custom_normal' in body.data.attributes: body.data.attributes.remove(body.data.attributes['custom_normal'])
    body.data.polygons.foreach_set('use_smooth', [True] * len(body.data.polygons)); bpy.data.objects.remove(rig)
    for o, m in zip(eyes, (-1, 1)):
        e = coords(o.data); c = (e.min(0) + e.max(0)) / 2; e = (e - c) / ((e.max(0) - e.min(0)).mean() / 2); attr(o.data, 'rest', e); put(o.data, e * EYE_R + EYE * (m, 1, 1)); o.data.polygons.foreach_set('use_smooth', [True] * len(o.data.polygons)); o.vertex_groups.new(name='eyeL' if m < 0 else 'eyeR').add(range(len(e)), 1, 'REPLACE'); o.data.materials.clear()
    em = eye_material(); [o.data.materials.append(em) for o in eyes]; only(eyes); bpy.ops.object.join(); eyes = bpy.context.object; eyes.name = 'Mavka_Eyes'
    lid = edges_of_eyes(body, eyes); 
    # A calmer look: the lids rest a little lower.
    put(body.data, close_lids(coords(body.data), lid, .13)); lid = edges_of_eyes(body, eyes); print('LIDS', len(lid), lid[len(lid) // 2].round(4).tolist())
    v = coords(body.data); a, y, z = np.abs(v[:, 0]), v[:, 1], v[:, 2]
    # lips: bow above, round below
    u = np.clip(a / .0245, 0, 1); hi = 1.4666 + (.0128 - .0030 * np.exp(-(a / .0032) ** 2)) * (1 - u ** 2.1); lo = 1.4662 - .0118 * (1 - u ** 2.4); lips = ss(z, lo - .0006, lo + .0010) * ss(z, hi + .0006, hi - .0010) * ss(y, .118, .130) * (a < .026)
    blush = np.exp(-(((a - .046) / .017) ** 2 + ((z - 1.502) / .015) ** 2)) * ss(y, .06, .09) + .7 * np.exp(-((a / .013) ** 2 + ((z - 1.502) / .010) ** 2)) * ss(y, .15, .16) + .5 * ss(a, .078, .09) * (z > 1.48)
    line = 1.606 - .010 * ss(a, .0, .03) - .050 * ss(a, .040, .068) ** 1.3; back = ss(y, .085, .060); scalp = np.maximum(ss(z, line - .003, line + .005), back * ss(z, 1.478, 1.492) * ss(y, .024, .012)); scalp = np.maximum(scalp, ss(y, .062, .050) * ss(z, 1.547, 1.556)); scalp *= 1 - ss(a, .0785, .083) * (z < 1.60)
    attr(body.data, 'mask', np.stack([lips, np.clip(blush, 0, 1), scalp, np.ones(len(v))], 1), 'FLOAT_COLOR'); body.data.materials.append(skin())
    V, F = lashes_and_brows(body, lid); me = mesh('lash', V, F); lash = link('lash', me, hair_solid()); lash.vertex_groups.new(name='head').add(range(len(V)), 1, 'REPLACE'); attr(me, 'mask', np.zeros((len(V), 4)), 'FLOAT_COLOR'); only([body, lash]); bpy.ops.object.join()
    v = coords(body.data); attr(body.data, 'rest', v); return body, eyes, lid

def add_faces(body, lid):
    """Shape keys come last: nothing may change the mesh after them."""
    v = coords(body.data); body.shape_key_add(name='Basis')
    for name, f in (('Blink', close_lids(v, lid)), ('Smile', smile(v))): k = body.shape_key_add(name=name, from_mix=False); k.data.foreach_set('co', np.asarray(f, np.float32).ravel()); k.value = 0

# ---- photo studio
def studio(night=False):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.use_denoising = True; sc.render.threads_mode = 'FIXED'; sc.view_settings.view_transform = 'AgX'; sc.cycles.transparent_max_bounces = 24; sc.render.use_persistent_data = True
    w = sc.world = bpy.data.worlds.new('sky'); w.use_nodes = True; bg = next(x for x in w.node_tree.nodes if x.type == 'BACKGROUND'); bg.inputs[0].default_value = (.20, .27, .22, 1); bg.inputs[1].default_value = .55
    def lamp(name, at, to, e, size, c):
        l = bpy.data.objects.new(name, bpy.data.lights.new(name, 'AREA')); l.data.energy = e; l.data.size = size; l.data.color = c; l.location = at; l.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(l)
    lamp('key', (-1.9, 2.6, 2.6), (0, 0, 1.15), 68, 1.2, (1, .90, .76)); lamp('fill', (2.6, 2.2, 1.4), (0, 0, 1.1), 28, 2.4, (.72, .88, 1)); lamp('rim', (1.6, -2.4, 2.7), (0, 0, 1.2), 130, 1., (.78, 1, .70)); lamp('rim2', (-2.2, -1.8, 1.8), (0, 0, 1.2), 50, 1., (1, .85, .6))
    # A round bowl of moss that turns into mist, and fireflies; only the camera sees the bowl.
    prof = [(0, 0), (3, 0), (5, .15), (6.5, .9), (7.5, 2.5), (8, 6), (7, 9)]; n = 64; V = [(r * math.cos(6.28319 * i / n), r * math.sin(6.28319 * i / n), z) for r, z in prof[1:] for i in range(n)] + [(0, 0, 0)]; F = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(prof) - 2) for i in range(n)] + [(i, (i + 1) % n, len(V) - 1) for i in range(n)]
    me = mesh('floor', V, F); attr(me, 'rest', np.array(V)); q = Mat('Floor'); x, y, z = q.split(q.rest); r = q.M('SQRT', q.M('ADD', q.mul(x, x), q.mul(y, y))); f = q.rg(r, 1.3, 5.); moss = q.mix(q.rg(q.noise(7, 6, .7), .35, .65), (.020, .034, .012), (.060, .085, .026)); mist = q.mix(q.rg(q.noise(.35, 4, .6), .35, .7), (.010, .028, .020), (.040, .085, .055))
    q.set(Base_Color=q.mix(f, moss, (0., 0., 0.)), Roughness=1., Specular_IOR_Level=0., Emission_Color=mist, Emission_Strength=q.mul(f, q.rg(z, 7., .5, .30, 1.0))); q.bump(q.noise(30, 6, .7), .02, .8); o = link('Studio_Floor', me, q.m); o.visible_diffuse = o.visible_shadow = o.visible_glossy = False
    glow = Mat('Firefly').set(Emission_Color=(.75, 1., .30, 1), Emission_Strength=7.).m; FV, FF = [], []
    for k in range(46):
        a = rng.uniform(0, 6.283); d = rng.uniform(.75, 3.); c = np.array([math.cos(a) * d, math.sin(a) * d, rng.uniform(.1, 2.3)]); r = rng.uniform(.0025, .006); b = len(FV); FV += [tuple(c + r * np.array(p)) for p in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]; FF += [(b + i, b + j, b + e) for i in (0, 1) for j in (2, 3) for e in (4, 5)]
    link('Studio_Fireflies', mesh('flies', FV, FF), glow)
    c = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(c); sc.camera = c

def shoot(path, eye, to, lens=85, size=(700, 700), samples=24, threads=8):
    sc = bpy.context.scene; c = sc.camera; c.location = eye; c.rotation_euler = (Vector(to) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler(); c.data.lens = lens; sc.render.threads = threads; sc.cycles.samples = samples; sc.render.resolution_x, sc.render.resolution_y = size; sc.render.filepath = path; bpy.ops.render.render(write_still=True)
