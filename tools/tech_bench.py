"""docs/bench/tech-bench.json + tech-bench.html: the overhaul T3 techniques on the game's body and solver.

    blender --background --python tools/attack_keys_blender.py -- check tech --dump <scratch>/tech.json
    blender --background --python tools/attack_keys_blender.py -- check hit --dump <scratch>/hit.json
    python tools/tech_bench.py <scratch>/tech.json <scratch>/hit.json

The dumps hold every key exactly as the game reads them back from BasicMovesets.cs (TechniquePoses.BuildTechs, HitPoses.BuildHits).
The page is docs/bench/hit-bench.html (the same rig, solver and scene) with the sword bench's blade, the techniques' sequences and text.
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BENCH = os.path.join(HERE, "..", "docs", "bench")
NAMES = {"sweep": "Sweep kick", "swordSweep": "Sweeping slash", "spike": "Axe-handle spike", "swordSpike": "Downward cleave",
         "clash": "Clash (bounced off)", "spinOut": "Spin-out (swept off the feet)", "knockdown": "Knockdown (on the back)",
         "getUp": "Get up", "tech": "Tech (flip up)"}
HITS = ("clash", "spinOut", "knockdown", "getUp", "tech")


def data(tech_dump, hit_dump):
    out = {"moves": {}}
    for path, prefix, keep in ((tech_dump, "tech.", None), (hit_dump, "hit.", HITS)):
        for move, keys in json.load(open(path, encoding="utf-8")).items():
            name = move[len(prefix):]
            if keep and name not in keep:
                continue
            out["moves"][name] = {"Name": NAMES.get(name, name), "Length": keys[-1]["T"],
                                  "Keys": [{"T": k["T"], "Ease": k["Ease"], "Pose": k["Pose"]} for k in keys]}
    return out


SWORD = r'''
// ================================================================== the sword (VFX/SwordVisual.Build, the Sword Bench's copy): in the right fist, on the thumb side,
// tipped 0.35 along the forearm, the flat facing the palm. Built in the hand's own frame from the bind pose, so it rides the hand.
const TILT = 0.35;
let swordGroup = null, swordLocal = null;
function swordFrame() {
  const fb = rig.bindLocal[B.RightHand].clone(), forearm = Math.max(0.12, fb.length()); fb.normalize();
  const up = rig.bindLocal[B.RightThumbProximal].clone(); up.sub(fb.clone().multiplyScalar(up.dot(fb))).normalize();
  const axis = up.clone().add(fb.clone().multiplyScalar(TILT)).normalize();
  const y = fb.clone().sub(axis.clone().multiplyScalar(fb.dot(axis))).normalize(), x = y.clone().cross(axis);
  const k = forearm / 0.27;
  return { root: fb.clone().multiplyScalar(forearm * 0.25), q: new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, y, axis)), k, start: 0.11 * k, len: 0.95 * k };
}
function buildSword() {
  swordLocal = swordFrame();
  const { k, start, len } = swordLocal;
  swordGroup = new THREE.Group();
  swordGroup.position.copy(swordLocal.root); swordGroup.quaternion.copy(swordLocal.q);
  const box = (sx, sy, sz, z, mat) => { const m = new THREE.Mesh(new THREE.BoxGeometry(sx, sy, sz), mat); m.position.z = z; swordGroup.add(m); return m; };
  box(0.035 * k, 0.035 * k, 0.2 * k, -0.02 * k, toon(0x1a1a24));
  box(0.035 * k, 0.2 * k, 0.04 * k, 0.09 * k, toon(0x1a1a24));
  box(0.012 * k, 0.055 * k, len, start + len / 2, toon(0xd2dbea));
  box(0.045 * k, 0.11 * k, len * 1.04, start + len / 2, new THREE.MeshBasicMaterial({ color: 0x66aaff, transparent: true, opacity: 0.35, depthWrite: false, blending: THREE.AdditiveBlending }));
  bones[B.RightHand].add(swordGroup);
}
// the blade's tip in attack space (the solver's current pose; the root offset and turn applied)
function bladeTip(P) {
  const hand = rig.modelPos(B.RightHand), q = rig.model[B.RightHand], s = swordLocal;
  const qs = mul(q, s.q), tip = hand.add(rot(q, s.root)).add(rot(qs, V(0, 0, s.start + s.len)));
  return rot(rootQ(P), tip).add(V(...P.root.p));
}
'''

TIMING = r'''// ================================================================== the game's timing (PlayerCombat techniques, PlayerProceduralAnimator, CombatConstants)
// The techniques play at their keyed pace (TechniquePoses): the sweeps hit at 0.38 s, the spikes at 0.18 s. The victim's side: the spin-out
// (0.55 s, held while in the air), KnockdownTime 0.8 + GetUpTime 0.6, TechTime 0.5; the clash recoil 0.42 s (0.65 s after a big clash).
const REACT_OUT = 0.12, WIND_IN = 0.3, WIND_OUT = 0.12;
const SEQS = [
  { id: "sweep", label: "Sweep kick", parts: [["sweep", 0.84]], hit: 0.38 },
  { id: "swordSweep", label: "Sweeping slash", parts: [["swordSweep", 0.86]], sword: true, hit: 0.38 },
  { id: "swept", label: "Swept → spin-out → knockdown", parts: [["spinOut", 0.55], ["knockdown", 0.8], ["getUp", 0.6]] },
  { id: "spike", label: "Air spike", parts: [["spike", 0.56]], hit: 0.18 },
  { id: "swordSpike", label: "Downward cleave", parts: [["swordSpike", 0.56]], sword: true, hit: 0.18 },
  { id: "spiked", label: "Spiked → bounce → tech", parts: [["spinOut", 0.55], ["tech", 0.5]] },
  { id: "clash", label: "Clash", parts: [["clash", 0.42]] },
  { id: "clashBig", label: "Big clash", parts: [["clash", 0.65]] },
];
const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
const ui = { seq: "sweep", view: "v-three", speed: 1, paused: false };
try { Object.assign(ui, JSON.parse(localStorage.getItem("tech-bench-1") || "{}")); } catch (e) {}
ui.paused = false;
const save = () => { try { localStorage.setItem("tech-bench-1", JSON.stringify({ seq: ui.seq, view: ui.view, speed: ui.speed })); } catch (e) {} };
const run = { t: 0 };   // time since the move started; it replays after a breath in the guard
const GUARD_HOLD = 0.7;
const seqNow = () => SEQS.find(s => s.id === ui.seq) || SEQS[0];
const seqLength = s => s.parts.reduce((a, [, d]) => a + d, 0);
// the guard the sequence starts and ends in: its last move's last key (the sword's guard for the sword moves)
function guardPose(s) { const k = DATA.moves[s.parts[s.parts.length - 1][0]].Keys; return k[k.length - 1].Pose; }
// the pose at time t of a sequence, and what to call it
function seqPose(s, t) {
  const G = guardPose(s);
  let start = 0;
  for (let i = 0; i < s.parts.length; i++) {
    const [id, dur] = s.parts[i], m = DATA.moves[id];
    if (t < start + dur || i === s.parts.length - 1) {
      const u = clamp((t - start) / dur, 0, 1), mt = u * m.Length, last = i === s.parts.length - 1;
      const w = last && !s.hit ? 1 - smoothstep(m.Length - REACT_OUT * (m.Length / dur), m.Length, mt) : 1;
      const tag = s.hit && Math.abs(mt - s.hit) < 0.02 ? " · HIT" : "";
      return { pose: lerpF(G, sample(m, mt), w), label: t >= start + dur ? "Guard" : `${m.Name} · ${Math.round((t - start) * 1000)} ms${tag}` };
    }
    start += dur;
  }
  return { pose: G, label: "Guard" };
}
'''

LIST = r'''  li(`<b>Sweep</b> (Heavy while holding Block, on the ground): a readable 0.26 s wind-up, the hit at 0.38 s. x3 guard damage and it goes under the guard: a standing or blocking fighter is knocked off their feet (spin-out, then the knockdown). Only grounded fighters are swept: a jump beats it, a dash's first 0.15 s slips it. 16 stamina, the heavy's cooldown; the sweeper's guard is down for the whole move.`);
  li(`<b>Sweep kick</b> (fists): a squat on the front foot, hands down, the back leg swung round flat along the floor. No clip shows a sweep kick; it does the SAO sweep's job.`);
  li(`<b>Sweeping slash</b> (sword): traced from SAO 0:21.5-0:24.0, the Gleam Eyes bent forward with the blade drawn back low, one wide flat arc at knee height across the front; 0:24-0:26.6 the players under it are laid out and sent spinning.`);
  li(`<b>Air chase</b>: the pursuit dash after a launch climbs to the victim in the air, then hangs a moment.`);
  li(`<b>Air spike</b> (Heavy in the air, not flying): a double axe-handle (fists) or a downward cleave (sword), hit at 0.18 s. Drives an airborne fighter down; they bounce off the ground once, then land in the knockdown, or tech with Dash. 14 stamina. A design: no clip shows a spike (DBZ 0:49.48 is a mid-air collision).`);
  li(`<b>Clash</b> (DBZ 0:03.50-0:05.07 the fists pressed together, the flash; 0:49.48 the mid-air collision; SAO 1:41.47; Naruto 0:30): a blow landing while the other fighter's own blow lands within 0.1 s, facing each other: nothing lands, both bounce apart (0.25 s stun, 0.1 s hit-stop). Heavy on heavy is the big clash (0.4 s stun, 0.25 s hit-stop, a bigger flash).`);
  li(`<b>Feint</b> (Block during a heavy's wind-up): the wind-up eases back to the guard for 8 stamina. No pose of its own.`);
'''

NUMBERS = r'''function fillNumbers() {
  const M = DATA.moves;
  const ids = ["sweep", "swordSweep", "spike", "swordSpike", "clash"];
  const cell = (txt, bad) => `<td class="num${bad ? " bad" : ""}">${txt}</td>`;
  document.getElementById("numbers").innerHTML = `<thead><tr><th>Move</th><th class="num">Length</th><th class="num">Arm twist</th><th class="num">Elbow pop</th><th class="num">Torso room</th><th class="num">Strike height</th></tr></thead><tbody>` +
    ids.map(id => {
      const r = measureMove(M[id]), s = SEQS.find(q => q.parts[0][0] === id && q.hit);
      let h = "–";
      if (s) {
        const P = solveAt(M[id], s.hit);
        if (s.sword) h = (bladeTip(P).y * 100).toFixed(0) + " cm (tip)";
        else { const L = id === "sweep" ? P.legR.t : P.armR.t; h = (L[1] * 100).toFixed(0) + " cm"; }
      }
      return `<tr><td>${M[id].Name}</td>${cell(M[id].Length.toFixed(2) + " s")}${cell(r.roll.toFixed(0) + "°", r.roll > 100)}${cell(r.pop.toFixed(1) + " cm", r.pop > 3)}${cell(r.room.toFixed(0) + " cm", r.room < 15)}${cell(h)}</tr>`;
    }).join("") + `</tbody>`;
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

    sub("<title>Hit Reaction Bench</title>", "<title>Technique Bench</title>")
    sub("<h1>Hit Reaction Bench</h1>", "<h1>Technique Bench</h1>")
    sub('aria-label="Play the chosen reaction again from the start"', 'aria-label="Play the chosen move again from the start"')
    cut('<p class="lede">', "</p>", '<p class="lede">The overhaul T3 techniques on the game\'s own body and solver, keyed in Blender and played at the game\'s timing: the sweep (fists and sword), the air spike (fists and sword) and the clash recoil, with the reactions they put the other fighter in')
    sub("<h2>Reaction</h2>", "<h2>Move</h2>")
    sub('aria-label="Which reaction plays"', 'aria-label="Which move plays"')
    sub("<h2>When the game plays them</h2>", "<h2>How they work in the game</h2>")
    cut('<p class="status" style="margin-top:8px">Every 1/600 s', "</p>",
        '<p class="status" style="margin-top:8px">Every 1/600 s of each move. Arm twist: the worst roll of an upper arm about itself. Elbow pop: how far an elbow jumps beyond its wrist\'s move in one step (a flip in the solver). Torso room: the closest an elbow or wrist comes to the line from the hips to the neck. Strike height: the striking foot / fist / blade tip at the hit, above the floor')
    cut('<p class="status">The game plays these over', "</p>",
        '<p class="status">The game plays the techniques with their own legs (the sweep kick\'s leg along the floor, the spike\'s tucked knees), the reactions over the walk / run base pose turned towards the blow. Here everything plays in place; the air spike\'s fall and the sweep\'s launch are the motor\'s. The bench uses a stand-in head and the placeholder blade, so the Toon Head, hair and a real sword still need a look in the game')
    sub("function syncBones() {", SWORD.strip() + "\nfunction syncBones() {")
    cut("// ================================================================== the game's timing", "// ================================================================== posing", TIMING + "\n")
    cut("  li(`<b>Flinch high</b>", "}\nfunction syncUI()", LIST)
    cut("function fillNumbers() {", "\n// ================================================================== go", NUMBERS)
    sub("    poseFighter(pose);\n", "    poseFighter(pose);\n    if (swordGroup) swordGroup.visible = !!s.sword;\n")
    sub('fetch("hit-bench.json")', 'fetch("tech-bench.json")')
    sub('throw new Error("hit-bench.json not found")', 'throw new Error("tech-bench.json not found")')
    sub("  buildFighter(body);\n", "  buildFighter(body);\n  buildSword();\n")
    sub("window.__hits = {", "window.__tech = { bladeTip, fillNumbers, ")
    sub("// The rig, pose blending, solver, scene and fighter below are the Sword Bench's",
        "// Built by tools/tech_bench.py from the Hit Reaction Bench (docs/bench/hit-bench.html). Its rig, pose blending, solver, scene and fighter are the Sword Bench's")
    assert "seqPose(seqNow(), run.t)" in s
    return s


def main(tech_dump, hit_dump):
    d = data(tech_dump, hit_dump)
    json.dump(d, open(os.path.join(BENCH, "tech-bench.json"), "w", encoding="utf-8"), separators=(",", ":"))
    open(os.path.join(BENCH, "tech-bench.html"), "w", encoding="utf-8", newline="\n").write(page())
    print({n: len(m["Keys"]) for n, m in d["moves"].items()})


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
