"""Skeleton of the soldiers and their movements. Every frame is computed: feet stand where they should, hands hold the weapon."""
import bpy, math
from bpy_extras.anim_utils import action_ensure_channelbag_for_slot
from mathutils import Vector, Matrix, Quaternion
from soldier_body import J, SIDES

FPS = 24
BONES = [('hips', 'hips', 'spine', None), ('spine', 'spine', 'chest', 'hips'), ('chest', 'chest', 'neck', 'spine'), ('neck', 'neck', 'head', 'chest'), ('head', 'head', 'top', 'neck')]
for s, _ in SIDES:
    BONES += [('arm' + s, 'arm' + s, 'fore' + s, 'chest'), ('fore' + s, 'fore' + s, 'hand' + s, 'arm' + s), ('hand' + s, 'hand' + s, 'tip' + s, 'fore' + s),
              ('leg' + s, 'leg' + s, 'shin' + s, 'hips'), ('shin' + s, 'shin' + s, 'foot' + s, 'leg' + s), ('foot' + s, 'foot' + s, 'toe' + s, 'shin' + s)]
PARENT = {b: p for b, _, _, p in BONES}; PARENT['weapon'] = None
RADIUS = dict(hips=.17, spine=.17, chest=.19, neck=.075, head=.10, arm=.066, fore=.052, hand=.045, leg=.095, shin=.072, foot=.05)

def armature(name):
    data = bpy.data.armatures.new(name); o = bpy.data.objects.new(name, data); bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode='EDIT')
    for b, a, z, p in BONES:
        e = data.edit_bones.new(b); e.head, e.tail = J[a], J[z]; e.roll = 0
        if p: e.parent = data.edit_bones[p]
    e = data.edit_bones.new('weapon'); e.head, e.tail = (0, 0, 0), (0, .2, 0)
    bpy.ops.object.mode_set(mode='OBJECT'); data.display_type = 'STICK'; o.show_in_front = True
    for b in o.pose.bones: b.rotation_mode = 'QUATERNION'
    return o

def R(yaw=0, lean=0, tilt=0):
    """Yaw to the left, lean forward, tilt to the right; degrees."""
    return Matrix.Rotation(math.radians(yaw), 3, 'Z') @ Matrix.Rotation(math.radians(-lean), 3, 'X') @ Matrix.Rotation(math.radians(tilt), 3, 'Y')

def frame(d, p):
    d = Vector(d).normalized(); p = Vector(p); p = (p - d * p.dot(d)).normalized(); return Matrix((d, p, d.cross(p))).transposed()

def bend(a, target, l1, l2, pole):
    """Where the elbow or the knee goes."""
    d = target - a; n = min(max(d.length, abs(l1 - l2) + .01), (l1 + l2) * .9995); d.normalize(); target = a + d * n
    x = (l1 * l1 - l2 * l2 + n * n) / (2 * n); h = math.sqrt(max(l1 * l1 - x * x, 0)); p = Vector(pole); p = (p - d * p.dot(d)).normalized()
    return a + d * x + p * h, target

def pose(k, left_grip):
    """Turns a set of simple numbers into a position and a turn for every bone."""
    out = {}; H, C, D = R(*k['H']), R(*k['C']), R(*k['D']); S_ = H.to_quaternion().slerp(C.to_quaternion(), .5).to_matrix(); N = C.to_quaternion().slerp(D.to_quaternion(), .5).to_matrix()
    hips = Vector(k['hips']); spine = hips + H @ (J['spine'] - J['hips']); chest = spine + S_ @ (J['chest'] - J['spine']); neck = chest + C @ (J['neck'] - J['chest']); top = neck + N @ (J['head'] - J['neck'])
    out.update(hips=(hips, H), spine=(spine, S_), chest=(chest, C), neck=(neck, N), head=(top, D))
    G = R(*k['gun'][3:]); g = Vector(k['gun'][:3]) + (Vector() if k.get('loose') else chest); g = g.lerp(Vector(k['drop'][:3]), k['free']) if k.get('free') else g
    if k.get('free'): G = G.to_quaternion().slerp(R(*k['drop'][3:]).to_quaternion(), k['free']).to_matrix()
    out['weapon'] = (g, G); f = k.get('free', 0) or 0
    for s, m in SIDES:
        if left_grip is None: d, p, c = Vector((-m * .30, .93, .15)), Vector((-m, -.25, 0)), Vector((m * .080, -.030, -.004))
        elif s == 'R': d, p, c = Vector((0, .90, .30)), Vector((-1, 0, 0)), Vector((0, -.022, -.022))
        else: d, p, c = Vector((.32, .90, .22)), Vector((.40, -.20, .88)), Vector(left_grip)
        d, p = d.normalized(), (p - d.normalized() * p.dot(d.normalized())).normalized(); wrist = c - d * .064 - p * (.032 if s == 'R' or left_grip is None else .046)
        wrist, d, p = g + G @ wrist, G @ d, G @ p
        if f:
            e = k['hand' + s]; wrist = wrist.lerp(chest + C @ Vector(e[:3]), f); d = d.lerp(C @ Vector(e[3:6]), f).normalized(); p = p.lerp(C @ Vector(e[6:]), f)
        a = chest + C @ (J['arm' + s] - J['chest']); elbow, wrist = bend(a, wrist, .285, .255, C @ Vector(k.get('elbow' + s, (m * .55, -.45, -.8))))
        rest = (J['fore' + s] - J['arm' + s]).normalized(); back = Vector((0, -1, 0)); pole = elbow - (a + wrist) / 2 if (elbow - (a + wrist) / 2).length > .004 else C @ back
        for b, q, z in (('arm', a, elbow), ('fore', elbow, wrist)): out[b + s] = (q, frame(z - q, pole) @ frame(rest, back).inverted())
        # The forearm shares the twist of the hand.
        hand = frame(d, p) @ frame(rest, (-m, 0, 0)).inverted(); swing = out['fore' + s][1] @ rest; q = hand.to_quaternion(); al = (q @ rest).rotation_difference(swing); out['fore' + s] = (elbow, out['fore' + s][1].to_quaternion().slerp(al @ q, .5).to_matrix()); out['hand' + s] = (wrist, hand)
        e = k['foot' + s]; a = hips + H @ (J['leg' + s] - J['hips']); knee, ankle = bend(a, Vector(e[:3]), (J['shin' + s] - J['leg' + s]).length, (J['foot' + s] - J['shin' + s]).length, k.get('knee' + s, (m * .15, 1, 0)))
        pole = knee - (a + ankle) / 2 if (knee - (a + ankle) / 2).length > .012 else Vector(k.get('knee' + s, (m * .15, 1, 0)))
        for b, q, z, r in (('leg', a, knee, J['shin' + s] - J['leg' + s]), ('shin', knee, ankle, J['foot' + s] - J['shin' + s])): out[b + s] = (q, frame(z - q, pole) @ frame(r, (0, 1, 0)).inverted())
        out['foot' + s] = (ankle, R(e[3], e[4]))
    return out

def mix(a, b, t):
    if isinstance(a, dict): return {k: mix(a.get(k, b.get(k)), b.get(k, a.get(k)), t) for k in {**a, **b}}
    if isinstance(a, (tuple, list)): return tuple(x + (y - x) * t for x, y in zip(a, b))
    return a + (b - a) * t if isinstance(a, (int, float)) and not isinstance(a, bool) else a

ease = lambda t: (lambda q: q * q * (3 - 2 * q))(min(max(t, 0), 1))
STAND = dict(hips=(0, 0, .945), H=(-12, 0, 0), C=(-14, 6, 0), D=(0, 3, 0), gun=(.075, .235, -.075, 38, 34, -8), footL=(-.135, .10, .095, 6, 0), footR=(.150, -.10, .095, -24, 0))
AIM = dict(hips=(0, .02, .90), H=(-30, 6, 0), C=(-28, 13, 0), D=(-4, 14, 9), gun=(.105, .345, .185, 0, 0, 0), footL=(-.150, .20, .095, 2, 0), footR=(.170, -.22, .095, -38, 0))
KNEEL = dict(hips=(.02, -.06, .505), H=(-26, 6, 0), C=(-26, 15, 0), D=(-4, 14, 9), gun=(.105, .345, .185, 0, 0, 0), footL=(-.140, .27, .095, 2, 0), footR=(.165, -.43, .135, -14, 62), kneeL=(-.25, 1, .3), kneeR=(.25, .55, -1), elbowL=(-.3, -.1, -1))
PRONE = dict(hips=(0, -.42, .150), H=(-8, 85, 0), C=(-6, 66, 0), D=(0, 10, 7), gun=(.105, .470, .050, 0, 0, 0), footL=(-.24, -1.25, .090, 32, 78), footR=(.27, -1.21, .090, -38, 78), kneeL=(-.5, 0, -1), kneeR=(.5, 0, -1), elbowL=(-.75, .25, -.45), elbowR=(.9, .1, -.35))
PAD = dict(STAND, H=(0, 0, 0), C=(0, 7, 0), D=(0, 11, 0), gun=(0, .300, -.075, 0, -12, 0), footL=(-.14, .05, .095, 8, 0), footR=(.14, -.03, .095, -12, 0))
FALL = dict(hips=(.02, -.10, .62), H=(-20, -18, 6), C=(-28, -34, 10), D=(-10, -30, 8), gun=STAND['gun'], drop=(.36, .26, .30, 40, 30, 40), free=1., handL=(-.42, .25, .16, -.6, .6, .5, .3, .5, -.6), handR=(.44, .18, .14, .6, .5, .5, -.3, .5, -.6), footL=(-.16, .22, .095, 10, 0), footR=(.20, .04, .095, -26, 0))
LYING = dict(FALL, hips=(.04, -.42, .135), H=(-16, -88, 0), C=(-20, -87, 0), D=(-44, -84, 0), drop=(.55, .02, .045, 62, 0, 84), handL=(-.50, -.06, .12, -.8, 0, .5, 0, 1, 0), handR=(.42, .02, -.18, .5, 0, -.8, 0, 1, 0), footL=(-.24, .40, .085, 28, -52), footR=(.27, .26, .085, -40, -50), kneeL=(-.5, .2, 1), kneeR=(.6, .2, 1))

def through(keys, p):
    """A smooth closed curve through (time, values...)."""
    p %= 1; n = len(keys); i = max(k for k in range(n) if keys[k][0] <= p); q = lambda k: (keys[k % n][0] + k // n, keys[k % n][1:]); (t0, a), (t1, b), (t2, c), (t3, d) = (q(k) for k in (i - 1, i, i + 1, i + 2)); h = t2 - t1; u = (p - t1) / h; out = []
    for w, x, y, z in zip(a, b, c, d): m0, m1 = (y - w) / (t2 - t0) * h, (z - x) / (t3 - t1) * h; out.append((2 * u ** 3 - 3 * u * u + 1) * x + (u ** 3 - 2 * u * u + u) * m0 + (3 * u * u - 2 * u ** 3) * y + (u ** 3 - u * u) * m1)
    return out

# Path of an ankle from the moment the foot lands: time, forward, height, toe down in degrees.
# On the ground it moves back evenly, or the foot would slide.
RUN = [(0, .270, .100, -6), (.06, .143, .096, 1), (.13, -.005, .096, 4), (.20, -.153, .104, 11), (.27, -.301, .132, 27), (.34, -.445, .190, 50), (.42, -.545, .330, 76), (.51, -.450, .450, 84), (.60, -.200, .440, 62), (.69, .080, .345, 32), (.78, .290, .245, 8), (.87, .390, .165, -9), (.94, .355, .118, -12)]
WALK = [(0, .310, .112, -20), (.07, .230, .097, -5), (.15, .140, .095, 0), (.30, -.030, .095, 0), (.42, -.165, .104, 9), (.52, -.275, .140, 27), (.61, -.355, .195, 50), (.70, -.215, .215, 45), (.79, .040, .165, 18), (.88, .250, .135, -6), (.95, .325, .125, -18)]

def going(p, run):
    """The pelvis turns with the leading leg, the shoulders against it, weight falls on the foot that stands."""
    k = dict(STAND); c = lambda at, n=1: math.cos(2 * math.pi * n * (p - at))
    for s, m in SIDES:
        y, z, a = through(RUN if run else WALK, p + (0 if s == 'L' else .5)); k['foot' + s] = (m * (.080 if run else .095), y, z, -m * (4 if run else 7), a); k['knee' + s] = (m * .06, 1, 0)
    if run:
        k['hips'] = (-.020 * c(.15), .0, .868 - .032 * c(.13, 2)); k['H'] = (-9 * c(.0), 11 + 2 * c(.30, 2), 4 * c(.15)); k['C'] = (-8 + 11 * c(.03), 21 + 2.5 * c(.22, 2), -2.5 * c(.18)); k['D'] = (0, 8 + 1.5 * c(.25, 2), 0)
        k['gun'] = (.060 + .022 * c(.05), .245 + .008 * c(.25, 2), -.105 + .013 * c(.22, 2), 47 + 8 * c(.06), 24 + 3 * c(.27, 2), -16 + 3 * c(.1)); return k
    k['hips'] = (-.020 * c(.30), 0, .912 + .013 * c(.30, 2)); k['H'] = (-5 * c(0), 3, 3 * c(.27)); k['C'] = (-12 + 6 * c(.02), 9 + c(.2, 2), -1.5 * c(.3)); k['D'] = (0, 4, 0)
    k['gun'] = (.070 + .010 * c(.05), .235, -.080 + .006 * c(.28, 2), 40 + 4 * c(.05), 32 + 1.5 * c(.3, 2), -10); return k

def clip(name, i, n):
    """Numbers of the pose at frame i out of n."""
    p = i / n; w = 2 * math.pi * p; b = math.sin(w * 2)
    def breathe(k, a=1.): k = dict(k); k['C'] = (k['C'][0], k['C'][1] - .9 * a * b, k['C'][2]); g = k['gun']; k['gun'] = (*g[:2], g[2] + .005 * a * b, g[3], g[4] - .7 * a * b, g[5]); return k
    if name == 'Idle':
        k = breathe(STAND); look = ease((math.sin(w) + .5)) * 26 - ease((-math.sin(w) + .3) * 1.2) * 26; k['D'] = (look, 3 + 2 * math.cos(w), 0); k['hips'] = (.010 * math.sin(w), 0, .945 + .002 * b); return k
    if name in ('Walk', 'Run'): return going(p, name == 'Run')
    if name in ('Fire', 'Kneel', 'Prone'):
        k = breathe(dict(Fire=AIM, Kneel=KNEEL, Prone=PRONE)[name], .35); kick = 0
        for shot in (10, 13, 16, 34, 37, 40, 43, 58):
            if 0 <= i - shot < 6: kick += math.exp(-(i - shot) * .95)
        g = k['gun']; k['gun'] = (g[0], g[1] - .024 * kick, g[2] + .004 * kick, g[3] + .3 * kick, g[4] - 1.5 * kick, g[5]); k['C'] = (k['C'][0], k['C'][1] - 1.4 * kick, k['C'][2]); k['D'] = (k['D'][0], k['D'][1] - .8 * kick, k['D'][2]); return k
    if name == 'Pad': k = breathe(PAD); k['D'] = (4 * math.sin(w), 11 + 2 * math.cos(w * 2), 5 * math.sin(w * 2)); g = k['gun']; k['gun'] = (*g[:3], 3 * math.sin(w), g[4], 5 * math.sin(w * 2)); return k
    t = i / FPS
    start = dict(STAND, free=0., drop=FALL['drop'], handL=FALL['handL'], handR=FALL['handR'], kneeL=(-.15, 1, 0), kneeR=(.15, 1, 0)); fall = dict(FALL, kneeL=(-.3, 1, .2), kneeR=(.3, 1, .2))
    return mix(start, fall, ease(t / .42)) if t < .42 else mix(fall, LYING, 1 - (1 - min(1, (t - .42) / .48)) ** 2 * (1 if t < .9 else 0))

LENGTH = dict(Idle=96, Walk=28, Run=17, Fire=72, Kneel=72, Prone=72, Pad=96, Death=60)

def record(rig, name, left_grip):
    """Writes a movement as an action of the skeleton."""
    n = LENGTH[name]; loop = name != 'Death'; frames = n + 1; rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}; keys = {}
    for i in range(frames):
        world = {b: Matrix.Translation(q) @ (m @ rest[b].to_3x3()).to_4x4() for b, (q, m) in pose(clip(name, i % n if loop else i, n), left_grip).items()}
        for b, m in world.items():
            p = PARENT[b]; local = (world[p] @ rest[p].inverted() @ rest[b]).inverted() @ m if p else rest[b].inverted() @ m
            q = local.to_quaternion(); last = keys.get(b)
            if last and last[-1][1].dot(q) < 0: q.negate()
            keys.setdefault(b, []).append((local.to_translation(), q))
    act = bpy.data.actions.new(f'{rig.name}_{name}'); slot = act.slots.new('OBJECT', rig.name); bag = action_ensure_channelbag_for_slot(act, slot); act.use_fake_user = True
    for b, ks in keys.items():
        paths = [('rotation_quaternion', 4, 1)] + ([('location', 3, 0)] if PARENT[b] is None else [])
        for path, count, part in paths:
            for c in range(count):
                f = bag.fcurves.new(f'pose.bones["{b}"].{path}', index=c); f.keyframe_points.add(frames); co = []
                for i, k in enumerate(ks): co += [i + 1, k[part][c]]
                f.keyframe_points.foreach_set('co', co); f.keyframe_points.foreach_set('interpolation', [1] * frames)
                if loop: f.modifiers.new('CYCLES')
                f.update()
    return act, slot

def play(rig, action):
    rig.animation_data_create(); rig.animation_data.action = action[0]; rig.animation_data.action_slot = action[1]
