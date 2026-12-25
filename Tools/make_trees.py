"""Trees of the Ukrainian landscape: poplar, birch, oak, spruce, pine and a bush. Sizes are in metres.
  Blender -b --python Tools/make_trees.py -- draft <folder> <foliage.png>   pictures for judging the shapes
  Blender -b --python Tools/make_trees.py -- final <folder> <foliage.png>   the same and Assets/Models/Trees/Trees.fbx
Foliage is flat cards with pictures of branches; the sheet comes from Tools/make_foliage.py.
Every tree has a "_far" twin with a few large cards. The second UV holds shade and sway in the wind (0 for wood).
Every card leans on the crown: its normals look away from the middle of the tree, so the light falls softly."""
import math, os, random, sys
import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index('--') + 1:]
FOLDER, SHEET = args[1], args[2]
BROAD, SMALL, SPRUCE, PINE = range(4)
UP = Vector((0, 0, 1))
CELL = 896 / 2048
# The far twin keeps one card of so many and stretches it in length and width.
FAR = {'poplar': (3, 1.25, 1.7), 'birch': (4, 1.3, 1.6), 'oak': (4, 1.3, 1.6), 'spruce': (4, 1.1, 2.0), 'pine': (4, 1.35, 1.6), 'bush': (4, 1.2, 1.7)}


class Tree:
    def __init__(self, seed, bark=0, far=None):
        self.bark, self.far, self.count, self.extra, self.top = bark, far, 0, [], 1.
        self.dice = random.Random(seed)
        self.points, self.faces, self.uvs, self.normals, self.kinds = [], [], [], [], []

    def r(self, low, high): return self.dice.uniform(low, high)

    def face(self, corners, uvs, normals, kind, extra):
        self.extra += extra
        start = len(self.points)
        self.points += corners; self.normals += normals; self.uvs += uvs; self.kinds.append(kind)
        self.faces.append(tuple(range(start, start + len(corners))))

    def tube(self, path, sides):
        """path: points with their radii. The strip of bark lies along the whole path."""
        rings = []
        for i, (at, radius) in enumerate(path):
            along = (path[min(i + 1, len(path) - 1)][0] - path[max(i - 1, 0)][0]).normalized()
            side = along.cross(Vector((.3, 1, .1))).normalized(); other = along.cross(side)
            rings.append([(at + (side * math.cos(a) + other * math.sin(a)) * radius, side * math.cos(a) + other * math.sin(a)) for a in (2 * math.pi * k / sides for k in range(sides + 1))])
        steps = len(rings) - 1; strip = lambda i, k: (self.bark * .25 + .004 + .242 * i / steps, .004 + .117 * k / sides)
        for i in range(len(rings) - 1):
            for k in range(sides):
                four = [rings[i][k], rings[i][k + 1], rings[i + 1][k + 1], rings[i + 1][k]]
                self.face([p for p, _ in four], [strip(i, k), strip(i, k + 1), strip(i + 1, k + 1), strip(i + 1, k)], [n for _, n in four], 1, [(.8, 0)] * 4)

    def card(self, foot, along, face, length, width, picture, middle, droop=0.):
        """A branch growing from foot; bends down by droop half-way."""
        self.count += 1
        if self.far:
            if self.count % self.far[0]: return
            length *= self.far[1]; width *= self.far[2]; droop = 0
        along = along.normalized(); side = along.cross(face).normalized()
        x, y = picture % 2 * .5, 1 - CELL * (picture // 2 + 1)
        bend = foot + along * length * .5
        tip = bend + (along - UP * droop).normalized() * length * .5
        rows = [(foot, 0), (bend, CELL / 2), (tip, CELL)] if droop else [(foot, 0), (tip, CELL)]
        for (a, va), (b, vb) in zip(rows, rows[1:]):
            four = [a - side * width / 2, a + side * width / 2, b + side * width / 2, b - side * width / 2]
            self.face(four, [(x + .01, y + va + .005), (x + .49, y + va + .005), (x + .49, y + vb - .005), (x + .01, y + vb - .005)], [((p - middle).normalized() + UP * .35).normalized() for p in four], 0,
                      # Foliage is darker near its foot, inside the crown, and moves more at the tips.
                      [(.5 + 1.1 * v, .25 + 1.1 * v) for v in (va, va, vb, vb)])

    def around(self, angle, rise): return Vector((math.cos(angle) * math.cos(rise), math.sin(angle) * math.cos(rise), math.sin(rise)))

    def trunk(self, height, radius, lean, sides, steps=5):
        turn = self.r(0, 6.28); path = []
        if self.far: sides = 3
        for i in range(steps + 1):
            t = i / steps
            path.append((Vector((math.cos(turn + t * 2) * lean * t, math.sin(turn + t * 2) * lean * t, height * t - (.15 if i == 0 else 0))), radius * ((1.35 if i == 0 else 1) - t * .9)))
        self.tube(path if not self.far else [path[0], path[-1]], sides)
        def at(t):
            i = min(int(t * steps), steps - 1); k = t * steps - i
            return path[i][0].lerp(path[i + 1][0], k)
        return at

    def object(self, name, materials):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.points, [], self.faces)
        layer = mesh.uv_layers.new(name='picture')
        for loop in mesh.loops: layer.data[loop.index].uv = self.uvs[loop.vertex_index]
        layer = mesh.uv_layers.new(name='shade')
        for loop in mesh.loops: layer.data[loop.index].uv = self.extra[loop.vertex_index]
        mesh.uv_layers.active_index = 0
        for m in materials: mesh.materials.append(m)
        for polygon, kind in zip(mesh.polygons, self.kinds): polygon.material_index = 0; polygon.use_smooth = True
        mesh.normals_split_custom_set_from_vertices(self.normals)
        o = bpy.data.objects.new(name, mesh); bpy.context.collection.objects.link(o)
        return o


def poplar(seed, far=None):
    """Pyramidal poplar of the roadside: branches go almost straight up."""
    t = Tree(seed, 0, far); h = t.r(17, 20); at = t.trunk(h * .93, .24, .35, 6)
    for i in range(58):
        k = .10 + .86 * (i / 58) ** .9; a = i * 2.4 + t.r(-.4, .4)
        girth = 1.45 * math.sin(math.pi * min(1, (k * .93 + .10)) ** .85) + .25
        out = t.around(a, 0); foot = at(k) + out * girth * t.r(.15, .5)
        t.card(foot, UP * 1.0 + out * t.r(.18, .38), out, t.r(2.7, 3.6) * (1.08 - k * .35), t.r(2.0, 2.7), BROAD, at(k) - UP * .5)
    return t


def birch(seed, far=None):
    """White trunk, loose crown, thin branches hang at the ends."""
    t = Tree(seed, 1, far); h = t.r(13, 16); at = t.trunk(h * .95, .17, .55, 6)
    for i in range(17):
        k = .26 + .68 * i / 17; a = i * 2.4 + t.r(-.5, .5); reach = 2.9 * math.sin(math.pi * min(1, (k - .12) * 1.04)) + .5
        out = t.around(a, 0); foot = at(k); end = foot + out * reach + UP * reach * .75
        if i % 2 == 0 and not far: t.tube([(foot, .045), (end, .012)], 3)
        for j in range(4):
            s = t.r(.45, 1); base = foot.lerp(end, s) + UP * .3; b = a + t.r(-1.1, 1.1); way = t.around(b, t.r(-.25, .35))
            t.card(base, way, UP.lerp(way, .3) + t.around(b + 1.5, 0) * t.r(-1.3, 1.3), t.r(2.7, 3.7), t.r(2.5, 3.3), SMALL, at(k), .8)
    for j in range(4): t.card(at(.93), UP + t.around(j * 1.57, 0) * .6, t.around(j * 1.57, 0), 2.1, 1.6, SMALL, at(.8), .0)
    return t


def oak(seed, far=None):
    """Any wide leafy tree of a mixed wood: oak, linden, maple."""
    t = Tree(seed + 20, 0, far); h = t.r(12, 15); at = t.trunk(h * .9, .30, .5, 6)
    for i in range(17):
        k = .24 + .70 * i / 17; a = i * 2.4 + t.r(-.5, .5); reach = 4.1 * math.sin(math.pi * min(1, (k - .12) * 1.04)) + .5
        out = t.around(a, 0); foot = at(k); end = foot + out * reach + UP * reach * .75
        if i % 2 == 0 and not far: t.tube([(foot, .045), (end, .012)], 3)
        for j in range(4):
            s = t.r(.45, 1); base = foot.lerp(end, s) + UP * .3; b = a + t.r(-1.1, 1.1); way = t.around(b, t.r(-.25, .35))
            t.card(base, way, UP.lerp(way, .3) + t.around(b + 1.5, 0) * t.r(-1.3, 1.3), t.r(3.0, 4.1), t.r(3.0, 3.9), BROAD, at(k), .35)
    for j in range(4): t.card(at(.93), UP + t.around(j * 1.57, 0) * .6, t.around(j * 1.57, 0), 3.2, 3.0, BROAD, at(.8), .0)
    return t


def spruce(seed, far=None):
    """Whorls of branches, long and drooping below, short and raised at the top."""
    t = Tree(seed, 2, far); h = t.r(16, 20); at = t.trunk(h * .97, .24, .15, 5, 3); rows = 16
    for i in range(rows):
        k = .07 + .86 * (i / (rows - 1)) ** .92; reach = (1 - k) ** .9 * 3.6 + .6; count = 6 if i < 6 else 5 if i < 10 else 4
        for j in range(count):
            a = j * 2 * math.pi / count + i * 1.1 + t.r(-.22, .22); long = reach * t.r(.86, 1.12)
            t.card(at(k) + UP * t.r(-.2, .2), t.around(a, -.30 + k * .7), UP + t.around(a + math.pi / 2, 0) * (1.0 if (i + j) % 2 else -1.0) * t.r(.6, 1.1), long * 1.05, long * (.95 if i < 9 else 1.2), SPRUCE, at(max(0, k - .12)), .5 * (1 - k))
    for j in range(2): t.card(at(.88), UP, t.around(j * 1.57, 0), h * .13, h * .06, SPRUCE, at(.8))
    return t


def pine(seed, far=None):
    """Bare reddish trunk, crown only in the upper part."""
    t = Tree(seed, 3, far); h = t.r(17, 21); at = t.trunk(h * .95, .23, .6, 6)
    for i in range(13):
        k = .56 + .40 * i / 13; a = i * 2.4 + t.r(-.4, .4); reach = 2.9 * math.sin(math.pi * min(1, (k - .43) * 1.45)) + .35
        foot = at(k); end = foot + t.around(a, 0) * reach + UP * reach * .35
        if not far: t.tube([(foot, .07), (end, .02)], 3)
        for j in range(5):
            base = foot.lerp(end, t.r(.45, 1)); b = a + t.r(-1.3, 1.3); way = t.around(b, t.r(.1, .75))
            t.card(base, way, UP.lerp(way, .2) + t.around(b + 1.5, 0) * t.r(-1.1, 1.1), t.r(2.3, 3.1), t.r(2.3, 3.0), PINE, foot - UP * .6)
    for j in range(4): t.card(at(.95), UP + t.around(j * 1.57, 0) * .7, t.around(j * 1.57, 0), 2.4, 2.4, PINE, at(.85))
    return t


def bush(seed, far=None):
    t = Tree(seed, 0, far)
    for i in range(24):
        a = i * 2.4 + t.r(-.3, .3); rise = .2 + 1.25 * (i / 24); way = t.around(a, rise)
        t.card(t.around(a + .5, 0) * t.r(.1, .5) - UP * .1, way, t.around(a, rise - 1.5), t.r(1.7, 2.4), t.r(1.6, 2.1), BROAD if seed % 2 else SMALL, Vector((0, 0, -.3)))
    return t


def leaf_material():
    m = bpy.data.materials.new('leaves'); m.use_nodes = True; n = m.node_tree.nodes; l = m.node_tree.links; n.clear()
    image = n.new('ShaderNodeTexImage'); image.image = bpy.data.images.load(SHEET)
    diffuse = n.new('ShaderNodeBsdfDiffuse'); through = n.new('ShaderNodeBsdfTranslucent'); both = n.new('ShaderNodeMixShader'); both.inputs[0].default_value = .3
    clear = n.new('ShaderNodeBsdfTransparent'); cut = n.new('ShaderNodeMath'); cut.operation = 'GREATER_THAN'; cut.inputs[1].default_value = .4
    mix = n.new('ShaderNodeMixShader'); out = n.new('ShaderNodeOutputMaterial')
    for a, b in ((image.outputs[0], diffuse.inputs[0]), (image.outputs[0], through.inputs[0]), (diffuse.outputs[0], both.inputs[1]), (through.outputs[0], both.inputs[2]), (image.outputs[1], cut.inputs[0]), (cut.outputs[0], mix.inputs[0]), (clear.outputs[0], mix.inputs[1]), (both.outputs[0], mix.inputs[2]), (mix.outputs[0], out.inputs[0])): l.new(a, b)
    return m


def plain(name, color):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*color, 1); b.inputs['Roughness'].default_value = .9
    return m


bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene; scene.render.engine = 'CYCLES'; scene.cycles.device = 'CPU'
scene.render.threads_mode = 'FIXED'; scene.render.threads = 8; scene.cycles.samples = 12; scene.cycles.transparent_max_bounces = 24
scene.cycles.use_denoising = True; scene.view_settings.view_transform = 'AgX'
leaves = leaf_material(); at = -21; models = []
for kind, gap in ((poplar, 6), (birch, 9), (oak, 10), (spruce, 9), (pine, 8.5), (bush, 5)):
    name = kind.__name__
    for v in range(2):
        for far in (None, FAR[name]):
            tree = kind(v + 1, far); o = tree.object(f'{name}{v}' + ('_far' if far else ''), [leaves]); models.append(o)
            print('TREE', o.name, 'triangles', sum(len(f) - 2 for f in tree.faces), 'height', round(max(p.z for p in tree.points), 1))
            # Pictures show the full trees in front and their far twins behind.
            o['place'] = (at + v * 2.2, v * 9 + (30 if far else 0))
    at += gap
if args[0] == 'final':
    for o in models: o.select_set(True)
    bpy.context.view_layer.objects.active = models[0]
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Models', 'Trees', 'Trees.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='OFF', bake_anim=False)
    bpy.ops.object.select_all(action='DESELECT')
for o in models: o.location = (*o['place'], 0)
bpy.ops.mesh.primitive_plane_add(size=300); bpy.context.object.data.materials.append(plain('ground', (.13, .15, .06)))
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); sun.data.energy = 4.5; sun.data.angle = .02; sun.rotation_euler = (math.radians(48), 0, math.radians(-38)); scene.collection.objects.link(sun)
world = bpy.data.worlds.new('sky'); scene.world = world; world.use_nodes = True; world.node_tree.nodes['Background'].inputs[0].default_value = (.45, .58, .75, 1); world.node_tree.nodes['Background'].inputs[1].default_value = .7
camera = bpy.data.objects.new('camera', bpy.data.cameras.new('camera')); scene.collection.objects.link(camera); scene.camera = camera
for name, eye, target, lens in (('side', (0, -50, 9), (0, 0, 8.2), 38), ('game', (0, -62, 66), (0, 17, 4), 42)):
    camera.location = eye; camera.data.lens = lens; camera.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 1500, 850; scene.render.filepath = os.path.join(FOLDER, name + '.png'); bpy.ops.render.render(write_still=True)
