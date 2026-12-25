"""Shared parts of the model scripts: shapes, painted materials, baking and export. Blender 5.3, baking on the CPU only."""
import bpy, bmesh, math, time
import numpy as np
from mathutils import Vector, Matrix, Euler

STEPS = []          # (title, function): what the live view shows one by one
CH = {}
T0 = time.time()

def step(title):
    def keep(f): STEPS.append((title, f)); return f
    return keep

def scene():
    # Only the scene is emptied: the user's own Blender settings stay as they are.
    bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
    return bpy.context.scene

def E(x=0, y=0, z=0): return Euler((math.radians(x), math.radians(y), math.radians(z))).to_matrix()

# ---- shapes: metres, +Y forward, Z up
class Shape:
    def __init__(self): self.bm = bmesh.new()
    def box(self, c, s, rot=None):
        m = Matrix.Translation(c) @ (rot.to_4x4() if rot else Matrix()) @ Matrix.Diagonal((*s, 1))
        bmesh.ops.create_cube(self.bm, size=1, matrix=m); return self
    def cyl(self, a, b, r1, r2=None, n=16):
        a, b = Vector(a), Vector(b); d = b - a
        m = Matrix.Translation((a + b) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        bmesh.ops.create_cone(self.bm, cap_ends=True, segments=n, radius1=r1, radius2=r1 if r2 is None else r2, depth=d.length, matrix=m); return self
    def loft(self, rings):
        vs = [[self.bm.verts.new(p) for p in r] for r in rings]; n = len(rings[0])
        for a, b in zip(vs, vs[1:]):
            for i in range(n): self.bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
        self.bm.faces.new(vs[0][::-1]); self.bm.faces.new(vs[-1]); return self
    def beam(self, a, b, wa, ha, wb, hb):
        """A box between two points that may grow thinner."""
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); side = d.cross(Vector((0, 0, 1))).normalized(); up = side.cross(d)
        ring = lambda p, w, h: [p + side * w / 2 * i + up * h / 2 * j for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        return self.loft([ring(a, wa, ha), ring(b, wb, hb)])
    def pipe(self, points, r, n=6):
        for p, q in zip(points, points[1:]): self.cyl(p, q, r, n=n)
        return self
    def hoop(self, c, normal, r, thick, n=18):
        q = Vector(normal).to_track_quat('Z', 'Y'); c = Vector(c)
        return self.pipe([c + q @ Vector((r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), 0)) for i in range(n + 1)], thick, 5)
    def done(self, name, mat, part=0):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(name); self.bm.to_mesh(me); self.bm.free()
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(mat)
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.set_sharp_from_angle(angle=math.radians(32))
        o['part'] = part; return o

# ---- materials
class Paint:
    """Small language over shader nodes."""
    def __init__(self, name, view):
        m = self.m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = (*view, 1)
        self.N, self.K = m.node_tree.nodes, m.node_tree.links
        self.p = next(x for x in self.N if x.type == 'BSDF_PRINCIPLED')
        g = self.n('ShaderNodeNewGeometry'); self.pos, self.normal, self.island = g.outputs['Position'], g.outputs['Normal'], g.outputs['Random Per Island']
        self.nx, self.ny, self.nz = self.split(self.normal); self.x, self.y, self.z = self.split(self.pos)
    def n(self, t, **k):
        x = self.N.new(t); [setattr(x, a, b) for a, b in k.items()]; return x
    def put(self, v, s):
        if hasattr(v, 'is_linked'): self.K.new(v, s)
        else: s.default_value = v
    def split(self, v): x = self.n('ShaderNodeSeparateXYZ'); self.K.new(v, x.inputs[0]); return x.outputs
    def M(self, op, a, b=0., clamp=True):
        x = self.n('ShaderNodeMath', operation=op, use_clamp=clamp); self.put(a, x.inputs[0]); self.put(b, x.inputs[1]); return x.outputs[0]
    def mul(self, *v):
        r = v[0]
        for q in v[1:]: r = self.M('MULTIPLY', r, q)
        return r
    def rg(self, v, a, b, c=0., d=1.):
        x = self.n('ShaderNodeMapRange'); self.put(v, x.inputs[0]); [self.put(q, x.inputs[i + 1]) for i, q in enumerate((a, b, c, d))]; return x.outputs[0]
    def mix(self, f, a, b, mode='MIX'):
        x = self.n('ShaderNodeMix', data_type='RGBA', blend_type=mode); self.put(f, x.inputs[0]); self.put(a, x.inputs[6]); self.put(b, x.inputs[7]); return x.outputs[2]
    def noise(self, s, d=6, r=.6, sc=(1, 1, 1), rot=(0, 0, 0)):
        mp = self.n('ShaderNodeMapping'); mp.inputs['Scale'].default_value = sc; mp.inputs['Rotation'].default_value = rot; self.K.new(self.pos, mp.inputs[0])
        t = self.n('ShaderNodeTexNoise'); t.inputs['Scale'].default_value = s; t.inputs['Detail'].default_value = d; t.inputs['Roughness'].default_value = r; self.K.new(mp.outputs[0], t.inputs['Vector']); return t.outputs[0]
    def band(self, v, a, b): return self.mul(self.M('GREATER_THAN', v, a), self.M('LESS_THAN', v, b))

def material(kind, view, base=None, bands=None, soot=(), low=(.05, .7), edge=.016):
    """kind: paint, steel, rubber, wood, cloth, glass. bands(q) returns where the team colour goes. low: heights where mud starts and ends."""
    q = Paint(kind if base is None or kind != 'paint' else kind, view); M, mul, rg, mix, noise = q.M, q.mul, q.rg, q.mix, q.noise
    ao = q.n('ShaderNodeAmbientOcclusion', samples=8); ao.inputs['Distance'].default_value = .3; AO = ao.outputs['AO']
    bv = q.n('ShaderNodeBevel', samples=8); bv.inputs[0].default_value = edge
    wide = q.n('ShaderNodeBevel', samples=8); wide.inputs[0].default_value = edge * 1.7
    dt = q.n('ShaderNodeVectorMath', operation='DOT_PRODUCT'); q.K.new(wide.outputs[0], dt.inputs[0]); q.K.new(q.normal, dt.inputs[1])
    rim = mul(rg(M('SUBTRACT', 1., dt.outputs['Value']), .01, .09), rg(AO, .35, .6))
    vert = rg(M('ABSOLUTE', q.nz), .35, .7, 1., 0.); up = rg(q.nz, .4, .9); mudline = rg(q.z, low[0], low[1], 1., 0.)
    metal, rough, team, chip = 0., .7, 0., 0.
    if kind == 'paint':
        dark, light = base
        c = mix(rg(noise(2.1, 5, .55), .38, .62), (*dark, 1), (*light, 1))
        c = mix(1., c, mix(q.island, (.80, .80, .80, 1), (1.22, 1.18, 1.12, 1)), 'MULTIPLY')
        c = mix(mul(up, .16), c, (.16, .16, .10, 1)); c = mix(rg(noise(4, 9, .7), .45, .75, 0., .35), c, mix(.5, c, (.15, .16, .10, 1)))
        if bands: team = mul(bands(q), rg(noise(15, 8, .7), .30, .38)); c = mix(team, c, (.45, .44, .41, 1))
        scratch = mul(rg(noise(2.2, 3, .5, (2, 26, 60), (.25, .1, .3)), .67, .70), rg(noise(1.7), .5, .6)); c = mix(mul(scratch, .7), c, (.20, .20, .14, 1))
        primer = mul(rim, rg(noise(13, 9, .72), .46, .54)); c = mix(primer, c, (.10, .050, .026, 1)); chip = mul(rim, rg(noise(13, 9, .72), .53, .59))
        c = mix(mul(rg(noise(21, 7, .7), .71, .74), .8), c, (.075, .04, .02, 1)); c = mix(chip, c, (.22, .21, .195, 1)); metal = mul(chip, .85)
        streak = mul(vert, rg(noise(1., 7, .6, (15, 15, .9)), .55, .75)); c = mix(mul(streak, .5), c, (.030, .026, .018, 1))
        rough = M('SUBTRACT', rg(noise(9, 8), .3, .7, .50, .78), mul(chip, .25))
    elif kind == 'steel':
        rust = rg(noise(12, 9, .7), .48, .66); c = mix(rust, (.055, .054, .052, 1), (.085, .043, .022, 1)); c = mix(rim, c, (.24, .235, .225, 1))
        metal = mul(M('SUBTRACT', 1., mul(rust, .8)), .85); rough = rg(rust, 0., 1., .40, .8)
    elif kind == 'rubber': c = mix(rim, mix(noise(12), (.012, .012, .012, 1), (.028, .027, .025, 1)), (.05, .048, .045, 1)); rough = .85
    elif kind == 'wood': c = mix(noise(3, 8, .7, (1, 14, 14)), (.09, .055, .028, 1), (.26, .175, .09, 1)); rough = .85
    elif kind == 'cloth': c = mix(rg(noise(6), .35, .65), (.060, .064, .036, 1), (.13, .12, .075, 1)); c = mix(rim, c, (.17, .16, .11, 1)); rough = .92
    else: c = (.012, .022, .035, 1); rough = .07
    if kind != 'glass':
        c = mix(rg(AO, .25, .85, .75, 0.), c, (.022, .018, .012, 1))
        dirt = mul(M('ADD', mul(mudline, .60), mul(up, .10)), rg(noise(3.4, 10, .68), .40, .64)); dirt = M('MAXIMUM', dirt, mul(rg(AO, .35, .7, 1., 0.), rg(noise(6, 8), .4, .6, 0., .5)))
        c = mix(dirt, c, mix(noise(7), (.095, .070, .042, 1), (.165, .128, .080, 1)))
        mud = mul(rg(q.z, low[0], (low[0] + low[1]) / 2, 1., 0.), rg(noise(2.6, 9, .7), .52, .59)); c = mix(mul(mud, .9), c, (.050, .035, .022, 1))
        for at, r in soot:
            d = q.n('ShaderNodeVectorMath', operation='DISTANCE'); q.K.new(q.pos, d.inputs[0]); d.inputs[1].default_value = at
            c = mix(mul(rg(d.outputs['Value'], r * .25, r, .9, 0.), rg(noise(5, 7), .25, .6, .55, 1.)), c, (.008, .008, .008, 1))
        clean = M('SUBTRACT', 1., M('MAXIMUM', dirt, mud)); metal = mul(metal, clean); team = mul(team, clean); rough = M('ADD', mul(rough, clean), mul(M('SUBTRACT', 1., clean), .92))
        h = M('ADD', M('ADD', M('MULTIPLY', noise(32, 6, .6), .3, False), M('MULTIPLY', mud, .8, False), False), M('MULTIPLY', chip, -.5, False), False)
        bu = q.n('ShaderNodeBump'); bu.inputs['Strength'].default_value = .4; bu.inputs['Distance'].default_value = .008
        q.K.new(h, bu.inputs['Height']); q.K.new(bv.outputs[0], bu.inputs['Normal']); q.K.new(bu.outputs[0], q.p.inputs['Normal'])
    ao2 = q.n('ShaderNodeAmbientOcclusion', samples=8); ao2.inputs['Distance'].default_value = .8
    cb = q.n('ShaderNodeCombineColor'); q.put(metal, cb.inputs[0]); q.put(ao2.outputs['AO'], cb.inputs[1]); q.put(rough, cb.inputs[2])
    CH[q.m.name] = dict(color=c, mask=cb.outputs[0], team=team); q.m['pn'] = q.p.name
    q.n('ShaderNodeEmission', name='EM'); q.N.active = q.n('ShaderNodeTexImage', name='BAKE')
    return q.m

# ---- from pieces to files
def only(objects):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objects]; bpy.context.view_layer.objects.active = objects[0]

def join():
    pieces = [o for o in bpy.context.scene.collection.objects if o.type == 'MESH']
    for o in pieces:
        at = o.data.attributes.new('part', 'INT', 'FACE'); at.data.foreach_set('value', [int(o['part'])] * len(at.data))
    only(pieces); bpy.ops.object.join(); return bpy.context.object

def unwrap(o, margin=.0015):
    only([o]); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(50), island_margin=margin, area_weight=0); bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=margin, rotate=True); bpy.ops.object.mode_set(mode='OBJECT')

def bake(o, out, name, size):
    """Writes <name>_Color, _Normal and _Mask (R metal, G occlusion, B team, A smoothness), as Front/Vehicle reads them."""
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 8
    sc.render.threads_mode = 'FIXED'; sc.render.threads = 8
    images = {}
    for ch in ('color', 'mask', 'team', 'normal'):
        im = images[ch] = bpy.data.images.new(f'{name}_{ch}', size, size, alpha=False); im.colorspace_settings.name = 'sRGB' if ch == 'color' else 'Non-Color'
        for s in o.material_slots:
            m = s.material; T = m.node_tree; em = T.nodes['EM']; T.nodes['BAKE'].image = im; T.nodes.active = T.nodes['BAKE']; ou = next(x for x in T.nodes if x.type == 'OUTPUT_MATERIAL')
            if ch == 'normal': T.links.new(T.nodes[m['pn']].outputs[0], ou.inputs[0]); continue
            v = CH[m.name][ch]; i = em.inputs[0]; [T.links.remove(l) for l in list(i.links)]
            if hasattr(v, 'is_linked'): T.links.new(v, i)
            else: i.default_value = v if isinstance(v, tuple) else (v, v, v, 1)
            T.links.new(em.outputs[0], ou.inputs[0])
        only([o]); bpy.ops.object.bake(type='NORMAL' if ch == 'normal' else 'EMIT', margin=6); print('BAKED', ch, round(time.time() - T0), 's', flush=True)
    px = {}
    for ch, im in images.items(): a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); px[ch] = a.reshape(-1, 4)
    pack = np.stack([px['mask'][:, 0], px['mask'][:, 1], px['team'][:, 0], 1 - px['mask'][:, 2]], 1).astype(np.float32)
    mask = bpy.data.images.new(f'{name}_pack', size, size, alpha=True); mask.colorspace_settings.name = 'Non-Color'; mask.alpha_mode = 'CHANNEL_PACKED'; mask.pixels.foreach_set(pack.ravel())
    for im, tag in ((images['color'], 'Color'), (images['normal'], 'Normal'), (mask, 'Mask')): im.filepath_raw = f'{out}/{name}_{tag}.png'; im.file_format = 'PNG'; im.save()
    return images

def split(o, names):
    parts = []
    for k, name in enumerate(names):
        bm = bmesh.new(); bm.from_mesh(o.data); la = bm.faces.layers.int['part']; bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[la] != k], context='FACES')
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); p = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(p); parts.append(p)
        me.calc_loop_triangles(); print('PART', name, len(me.loop_triangles), 'triangles')
    return parts

def textured(images, tint):
    m = bpy.data.materials.new('Baked'); m.use_nodes = True; T = m.node_tree; p = next(x for x in T.nodes if x.type == 'BSDF_PRINCIPLED')
    def t(ch): x = T.nodes.new('ShaderNodeTexImage'); x.image = images[ch]; return x
    mx = T.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'; T.links.new(t('team').outputs[0], mx.inputs[0]); mx.inputs[7].default_value = (*tint, 1)
    sp = T.nodes.new('ShaderNodeSeparateColor'); T.links.new(t('mask').outputs[0], sp.inputs[0]); T.links.new(sp.outputs[2], p.inputs['Roughness']); T.links.new(sp.outputs[0], p.inputs['Metallic'])
    nm = T.nodes.new('ShaderNodeNormalMap'); T.links.new(t('normal').outputs[0], nm.inputs['Color']); T.links.new(nm.outputs[0], p.inputs['Normal'])
    c = t('color'); T.links.new(c.outputs[0], mx.inputs[6]); T.links.new(mx.outputs[2], p.inputs['Base Color']); T.nodes.active = c; return m

def export(parts, path):
    only(parts); bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        bake_space_transform=True, mesh_smooth_type='OFF', use_tspace=True, bake_anim=False)

def picture(path, eye, target, lens=45, samples=12, size=(1200, 750)):
    """A quick CPU picture on plain ground under a soft sky."""
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.render.threads_mode = 'FIXED'; sc.render.threads = 8
    if not sc.world:
        w = sc.world = bpy.data.worlds.new('sky'); w.use_nodes = True; bg = next(x for x in w.node_tree.nodes if x.type == 'BACKGROUND'); bg.inputs[0].default_value = (.55, .65, .8, 1); bg.inputs[1].default_value = .7
        sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); sun.data.energy = 4; sun.data.angle = .02; sun.data.color = (1, .92, .8); sun.rotation_euler = (math.radians(48), 0, math.radians(125)); sc.collection.objects.link(sun)
        g = Shape(); g.box((0, 0, -.05), (80, 80, .1)); m = bpy.data.materials.new('ground'); m.use_nodes = True; next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (.12, .13, .06, 1); g.done('ground', m)
        c = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(c); sc.camera = c; sc.view_settings.view_transform = 'AgX'
    c = sc.camera; c.location = eye; c.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler(); c.data.lens = lens
    sc.render.resolution_x, sc.render.resolution_y = size; sc.render.filepath = path; bpy.ops.render.render(write_still=True)

def show(title, finish=None, pause=1.6):
    """Builds the model piece by piece in the open Blender window, turning around it."""
    bpy.context.preferences.view.show_splash = False; bpy.context.preferences.use_preferences_save = False   # for this window only
    state = dict(i=0, last=0.)
    def view():
        for w in bpy.context.window_manager.windows:
            for a in w.screen.areas:
                if a.type == 'VIEW_3D': return w, a, a.spaces.active
        return None, None, None
    def tick():
        w, a, sp = view()
        if a is None: return .5
        r = sp.region_3d
        if state['i'] == 0 and not state['last']:
            sp.shading.type = 'SOLID'; sp.shading.color_type = 'MATERIAL'; sp.shading.show_cavity = True; sp.shading.show_shadows = True; sp.overlay.show_relationship_lines = False
            r.view_perspective = 'PERSP'; r.view_location = (0, 1.0, .8); r.view_distance = 11; state['a'] = 35.
        state['a'] += .5; r.view_rotation = Euler((math.radians(62), 0, math.radians(state['a']))).to_quaternion()
        now = time.time()
        if state['i'] < len(STEPS) and now - state['last'] > pause:
            name, f = STEPS[state['i']]; f(); state['i'] += 1; state['last'] = now
            a.header_text_set(f'{title}: {state["i"]}/{len(STEPS)} — {name}')
        if state['i'] == len(STEPS) and now - state['last'] > 12:
            a.header_text_set(None)
            return None
        return .04
    bpy.app.timers.register(tick, first_interval=1.5)
