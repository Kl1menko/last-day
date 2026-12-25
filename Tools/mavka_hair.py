"""Mavka's hair: long wavy locks on flat strips with a painted strand texture, two thin braids and loose hairs. Every lock is combed step by step over the head, the shoulders and the dress."""
from mavka_dress import *

HAIR, LINKS = ('FL', 'FR', 'B0', 'B1', 'B2', 'B3', 'B4'), 5

def strands(w=1536, h=1024, strips=6):
    """Alpha, brightness and height of single hairs; a strip runs along y from the root (0) to the tip (1)."""
    a = np.zeros((h, w), np.float32); tone = np.zeros((h, w), np.float32); hgt = np.zeros((h, w), np.float32); sw = w // strips; y = np.linspace(0, 1, h)
    for s in range(strips):
        n = (110, 96, 84, 70, 46, 24)[s]
        for k in range(n):
            x0 = np.clip(rng.normal(.5, .23), .07, .93) if s > 3 else rng.uniform(.06, .94); ph = rng.uniform(0, 6.28, 2); amp = rng.uniform(.005, .035); gather = 1 - .55 * y ** 2; cx = .5 + (x0 - .5) * gather + amp * np.sin(y * rng.uniform(3, 9) + ph[0]) * y + .4 * amp * np.sin(y * 19 + ph[1]) * y; end = 1 - rng.beta(1.2, 3.2) * .55; start = 0 if s < 5 else rng.uniform(0, .1); rad = rng.uniform(1.5, 3.4) * (1 - .55 * y); t = rng.uniform(.25, 1); z = rng.uniform(.3, 1); on = (y < end) & (y >= start); fade = ss(end - y, 0, .10)
            for j in np.nonzero(on)[0]:
                c = (s + cx[j]) * sw; r = max(rad[j] * (.35 + .65 * fade[j]), .5); i0, i1 = max(int(c - r - 1), s * sw), min(int(c + r + 2), (s + 1) * sw); i = np.arange(i0, i1); d = np.abs(i + .5 - c); al = np.clip(r - d + .5, 0, 1); hh = z * np.sqrt(np.clip(1 - (d / (r + .5)) ** 2, 0, 1)); m = (al > .3) & (hh > hgt[j, i0:i1]); a[j, i0:i1] = np.maximum(a[j, i0:i1], al); hgt[j, i0:i1][m] = hh[m]; tone[j, i0:i1][m] = t
    return picture('hair_strands', np.stack([tone, hgt, a, a], 2), True)

def hair_material(solid=False):
    q = Mat('Hair_Braid' if solid else 'Hair', (.05, .07, .03)); M, mul, rg, mix = q.M, q.mul, q.rg, q.mix; along = q.a('along', 2); tone = q.a('tone', 2)
    if solid: u, v, _ = q.uv(); t = q.noise(1, 3, .6, q.vec(mul(v, 26.), mul(u, 9.), tone)); alpha = 1.; h = t
    else: im = q.image(_tex(), q.n('ShaderNodeUVMap').outputs[0]); s = q.n('ShaderNodeSeparateColor'); q.K.new(im[0], s.inputs[0]); t, h, _ = s.outputs; alpha = rg(im[1], .25, .75)
    f = M('ADD', mul(t, .55), mul(tone, .45)); dark = mix(f, (.0085, .0075, .0040), (.040, .034, .015)); green = mix(f, (.013, .032, .008), (.085, .135, .030)); c = mix(M('MULTIPLY', rg(M('ADD', along, mul(M('SUBTRACT', tone, .5), .45)), .22, 1.0), .88), dark, green); c = mix(mul(rg(tone, .90, .95), rg(along, .15, .5), .6), c, (.17, .19, .035))
    q.set(Base_Color=c, Roughness=.52, Specular_IOR_Level=.24, Anisotropic=.5, Alpha=alpha, Sheen_Weight=.12); return q.bump(h, .0011, .75).m
_t = []
def _tex():
    if not _t: _t.append(strands())
    return _t[0]

def collider(body, G):
    """Everything the hair may not enter, faces looking outwards."""
    V, F = [], []; n = 0
    def add(v, f):
        nonlocal n
        V.extend(map(tuple, v)); F.extend([tuple(i + n for i in q) for q in f]); n += len(v)
    v = coords(body.data); add(v, [tuple(p.vertices) for p in body.data.polygons if max(v[i][2] for i in p.vertices) > 1.28 and p.material_index == 0 and not (max(abs(v[i][0]) for i in p.vertices) > .0785 and v[p.vertices[0]][2] > 1.47)])
    for name, off in (('shirt', .001), ('vest', .003), ('sleeveL', .002), ('sleeveR', .002), ('soft', .036)):
        g = G[name]; P = g.P + g.Nn * off; nv, nu = g.nv, g.nu; f = [(j * nu + i, j * nu + (i + 1) % nu, (j + 1) * nu + (i + 1) % nu, (j + 1) * nu + i) for j in range(nv - 1) for i in range(nu)]; a, b, _, d = f[nu * (nv // 2)]; p = P.reshape(-1, 3); flip = np.cross(p[b] - p[a], p[d] - p[a]) @ g.Nn[nv // 2, 0] < 0; add(p, [q[::-1] for q in f] if flip else f)
    return BVHTree.FromPolygons(V, F)

def comb(tr, root, n0, side, front, lift, length, ds=.011, lane=0.):
    """One lock from its root; returns points and the directions away from the body."""
    p = np.array(root); x, y, z = root; fwd = ss(y, .04, .10); v = np.array([side * (.55 * min(1, abs(x) / .035 + ss(y, -.02, .03)) + .35 * fwd), -.55 - .25 * fwd, .10 + .25 * fwd - 1.1 * ss(y, .0, -.05)]); v -= n0 * v.dot(n0) * .8; v /= np.linalg.norm(v); pts, ups = [p.copy()], [n0.copy()]; up = n0.copy(); s = 0
    while s < length:
        k = ss(s, .02, .12); g = np.array([0, 0, -1.])
        if 1.33 < p[2] < 1.54 and s > .04:
            tx, ty = (side * (.078 + .040 * lane), .085) if front else (lane * .135, -.115); w = 5.5 * ss(p[2], 1.54, 1.46); g += np.array([np.clip((tx - p[0]) * w, -.7, .7), np.clip((ty - p[1]) * w, -.7, .7), 0])
        elif p[2] <= 1.33: g += np.array([np.clip(((side * (.082 + .040 * lane) if front else lane * .150) - p[0]) * 1.5, -.25, .25), 0, 0])
        v = v * (1 - .22 * k - .05) + g * (.22 * k + .05); v /= np.linalg.norm(v); p = p + v * ds; h, n, _, d = tr.find_nearest(Vector(p), .16); want = .0025 + lift * ss(s, 0, .06)
        if h is not None:
            n = np.array(n); h = np.array(h); sd = (p - h) @ n
            if sd < want: p = p + n * (want - sd); v = v - n * min(v @ n, 0); v /= max(np.linalg.norm(v), 1e-6)
            n = n * (1, 1, 1 if p[2] > 1.56 else .25); n /= max(np.linalg.norm(n), 1e-6)
            if d < .06: up = up * .72 + n * .28; up /= np.linalg.norm(up)
        pts.append(p.copy()); ups.append(up.copy()); s += ds
    P, U = np.array(pts), np.array(ups)
    for _ in range(7): P[1:-1] = (P[:-2] + P[2:] + 2 * P[1:-1]) / 4; U[1:-1] = (U[:-2] + U[2:] + 2 * U[1:-1]) / 4
    return P, U / np.linalg.norm(U, axis=1, keepdims=True)

def resample(P, U, n):
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]); t = np.linspace(0, s[-1], n); f = lambda A: np.stack([np.interp(t, s, A[:, c]) for c in range(3)], 1); return f(P), f(U), t

def build_hair(body, G, n_locks=560, seg=30):
    """Returns locks as data; bones are made from them, then the meshes."""
    tr = collider(body, G); v = coords(body.data); m = np.empty(len(v) * 4, np.float32); body.data.attributes['mask'].data.foreach_get('color', m); scalp = m.reshape(-1, 4)[:, 2]; no = np.empty(len(v) * 3, np.float32); body.data.vertices.foreach_get('normal', no); no = no.reshape(-1, 3).astype(float)
    ids = np.nonzero((scalp > .55) & (np.abs(v[:, 0]) < .0785))[0]; pick = []; pool = rng.permutation(ids); gap = .0065
    # Roots spread evenly over the scalp.
    while len(pick) < n_locks and gap > .001:
        kd = KDTree(len(pick) + 1); [kd.insert(v[i], k) for k, i in enumerate(pick)]; kd.balance()
        for i in pool:
            if len(pick) >= n_locks: break
            if not pick or min((np.linalg.norm(v[i] - v[j]) for j in pick), default=9) > gap: pick.append(i)
        gap *= .75
    clump = rng.uniform(0, TAU, 64); locks = []
    for k, i in enumerate(pick):
        r, n0 = v[i], no[i]; side = np.sign(r[0]) or 1; part = abs(r[0]) < .012 and r[1] > -.02; ang = math.atan2(abs(r[0]), r[1] - .02); front = r[1] > .028 and rng.random() < .55 and r[2] > 1.53; lane = np.clip(side * abs(r[0]) / .075 + rng.normal(0, .22), -1, 1) if not front else rng.uniform(-.6, 1.); layer = rng.random(); lift = .003 + .017 * layer * (1 - .45 * part); L = rng.uniform(.62, .80) if front else rng.uniform(.70, .92); L *= .72 + .28 * rng.random() ** .5
        P, U = comb(tr, r - n0 * .001, n0, side, front, lift, L, lane=lane)
        if np.abs(P[P[:, 2] > 1.44, 0]).max() > .112 or np.abs(P[:, 0]).max() > .185: continue        # a loop standing off the head
        P, U, t = resample(P, U, seg + 1); T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); S = np.cross(T, U); S /= np.linalg.norm(S, axis=1, keepdims=True); N = np.cross(S, T)
        ph = clump[int((lane + 1) * 6) + (20 if front else 0) + (32 if side > 0 else 0)] + rng.normal(0, .55); wl = rng.uniform(.105, .15); A = .0145 * ss(t, .10, .42) * rng.uniform(.6, 1.25); P = P + S * (A * np.sin(TAU * t / wl + ph))[:, None] + N * (A * .55 * (1 + np.cos(TAU * t / wl + ph)))[:, None]
        locks.append(dict(P=P, S=S, N=N, t=t, front=front, side=side, lane=lane, strip=int(rng.choice(6, p=(.24, .22, .20, .16, .12, .06))) if layer < .8 else int(rng.choice((3, 4, 5))), w=rng.uniform(.017, .029) * (1.15 - .4 * layer), tone=rng.random(), twist=rng.normal(0, .14)))
    extra = hair_bones(locks); return dict(locks=locks, tr=tr, extra=extra)

def hair_bones(locks):
    """Seven chains: two in front of the shoulders and five down the back."""
    out = []; C = {}; zs = np.linspace(1.475, .86, LINKS + 1)
    def group(q): return ('FL' if q['side'] < 0 else 'FR') if q['front'] else 'B' + str(int(np.clip((q['lane'] + 1) / 2 * 5, 0, 4)))
    for h in HAIR:
        g = [q['P'] for q in locks if group(q) == h]; z = np.linspace(1.475, 1.0 if h[0] == 'F' else .86, LINKS + 1); pts = []
        for zz in z:
            c = [P[np.argmin(abs(P[:, 2] - zz) + (np.arange(len(P)) < 6) * 9)] for P in g if P[-1, 2] < zz + .02]; pts.append(np.mean(c, 0) if len(c) > 2 else pts[-1] + (pts[-1] - pts[-2])); pts[-1][2] = zz
        C[h] = np.array(pts); out += [(f'hair{h}_{k}', Vector(pts[k]), Vector(pts[k + 1]), f'hair{h}_{k - 1}' if k else 'head') for k in range(LINKS)]
    hair_bones.chains = C; return out

def hair_weights(skin, P, front, side):
    """Head above the ears, then down the chain; sideways between the two nearest chains."""
    W = np.zeros((len(P), len(skin.names))); C = hair_bones.chains
    for i, p in enumerate(P):
        k0 = float(ss(p[2], 1.505, 1.405)); W[i, skin.at['head']] = 1 - k0
        if k0 <= 0: continue
        names = ['FL' if side < 0 else 'FR'] if front else ['B%d' % k for k in range(5)]; d = []
        for h in names: c = C[h]; x = np.interp(p[2], c[::-1, 2], c[::-1, 0]); d.append(abs(p[0] - x))
        o = np.argsort(d)[:2]; share = [1.] if len(names) == 1 else [d[o[1]] / (d[o[0]] + d[o[1]] + 1e-6), d[o[0]] / (d[o[0]] + d[o[1]] + 1e-6)]
        for j, s in zip(o, share):
            c = C[names[j]]; x = np.interp(p[2], c[::-1, 2], np.arange(LINKS, -1, -1.)) - .5; a = int(np.clip(math.floor(x), 0, LINKS - 1)); f = float(np.clip(x - a, 0, 1)) if a < LINKS - 1 else 0
            W[i, skin.at[f'hair{names[j]}_{a}']] += k0 * s * (1 - f); W[i, skin.at[f'hair{names[j]}_{min(a + 1, LINKS - 1)}']] += k0 * s * f
    return W

def hair_meshes(H, skin, strays=170):
    V, F, U, AL, TO, W, NO = [], [], [], [], [], [], []; n = 0
    for q in H['locks']:
        P, S, N, t = q['P'], q['S'], q['N'], q['t']; m = len(P); f = t / t[-1]; w = q['w'] * np.interp(f, (0, .12, .5, .85, 1), (.75, 1, 1.05, .85, .45)); s0 = q['strip'] / 6; a = q['twist'] * np.sin(f * 5); S2 = S * np.cos(a)[:, None] + N * np.sin(a)[:, None]
        for c, off, dip in ((0, -.5, -.18), (1, 0., 0.), (2, .5, -.18)): V.append(P + S2 * (w * off)[:, None] + N * (w * dip)[:, None]); U.append(np.stack([np.full(m, s0 + (.03 + .94 * c / 2) / 6), .003 + .994 * f], 1))
        F += [(n + c * m + i, n + (c + 1) * m + i, n + (c + 1) * m + i + 1, n + c * m + i + 1) for c in range(2) for i in range(m - 1)]; n += 3 * m; AL.append(np.tile(f * t[-1] / .85, 3)); TO.append(np.full(3 * m, q['tone'])); W.append(np.tile(hair_weights(skin, P, q['front'], q['side']), (3, 1)))
    v = np.concatenate(V); me = mesh('Mavka_Hair', v, F, np.concatenate(U)); o = link('Mavka_Hair', me, hair_material())
    # braids at the temples and loose single hairs
    P2 = []; tr = H['tr']; BV, BF, BU, BA, BT, BW, BM = [], [], [], [], [], [], []; bn = 0
    def add(vv, ff, uu, al, tone, ww):
        nonlocal bn
        BV.append(vv); BF.extend([tuple(i + bn for i in q) for q in ff]); BU.append(uu); BA.append(al); BT.append(np.full(len(vv), tone)); BW.append(ww); bn += len(vv)
    ends = []
    for side in (-1, 1):
        r, nn, _, _ = tr.find_nearest(Vector((side * .050, .092, 1.592))); P, UU = comb(tr, np.array(r), np.array(nn), side, True, .026, .60, lane=-.35); P, UU, t = resample(P, UU, 150); T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); S = np.cross(T, UU); S /= np.linalg.norm(S, axis=1, keepdims=True); N = np.cross(S, T); size = np.interp(t / t[-1], (0, .08, .8, 1), (.0052, .0062, .0050, .0036)); ww = hair_weights(skin, P, True, side)
        for k in range(3): ph = TAU * t / .036 + k * TAU / 3; Q = P + S * (np.cos(ph) * size)[:, None] + N * (np.sin(2 * ph) * size * .5)[:, None]; vv, ff, uu = tube(Q, size * .72, 7); add(vv, ff, uu * (22, 1), np.repeat(t / .85, 7), .35 + .12 * k, np.repeat(ww, 7, 0))
        for i in range(26): d = rng.normal(0, .12, 3) + T[-1]; e = P[-1] + d * rng.uniform(.035, .06); vv, ff, uu = tube([P[-1], (P[-1] + e) / 2 + rng.normal(0, .003, 3), e], (.0014, .0011, .0002), 4); add(vv, ff, uu, np.full(len(vv), .75), rng.random(), np.repeat(ww[-1:], len(vv), 0))
        ends.append((P[-1], T[-1], N[-1], ww[-1], P[70], N[70], S[70], ww[70]))
    for q in rng.choice(H['locks'], strays):
        P, N, S, t = q['P'], q['N'], q['S'], q['t']; Q = P + N * (.004 + rng.uniform(.002, .016) * ss(t, .02, .3))[:, None] + S * (rng.uniform(-.02, .02) * ss(t, .05, .5) + .006 * np.sin(t * rng.uniform(20, 45) + rng.uniform(0, 6)))[:, None]; vv, ff, uu = tube(Q, .00016 * np.interp(t / t[-1], (0, .7, 1), (1, 1, .2)), 3); add(vv, ff, uu, np.repeat(t / .85, 3), rng.random(), np.repeat(hair_weights(skin, Q, q['front'], q['side']), 3, 0))
    b = link('Mavka_Braids', mesh('Mavka_Braids', np.concatenate(BV), BF, np.concatenate(BU)), hair_material(True))
    for ob, al, to, w in ((o, AL, TO, W), (b, BA, BT, BW)):
        attr(ob.data, 'rest', coords(ob.data)); [ob.data.attributes.new(k, 'FLOAT', 'POINT').data.foreach_set('value', np.concatenate(x).astype(np.float32)) for k, x in (('along', al), ('tone', to))]; skin.give(ob, np.concatenate(w))
    # gold rings, leaves and berries in the braids
    J2 = Pile(len(skin.names))
    for e, d, nn, w, c, cn, cs, cw in ends:
        for k in range(3): vv, ff, uu = tube([e + (np.cross(d, nn) * math.cos(a) + nn * math.sin(a)) * .0062 - d * (.004 + .004 * k) for a in np.linspace(0, TAU, 17)], .0014, 5); J2.add(vv, ff, uu, 'gold', .5, w)
        for sg in (-1, 1): vv, ff, uu = leaf('willow', .030, .0060, .2, .25); J2.add(pose(vv, e + nn * .006, d + np.cross(d, nn) * .7 * sg, nn), ff, uu, 'leaf' if sg > 0 else 'willow', rng.random(), w)
        berries(J2, e + nn * .006, d * .6 + nn, w, 4, .0040)
    # small leaves and flowers caught in the hair
    top = [q for q in H['locks'] if q['w'] < .021 or q['strip'] > 3]
    for q in rng.choice(top, 34):
        i = int(rng.uniform(.3, .85) * len(q['P'])); w = hair_weights(skin, q['P'][i:i + 1], q['front'], q['side'])[0]; at = q['P'][i] + q['N'][i] * .007
        if rng.random() < .28: flower(J2, 'petal' if rng.random() < .6 else 'blue', at, q['N'][i], .010, w)
        else: L = rng.uniform(.020, .034); vv, ff, uu = leaf('willow', L, L * .2, .2, .25); J2.add(pose(vv, at, q['S'][i] * rng.choice((-1, 1)) + rng.normal(0, .4, 3) + (0, 0, -.6), q['N'][i]), ff, uu, ('leaf', 'willow', 'oak')[rng.integers(3)], rng.random(), w)
    return [o, b, J2.done('Mavka_HairJewels', skin)]

def crown_surface(H):
    """How far the hair reaches, in the plane of the wreath."""
    P = np.concatenate([q['P'][:14] + q['N'][:14] * .001 for q in H['locks']]); c = np.array([0, .040]); z = lambda y: 1.584 + (y - c[1]) * .28; ok = P[np.abs(P[:, 2] - z(P[:, 1])) < .010]; an = np.arctan2(ok[:, 0], ok[:, 1] - c[1]); r = np.hypot(ok[:, 0], ok[:, 1] - c[1])
    def f(a):
        d = np.abs((an - a + math.pi) % TAU - math.pi); s = r[d < .22]; R = np.percentile(s, 88) if len(s) > 4 else .090; y = c[1] + math.cos(a) * R; return np.array([math.sin(a) * R, y, z(y)])
    return f
