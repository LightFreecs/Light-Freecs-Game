"""Numbers that say whether a move reads clean, as text (no pictures needed).

Pure Python, no bpy: `attack_keys_blender.py quality` feeds it our moves sampled through the game's solver, and
`reference_motion_blender.py` feeds it reference clips, so both are measured the same way. Rules of thumb behind the
verdicts are in docs/ANIMATION.md.

Input: a Clip -- tracks of joint positions in game space (metres, Y up, +Z the fighter's forward, +X the fighter's right),
one sample per frame at FPS, plus optional key times, bone rotations (for twist pops), fist-target misses and planted flags.
Track names: Hips, Head, HandL, HandR, ElbowL, ElbowR, FootL, FootR (any missing track is skipped).
"""
import math

FPS = 100
POP_MIN_M = 0.015        # a one-frame jump bigger than this (and 3x both neighbours) is a pop
POP_MIN_DEG = 6.0
POP_RATIO = 3.0
HOLD_SPEED = 0.25        # m/s: every tracked joint slower than this ...
HOLD_MIN_S = 0.05        # ... for this long is a hold
STRIKE_MIN_SPEED = 2.0   # m/s: a hand slower than this at its peak isn't striking
FAST_FRACTION = 0.4      # the strike window is where the hand is faster than this share of its peak
SLIDE_MAX_M = 0.02
REACH_MAX_M = 0.10       # the solver keeps fists out of the torso, so a few cm off is normal
SPEED_MAX = 25.0         # m/s: faster than this reads as a teleport, not a strike


class Clip:
    def __init__(self, name, tracks, fps=FPS, keys=None, rotations=None, reach=None, planted=None, eases=None):
        self.name, self.tracks, self.fps = name, tracks, fps
        self.keys = keys or []                 # key times in seconds
        self.eases = eases or []               # the ease arriving at each key (Smooth / Snap / In); empty for baked curves (no Snap excused)
        self.rotations = rotations or {}       # bone -> [quaternion as (w, x, y, z)] per frame
        self.reach = reach or {}               # "HandL" -> [miss in metres] per frame
        self.planted = planted or {}           # "FootL" -> [bool] per frame
        self.frames = len(next(iter(tracks.values()))) if tracks else 0

    @property
    def length(self):
        return (self.frames - 1) / self.fps


# ------------------------------------------------------------------ small vector maths on tuples
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def length(a): return math.sqrt(dot(a, a))
def norm(a):
    n = length(a)
    return mul(a, 1.0 / n) if n > 1e-9 else (0.0, 0.0, 0.0)


def quat_angle(q1, q2):
    d = abs(sum(x * y for x, y in zip(q1, q2)))
    return math.degrees(2 * math.acos(min(1.0, d)))


def steps(track):
    return [length(sub(track[i + 1], track[i])) for i in range(len(track) - 1)]


def spikes(values, floor):
    """Indices i where values[i] is a lone jump: over `floor` and POP_RATIO x both neighbours."""
    out = []
    for i in range(len(values)):
        before = values[i - 1] if i > 0 else 0.0
        after = values[i + 1] if i + 1 < len(values) else 0.0
        if values[i] > floor and values[i] > POP_RATIO * max(before, after, 1e-6):
            out.append(i)
    return out


# ------------------------------------------------------------------ analysis
def holds(clip):
    """Stretches where every tracked joint is nearly still: (start s, end s)."""
    if clip.frames < 2:
        return []
    still = []
    for i in range(clip.frames - 1):
        fastest = max(length(sub(t[i + 1], t[i])) for t in clip.tracks.values()) * clip.fps
        still.append(fastest < HOLD_SPEED)
    out, start = [], None
    for i, s in enumerate(still + [False]):
        if s and start is None:
            start = i
        elif not s and start is not None:
            if (i - start) / clip.fps >= HOLD_MIN_S:
                out.append((start / clip.fps, i / clip.fps))
            start = None
    return out


def hand_strike(clip, hand):
    tr = clip.tracks.get(hand)
    if not tr or clip.frames < 5:
        return None
    sp = [s * clip.fps for s in steps(tr)]
    peak_i = max(range(len(sp)), key=lambda i: sp[i])
    peak = sp[peak_i]
    if peak < STRIKE_MIN_SPEED:
        return {"hand": hand, "quiet": True, "peak": peak}
    a = peak_i
    while a > 0 and sp[a - 1] > FAST_FRACTION * peak:
        a -= 1
    b = peak_i
    while b + 1 < len(sp) and sp[b + 1] > FAST_FRACTION * peak:
        b += 1
    start, end = tr[a], tr[b + 1]
    chord = sub(end, start)
    d = norm(chord) if length(chord) > 0.02 else norm(sub(tr[peak_i + 1], tr[peak_i]))
    path = sum(sp[a:b + 1]) / clip.fps
    # anticipation: how far the hand first travels against the strike before the fast window
    pull = 0.0
    for i in range(0, a + 1):
        pull = min(pull, dot(sub(tr[i], start), d))
    pull = -pull
    pre = max(0.0, dot(sub(start, tr[0]), mul(d, -1)))  # net pull-back from the move's first frame
    # follow-through: how much further the hand carries along the strike once the fast window is over
    over = 0.0
    for i in range(b + 1, clip.frames):
        over = max(over, dot(sub(tr[i], end), d))
    fwd, up = d[2], d[1]
    return {"hand": hand, "quiet": False, "peak": peak, "peak_t": (peak_i + 0.5) / clip.fps,
            "fast": (a / clip.fps, (b + 1) / clip.fps), "windup": a / clip.fps, "recovery": clip.length - (b + 1) / clip.fps,
            "anticipation": max(pull, pre), "overshoot": over, "arc": path / max(length(chord), 1e-6),
            "reach": length(chord), "dir": (d[0], up, fwd)}


def foot_slides(clip):
    out = []
    for foot in ("FootL", "FootR"):
        tr = clip.tracks.get(foot)
        if not tr:
            continue
        planted = clip.planted.get(foot)
        if planted is None:
            low = min(p[1] for p in tr)
            sp = [s * clip.fps for s in steps(tr)] + [0.0]
            planted = [p[1] < low + 0.04 and v < 0.6 for p, v in zip(tr, sp)]
        i = 0
        while i < len(tr):
            if not planted[i]:
                i += 1
                continue
            j = i
            while j + 1 < len(tr) and planted[j + 1]:
                j += 1
            if j > i:
                h = [(p[0], 0.0, p[2]) for p in tr[i:j + 1]]
                drift = max(length(sub(p, h[0])) for p in h)
                out.append((foot, i / clip.fps, j / clip.fps, drift))
            i = j + 1
    return out


def snap_into(clip, i):
    """If step i (frame i -> i+1) is the first frame of a Snap segment, (key index, key time), else None.
    A Snap (quintic ease-out) covers ~67% of its travel in its first frame at 100 fps: a designed impact, not a solver pop."""
    for k in range(1, len(clip.keys)):
        if clip.eases[k:k + 1] == ["Snap"] and abs(i - round(clip.keys[k - 1] * clip.fps)) <= 1:
            return k, clip.keys[k]
    return None


def problems(clip):
    out, snaps = [], {}
    for name, tr in clip.tracks.items():
        st = steps(tr)
        for i in spikes(st, POP_MIN_M):
            snap = snap_into(clip, i)
            if snap:
                snaps.setdefault(snap, []).append("%s %.0f cm" % (name, st[i] * 100))
                continue
            out.append("POP      %-7s jumps %.1f cm in one frame at %.2f s (neighbours %.1f / %.1f cm)"
                       % (name, st[i] * 100, i / clip.fps, (st[i - 1] if i else 0) * 100, (st[i + 1] if i + 1 < len(st) else 0) * 100))
        fastest_i = max(range(len(st)), key=lambda i: st[i]) if st else 0
        if st and st[fastest_i] * clip.fps > SPEED_MAX and not snap_into(clip, fastest_i):
            out.append("TOO FAST %-7s %.0f m/s at %.2f s: reads as a teleport (cap ~%d m/s)"
                       % (name, st[fastest_i] * clip.fps, fastest_i / clip.fps, SPEED_MAX))
    for (k, t), parts in sorted(snaps.items()):
        out.append("SNAP     into key %d (%.2f s) moves in one frame: %s. Fine as an impact frame; if it reads as a pop,"
                   " lengthen that segment or ease it Smooth" % (k, t, ", ".join(parts)))
    for bone, qs in clip.rotations.items():
        ang = [quat_angle(qs[i], qs[i + 1]) for i in range(len(qs) - 1)]
        for i in spikes(ang, POP_MIN_DEG):
            if snap_into(clip, i):
                continue
            out.append("FLIP     %-14s turns %.0f deg in one frame at %.2f s (neighbours %.0f / %.0f deg)"
                       % (bone, ang[i], i / clip.fps, ang[i - 1] if i else 0, ang[i + 1] if i + 1 < len(ang) else 0))
    for hand, misses in clip.reach.items():
        worst = max(range(len(misses)), key=lambda i: misses[i]) if misses else 0
        if misses and misses[worst] > REACH_MAX_M:
            out.append("REACH    %-7s fist lands %.1f cm off its target at %.2f s (target inside the body or out of reach)"
                       % (hand, misses[worst] * 100, worst / clip.fps))
    for foot, a, b, drift in foot_slides(clip):
        if drift > SLIDE_MAX_M:
            out.append("SLIDE    %-7s slides %.1f cm while planted %.2f-%.2f s" % (foot, drift * 100, a, b))
    return out


def analyse(clip):
    return {"name": clip.name, "length": clip.length, "keys": clip.keys, "holds": holds(clip),
            "hands": [h for h in (hand_strike(clip, "HandL"), hand_strike(clip, "HandR")) if h],
            "problems": problems(clip)}


# ------------------------------------------------------------------ text
def _dir_words(d):
    side, up, fwd = d
    parts = []
    for v, pos, neg in ((fwd, "forward", "back"), (up, "up", "down"), (side, "right", "left")):
        if abs(v) > 0.3:
            parts.append("%s %.0f%%" % (pos if v > 0 else neg, abs(v) * 100))
    return ", ".join(parts) or "mixed"


def report(a):
    lines = ["MOVE %s  %.2f s  %d keys%s" % (a["name"], a["length"], len(a["keys"]),
                                             ("  holds: " + ", ".join("%.2f-%.2f" % h for h in a["holds"])) if a["holds"] else "  no holds")]
    for h in a["hands"]:
        if h["quiet"]:
            lines.append("  %s quiet (peak %.1f m/s)" % (h["hand"], h["peak"]))
            continue
        L = a["length"] or 1
        lines.append("  %s strike: peak %.1f m/s at %.2f s (%.0f%%) | windup %.2f s, fast %.2f-%.2f s, recovery %.2f s"
                     % (h["hand"], h["peak"], h["peak_t"], 100 * h["peak_t"] / L, h["windup"], h["fast"][0], h["fast"][1], h["recovery"]))
        lines.append("         anticipation %.1f cm | follow-through %.1f cm | arc %.2f (1 = straight) | travel %.0f cm, %s"
                     % (h["anticipation"] * 100, h["overshoot"] * 100, h["arc"], h["reach"] * 100, _dir_words(h["dir"])))
    if a["problems"]:
        lines += ["  " + p for p in a["problems"]]
    else:
        lines.append("  CLEAN: no pops, flips, reach misses or foot slides")
    return "\n".join(lines)


def compare(ours, ref):
    """Side by side, timing as shares of each clip's length so a long reference clip still lines up."""
    def strike(a):
        s = [h for h in a["hands"] if not h["quiet"]]
        return max(s, key=lambda h: h["peak"]) if s else None
    o, r = strike(ours), strike(ref)
    lines = ["COMPARE %s  vs  reference %s" % (ours["name"], ref["name"]),
             "  %-24s %-18s %-18s" % ("", "ours", "reference")]
    def row(label, f):
        lines.append("  %-24s %-18s %-18s" % (label, f(ours, o) if o else "-", f(ref, r) if r else "-"))
    row("length", lambda a, h: "%.2f s" % a["length"])
    row("striking hand", lambda a, h: h["hand"])
    row("windup (share)", lambda a, h: "%.2f s (%.0f%%)" % (h["windup"], 100 * h["windup"] / (a["length"] or 1)))
    row("fast window (share)", lambda a, h: "%.2f s (%.0f%%)" % (h["fast"][1] - h["fast"][0], 100 * (h["fast"][1] - h["fast"][0]) / (a["length"] or 1)))
    row("recovery (share)", lambda a, h: "%.2f s (%.0f%%)" % (h["recovery"], 100 * h["recovery"] / (a["length"] or 1)))
    row("peak speed", lambda a, h: "%.1f m/s" % h["peak"])
    row("anticipation", lambda a, h: "%.1f cm" % (h["anticipation"] * 100))
    row("follow-through", lambda a, h: "%.1f cm" % (h["overshoot"] * 100))
    row("arc (1 = straight)", lambda a, h: "%.2f" % h["arc"])
    row("travel", lambda a, h: "%.0f cm" % (h["reach"] * 100))
    row("direction", lambda a, h: _dir_words(h["dir"]))
    row("holds", lambda a, h: str(len(a["holds"])))
    row("problems", lambda a, h: str(len(a["problems"])))
    return "\n".join(lines)
