"""Pictures of real grass for the cards of Meadow.cs, taken from the scanned plants of Poly Haven (CC0).
  Blender -b --python Tools/make_grass.py -- <scans> <Grass.png>
Sheet 2048 x 1024: eight patches of 512 x 512 seen from the side, their roots on the lower edge.
Lush grass, sunflowers, two more of lush, two tall with ears, two dry. Only light from the sky falls on them, the sun comes in the game."""
import math, os, random, sys
import bpy
import numpy as np
from mathutils import Vector

SCANS, OUT = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene; plants = {}
for name in ('grass_medium_01', 'grass_medium_02'):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(SCANS, name, name + '_1k.gltf'))
    for o in set(bpy.data.objects) - before:
        if o.type != 'MESH': continue
        o.data.transform(o.matrix_world.to_3x3().to_4x4()); o.parent = None; o.matrix_world.identity(); o.hide_render = True; plants[o.name.replace('grass_medium_', '').replace('_LOD0', '')] = o.data
# The seed heads are pictures on black: what is black there is air.
for m in bpy.data.materials:
    if not m.use_nodes or 'grass_medium_01' not in m.name: continue
    nodes, links = m.node_tree.nodes, m.node_tree.links; shader = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED'); source = shader.inputs['Base Color'].links[0].from_socket
    grey = nodes.new('ShaderNodeRGBToBW'); cut = nodes.new('ShaderNodeMath'); cut.operation = 'GREATER_THAN'; cut.inputs[1].default_value = .012
    links.new(source, grey.inputs[0]); links.new(grey.outputs[0], cut.inputs[0]); links.new(cut.outputs[0], shader.inputs['Alpha'])
# A white glow through every blade keeps the shadows inside a patch soft.
scene.render.engine = 'CYCLES'; scene.cycles.device = 'CPU'; scene.render.threads_mode = 'FIXED'; scene.render.threads = 8; scene.cycles.samples = 48; scene.cycles.transparent_max_bounces = 16
scene.render.film_transparent = True; scene.view_settings.view_transform = 'Standard'; scene.render.resolution_x = scene.render.resolution_y = 512
world = bpy.data.worlds.new('sky'); scene.world = world; world.use_nodes = True; world.node_tree.nodes['Background'].inputs[0].default_value = (1, 1, 1, 1); world.node_tree.nodes['Background'].inputs[1].default_value = 1.5
camera = bpy.data.objects.new('camera', bpy.data.cameras.new('camera')); scene.collection.objects.link(camera); scene.camera = camera; camera.data.type = 'ORTHO'
lush, tall, thin = ['01_mid_a', '01_mid_b', '01_large_c', '01_large_a', '01_large_b', '01_mid_c', '02_b', '02_c'], ['01_tall_a', '01_tall_b', '01_tall_c', '02_e', '02_d'], ['01_small_a', '01_small_b', '02_a']


def sunflower(dice):
    """One plant a metre high in this scale; materials: green, petals, seeds."""
    points, faces, kinds = [], [], []
    def add(corners, kind): start = len(points); points.extend(corners); faces.append(range(start, start + len(corners))); kinds.append(kind)
    height, bend = dice.uniform(.40, .52), dice.uniform(-.03, .03); top = Vector((bend, 0, height)); at = lambda t: Vector((bend * t * t, 0, height * t))
    for k in range(6):
        a, b = at(k / 6), at((k + 1) / 6)
        for q in range(5): r, s = (Vector((math.cos(x), math.sin(x), 0)) * .0065 for x in (q * 1.257, q * 1.257 + 1.257)); add([a + r, a + s, b + s, b + r], 0)
    for k in range(11):
        t = .16 + .74 * k / 11; turn = k * 2.4 + dice.uniform(-.4, .4); out = Vector((math.cos(turn), math.sin(turn), 0)); side = Vector((-out.y, out.x, 0)); size = dice.uniform(.10, .15) * (1.25 - t * .6); rows = []
        # A broad heart of a leaf that rises and then hangs.
        for i, wide in enumerate((.04, .30, .40, .36, .24, .10, 0)): u = i / 6; rows.append((at(t) + out * (.02 + size * u) + Vector((0, 0, size * (.55 * u - 1.0 * u * u))), side * size * wide))
        for (p, w), (q, v) in zip(rows, rows[1:]):
            for s in (1, -1): dip = Vector((0, 0, .012)); add([p - dip, q - dip, q + s * v, p + s * w], 0)
    yaw = dice.uniform(-.9, .9); face = Vector((math.sin(yaw), -math.cos(yaw), dice.uniform(-.15, .35))).normalized(); right = face.cross(Vector((0, 0, 1))).normalized(); up = right.cross(face); head = top + face * .02; r = dice.uniform(.034, .042)
    ring = lambda a, l, f=0: head + (right * math.cos(a) + up * math.sin(a)) * l + face * f
    for k in range(16): a = k * math.tau / 16; add([head + face * .012, ring(a, r, .006), ring(a + math.tau / 16, r, .006)], 2)
    for layer in (0, 1):
        for k in range(17):
            a = (k + layer * .5) * math.tau / 17 + dice.uniform(-.06, .06); l = r * dice.uniform(1.55, 1.85); f = dice.uniform(-.012, .006) - layer * .004
            add([ring(a - .05, r * .9, 0), ring(a - .13, r * 1.4, f * .5), ring(a, l, f), ring(a + .13, r * 1.4, f * .5), ring(a + .05, r * .9, 0)], 1)
    mesh = bpy.data.meshes.new('sunflower'); mesh.from_pydata(points, [], faces)
    for m in flower: mesh.materials.append(m)
    for f, kind in zip(mesh.polygons, kinds): f.material_index = kind
    return mesh


flower = []
for name, low, high in (('green', (.035, .062, .016), (.115, .165, .045)), ('petal', (.23, .105, .006), (.36, .205, .012)), ('seeds', (.018, .010, .005), (.11, .055, .018))):
    m = bpy.data.materials.new(name); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links; noise = n.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value = 60 if name != 'seeds' else 400; mix = n.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.inputs['A'].default_value = (*low, 1); mix.inputs['B'].default_value = (*high, 1)
    place = n.new('ShaderNodeNewGeometry'); l.new(place.outputs['Position'], noise.inputs['Vector']); l.new(noise.outputs[0], mix.inputs['Factor']); s = n['Principled BSDF']; l.new(mix.outputs['Result'], s.inputs['Base Color']); s.inputs['Roughness'].default_value = .9; flower.append(m)
sheet = np.zeros((1024, 2048, 4), np.float32)
for index, (kinds, count, wide, dry) in enumerate(((lush, 15, .62, 0), (None, 5, .60, 0), (lush + thin, 12, .56, .2), (lush + tall, 15, .66, .1), (tall + lush, 17, .72, .15), (tall, 18, .74, .35), (tall + thin, 17, .68, .85), (tall, 19, .74, 1))):
    dice = random.Random(index + 3); made = []
    for i in range(count):
        o = bpy.data.objects.new('blade', plants[dice.choice(kinds)] if kinds else sunflower(dice)); scene.collection.objects.link(o); at = (i + .5) / count - .5
        # Lower towards both ends, so patches melt into each other.
        o.scale = [dice.uniform(.8, 1.2) * (1 - 1.1 * at * at)] * 3; o.location = (at * wide * .78, dice.uniform(-.09, .09), -.008); o.rotation_euler = (0, 0, dice.uniform(0, 6.28) if kinds else 0); made.append(o)
    camera.data.ortho_scale = wide; camera.location = (0, -3, wide / 2); camera.rotation_euler = (math.radians(90), 0, 0)
    path = os.path.join(bpy.app.tempdir, 'patch.png'); scene.render.filepath = path; bpy.ops.render.render(write_still=True)
    image = bpy.data.images.load(path); a = np.empty(512 * 512 * 4, np.float32); image.pixels.foreach_get(a); a = a.reshape(512, 512, 4); bpy.data.images.remove(image)
    grey = a[..., :3].mean(-1, keepdims=True); a[..., :3] = a[..., :3] * (1 - dry) + grey * np.array([1.5, 1.22, .72]) * dry
    # All patches are equally bright, so the game can give them the colour of the meadow.
    if kinds: a[..., :3] *= (.16 / (((a[..., :3][a[..., 3] > .5]) ** 2.2).mean())) ** (1 / 2.2)
    # The depth of a patch is dark, and from above that would make a black bar: lift every row towards the mean.
    if kinds:
        solid = a[..., 3] > .5; mean = a[..., :3][solid].mean()
        for row in range(512):
            if solid[row].sum() > 8: a[row, :, :3] *= (mean / a[row, :, :3][solid[row]].mean()) ** .8
    # Colour flows past the edges of the blades, or small copies would get a dark rim.
    color, solid = a[..., :3].copy(), (a[..., 3] > .5).astype(np.float32)
    for _ in range(24):
        total = sum(np.roll(solid, s, (0, 1)) for s in ((1, 0), (-1, 0), (0, 1), (0, -1))); mean = sum(np.roll(color * solid[..., None], s, (0, 1)) for s in ((1, 0), (-1, 0), (0, 1), (0, -1))) / np.maximum(total, 1)[..., None]
        empty = (solid == 0) * (total > 0); color[empty] = mean[empty]; solid[empty] = 1
    color[solid == 0] = a[..., :3][a[..., 3] > .5].mean(0); a[..., :3] = color; a[:, :4, 3] = a[:, -4:, 3] = 0; a[-4:, :, 3] = 0
    x, y = index % 4 * 512, (1 - index // 4) * 512; sheet[y:y + 512, x:x + 512] = a; print('PATCH', index, 'covered', round(float((a[..., 3] > .4).mean()), 2), 'colour', a[..., :3][a[..., 3] > .5].mean(0).round(3))
    for o in made: bpy.data.objects.remove(o)
image = bpy.data.images.new('Grass', 2048, 1024, alpha=True); image.alpha_mode = 'CHANNEL_PACKED'; image.pixels.foreach_set(sheet.ravel()); image.filepath_raw = OUT; image.file_format = 'PNG'; image.save()
