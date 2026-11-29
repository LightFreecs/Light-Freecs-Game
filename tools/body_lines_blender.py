"""The fighter's anatomy line art, drawn in Blender on the base mesh (2026-11-29).

Strokes (collarbones, pecs, abs, knees, spine, shoulder blades...) live in ArtSource/Player/body_lines.json, in the base
mesh's own metres (the game's coordinates: +Y up, +Z forward), in three flat projections of the body:

    front  (|x|, y)   seen from the front; the body is symmetric, so one side draws both
    back   (|x|, y)   seen from behind
    side   (z, y)     seen from the side, torso only (the game keeps it off the arms)

each stroke a list of [a, y, half_width] control points (a smooth curve runs through them; the width tapers between them).
The bake turns them into signed distances (R front, G back, B side) in Assets/_Project/Resources/Bodies/BodyLines.bytes
('LBL1', 4 floats: 1/width, 1/height, side z offset, SDF range; then the PNG), which LightMMORPG/ToonLit draws through
mesh uv4 (BodyLineArt.cs, ProceduralCharacterBuilder: each body vertex keeps its base-mesh position, so the strokes stay
on the same skin whatever the sliders and the pose do).

    blender --background --python tools/body_lines_blender.py -- bake

In the live Blender (blender MCP) with ArtSource/Player/player.blend open, without saving it:
    ns = {}; exec(open(r"<repo>/tools/body_lines_blender.py", encoding="utf-8").read(), ns); ns["live"]()
bakes, then shows the lines on a linked copy of PlayerBody ("BodyLinesPreview", skinned by PlayerRig, so posing the rig
bends them like the game), with the same projection and weights as the shader. ns["curves"]() lays the strokes out as
editable curves (collection "BodyLines": front strokes on a plane in front of the body, back behind, side to its right;
edit them in the orthographic views), ns["save"]() writes the curves back to the JSON, ns["cleanup"]() removes it all.
"""
import json
import math
import os
import struct
import sys
import zlib

try:
    HERE = os.path.dirname(os.path.abspath(__file__))
    REPO = os.path.abspath(os.path.join(HERE, ".."))
    if not os.path.isfile(os.path.join(REPO, "CLAUDE.md")):
        raise NameError
except NameError:
    REPO = r"D:\Big Projects\LightFreecs Game"
JSON = os.path.join(REPO, "ArtSource", "Player", "body_lines.json")
OUT = os.path.join(REPO, "Assets", "_Project", "Resources", "Bodies", "BodyLines.bytes")

# map rect (base-mesh metres): |x| or z + SIDE_OFF across, y up; the body spans |x| <= 0.645, y 0..2.03, z -0.155..0.19
W, H, SIDE_OFF = 0.66, 2.06, 0.20
RES_W, RES_H = 512, 1600          # ~1.3 mm texels
RANGE = 0.01                      # signed distance stored over +-10 mm (the game grows far strokes into it)
CHANNELS = ("front", "back", "side")


# ---------------------------------------------------------------- strokes

def load_strokes(path=JSON):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def smooth(points, sub=10):
    """Catmull-Rom through the control points (x, y, half width), ends held."""
    if len(points) < 3:
        return [tuple(p) for p in points]
    P = [points[0]] + list(points) + [points[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for s in range(sub):
            t = s / sub
            t2, t3 = t * t, t * t * t
            out.append(tuple(0.5 * (2 * p1[k] + (-p0[k] + p2[k]) * t + (2 * p0[k] - 5 * p1[k] + 4 * p2[k] - p3[k]) * t2
                                    + (-p0[k] + 3 * p1[k] - 3 * p2[k] + p3[k]) * t3) for k in range(3)))
    out.append(tuple(points[-1]))
    return out


def sdf(strokes, offset_a=0.0):
    """Signed distance (metres, < 0 inside) to the tapered strokes over the map grid (row 0 = y 0)."""
    import numpy as np
    d = np.full((RES_H, RES_W), RANGE, dtype=np.float64)
    ga = (np.arange(RES_W) + 0.5) * (W / RES_W)
    gy = (np.arange(RES_H) + 0.5) * (H / RES_H)
    for st in strokes:
        pts = smooth(st["pts"])
        for (ax, ay, ah), (bx, by, bh) in zip(pts, pts[1:]):
            ax += offset_a; bx += offset_a
            m = max(ah, bh) + RANGE
            i0, i1 = np.searchsorted(ga, min(ax, bx) - m), np.searchsorted(ga, max(ax, bx) + m)
            j0, j1 = np.searchsorted(gy, min(ay, by) - m), np.searchsorted(gy, max(ay, by) + m)
            if i0 >= i1 or j0 >= j1:
                continue
            X, Y = np.meshgrid(ga[i0:i1], gy[j0:j1])
            ex, ey = bx - ax, by - ay
            L2 = max(ex * ex + ey * ey, 1e-12)
            t = np.clip(((X - ax) * ex + (Y - ay) * ey) / L2, 0.0, 1.0)
            dist = np.hypot(X - (ax + t * ex), Y - (ay + t * ey)) - (ah + (bh - ah) * t)
            d[j0:j1, i0:i1] = np.minimum(d[j0:j1, i0:i1], dist)
    return d


def png_rgba(rows_rgba, w, h):
    """Minimal PNG writer (8-bit RGBA), rows top to bottom as bytes."""
    raw = b"".join(b"\x00" + r for r in rows_rgba)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def bake(path=JSON, out=OUT, png_copy=None):
    import numpy as np
    s = load_strokes(path)
    chans = [sdf(s.get("front", [])), sdf(s.get("back", [])), sdf(s.get("side", []), SIDE_OFF)]
    img = np.empty((RES_H, RES_W, 4), dtype=np.uint8)
    for c, d in enumerate(chans):
        img[:, :, c] = np.clip(np.round((0.5 + 0.5 * d / RANGE) * 255.0), 0, 255).astype(np.uint8)
    img[:, :, 3] = 255
    img = img[::-1]   # PNG rows run top down; the texture's v = 0 is y = 0
    png = png_rgba([img[r].tobytes() for r in range(RES_H)], RES_W, RES_H)
    data = b"LBL1" + struct.pack("<4f", 1.0 / W, 1.0 / H, SIDE_OFF, RANGE) + png
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "wb") as f:
        f.write(data)
    if png_copy:
        with open(png_copy, "wb") as f:
            f.write(png)
    n = sum(len(s.get(k, [])) for k in CHANNELS)
    print("BODY LINES baked: %d strokes -> %s (%d bytes)" % (n, out, len(data)))
    return png


# ---------------------------------------------------------------- live preview (Blender)

PREVIEW = "BodyLinesPreview"
MAT = "BodyLinesPreview"
COLL = "BodyLines"


def _bpy():
    import bpy
    return bpy


def _tag_attributes(me):
    """Rest position, rest normal and arm weight per vertex (what the game passes in uv4 / uv3)."""
    bpy = _bpy()
    for n, t in (("LinePos", "FLOAT_VECTOR"), ("BindNrm", "FLOAT_VECTOR"), ("LineArm", "FLOAT")):
        if n in me.attributes:
            me.attributes.remove(me.attributes[n])
        me.attributes.new(n, t, "POINT")
    obj = bpy.data.objects["PlayerBody"]
    arm_groups = {g.index for g in obj.vertex_groups
                  if any(k in g.name for k in ("UpperArm", "LowerArm", "Hand", "Thumb", "Index", "Middle", "Ring", "Little"))}
    pos, nrm, arm = me.attributes["LinePos"].data, me.attributes["BindNrm"].data, me.attributes["LineArm"].data
    for v in me.vertices:
        pos[v.index].vector = v.co
        nrm[v.index].vector = v.normal
        tot = sum(g.weight for g in v.groups)
        a = sum(g.weight for g in v.groups if g.group in arm_groups)
        arm[v.index].value = a / tot if tot > 0 else 0.0


def _node(nt, kind, loc, **inputs):
    n = nt.nodes.new(kind)
    n.location = loc
    return n


def _math(nt, op, a, b=None, loc=(0, 0), clamp=False):
    n = nt.nodes.new("ShaderNodeMath")
    n.operation = op
    n.location = loc
    n.use_clamp = clamp
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            n.inputs[i].default_value = v
        else:
            nt.links.new(v, n.inputs[i])
    return n.outputs[0]


def _maprange(nt, v, f0, f1, loc, smooth_step=True):
    n = nt.nodes.new("ShaderNodeMapRange")
    n.location = loc
    n.interpolation_type = "SMOOTHSTEP" if smooth_step else "LINEAR"
    n.clamp = True
    nt.links.new(v, n.inputs[0])
    n.inputs[1].default_value, n.inputs[2].default_value = f0, f1
    n.inputs[3].default_value, n.inputs[4].default_value = 0.0, 1.0
    return n.outputs[0]


def _preview_material(img):
    """The shader's line art in nodes: same projections, weights and SDF edge (ToonLit.AnatomyLines)."""
    bpy = _bpy()
    m = bpy.data.materials.get(MAT) or bpy.data.materials.new(MAT)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = _node(nt, "ShaderNodeOutputMaterial", (1600, 0))
    pos = _node(nt, "ShaderNodeAttribute", (-1400, 200)); pos.attribute_name = "LinePos"
    nrm = _node(nt, "ShaderNodeAttribute", (-1400, -300)); nrm.attribute_name = "BindNrm"
    arm = _node(nt, "ShaderNodeAttribute", (-1400, -600)); arm.attribute_name = "LineArm"
    sp = _node(nt, "ShaderNodeSeparateXYZ", (-1200, 200)); nt.links.new(pos.outputs["Vector"], sp.inputs[0])
    sn = _node(nt, "ShaderNodeSeparateXYZ", (-1200, -300)); nt.links.new(nrm.outputs["Vector"], sn.inputs[0])
    ax = _math(nt, "ABSOLUTE", sp.outputs[0], loc=(-1000, 300))
    u_f = _math(nt, "MULTIPLY", ax, 1.0 / W, loc=(-850, 300))
    v_ = _math(nt, "MULTIPLY", sp.outputs[1], 1.0 / H, loc=(-850, 150))
    u_s = _math(nt, "MULTIPLY", _math(nt, "ADD", sp.outputs[2], SIDE_OFF, loc=(-1000, 0)), 1.0 / W, loc=(-850, 0))
    tex = []
    for k, u in enumerate((u_f, u_s)):
        c = _node(nt, "ShaderNodeCombineXYZ", (-650, 250 - 300 * k))
        nt.links.new(u, c.inputs[0]); nt.links.new(v_, c.inputs[1])
        t = _node(nt, "ShaderNodeTexImage", (-450, 250 - 300 * k))
        t.image = img; t.interpolation = "Linear"; t.extension = "EXTEND"
        nt.links.new(c.outputs[0], t.inputs[0])
        s = _node(nt, "ShaderNodeSeparateColor", (-150, 250 - 300 * k)); nt.links.new(t.outputs["Color"], s.inputs[0])
        tex.append(s)
    # ink per channel: the SDF edge at 0.5 (a third of a millimetre of anti-aliasing)
    ink_f = _maprange(nt, tex[0].outputs[0], 0.5, 0.47, (50, 400), False)
    ink_b = _maprange(nt, tex[0].outputs[1], 0.5, 0.47, (50, 200), False)
    ink_s = _maprange(nt, tex[1].outputs[2], 0.5, 0.47, (50, 0), False)
    wf = _maprange(nt, sn.outputs[2], 0.1, 0.45, (50, -250))
    wb = _maprange(nt, _math(nt, "MULTIPLY", sn.outputs[2], -1.0, loc=(-150, -400)), 0.1, 0.45, (50, -450))
    ws = _math(nt, "MULTIPLY", _maprange(nt, _math(nt, "ABSOLUTE", sn.outputs[0], loc=(-150, -650)), 0.35, 0.75, (50, -650)),
               _math(nt, "SUBTRACT", 1.0, arm.outputs["Fac"], loc=(50, -850), clamp=True), loc=(250, -700))
    ink = _math(nt, "MAXIMUM", _math(nt, "MULTIPLY", ink_f, wf, loc=(300, 300)), _math(nt, "MULTIPLY", ink_b, wb, loc=(300, 100)),
                loc=(500, 200))
    ink = _math(nt, "MAXIMUM", ink, _math(nt, "MULTIPLY", ink_s, ws, loc=(500, -100)), loc=(700, 100))
    ink = _math(nt, "MULTIPLY", ink, 0.9, loc=(900, 100))
    skin = _node(nt, "ShaderNodeBsdfDiffuse", (900, -150)); skin.inputs["Color"].default_value = (1.0, 0.8, 0.72, 1)
    line = _node(nt, "ShaderNodeEmission", (900, -350)); line.inputs["Color"].default_value = (0.4 ** 2.2, 0.19 ** 2.2, 0.16 ** 2.2, 1)
    mix = _node(nt, "ShaderNodeMixShader", (1300, 0))
    nt.links.new(ink, mix.inputs[0]); nt.links.new(skin.outputs[0], mix.inputs[1]); nt.links.new(line.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    return m


def live(path=JSON):
    """Bake, then show the lines on a linked copy of PlayerBody (rest pose; pose PlayerRig to see them bend)."""
    bpy = _bpy()
    tmp = os.path.join(bpy.app.tempdir or os.path.dirname(OUT), "body_lines_sdf.png")
    bake(path, OUT, tmp)
    body = bpy.data.objects["PlayerBody"]
    _tag_attributes(body.data)
    img = bpy.data.images.get("BodyLinesSDF")
    if img is None:
        img = bpy.data.images.load(tmp)
        img.name = "BodyLinesSDF"
    else:
        img.filepath = tmp
        img.reload()
    img.colorspace_settings.name = "Non-Color"
    prev = bpy.data.objects.get(PREVIEW)
    if prev is None:
        prev = body.copy()   # linked copy: same mesh, its own (object-linked) material on the skin slot
        prev.name = PREVIEW
        for c in body.users_collection:
            c.objects.link(prev)
    prev.material_slots[0].link = "OBJECT"
    prev.material_slots[0].material = _preview_material(img)
    body.hide_viewport = True
    body.hide_render = True
    prev.hide_viewport = False
    return prev


# ---------------------------------------------------------------- editable curves

PLANE = {"front": 0.35, "back": -0.35, "side": 0.75}


def _to_world(ch, a, y):
    """Stroke point -> a point on that channel's layout plane in game coordinates (front / back: the body's right side)."""
    if ch == "front":
        return (a, y, PLANE["front"])
    if ch == "back":
        return (a, y, PLANE["back"])
    return (PLANE["side"], y, a)


def curves(path=JSON):
    """The strokes as poly curves (radius = half width) in collection BodyLines, under PlayerRig's display turn."""
    bpy = _bpy()
    s = load_strokes(path)
    coll = bpy.data.collections.get(COLL) or bpy.data.collections.new(COLL)
    if coll.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(coll)
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    rig = bpy.data.objects["PlayerRig"]
    for ch in CHANNELS:
        for i, st in enumerate(s.get(ch, [])):
            cu = bpy.data.curves.new("%s.%s" % (ch, st.get("name", i)), "CURVE")
            cu.dimensions = "3D"
            cu.bevel_depth = 0.001
            sp = cu.splines.new("POLY")
            sp.points.add(len(st["pts"]) - 1)
            for p, (a, y, hw) in zip(sp.points, st["pts"]):
                p.co = (*_to_world(ch, a, y), 1.0)
                p.radius = hw / 0.001
            o = bpy.data.objects.new(cu.name, cu)
            o.matrix_world = rig.matrix_world   # the rig's display turn (game coordinates inside)
            o["channel"] = ch
            o["stroke"] = st.get("name", str(i))
            coll.objects.link(o)


def save(path=JSON):
    """Curves in BodyLines -> the JSON (order by channel, then name)."""
    bpy = _bpy()
    coll = bpy.data.collections[COLL]
    out = {ch: [] for ch in CHANNELS}
    for o in sorted(coll.objects, key=lambda o: o.name):
        ch = o.get("channel")
        if ch not in out or not o.data.splines:
            continue
        pts = []
        for p in o.data.splines[0].points:
            x, y, z = p.co[0], p.co[1], p.co[2]
            a = z if ch == "side" else abs(x)
            pts.append([round(a, 4), round(y, 4), round(p.radius * 0.001, 5)])
        out[ch].append({"name": o["stroke"], "pts": pts})
    with open(path, "w", encoding="utf-8") as f:
        json.dump(out, f, indent=1)
    print("BODY LINES saved", path)


def cleanup():
    bpy = _bpy()
    prev = bpy.data.objects.get(PREVIEW)
    if prev is not None:
        bpy.data.objects.remove(prev, do_unlink=True)
    coll = bpy.data.collections.get(COLL)
    if coll is not None:
        for o in list(coll.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.collections.remove(coll)
    for n in (MAT,):
        if n in bpy.data.materials:
            bpy.data.materials.remove(bpy.data.materials[n])
    if "BodyLinesSDF" in bpy.data.images:
        bpy.data.images.remove(bpy.data.images["BodyLinesSDF"])
    body = bpy.data.objects["PlayerBody"]
    for n in ("LinePos", "BindNrm", "LineArm"):
        if n in body.data.attributes:
            body.data.attributes.remove(body.data.attributes[n])
    body.hide_viewport = False
    body.hide_render = False


if __name__ == "__main__" and "--" in sys.argv:
    args = sys.argv[sys.argv.index("--") + 1:]
    if args and args[0] == "bake":
        bake()
    else:
        print(__doc__)
