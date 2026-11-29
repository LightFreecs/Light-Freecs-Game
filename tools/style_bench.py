"""docs/bench/style-bench.json + style-bench.html: the overhaul T4 fighting styles on the game's body and solver.

    blender --background --python tools/attack_keys_blender.py -- check stance --dump <scratch>/stance.json
    blender --background --python tools/attack_keys_blender.py -- check tech --dump <scratch>/tech.json
    blender --background --python tools/attack_keys_blender.py -- check hit --dump <scratch>/hit.json
    python tools/style_bench.py <scratch>/stance.json <scratch>/tech.json <scratch>/hit.json

The dumps hold every key exactly as the game reads them back from BasicMovesets.cs (StancePoses.BuildStances,
TechniquePoses.BuildTechs, HitPoses.BuildHits). The page is docs/bench/hit-bench.html (the same rig, solver and scene) with the
styles' sequences and text: the four stance idles (looped, at the game's pace) and the signatures (Rushdown's barrage and push,
Counter's parry and the stagger it puts the attacker in).
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BENCH = os.path.join(HERE, "..", "docs", "bench")
NAMES = {"freestyle": "Freestyle stance", "rushdown": "Rushdown stance", "counter": "Counter stance", "breaker": "Breaker stance",
         "barrage": "Barrage", "barragePush": "Barrage push", "parry": "Parry", "stagger": "Stagger (parried)"}
TECHS = ("barrage", "barragePush", "parry")
HITS = ("stagger",)


def data(stance_dump, tech_dump, hit_dump):
    out = {"moves": {}}
    for path, prefix, keep in ((stance_dump, "stance.", None), (tech_dump, "tech.", TECHS), (hit_dump, "hit.", HITS)):
        for move, keys in json.load(open(path, encoding="utf-8")).items():
            name = move[len(prefix):]
            if keep and name not in keep:
                continue
            out["moves"][name] = {"Name": NAMES.get(name, name), "Length": keys[-1]["T"],
                                  "Keys": [{"T": k["T"], "Ease": k["Ease"], "Pose": k["Pose"]} for k in keys]}
    return out


TIMING = r'''// ================================================================== the game's timing (PlayerProceduralAnimator, PlayerCombat.Styles, Core/FightingStyles)
// The stances loop at their keyed pace under everything else while standing (upper body at 0.6 while walking). The barrage loops
// (one blow every 0.075 s, at most 14) and ends in the push (its hit at 0.13 s); the parry's deflection is at 0.06 s and the parried
// attacker plays the stagger (1.15 s at most; it's cut once their 0.7 s stun ends and they act).
const REACT_OUT = 0.12, WIND_IN = 0.3, WIND_OUT = 0.12;
const loop = (id, len, n) => Array.from({ length: n }, () => [id, len]);
const SEQS = [
  { id: "freestyle", label: "Freestyle stance", parts: loop("freestyle", 1.2, 3) },
  { id: "rushdown", label: "Rushdown stance", parts: loop("rushdown", 0.5, 6) },
  { id: "counter", label: "Counter stance", parts: loop("counter", 1.6, 2) },
  { id: "breaker", label: "Breaker stance", parts: loop("breaker", 1.4, 3) },
  { id: "barrage", label: "Barrage → push (Rushdown)", parts: [...loop("barrage", 0.15, 8), ["barragePush", 0.52]], hit: 0.13 },
  { id: "parry", label: "Parry (Counter)", parts: [["parry", 0.45]], hit: 0.06 },
  { id: "parried", label: "Parried → stagger", parts: [["stagger", 1.15]] },
];
const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
const ui = { seq: "freestyle", view: "v-three", speed: 1, paused: false };
try { Object.assign(ui, JSON.parse(localStorage.getItem("style-bench-1") || "{}")); } catch (e) {}
ui.paused = false;
const save = () => { try { localStorage.setItem("style-bench-1", JSON.stringify({ seq: ui.seq, view: ui.view, speed: ui.speed })); } catch (e) {} };
const run = { t: 0 };   // time since the sequence started; it replays after a breath in its last pose
const GUARD_HOLD = 0.7;
const seqNow = () => SEQS.find(s => s.id === ui.seq) || SEQS[0];
const seqLength = s => s.parts.reduce((a, [, d]) => a + d, 0);
// the pose the sequence starts and ends in: its last move's last key (a stance's last key is its first)
function guardPose(s) { const k = DATA.moves[s.parts[s.parts.length - 1][0]].Keys; return k[k.length - 1].Pose; }
function seqPose(s, t) {
  const G = guardPose(s);
  let start = 0;
  for (let i = 0; i < s.parts.length; i++) {
    const [id, dur] = s.parts[i], m = DATA.moves[id];
    if (t < start + dur || i === s.parts.length - 1) {
      const u = clamp((t - start) / dur, 0, 1), mt = u * m.Length, last = i === s.parts.length - 1;
      const w = last && !s.hit && id === "stagger" ? 1 - smoothstep(m.Length - REACT_OUT * (m.Length / dur), m.Length, mt) : 1;
      const tag = s.hit && last && Math.abs(mt - s.hit) < 0.02 ? " · HIT" : "";
      return { pose: lerpF(G, sample(m, mt), w), label: t >= start + dur ? "Hold" : `${m.Name} · ${Math.round((t - start) * 1000)} ms${tag}` };
    }
    start += dur;
  }
  return { pose: G, label: "Hold" };
}
'''

LIST = r'''  li(`<b>Styles</b> (V cycles them in a match until T6's hotbar; the server checks it and allows one switch a second; the training pause menu sets the dummy's). Counterplay: Rushdown beats Breaker, Breaker beats Counter, Counter beats Rushdown; Freestyle is the even middle.`);
  li(`<b>Freestyle</b>: no changes. Its stance is the Rush guard (a calm breath every 1.2 s).`);
  li(`<b>Rushdown</b>: speed +10 %, dash / rush stamina -30 %, light recovery -15 %, rush reach +25 %; max guard -25 %. Stance: leaning in behind a high guard, bouncing twice a second. <b>Barrage</b>: hold Light through the third hit of the string: a blow every 0.075 s (9 damage, 3 stamina each, at most 14) for as long as Light is held, then a palm push (45, sends them off). Hit, clashed or parried out of it: no push.`);
  li(`<b>Counter</b>: perfect-dodge window 0.22 s (from 0.15), guard refills 50 % faster; dash stamina +20 %, light damage -10 %. Stance: side-on and low, the lead hand held out open. <b>Parry</b>: Block pressed at most 0.15 s before a fist / foot / blade blow lands (a fresh press: not within 0.45 s of the last): no damage, the attacker is staggered 0.7 s and loses every blow on its way, and the next blow within 1.2 s is a counter hit (x1.5). Sweeps go under it; a Breaker's armored heavy goes through it.`);
  li(`<b>Breaker</b>: guard damage dealt x2, max HP +10 %; stamina regen -15 %, dash distance -15 %. Stance: wide, sunk and hunched, fists low and loaded. <b>Armored heavy</b>: a wind-up (and the swing until it lands) soaks one light blow at half damage without flinching. <b>Guard-crush sweep</b>: only a Breaker's sweep knocks a blocker down; anyone else's blocked sweep crushes the guard (x3) and shoves it back.`);
'''

NUMBERS = r'''function fillNumbers() {
  const M = DATA.moves;
  const ids = ["freestyle", "rushdown", "counter", "breaker", "barrage", "barragePush", "parry"];
  const cell = (txt, bad) => `<td class="num${bad ? " bad" : ""}">${txt}</td>`;
  const same = m => { const a = m.Keys[0].Pose, b = m.Keys[m.Keys.length - 1].Pose; return Object.keys(a).every(k => JSON.stringify(a[k]) === JSON.stringify(b[k])); };
  document.getElementById("numbers").innerHTML = `<thead><tr><th>Move</th><th class="num">Length</th><th class="num">Arm twist</th><th class="num">Elbow pop</th><th class="num">Torso room</th><th class="num">Loops</th></tr></thead><tbody>` +
    ids.map(id => {
      const r = measureMove(M[id]);
      const loops = id === "barrage" || M[id].Name.endsWith("stance");
      return `<tr><td>${M[id].Name}</td>${cell(M[id].Length.toFixed(2) + " s")}${cell(r.roll.toFixed(0) + "°", r.roll > 100)}${cell(r.pop.toFixed(1) + " cm", r.pop > 4)}${cell(r.room.toFixed(0) + " cm", r.room < 15)}${cell(loops ? (same(M[id]) ? "yes" : "NO") : "–", loops && !same(M[id]))}</tr>`;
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

    sub("<title>Hit Reaction Bench</title>", "<title>Fighting Style Bench</title>")
    sub("<h1>Hit Reaction Bench</h1>", "<h1>Fighting Style Bench</h1>")
    sub('aria-label="Play the chosen reaction again from the start"', 'aria-label="Play the chosen move again from the start"')
    cut('<p class="lede">', "</p>", '<p class="lede">The overhaul T4 fighting styles on the game\'s own body and solver, keyed in Blender and played at the game\'s timing: each style\'s stance idle (so you can tell them apart at a glance) and the signature moves, Rushdown\'s barrage and push and Counter\'s parry, with the stagger it puts the attacker in')
    sub("<h2>Reaction</h2>", "<h2>Move</h2>")
    sub('aria-label="Which reaction plays"', 'aria-label="Which move plays"')
    sub("<h2>When the game plays them</h2>", "<h2>How they work in the game</h2>")
    cut('<p class="status" style="margin-top:8px">Every 1/600 s', "</p>",
        '<p class="status" style="margin-top:8px">Every 1/600 s of each move. Arm twist: the worst roll of an upper arm about itself. Elbow pop: how far an elbow jumps beyond its wrist\'s move in one step (a flip in the solver; the barrage, push and parry snap into their strikes, so a few cm there is the strike). Torso room: the closest an elbow or wrist comes to the line from the hips to the neck. Loops: a stance or the barrage ends on its first key, so it can go round')
    cut('<p class="status">The game plays these over', "</p>",
        '<p class="status">The game plays a stance under everything else while standing (legs too) and its upper body at 0.6 while walking; the moves blend from it and back to it. The barrage and the parry are upper body while moving, like any strike. Here everything plays in place, with a stand-in head, so the Toon Head and hair still need a look in the game')
    cut("// ================================================================== the game's timing", "// ================================================================== posing", TIMING + "\n")
    cut("  li(`<b>Flinch high</b>", "}\nfunction syncUI()", LIST)
    cut("function fillNumbers() {", "\n// ================================================================== go", NUMBERS)
    sub('fetch("hit-bench.json")', 'fetch("style-bench.json")')
    sub('throw new Error("hit-bench.json not found")', 'throw new Error("style-bench.json not found")')
    sub("window.__hits = {", "window.__styles = { fillNumbers, ")
    sub("// The rig, pose blending, solver, scene and fighter below are the Sword Bench's",
        "// Built by tools/style_bench.py from the Hit Reaction Bench (docs/bench/hit-bench.html). Its rig, pose blending, solver, scene and fighter are the Sword Bench's")
    assert "seqPose(seqNow(), run.t)" in s
    return s


def main(stance_dump, tech_dump, hit_dump):
    d = data(stance_dump, tech_dump, hit_dump)
    json.dump(d, open(os.path.join(BENCH, "style-bench.json"), "w", encoding="utf-8"), separators=(",", ":"))
    open(os.path.join(BENCH, "style-bench.html"), "w", encoding="utf-8", newline="\n").write(page())
    print({n: len(m["Keys"]) for n, m in d["moves"].items()})


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3])
