"""Outfits for the fighter, modelled in Blender on the base body (overhaul T7, 2026-11-29).

The first outfit (owner's reference: a navy turtleneck, baggy white kung fu pants tied with a black cloth sash, black kung fu
shoes) is three pieces, each its own mesh and material slots, built from the base body's own surface so they sit on it and
skin like it:

  Turtleneck     the body's torso and arms copied, lifted off the skin, smoothed, with a rolled turtleneck collar on the neck.
  Kung Fu Pants  a cloth surface around the legs and hips (a wide balloon from thigh to calf, gathered into an elastic cuff
                 at the ankle), voxel-remeshed into one clean piece, with fabric folds (pleats under the sash, the crumple
                 above the cuffs, long drape folds down the thighs), plus the black sash: a band, a knot, two hanging tails.
  Kung Fu Shoes  black cloth slip-ons copied from the feet, an open top over the instep, a dark sole.

The cloth effect: spring "cloth bones" (simulated in the game by Characters/ClothSway.cs) swing the sash tails and let the loose
fabric of the shins and thighs lag behind and swing with the legs; the folds are real geometry, so the toon shading and the
fighter's inner lines draw them.

In the live Blender (blender MCP), with ArtSource/Player/player.blend open, without touching that file:
    ns = {}; exec(open(r"<repo>/tools/outfit_blender.py", encoding="utf-8").read(), ns); ns["live"]()
builds everything in a scene of its own ("Outfits": copies of PlayerRig and PlayerBody at rest + the pieces), writes
ArtSource/Outfits/outfits.blend from it and exports Assets/_Project/Resources/Outfits/KungFu.bytes. ns["pose"]("kick") etc.
poses the copy rig to look at the deformation; ns["cleanup"]() removes the scene again.
Headless:  blender --background ArtSource/Player/player.blend --python tools/outfit_blender.py -- build

Coordinates are the game's (metres, Y up, +Z forward, +X = the fighter's right), the objects carry the same display turn as
PlayerBody. Weights use the game's 42 bones plus the cloth bones (vertex groups named like them).

File (little endian) 'LOF1', int version (1); int cloth bones, each: string name, int parent (0-41 a body bone, 42 + j an
earlier cloth bone), 3f head, 3f tip, 4f stiffness, damping, gravity, max angle (deg); int pieces, each: string name, byte slot
(0 top, 1 bottom, 2 feet), byte flags (1 = covers the hips: the trunks come off), int n + n ints (Body triangles hidden under
it), int parts, each: string key, 3f colour (sRGB), byte kind (0 cloth, 1 dark), int nv, int nt, nv x 3f positions, nv x 4
bytes bones, nv x 4f weights, nt x 3 ints, nv ints anchor (a Body vertex whose neck fit the vertex follows, -1 none).
Strings: int length + UTF-8.
"""
import math
import os
import struct
import sys

import bpy
import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

try:
    HERE = os.path.dirname(os.path.abspath(__file__))
    REPO = os.path.abspath(os.path.join(HERE, ".."))
    if not os.path.isfile(os.path.join(REPO, "CLAUDE.md")):
        raise NameError
except NameError:
    REPO = r"D:\Big Projects\LightFreecs Game"
BLEND = os.path.join(REPO, "ArtSource", "Outfits", "outfits.blend")
OUT = os.path.join(REPO, "Assets", "_Project", "Resources", "Outfits")
SCENE = "Outfits"
MODEL = "KungFu"

BONES = ["Hips", "Spine", "Chest", "UpperChest", "Neck", "Head",
         "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
         "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes", "RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes"]
for _S in ("Left", "Right"):
    for _f in ("Thumb", "Index", "Middle", "Ring", "Little"):
        BONES += [_S + _f + "Proximal", _S + _f + "Intermediate"]
NB = len(BONES)
ARM_BONES = {n for n in BONES if any(k in n for k in ("UpperArm", "LowerArm", "Hand", "Thumb", "Index", "Middle", "Ring", "Little"))}
HAND_BONES = {n for n in ARM_BONES if "Arm" not in n}
FOOT_BONES = {"LeftFoot", "LeftToes", "RightFoot", "RightToes"}

# colours (sRGB, as the game's slot colours)
NAVY = (0.12, 0.15, 0.38)
WHITE = (0.84, 0.85, 0.92)   # the references' lavender-grey (reference 2 lit 0.77 / 0.78 / 0.85, reference 1 brighter)
SASH = (0.07, 0.07, 0.08)
SHOE = (0.06, 0.06, 0.07)
SOLE = (0.17, 0.17, 0.18)

DISPLAY = Matrix.Rotation(1.5707963, 4, "X") @ Matrix.Scale(-1, 4, Vector((1, 0, 0)))


def smooth01(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def table(points, y):
    """Piecewise linear lookup in [(y, value), ...] (sorted by y)."""
    if y <= points[0][0]:
        return points[0][1]
    for (y0, v0), (y1, v1) in zip(points, points[1:]):
        if y <= y1:
            return lerp(v0, v1, (y - y0) / (y1 - y0))
    return points[-1][1]


# ---------------------------------------------------------------- the source body (rest pose, game coordinates)
class Body:
    def __init__(self, ob):
        self.ob = ob
        me = ob.data
        self.me = me
        names = [g.name for g in ob.vertex_groups]
        self.P = [v.co.copy() for v in me.vertices]
        self.N = [v.normal.copy() for v in me.vertices]
        self.W = []
        for v in me.vertices:
            d = {}
            for g in v.groups:
                if g.weight > 0 and names[g.group] in BONES:
                    d[names[g.group]] = g.weight
            self.W.append(d)
        self.body_faces = [p.index for p in me.polygons if p.material_index == 0]
        tris = [tuple(me.polygons[i].vertices) for i in self.body_faces]
        self.tris = tris
        self.bvh = BVHTree.FromPolygons(self.P, tris)
        bverts = sorted({i for t in tris for i in t})
        self.body_verts = bverts
        self.joint = {b.name: Vector(b.head_local) for b in bpy.data.objects["PlayerRig"].data.bones if b.name in BONES}
        self._leg = {}
        self._torso = {}

    def arm_w(self, i):
        return sum(w for b, w in self.W[i].items() if b in ARM_BONES)

    def hand_w(self, i):
        return sum(w for b, w in self.W[i].items() if b in HAND_BONES)

    def foot_w(self, i):
        return sum(w for b, w in self.W[i].items() if b in FOOT_BONES)

    def _slice_centre(self, y, keep):
        xs, zs = [], []
        for i in self.body_verts:
            p = self.P[i]
            if abs(p.y - y) < 0.006 and keep(i, p):
                xs.append(p.x)
                zs.append(p.z)
        if not xs:
            return None
        return Vector(((min(xs) + max(xs)) / 2, y, (min(zs) + max(zs)) / 2))

    def leg_centre(self, side, y):
        """Centre of one leg's horizontal slice (side -1 = left, x < 0), measured every cm and interpolated."""
        if side not in self._leg:
            pts = []
            for k in range(8, 108):
                yy = k / 100
                c = self._slice_centre(yy, lambda i, p: p.x * side > 0.0 and abs(p.x) < 0.36 and self.arm_w(i) < 0.3)
                if c:
                    pts.append((yy, c))
            # smooth the centre line a little (muscle bumps)
            sm = []
            for j in range(len(pts)):
                a = [pts[k][1] for k in range(max(0, j - 3), min(len(pts), j + 4))]
                sm.append((pts[j][0], sum(a, Vector()) / len(a)))
            self._leg[side] = sm
        pts = self._leg[side]
        c = table([(yy, c.x) for yy, c in pts], y), table([(yy, c.z) for yy, c in pts], y)
        return Vector((c[0], y, c[1]))

    def torso_centre(self, y):
        if not self._torso:
            pts = []
            for k in range(90, 186):
                yy = k / 100
                c = self._slice_centre(yy, lambda i, p: abs(p.x) < 0.3 and self.arm_w(i) < 0.3)
                if c:
                    pts.append((yy, Vector((0.0, yy, c.z))))
            self._torso = pts
        return Vector((0.0, y, table([(yy, c.z) for yy, c in self._torso], y)))

    def hull_radius(self, y, th):
        """The body's horizontal outline round the torso's centre line at height y, with its hollows bridged (a max filter
        over +-28 degrees, then smoothed): the radius at angle th (0 = front, + towards +x)."""
        key = round(y * 200)
        prof = getattr(self, "_hull", {}).get(key)
        if prof is None:
            if not hasattr(self, "_hull"):
                self._hull = {}
            yy = key / 200
            c = self.torso_centre(yy)
            n = 72
            raw = []
            for a in range(n):
                t = 2 * math.pi * a / n
                d = Vector((math.sin(t), 0, math.cos(t)))
                o = Vector((0.0, yy, c.z))
                hit = self.bvh.ray_cast(o + d * 0.4, -d, 0.4)
                raw.append((hit[0] - o).length if hit[0] is not None else 0.0)
            # rays between the legs miss: they take the nearest hits on either side (the cloth spans the gap)
            for a in range(n):
                if raw[a] <= 0.0:
                    l = next((raw[(a - k) % n] for k in range(1, n) if raw[(a - k) % n] > 0), 0.1)
                    r = next((raw[(a + k) % n] for k in range(1, n) if raw[(a + k) % n] > 0), 0.1)
                    raw[a] = -min(l, r)          # negative = filled (kept apart from real hits until the filter)
            raw = [abs(x) for x in raw]
            mx = [max(raw[(a + k) % n] for k in range(-4, 5)) for a in range(n)]
            prof = [(mx[a - 1] + 2 * mx[a] + mx[(a + 1) % n]) / 4 for a in range(n)]
            self._hull[key] = prof
        f = (th % (2 * math.pi)) / (2 * math.pi) * len(prof)
        a = int(f) % len(prof)
        return lerp(prof[a], prof[(a + 1) % len(prof)], f - int(f))

    def weights_at(self, co):
        """Skin weights of the body surface nearest to co (interpolated over its triangle)."""
        loc, _n, idx, _d = self.bvh.find_nearest(co)
        tri = self.tris[idx]
        ws = poly_3d_calc([self.P[i] for i in tri], loc)
        out = {}
        for i, k in zip(tri, ws):
            for b, w in self.W[i].items():
                out[b] = out.get(b, 0.0) + w * k
        return out

    def nearest_vertex(self, co):
        loc, _n, idx, _d = self.bvh.find_nearest(co)
        tri = self.tris[idx]
        return min(tri, key=lambda i: (self.P[i] - loc).length)

    def distance(self, co):
        return self.bvh.find_nearest(co)[3]


# ---------------------------------------------------------------- scene and objects
def material(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    lin = tuple(c ** 2.2 for c in rgb)
    m.diffuse_color = lin + (1.0,)
    m.use_nodes = True
    bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is not None:
        bsdf.inputs[0].default_value = lin + (1.0,)
        bsdf.inputs["Roughness"].default_value = 0.85
    m["srgb"] = list(rgb)
    return m


def scene():
    sc = bpy.data.scenes.get(SCENE)
    if sc is None:
        sc = bpy.data.scenes.new(SCENE)
    for ob in list(sc.collection.objects):
        me = ob.data if ob.type == "MESH" else None
        bpy.data.objects.remove(ob)
        if me is not None and me.users == 0:
            bpy.data.meshes.remove(me)
    return sc


def setup():
    """The Outfits scene with its own rest-pose copies of the rig and the body."""
    sc = scene()
    src_rig = bpy.data.objects["PlayerRig"]
    src_body = bpy.data.objects["PlayerBody"]
    for name in ("OF_Rig", "OF_Body"):
        old = bpy.data.objects.get(name)
        if old is not None:
            bpy.data.objects.remove(old)
    rig = src_rig.copy()
    rig.data = src_rig.data.copy()
    rig.name = rig.data.name = "OF_Rig"
    rig.animation_data_clear()
    rig.data.pose_position = "REST"
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    sc.collection.objects.link(rig)
    body = src_body.copy()
    body.name = "OF_Body"
    body.parent = rig
    body.matrix_parent_inverse = Matrix.Identity(4)
    for m in body.modifiers:
        if m.type == "ARMATURE":
            m.object = rig
    sc.collection.objects.link(body)
    rig.matrix_world = DISPLAY
    if bpy.context.window:
        bpy.context.window.scene = sc
    return sc, rig, body


def new_object(sc, rig, name, verts, faces, mats, face_mat=None, weights=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    for m in mats:
        me.materials.append(m)
    if face_mat is not None:
        for p, k in zip(me.polygons, face_mat):
            p.material_index = k
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    ob.parent = rig
    ob.matrix_parent_inverse = Matrix.Identity(4)
    mod = ob.modifiers.new("Rig", "ARMATURE")
    mod.object = rig
    if weights is not None:
        set_weights(ob, weights)
    return ob


def set_weights(ob, weights):
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    groups = {}
    for v, ws in enumerate(weights):
        for b, w in ws.items():
            if w <= 1e-4:
                continue
            g = groups.get(b)
            if g is None:
                g = groups[b] = ob.vertex_groups.new(name=b)
            g.add([v], w, "REPLACE")


def get_weights(ob):
    names = [g.name for g in ob.vertex_groups]
    return [{names[g.group]: g.weight for g in v.groups if g.weight > 0} for v in ob.data.vertices]


def normalise(ws, keep=4):
    top = sorted(ws.items(), key=lambda kv: -kv[1])[:keep]
    s = sum(w for _, w in top) or 1.0
    return {b: w / s for b, w in top if w / s > 0.004}


def neighbours(faces, n):
    nb = [set() for _ in range(n)]
    for f in faces:
        for a in f:
            for b in f:
                if a != b:
                    nb[a].add(b)
    return nb


def smooth_weights(ws, nb, rounds, factor=0.5, mask=None):
    for _ in range(rounds):
        out = []
        for v, w in enumerate(ws):
            if (mask is not None and not mask[v]) or not nb[v]:
                out.append(w)
                continue
            avg = {}
            for u in nb[v]:
                for b, x in ws[u].items():
                    avg[b] = avg.get(b, 0.0) + x
            k = 1.0 / len(nb[v])
            r = {b: x * (1 - factor) for b, x in w.items()}
            for b, x in avg.items():
                r[b] = r.get(b, 0.0) + x * k * factor
            out.append(r)
        ws = out
    return ws


def smooth_positions(verts, nb, rounds, factor, mask):
    for _ in range(rounds):
        new = list(verts)
        for v in range(len(verts)):
            if not mask[v] or not nb[v]:
                continue
            avg = sum((verts[u] for u in nb[v]), Vector()) / len(nb[v])
            new[v] = verts[v].lerp(avg, factor)
        verts = new
    return verts


def vertex_normals(verts, faces):
    n = [Vector() for _ in verts]
    for f in faces:
        for k in range(1, len(f) - 1):
            a, b, c = verts[f[0]], verts[f[k]], verts[f[k + 1]]
            fn = (b - a).cross(c - a)
            for i in (f[0], f[k], f[k + 1]):
                n[i] += fn
    # the game's triangles (same numbers) are counter-clockwise from outside in this right-handed space
    return [x.normalized() if x.length > 1e-12 else Vector((0, 1, 0)) for x in n]


def boundary_verts(faces, n):
    count = {}
    for f in faces:
        for k in range(len(f)):
            e = tuple(sorted((f[k], f[(k + 1) % len(f)])))
            count[e] = count.get(e, 0) + 1
    on = [False] * n
    for e, c in count.items():
        if c == 1:
            on[e[0]] = on[e[1]] = True
    return on


def copy_region(body, keep_vertex):
    """Body triangles whose three vertices pass keep_vertex(i): (vertices, faces, source index per vertex, body tri ids)."""
    vmap, verts, faces, src, tri_ids = {}, [], [], [], []
    for t, tri in enumerate(body.tris):
        if not all(keep_vertex(i) for i in tri):
            continue
        f = []
        for i in tri:
            if i not in vmap:
                vmap[i] = len(verts)
                verts.append(body.P[i].copy())
                src.append(i)
            f.append(vmap[i])
        faces.append(f)
        tri_ids.append(t)
    return verts, faces, src, tri_ids


def hidden_tris(body, covered):
    """Body triangle ids (index into the Body part's triangles) whose three vertices are covered."""
    return [t for t, tri in enumerate(body.tris) if all(covered(i) for i in tri)]


# ---------------------------------------------------------------- arm geometry
def arm_param(body, i):
    """(side, part, t): which arm, 'upper' / 'fore', and how far along that bone (0..1) a body vertex sits."""
    p = body.P[i]
    side = "Left" if p.x < 0 else "Right"
    ua, la, hd = body.joint[side + "UpperArm"], body.joint[side + "LowerArm"], body.joint[side + "Hand"]
    def proj(a, b):
        ab = b - a
        t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
        return t, (a + ab * t - p).length
    tu, du = proj(ua, la)
    tf, df = proj(la, hd)
    return (side, "upper", tu) if du < df else (side, "fore", tf)


# ---------------------------------------------------------------- Turtleneck
SHIRT_HEM = 1.16          # the hem sits inside the pants
SLEEVE_END = 0.93         # along the forearm (0 elbow, 1 wrist joint)
COLLAR_BOTTOM, COLLAR_TOP_FRONT, COLLAR_TOP_BACK = 1.755, 1.818, 1.842


def shirt_keep(body, i):
    p = body.P[i]
    if p.y < SHIRT_HEM or p.y > 1.795 or abs(p.x) > 0.75:
        return False
    if body.hand_w(i) > 0.25:
        return False
    if body.arm_w(i) > 0.5:
        side, part, t = arm_param(body, i)
        if part == "fore" and t > SLEEVE_END:
            return False
    return True


def shirt_offset(body, i):
    p = body.P[i]
    if body.arm_w(i) > 0.5:
        side, part, t = arm_param(body, i)
        if part == "upper":
            return 0.0065 + 0.002 * t
        return 0.0085 + 0.002 * math.sin(math.pi * min(1.0, t / SLEEVE_END))
    # torso: snug over the chest and shoulders, blousing a little just above the belt, tight where it's tucked into the pants
    tucked = 1 - smooth01(WAIST_Y - 0.03, WAIST_Y - 0.005, p.y)
    return lerp(0.006 + 0.003 * smooth01(WAIST_Y + 0.13, WAIST_Y + 0.02, p.y), 0.0028, tucked)


def build_collar(body):
    """A rolled turtleneck collar: an inner wall up the neck, the roll over the top, the folded-down outer layer."""
    ring = 56
    c_top = body.torso_centre(1.83)

    def body_r(y, th):
        """Distance from the neck's centre line to the body's surface at height y, angle th (0 = front)."""
        d = Vector((math.sin(th), 0.0, math.cos(th)))
        c = Vector((0.0, y, body.torso_centre(min(y, 1.83)).z))
        hit = body.bvh.ray_cast(c + d * 0.35, -d, 0.35)
        return (hit[0] - c).length if hit[0] is not None else 0.06

    def gap_at(y):
        # under the shirt below its top edge (1.795), then a loose knit over the neck
        return lerp(0.0028, 0.0085, smooth01(1.772, 1.79, y))   # out over the shirt's edge before it ends

    # profile: (u = 0 bottom .. 1 top of the collar, extra gap), inner wall, the roll over the top, the folded-down outer layer
    prof = [(k / 10, 0.0) for k in range(11)]
    for k in range(1, 6):
        a = math.pi * k / 6
        prof.append((1.0 + 0.11 * math.sin(a), 0.0045 * (1 - math.cos(a))))
    for k in range(6):
        u = 1.0 - 0.38 * k / 5
        prof.append((u, 0.009 + 0.0035 * (1 - u) + 0.0012 * k / 5))
    verts, faces = [], []
    for j, (u, g) in enumerate(prof):
        row = []
        for a in range(ring):
            th = 2 * math.pi * a / ring
            sx, cz = math.sin(th), math.cos(th)                       # th = 0 at the front
            top = lerp(COLLAR_TOP_BACK, COLLAR_TOP_FRONT, (cz + 1) / 2)
            y = lerp(COLLAR_BOTTOM, top, min(u, 1.0))          # the roll is measured at the top
            yy = lerp(COLLAR_BOTTOM, top, u)
            r = body_r(min(y, 1.835), th) + gap_at(y) + g      # the outer layer: g keeps it over the inner wall
            # a soft scrunch: shallow rings on the inner wall
            scr = 0.0011 * math.sin(u * 2 * math.pi * 3.0 + 1.3 * math.sin(3 * th)) * smooth01(1.79, 1.80, y) if u <= 1.0 and j <= 10 else 0.0
            c = body.torso_centre(min(y, 1.83))
            row.append(Vector((sx * (r + scr), yy, c.z + cz * (r + scr))))
        # round the ring a little (the knit doesn't follow every bump of the traps)
        sm = [row[a] * 0.5 + (row[a - 1] + row[(a + 1) % ring]) * 0.25 for a in range(ring)]
        verts += sm
    for j in range(len(prof) - 1):
        for a in range(ring):
            i00, i01 = j * ring + a, j * ring + (a + 1) % ring
            i10, i11 = i00 + ring, i01 + ring
            faces.append([i00, i10, i11, i01])
    # winding: the wall faces out (see vertex_normals)
    n = vertex_normals(verts, faces)
    probe = ring * 2
    out = Vector((verts[probe].x, 0, verts[probe].z - c_top.z)).normalized()
    if n[probe].dot(out) < 0:
        faces = [f[::-1] for f in faces]
    return verts, faces


def build_turtleneck(sc, rig, body):
    verts, faces, src, _ = copy_region(body, lambda i: shirt_keep(body, i))
    n = len(verts)
    nb = neighbours(faces, n)
    edge = boundary_verts(faces, n)
    # lift off the skin along the body's normals, then smooth the torso (a knit drapes over the abs, not into them)
    verts = [verts[k] + body.N[src[k]] * shirt_offset(body, src[k]) for k in range(n)]
    torso = [not edge[k] and body.arm_w(src[k]) < 0.3 and body.P[src[k]].y < 1.70 for k in range(n)]
    verts = smooth_positions(verts, nb, 6, 0.5, torso)
    sleeve = [not edge[k] and body.arm_w(src[k]) >= 0.3 for k in range(n)]
    verts = smooth_positions(verts, nb, 2, 0.4, sleeve)
    # folds: the knit crumples above the cuff and in the crook of the elbow, and blouses into vertical folds at the waist
    nrm = vertex_normals(verts, faces)
    for k in range(n):
        i = src[k]
        p = body.P[i]
        d = 0.0
        if body.arm_w(i) > 0.5:
            side, part, t = arm_param(body, i)
            ang = math.atan2(p.z - body.joint[side + "LowerArm"].z, abs(p.x) - abs(body.joint[side + "LowerArm"].x))
            if part == "fore":
                env = smooth01(SLEEVE_END - 0.32, SLEEVE_END - 0.06, t) * (1 - smooth01(SLEEVE_END - 0.03, SLEEVE_END, t))
                d += 0.0022 * env * math.sin(t * 2 * math.pi * 5.5 + 1.6 * math.sin(2 * ang))
            crook = math.exp(-((t if part == "fore" else t - 1.0) / 0.12) ** 2)   # near the elbow
            front = max(0.0, math.cos(ang - 1.5))
            d += 0.0018 * crook * front * math.sin(p.y * 2 * math.pi / 0.022)
        else:
            c = body.torso_centre(p.y)
            th = math.atan2(p.x, p.z - c.z)
            d += 0.0025 * smooth01(1.24, 1.08, p.y) * math.sin(th * 13 + 2.0 * math.sin(p.y * 40))
        verts[k] = verts[k] + nrm[k] * d
    weights = [dict(body.W[i]) for i in src]
    anchors = [-1] * n
    # the collar
    cv, cf = build_collar(body)
    base = len(verts)
    verts += cv
    faces += [[base + i for i in f] for f in cf]
    for p in cv:
        weights.append(body.weights_at(p))
        anchors.append(body.nearest_vertex(p) if p.y > 1.79 else -1)
    weights = [normalise(w) for w in weights]
    mat = material("Turtleneck", NAVY)
    ob = new_object(sc, rig, "Turtleneck", verts, faces, [mat], weights=weights)
    ob["anchors"] = anchors
    # body under it: the torso and the upper arms; keep skin near the hem, the cuffs and the neck so no gap shows
    def covered(i):
        p = body.P[i]
        if p.y < SHIRT_HEM + 0.05 or p.y > 1.765 or body.hand_w(i) > 0.05:
            return False
        if body.arm_w(i) > 0.3:
            side, part, t = arm_param(body, i)
            return not (part == "fore" and t > SLEEVE_END - 0.2)
        return True
    ob["hide"] = hidden_tris(body, covered)
    return ob


# ---------------------------------------------------------------- Kung Fu Pants + sash
PANTS_BOTTOM = 0.114
VOXEL = 0.0115
# TRACED from the owner's front reference (the arms-behind-the-head shot, keyed and measured row by row against a front render of
# the model posed the same way, owner 2026-11-29: "use the reference pic to trace the shape of the pants when in this pose",
# "make sure the waist is being hugged by the pant waist"). Mapping: the pants' top edge (row 297) on the waist just above the
# hip (1.283 m), the ankle band's bottom (row 650) on the ankle (0.114 m): 3.31 mm a pixel, which puts the traced top edge's
# half width at 0.170 m, the body's waist + the cloth (it hugs). Under the belt the seat flares out at once to 0.21-0.24 m,
# then runs nearly straight to the crotch; each leg's traced width is put round the body's own leg (the stance is the pose's),
# the depth front to back is LEG_ROUND x the width (a round tube).
WAIST_Y = 1.283           # the top edge: level all round, a 3 cm rolled waistband above the belt
SASH_Y0, SASH_Y1 = 1.221, 1.254   # the belt: a straight 3.3 cm strap
CROTCH_Y = 0.906          # traced
HIP_HALF = [(0.906, 0.25), (0.94, 0.238), (0.98, 0.234), (1.02, 0.237), (1.06, 0.237), (1.10, 0.236), (1.14, 0.231),
            (1.17, 0.22), (1.20, 0.208), (1.225, 0.19), (1.24, 0.17)]   # traced half width of the seat, belt to crotch
LEG_WIDTH = [(0.114, 0.19), (0.16, 0.20), (0.18, 0.24), (0.2, 0.256), (0.25, 0.2648), (0.3, 0.2672), (0.35, 0.2632),
             (0.4, 0.2652), (0.45, 0.252), (0.5, 0.2339), (0.55, 0.2308), (0.6, 0.232), (0.65, 0.2347), (0.7, 0.2341),
             (0.75, 0.2357), (0.8, 0.2317), (0.85, 0.2254), (0.906, 0.23), (0.95, 0.232), (1.0, 0.222)]   # traced; the bottom 5 cm = the
             # cuff band, the top (above the crotch) fills out to the seat so the cloth runs from the hip down in one line
LEG_ROUND = 0.47
LEG_INNER_X = 0.012       # the inside of each leg never crosses this near the middle
CUFF_TOP = 0.165          # the gathered cuff band runs from the hem up to here; the leg's cloth laps over it
HEM_GAP = 0.024           # the elastic hem's edge: how far off the ankle it rolls in
HIP_GAP = [(0.90, 0.012), (1.00, 0.009), (1.08, 0.007), (1.35, 0.007)]   # snug over the hips, seat and waist


def pants_proxy_point(body, i):
    p = body.P[i]
    y = p.y
    side = 1 if p.x >= 0 else -1
    c = body.leg_centre(side, min(y, 1.0))
    d = Vector((p.x - c.x, 0.0, p.z - c.z))
    rb = d.length
    dirv = d / rb if rb > 1e-6 else Vector((side, 0, 0))
    # the leg's cross-section: the traced width round the leg's centre line, LEG_ROUND of it front to back
    w = table(LEG_WIDTH, y)
    rx = w / 2
    rz = w * LEG_ROUND
    dx, dz = side * dirv.x, dirv.z
    R = 1.0 / math.sqrt((dx / rx) ** 2 + (dz / max(rz, 0.02)) ** 2 + 1e-12)
    balloon = smooth01(PANTS_BOTTOM - 0.002, PANTS_BOTTOM + 0.014, y)  # the hem's edge rolls in round the ankle
    r = max(rb + 0.009, lerp(rb + HEM_GAP, R, balloon))
    leg = Vector((c.x + dirv.x * r, y, c.z + dirv.z * r))
    if side * leg.x < LEG_INNER_X:
        leg.x = side * LEG_INNER_X
    return leg


HIP_BOTTOM, HIP_TOP = 0.9, 1.33


def hip_loft(body):
    """The seat and waist of the pants as a closed loft: each ring is the body's convex outline at that height (the cloth
    bridges the hollows: the cleft of the seat, the gap between the thighs) plus the cloth's gap, capped top and bottom."""
    ring = 72
    ys = [HIP_BOTTOM + (HIP_TOP - HIP_BOTTOM) * k / 32 for k in range(33)]
    rows = []
    for y in ys:
        c = body.torso_centre(y)
        row = []
        for a in range(ring):
            th = 2 * math.pi * a / ring
            r = body.hull_radius(y, th) + table(HIP_GAP, y)
            # the bottom rings tuck in a little so the loft rounds off into the legs and the crotch panel
            r *= 1 - 0.1 * (1 - smooth01(HIP_BOTTOM, HIP_BOTTOM + 0.05, y))
            row.append(Vector((math.sin(th) * r, y, c.z + math.cos(th) * r)))
        # as wide as the trace at its sides (never narrower than the body + the gap)
        half = max(abs(v.x) for v in row)
        k = max(1.0, table(HIP_HALF, y) / half) if y < HIP_HALF[-1][0] else 1.0
        # and thinner front to back towards the bottom, down to the legs' depth, so the seat runs into the legs with no lip
        kz = 1 - 0.14 * (1 - smooth01(HIP_BOTTOM, HIP_BOTTOM + 0.14, y))
        rows.append([Vector((v.x * k, v.y, c.z + (v.z - c.z) * kz)) for v in row])
    # smooth the rings up and down (the outline jumps where the thighs come in)
    for _ in range(3):
        rows = [rows[0]] + [[(rows[j - 1][a] + rows[j][a] * 2 + rows[j + 1][a]) / 4 for a in range(ring)] for j in range(1, len(rows) - 1)] + [rows[-1]]
    verts = [v for row in rows for v in row]
    faces = []
    for j in range(len(rows) - 1):
        for a in range(ring):
            i00, i01 = j * ring + a, j * ring + (a + 1) % ring
            faces.append([i00, i00 + ring, i01 + ring, i01])
    bottom = len(verts)
    verts.append(sum(rows[0], Vector()) / ring)
    top = len(verts)
    verts.append(sum(rows[-1], Vector()) / ring)
    last = (len(rows) - 1) * ring
    for a in range(ring):
        faces.append([bottom, a, (a + 1) % ring])                  # (each edge runs the other way round from the side's)
        faces.append([top, last + (a + 1) % ring, last + a])
    return fix_winding(verts, faces, Vector((0, (HIP_BOTTOM + HIP_TOP) / 2, body.torso_centre(1.05).z)))


def remesh(sc, verts, faces, voxel, extra=()):
    """Closes the holes of an open surface and voxel-remeshes it (with the closed extra shapes unioned in): one clean,
    evenly spaced, watertight surface."""
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in verts]
    for f in faces:
        try:
            bm.faces.new([vs[i] for i in f])
        except ValueError:
            pass
    bmesh.ops.holes_fill(bm, edges=bm.edges[:], sides=0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    shapes = [voxel_object(sc, bm, voxel)]
    bm.free()
    if not extra:
        return mesh_out(shapes[0])
    # the voxel remesher counts overlapping shells as outside (parity), so each shape is remeshed on its own, the clean
    # results are unioned (boolean), and the union is remeshed once more for even topology
    for ev, ef in extra:
        bx = bmesh.new()
        xs = [bx.verts.new(v) for v in ev]
        for f in ef:
            bx.faces.new([xs[i] for i in f])
        bmesh.ops.recalc_face_normals(bx, faces=bx.faces[:])
        shapes.append(voxel_object(sc, bx, voxel))
        bx.free()
    base = shapes[0]
    for other in shapes[1:]:
        mod = base.modifiers.new("Union", "BOOLEAN")
        mod.operation = "UNION"
        mod.solver = "MANIFOLD"   # (EXACT returns nothing for these shapes; MANIFOLD is Blender 4.5+)
        mod.object = other
    dg = depsgraph()
    merged = bpy.data.meshes.new_from_object(base.evaluated_get(dg))
    bm = bmesh.new()
    bm.from_mesh(merged)
    bpy.data.meshes.remove(merged)
    for ob in shapes:
        me = ob.data
        bpy.data.objects.remove(ob)
        bpy.data.meshes.remove(me)
    final = voxel_object(sc, bm, voxel)
    bm.free()
    return mesh_out(final)


def depsgraph():
    """The Outfits scene's own evaluated depsgraph (the window may show another scene: its depsgraph wouldn't evaluate ours)."""
    vl = bpy.data.scenes[SCENE].view_layers[0]
    dg = vl.depsgraph
    dg.update()
    return dg


def voxel_object(sc, bm, voxel):
    """A temporary object holding bm, voxel-remeshed (its evaluated mesh baked into its data)."""
    me = bpy.data.meshes.new("_proxy")
    bm.to_mesh(me)
    ob = bpy.data.objects.new("_proxy", me)
    sc.collection.objects.link(ob)
    mod = ob.modifiers.new("Remesh", "REMESH")
    mod.mode = "VOXEL"
    mod.voxel_size = voxel
    mod.adaptivity = 0.0
    dg = depsgraph()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob.modifiers.remove(mod)
    ob.data = new
    bpy.data.meshes.remove(me)
    return ob


def mesh_out(ob):
    me = ob.data
    out_v = [v.co.copy() for v in me.vertices]
    out_f = [list(p.vertices) for p in me.polygons]
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    return out_v, out_f


def cut(verts, faces, keep):
    """Splits faces across the plane keep(p) = 0 (a signed function), keeps the side where keep(p) >= 0."""
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in verts]
    for f in faces:
        try:
            bm.faces.new([vs[i] for i in f])
        except ValueError:
            pass
    for co, no in keep:
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_inner=True)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges[:])
    # drop loose bits the cuts may leave
    bm.verts.ensure_lookup_table()
    island = {}
    for v in bm.verts:
        island[v] = None
    seen = set()
    best = []
    for v in bm.verts:
        if v in seen:
            continue
        stack, comp = [v], []
        seen.add(v)
        while stack:
            x = stack.pop()
            comp.append(x)
            for e in x.link_edges:
                o = e.other_vert(x)
                if o not in seen:
                    seen.add(o)
                    stack.append(o)
        if len(comp) > len(best):
            best = comp
    keepset = set(best)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v not in keepset], context="VERTS")
    bm.verts.index_update()
    out_v = [v.co.copy() for v in bm.verts]
    out_f = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    return out_v, out_f


def pants_folds(body, p, n):
    """Fabric folds as a push along the normal (m)."""
    y = p.y
    side = 1 if p.x >= 0 else -1
    d = 0.0
    if y < 1.0:
        c = body.leg_centre(side, min(y, 1.0))
        th = math.atan2(side * (p.x - c.x), p.z - c.z)          # 0 front, + outward
        # elastic cuff: tight vertical pleats
        d += 0.0045 * (1 - smooth01(CUFF_TOP - 0.01, CUFF_TOP + 0.005, y)) * math.sin(th * 18 + 0.6 * math.sin(th * 4))
        # the lip where the leg's cloth laps over the band
        d += 0.006 * math.exp(-((y - (CUFF_TOP + 0.012)) / 0.01) ** 2)
        # the crumple above the cuff: wavy rings that die out up the shin
        env = smooth01(CUFF_TOP + 0.01, CUFF_TOP + 0.04, y) * (1 - smooth01(0.24, 0.32, y))
        u = (y - 0.17) * 2 * math.pi
        crumple = 0.65 * math.sin(u / 0.042 + 2.3 * math.sin(2 * th + 0.7) + 1.1 * th) \
            + 0.35 * math.sin(u / 0.024 + 3.1 * math.sin(3 * th - 0.4))
        d += 0.0055 * env * crumple * (0.6 + 0.4 * math.sin(5 * th + 1.0))
        # a few long drape folds down the thighs and shins, slanting outwards (the reference's big grey folds)
        env = smooth01(0.3, 0.42, y) * (1 - smooth01(0.86, 0.97, y))
        drape = 0.7 * math.sin(3 * th + 7.0 * (y - 0.3) + 0.6) + 0.3 * math.sin(5 * th - 5.0 * (y - 0.3) + 2.1)
        d += 0.007 * env * drape * (0.55 + 0.45 * math.cos(th))
        # the back of the knee bunches
        kn = math.exp(-((y - 0.66) / 0.05) ** 2) * max(0.0, -math.cos(th))
        d += 0.0025 * kn * math.sin(y * 2 * math.pi / 0.045)
    return d


def build_pants(sc, rig, body):
    def keep(i):
        p = body.P[i]
        return 0.095 < p.y < 0.985 and abs(p.x) < 0.36 and body.arm_w(i) < 0.3 and body.foot_w(i) < 0.6
    # the two legs (balloons round the body's legs), the seat and waist (a loft), the dropped crotch (a panel between
    # the legs), unioned by the voxel remesh
    verts, faces, src, _ = copy_region(body, keep)
    proxy = [pants_proxy_point(body, src[k]) for k in range(len(verts))]
    proxy_w = [body.W[i] for i in src]
    nbp = neighbours(faces, len(proxy))
    edge = boundary_verts(faces, len(proxy))
    proxy = smooth_positions(proxy, nbp, 3, 0.5, [not e for e in edge])
    cz = body.torso_centre(1.0).z
    gusset = rounded_box(Vector((0.0, (CROTCH_Y + 1.06) / 2, cz + 0.004)), Vector((0.07, (1.06 - CROTCH_Y) / 2, 0.095)), 24, 16)
    rv, rf = remesh(sc, proxy, faces, VOXEL, [gusset, hip_loft(body)])
    planes = [(Vector((0, WAIST_Y, 0)), Vector((0, -1, 0))),                           # the waist, level
              (Vector((0, PANTS_BOTTOM, -0.04)), Vector((0, 1, -0.25)).normalized())]   # the cuffs, lower at the heel
    rv, rf = cut(rv, rf, planes)
    n = len(rv)
    nb = neighbours(rf, n)
    edge = boundary_verts(rf, n)

    def onto_edges(vs):
        # the cut edges stay exactly on their planes (smoothing and folds would make them ragged)
        out = list(vs)
        for k in range(n):
            if edge[k]:
                co, no = min(planes, key=lambda pl: abs((vs[k] - pl[0]).dot(pl[1])))
                out[k] = vs[k] - no * (vs[k] - co).dot(no)
        return out
    rv = smooth_positions(rv, nb, 4, 0.5, [True] * n)
    rv = onto_edges(rv)
    nrm = vertex_normals(rv, rf)
    rv = [rv[k] + nrm[k] * pants_folds(body, rv[k], nrm[k]) for k in range(n)]
    rv = onto_edges(smooth_positions(rv, nb, 1, 0.3, [True] * n))
    # weights: the proxy's (the body's own, carried out with the cloth), smoothed so the loose cloth bends softly at knees and hips
    tris = []
    for f in faces:
        for k in range(1, len(f) - 1):
            tris.append((f[0], f[k], f[k + 1]))
    bvh = BVHTree.FromPolygons(proxy, tris)
    weights = []
    for p in rv:
        loc, _n, idx, _d = bvh.find_nearest(p)
        tri = tris[idx]
        ks = poly_3d_calc([proxy[i] for i in tri], loc)
        w = {}
        for i, k in zip(tri, ks):
            for b, x in proxy_w[i].items():
                w[b] = w.get(b, 0.0) + x * k
        # the seat and waist take the body's own weights under them; the middle of the crotch hangs from the hips
        hip = smooth01(0.93, 1.02, p.y)
        if hip > 0:
            wb = body.weights_at(p)
            w = {b: w.get(b, 0.0) * (1 - hip) + wb.get(b, 0.0) * hip for b in set(w) | set(wb)}
        mid = (1 - smooth01(0.0, 0.07, abs(p.x))) * (1 - smooth01(1.0, 1.06, p.y))
        if mid > 0:
            s = sum(w.values()) or 1.0
            w = {b: x / s * (1 - mid) for b, x in w.items()}
            for b, x in (("Hips", 0.6), ("LeftUpperLeg", 0.2), ("RightUpperLeg", 0.2)):
                w[b] = w.get(b, 0.0) + x * mid
        weights.append(w)
    weights = smooth_weights(weights, nb, 6, 0.5)
    # cloth bones: the loose shin and thigh fabric (far from the skin) swings on its own
    for k, p in enumerate(rv):
        side = "Left" if p.x < 0 else "Right"
        loose = smooth01(0.025, 0.07, body.distance(p))
        shin = 0.62 * smooth01(0.2, 0.33, p.y) * (1 - smooth01(0.5, 0.64, p.y)) * loose
        thigh = 0.34 * smooth01(0.66, 0.75, p.y) * (1 - smooth01(0.86, 0.96, p.y)) * loose
        w = weights[k]
        s = sum(w.values()) or 1.0
        w = {b: x / s * (1 - shin - thigh) for b, x in w.items()}
        if shin > 1e-3:
            w["Cloth.Shin" + side[0]] = shin
        if thigh > 1e-3:
            w["Cloth.Thigh" + side[0]] = thigh
        weights[k] = normalise(w)
    pants_mat = material("KungFuPants", WHITE)
    ob = new_object(sc, rig, "KungFuPants", rv, rf, [pants_mat], weights=weights)
    ob["anchors"] = [-1] * n

    def covered(i):
        p = body.P[i]
        return PANTS_BOTTOM + 0.07 < p.y < WAIST_Y - 0.035 and abs(p.x) < 0.36 and body.arm_w(i) < 0.3
    ob["hide"] = hidden_tris(body, covered)
    sash = build_sash(sc, rig, body, ob)
    return ob, sash


def surface_radius(bvh, centre, direction, r0=0.4):
    """Distance from centre along direction (horizontal) to the outside of a surface (a ray cast inwards from outside)."""
    origin = centre + direction * r0
    hit = bvh.ray_cast(origin, -direction, r0)
    if hit[0] is None:
        return None
    return (hit[0] - centre).length


def build_sash(sc, rig, body, pants):
    """The black cloth sash: a band round the waist, a knot at the front, two tails hanging down (on cloth bones)."""
    me = pants.data
    pv = [v.co.copy() for v in me.vertices]
    ptris = []
    for p in me.polygons:
        vs = list(p.vertices)
        for k in range(1, len(vs) - 1):
            ptris.append((vs[0], vs[k], vs[k + 1]))
    bvh = BVHTree.FromPolygons(pv, ptris)
    verts, faces, weights = [], [], []
    # the belt: a straight, level strap of one height all round. Its radius at each angle is the pants' widest within the
    # strap's height, smoothed round the waist so it runs straight over the cloth (no bumps), then a closed flat band:
    # inner bottom, outer bottom, outer top, inner top
    ring = 96
    yc = (SASH_Y0 + SASH_Y1) / 2
    cz = body.torso_centre(yc).z
    centre = Vector((0.0, 0.0, cz))
    rad = []
    for a in range(ring):
        th = 2 * math.pi * a / ring
        dirv = Vector((math.sin(th), 0, math.cos(th)))
        rs = [surface_radius(bvh, Vector((0, y, cz)), dirv) for y in (SASH_Y0, yc, SASH_Y1)]
        rad.append(max([r for r in rs if r is not None] or [0.15]))
    for _ in range(6):
        rad = [max(rad[a], (rad[a - 1] + 2 * rad[a] + rad[(a + 1) % ring]) / 4) for a in range(ring)]
    thick = 0.004
    rows = [(SASH_Y0, -0.001), (SASH_Y0, thick), (SASH_Y1, thick), (SASH_Y1, -0.001)]
    for y, off in rows:
        for a in range(ring):
            th = 2 * math.pi * a / ring
            dirv = Vector((math.sin(th), 0, math.cos(th)))
            verts.append(Vector((0, y, cz)) + dirv * (rad[a] + off))
    for j in range(4):
        for a in range(ring):
            r0, r1 = j * ring, ((j + 1) % 4) * ring
            faces.append([r0 + a, r0 + (a + 1) % ring, r1 + (a + 1) % ring, r1 + a])
    # winding: the outer face (rows 1 -> 2) must face away from the waist
    f0 = faces[ring]
    n0 = (verts[f0[1]] - verts[f0[0]]).cross(verts[f0[2]] - verts[f0[0]])
    if n0.dot(verts[f0[0]] - Vector((0, verts[f0[0]].y, cz))) < 0:
        faces = [f[::-1] for f in faces]
    for p in verts:
        weights.append(body.weights_at(p))
    belt_r = lambda th: rad[int(round((th % (2 * math.pi)) / (2 * math.pi) * ring)) % ring]
    front = belt_r(0.0) + cz + thick
    # the knot: a compact square knot at the front centre (references), flat against the belt
    kx = 0.0
    knot_c = Vector((kx, yc - 0.002, front + 0.011))
    kv, kf = rounded_box(knot_c, Vector((0.031, 0.025, 0.013)), 12, 10)
    base = len(verts)
    verts += kv
    faces += [[base + i for i in f] for f in kf]
    hips = {"Hips": 1.0}
    weights += [dict(hips) for _ in kv]
    # tails: two ribbons from under the knot, hanging nearly straight down side by side to about the crotch
    bones = []
    for name, x0, x1, length, twist in (("L", kx - 0.009, -0.012, 0.31, -0.06), ("R", kx + 0.009, 0.011, 0.28, 0.08)):
        pts = []
        segs = 12
        # hanging straight down from the knot (as in the pictures), leaning out only as far as the cloth under it needs
        need = []
        for s in range(segs + 1):
            u = s / segs
            y = yc - 0.014 - length * u
            zr = surface_radius(bvh, Vector((lerp(x0, x1, u), y, 0.0)), Vector((0, 0, 1)), 0.5)
            need.append((zr + 0.006) if zr is not None else -1.0)
        z0 = front + 0.004
        lean = max([(need[s] - z0) / (s / segs) for s in range(1, segs + 1) if need[s] > z0] or [0.0])
        for s in range(segs + 1):
            u = s / segs
            pts.append(Vector((lerp(x0, x1, u), yc - 0.014 - length * u, z0 + lean * u)))
        tv, tf, tparam = ribbon(pts, 0.035, 0.032, 0.0035, twist)
        base = len(verts)
        verts += tv
        faces += [[base + i for i in f] for f in tf]
        # three cloth bones down the tail
        joints = [pts[0], pts[4], pts[8], pts[12]]
        names = ["Cloth.Sash%s%d" % (name, k) for k in range(3)]
        for k in range(3):
            bones.append((names[k], "Hips" if k == 0 else names[k - 1], joints[k], joints[k + 1]))
        for u in tparam:
            f = u * 3
            k = min(2, int(f))
            t = f - k
            w = {}
            if u < 0.06:
                w["Hips"] = 1 - u / 0.06
            w[names[k]] = w.get(names[k], 0.0) + (1 - t) * (1 - w.get("Hips", 0))
            if k < 2:
                w[names[k + 1]] = t * (1 - w.get("Hips", 0))
            else:
                w[names[k]] += t * (1 - w.get("Hips", 0))
            weights.append(w)
    weights = [normalise(w) for w in weights]
    mat = material("Sash", SASH)
    ob = new_object(sc, rig, "Sash", verts, faces, [mat], weights=weights)
    ob["anchors"] = [-1] * len(verts)
    ob["bones"] = [[n, p, list(h), list(t)] for n, p, h, t in bones]
    ob["loops"] = build_belt_loops(sc, rig, body, cz, belt_r, thick).name
    return ob


BELT_LOOPS = (62, -62, 118, -118, 180)     # degrees round the waist (0 = front, + = the fighter's right)


def build_belt_loops(sc, rig, body, cz, belt_r, thick):
    """White cloth belt loops sewn on the pants, over the belt (the references show them at the sides of the hips)."""
    verts, faces = [], []
    w, top, bottom = 0.013, WAIST_Y - 0.002, SASH_Y0 - 0.007
    for deg in BELT_LOOPS:
        th = math.radians(deg)
        r = belt_r(th)
        out = Vector((math.sin(th), 0, math.cos(th)))
        tan = Vector((math.cos(th), 0, -math.sin(th)))
        c = Vector((0, 0, cz))
        base = len(verts)
        # a strip standing proud of the belt, its ends tucked onto the pants above and below it
        for y, o_in, o_out in ((bottom, -0.002, 0.0015), (SASH_Y0 - 0.001, -0.001, thick + 0.0025),
                               (SASH_Y1 + 0.001, -0.001, thick + 0.0025), (top, -0.002, 0.0015)):
            for s in (-1, 1):
                p = c + out * (r + o_out) + tan * (s * w / 2)
                verts.append(Vector((p.x, y, p.z)))
            for s in (1, -1):
                p = c + out * (r + o_in) + tan * (s * w / 2)
                verts.append(Vector((p.x, y, p.z)))
        for j in range(3):
            a, b = base + 4 * j, base + 4 * (j + 1)
            for k in range(4):
                faces.append([a + k, a + (k + 1) % 4, b + (k + 1) % 4, b + k])
        faces.append([base + 3, base + 2, base + 1, base + 0])
        faces.append([base + 12, base + 13, base + 14, base + 15])
        # each loop faces out on its own
        lv = verts[base:]
        lf = [[i - base for i in f] for f in faces[-14:]]
        lv, lf = fix_winding(lv, lf, sum(lv, Vector()) / len(lv) - out * 0.01)
        faces[-14:] = [[i + base for i in f] for f in lf]
    weights = [normalise(body.weights_at(p)) for p in verts]
    ob = new_object(sc, rig, "BeltLoops", verts, faces, [material("KungFuPants", WHITE)], weights=weights)
    ob["anchors"] = [-1] * len(verts)
    return ob


def rounded_box(c, r, nu, nv):
    """A superellipsoid blob (a knot) centred on c with radii r."""
    verts, faces = [], []
    e = 0.55
    def sgnpow(x, k):
        return math.copysign(abs(x) ** k, x)
    for j in range(nv + 1):
        phi = -math.pi / 2 + math.pi * j / nv
        for a in range(nu):
            th = 2 * math.pi * a / nu
            cx = sgnpow(math.cos(phi), e) * sgnpow(math.cos(th), e)
            cy = sgnpow(math.sin(phi), e)
            cz = sgnpow(math.cos(phi), e) * sgnpow(math.sin(th), e)
            verts.append(Vector((c.x + r.x * cx, c.y + r.y * cy, c.z + r.z * cz)))
    for j in range(nv):
        for a in range(nu):
            i00, i01 = j * nu + a, j * nu + (a + 1) % nu
            faces.append([i00, i01, i01 + nu, i00 + nu])
    return fix_winding(verts, faces, c)


def fix_winding(verts, faces, centre):
    n = vertex_normals(verts, faces)
    score = sum(n[i].dot(verts[i] - centre) for i in range(len(verts)))
    if score < 0:
        faces = [f[::-1] for f in faces]
    return verts, faces


def ribbon(pts, w0, w1, thick, twist):
    """A flat cloth strip with a little thickness along a polyline (in front of the body, facing +z)."""
    verts, faces, param = [], [], []
    n = len(pts)
    for s, p in enumerate(pts):
        u = s / (n - 1)
        a = pts[min(n - 1, s + 1)] - pts[max(0, s - 1)]
        a.normalize()
        across = Vector((1, 0, 0))
        rot = Matrix.Rotation(twist * u + 0.12 * math.sin(u * 7), 3, a)
        across = (rot @ across).normalized()
        face = across.cross(a).normalized()
        if face.z < 0:
            face = -face
        hw = lerp(w0, w1, u) / 2 * (1 + 0.08 * math.sin(u * 11))
        # a cross-section of 6: front edge, front centre, front edge, back...
        sec = [(-hw, thick / 2), (0, thick / 2 + 0.0012), (hw, thick / 2), (hw, -thick / 2), (0, -thick / 2), (-hw, -thick / 2)]
        for x, z in sec:
            verts.append(p + across * x + face * z)
            param.append(u)
    k = 6
    for s in range(n - 1):
        for j in range(k):
            a0, a1 = s * k + j, s * k + (j + 1) % k
            faces.append([a0, a1, a1 + k, a0 + k])
    # end caps (the cut ends of the cloth)
    faces.append([(n - 1) * k + j for j in range(k)][::-1])
    faces.append([j for j in range(k)])
    c = sum(pts, Vector()) / n
    # winding: each section's outside
    nrm = vertex_normals(verts, faces)
    score = 0.0
    for s in range(n):
        centre = pts[s]
        for j in range(k):
            i = s * k + j
            score += nrm[i].dot(verts[i] - centre)
    if score < 0:
        faces = [f[::-1] for f in faces]
    return verts, faces, param


# ---------------------------------------------------------------- Kung Fu Shoes
def shoe_edge(z):
    """Height of the opening's edge along the foot (heel at the back, down to the instep, then the vamp covers the toes)."""
    return table([(-0.2, 0.104), (-0.07, 0.099), (-0.02, 0.086), (0.03, 0.075), (0.055, 0.5)], z)


def shoe_keep(body, i):
    p = body.P[i]
    return p.y < 0.115 and body.foot_w(i) > 0.35 and p.y < shoe_edge(p.z)


def build_shoes(sc, rig, body):
    # the foot, puffed out (more round the toes, so they melt into one cloth toe box), voxel-remeshed into one shoe
    def keep(i):
        return body.P[i].y < 0.125 and body.foot_w(i) > 0.35
    pv, pf, src, _ = copy_region(body, keep)
    proxy = []
    for k, i in enumerate(src):
        p, nn = body.P[i], body.N[i]
        off = 0.0045 + 0.0035 * smooth01(0.06, 0.12, p.z)
        q = p + nn * off
        if p.y < 0.01:
            q.y = min(q.y, -0.004)          # the sole: flat, a few mm under the foot
        proxy.append(q)
    verts, faces = remesh(sc, proxy, pf, 0.0075)
    # the opening: everything above the edge over the instep and round the heel goes
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in verts]
    for f in faces:
        bm.faces.new([vs[i] for i in f])
    drop = [f for f in bm.faces if sum(v.co.y for v in f.verts) / len(f.verts) > shoe_edge(sum(v.co.z for v in f.verts) / len(f.verts))]
    bmesh.ops.delete(bm, geom=drop, context="FACES")
    bm.verts.index_update()
    verts = [v.co.copy() for v in bm.verts]
    faces = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    n = len(verts)
    nb = neighbours(faces, n)
    edge = boundary_verts(faces, n)
    # a clean opening: the rim onto the edge curve, tucked in a little onto the foot (the bound edge)
    for _ in range(3):
        for k in range(n):
            if edge[k]:
                ring = [u for u in nb[k] if edge[u]]
                if ring:
                    verts[k] = verts[k].lerp(sum((verts[u] for u in ring), Vector()) / len(ring), 0.5)
                if verts[k].z < 0.025:              # sides and heel: on the curve (the vamp's front edge just smoothed)
                    verts[k].y = shoe_edge(verts[k].z)
        verts = smooth_positions(verts, nb, 1, 0.5, [not e and v.y > 0.004 for e, v in zip(edge, verts)])
    for k in range(n):
        if edge[k]:
            loc, nn, _i, _d = body.bvh.find_nearest(verts[k])
            verts[k] = verts[k].lerp(loc, 0.35)
    shoe = material("KungFuShoes", SHOE)
    sole = material("KungFuSole", SOLE)
    face_mat = []
    for f in faces:
        face_mat.append(1 if sum(verts[i].y for i in f) / len(f) < 0.006 else 0)
    weights = [normalise(body.weights_at(p)) for p in verts]
    ob = new_object(sc, rig, "KungFuShoes", verts, faces, [shoe, sole], face_mat=face_mat, weights=weights)
    ob["anchors"] = [-1] * n

    def covered(i):
        p = body.P[i]
        return body.foot_w(i) > 0.35 and p.y < min(0.105, shoe_edge(p.z) - 0.014)
    ob["hide"] = hidden_tris(body, covered)
    return ob


# ---------------------------------------------------------------- cloth bones
# (stiffness 1/s: how fast it springs back to the animated pose; damping 1/s; gravity m/s2; max angle off the pose, degrees)
CLOTH_PARAMS = {
    "Sash": (7.0, 3.5, 6.0, 75.0),
    "Shin": (16.0, 6.0, 0.0, 22.0),
    "Thigh": (22.0, 7.0, 0.0, 14.0),
}


def cloth_bones(body, sash):
    bones = []
    for side in ("Left", "Right"):
        s = side[0]
        knee, foot, hip = body.joint[side + "LowerLeg"], body.joint[side + "Foot"], body.joint[side + "UpperLeg"]
        bones.append(("Cloth.Thigh" + s, side + "UpperLeg", hip, hip.lerp(knee, 0.85)))
        bones.append(("Cloth.Shin" + s, side + "LowerLeg", knee, knee.lerp(foot, 0.7)))
    for name, parent, head, tip in sash["bones"]:
        bones.append((name, parent, Vector(head), Vector(tip)))
    return bones


def add_cloth_bones_to_rig(rig, bones):
    prev = bpy.context.window.scene if bpy.context.window else None
    if bpy.context.window:
        bpy.context.window.scene = bpy.data.scenes[SCENE]
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    for name, parent, head, tip in bones:
        e = eb.get(name) or eb.new(name)
        e.head, e.tail = head, tip
        e.parent = eb[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    if prev is not None:
        bpy.context.window.scene = prev


# ---------------------------------------------------------------- export
def wstr(f, s):
    b = s.encode("utf-8")
    f.write(struct.pack("<i", len(b)))
    f.write(b)


def part_data(ob, names):
    """(colour, kind, positions, bones, weights, tris, anchors) per material slot of an outfit object."""
    me = ob.data
    gnames = [g.name for g in ob.vertex_groups]
    anchors = list(ob.get("anchors", [-1] * len(me.vertices)))
    parts = []
    for slot, m in enumerate(me.materials):
        polys = [p for p in me.polygons if p.material_index == slot]
        used = sorted({v for p in polys for v in p.vertices})
        remap = {v: k for k, v in enumerate(used)}
        tris = []
        for p in polys:
            vs = [remap[v] for v in p.vertices]
            for k in range(1, len(vs) - 1):
                tris.append((vs[0], vs[k], vs[k + 1]))
        pos, bi, bw, anc = [], [], [], []
        for v in used:
            mv = me.vertices[v]
            pos.append(tuple(mv.co))
            ws = sorted(((g.weight, gnames[g.group]) for g in mv.groups if g.weight > 0 and gnames[g.group] in names), reverse=True)[:4]
            tot = sum(w for w, _ in ws) or 1.0
            ws = [(w / tot, names.index(b)) for w, b in ws] or [(1.0, 0)]
            ws += [(0.0, 0)] * (4 - len(ws))
            bi.append([b for _, b in ws])
            bw.append([w for w, _ in ws])
            anc.append(anchors[v] if v < len(anchors) else -1)
        parts.append((m.name, tuple(m.get("srgb", (1, 1, 1))), 1 if m.name in ("Sash", "KungFuShoes", "KungFuSole") else 0, pos, bi, bw, tris, anc))
    return parts


def export(pieces, bones, path):
    names = BONES + [b[0] for b in bones]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"LOF1")
        f.write(struct.pack("<i", 1))
        f.write(struct.pack("<i", len(bones)))
        for name, parent, head, tip in bones:
            wstr(f, name)
            f.write(struct.pack("<i", names.index(parent)))
            f.write(struct.pack("<3f", *head))
            f.write(struct.pack("<3f", *tip))
            kind = next(k for k in CLOTH_PARAMS if k in name)
            f.write(struct.pack("<4f", *CLOTH_PARAMS[kind]))
        f.write(struct.pack("<i", len(pieces)))
        for name, slot, flags, objs in pieces:
            wstr(f, name)
            f.write(struct.pack("<BB", slot, flags))
            hide = sorted({t for ob in objs for t in ob.get("hide", [])})
            f.write(struct.pack("<i", len(hide)))
            f.write(struct.pack("<%di" % len(hide), *hide))
            parts = [p for ob in objs for p in part_data(ob, names)]
            f.write(struct.pack("<i", len(parts)))
            for key, col, kind, pos, bi, bw, tris, anc in parts:
                wstr(f, key)
                f.write(struct.pack("<3f", *col))
                f.write(struct.pack("<B", kind))
                f.write(struct.pack("<ii", len(pos), len(tris)))
                for p in pos:
                    f.write(struct.pack("<3f", *p))
                for b in bi:
                    f.write(bytes(b))
                for w in bw:
                    f.write(struct.pack("<4f", *w))
                for t in tris:
                    f.write(struct.pack("<3i", *t))
                f.write(struct.pack("<%di" % len(anc), *anc))
    print("OUTFIT exported ->", path, os.path.getsize(path), "bytes")


# ---------------------------------------------------------------- build / live / look
def tuck(inner, outer, below, gap=0.0045):
    """Pushes inner's vertices (lower than `below`) that poke out through outer back under it (the shirt into the pants)."""
    me = outer.data
    ov = [v.co.copy() for v in me.vertices]
    tris = []
    for p in me.polygons:
        vs = list(p.vertices)
        for k in range(1, len(vs) - 1):
            tris.append((vs[0], vs[k], vs[k + 1]))
    bvh = BVHTree.FromPolygons(ov, tris)
    moved = 0
    for v in inner.data.vertices:
        if v.co.y > below:
            continue
        loc, n, _i, d = bvh.find_nearest(v.co)
        if loc is None or d > 0.05:
            continue
        depth = (v.co - loc).dot(n)            # > -gap: outside or too close under the cloth
        if depth > -gap:
            v.co = v.co - n * (depth + gap)
            moved += 1
    inner.data.update()
    return moved


def preview_body(body_ob, pieces):
    """OF_Body as the game draws it under the outfit: no trunks, no waistband, the covered skin left out."""
    hide = {t for _n, _s, _f, objs in pieces for ob in objs for t in ob.get("hide", [])}
    src = body_ob.data
    bm = bmesh.new()
    bm.from_mesh(src)
    bm.faces.ensure_lookup_table()
    body_faces = [f for f in bm.faces if f.material_index == 0]
    drop = [f for f in bm.faces if f.material_index != 0] + [body_faces[t] for t in hide]
    bmesh.ops.delete(bm, geom=drop, context="FACES_ONLY")
    me = bpy.data.meshes.new("OF_Body")
    bm.to_mesh(me)
    bm.free()
    for m in src.materials:
        me.materials.append(m)
    names = [g.name for g in body_ob.vertex_groups]
    body_ob.data = me
    for n in names:                       # the group names live with the mesh: give the new one the same list
        if n not in body_ob.vertex_groups:
            body_ob.vertex_groups.new(name=n)


def build():
    sc, rig, body_ob = setup()
    body = Body(body_ob)
    top = build_turtleneck(sc, rig, body)
    pants, sash = build_pants(sc, rig, body)
    shoes = build_shoes(sc, rig, body)
    print("OUTFIT tucked %d shirt vertices into the pants" % tuck(top, pants, WAIST_Y - 0.003))
    bones = cloth_bones(body, sash)
    add_cloth_bones_to_rig(rig, bones)
    loops = bpy.data.objects[sash["loops"]]
    pieces = [("Turtleneck", 0, 0, [top]), ("Kung Fu Pants", 1, 1, [pants, loops, sash]), ("Kung Fu Shoes", 2, 0, [shoes])]
    preview_body(body_ob, pieces)
    for name, _s, _f, objs in pieces:
        print("OUTFIT %-14s %6d verts  %6d hidden body tris" % (name, sum(len(o.data.vertices) for o in objs), len({t for o in objs for t in o.get("hide", [])})))
    return sc, pieces, bones


def save_scene_as_blend():
    sc = bpy.data.scenes[SCENE]
    os.makedirs(os.path.dirname(BLEND), exist_ok=True)
    bpy.data.libraries.write(BLEND, {sc}, fake_user=True, compress=True)
    print("OUTFIT saved ->", BLEND)


def live(save=True):
    """In the live Blender: build into the Outfits scene, save outfits.blend from it, export the .bytes."""
    sc, pieces, bones = build()
    if bpy.context.window:
        bpy.context.window.scene = sc
    if save:
        save_scene_as_blend()
        export(pieces, bones, os.path.join(OUT, MODEL + ".bytes"))
    return sc


POSES = {
    # bone: (x, y, z) degrees in the bone's local axes (Blender pose rotation, XYZ euler)
    "rest": {},
    "kick": {"RightUpperLeg": (-85, 0, 0), "RightLowerLeg": (60, 0, 0), "LeftUpperLeg": (10, 0, 0)},
    "stride": {"RightUpperLeg": (-35, 0, 0), "RightLowerLeg": (25, 0, 0), "LeftUpperLeg": (25, 0, 0), "LeftLowerLeg": (35, 0, 0),
               "RightUpperArm": (40, 0, 0), "LeftUpperArm": (-40, 0, 0)},
    "guard": {"RightUpperArm": (-60, 0, 30), "RightLowerArm": (0, 0, 100), "LeftUpperArm": (-60, 0, -30), "LeftLowerArm": (0, 0, -100),
              "Head": (0, 35, 0)},
}


def pose(name="rest"):
    rig = bpy.data.objects["OF_Rig"]
    rig.data.pose_position = "REST" if name == "rest" else "POSE"
    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0, 0, 0)
    for b, (x, y, z) in POSES.get(name, {}).items():
        pb = rig.pose.bones[b]
        pb.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))
    bpy.context.view_layer.update()


def cleanup():
    """Removes the Outfits scene and its objects from the live file (outfits.blend keeps them)."""
    sc = bpy.data.scenes.get(SCENE)
    if sc is None:
        return
    for ob in list(sc.collection.objects):
        data = ob.data
        bpy.data.objects.remove(ob)
        if isinstance(data, bpy.types.Mesh) and data.users == 0:
            bpy.data.meshes.remove(data)
        elif isinstance(data, bpy.types.Armature) and data.users == 0:
            bpy.data.armatures.remove(data)
    for name in ("Turtleneck", "KungFuPants", "Sash", "KungFuShoes", "KungFuSole"):
        m = bpy.data.materials.get(name)
        if m is not None and m.users == 0:
            bpy.data.materials.remove(m)
    if bpy.context.window and bpy.context.window.scene == sc:
        bpy.context.window.scene = next(s for s in bpy.data.scenes if s != sc)
    bpy.data.scenes.remove(sc)


def main():
    if "--" not in sys.argv:
        return
    args = sys.argv[sys.argv.index("--") + 1:]
    if not args or args[0] != "build":
        sys.exit("build   (run with ArtSource/Player/player.blend open: blender --background <player.blend> --python ...)")
    sc, pieces, bones = build()
    save_scene_as_blend()
    export(pieces, bones, os.path.join(OUT, MODEL + ".bytes"))


main()
