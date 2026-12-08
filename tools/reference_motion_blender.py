"""Reference motion clips (Mixamo FBX, CMU / other BVH) as a yardstick for our own keyed moves (2026-12-08).

The clips are references only: we never ship or retarget them. We measure them the same way as our moves
(tools/motion_quality.py: timing, anticipation, follow-through, arcs, holds) and look at them beside PlayerRig, then key our
own move in Blender with tools/attack_keys_blender.py. Workflow and the checklist: docs/ANIMATION.md.

Clips live in ArtSource/Reference/Motion/ (git-ignored: library licences allow use, not redistribution in a public repo).

Headless (prints text, saves nothing):
    blender --background --python tools/reference_motion_blender.py -- metrics <clip> [--start s] [--end s] [--turn deg]
    blender --background --python tools/reference_motion_blender.py -- compare <move> <clip> [--start s] [--end s] [--turn deg] [--cs]

<clip> is a path or a file name in ArtSource/Reference/Motion/. --start / --end trim the clip (seconds) to the one action you
compare against. The clip's forward is its rest pose's; --turn adds degrees if its
"direction" reads sideways (a clip recorded facing elsewhere). compare measures <move> like `attack_keys_blender.py quality` (the keyed action in player.blend if there is
one, else the C#; --cs: always the C#).

In the GUI (Blender MCP or the Python console), beside PlayerRig, never saved into player.blend:
    import sys; sys.path.insert(0, r"<repo>\\tools"); import reference_motion_blender as R
    R.show("jab.fbx", start=0.4)      # the clip at our fighter's height, 1.2 m to its side, starting at frame 0
    R.clear()                          # removes it (also removed automatically before every save)
"""
import math
import os
import sys

import bpy
from mathutils import Vector

try:
    HERE = os.path.dirname(os.path.abspath(__file__))
except NameError:
    HERE = os.path.join(os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", "..")), "tools")
REPO = os.path.abspath(os.path.join(HERE, ".."))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
CLIPS = os.path.join(REPO, "ArtSource", "Reference", "Motion")
FPS = 100
COLLECTION = "Reference (not saved)"

# normalised bone names (prefix before ':' dropped, lower case, no _ . - or spaces) -> our track names
NAMES = {
    "Hips": ("hips", "pelvis", "hip"),
    "Head": ("head",),
    "HandL": ("lefthand", "handl", "lhand"),
    "HandR": ("righthand", "handr", "rhand"),
    "ElbowL": ("leftforearm", "forearml", "lowerarml", "leftlowerarm", "lforearm", "leftelbow"),
    "ElbowR": ("rightforearm", "forearmr", "lowerarmr", "rightlowerarm", "rforearm", "rightelbow"),
    "FootL": ("leftfoot", "footl", "lfoot", "leftankle"),
    "FootR": ("rightfoot", "footr", "rfoot", "rightankle"),
}
SIDE_NAMES = {  # only to find which way the body faces
    "UpLegL": ("leftupleg", "leftupperleg", "upperlegl", "thighl", "lthigh", "leftthigh", "lefthip"),
    "UpLegR": ("rightupleg", "rightupperleg", "upperlegr", "thighr", "rthigh", "rightthigh", "righthip"),
    "ArmL": ("leftarm", "leftupperarm", "upperarml", "lupperarm", "leftshoulder"),
    "ArmR": ("rightarm", "rightupperarm", "upperarmr", "rupperarm", "rightshoulder"),
    "ToeL": ("lefttoebase", "lefttoe", "toel", "ltoe", "balll", "lefttoes"),
    "ToeR": ("righttoebase", "righttoe", "toer", "rtoe", "ballr", "righttoes"),
}


def _norm(name):
    return name.split(":")[-1].lower().replace("_", "").replace(".", "").replace("-", "").replace(" ", "")


def find_bones(arm, table):
    by = {_norm(b.name): b.name for b in arm.pose.bones}
    out = {}
    for key, options in table.items():
        for o in options:
            if o in by:
                out[key] = by[o]
                break
    return out


def clip_path(clip):
    if os.path.isfile(clip):
        return os.path.abspath(clip)
    p = os.path.join(CLIPS, clip)
    if os.path.isfile(p):
        return p
    sys.exit("no clip %r (put it in %s)" % (clip, CLIPS))


def import_clip(path, collection=None):
    """Imports an FBX / BVH at 100 fps; returns (armature, new objects, first frame, last frame)."""
    scene = bpy.context.scene
    scene.render.fps, scene.render.fps_base = FPS, 1.0
    before = set(bpy.data.objects)
    ext = os.path.splitext(path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path, use_anim=True)
    elif ext == ".bvh":
        bpy.ops.import_anim.bvh(filepath=path, use_fps_scale=True, update_scene_fps=False, update_scene_duration=False)
    else:
        sys.exit("reference clips must be .fbx or .bvh: " + path)
    new = [o for o in bpy.data.objects if o not in before]
    arms = [o for o in new if o.type == "ARMATURE"]
    if not arms:
        sys.exit("no armature in " + path)
    arm = max(arms, key=lambda o: len(o.pose.bones))
    if collection is not None:
        for o in new:
            for c in list(o.users_collection):
                c.objects.unlink(o)
            collection.objects.link(o)
    act = arm.animation_data.action if arm.animation_data else None
    if act is None:
        sys.exit("no animation on the armature in " + path)
    f0, f1 = act.frame_range
    return arm, new, int(math.floor(f0)), int(math.ceil(f1))


def _to_game(v, mirror):
    """Blender world (Z up, a body facing -Y) -> game space (Y up, +Z the body's forward, +X its right)."""
    return Vector(((v.x if mirror else -v.x), v.z, -v.y))


def our_height():
    import attack_keys_blender as K
    j = K.read_joints()
    return j[K.B["Head"]].y - min(j[K.B["LeftFoot"]].y, j[K.B["RightFoot"]].y)


def sample_clip(arm, f0, f1, name, start=None, end=None, turn=None):
    """The clip as a motion_quality.Clip in game space at our fighter's height, facing +Z."""
    import motion_quality as mq
    bones = find_bones(arm, NAMES)
    side = find_bones(arm, SIDE_NAMES)
    missing = [k for k in ("Hips", "Head", "HandL", "HandR") if k not in bones]
    if missing:
        sys.exit("can't find %s among the clip's bones: %s" % (", ".join(missing), ", ".join(b.name for b in arm.pose.bones)[:600]))
    scene = bpy.context.scene
    a = f0 + int(round((start or 0) * FPS))
    b = min(f1, f0 + int(round(end * FPS))) if end else f1
    scene.frame_set(a)

    def world(bone):
        return arm.matrix_world @ arm.pose.bones[bone].head

    def rest(bone):
        return arm.matrix_world @ arm.data.bones[bone].head_local

    # which way the body faces, from the rest pose (a fighting stance turns the body, the rest pose doesn't):
    # right = (right side - left side), forward = right x up; the toes say whether the axes are mirrored
    mirror = False
    pairs = [(side[l], side[r]) for l, r in (("UpLegL", "UpLegR"), ("ArmL", "ArmR")) if l in side and r in side]
    if not pairs:
        pairs = [(bones["HandL"], bones["HandR"])]
    right = sum((_to_game(rest(r), mirror) - _to_game(rest(l), mirror) for l, r in pairs), Vector())
    right.y = 0
    fwd = right.cross(Vector((0, 1, 0)))
    if "ToeL" in side and "FootL" in bones:
        toe = _to_game(rest(side["ToeL"]), mirror) - _to_game(rest(bones["FootL"]), mirror)
        toe.y = 0
        if toe.length > 1e-4 and toe.dot(fwd) < 0:
            mirror = True
            right.x = -right.x
            fwd = right.cross(Vector((0, 1, 0)))
    yaw = math.atan2(fwd.x, fwd.z) + math.radians(turn or 0)   # turn so forward is +Z (--turn: degrees more)
    c, s = math.cos(-yaw), math.sin(-yaw)

    def game(p):
        v = _to_game(p, mirror)
        return Vector((c * v.x + s * v.z, v.y, -s * v.x + c * v.z))

    feet = [bones[k] for k in ("FootL", "FootR") if k in bones]
    height = game(rest(bones["Head"])).y - (min(game(rest(f)).y for f in feet) if feet else game(rest(bones["Hips"])).y - 0.9)
    k = our_height() / max(height, 1e-6)
    tracks = {t: [] for t in bones}
    for f in range(a, b + 1):
        scene.frame_set(f)
        for t, bone in bones.items():
            tracks[t].append(tuple(game(world(bone)) * k))
    return mq.Clip(name, tracks, FPS)


# ------------------------------------------------------------------ headless commands
def metrics(clip, start, end, turn=None):
    import motion_quality as mq
    bpy.ops.wm.read_factory_settings(use_empty=True)
    path = clip_path(clip)
    arm, _, f0, f1 = import_clip(path)
    a = mq.analyse(sample_clip(arm, f0, f1, os.path.basename(path), start, end, turn))
    print(mq.report(a))
    return a


def compare(move, clip, start, end, from_cs, turn=None):
    import attack_keys_blender as K
    import motion_quality as mq
    bpy.ops.wm.open_mainfile(filepath=K.BLEND)
    scene = bpy.context.scene
    scene.render.fps, scene.render.fps_base = K.FPS, 1.0
    arm = K.get_rig()
    K.ensure_controls(arm)
    ours = mq.analyse(K.sample_move(arm, move, from_cs))
    path = clip_path(clip)
    ref_arm, _, f0, f1 = import_clip(path)
    ref = mq.analyse(sample_clip(ref_arm, f0, f1, os.path.basename(path), start, end, turn))
    print(mq.report(ours))
    print(mq.report(ref))
    print(mq.compare(ours, ref))


# ------------------------------------------------------------------ GUI: beside PlayerRig, never saved
def _fcurves(act):
    """Every F-curve of an action (Blender 4.4+ layered actions, or the legacy list)."""
    out = []
    for layer in getattr(act, "layers", []):
        for strip in layer.strips:
            for bag in getattr(strip, "channelbags", []):
                out += list(bag.fcurves)
    return out or list(getattr(act, "fcurves", []))


def clear(*_):
    col = bpy.data.collections.get(COLLECTION)
    if col is None:
        return
    acts, datas = set(), []
    for o in list(col.objects):
        if o.animation_data and o.animation_data.action:
            acts.add(o.animation_data.action.name)
        if o.data is not None:
            datas.append((o.type, o.data.name))
        bpy.data.objects.remove(o, do_unlink=True)
    for kind, name in datas:
        coll = {"ARMATURE": bpy.data.armatures, "MESH": bpy.data.meshes}.get(kind)
        if coll is not None and name in coll and coll[name].users == 0:
            coll.remove(coll[name])
    for name in acts:
        a = bpy.data.actions.get(name)
        if a is not None and a.users == 0:
            bpy.data.actions.remove(a)
    bpy.data.collections.remove(col)


def _install_save_guard():
    h = bpy.app.handlers.save_pre
    for f in [f for f in h if getattr(f, "__name__", "") == "_reference_save_guard"]:
        h.remove(f)

    def _reference_save_guard(*_):
        clear()
    h.append(_reference_save_guard)


def show(clip, start=None, side=1.2):
    """Imports the clip beside PlayerRig at its height, facing the same way, its `start` second moved to frame 0."""
    clear()
    col = bpy.data.collections.new(COLLECTION)
    bpy.context.scene.collection.children.link(col)
    arm, new, f0, f1 = import_clip(clip_path(clip), col)
    scene = bpy.context.scene
    player = bpy.data.objects.get("PlayerRig")
    bones = find_bones(arm, NAMES)
    scene.frame_set(f0)
    feet = [arm.matrix_world @ arm.pose.bones[bones[k]].head for k in ("FootL", "FootR") if k in bones]
    head = arm.matrix_world @ arm.pose.bones[bones["Head"]].head
    ref_h = head.z - min(f.z for f in feet) if feet else 1.0
    if player is not None:
        pb = player.pose.bones
        p_head = player.matrix_world @ pb["Head"].head
        p_feet = [player.matrix_world @ pb[n].head for n in ("LeftFoot", "RightFoot")]
        k = (p_head.z - min(f.z for f in p_feet)) / max(ref_h, 1e-6)
        arm.scale = arm.scale * k
        arm.location = player.matrix_world.translation + Vector((side, 0, 0))
    shift = -(f0 + (start or 0) * FPS)
    for o in new:
        if o.animation_data and o.animation_data.action:
            for fc in _fcurves(o.animation_data.action):
                for kp in fc.keyframe_points:
                    kp.co.x += shift
                    kp.handle_left.x += shift
                    kp.handle_right.x += shift
    _install_save_guard()
    scene.frame_set(0)
    print("REF shown:", clip, "in", COLLECTION, "(removed before every save)")
    return arm


def main():
    if "--" not in sys.argv:
        return
    args = sys.argv[sys.argv.index("--") + 1:]

    def opt(name):
        if name in args:
            i = args.index(name)
            v = float(args[i + 1])
            del args[i:i + 2]
            return v
        return None
    start, end, turn = opt("--start"), opt("--end"), opt("--turn")
    from_cs = "--cs" in args
    if from_cs:
        args.remove("--cs")
    if len(args) >= 2 and args[0] == "metrics":
        metrics(args[1], start, end, turn)
    elif len(args) >= 3 and args[0] == "compare":
        compare(args[1], args[2], start, end, from_cs, turn)
    else:
        sys.exit("metrics <clip> [--start s] [--end s] [--turn deg] | compare <move> <clip> [--start s] [--end s] [--turn deg] [--cs]")


if __name__ == "__main__":
    main()
