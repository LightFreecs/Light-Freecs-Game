"""docs/bench/item-bench.json + item-bench.html: the overhaul T6 quick inventory's moves on the game's body and solver.

    blender --background --python tools/attack_keys_blender.py -- check tech --dump <scratch>/tech.json
    blender --background --python tools/attack_keys_blender.py -- check hit --dump <scratch>/hit.json
    python tools/item_bench.py <scratch>/tech.json <scratch>/hit.json

The dumps hold every key exactly as the game reads them back from BasicMovesets.cs (TechniquePoses.BuildTechs, HitPoses.BuildHits).
The page is docs/bench/hit-bench.html (the same rig, solver and scene) with the T6 sequences and text: the Stamina Draught's drink
with its flask in the left fist (placed like VFX/PropVisual, lathed from tools/prop_blender.py's profile, shown between the item's
PropFrom and PropTo), the drink struck before the swallow (spilled), and the style swap's flourish.
"""
import ast
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BENCH = os.path.join(HERE, "..", "docs", "bench")
NAMES = {"drink": "Drink (Stamina Draught)", "flourish": "Style flourish", "flinchBody": "Flinch body"}
TECHS = ("drink", "flourish")
HITS = ("flinchBody",)


def prop_profile():
    """tools/prop_blender.py's PROFILE and colours (read as text: that file needs Blender to import)."""
    src = open(os.path.join(HERE, "prop_blender.py"), encoding="utf-8").read()
    prof = ast.literal_eval(re.search(r"^PROFILE = (\[.*?\])\n", src, re.S | re.M).group(1))
    cols = [ast.literal_eval(re.search(r"^%s = (\(.*?\))" % n, src, re.M).group(1)) for n in ("TONIC", "GLASS", "LABEL", "CORK")]
    return prof, cols


def data(tech_dump, hit_dump):
    out = {"moves": {}}
    for path, prefix, keep in ((tech_dump, "tech.", TECHS), (hit_dump, "hit.", HITS)):
        for move, keys in json.load(open(path, encoding="utf-8")).items():
            name = move[len(prefix):]
            if name not in keep:
                continue
            out["moves"][name] = {"Name": NAMES.get(name, name), "Length": keys[-1]["T"],
                                  "Keys": [{"T": k["T"], "Ease": k["Ease"], "Pose": k["Pose"]} for k in keys]}
    prof, cols = prop_profile()
    out["flask"] = {"profile": prof, "colours": cols}
    return out


TIMING = r'''// ================================================================== the game's timing (PlayerCombat.Items, Core/Gear.cs, Core/ItemBelt.cs)
// The Stamina Draught: UseTime 0.95 s (planted, no guard), the flask in the left fist from 0.08 to 0.8 s, the swallow (the effect:
// +60 stamina, Winded ends) at EffectAt 0.55 s. Struck before then (here at 0.3 s) the drink is spilled and the hit reaction takes
// over. A style swap plays the flourish (0.45 s, attacks held 0.35 s) and the new style's stance takes over from its last key.
const ITEM = { useTime: 0.95, propFrom: 0.08, propTo: 0.8, effectAt: 0.55 };
const XFADE = 0.08, REACT_OUT = 0.12;
const SEQS = [
  { id: "drink", label: "Stamina Draught: drink", parts: [["drink", 0.95]], prop: [0.08, 0.8], hit: 0.55, tag: "SWALLOW" },
  { id: "spilled", label: "Struck mid-drink (spilled)", parts: [["drink", 0.3], ["flinchBody", null]], prop: [0.08, 0.3] },
  { id: "flourish", label: "Style swap: flourish", parts: [["flourish", 0.45]] },
];
const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
const ui = { seq: "drink", view: "v-three", speed: 1, paused: false };
try { Object.assign(ui, JSON.parse(localStorage.getItem("item-bench-1") || "{}")); } catch (e) {}
ui.paused = false;
const save = () => { try { localStorage.setItem("item-bench-1", JSON.stringify({ seq: ui.seq, view: ui.view, speed: ui.speed })); } catch (e) {} };
const run = { t: 0 };
const GUARD_HOLD = 0.7;
const seqNow = () => SEQS.find(s => s.id === ui.seq) || SEQS[0];
// a part plays its move from the start for `dur` seconds (null = the whole move); a later part crossfades in from where the last stopped
const partDur = ([id, dur]) => dur == null ? DATA.moves[id].Length : dur;
const seqLength = s => s.parts.reduce((a, p) => a + partDur(p), 0);
function guardPose(s) { const k = DATA.moves[s.parts[0][0]].Keys; return k[0].Pose; }
function seqPose(s, t) {
  let start = 0, prev = guardPose(s);
  for (let i = 0; i < s.parts.length; i++) {
    const [id] = s.parts[i], m = DATA.moves[id], dur = partDur(s.parts[i]);
    if (t < start + dur || i === s.parts.length - 1) {
      const mt = clamp(t - start, 0, dur), last = i === s.parts.length - 1;
      let pose = sample(m, mt);
      if (i > 0) pose = lerpF(prev, pose, smoothstep(0, XFADE, mt));
      if (last && id === "flinchBody") pose = lerpF(guardPose(s), pose, 1 - smoothstep(m.Length - REACT_OUT, m.Length, mt));
      const prop = !!s.prop && t >= s.prop[0] && t <= s.prop[1];
      const tag = s.hit && Math.abs(t - s.hit) < 0.03 ? " · " + s.tag : i > 0 && mt < 0.05 ? " · HIT (spilled)" : "";
      return { pose, prop, label: t >= start + dur ? "Hold" : `${m.Name} · ${Math.round(t * 1000)} ms${tag}` };
    }
    prev = sample(m, dur);
    start += dur;
  }
  return { pose: guardPose(s), prop: false, label: "Hold" };
}
// the flask: VFX/PropVisual's hold in the left fist (25 % of the forearm past the wrist, the neck out of the thumb side tipped 0.35
// along the forearm), lathed from tools/prop_blender.py's profile, scaled by the forearm like the game
function buildFlask() {
  const hand = B.LeftHand, fb = rig.bindLocal[hand].clone(), forearm = Math.max(0.12, fb.length());
  const fore = fb.clone().normalize();
  const up = rig.bindLocal[B.LeftThumbProximal].clone(); up.sub(fore.clone().multiplyScalar(up.dot(fore))).normalize();
  const axis = up.clone().add(fore.clone().multiplyScalar(0.35)).normalize();
  const y = fore.clone().sub(axis.clone().multiplyScalar(fore.dot(axis))).normalize(), x = y.clone().cross(axis);
  const g = new THREE.Group();
  g.quaternion.setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, y, axis));
  g.position.copy(fore.clone().multiplyScalar(forearm * 0.25));
  g.scale.setScalar(forearm / 0.27);
  const P = DATA.flask.profile, C = DATA.flask.colours;
  // band k (between profile points k-1 and k) is in point k's material: one lathe per run of bands in the same material
  let a = 0;
  for (let k = 1; k < P.length; k++) {
    const mat = P[k][2];
    if (k + 1 < P.length && P[k + 1][2] === mat) continue;
    const seg = P.slice(a, k + 1);
    const geo = new THREE.LatheGeometry(seg.map(([z, r]) => new THREE.Vector2(Math.max(r, 1e-4), z)), 16);
    geo.rotateX(Math.PI / 2);   // the lathe's axis (y) onto the flask's z
    const c = new THREE.Color().setRGB(C[mat][0], C[mat][1], C[mat][2]);
    g.add(new THREE.Mesh(geo, toon(c)), new THREE.Mesh(geo, outline(INK, 0.004)));
    a = k;
  }
  g.visible = false;
  bones[hand].add(g);
  window.__flask = g;
}
'''

LIST = r'''  li(`<b>The hotbar</b> (overhaul T6): the loadout in the match: weapons 1 / 2, styles 1 / 2, items 1-3. PC: X or the mouse wheel = the other weapon, V = the other style, 4 / 5 / 6 = items (all rebindable in Settings → Key bindings). Gamepad: Select tap = the other weapon, Select held = a radial on the right stick (styles and items), let go to use. Touch: the WEAPON / STYLE / ITEM buttons.`);
  li(`<b>Weapon swap</b>: a 0.3 s draw: no attacks, no guard (you're open). Not during an attack, a wind-up or a stun.`);
  li(`<b>Style swap</b>: 4 s between swaps; the flourish (fist into the open palm, a small bow) holds attacks for 0.35 s, then the new style's stance takes over.`);
  li(`<b>Stamina Draught</b> (the one battle item for now): +60 stamina and Winded ends, at the swallow (0.55 s into a 0.95 s drink). 2 per life (refilled at every respawn), 15 s apart. You're planted and can't guard while you drink; struck before the swallow, it's spilled (the charge is gone).`);
'''

NUMBERS = r'''function fillNumbers() {
  const M = DATA.moves;
  const ids = ["drink", "flourish"];
  const cell = (txt, bad) => `<td class="num${bad ? " bad" : ""}">${txt}</td>`;
  document.getElementById("numbers").innerHTML = `<thead><tr><th>Move</th><th class="num">Length</th><th class="num">Arm twist</th><th class="num">Elbow pop</th><th class="num">Torso room</th></tr></thead><tbody>` +
    ids.map(id => { const r = measureMove(M[id]); return `<tr><td>${M[id].Name}</td>${cell(M[id].Length.toFixed(2) + " s")}${cell(r.roll.toFixed(0) + "°", r.roll > 100)}${cell(r.pop.toFixed(1) + " cm", r.pop > 2)}${cell(r.room.toFixed(0) + " cm", r.room < 15)}</tr>`; }).join("") + `</tbody>`;
}
'''


def page():
    s = open(os.path.join(BENCH, "hit-bench.html"), encoding="utf-8").read()

    def sub(a, b, count=1):
        nonlocal s
        assert s.count(a) >= 1, a[:80]
        s = s.replace(a, b, count)

    def cut(start, end, new):
        nonlocal s
        i = s.index(start)
        j = s.index(end, i)
        s = s[:i] + new + s[j:]

    sub("<title>Hit Reaction Bench</title>", "<title>Quick Inventory Bench</title>")
    sub("<h1>Hit Reaction Bench</h1>", "<h1>Quick Inventory Bench</h1>")
    sub('aria-label="Play the chosen reaction again from the start"', 'aria-label="Play the chosen move again from the start"')
    cut('<p class="lede">', "</p>", '<p class="lede">The overhaul T6 quick inventory\'s moves on the game\'s own body and solver, keyed in Blender and played at the game\'s timing: the Stamina Draught\'s drink with its flask in the fist, the drink struck before the swallow, and the style swap\'s flourish')
    sub("<h2>Reaction</h2>", "<h2>Move</h2>")
    sub("3D view of the fighter playing a hit reaction.", "3D view of the fighter playing the chosen move.")
    sub('<button data-v="v-front" aria-pressed="false">Attacker\'s view</button>', '<button data-v="v-front" aria-pressed="false">Front</button>')
    sub('aria-label="Which reaction plays"', 'aria-label="Which move plays"')
    sub("<h2>When the game plays them</h2>", "<h2>How they work in the game</h2>")
    cut('<p class="status" style="margin-top:8px">Every 1/600 s', "</p>",
        '<p class="status" style="margin-top:8px">Every 1/600 s of each move. Arm twist: the worst roll of an upper arm about itself. Elbow pop: how far an elbow jumps beyond its wrist\'s move in one step (a flip in the solver). Torso room: the closest an elbow or wrist comes to the line from the hips to the neck. In Blender the flask\'s lip sits on the Toon Head\'s mouth (0 mm) through the gulp, its neck within 7° of the aimed tilt')
    cut('<p class="status">The game plays these over', "</p>",
        '<p class="status">The game plays the drink whole (legs too: you\'re planted) and the flourish on the upper body while moving, like a strike. Here everything plays in place, with a stand-in head (the game\'s Toon Head mouth is a little lower and further forward), so the head and hair still need a look in the game')
    cut("// ================================================================== the game's timing", "// ================================================================== posing", TIMING + "\n")
    cut("  li(`<b>Flinch high</b>", "}\nfunction syncUI()", LIST)
    cut("function fillNumbers() {", "\n// ================================================================== go", NUMBERS)
    sub("const { pose, label } = seqPose(s, run.t);\n    poseFighter(pose);",
        "const { pose, label, prop } = seqPose(s, run.t);\n    poseFighter(pose);\n    if (window.__flask) window.__flask.visible = prop;")
    sub("  buildFighter(body);\n", "  buildFighter(body);\n  buildFlask();\n")
    sub('fetch("hit-bench.json")', 'fetch("item-bench.json")')
    sub('throw new Error("hit-bench.json not found")', 'throw new Error("item-bench.json not found")')
    sub("window.__hits = {", "window.__items = { fillNumbers, ")
    sub("// The rig, pose blending, solver, scene and fighter below are the Sword Bench's",
        "// Built by tools/item_bench.py from the Hit Reaction Bench (docs/bench/hit-bench.html). Its rig, pose blending, solver, scene and fighter are the Sword Bench's")
    return s


def main(tech_dump, hit_dump):
    d = data(tech_dump, hit_dump)
    json.dump(d, open(os.path.join(BENCH, "item-bench.json"), "w", encoding="utf-8"), separators=(",", ":"))
    open(os.path.join(BENCH, "item-bench.html"), "w", encoding="utf-8", newline="\n").write(page())
    print({n: len(m["Keys"]) for n, m in d["moves"].items()}, "flask profile", len(d["flask"]["profile"]))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
