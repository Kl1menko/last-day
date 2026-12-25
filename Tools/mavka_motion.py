"""Movements of Mavka. The body is computed frame by frame (feet stand where they should, hands go where they are sent); hair and skirt follow by a small simulation of hanging chains."""
from mavka_hair import *
from mathutils import Quaternion
from bpy_extras.anim_utils import action_ensure_channelbag_for_slot
FPS = 24; LENGTH = dict(Idle=120, Walk=32, Run=18, Spell=96, Dance=84); ONCE = ()

def R(yaw=0, lean=0, tilt=0): return Matrix.Rotation(math.radians(yaw), 3, 'Z') @ Matrix.Rotation(math.radians(-lean), 3, 'X') @ Matrix.Rotation(math.radians(tilt), 3, 'Y')
def frame(d, p): d = Vector(d).normalized(); p = Vector(p); p = (p - d * p.dot(d)).normalized(); return Matrix((d, p, d.cross(p))).transposed()
def bend(a, target, l1, l2, pole):
    d = target - a; n = min(max(d.length, abs(l1 - l2) + .01), (l1 + l2) * .9992); d.normalize(); x = (l1 * l1 - l2 * l2 + n * n) / (2 * n); h = math.sqrt(max(l1 * l1 - x * x, 0)); p = Vector(pole); p = (p - d * p.dot(d)).normalized(); return a + d * x + p * h, a + d * n
def half(a, b, t=.5): return a.to_quaternion().slerp(b.to_quaternion(), t).to_matrix()
def mixed(a, b, t):
    if isinstance(a, dict): return {k: mixed(a[k], b[k], t) for k in a}
    if isinstance(a, tuple): return tuple(mixed(x, y, t) for x, y in zip(a, b))
    return a + (b - a) * t
ease = lambda t: float(ss(t, 0, 1))
def keys(i, *ks):
    """Poses at given frames with soft passages."""
    for (a, p), (b, q) in zip(ks, ks[1:]):
        if a <= i <= b: return mixed(p, q, ease((i - a) / (b - a)))
    return ks[-1][1] if i > ks[-1][0] else ks[0][1]
def through(ks, p):
    p %= 1; n = len(ks); i = max(k for k in range(n) if ks[k][0] <= p); q = lambda k: (ks[k % n][0] + k // n, ks[k % n][1:]); (t0, a), (t1, b), (t2, c), (t3, d) = (q(k) for k in (i - 1, i, i + 1, i + 2)); h = t2 - t1; u = (p - t1) / h; out = []
    for w, x, y, z in zip(a, b, c, d): m0, m1 = (y - w) / (t2 - t0) * h, (z - x) / (t3 - t1) * h; out.append((2 * u ** 3 - 3 * u * u + 1) * x + (u ** 3 - 2 * u * u + u) * m0 + (3 * u * u - 2 * u ** 3) * y + (u ** 3 - u * u) * m1)
    return out

# hand: place from the chest, where the fingers point, where the palm looks, curl of the fingers in degrees. foot: ankle, turn, toes down.
HANG = dict(handR=((.262, .035, -.275), (.10, .22, -1.), (-1., .10, .0), 16.), handL=((-.262, .035, -.275), (-.10, .22, -1.), (1., .10, .0), 16.), elbowR=(.45, -1., -.1), elbowL=(-.45, -1., -.1))
STAND = dict(hips=(-.014, 0, .932), H=(-6., 0., -3.), C=(2., -1., 3.), D=(4., 1., -4.), footL=(-.075, -.015, .085, 0., 0.), footR=(.118, .070, .085, -6., 0.), kneeL=(-.10, 1., 0.), kneeR=(.22, 1., 0.), eyes=(0., 0.), blink=0., smile=.30, **HANG)
SOFT = dict(STAND, handL=((-.110, .205, -.055), (.62, .02, .62), (.30, -.95, .10), 30.), elbowL=(-.75, -.45, -.8))
GATHER = dict(STAND, hips=(0., -.02, .900), H=(0., 4., 0.), C=(0., 11., 0.), D=(0., 20., 0.), handR=((.078, .255, -.040), (-.10, .86, .42), (-1., -.05, .10), 24.), handL=((-.078, .255, -.040), (.10, .86, .42), (1., -.05, .10), 24.), elbowR=(.9, -.3, -.7), elbowL=(-.9, -.3, -.7), footL=(-.085, .03, .085, 0., 0.), footR=(.085, -.03, .085, 0., 0.), smile=.1, blink=.55)
RAISE = dict(GATHER, hips=(0., .01, 1.045), H=(0., -3., 0.), C=(0., -12., 0.), D=(0., -17., 0.), handR=((.350, .150, .430), (.42, .22, .88), (-.35, .55, .60), 8.), handL=((-.350, .150, .430), (-.42, .22, .88), (.35, .55, .60), 8.), elbowR=(.8, -.5, -.6), elbowL=(-.8, -.5, -.6), footL=(-.070, -.03, .235, 0., 46.), footR=(.070, -.12, .270, 0., 56.), smile=.55, blink=0., eyes=(0., 9.))
RING = dict(STAND, hips=(0., 0., .985), H=(0., 0., 0.), C=(0., -5., 0.), D=(0., -3., 6.), handR=((.150, .090, .480), (-.72, .10, .62), (-.45, -.10, -.80), 16.), handL=((-.150, .090, .480), (.72, .10, .62), (.45, -.10, -.80), 16.), elbowR=(1., -.1, .1), elbowL=(-1., -.1, .1), footL=(-.012, .0, .150, 0., 38.), footR=(.110, -.170, .330, -20., 62.), kneeL=(-.05, 1., 0.), kneeR=(.55, 1., 0.), smile=.9)
WALK = [(0, .270, .098, -14), (.07, .205, .087, -3), (.15, .125, .085, 0), (.30, -.025, .085, 0), (.42, -.145, .096, 11), (.52, -.245, .134, 30), (.61, -.310, .182, 48), (.70, -.185, .190, 40), (.79, .035, .145, 16), (.88, .215, .118, 0), (.95, .285, .108, -10)]
RUN = [(0, .235, .090, 2), (.06, .125, .087, 3), (.13, -.005, .087, 5), (.20, -.135, .097, 14), (.27, -.265, .128, 32), (.34, -.390, .185, 52), (.42, -.475, .310, 74), (.51, -.395, .405, 78), (.60, -.175, .390, 58), (.69, .075, .305, 30), (.78, .260, .215, 8), (.87, .345, .145, -6), (.94, .310, .105, -5)]

def going(p, run):
    k = dict(STAND); c = lambda at, n=1: math.cos(TAU * n * (p - at))
    for s, m in SIDES: y, z, a = through(RUN if run else WALK, p + (0 if s == 'L' else .5)); k['foot' + s] = (m * (.060 if run else .055), y, z, m * (3. if run else 1.), a); k['knee' + s] = (m * .04, 1., 0.)
    sw = c(.02)      # the left leg is in front: the right hand is in front
    if run: k.update(hips=(-.014 * c(.15), 0., .872 - .028 * c(.13, 2)), H=(-10 * c(0), 9., 4 * c(.15)), C=(10 * c(.03), 15 + 2 * c(.22, 2), -3 * c(.18)), D=(0., 3., 0.), handR=((.215 + .02 * sw, .085 + .135 * sw, -.105 + .075 * sw), (.25, .85, .20 + .25 * sw), (-.8, .1, -.5), 28.), handL=((-.215 + .02 * sw, .085 - .135 * sw, -.105 - .075 * sw), (-.25, .85, .20 - .25 * sw), (.8, .1, -.5), 28.), elbowR=(.7, -1., -.3), elbowL=(-.7, -1., -.3), smile=.2)
    else: k.update(hips=(-.022 * c(.30), 0., .902 + .012 * c(.30, 2)), H=(-7 * c(0), 1., 5 * c(.27)), C=(5 * c(.02), 1. + c(.2, 2), -3.2 * c(.3)), D=(-1.5 * c(.02), 2., 1.5 * c(.3)), handR=((.258, .045 + .120 * sw, -.262 + .022 * abs(sw)), (.22, .38 + .25 * sw, -.9), (-.9, .1, -.25), 18.), handL=((-.258, .045 - .120 * sw, -.262 + .022 * abs(sw)), (-.22, .38 - .25 * sw, -.9), (.9, .1, -.25), 18.))
    return k

def clip(name, i):
    n = LENGTH[name]; p = i / n; w = TAU * p; k = None
    if name in ('Walk', 'Run'): return going(p, name == 'Run')
    if name == 'Idle':
        # Weight, breath, a look aside while the hand rests by the braid.
        k = keys(i, (0, SOFT), (34, SOFT), (58, dict(SOFT, D=(24., 3., 5.), C=(6., 0., 2.), eyes=(9., -2.))), (82, dict(SOFT, D=(24., 2., 5.), C=(6., 0., 2.), eyes=(5., 0.))), (106, SOFT), (120, SOFT)); b = math.sin(w * 2); k['C'] = (k['C'][0], k['C'][1] - 1.1 * b, k['C'][2]); x, y, z = k['hips']; k['hips'] = (x + .006 * math.sin(w), y, z + .002 * b); h = k['handL']; k['handL'] = ((h[0][0], h[0][1] + .006 * b, h[0][2] + .008 * math.sin(w * 2 + 1)), h[1], h[2], h[3] + 7 * math.sin(w * 3))
        k['H'] = (k['H'][0], k['H'][1], k['H'][2] + .7 * math.sin(w)); k['blink'] = max(blink(i, 22), blink(i, 61), blink(i, 100)); return k
    if name == 'Spell':
        k = keys(i, (0, STAND), (24, GATHER), (32, GATHER), (50, RAISE), (68, dict(RAISE, hips=(0., .01, 1.065))), (90, STAND), (96, STAND)); 
        if 32 < i < 90: f = ss(i, 32, 50) * ss(i, 90, 70); x, y, z = k['hips']; k['hips'] = (x, y, z + .010 * f * math.sin((i - 32) * .33)); 
        k['blink'] = max(k['blink'], blink(i, 84)); return k
    # Dance: one full turn on the toes.
    turn = 360 * float(ss(i, 16, 62)) - 22 * float(ss(i, 2, 14) * ss(i, 24, 15)); k = keys(i, (0, STAND), (15, dict(GATHER, blink=0., smile=.6, D=(0., 4., 0.), handR=((.26, .24, .06), (.3, .9, .2), (-.9, 0., -.3), 12.), handL=((-.08, .27, .02), (.7, .6, .1), (.2, -.9, -.2), 14.))), (23, dict(RING, handR=((.42, .14, .20), (.80, .35, .45), (-.2, .7, .6), 10.), handL=((-.42, .14, .20), (-.80, .35, .45), (.2, .7, .6), 10.), smile=.8)), (33, RING), (50, RING), (59, dict(RING, handR=((.42, .14, .22), (.80, .35, .45), (-.2, .7, .6), 10.), handL=((-.42, .14, .22), (-.80, .35, .45), (.2, .7, .6), 10.), smile=.8)), (68, dict(STAND, handR=((.36, .13, .05), (.85, .4, -.1), (-.1, .3, .9), 10.), handL=((-.36, .13, .05), (-.85, .4, -.1), (.1, .3, .9), 10.), smile=.8)), (84, STAND))
    spin = R(turn); head = float(np.clip(turn + 26 * math.sin(math.radians(turn)) * (0 < turn < 360), -30, 360)); turned = lambda v: tuple(spin @ Vector(v)); k['hips'] = turned(k['hips'])
    for b, y in (('H', turn), ('C', turn), ('D', head)): k[b] = (k[b][0] + y, *k[b][1:])
    for s, m in SIDES: f = k['foot' + s]; k['foot' + s] = (*turned(f[:3]), f[3] + turn, f[4]); k['knee' + s] = turned(k['knee' + s])
    k['blink'] = max(blink(i, 20), blink(i, 74)); return k

def blink(i, at): d = i - at; return float(np.interp(d, (-3, -1, 0, 4), (0, .95, 1, 0)))

def posed(k):
    """World place and turn (from the first position) of every bone but hair and skirt."""
    out = {}; H, C, D = R(*k['H']), R(*k['C']), R(*k['D']); S = half(H, C); N = half(C, D); hips = Vector(k['hips']); spine = hips + H @ (J['spine'] - J['hips']); chest = spine + S @ (J['chest'] - J['spine']); neck = chest + C @ (J['neck'] - J['chest']); head = neck + N @ (J['head'] - J['neck']); out.update(hips=(hips, H), spine=(spine, S), chest=(chest, C), neck=(neck, N), head=(head, D))
    for s, m in SIDES:
        at, way, palm, curl = k['hand' + s]; A, B, W = J['arm' + s], J['fore' + s], J['hand' + s]; a = chest + C @ (A - J['chest']); raised = max(0, at[2] - .05); a = a + C @ Vector((-m * .03, 0, .075)) * min(raised, .5); elbow, wrist = bend(a, chest + C @ Vector(at), (B - A).length, (W - B).length, C @ Vector(k['elbow' + s])); rp = B - (A + W) / 2; pole = elbow - (a + wrist) / 2; pole = pole if pole.length > .004 else C @ Vector(k['elbow' + s])
        for b, q, z, d in (('arm', a, elbow, B - A), ('fore', elbow, wrist, W - B)): out[b + s] = (q, frame(z - q, pole) @ frame(d, rp).inverted())
        d0 = J['middle0' + s] - W; p0 = (J['index0' + s] - J['pinky0' + s]).cross(d0); p0 = p0 if p0.x * -m > 0 else -p0; d0.normalize(); p0.normalize(); hand = frame(C @ Vector(way), C @ Vector(palm)) @ frame(d0, p0).inverted(); rest = (W - B).normalized(); swing = out['fore' + s][1] @ rest; q = hand.to_quaternion(); al = (q @ rest).rotation_difference(swing); out['fore' + s] = (elbow, half(out['fore' + s][1], (al @ q).to_matrix(), .55)); out['hand' + s] = (wrist, hand); ax = d0.cross(p0)
        for f, share, first in (('thumb', .45, .3), ('index', .75, .8), ('middle', .95, 1.), ('ring', 1.10, 1.), ('pinky', 1.2, .9)):
            pos, rot = wrist, hand; last = 'hand' + s
            for i in range(3): b = f'{f}{i}{s}'; pos = pos + rot @ (J[b] - J[last]); rot = rot @ Matrix.Rotation(math.radians(curl * share * (first if i == 0 else 1.)), 3, ax); out[b] = (pos, rot); last = b
        e = k['foot' + s]; A, B, W = J['leg' + s], J['shin' + s], J['foot' + s]; a = hips + H @ (A - J['hips']); knee, ankle = bend(a, Vector(e[:3]), (B - A).length, (W - B).length, k['knee' + s]); pole = knee - (a + ankle) / 2; pole = pole if pole.length > .012 else Vector(k['knee' + s])
        for b, q, z, d in (('leg', a, knee, B - A), ('shin', knee, ankle, W - B)): out[b + s] = (q, frame(z - q, pole) @ frame(d, (m * .1, 1, 0)).inverted())
        yaw = e[3] + m * 9.; out['foot' + s] = (ankle, R(yaw, e[4])); flat = e[4] * float(ss(e[2], .15, .24)) if e[4] > 0 else e[4]; out['ball' + s] = (ankle + out['foot' + s][1] @ (J['ball' + s] - W), R(yaw, flat)); out['eye' + s] = (head + D @ (J['eye' + s] - J['head']), D @ R(*k['eyes']))
    return out

def follow(world, extra, loop=True, warm=3):
    """Hair and skirt chains: inertia, a spring to their own shape, legs and body in the way."""
    chains = {}
    for b, h, t, p in extra: chains.setdefault(b.rsplit('_', 1)[0], []).append((b, Vector(h), Vector(t)))
    names = list(chains); n = len(world); rest = {c: [chains[c][0][1]] + [x[2] for x in chains[c]] for c in names}; hair = {c: c.startswith('hair') for c in names}; pos, vel, res = {}, {}, [dict(w) for w in world]; SUB = 3
    def goal(w, c, i):
        r = rest[c][i]; f = lambda b: w[b][0] + w[b][1] @ (r - J[b])
        if not hair[c]: return f('hips')
        return f('head').lerp(f('chest'), float(np.interp(i, (0, 1, 3), (0, .55, 1.))))
    def between(a, b, t): return {k: (a[k][0].lerp(b[k][0], t), half(a[k][1], b[k][1], t)) for k in ('hips', 'chest', 'head', 'legL', 'legR', 'shinL', 'shinR', 'footL', 'footR')}
    def reach(p, A, B): ab = B - A; return (p - A - ab * min(max((p - A).dot(ab) / ab.length_squared, 0), 1)).length
    # Cloth keeps no further from a leg than it did at first, or the skirt would swell.
    clear = {(c, j, tt, s, q): reach(rest[c][j - 1].lerp(rest[c][j], tt), J[q + s], J[('shin' if q == 'leg' else 'foot') + s]) * .94 for c in names if not hair[c] for j in range(1, len(rest[c])) for tt in (.5, 1.) for s in 'LR' for q in ('leg', 'shin')}
    total = n * (warm + 1) if loop else n + 30
    for step in range(total):
        i = step % n if loop else max(step - 30, 0); a, b = world[(i - 1) % n if loop else max(i - 1, 0)], world[i]
        for sub in range(SUB):
            w = between(a, b, (sub + 1) / SUB); wind = math.sin(TAU * 2 * (i + sub / SUB) / n) * .5
            for ci, c in enumerate(names):
                g = [goal(w, c, j) for j in range(len(rest[c]))]
                if c not in pos: pos[c] = [x.copy() for x in g]; vel[c] = [Vector() for _ in g]
                P, V = pos[c], vel[c]; old = [x.copy() for x in P]; P[0] = g[0].copy(); m = len(P)
                for j in range(1, m):
                    k = (.040, .030, .024, .022, .020)[j - 1] if hair[c] else (.050, .030, .022)[j - 1]; V[j] = V[j] * (.90 if hair[c] else .91) + (g[j] - P[j]) * k + Vector((.00005 * wind, .00007 * wind * math.sin(ci), 0)) * j; P[j] = P[j] + V[j]
                for _ in range(4):
                    for j in range(1, m):
                        d = P[j] - P[j - 1]; L = (rest[c][j] - rest[c][j - 1]).length; P[j] = P[j - 1] + d * (L / max(d.length, 1e-6))
                        if hair[c]:
                            q = w['chest'][1].inverted() @ (P[j] - w['chest'][0]); r0 = rest[c][j] - J['chest']; lim = r0.y; bad = (lim - .006 - q.y) if c[4] == 'F' else (lim + .006 - q.y)
                            if (bad > 0) == (c[4] == 'F'): P[j] += w['chest'][1] @ Vector((0, bad, 0))
                        else:
                          for tt in (.5, 1.):      # the middle of the link and its end
                            for s in 'LR':
                                for q, A, B, rr in (('leg', w['leg' + s][0], w['shin' + s][0], .150), ('shin', w['shin' + s][0], w['foot' + s][0], .120)):
                                    rr = min(rr, clear[c, j, tt, s, q])
                                    ab = B - A; t = min(max((P[j - 1].lerp(P[j], tt) - A).dot(ab) / ab.length_squared, 0), 1); near = A + ab * t; x = P[j - 1].lerp(P[j], tt); d = x - near; out = w['hips'][1] @ (rest[c][j] - J['hips']); out.z = 0; out.normalize()
                                    if d.length < rr or (d.dot(out) < 0 and d.length < rr * 1.9 and (near - w['hips'][0]).dot(out) > .05): P[j] += (near + (d - out * d.dot(out)) + out * math.sqrt(max(rr * rr - (d - out * d.dot(out)).length_squared, 0)) - x) * (.9 if tt == 1 else 1.3)
                for j in range(1, m): V[j] = (P[j] - old[j]) * 1.; V[j] = V[j] * min(1, .06 / max(V[j].length, 1e-6))
        if step >= total - n:
            for c in names:
                P = pos[c]; base = [b['hips'][1]] * 9 if not hair[c] else [half(b['head'][1], b['chest'][1], float(np.interp(j, (0, 1, 3), (.25, .7, 1.)))) for j in range(9)]
                for j, (bn, h, t) in enumerate(chains[c]): d0 = base[j] @ (t - h); d1 = P[j + 1] - P[j]; res[i][bn] = (P[j].copy(), (d0.rotation_difference(d1)).to_matrix() @ base[j])
    jump = lambda a, b: max((res[a][e[0]][0] - res[b][e[0]][0]).length for e in extra); print('SEAM', round(jump(0, -1) * 100, 1), 'cm between the last frame and the first; the largest step inside', round(max(jump(i, i - 1) for i in range(1, n)) * 100, 1), 'cm')
    return res

def record(rig, key, name, extra):
    """One action with two slots: the skeleton and the face."""
    n = LENGTH[name]; ks = [clip(name, i) for i in range(n)]; world = follow([posed(k) for k in ks], extra); parent = {b[0]: b[3] for b in bones()}; parent.update({e[0]: e[3] for e in extra}); rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}; data = {}
    for w in world:
        M = {b: Matrix.Translation(q) @ (m @ rest[b].to_3x3()).to_4x4() for b, (q, m) in w.items()}
        for b, m in M.items():
            p = parent[b]; loc = (M[p] @ rest[p].inverted() @ rest[b]).inverted() @ m if p else rest[b].inverted() @ m; q = loc.to_quaternion(); last = data.setdefault(b, [])
            if last and last[-1][1].dot(q) < 0: q.negate()
            last.append((loc.to_translation(), q))
    act = bpy.data.actions.new('Mavka_' + name); act.use_fake_user = True; slot = act.slots.new('OBJECT', rig.name); bag = action_ensure_channelbag_for_slot(act, slot)
    def curve(bag, path, index, v):
        f = bag.fcurves.new(path, index=index); v = list(v) + [v[0]]; f.keyframe_points.add(n + 1); f.keyframe_points.foreach_set('co', [x for i, y in enumerate(v) for x in (i + 1, y)]); f.keyframe_points.foreach_set('interpolation', [1] * (n + 1)); f.modifiers.new('CYCLES'); f.update()
    for b, d in data.items():
        q = [x[1] for x in d]
        for c in range(4): v = [x[c] for x in q]; curve(bag, f'pose.bones["{b}"].rotation_quaternion', c, v)
        if not parent[b] or b.startswith('arm'):
            for c in range(3): curve(bag, f'pose.bones["{b}"].location', c, [x[0][c] for x in d])
    s2 = act.slots.new('KEY', 'Face'); bag = action_ensure_channelbag_for_slot(act, s2); curve(bag, 'key_blocks["Blink"].value', 0, [k['blink'] for k in ks]); curve(bag, 'key_blocks["Smile"].value', 0, [k['smile'] for k in ks]); return act

def play(rig, key, name):
    act = bpy.data.actions['Mavka_' + name]
    for o, s in ((rig, 0), (key, 1)): o.animation_data_create(); o.animation_data.action = act; o.animation_data.action_slot = act.slots[s]
    sc = bpy.context.scene; sc.render.fps = FPS; sc.frame_start = 1; sc.frame_end = LENGTH[name]
