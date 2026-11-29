"""Weapon models for the game, built in Blender (overhaul T5, 2026-11-29: the Bokken, the one test piece of gear).

    blender --background --python tools/weapon_blender.py -- build      (re)make ArtSource/Weapons/weapons.blend
    blender --background --python tools/weapon_blender.py -- export     weapons.blend -> Assets/_Project/Resources/Weapons/<Name>.bytes

In the live Blender (blender MCP), without touching the open file:
    ns = {}; exec(open(r"<repo>/tools/weapon_blender.py", encoding="utf-8").read(), ns); ns["live"]()
builds the weapons into a scene of their own ("Weapons"), writes weapons.blend from it, exports the .bytes and leaves the scene
there to look at (ns["cleanup"]() removes it again).

Mesh space = SwordVisual's blade frame, in metres for the default hero (the game scales it by the forearm): x = the flat's
normal (the palm's side), y = along the edges (the forearm's line; +y is the cutting edge), z = along the blade (the fist holds
at z = 0, the blade runs from z = 0.11 to the tip at 1.06, the same as the placeholder blade, so the glow shell and the slash
trail fit). The numbers go to the game as they are (Blender's right-handed faces come out front-facing in Unity's left-handed
space with the same numbers), so seen in Blender the weapon is the game's mirror image.

File (little endian): 'LMW1', int vertices, int submeshes; per vertex 6 floats (position, normal); per submesh 3 floats (colour,
linear), int index count, int indices. One material slot per submesh (its viewport / base colour is the colour).
"""
import math
import os
import struct
import sys

import bpy
import bmesh
from mathutils import Vector

try:
    HERE = os.path.dirname(os.path.abspath(__file__))
    REPO = os.path.abspath(os.path.join(HERE, ".."))
    if not os.path.isfile(os.path.join(REPO, "CLAUDE.md")):
        raise NameError
except NameError:
    REPO = r"D:\Big Projects\LightFreecs Game"
BLEND = os.path.join(REPO, "ArtSource", "Weapons", "weapons.blend")
OUT = os.path.join(REPO, "Assets", "_Project", "Resources", "Weapons")
SCENE = "Weapons"

# ---------------------------------------------------------------- the Bokken (a wooden practice sword)
WOOD = (0.62, 0.40, 0.20)      # light oak, linear (the toon shader lifts it)
TSUBA = (0.05, 0.045, 0.04)    # the black guard disc and its stopper
BLADE_START, BLADE_END = 0.11, 1.06
GRIP_START = -0.135
SORI = 0.022                   # the curve: the tip sits this far towards the back (-y), the edge (+y) is the convex side
SIDES = 16


def bow(z):
    """The blade's centre line: straight in the grip, curving back towards -y along the blade (deepest at the tip)."""
    if z <= BLADE_START:
        return 0.0
    t = (z - BLADE_START) / (BLADE_END - BLADE_START)
    return -SORI * t * t


def section(z):
    """(half thickness along x, half width along y, edge pinch) of the cross-section at z."""
    if z < BLADE_START - 0.02:          # the grip (tsuka): a fat oval, a little wider at the butt
        g = (z - GRIP_START) / (BLADE_START - 0.02 - GRIP_START)
        return 0.0155 + 0.001 * (1 - g), 0.0185 + 0.0015 * (1 - g), 0.0
    t = max(0.0, (z - BLADE_START) / (BLADE_END - BLADE_START))
    hx = 0.0135 - 0.0055 * t           # thickness tapers from the guard to the tip
    hy = 0.0175 - 0.0030 * t           # width tapers a little
    return hx, hy, 0.55                # the edge side is a wedge


def ring(bm, z, scale=1.0, tipcut=0.0):
    """One cross-section loop at z: an oval whose +y (edge) half is pinched into a wedge. tipcut pulls the edge side up towards the
    spine (the kissaki's slant)."""
    hx, hy, pinch = section(z)
    c = bow(z)
    vs = []
    for i in range(SIDES):
        a = 2 * math.pi * i / SIDES
        ca, sa = math.cos(a), math.sin(a)
        y = hy * ca
        x = hx * sa * (1 - pinch * max(ca, 0.0) ** 1.5)
        if ca > 0:
            y *= 1 - tipcut
        vs.append(bm.verts.new((x * scale, c + y * scale - hy * tipcut * 0.35, z)))
    return vs


def bridge(bm, a, b):
    n = len(a)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[i], a[j], b[j], b[i]))


def cap(bm, loop, z_tip, flip, y=None):
    c = bm.verts.new((0.0, bow(z_tip) if y is None else y, z_tip))
    n = len(loop)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((loop[j], loop[i], c) if flip else (loop[i], loop[j], c))


def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1.0)
    m.use_nodes = True
    bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.6
    return m


def new_object(name, bm, materials, scene):
    me = bpy.data.meshes.get(name)
    if me is None:
        me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.materials.clear()
    for m in materials:
        me.materials.append(m)
    ob = bpy.data.objects.get(name)
    if ob is None:
        ob = bpy.data.objects.new(name, me)
    ob.data = me
    if ob.name not in scene.collection.objects:
        scene.collection.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = True
    return ob


def build_bokken(scene):
    bm = bmesh.new()
    # the grip, from the rounded butt up to the guard
    zs = [GRIP_START + (BLADE_START - 0.02 - GRIP_START) * k / 6 for k in range(7)]
    loops = [ring(bm, z) for z in zs]
    # the blade: a ring every ~5 cm, closer at the guard and in the tip
    blade_z = [BLADE_START - 0.02, BLADE_START, BLADE_START + 0.02]
    z = BLADE_START + 0.06
    while z < BLADE_END - 0.09:
        blade_z.append(z)
        z += 0.055
    blade_z += [BLADE_END - 0.07, BLADE_END - 0.045, BLADE_END - 0.025, BLADE_END - 0.01]
    for zz in blade_z:
        cut = 0.0
        if zz > BLADE_END - 0.06:
            cut = min(0.85, (zz - (BLADE_END - 0.06)) / 0.06 * 1.1)
        loops.append(ring(bm, zz, 1.0, cut))
    for a, b in zip(loops, loops[1:]):
        bridge(bm, a, b)
    # the butt: a slightly domed cap; the tip: closed on the spine side (the slanted kissaki)
    cap(bm, loops[0], GRIP_START - 0.008, flip=True)
    cap(bm, loops[-1], BLADE_END, flip=False, y=bow(BLADE_END) - section(BLADE_END)[1] * 0.45)
    wood = new_object("Bokken", bm, [mat("Bokken.wood", WOOD)], scene)

    # the guard: a black oval disc (tsuba) on the grip, with a stopper ring above it
    bm = bmesh.new()

    def disc(z0, z1, rx, ry):
        n = 24
        lo = [bm.verts.new((rx * math.sin(2 * math.pi * i / n), ry * math.cos(2 * math.pi * i / n), z0)) for i in range(n)]
        hi = [bm.verts.new((v.co.x, v.co.y, z1)) for v in lo]
        bridge(bm, lo, hi)
        bm.faces.new(list(reversed(lo)))
        bm.faces.new(hi)

    disc(BLADE_START - 0.026, BLADE_START - 0.014, 0.036, 0.043)
    disc(BLADE_START - 0.014, BLADE_START - 0.002, 0.020, 0.025)
    guard = new_object("Bokken.guard", bm, [mat("Bokken.tsuba", TSUBA)], scene)
    guard.parent = wood
    wood["weapon"] = "Bokken"
    return wood


def scene_for_build():
    sc = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    return sc


def build():
    sc = scene_for_build()
    ob = build_bokken(sc)
    me = ob.data
    print("WEAPON built %s: %d vertices, %d faces (+ guard %d faces), z %.3f .. %.3f" % (
        ob.name, len(me.vertices), len(me.polygons), len(bpy.data.objects["Bokken.guard"].data.polygons),
        min(v.co.z for v in me.vertices), max(v.co.z for v in me.vertices)))
    return ob


def export_object(ob):
    """One weapon (the object and its children: a submesh per material) -> Resources/Weapons/<weapon>.bytes."""
    parts = [ob] + [c for c in ob.children if c.type == "MESH"]
    verts, subs = [], []   # verts: (pos, normal); subs: [(colour, [indices])]
    for part in parts:
        me = part.data
        me.calc_loop_triangles()
        mw = ob.matrix_world.inverted() @ part.matrix_world
        rot = mw.to_3x3()
        # smooth normals across the curved surface, hard where faces turn sharply (the guard's rim and caps)
        fn = [rot @ p.normal for p in me.polygons]
        by_material = {}
        for t in me.loop_triangles:
            by_material.setdefault(t.material_index, []).append(t)
        for mi, tris in sorted(by_material.items()):
            m = me.materials[mi] if mi < len(me.materials) else None
            col = tuple(m.diffuse_color[:3]) if m is not None else (0.8, 0.8, 0.8)
            index_of, idx = {}, []
            for t in tris:
                for vi in t.vertices:
                    # the vertex normal from its faces that lie within 40 degrees of this triangle's face
                    f = fn[t.polygon_index]
                    n = Vector()
                    for pi in vert_faces(me)[vi]:
                        if fn[pi].dot(f) > math.cos(math.radians(40)):
                            n += fn[pi] * me.polygons[pi].area
                    n = n.normalized() if n.length > 1e-9 else f
                    nkey = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3))
                    if nkey not in index_of:
                        index_of[nkey] = len(verts)
                        verts.append((tuple(mw @ me.vertices[vi].co), tuple(n)))
                    idx.append(index_of[nkey])
            subs.append((col, idx))
        _VF.clear()
    blob = bytearray(b"LMW1")
    blob += struct.pack("<ii", len(verts), len(subs))
    for p, n in verts:
        blob += struct.pack("<6f", *p, *n)
    for col, idx in subs:
        blob += struct.pack("<3f", *col)
        blob += struct.pack("<i", len(idx))
        blob += struct.pack("<%di" % len(idx), *idx)
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, ob["weapon"] + ".bytes")
    with open(path, "wb") as f:
        f.write(blob)
    print("WEAPON exported %s: %d bytes, %d vertices, %d submeshes, %d triangles" % (
        path, len(blob), len(verts), len(subs), sum(len(i) for _, i in subs) // 3))


_VF = {}


def vert_faces(me):
    key = me.name
    if key not in _VF:
        vf = [[] for _ in me.vertices]
        for p in me.polygons:
            for vi in p.vertices:
                vf[vi].append(p.index)
        _VF[key] = vf
    return _VF[key]


def export():
    for ob in bpy.data.objects:
        if "weapon" in ob.keys() and ob.parent is None:
            export_object(ob)


def save_scene_as_blend():
    """Writes the Weapons scene (and everything it uses) to weapons.blend without changing the open file."""
    sc = bpy.data.scenes[SCENE]
    os.makedirs(os.path.dirname(BLEND), exist_ok=True)
    bpy.data.libraries.write(BLEND, {sc}, fake_user=True, compress=True)
    print("WEAPON saved ->", BLEND)


def live():
    """In the live Blender: build into the Weapons scene, save weapons.blend from it, export the .bytes."""
    was_dirty = bpy.data.is_dirty
    build()
    save_scene_as_blend()
    export()
    print("WEAPON open file was dirty before:", was_dirty)


def cleanup():
    """Removes the Weapons scene and its data from the live file again (weapons.blend keeps them)."""
    sc = bpy.data.scenes.get(SCENE)
    for name in ("Bokken.guard", "Bokken"):
        ob = bpy.data.objects.get(name)
        if ob is not None:
            me = ob.data
            bpy.data.objects.remove(ob)
            if me is not None and me.users == 0:
                bpy.data.meshes.remove(me)
    for name in ("Bokken.wood", "Bokken.tsuba"):
        m = bpy.data.materials.get(name)
        if m is not None and m.users == 0:
            bpy.data.materials.remove(m)
    if sc is not None and len(bpy.data.scenes) > 1:
        bpy.data.scenes.remove(sc)


def main():
    if "--" not in sys.argv:
        return
    args = sys.argv[sys.argv.index("--") + 1:]
    if not args or args[0] not in ("build", "export"):
        sys.exit("build | export")
    if args[0] == "build":
        bpy.ops.wm.read_factory_settings(use_empty=True)
        build()
        os.makedirs(os.path.dirname(BLEND), exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=BLEND)
        print("WEAPON saved ->", BLEND)
    else:
        bpy.ops.wm.open_mainfile(filepath=BLEND)
        export()


main()
