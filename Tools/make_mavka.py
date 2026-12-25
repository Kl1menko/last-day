"""Mavka, the forest spirit. Modes after `--`:
build                      everything from the base mesh, with movements, into Art/Mavka/Mavka.blend (about a minute)
film <frames prefix> <first> <last>   all movements one after another
sheet <out> <clip> <n> [eye] [target] [lens] [frames a,b,c]   small pictures of a movement
"""
import sys, os, time; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import blender_kit as kit
from mavka_motion import *
ART = os.path.join(HERE, '..', 'Art', 'Mavka'); FILE = os.path.join(ART, 'Mavka.blend')

def build():
    t = time.time(); kit.scene(); body, eyes, lid = build_body(); objs, skin, extra, G = build_dress(body, None, build_hair); objs += hair_meshes(G['hair'], skin); objs.append(wreath(skin, crown_surface(G['hair']))); hide(body, G); add_faces(body, lid); print('MODEL', round(time.time() - t), 's', flush=True)
    rig = armature(extra); objs += [body, eyes]
    for o in objs:
        o.parent = rig; m = o.modifiers.new('rig', 'ARMATURE'); m.object = rig; m.use_deform_preserve_volume = o is body
        if len(o.modifiers) > 1: o.modifiers.move(len(o.modifiers) - 1, 0)
    for n in LENGTH: record(rig, body.data.shape_keys, n, extra); print('CLIP', n, round(time.time() - t), 's', flush=True)
    play(rig, body.data.shape_keys, 'Idle'); studio(); shot(); bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(FILE), compress=True)
    tri = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs}; print('TRIANGLES', sum(tri.values()), tri, 'BONES', len(rig.data.bones))

def shot(): c = bpy.context.scene.camera; c.location = (-1.3, 4.3, 1.25); c.rotation_euler = (Vector((0, 0, .88)) - c.location).to_track_quat('-Z', 'Y').to_euler(); c.data.lens = 80

def film(out, first, last):
    """Frames of the whole show, first to last; several copies may each draw a part."""
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(FILE)); rig = bpy.data.objects['Mavka_Rig']; key = bpy.data.objects['Mavka_Body'].data.shape_keys; k = 0; sc = bpy.context.scene
    for name, times, a0, a1, d, z, lens in SHOW:
        play(rig, key, name); n = LENGTH[name] * times
        for i in range(n):
            if int(first) <= k < int(last): t = i / n; a = math.radians(a0 + (a1 - a0) * t); sc.frame_set(1 + i % LENGTH[name]); shoot(f'{out}{k:04d}.png', (math.sin(a) * d, math.cos(a) * d, z), (0, 0, z * .74), lens, (480, 640), 6, 4)
            k += 1
# clip, times, camera from and to (degrees from the front), distance, height, lens
SHOW = (('Idle', 1, -28, 22, 3.0, 1.62, 62), ('Walk', 3, -75, -35, 4.4, 1.2, 64), ('Run', 4, -95, -60, 4.6, 1.15, 62), ('Spell', 1, -18, 12, 4.4, 1.42, 56), ('Dance', 1, -15, 8, 4.4, 1.32, 60))

def sheet(out, name, n, eye='-3.2,3.2,1.2', to='0,0,.9', lens=62, frames=None):
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(FILE)); rig = bpy.data.objects['Mavka_Rig']; play(rig, bpy.data.objects['Mavka_Body'].data.shape_keys, name); f = lambda s: tuple(map(float, s.split(','))); fr = list(map(int, frames.split(','))) if frames else [1 + round(i * LENGTH[name] / int(n)) for i in range(int(n))]
    for i, k in enumerate(fr): bpy.context.scene.frame_set(k); shoot(f'{out}_{i:02d}.png', f(eye), f(to), float(lens), (420, 600), 8, 4)

if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:]; dict(build=build, sheet=sheet, film=film)[a[0]](*a[1:])
