"""Battle-item props for the game, built in Blender (overhaul T6, 2026-11-29: the Stamina Draught's flask, the one test item).

    blender --background --python tools/prop_blender.py -- build      (re)make ArtSource/Props/props.blend
    blender --background --python tools/prop_blender.py -- export     props.blend -> Assets/_Project/Resources/Props/<Name>.bytes

In the live Blender (blender MCP), without touching the open file:
    ns = {}; exec(open(r"<repo>/tools/prop_blender.py", encoding="utf-8").read(), ns); ns["live"]()
builds the props into a scene of their own ("Props"), writes props.blend from it, exports the .bytes and leaves the scene there to
look at (ns["cleanup"]() removes it again).

Mesh space = PropVisual's frame in the LEFT fist, metres for the default hero (the game scales it by the forearm): the fist's centre
at the origin, z = out of the thumb side tipped 0.35 along the forearm (the flask's neck: the drink tips it to the mouth), y = along
the forearm, x = y cross z. The flask is round, so only z matters. Same file format as tools/weapon_blender.py ('LMW1'), written by
its exporter.
"""
import math
import os
import sys

import bpy
import bmesh

try:
    HERE = os.path.dirname(os.path.abspath(__file__))
    REPO = os.path.abspath(os.path.join(HERE, ".."))
    if not os.path.isfile(os.path.join(REPO, "CLAUDE.md")):
        raise NameError
except NameError:
    REPO = r"D:\Big Projects\LightFreecs Game"
BLEND = os.path.join(REPO, "ArtSource", "Props", "props.blend")
OUT = os.path.join(REPO, "Assets", "_Project", "Resources", "Props")
SCENE = "Props"
SIDES = 16

# ---------------------------------------------------------------- the Stamina Draught (a stoppered glass vial of green tonic)
TONIC = (0.10, 0.75, 0.38)     # the green liquid seen through the glass (linear; the toon shader lifts it)
GLASS = (0.70, 0.88, 0.84)     # the clear neck and lip
LABEL = (0.86, 0.78, 0.55)     # a paper band round the belly
CORK = (0.42, 0.26, 0.12)

# the lathe profile, bottom to top: (z, radius, material index). The fist holds the belly (z -0.05 .. 0.02), the neck comes out of
# the thumb side.
PROFILE = [
    (-0.074, 0.000, 0), (-0.072, 0.011, 0), (-0.066, 0.019, 0), (-0.056, 0.025, 0), (-0.044, 0.027, 0),
    (-0.030, 0.027, 0), (-0.030, 0.0285, 2), (-0.004, 0.0285, 2), (-0.004, 0.027, 0), (0.016, 0.027, 0),
    (0.028, 0.024, 0), (0.038, 0.018, 1), (0.047, 0.012, 1), (0.053, 0.0095, 1), (0.088, 0.0095, 1),
    (0.090, 0.0125, 1), (0.098, 0.0125, 1), (0.098, 0.0102, 3), (0.112, 0.0108, 3), (0.122, 0.0112, 3), (0.124, 0.000, 3),
]
MATERIALS = [("Draught.tonic", TONIC), ("Draught.glass", GLASS), ("Draught.label", LABEL), ("Draught.cork", CORK)]


def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1.0)
    m.use_nodes = True
    bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.35
    return m


def lathe(bm, profile):
    """Revolve the profile about z: a ring per point (a single pole where the radius is 0), quads between, each band in the
    material of its upper point."""
    rings = []
    for z, r, _ in profile:
        if r <= 0.0:
            rings.append([bm.verts.new((0.0, 0.0, z))])
        else:
            rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / SIDES), r * math.sin(2 * math.pi * i / SIDES), z))
                          for i in range(SIDES)])
    for k in range(len(rings) - 1):
        a, b, mi = rings[k], rings[k + 1], profile[k + 1][2]
        if len(a) == 1 and len(b) == 1:
            continue
        for i in range(SIDES):
            j = (i + 1) % SIDES
            if len(a) == 1:
                f = bm.faces.new((a[0], b[i], b[j]))
            elif len(b) == 1:
                f = bm.faces.new((a[i], b[0], a[j]))
            else:
                f = bm.faces.new((a[i], b[i], b[j], a[j]))
            f.material_index = mi


def build_draught(scene):
    bm = bmesh.new()
    lathe(bm, PROFILE)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.get("StaminaDraught") or bpy.data.meshes.new("StaminaDraught")
    me.materials.clear()                 # before to_mesh: clearing the slots afterwards would reset the faces' material indices
    for name, rgb in MATERIALS:
        me.materials.append(mat(name, rgb))
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.get("StaminaDraught") or bpy.data.objects.new("StaminaDraught", me)
    ob.data = me
    if ob.name not in scene.collection.objects:
        scene.collection.objects.link(ob)
    ob["prop"] = "StaminaDraught"
    return ob


def build():
    sc = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    ob = build_draught(sc)
    me = ob.data
    print("PROP built %s: %d vertices, %d faces, z %.3f .. %.3f, widest %.3f" % (
        ob.name, len(me.vertices), len(me.polygons), min(v.co.z for v in me.vertices), max(v.co.z for v in me.vertices),
        2 * max(math.hypot(v.co.x, v.co.y) for v in me.vertices)))
    return ob


def _weapon_tool():
    ns = {"__name__": "prop_export"}
    argv = sys.argv
    sys.argv = [a for a in argv if a != "--"][:1]   # weapon_blender.py runs its own main() on load: give it no command
    try:
        exec(open(os.path.join(REPO, "tools", "weapon_blender.py"), encoding="utf-8").read(), ns)
    finally:
        sys.argv = argv
    return ns


def export():
    """Every prop object -> Resources/Props/<prop>.bytes through weapon_blender.py's exporter (same 'LMW1' format)."""
    w = _weapon_tool()
    w["OUT"] = OUT
    for ob in bpy.data.objects:
        if "prop" in ob.keys() and ob.parent is None:
            ob["weapon"] = ob["prop"]      # the exporter names the file from this key
            w["export_object"](ob)
            del ob["weapon"]


def save_scene_as_blend():
    sc = bpy.data.scenes[SCENE]
    os.makedirs(os.path.dirname(BLEND), exist_ok=True)
    bpy.data.libraries.write(BLEND, {sc}, fake_user=True, compress=True)
    print("PROP saved ->", BLEND)


def live():
    was_dirty = bpy.data.is_dirty
    build()
    save_scene_as_blend()
    export()
    print("PROP open file was dirty before:", was_dirty)


def cleanup():
    sc = bpy.data.scenes.get(SCENE)
    ob = bpy.data.objects.get("StaminaDraught")
    if ob is not None:
        me = ob.data
        bpy.data.objects.remove(ob)
        if me is not None and me.users == 0:
            bpy.data.meshes.remove(me)
    for name, _ in MATERIALS:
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
        print("PROP saved ->", BLEND)
    else:
        bpy.ops.wm.open_mainfile(filepath=BLEND)
        export()


if __name__ == "__main__":
    main()
