"""docs/bench/hit-bench.json from the keyed Hit.* actions (overhaul T2).

    blender --background --python tools/attack_keys_blender.py -- check hit --dump <scratch>/hit_dump.json
    python tools/hit_bench_json.py <scratch>/hit_dump.json docs/bench/hit-bench.json

The dump holds every key exactly as the game reads it back from BasicMovesets.cs (HitPoses.BuildHits); this keeps the keys and
drops the solver's joints. Names are the AttackMove names in BuildHits.
"""
import json
import sys

NAMES = {"flinchHigh": "Flinch high", "flinchHighR": "Flinch high (struck on the right)", "flinchBody": "Flinch body",
         "stagger": "Stagger (guard broken)", "knockdown": "Knockdown (on the back)", "getUp": "Get up", "tech": "Tech (flip up)",
         "winded": "Winded (bent over, breathing hard)", "spinOut": "Spin-out (swept off the feet)"}


def main(src, dst):
    dump = json.load(open(src, encoding="utf-8"))
    out = {"moves": {}}
    for move, keys in dump.items():
        name = move[len("hit."):]
        out["moves"][name] = {"Name": NAMES.get(name, name), "Length": keys[-1]["T"],
                              "Keys": [{"T": k["T"], "Ease": k["Ease"], "Pose": k["Pose"]} for k in keys]}
    json.dump(out, open(dst, "w", encoding="utf-8"), separators=(",", ":"))
    print({n: len(m["Keys"]) for n, m in out["moves"].items()})


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
