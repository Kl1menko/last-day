"""Towed 155 mm howitzer after the M777 of the Ukrainian army, in its firing position.
  Blender -b --python Tools/make_howitzer.py -- draft <folder>   pictures of the unpainted model
  Blender -b --python Tools/make_howitzer.py -- final <folder>   textures, Howitzer.fbx and pictures
  Blender    --python Tools/make_howitzer.py -- show             builds it on screen, piece by piece
  Blender -b --python Tools/make_howitzer.py -- film <folder>    frames of the same assembly
Parts: Carriage stands on the ground, Cradle turns around PIVOT, Barrel slides back in the cradle, Ammo lies beside the gun."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from blender_kit import *
args = sys.argv[sys.argv.index('--') + 1:]; MODE = args[0]
scene()
CARRIAGE, CRADLE, BARREL, AMMO = 0, 1, 2, 3
PIVOT = Vector((0, -.55, .98)); G = 1.24; MUZZLE = 6.5   # axis of the barrel and its end
SIDES = (-1, 1)

def bands(q):
    ring = q.band(q.y, 4.35, 4.72); balancers = q.mul(q.M('GREATER_THAN', q.z, 1.2), q.band(q.M('ABSOLUTE', q.x), .22, .60), q.band(q.y, .75, 1.02))
    trails = q.mul(q.band(q.y, -2.75, -2.40), q.M('GREATER_THAN', q.nz, .3), q.M('LESS_THAN', q.z, .75), q.M('LESS_THAN', q.M('ABSOLUTE', q.x), 1.7))
    return q.M('ADD', q.M('ADD', ring, balancers), trails)
soot = [((0, 6.25, G), .75)]
P = material('paint', (.16, .22, .11), ((.032, .052, .022), (.058, .080, .034)), bands, soot)
ST = material('steel', (.25, .25, .26)); RB = material('rubber', (.03, .03, .03)); WD = material('wood', (.45, .32, .18)); CL = material('cloth', (.3, .29, .18)); GL = material('glass', (.05, .09, .14))

@step('опорна платформа')
def platform():
    s = Shape()
    s.loft([[(x * k, y * k2, z) for x, y in ((-.62, -.8), (-.35, -1.05), (.35, -1.05), (.62, -.8), (.62, .95), (.35, 1.25), (-.35, 1.25), (-.62, .95))] for z, k, k2 in ((.03, .9, .95), (.10, 1, 1), (.30, 1, 1), (.36, .92, .96))])
    s.cyl((0, -.2, .34), (0, -.2, .47), .50, .46, 28)
    for a in SIDES:
        s.box((a * .60, .15, .33), (.13, 1.7, .16)); s.cyl((a * .56, 1.05, .10), (a * .56, 1.05, .50), .11); s.cyl((a * .56, -.88, .10), (a * .56, -.88, .56), .12)
    s.done('platform', P)
    b = Shape()
    for k in range(14): t = k * 2 * math.pi / 14; b.cyl((.43 * math.cos(t), -.2 + .43 * math.sin(t), .46), (.43 * math.cos(t), -.2 + .43 * math.sin(t), .49), .022, n=6)
    b.done('bolts', ST)

@step('передні опори-стабілізатори')
def stabilisers():
    s, h = Shape(), Shape()
    for a in SIDES:
        s.beam((a * .56, 1.0, .30), (a * 1.05, 2.35, .25), .27, .24, .25, .20); s.beam((a * 1.05, 2.35, .25), (a * 1.42, 3.40, .09), .25, .20, .20, .07)
        s.box((a * 1.44, 3.45, .04), (.46, .34, .05), E(0, 0, -a * 19)); s.box((a * .74, 1.52, .43), (.10, .22, .12), E(0, 0, -a * 19))
        h.cyl((a * .60, 1.05, .50), (a * .82, 1.72, .46), .05); h.cyl((a * .82, 1.72, .46), (a * 1.03, 2.32, .38), .028, n=10)
    s.done('stabilisers', P); h.done('stabiliser rams', ST)

@step('станини із сошниками, що вгризаються в землю')
def trails():
    s, h = Shape(), Shape()
    for a in SIDES:
        s.beam((a * .56, -.86, .36), (a * 1.12, -2.25, .44), .32, .30, .36, .28); s.beam((a * 1.12, -2.2, .44), (a * 1.50, -3.35, .20), .40, .26, .50, .10)
        s.box((a * 1.56, -3.52, .10), (.70, .05, .52), E(28, 0, a * 18))
        for k in (-.24, 0, .24): s.box((a * 1.53 + k, -3.38 + a * k * .3, .20), (.03, .34, .22), E(14, 0, a * 18))
        s.cyl((a * .92, -2.25, .44), (a * 1.32, -2.25, .44), .17); s.box((a * .80, -1.45, .55), (.34, .5, .03), E(-3, 0, a * 21))
        h.cyl((a * .62, -1.0, .64), (a * .88, -1.65, .64), .062); h.cyl((a * .88, -1.65, .64), (a * 1.10, -2.2, .60), .035, n=10)
        for k in range(3): h.cyl((a * (.72 + k * .11) + a * .165, -1.25 - k * .27, .39), (a * (.72 + k * .11) + a * .178, -1.25 - k * .27, .39), .055, n=10)
    s.done('trails', P); h.done('trail dampers', ST)

@step('колеса, підняті над землею')
def wheels():
    t, r, h, arm = Shape(), Shape(), Shape(), Shape()
    for a in SIDES:
        x, y, z = a * 1.16, .62, .66
        for dx, rad in ((-.075, 0), (.075, 0)):
            t.cyl((x + dx - .075, y, z), (x + dx + .075, y, z), .50, n=30)
        for i in range(-1, 2, 2): t.cyl((x + i * .15, y, z), (x + i * .185, y, z), .50, .44, 30)
        for k in range(24):
            f = k * 2 * math.pi / 24
            for i in SIDES: t.box((x + i * .075, y + .505 * math.cos(f + i * .06), z + .505 * math.sin(f + i * .06)), (.14, .055, .03), E(math.degrees(f + i * .06) + 90))
        r.cyl((x + a * .10, y, z), (x + a * .192, y, z), .30, .28, 24); h.cyl((x + a * .18, y, z), (x + a * .25, y, z), .10, .08, 14); r.cyl((x - a * .19, y, z), (x - a * .1, y, z), .3, n=20)
        for k in range(8): f = k * math.pi / 4; h.cyl((x + a * .19, y + .19 * math.cos(f), z + .19 * math.sin(f)), (x + a * .215, y + .19 * math.cos(f), z + .19 * math.sin(f)), .022, n=6)
        arm.beam((a * .62, -.05, .40), (a * .90, y, z), .12, .20, .11, .15); arm.cyl((a * .80, y, z), (a * 1.0, y, z), .075); h.cyl((a * .66, .75, .42), (a * .86, .66, .60), .04, n=10)
    t.done('tyres', RB); r.done('rims', P); h.done('hubs', ST); arm.done('wheel arms', P)

@step('поворотна частина з цапфами')
def saddle():
    s = Shape(); prof = [(-.95, .47), (.32, .47), (.10, .74), (-.36, 1.10), (-.74, 1.10), (-.95, .82)]
    for a in SIDES:
        s.loft([[(x, y, z) for y, z in prof] for x in (a * .36, a * .43)]); s.cyl((a * .33, PIVOT.y, PIVOT.z), (a * .50, PIVOT.y, PIVOT.z), .12)
        s.box((a * .47, -.55, .66), (.08, .10, .40)); s.beam((a * .30, .55, .50), (a * .30, .05, .55), .09, .09, .09, .09)
    s.box((0, -.88, .60), (.72, .07, .26)); s.done('saddle', P)

@step('маховики наведення і приціли')
def aiming():
    w, b, g, st = Shape(), Shape(), Shape(), Shape()
    for a in SIDES:
        for c, r in (((a * .70, -.95, 1.02), .23), ((a * .62, -.45, 1.02), .19)):
            w.hoop(c, (a * .35, -1, .15), r, .017); w.cyl(c, (a * .46, c[1] + .22, .96), .025, n=8); q = Vector((a * .35, -1, .15)).to_track_quat('Z', 'Y')
            for k in range(3): f = k * 2.094 + .5; w.cyl(c, Vector(c) + q @ Vector((r * math.cos(f), r * math.sin(f), 0)), .012, n=5)
        b.cyl((a * .52, -.62, 1.0), (a * .60, -.62, 1.42), .06, .05, 10); b.box((a * .62, -.62, 1.50), (.17, .20, .19)); b.cyl((a * .62, -.62, 1.58), (a * .62, -.62, 1.76), .05, n=10); b.box((a * .62, -.60, 1.80), (.10, .17, .10))
        g.box((a * .62, -.505, 1.80), (.07, .015, .06)); g.box((a * .62, -.725, 1.50), (.12, .012, .12))
    b.box((-.80, -.66, 1.22), (.20, .13, .26), E(0, 0, 12)); g.box((-.815, -.729, 1.23), (.15, .012, .17), E(0, 0, 12))
    st.cyl((.46, -.30, 1.05), (.50, -.36, 2.55), .010, .005, 6); w.done('handwheels', ST); b.done('sights', P); g.done('optics', GL); st.done('antenna', ST)

@step('люлька: балони й відкатні труби')
def cradle():
    s, h = Shape(), Shape()
    for a in SIDES:
        s.cyl((a * .21, -.95, 1.02), (a * .21, 1.75, 1.02), .068); s.cyl((a * .38, -.05, 1.38), (a * .38, 1.42, 1.38), .118, n=20)
        for y in (-.06, .62, 1.36): s.cyl((a * .38, y, 1.38), (a * .38, y + .06, 1.38), .134, n=20)
        h.cyl((a * .38, -.95, 1.38), (a * .38, -.05, 1.38), .045, n=10)
        for k in range(9): h.cyl((a * .38, -.80 + k * .083, 1.38), (a * .38, -.758 + k * .083, 1.38), .055, .080, 12); 
        s.box((a * .30, -.55, 1.02), (.10, .55, .26)); s.box((a * .38, -.98, 1.36), (.17, .10, .20)); s.box((a * .31, .3, 1.16), (.05, .9, .10))
        h.pipe([(a * .48, 1.3, 1.44), (a * .53, .9, 1.50), (a * .52, .3, 1.46), (a * .49, -.2, 1.30), (a * .46, -.6, 1.12)], .016)
    s.cyl((0, -.15, 1.60), (0, 1.40, 1.60), .085, n=18); [s.cyl((0, y, 1.60), (0, y + .07, 1.60), .102, n=18) for y in (-.16, .55, 1.34)]; h.cyl((0, -.85, 1.60), (0, -.15, 1.60), .04, n=10)
    for y in (-.12, .60, 1.45):
        s.box((0, y, 1.50), (.92, .07, .07)); s.box((0, y, 1.02), (.58, .07, .08)); [s.box((a * .27, y, 1.24), (.07, .07, .46)) for a in SIDES]
    s.box((0, -.92, 1.02), (.62, .10, .16)); s.done('cradle', P, CRADLE); h.done('recoil rods', ST, CRADLE)

@step('передня ферма з вікнами')
def truss():
    s, b, g = Shape(), Shape(), Shape(); y0, y1 = 1.45, 3.35; n = 7
    for a in SIDES:
        for d in SIDES: s.box((a * .185, (y0 + y1) / 2, G + d * .185), (.05, y1 - y0, .07))
        for k in range(n + 1): s.box((a * .195, y0 + (y1 - y0) * k / n, G), (.03, .13, .36))
    for k in range(n + 1):
        for d in SIDES: s.box((0, y0 + (y1 - y0) * k / n, G + d * .20), (.36, .10, .03))
    s.box((0, 1.52, 1.30), (.96, .15, .50)); s.box((0, y1 + .04, G), (.46, .12, .46)); s.cyl((0, y1 + .08, G), (0, y1 + .22, G), .165, .15, 20)
    b.box((0, 2.05, 1.60), (.36, .34, .24)); b.box((0, 2.05, 1.46), (.20, .24, .07)); b.box((0, 2.52, 1.60), (.24, .10, .26), E(18)); g.box((0, 2.575, 1.615), (.18, .012, .19), E(18))
    s.done('truss', P, CRADLE); b.done('radar', P, CRADLE); g.done('radar face', GL, CRADLE)

@step('ствол 155 мм і затвор')
def barrel():
    s, h = Shape(), Shape()
    s.box((0, .18, G), (.34, .42, .34)); s.cyl((0, .36, G), (0, 1.0, G), .165, .155, 24); s.cyl((0, 1.0, G), (0, 3.6, G), .130, .118, 24); s.cyl((0, 3.6, G), (0, 5.80, G), .110, .090, 24)
    h.box((0, -.05, G), (.25, .07, .25)); h.cyl((0, -.14, G), (0, -.05, G), .10, n=16); h.pipe([(.17, .05, G), (.27, -.02, G + .02), (.27, -.02, G + .22)], .016)
    for y in (3.75, 5.68): s.cyl((0, y, G), (0, y + .06, G), .122, n=24)
    s.done('barrel', P, BARREL); h.done('breech', ST, BARREL)

@step('дулове гальмо')
def brake():
    s, d = Shape(), Shape()
    s.cyl((0, 5.76, G), (0, 6.02, G), .105, .135, 20)
    for y, w, l in ((6.03, .25, .07), (6.27, .25, .06), (6.47, .21, .05)):
        s.loft([[(x * w, y - abs(x) * .10 + dy, G + z * .155) for x, z in ((-1, -.55), (-.6, -1), (.6, -1), (1, -.55), (1, .55), (.6, 1), (-.6, 1), (-1, .55))] for dy in (0, l)])
    for z in SIDES: s.box((0, 6.265, G + z * .128), (.27, .51, .05))
    d.cyl((0, MUZZLE - .005, G), (0, MUZZLE + .024, G), .080, n=20); s.done('muzzle brake', P, BARREL); d.done('bore', RB, BARREL)

@step('боєкомплект розрахунку')
def ammunition():
    w, s, p, c = Shape(), Shape(), Shape(), Shape(); cx, cy = 2.15, -1.25
    for k in range(6): w.box((cx - .5 + k * .2, cy, .13), (.15, 1.0, .03))
    for k in range(3): w.box((cx, cy - .42 + k * .42, .06), (1.15, .10, .10))
    for i in range(4):
        for j in range(2):
            x, y = cx - .42 + i * .25, cy - .22 + j * .32
            s.cyl((x, y, .145), (x, y, .56), .078, n=14); s.cyl((x, y, .56), (x, y, .78), .078, .052, 14); s.cyl((x, y, .78), (x, y, .93), .052, .012, 14)
    for i in range(3): p.cyl((-2.25, -1.6 + i * .19, .10), (-1.45, -1.55 + i * .19, .10), .085, n=12)
    p.cyl((-2.2, -1.5, .25), (-1.4, -1.45, .25), .085, n=12); p.box((-1.95, -.75, .18), (.75, .42, .36), E(0, 0, 14)); p.box((-1.95, -.75, .37), (.78, .45, .03), E(0, 0, 14))
    for i, (x, y, r) in enumerate(((2.15, 1.75, 10), (2.3, 2.15, -8), (1.98, 2.5, 25), (2.2, 1.98, 0))): 
        z = .11 if i < 3 else .30
        c.loft([[(x + (u * math.cos(math.radians(r)) - v * k * math.sin(math.radians(r))), y + (u * math.sin(math.radians(r)) + v * k * math.cos(math.radians(r))), z + h * k) for v, h in ((-.2, -.05), (0, -.1), (.2, -.05), (.2, .05), (0, .1), (-.2, .05))] for u, k in ((-.34, .55), (-.24, 1), (.24, 1), (.34, .55))])
    w.done('pallet', WD, AMMO); s.done('shells', P, AMMO); p.done('charges', P, AMMO); c.done('sandbags', CL, AMMO)

def raise_gun(objects, degrees):
    m = Matrix.Translation(PIVOT) @ Matrix.Rotation(math.radians(degrees), 4, 'X') @ Matrix.Translation(-PIVOT)
    for o in objects: o.matrix_world = m @ o.matrix_world

VIEWS = (('side', (13, 4.2, 4.2), (0, 1.3, 1.9), 38), ('back', (-5.6, -7.6, 4.2), (0, .9, 1.4), 38), ('game', (3.5, -10.5, 13), (0, .8, .8), 42))
def flatten():
    """Plain colours instead of the slow painted materials."""
    for o in bpy.context.scene.collection.objects:
        if o.type != 'MESH' or not o.data.materials or 'pn' not in o.data.materials[0]: continue
        src = o.data.materials[0]; f = bpy.data.materials.get('flat ' + src.name)
        if not f:
            f = bpy.data.materials.new('flat ' + src.name); f.use_nodes = True; b = next(x for x in f.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = src.diffuse_color; b.inputs['Roughness'].default_value = .6
        o.data.materials[0] = f

def film(out, each=10, last=50):
    n = 0; total = each * len(STEPS) + last
    for i, (_, f) in enumerate(STEPS):
        f(); flatten()
        for _ in range(each + (last if i == len(STEPS) - 1 else 0)):
            t = math.radians(-50 + 300 * n / total)
            if n >= total - last: raise_gun([o for o in bpy.context.scene.collection.objects if o.get('part') in (CRADLE, BARREL)], 32 / 30 if n < total - last + 30 else 0)
            picture(f'{out}/film_{n:03}.png', (12.5 * math.cos(t), 1.2 + 12.5 * math.sin(t), 5.6), (0, 1.2, 1.1), 40, 6, (800, 500)); n += 1

if MODE == 'film': film(args[1])
elif MODE == 'show':
    show('Гаубиця за зразком M777')
else:
    OUT = args[1]
    for _, f in STEPS: f()
    if MODE == 'draft':
        tr = 0
        for o in bpy.context.scene.collection.objects: o.data.calc_loop_triangles(); tr += len(o.data.loop_triangles)
        print('TRIANGLES', tr)
        flatten()
        raise_gun([o for o in bpy.context.scene.collection.objects if o['part'] in (CRADLE, BARREL)], 32)
        for name, eye, at, lens in VIEWS: picture(f'{OUT}/draft_{name}.png', eye, at, lens, 10)
    else:
        body = join(); unwrap(body); print('UNWRAPPED', round(time.time() - T0), flush=True)
        images = bake(body, OUT, 'Howitzer', int(args[2]) if len(args) > 2 else 2048); parts = split(body, ('Carriage', 'Cradle', 'Barrel', 'Ammo')); bpy.data.objects.remove(body)
        look = textured(images, (.60, .20, .008))
        for o in parts:
            o.data.materials.clear(); o.data.materials.append(look); o.data.polygons.foreach_set('material_index', [0] * len(o.data.polygons))
        export(parts, OUT + '/Howitzer.fbx'); raise_gun(parts[1:3], 32)
        [im.pack() for im in images.values()]
        for name, eye, at, lens in VIEWS: picture(f'{OUT}/final_{name}.png', eye, at, lens, 16)
        bpy.ops.wm.save_as_mainfile(filepath=OUT + '/howitzer.blend')
    print('DONE', round(time.time() - T0), 's')
