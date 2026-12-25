"""Eight soldiers of the Ukrainian army with movements.
  Blender -b --python Tools/make_soldiers.py -- draft <folder> [names]   pictures
  Blender -b --python Tools/make_soldiers.py -- save <file.blend>        the scene as a file
  Blender    --python Tools/make_soldiers.py -- show                     builds them on screen and stays open"""
import os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, math
import numpy as np
from mathutils import Vector, Matrix
import blender_kit as kit
import soldier_body as B
import soldier_motion as V
args = sys.argv[sys.argv.index('--') + 1:]; MODE = args[0]; T0 = time.time()


# ---- paints. The pattern sticks to the cloth: it reads the place of a point in the rest pose.
class Cloth(kit.Paint):
    def __init__(self, name, view):
        super().__init__(name, view); a = self.n('ShaderNodeAttribute', attribute_name='rest'); self.pos = a.outputs['Vector']; self.x, self.y, self.z = self.split(self.pos)
    def blocks(self, size):
        """Square pixels of the pattern."""
        v = self.n('ShaderNodeVectorMath', operation='SNAP'); self.K.new(self.pos, v.inputs[0]); v.inputs[1].default_value = (size,) * 3; return v.outputs[0]
    def spots(self, scale, at, low, high, detail=3, squash=(1, 1, 1), shift=0):
        m = self.n('ShaderNodeMapping'); m.inputs['Scale'].default_value = squash; m.inputs['Location'].default_value = (shift, shift * 2, shift * 3); self.K.new(at, m.inputs[0])
        t = self.n('ShaderNodeTexNoise'); t.inputs['Scale'].default_value = scale; t.inputs['Detail'].default_value = detail; self.K.new(m.outputs[0], t.inputs['Vector']); return self.rg(t.outputs[0], low, high)
    def finish(self, color, rough, bump=.0, weave=0., metal=0., dirt=.5):
        if dirt:
            # Dust and mud climb from the boots; edges of cloth fade.
            low = self.mul(self.rg(self.z, .05, .62, 1., 0.), self.rg(self.noise(6, 7, .65), .38, .66)); color = self.mix(self.mul(low, dirt), color, (.115, .085, .052, 1))
            color = self.mix(self.mul(self.rg(self.noise(3, 5), .5, .75), .25 * dirt), color, (.16, .13, .085, 1))
        h = 0.
        if bump or weave:
            h = self.M('ADD', self.M('MULTIPLY', self.noise(60, 5, .6), bump, False), self.M('MULTIPLY', self.noise(420, 2, .5), weave, False), False); q = self.n('ShaderNodeBump'); q.inputs['Strength'].default_value = .55; q.inputs['Distance'].default_value = .004; self.K.new(h, q.inputs['Height']); self.K.new(q.outputs[0], self.p.inputs['Normal'])
        self.put(color, self.p.inputs['Base Color']); self.put(rough, self.p.inputs['Roughness']); self.p.inputs['Metallic'].default_value = metal; return self.m

def pixel(name='піксель ММ-14'):
    """Measured by eye from photos: khaki ground, small squares, blots of three sizes."""
    q = Cloth(name, (.25, .235, .16)); at = q.blocks(.0085); c = q.mix(q.spots(8, at, .50, .503, 5), (.265, .245, .165, 1), (.165, .165, .098, 1)); c = q.mix(q.spots(12, at, .565, .568, 5, (1, 1, 1.3), 4), c, (.385, .355, .265, 1)); c = q.mix(q.spots(11, at, .575, .578, 5, (1, 1, 1.3), 9), c, (.085, .080, .050, 1)); return q.finish(c, .93, .5, .5)

def multicam():
    q = Cloth('мультикам', (.24, .21, .13)); c = q.mix(q.spots(7, q.pos, .42, .60, 2, (1, 1, 1.8)), (.265, .215, .135, 1), (.150, .155, .080, 1)); c = q.mix(q.spots(10, q.pos, .56, .58, 3, (1, 1, 2.2), 5), c, (.085, .100, .046, 1)); c = q.mix(q.spots(15, q.pos, .62, .63, 3, (1, 1, 2.8), 8), c, (.055, .036, .022, 1)); c = q.mix(q.spots(17, q.pos, .645, .655, 3, (1, 1, 2.6), 13), c, (.42, .37, .27, 1)); return q.finish(c, .92, .5, .5)

def plain(name, dark, light, rough=.9, bump=.4, weave=.4, metal=0., dirt=.5, scale=7):
    q = Cloth(name, light); return q.finish(q.mix(q.rg(q.noise(scale, 6), .35, .65), (*dark, 1), (*light, 1)), rough, bump, weave, metal, dirt)

def flat(name, color, rough=.5, metal=0., glow=0.):
    q = Cloth(name, color); m = q.finish((*color, 1), rough, 0, 0, metal, 0)
    if glow: q.p.inputs['Emission Color'].default_value = (*color, 1); q.p.inputs['Emission Strength'].default_value = glow
    return m

def skin(tone):
    q = Cloth('шкіра', tone); r, g, b = tone; c = q.mix(q.rg(q.noise(28, 6), .35, .7), (r * .82, g * .72, b * .68, 1), (r * 1.08, g * 1.05, b * 1.0, 1)); c = q.mix(q.mul(q.rg(q.noise(9, 4), .52, .66), .5), c, (.12, .085, .055, 1)); m = q.finish(c, .55, .15, .1, dirt=0); q.p.inputs['Subsurface Weight'].default_value = .12; q.p.inputs['Subsurface Radius'].default_value = (.010, .004, .002); return m

def paints():
    common = dict(pixel=pixel(), multicam=multicam(), olive=plain('олива', (.070, .078, .040), (.115, .122, .066)), ranger=plain('ranger green', (.052, .060, .040), (.085, .094, .064)), coyote=plain('койот', (.150, .105, .060), (.225, .165, .098)),
        black=plain('чорний пластик', (.014, .014, .015), (.030, .030, .031), .55, .1, .1, 0., .12), steel=plain('сталь', (.030, .030, .032), (.075, .074, .072), .38, .05, 0, .85, .12), wood=plain('дерево', (.13, .075, .035), (.25, .155, .08), .7), bakelite=plain('бакеліт', (.115, .032, .014), (.19, .060, .026), .42, .05, 0, 0., .15), tan=plain('пісочний пластик', (.165, .125, .078), (.235, .185, .120), .6, .1, .1, 0., .2),
        greenmetal=plain('зелена фарба', (.050, .062, .032), (.085, .100, .054), .5, .1, 0, .1, .3), rubber=plain('підошва', (.022, .020, .018), (.055, .046, .036), .9, .3, 0, 0., .7), boot=plain('черевик', (.120, .080, .045), (.200, .140, .082), .75, .3, .2, 0., .5), glove=plain('рукавиця', (.040, .042, .032), (.085, .085, .062), .85, .3, .3, 0., .0), darkglove=plain('чорна рукавиця', (.016, .016, .017), (.04, .04, .04), .8, .3, .3, 0., 0.),
        orange=flat('помаранчевий', (.75, .16, .015), .6), brass=plain('латунь', (.30, .19, .06), (.55, .38, .14), .35, .1, 0, .8, .1), redwood=plain('червоне дерево', (.17, .050, .018), (.32, .105, .038), .45, .1, 0, 0., .1), ear=plain('навушники', (.050, .055, .036), (.085, .090, .060), .6, .1, .1, 0., .1), fleece=plain('олива фліс', (.105, .110, .048), (.165, .165, .078), .95, .5, .8), brown=plain('коричнева сорочка', (.085, .062, .036), (.140, .105, .064), .93, .4, .5),
        strap=plain('стропа', (.050, .050, .032), (.090, .088, .058), .9, .2, .6), rags=plain('ганчір’я', (.055, .062, .028), (.170, .150, .080), .95, .9, .6, scale=22), leaf=plain('листя', (.040, .058, .018), (.150, .135, .060), .9, .2, .1, scale=38), mat=plain('каремат', (.040, .050, .034), (.060, .072, .050), .95, .2, 0),
        screen=flat('екран', (.05, .16, .22), .15, 0., .6), glass=flat('окуляри', (.012, .013, .015), .08), eye=flat('око', (.62, .58, .53), .25), iris=flat('зіниця', (.035, .045, .040), .15), white=flat('білий', (.62, .60, .55), .8), cross=flat('хрест', (.42, .020, .018), .8), blue=flat('синій', (.010, .085, .42), .8), yellow=flat('жовтий', (.72, .42, .012), .8), team=plain('стрічка сторони', (.60, .30, .012), (.85, .46, .025), .5, .1, .1, 0., .25, 14))
    return common

HAIR = dict(brown=((.030, .017, .009), (.075, .043, .023)), dark=((.010, .008, .007), (.030, .022, .016)), red=((.110, .040, .014), (.22, .085, .030)), grey=((.055, .050, .045), (.17, .155, .14)), fair=((.15, .095, .045), (.30, .205, .105)))
TONES = ((.50, .285, .195), (.55, .335, .24), (.44, .245, .16))

def man(name, title, uniform='pixel', shirt=None, vest='ranger', pouch='ranger', pack='ranger', tone=0, hair='brown', mask='olive', glove='glove', helmet='uniform', arms='ak', height=1., stout=1., clip='Idle', **k):
    return dict(k, name=name, title=title, uniform=uniform, shirt=shirt or uniform, vest=vest, pouch=pouch, pack=pack, tone=tone, hair=hair, mask=mask, glove=glove, helmet=helmet, arms=arms, height=height, stout=stout, clip=clip)

MEN = [
    man('Rifleman', 'Стрілець', arms='ak', vest='pixel', pouch='pixel', full=True, eyes='goggles', kneepads=True, clip='Fire', tone=1, seed=3),
    man('Commander', 'Командир', uniform='multicam', shirt='brown', vest='coyote', pouch='coyote', pack='coyote', arms='ar', beard=.75, hair='brown', mask='coyote', kit='command', nvg=True, height=1.02, clip='Idle', seed=5),
    man('Gunner', 'Кулеметник', shirt='fleece', vest='coyote', pouch='coyote', arms='pkm', beard=1.2, hair='red', kit='gunner', stout=1.13, height=1.04, kneepads=True, glove='darkglove', clip='Walk', rolled=True, seed=8),
    man('Launcher', 'Гранатометник', vest='coyote', pouch='coyote', arms='ak', launcher=True, covered=True, eyes='goggles', full=True, clip='Kneel', kneepads=True, height=.98, seed=11),
    man('Sniper', 'Снайпер', uniform='olive', vest='olive', pouch='olive', arms='sniper', hood=True, covered=True, clip='Prone', height=.97, seed=14, mask='rags'),
    man('Medic', 'Медик', uniform='multicam', shirt='fleece', vest='multicam', pouch='ranger', arms='ar', kit='medic', backpack='medic', pack='coyote', hair='fair', tone=1, clip='Run', height=.97, mask='multicam', glasses=True, seed=17),
    man('DroneOperator', 'Оператор дрона', shirt='fleece', vest='pixel', pouch='pixel', pack='pixel', arms='pad', cap=True, goggles=True, backpack='roll', slung=True, beard=.45, hair='dark', tone=2, clip='Pad', height=1., seed=20),
    man('Stormtrooper', 'Штурмовик', uniform='multicam', shirt='brown', vest='multicam', eyes='goggles', arms='malyuk', armour=True, covered=True, glasses=True, kneepads=True, shovel=True, mask='black', glove='darkglove', helmet='vest', height=1.03, stout=1.05, clip='Walk', seed=23),
]
P = {}

def colours(m):
    if not P: P.update(paints())
    for h in (m['hair'],):
        if 'hair ' + h not in P: P['hair ' + h] = plain('волосся ' + h, *HAIR[h], .75, .9, .5, 0., 0., 45)
    s = f'skin {m["tone"]}'
    if s not in P:
        P[s] = skin(TONES[m['tone']]); r, g, b = TONES[m['tone']]; P['lips ' + s] = plain('губи', (r * .74, g * .52, b * .52), (r * .86, g * .62, b * .60), .5, .3, .1, 0., 0., 40)
    d = dict(P); d.update(uniform=P[m['uniform']], shirt=P[m['shirt']], vest=P[m['vest']], pouch=P[m['pouch']], pack=P[m['pack']], mask=P[m['mask']], glove=P[m['glove']], hair=P['hair ' + m['hair']], skin=P[s], lips=P['lips ' + s]); return d

def stages(m):
    """What a soldier is made of, in the order of dressing."""
    g = m.get; M = colours(m); w = m['stout']
    yield 'голова й обличчя', lambda: B.head(M, g('beard', 0), bool(g('covered')), bool(g('glasses')), seed=m['seed'])
    yield 'форма зі складками й кишенями', lambda: B.uniform(M, m['seed'], w, bool(g('rolled')))
    yield 'черевики', lambda: B.boots(M)
    yield 'рукавиці', lambda: B.hands(M)
    yield 'плитоноска, підсумки, рація, пояс', lambda: B.vest(M, g('kit', 'rifle'), True, bool(g('armour')), w)
    def cover():
        if g('hood'): B.hood(M)
        elif g('cap'): B.cap(M)
        else: B.helmet(M, m['helmet'], True, bool(g('nvg')), full=bool(g('full')), goggles=g('eyes') == 'goggles')
        if g('goggles'): B.goggles(M)
    yield 'маскувальна накидка' if g('hood') else 'кепка й FPV-окуляри' if g('cap') else 'шолом у чохлі, окуляри, навушники', cover
    def extras():
        B.bands(M, w)
        if m['arms'] != 'pad' and not g('hood'): B.sling(M, w)
        if g('kneepads'): B.knees(M)
        if g('launcher'): B.launcher(M)
        if g('backpack'): B.backpack(M, medic=g('backpack') == 'medic', roll=g('backpack') == 'roll')
        if g('shovel'): B.shovel(M)
        if g('slung') and not g('backpack'): B.rifle_on_back(M)
    yield 'стрічки на рукавах, прапор, решта спорядження', extras
    def arms(): m['grip'] = B.weapon(M, m['arms'])
    yield 'пульт керування' if m['arms'] == 'pad' else 'зброя', arms


# ---- one mesh on a skeleton
BODY = ['hips', 'spine', 'chest', 'neck'] + [b + s for s in 'LR' for b in ('arm', 'fore', 'leg', 'shin')]

def weights(points, bones):
    names = BODY if bones == 'body' else bones.split(); w = np.zeros((len(points), len(names)), np.float32)
    if len(names) == 1: w[:] = 1; return names, w
    ends = {b: (np.array(B.J[a]), np.array(B.J[z])) for b, a, z, _ in V.BONES}
    for i, b in enumerate(names):
        a, z = ends[b]; ab = z - a; t = np.clip((points - a) @ ab / (ab @ ab), 0, 1); d = np.linalg.norm(points - a - t[:, None] * ab, axis=1); side = b[-1] if b[-1] in 'LR' else None; r = V.RADIUS[b[:-1] if side else b]
        w[:, i] = 1 / np.maximum(d / r, .15) ** (7 if not bones == 'body' else 6)
        if side: w[:, i] *= np.clip((points[:, 0] * (1 if side == 'R' else -1) + .02) / .04, 0, 1)
    order = np.sort(w, 1)[:, -min(4, len(names))][:, None]; w[w < order] = 0; w /= w.sum(1, keepdims=True); w[w < .02] = 0; w /= w.sum(1, keepdims=True); return names, w

def pieces(): return [o for o in bpy.context.scene.collection.objects if o.type == 'MESH' and 'bones' in o]

def bind(m, parts, rig):
    """Joins the pieces into one mesh and ties it to the skeleton."""
    co, faces, mats, index, groups, smooth, sharp = [], [], [], [], {}, [], []; base = 0
    for o in parts:
        me = o.data; n = len(me.vertices); a = np.empty(n * 3, np.float32); me.vertices.foreach_get('co', a); a = a.reshape(-1, 3); co.append(a)
        mat = me.materials[0]
        if mat not in mats: mats.append(mat)
        k = mats.index(mat); f = [tuple(v + base for v in p.vertices) for p in me.polygons]; faces += f; index += [k] * len(f); s = np.empty(len(f), bool); me.polygons.foreach_get('use_smooth', s); smooth.append(s)
        at = me.attributes.get('sharp_edge')
        if at: e = np.empty(len(me.edges), bool); at.data.foreach_get('value', e); v = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get('vertices', v); sharp.append(np.sort(v.reshape(-1, 2)[e] + base, 1))
        names, w = weights(a, o['bones'])
        for i, b in enumerate(names):
            hit = np.nonzero(w[:, i])[0]
            if len(hit): groups.setdefault(b, []).append((hit + base, w[hit, i]))
        base += n; bpy.data.objects.remove(o); bpy.data.meshes.remove(me)
    co = np.concatenate(co); me = bpy.data.meshes.new(m['name']); me.from_pydata(co.tolist(), [], faces); [me.materials.append(x) for x in mats]
    me.polygons.foreach_set('material_index', index); me.polygons.foreach_set('use_smooth', np.concatenate(smooth))
    if sharp:
        s = np.concatenate(sharp).astype(np.int64); keys = set((s[:, 0] * base + s[:, 1]).tolist()); v = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get('vertices', v); v = np.sort(v.reshape(-1, 2), 1).astype(np.int64); flag = np.isin(v[:, 0] * base + v[:, 1], list(keys)); me.attributes.new('sharp_edge', 'BOOLEAN', 'EDGE').data.foreach_set('value', flag)
    r = me.attributes.new('rest', 'FLOAT_VECTOR', 'POINT'); r.data.foreach_set('vector', co.ravel())
    o = bpy.data.objects.new(m['name'], me); bpy.context.scene.collection.objects.link(o)
    for b, chunks in groups.items():
        g = o.vertex_groups.new(name=b)
        for hit, w in chunks:
            q = np.round(w * 50) / 50
            for value in np.unique(q): g.add(hit[q == value].tolist(), float(value), 'REPLACE')
    o.parent = rig; o.modifiers.new('skeleton', 'ARMATURE').object = rig; return o

def mark(o):
    """Loose pieces get the place of their points too, so the pattern shows before they are joined."""
    if o['bones'] == 'weapon': o.location = (.10, .42, 1.12)      # floats in front until the hands take it
    if 'rest' in o.data.attributes: return
    a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', a); o.data.attributes.new('rest', 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', a)

def finish(m, place, turn=0., clips=None):
    rig = V.armature(m['title']); body = bind(m, pieces(), rig); rig.location = place; rig.rotation_euler[2] = math.radians(turn); rig.scale = (m['height'],) * 3; rig.hide_viewport = False; rig.data.display_type = 'STICK'
    pad = m['arms'] == 'pad'; m['clips'] = {c: V.record(rig, c, m['grip']) for c in (clips or (['Pad', 'Walk', 'Run', 'Death'] if pad else ['Idle', 'Walk', 'Run', 'Fire', 'Kneel', 'Prone', 'Death']))}
    m['rig'], m['body'] = rig, body; V.play(rig, m['clips'].get(m['clip']) or next(iter(m['clips'].values()))); print('MAN', m['name'], len(body.data.polygons), 'faces', round(time.time() - T0, 1), 's', flush=True); return rig

def build(m, place, turn=0., clips=None):
    for _, f in stages(m): f()
    return finish(m, place, turn, clips)

def row(i): return (-(i - 3.5) * 1.35, 0 if i % 2 else -.0, 0)

if __name__ == '__main__' and MODE == 'draft':
    kit.scene(); out = args[1]; only = args[2].split(',') if len(args) > 2 else None; men = [m for m in MEN if not only or m['name'] in only]
    clip = args[3] if len(args) > 3 else None; frame = int(args[4]) if len(args) > 4 else 12
    for i, m in enumerate(men):
        if clip and clip != 'own': m['clip'] = clip
        build(m, ((i - (len(men) - 1) / 2) * 1.3, 0, 0), 180 - 18, [m['clip']]); m['rig'].hide_render = True
    bpy.context.scene.frame_set(frame); w = max(1, len(men)); wide = w * 1.3 + .4
    if len(args) > 6 and args[6] == 'face':
        for i in range(len(men)): x = (i - (len(men) - 1) / 2) * 1.3; kit.picture(f'{out}/{args[5]}_{i}.png', (x - .25, -1.9, 1.62), (x + .0, 0, 1.38), 62, 28, (760, 900))
        sys.exit()
    kit.picture(f'{out}/{args[5] if len(args) > 5 else "men"}.png', (0, -(wide * 1.02 + 1.2), 1.5), (0, 0, .92), 40, 24, (2000, 560 if w > 4 else 1000) if w > 1 else (900, 1100))
    print('DONE', round(time.time() - T0), 's')

if __name__ == '__main__' and MODE == 'sheet':
    kit.scene(); m = next(x for x in MEN if x['name'] == args[2]); build(m, (0, 0, 0), float(args[4])); m['rig'].hide_render = True; n = 0
    for part in args[3].split(','):
        c, frames = part.split(':'); V.play(m['rig'], m['clips'][c])
        for f in frames.split('+'): bpy.context.scene.frame_set(int(f)); kit.picture(f'{args[1]}/sheet_{n:02}.png', (0, -5.2, 1.25), (0, 0, .85), 50, 6, (340, 380)); n += 1
    print('DONE', round(time.time() - T0), 's')

CLIPS = dict(Idle='спокій', Walk='крок', Run='біг', Fire='стрільба стоячи', Kneel='стрільба з коліна', Prone='стрільба лежачи', Death='падіння', Pad='керування дроном')

def label(m, place):
    t = bpy.data.curves.new(m['title'], 'FONT'); t.body = m['title']; t.size = .17; t.align_x = 'CENTER'; t.extrude = .004; o = bpy.data.objects.new('напис ' + m['title'], t); o.location = (place[0], place[1], 2.12); o.rotation_euler[0] = math.radians(90); bpy.context.scene.collection.objects.link(o); t.materials.append(flat('напис', (.9, .88, .8), .6, 0, .6)); return o

def ground():
    g = kit.Shape(); g.box((0, 0, -.03), (40, 40, .06)); q = kit.Paint('земля', (.10, .105, .06)); q.K.new(q.mix(q.rg(q.noise(1.3, 9, .65), .35, .65), (.075, .085, .035, 1), (.150, .120, .070, 1)), q.p.inputs['Base Color']); q.p.inputs['Roughness'].default_value = .95; return g.done('земля', q.m)

def lights():
    sun = bpy.data.objects.new('сонце', bpy.data.lights.new('сонце', 'SUN')); sun.data.energy = 4; sun.data.angle = .03; sun.data.color = (1, .92, .8); sun.rotation_euler = (math.radians(50), 0, math.radians(-35)); bpy.context.scene.collection.objects.link(sun)
    w = bpy.context.scene.world = bpy.data.worlds.new('небо'); w.use_nodes = True; b = next(x for x in w.node_tree.nodes if x.type == 'BACKGROUND'); b.inputs[0].default_value = (.50, .62, .80, 1); b.inputs[1].default_value = .8; bpy.context.scene.view_settings.view_transform = 'AgX'

def tell(text): print('SHOW', round(time.time() - T0, 1), text, flush=True)

def show():
    """The whole work on screen: the first soldier piece by piece, his movements, then the others. The window stays open."""
    bpy.context.preferences.view.show_splash = False; bpy.context.preferences.use_preferences_save = False   # only for this window
    sc = bpy.context.scene; sc.render.fps = V.FPS; sc.frame_start, sc.frame_end = 1, 10000; sc.sync_mode = 'FRAME_DROP'
    look = dict(spin=0., speed=.35, dist=3.1, at=Vector((0, 0, .95)), pitch=80., free=False)
    def view():
        for w in bpy.context.window_manager.windows:
            for a in w.screen.areas:
                if a.type == 'VIEW_3D': return w, a, a.spaces.active
        return None, None, None
    def title(text): w, a, _ = view(); a.header_text_set('   ' + text); tell(text)
    def camera():
        _, a, sp = view(); q = sp.region_3d; look['spin'] += look['speed']; q.view_perspective = 'PERSP'
        q.view_location = Vector(q.view_location).lerp(look['at'], .07); q.view_distance += (look['dist'] - q.view_distance) * .07; q.view_rotation = kit.Euler((math.radians(look['pitch']), 0, math.radians(look['spin']))).to_quaternion()
    def play_time(on):
        w, a, _ = view()
        if w.screen.is_animation_playing != on:
            with bpy.context.temp_override(window=w, area=a, region=next(r for r in a.regions if r.type == 'WINDOW')): bpy.ops.screen.animation_play()
    def script():
        """Yields how many seconds to wait after every step."""
        w, a, sp = view(); sp.shading.type = 'SOLID'; sp.shading.color_type = 'MATERIAL'; sp.shading.show_cavity = True; sp.shading.show_shadows = True; sp.overlay.show_relationship_lines = False; sp.overlay.show_cursor = False; sp.show_region_ui = False; sp.lens = 50
        q = sp.region_3d; q.view_location = (0, 0, .95); q.view_distance = 4; ground(); lights(); first = MEN[0]; todo = list(stages(first))
        title('Піхота ЗСУ. Збираю першого бійця: стрілець'); yield 2.
        for i, (name, f) in enumerate(todo):
            head = 'обличчя' in name or 'шолом' in name; look.update(dist=1.15 if head else 3.1, at=Vector((0, 0, 1.64 if head else .95))); title(f'Стрілець {i + 1}/{len(todo)}: {name}'); yield .5
            f(); [mark(o) for o in pieces()]; yield 2.6
        look.update(dist=2.7, at=Vector((0, 0, 1.0))); title('Фарбую: піксель ММ-14, тканина, пластик, пил на черевиках'); sp.shading.type = 'MATERIAL'; sp.shading.use_scene_lights = True; sp.shading.use_scene_world = True; yield 6.
        look.update(dist=1.5, at=Vector((0, 0, 1.45))); yield 5.
        title('Скелет: 18 кісток, одяг і спорядження рухаються за ними'); look.update(dist=3.6, at=Vector((0, 0, .9))); yield .3
        rig = finish(first, (0, 0, 0)); yield 4.
        play_time(True)
        for c in ('Idle', 'Walk', 'Run', 'Fire', 'Kneel', 'Prone', 'Death'):
            title('Анімація: ' + CLIPS[c]); sc.frame_set(1); V.play(rig, first['clips'][c]); look.update(at=Vector((0, 0, .45 if c in ('Prone', 'Death') else .85)), dist=4.0); yield 2.45 if c == 'Death' else 4.
        rig.hide_viewport = True; play_time(False); V.play(rig, first['clips'][first['clip']]); rig.location = row(0); rig.rotation_euler[2] = math.radians(162); label(first, row(0)); look.update(speed=0., pitch=80.)
        B.DETAIL = 1.4
        for i, m in enumerate(MEN[1:], 1):
            look.update(at=Vector((0, 0, .95)), dist=3.1, spin=150 + i * 7)
            for name, f in stages(m): title(f'{m["title"]} ({i + 1}/{len(MEN)}): {name}'); yield .15; f(); [mark(o) for o in pieces()]; yield .45
            yield 1.6
            finish(m, row(i), 162)['hide'] = 1; m['rig'].hide_viewport = True; label(m, row(i)); yield .2
        look.update(at=Vector((0, 0, 1.0)), dist=9., spin=0., pitch=82.); sc.frame_set(1); play_time(True)
        def all_play(c):
            for m in MEN: V.play(m['rig'], m['clips'].get(c) or m['clips'][m['clip'] if c is None else 'Pad'])
            sc.frame_set(1)
        for c in (None, 'Walk', 'Run', 'Death', None): title('Уся група: ' + (CLIPS[c] if c else 'кожен зі своїм рухом')); all_play(c); yield 2.45 if c == 'Death' else 7.
        title('Готово. Середня кнопка миші або два пальці — обертати, прокрутка чи щипок — наближати, пробіл — пауза'); look['free'] = True
    run = script(); state = dict(until=0., n=0, frame=0, t=time.time())
    def tick():
        try:
            if view()[1] is None: return .5
            if not look['free']: camera()
            state['n'] += 1
            if time.time() >= state['until']: state['until'] = time.time() + next(run)
            return .033
        except StopIteration: tell('FINISHED, window stays'); return None
        except Exception:
            import traceback; traceback.print_exc(); tell('FAILED'); return None
    def shots():
        """Pictures of this window alone, to check the show without touching the screen."""
        w, a, _ = view()
        if w is None: return 6.
        with bpy.context.temp_override(window=w, area=a): bpy.ops.screen.screenshot(filepath=f'{args[1]}/live_{int(time.time() - T0):03}.png', check_existing=False)
        f = bpy.context.scene.frame_current; tell(f'frame {f}, {(f - state["frame"]) / (time.time() - state["t"]):.0f} frames a second'); state.update(frame=f, t=time.time()); return 12. if time.time() - T0 < 200 else None
    bpy.app.timers.register(tick, first_interval=1.5)
    if len(args) > 1: bpy.app.timers.register(shots, first_interval=9.)

if __name__ == '__main__' and MODE == 'show': kit.scene(); show()
if __name__ == '__main__' and MODE == 'save':
    kit.scene(); ground(); lights(); bpy.context.scene.render.fps = V.FPS; bpy.context.scene.frame_end = 288
    for i, m in enumerate(MEN): build(m, row(i), 162)['title'] = m['title']; m['rig'].hide_set(True); label(m, row(i))
    c = bpy.data.objects.new('камера', bpy.data.cameras.new('камера')); bpy.context.scene.collection.objects.link(c); bpy.context.scene.camera = c; c.location = (0, -12.5, 1.9); c.rotation_euler = (math.radians(85.5), 0, 0); c.data.lens = 40
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args[1]), compress=True); print('SAVED', round(os.path.getsize(args[1]) / 1e6), 'MB', round(time.time() - T0), 's')

if __name__ == '__main__' and MODE == 'arms':
    kit.scene(); M = colours(MEN[0])
    for i, k in enumerate(('ak', 'ar', 'malyuk', 'pkm', 'sniper', 'rpg')):
        before = set(bpy.data.objects); B.launcher(M) if k == 'rpg' else B.weapon(M, k); m = Matrix.Translation(((i % 2) * 1.35 - .75, 0, 1.75 - i // 2 * .42)) @ Matrix.Rotation(math.radians(-90), 4, 'Z')
        if k == 'rpg': m = Matrix.Translation((.32, 0, .95)) @ Matrix.Rotation(math.radians(46.4), 4, 'Y') @ Matrix.Translation((.33, .235, -.985))
        for o in set(bpy.data.objects) - before: mark(o); o.location = (0, 0, 0); o.data.transform(m)
    kit.picture(f'{args[1]}/arms.png', (.08, -3.4, 1.36), (.08, 0, 1.36), 40, 24, (1900, 1000)); print('DONE', round(time.time() - T0), 's')

# ---- light copies for the game:  Blender -b --python Tools/make_soldiers.py -- game <folder> <name>
def shell(high, pick, voxel, gap, faces, name):
    """One closed skin around the chosen pieces: gaps narrower than two `gap` are filled, so nothing inside the helmet is left."""
    import openvdb as vdb
    bm = bmesh.new(); bm.from_mesh(high.data); lay = bm.verts.layers.deform.active; gun = high.vertex_groups['weapon'].index
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if (gun in v[lay]) != pick], context='VERTS'); bmesh.ops.triangulate(bm, faces=bm.faces); bm.verts.index_update()
    at, tri = np.array([v.co for v in bm.verts], np.float32), np.array([[v.index for v in f.verts] for f in bm.faces], np.uint32); bm.free(); grid = vdb.createLinearTransform(voxelSize=voxel); wide = gap / voxel + 3; none = np.zeros((0, 4), np.uint32)
    level = lambda p, t, q: vdb.FloatGrid.createLevelSetFromPolygons(p, triangles=t, quads=q, transform=grid, halfWidth=wide)
    p, t, q = level(at, tri, none).convertToPolygons(isovalue=gap, adaptivity=0); p, t, q = level(p, t, q).convertToPolygons(isovalue=.0006 - gap, adaptivity=0)
    me = bpy.data.meshes.new(name); me.from_pydata(p.tolist(), [], q.tolist() + t.tolist()); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bm.calc_volume(signed=True) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free(); kit.only([o]); m = o.modifiers.new('less', 'DECIMATE'); m.ratio = faces / sum(len(f.vertices) - 2 for f in me.polygons); m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='less'); return o

def light(m, out, size=1024):
    for _, f in stages(m): f()
    [bpy.data.objects.remove(o) for o in pieces() if o.name.startswith('antenna')]      # too thin for a light mesh
    rig = finish(m, (0, 0, 0)); high = m['body']; rig.data.pose_position = 'REST'; rig.scale = (1, 1, 1); bpy.context.view_layer.update(); parts = [shell(high, False, .006, .013, 2800, 'a'), shell(high, True, .0035, .004, 700, 'b')]
    split = len(parts[0].data.vertices); kit.only(parts); bpy.context.view_layer.objects.active = parts[0]; bpy.ops.object.join(); low = bpy.context.view_layer.objects.active; low.name = low.data.name = m['name']; low.data.polygons.foreach_set('use_smooth', [True] * len(low.data.polygons))
    # Weights of the nearest point of the detailed soldier; weapon only from weapon.
    names = [g.name for g in high.vertex_groups]; gun = names.index('weapon'); trees = {}
    for k in (True, False):
        ids = [v.index for v in high.data.vertices if (any(g.group == gun for g in v.groups)) == k]; t = KDTree(len(ids)); [t.insert(high.data.vertices[i].co, i) for i in ids]; t.balance(); trees[k] = t
    low.vertex_groups.clear(); groups = [low.vertex_groups.new(name=n) for n in names]
    for v in low.data.vertices:
        k = v.index >= split; w = {}
        for _, i, d in trees[k].find_n(v.co, 6):
            for g in high.data.vertices[i].groups: w[g.group] = w.get(g.group, 0) + g.weight / (d + .002)
        top = sorted(w.items(), key=lambda q: -q[1])[:4]; s = sum(q for _, q in top); [groups[g].add([v.index], q / s, 'REPLACE') for g, q in top if q / s > .02]
    kit.unwrap(low, .003)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.render.threads_mode = 'FIXED'; sc.render.threads = 4; b = sc.render.bake; b.use_selected_to_active = True; b.cage_extrusion = .016; b.max_ray_distance = .045; b.margin = 8
    target = bpy.data.materials.new('target'); target.use_nodes = True; node = target.node_tree.nodes.new('ShaderNodeTexImage'); target.node_tree.nodes.active = node; low.data.materials.clear(); low.data.materials.append(target)
    def sources(channel):
        for slot in high.material_slots:
            T = slot.material.node_tree; p = next(x for x in T.nodes if x.type == 'BSDF_PRINCIPLED'); ou = next(x for x in T.nodes if x.type == 'OUTPUT_MATERIAL')
            if channel is None: T.links.new(p.outputs[0], ou.inputs[0]); continue
            em = T.nodes.get('EM') or T.nodes.new('ShaderNodeEmission'); em.name = 'EM'; i = em.inputs[0]; [T.links.remove(l) for l in list(i.links)]; q = p.inputs.get(channel)
            if channel == 'team': f = 1. if slot.material == P['team'] else 0.; i.default_value = (f, f, f, 1)
            elif q.is_linked: T.links.new(q.links[0].from_socket, i)
            else: v = q.default_value; i.default_value = tuple(v) if hasattr(v, '__len__') else (v, v, v, 1)
            T.links.new(em.outputs[0], ou.inputs[0])
    px = {}
    for tag, channel, kind, samples in (('color', 'Base Color', 'EMIT', 4), ('rough', 'Roughness', 'EMIT', 2), ('metal', 'Metallic', 'EMIT', 1), ('team', 'team', 'EMIT', 4), ('normal', None, 'NORMAL', 4), ('ao', None, 'AO', 24)):
        im = bpy.data.images.new(tag, size, size, alpha=False); im.colorspace_settings.name = 'sRGB' if tag == 'color' else 'Non-Color'; node.image = im; sources(channel); sc.cycles.samples = samples; low.hide_render = False
        kit.only([low]); high.select_set(True); bpy.context.view_layer.objects.active = low; bpy.ops.object.bake(type=kind); a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); px[tag] = a.reshape(-1, 4); px[tag + '_im'] = im
    pack = np.stack([px['metal'][:, 0], px['ao'][:, 0], px['team'][:, 0], 1 - px['rough'][:, 0]], 1).astype(np.float32); mask = bpy.data.images.new('pack', size, size, alpha=True); mask.colorspace_settings.name = 'Non-Color'; mask.alpha_mode = 'CHANNEL_PACKED'; mask.pixels.foreach_set(pack.ravel())
    for im, tag in ((px['color_im'], 'Color'), (px['normal_im'], 'Normal'), (mask, 'Mask')): im.filepath_raw = f'{out}/{m["name"]}_{tag}.png'; im.file_format = 'PNG'; im.save()
    print('BAKED', m['name'], sum(len(p.vertices) - 2 for p in low.data.polygons), 'triangles', round(time.time() - T0), 's', flush=True)
    # Only the light body goes out. The movements lie one after another as tracks.
    bpy.data.objects.remove(high); low.parent = rig; low.modifiers.new('skeleton', 'ARMATURE').object = rig; low.data.materials.clear(); low.data.materials.append(bpy.data.materials.new(m['name'])); rig.data.pose_position = 'POSE'; rig.name = 'Rig'; rig.scale = (1, 1, 1); ad = rig.animation_data; ad.action = None
    for c, (act, slot) in m['clips'].items():
        for f in [f for l in act.layers for s in l.strips for bag in s.channelbags for f in bag.fcurves]: [f.modifiers.remove(x) for x in list(f.modifiers)]
        t = ad.nla_tracks.new(); t.name = c; s = t.strips.new(c, 1, act); s.name = c; s.action_slot = slot
    sc.render.fps = V.FPS; kit.only([rig, low]); bpy.ops.export_scene.fbx(filepath=f'{out}/{m["name"]}.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', mesh_smooth_type='OFF', use_tspace=False, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.3)
    if len(args) > 3:
        im = {k: px[k + '_im'] for k in ('color', 'team', 'normal')}; im['mask'] = mask; low.data.materials.clear(); low.data.materials.append(kit.textured(im, (.8, .45, .02)))
        for t in ad.nla_tracks: t.mute = True
        V.play(rig, m['clips'][args[3]]); sc.frame_set(12); kit.picture(f'{out}/{m["name"]}_look.png', (-1.0, 3.6, 1.4), (0, 0, .9), 55, 16, (700, 900))
    print('DONE', m['name'], round(time.time() - T0), 's')

if __name__ == '__main__' and MODE == 'game': import bmesh; from mathutils.kdtree import KDTree; kit.scene(); light(next(x for x in MEN if x['name'] == args[2]), args[1])
