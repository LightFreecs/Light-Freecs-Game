"""Touch-control button textures: ink-brush enso (owner liked only the brush direction).

Each texture is grayscale + alpha so Unity's Image tint (TouchControls.Button's BaseColor)
colours it per action: white takes the tint, black stays black.
The stroke is a bristle simulation: ~110 bristles follow the brush path, each running dry at its
own rate, so the stroke gets a wet pressed start, dry-brush streaks and a tapered flick.
Rendered at 2048 (brush) / 1024 (composite), box-downsampled to 512 premultiplied.

    python tools/touch_buttons.py  -> ArtSource/UI/TouchButtons/ink_*.png + preview_sheet.png
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

S = 1024
SB = 2048
PX = 2.0 / S
_t = (np.arange(S) + 0.5) / S * 2 - 1
X, Y = np.meshgrid(_t, -_t)          # y up
R = np.hypot(X, Y)
A = np.arctan2(Y, X)
TAU = 2 * math.pi


def cov(d, soft=1.0):
    return np.clip(0.5 - d / (PX * soft), 0, 1)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def vnoise(freq, seed, size=S):
    rng = np.random.default_rng(seed)
    small = (rng.random((freq, freq)) * 255).astype(np.uint8)
    return np.asarray(Image.fromarray(small).resize((size, size), Image.BICUBIC), float) / 255


def ring_noise(seed, octaves=((3, 1.0), (7, 0.5), (17, 0.25))):
    """Periodic noise over the angle A, roughly in [-1, 1]."""
    rng = np.random.default_rng(seed)
    out = np.zeros_like(A)
    for f, amp in octaves:
        out += amp * np.sin(f * A + rng.uniform(0, TAU))
    return out / sum(a for _, a in octaves)


def blur(arr, radius):
    im = Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8), "L")
    return np.asarray(im.filter(ImageFilter.GaussianBlur(radius)), float) / 255


def shift(arr, dx, dy):
    return np.roll(np.roll(arr, dy, 0), dx, 1)


class Canvas:
    def __init__(self):
        self.p = np.zeros((S, S))   # premultiplied gray
        self.a = np.zeros((S, S))

    def over(self, v, al):
        al = np.clip(np.broadcast_to(al, (S, S)), 0, 1)
        self.p = np.broadcast_to(v, (S, S)) * al + self.p * (1 - al)
        self.a = al + self.a * (1 - al)

    def image(self):
        p = self.p.reshape(S // 2, 2, S // 2, 2).mean((1, 3))
        a = self.a.reshape(S // 2, 2, S // 2, 2).mean((1, 3))
        g = np.where(a > 1e-4, p / np.maximum(a, 1e-4), 0)
        rgba = np.dstack([g, g, g, a])
        return Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


# ---------------------------------------------------------------- brush

def brush(path, pressure, width, seed, dry_from=0.3, dryness=1.0, n=1600, bristles=110):
    """Returns (coverage, value) at S. path(t)->(x, y) arrays, pressure(t)->array, t in [0, 1]."""
    rng = np.random.default_rng(seed)
    t = np.linspace(0, 1, n)
    px, py = path(t)
    p = pressure(t)
    tx, ty = np.gradient(px), np.gradient(py)
    tl = np.hypot(tx, ty) + 1e-9
    nx, ny = -ty / tl, tx / tl
    half = width * 0.5 * p
    cov_im = Image.new("L", (SB, SB), 0)
    val_im = Image.new("L", (SB, SB), 0)
    dc, dv = ImageDraw.Draw(cov_im), ImageDraw.Draw(val_im)
    to_px = lambda x, y: ((x + 1) / 2 * SB, (1 - y) / 2 * SB)
    dry_t = np.clip((t - dry_from) / (1 - dry_from), 0, 1)
    for i in range(bristles):
        o = (i + rng.uniform(-0.4, 0.4)) / (bristles - 1) * 2 - 1
        rate = (0.55 + 0.9 * rng.random()) * (1 + 0.9 * o * o) * dryness
        phase = rng.uniform(0, 100)
        wob = 0.04 * np.sin(t * rng.uniform(8, 20) + phase)
        # ink left: falls with travel, flickers with paper grain; edges run dry first
        grain = np.interp(t * 260 + phase, np.arange(400), rng.random(400))
        ink = 1 - rate * dry_t ** 1.15 + 0.38 * (grain - 0.5) * (dry_t > 0)
        alive = ink > 0.22
        bx = px + nx * half * (o + wob)
        by = py + ny * half * (o + wob)
        shade = int(255 * (0.82 + 0.18 * rng.random()))
        wb = np.maximum(2.0, half * 2 * (SB / 2) / bristles * 2.4)
        for k in range(n - 1):
            if alive[k] and alive[k + 1]:
                seg = [to_px(bx[k], by[k]), to_px(bx[k + 1], by[k + 1])]
                w = int(round(wb[k]))
                dc.line(seg, fill=255, width=w)
                dv.line(seg, fill=shade, width=w)
    c = np.asarray(cov_im.filter(ImageFilter.GaussianBlur(0.9)).resize((S, S), Image.BOX), float) / 255
    v = np.asarray(val_im.filter(ImageFilter.GaussianBlur(0.9)).resize((S, S), Image.BOX), float) / 255
    v = np.where(c > 1e-3, v / np.maximum(c, 1e-3), 1.0)
    # pressed start: the brush sits down and the ink pools into a rough blob
    k = int(n * 0.03)               # an elongated press mark lying along the stroke, merging into it
    hw = half[k]
    ux, uy = tx[k] / tl[k], ty[k] / tl[k]
    sx, sy = px[k] - ux * hw * 0.2, py[k] - uy * hw * 0.2
    along = (X - sx) * ux + (Y - sy) * uy
    across = -(X - sx) * uy + (Y - sy) * ux
    rough = 1 + 0.06 * (vnoise(40, seed + 2) - 0.5)
    blob = cov((np.hypot(along / 1.7, across / 0.98) - hw * rough))
    c = np.maximum(c, blob)
    v = np.where(blob > 0.5, np.maximum(v, 0.9), v)
    return np.clip(c, 0, 1), np.clip(v, 0, 1)


def enso_path(a0=math.radians(115), span=TAU * 0.92, r0=0.73, spiral=-0.035, slash=0.0):
    def path(t):
        th = a0 - span * t
        r = r0 + 0.022 * np.sin(2.3 * th + 1.0) + spiral * t + slash * smooth(0.70, 1.0, t) ** 1.6
        return r * np.cos(th) * 1.02, r * np.sin(th) * 0.98
    return path


def enso_pressure(tail=0.78, end=0.06):
    def pressure(t):
        p = 0.6 + 0.55 * smooth(0, 0.05, t)
        p *= 1 - 0.22 * smooth(0.05, 0.5, t)
        p *= 0.92 + 0.08 * np.sin(9 * t + 0.7)
        p *= 1 - (1 - end) * smooth(tail, 1.0, t) ** 0.9
        return p
    return pressure


def ink_wash(c, radius=0.64, seed=4):
    """Dark diluted-ink disc: soft ragged edge, pooled darker rim, granulated."""
    edge = radius + 0.025 * ring_noise(seed) + 0.008 * (vnoise(90, seed) - 0.5)
    inside = cov(R - edge, soft=5)
    rim = np.exp(-((R - edge + 0.012) / 0.018) ** 2) * inside
    gran = vnoise(140, seed + 1)
    alpha = (0.62 + 0.12 * (vnoise(8, seed + 2) - 0.5) + 0.25 * rim) * (0.9 + 0.1 * gran) * inside
    value = 0.07 + 0.05 * vnoise(10, seed + 3) - 0.05 * rim
    c.over(value, alpha)


def drop_shadow(c, cv, dx=10, dy=12, strength=0.6):
    c.over(0.0, strength * blur(shift(cv, dx, dy), 7))


# ---------------------------------------------------------------- styles

def ink_enso():
    """A: glowing brush ring (takes the tint) over a dark ink wash."""
    c = Canvas()
    ink_wash(c)
    cv, val = brush(enso_path(), enso_pressure(), 0.18, seed=11)
    drop_shadow(c, cv)
    c.over(val, cv)
    return c


def sumi_paper():
    """B: black sumi ink ring on a tinted rice-paper disc with a deckled edge."""
    c = Canvas()
    edge = 0.90 + 0.012 * ring_noise(8) + 0.012 * (vnoise(120, 8) - 0.5)
    paper = cov(R - edge, soft=2)
    c.over(0.0, 0.35 * blur(shift(paper, 6, 8), 6))
    fib_im = Image.new("L", (S, S), 0)
    fd = ImageDraw.Draw(fib_im)
    rng = np.random.default_rng(31)
    for _ in range(420):
        x0, y0 = rng.uniform(0, S, 2)
        ang = rng.uniform(0, TAU)
        ln = rng.uniform(15, 60)
        pts = [(x0 + math.cos(ang + 0.3 * math.sin(j)) * ln * j / 4, y0 + math.sin(ang + 0.3 * math.sin(j)) * ln * j / 4) for j in range(5)]
        fd.line(pts, fill=int(rng.uniform(40, 110)), width=1)
    fib = np.asarray(fib_im.filter(ImageFilter.GaussianBlur(0.6)), float) / 255
    value = 0.90 + 0.05 * (vnoise(70, 9) - 0.5) + 0.08 * fib - 0.06 * smooth(0.6, 0.9, R)
    c.over(value, paper)
    cv, val = brush(enso_path(), enso_pressure(), 0.19, seed=12, dryness=1.1)
    c.over(0.04, 0.30 * blur(cv, 3) * paper)          # ink bleeding into the fibres
    c.over(0.03 + 0.09 * (1 - val), cv)
    return c


def ink_slash():
    """C: the tail whips out of the ring into a dry slash: more fight, same ink wash."""
    c = Canvas()
    ink_wash(c, radius=0.62, seed=6)
    cv, val = brush(enso_path(a0=math.radians(140), span=TAU * 0.97, r0=0.70, spiral=0.0, slash=0.28),
                    enso_pressure(tail=0.84, end=0.03), 0.18, seed=23, dry_from=0.22, dryness=1.25)
    drop_shadow(c, cv)
    c.over(val, cv)
    return c


STYLES = [
    ("ink_a_enso", "A  INK ENSO", ink_enso),
    ("ink_b_sumi_paper", "B  SUMI PAPER", sumi_paper),
    ("ink_c_slash", "C  INK SLASH", ink_slash),
]

# deep-blue palette, same as TouchControls.cs (owner: no orange)
DEEP, INDIGO, AZURE = (.12, .32, 1), (.30, .26, 1), (.22, .62, 1)
CYAN, TEAL, STEEL = (.30, .82, 1), (.20, .78, .92), (.55, .68, 1)

# (label, x, y, size, rgb, held) from TouchControls.cs, anchored bottom-right
LAYOUT = [
    ("LIGHT", -150, 120, 150, DEEP, False),
    ("HEAVY\n(hold)", -320, 70, 110, INDIGO, False),
    ("BLOCK", -300, 220, 100, STEEL, False),
    ("JUMP", -150, 290, 110, CYAN, True),
    ("DASH", -440, 60, 90, TEAL, False),
    ("FLASH", -440, 170, 90, TEAL, False),
    ("WEAPON", -440, 280, 90, STEEL, False),
    ("BLAST", -60, 440, 96, AZURE, False),
    ("BEAM\n(hold)", -170, 440, 96, DEEP, False),
    ("SURGE", -280, 440, 96, INDIGO, False),
    ("CHARGE", -390, 440, 96, CYAN, False),
]

FONT = "C:/Windows/Fonts/arialbd.ttf"


def tinted(tex, rgb, alpha):
    a = np.asarray(tex, float) / 255
    out = a.copy()
    out[..., :3] *= rgb
    out[..., 3] *= alpha
    return Image.fromarray((out * 255 + 0.5).astype(np.uint8), "RGBA")


def sky(W, H):
    yy = np.linspace(0, 1, H)[:, None, None]
    top, bot = np.array([62, 98, 158]), np.array([28, 34, 54])
    return Image.fromarray(np.broadcast_to(top * (1 - yy) + bot * yy, (H, W, 3)).astype(np.uint8), "RGB").convert("RGBA")


def put_button(im, tex, label, cx, cy, size, rgb, held):
    rgb = np.array(rgb)
    alpha = 0.95
    if held:
        rgb, alpha, size = rgb + (1 - rgb) * 0.3, 1.0, size * 0.92
    s = int(size)
    im.alpha_composite(tinted(tex.resize((s, s), Image.LANCZOS), rgb, alpha), (int(cx - s / 2), int(cy - s / 2)))
    dr = ImageDraw.Draw(im)
    lines = label.split("\n")
    fs = max(16, int(size * 0.16))
    dr.text((cx, cy - (7 if len(lines) > 1 else 0)), lines[0], font=ImageFont.truetype(FONT, fs), anchor="mm",
            fill="white", stroke_width=2, stroke_fill=(0, 0, 0))
    if len(lines) > 1:
        dr.text((cx, cy + 11), lines[1], font=ImageFont.truetype(FONT, 12), anchor="mm", fill="white",
                stroke_width=2, stroke_fill=(0, 0, 0))


def panel(tex, title, W=620, H=580, close=340):
    im = sky(W, H + close)
    dr = ImageDraw.Draw(im)
    dr.text((18, 14), title, font=ImageFont.truetype(FONT, 26), fill="white")
    dr.text((18, 46), "JUMP = pressed", font=ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 15), fill=(200, 210, 230))
    for label, x, y, size, rgb, held in LAYOUT:
        put_button(im, tex, label, W - 10 + x, H - 10 - y, size, rgb, held)
    # close-ups: the texture big, in two tints
    put_button(im, tex, "LIGHT", W * 0.28, H + close / 2, 300, DEEP, False)
    put_button(im, tex, "JUMP", W * 0.75, H + close / 2, 300, CYAN, False)
    return im


def main():
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(root, "ArtSource", "UI", "TouchButtons")
    os.makedirs(out, exist_ok=True)
    panels = []
    for key, title, fn in STYLES:
        tex = fn().image()
        tex.save(os.path.join(out, key + ".png"))
        panels.append(panel(tex, title))
        print("wrote", key)
    W, H = panels[0].size
    sheet = Image.new("RGBA", (W * 3 + 8, H), (10, 10, 14, 255))
    for i, p in enumerate(panels):
        sheet.alpha_composite(p, (i * (W + 4), 0))
    sheet.convert("RGB").save(os.path.join(out, "preview_sheet.png"))
    print("wrote preview_sheet.png")


if __name__ == "__main__":
    main()
