"""Touch-control button textures (candidates for the owner to pick from).

Each style is drawn in grayscale + alpha so Unity's Image tint (TouchControls.Button's
BaseColor) colours it per action: white areas take the tint, black outlines stay black.
Rendered at 1024 with signed-distance shapes, box-downsampled to 512 (premultiplied).

    python tools/touch_buttons.py            -> ArtSource/UI/TouchButtons/*.png + preview_sheet.png
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

S = 1024
PX = 2.0 / S
_t = (np.arange(S) + 0.5) / S * 2 - 1
X, Y = np.meshgrid(_t, -_t)          # y up
R = np.hypot(X, Y)
A = np.arctan2(Y, X)
TAU = 2 * math.pi


def cov(d, soft=1.0):
    return np.clip(0.5 - d / (PX * soft), 0, 1)


def ngon(apo, n, nrm0=math.pi / 2):
    local = np.mod(A - nrm0 + math.pi / n, TAU / n) - math.pi / n
    return R * np.cos(local) - apo, local


def ellipse(cx, cy, a, b, rot):
    c, s = math.cos(rot), math.sin(rot)
    u = (X - cx) * c + (Y - cy) * s
    v = -(X - cx) * s + (Y - cy) * c
    return (np.hypot(u / a, v / b) - 1) * min(a, b)


def vnoise(freq, seed):
    rng = np.random.default_rng(seed)
    small = (rng.random((freq, freq)) * 255).astype(np.uint8)
    return np.asarray(Image.fromarray(small).resize((S, S), Image.BICUBIC), float) / 255


def poly_mask(pts):
    big = 4 * S
    im = Image.new("L", (big, big), 0)
    ImageDraw.Draw(im).polygon([((x + 1) / 2 * big, (1 - y) / 2 * big) for x, y in pts], fill=255)
    return np.asarray(im.resize((S, S), Image.BOX), float) / 255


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


# ---------------------------------------------------------------- styles

def ki_orb():
    """Cel-shaded energy orb: bold outline, two-tone light, rim light, anime specular."""
    c = Canvas()
    glow = 0.55 * np.exp(-np.maximum(R - 0.88, 0) / 0.04) * np.clip((0.995 - R) / 0.04, 0, 1)
    c.over(1.0, glow * (R > 0.85))
    c.over(0.05, cov(R - 0.90))
    lit = cov(np.hypot(X + 0.14, Y - 0.16) - 0.70)
    val = (0.58 + 0.37 * lit) * (0.93 + 0.07 * Y)
    c.over(val, cov(R - 0.82))
    rim = cov(R - 0.78) * (1 - cov(np.hypot(X + 0.06, Y - 0.06) - 0.78))
    c.over(1.0, rim)
    c.over(1.0, cov(ellipse(-0.36, 0.40, 0.24, 0.10, math.radians(40))))
    c.over(1.0, cov(np.hypot(X + 0.08, Y - 0.60) - 0.045))
    return c


def aura_flame():
    """Dark core ringed by a two-tone aura flame with the bold traced outline."""
    c = Canvas()
    n = 9
    rng = np.random.default_rng(7)
    amps = 0.75 + 0.5 * rng.random(n)
    ang = A + 0.9 * (R - 0.62)                  # tongues lean as they rise
    t = np.mod(ang / TAU * n + 0.25, 1.0)
    idx = np.floor(np.mod(ang / TAU * n + 0.25, n)).astype(int) % n
    tri = (1 - np.abs(2 * t - 1)) ** 2
    up = 0.55 + 0.45 * np.clip(np.sin(A) * 0.5 + 0.5, 0, 1)   # licks higher on top
    rf = 0.70 + 0.20 * tri * amps[idx] * up
    rf2 = 0.66 + 0.12 * tri * amps[idx] * up
    c.over(0.05, cov(R - (rf + 0.04)))
    c.over(0.78, cov(R - rf))
    c.over(1.0, cov(R - rf2))
    c.over(0.05, cov(R - 0.64))
    core = (0.30 + 0.22 * (1 - R / 0.6)) * (0.9 + 0.1 * Y)
    c.over(core, cov(R - 0.585))
    c.over(1.0, cov(np.abs(R - 0.54) - 0.012) * (0.55 + 0.45 * np.clip(Y + 0.3, 0, 1)))
    return c


def hud_hex():
    """Scouter-style glass hexagon: corner brackets, thick frame, glass sheen, scanlines."""
    c = Canvas()
    d_out, local = ngon(0.90, 6, 0)
    bracket = np.abs(local) > math.pi / 6 - 0.22
    c.over(1.0, cov(np.abs(d_out) - 0.018) * bracket)
    d_frame, _ = ngon(0.82, 6, 0)
    c.over(0.05, cov(d_frame + 0.0))
    d_body, _ = ngon(0.75, 6, 0)
    val = 0.50 + 0.38 * np.clip((Y + 0.75) / 1.5, 0, 1)
    scan = 0.04 * (np.mod((Y + 1) * S / 6, 2) < 1)
    c.over(val - scan, cov(d_body))
    sheen = cov(np.abs(X + Y - 0.55) - 0.12) * cov(d_body + 0.02) * (Y > -0.1)
    c.over(1.0, 0.35 * sheen)
    d_in, _ = ngon(0.68, 6, 0)
    c.over(1.0, 0.6 * cov(np.abs(d_in) - 0.01))
    for k in range(6):  # bright vertex studs
        va = k * TAU / 6
        c.over(1.0, cov(np.hypot(X - 0.86 * math.cos(va), Y - 0.86 * math.sin(va)) - 0.03))
    return c


def ink_enso():
    """Kung-fu brush circle: tinted dry-brush ink stroke over a dark smoky disc."""
    c = Canvas()
    smoke = vnoise(10, 3)
    c.over(0.08, cov(R - 0.70) * (0.55 + 0.15 * (smoke - 0.5)))
    a0 = math.radians(110)
    span = TAU * 0.88
    phi = np.mod(a0 - A, TAU)
    u = phi / span
    uc = np.clip(u, 0, 1)
    rc = 0.775 + 0.02 * np.sin(3 * phi + 0.5)
    w = 0.115 * uc ** 0.12 * (1 - uc) ** 0.75 + 0.004
    rough = vnoise(48, 11) - 0.5
    d = np.abs(R - rc) - w + 0.012 * rough
    on = (u <= 1).astype(float)
    # start blob where the brush pressed down
    sx, sy = 0.775 * math.cos(a0), 0.775 * math.sin(a0)
    d = np.minimum(d, np.hypot(X - sx, Y - sy) - 0.085 + 0.01 * rough)
    on = np.maximum(on, (np.hypot(X - sx, Y - sy) < 0.12).astype(float))
    # bristles: streaks along the stroke that break up toward the tail
    s = (R - rc) / np.maximum(w, 1e-3)
    rng = np.random.default_rng(5)
    tab = rng.random(80)
    br = np.interp(s * 9 + 40, np.arange(80), tab) * 0.75 + 0.25 * vnoise(20, 9)
    thr = np.clip((uc - 0.45) / 0.55, 0, 1) ** 1.2 * 0.85
    dry = np.clip((br - thr) * 10 + 0.5, 0, 1)
    dry = np.where(np.hypot(X - sx, Y - sy) < 0.12, 1.0, dry)
    # soft drop shadow so it reads on bright skies
    shx, shy = 0.025, -0.03
    phi2 = np.mod(a0 - np.arctan2(Y - shy, X - shx), TAU)
    u2 = np.clip(phi2 / span, 0, 1)
    rc2 = 0.775 + 0.02 * np.sin(3 * phi2 + 0.5)
    w2 = 0.115 * u2 ** 0.12 * (1 - u2) ** 0.75 + 0.004
    d2 = np.abs(np.hypot(X - shx, Y - shy) - rc2) - w2
    c.over(0.0, 0.45 * cov(d2, 8) * (phi2 / span <= 1))
    ink = 0.86 + 0.14 * vnoise(30, 21)
    c.over(ink, cov(d) * on * dry)
    for k in range(9):   # splatter
        aa = a0 + rng.uniform(-0.35, 0.25)
        rr = rng.uniform(0.80, 0.93)
        c.over(1.0, cov(np.hypot(X - rr * math.cos(aa), Y - rr * math.sin(aa)) - rng.uniform(0.008, 0.024)))
    return c


def shonen_burst():
    """Manga impact burst with a screentone-shaded disc and a sparkle."""
    c = Canvas()
    n = 14
    rng = np.random.default_rng(42)
    outer = 0.86 + 0.10 * rng.random(n)
    inner = 0.70 + 0.04 * rng.random(n)
    jit = rng.uniform(-0.08, 0.08, n)

    def star(grow):
        pts = []
        for k in range(n):
            ao = (k + jit[k]) * TAU / n + 0.1
            ai = (k + 0.5) * TAU / n + 0.1
            pts.append(((outer[k] + grow) * math.cos(ao), (outer[k] + grow) * math.sin(ao)))
            pts.append(((inner[k] + grow) * math.cos(ai), (inner[k] + grow) * math.sin(ai)))
        return pts
    c.over(0.05, poly_mask(star(0.045)))
    c.over(0.95, poly_mask(star(0.0)))
    for k in range(12):  # speed lines in the burst
        la = rng.uniform(0, TAU)
        dang = np.abs(np.mod(A - la + math.pi, TAU) - math.pi) * R
        wl = 0.012 * np.clip((0.86 - R) / 0.2, 0, 1)
        c.over(0.15, 0.8 * cov(dang - wl) * (R > 0.67) * (R < 0.86))
    c.over(0.05, cov(R - 0.66))
    c.over(0.90, cov(R - 0.625))
    cs, sn = math.cos(math.pi / 4), math.sin(math.pi / 4)
    u = (X * cs + Y * sn) / 0.07
    v = (-X * sn + Y * cs) / 0.07
    cell = np.hypot(u - np.round(u), v - np.round(v)) * 0.07
    shade = np.clip(((X - Y) / math.sqrt(2) + 0.05) / 0.55, 0, 1)
    c.over(0.40, cov(cell - 0.034 * np.sqrt(shade)) * cov(R - 0.625) * (shade > 0))
    sx, sy, k = -0.30, 0.32, 0.15
    au, av = np.abs(X - sx), np.abs(Y - sy)
    ast = np.sqrt(au) + np.sqrt(av) - math.sqrt(k)
    c.over(1.0, np.clip(-ast * 30 + 0.5, 0, 1))
    return c


def seal_coin():
    """Martial-arts seal: bevelled octagon, recessed disc with a dial ring and studs."""
    c = Canvas()
    d_o, _ = ngon(0.93, 8, 0)
    c.over(0.05, cov(d_o))
    d_b, local = ngon(0.875, 8, 0)
    nA = A - local
    light = np.cos(nA - 3 * math.pi / 4)
    c.over(0.62 + 0.30 * light, cov(d_b))
    c.over(0.80 + 0.12 * (X * -0.5 + Y * 0.5), cov(d_b + 0.075))
    c.over(0.05, cov(R - 0.75))
    rec = 0.32 + 0.16 * np.clip(-(X * -0.6 + Y * 0.6), -1, 1) * 0.5 + 0.1 * (1 - R / 0.72)
    c.over(rec, cov(R - 0.715))
    tick = np.mod(A / TAU * 32 + 0.5, 1.0)
    tw = np.where(np.mod(np.round(A / TAU * 32), 4) == 0, 0.16, 0.08)
    c.over(0.95, cov(np.abs(tick - 0.5) * TAU / 32 * R - 0.008) * (R > 0.70 - tw * 0.5 - 0.02) * (R < 0.69) * (np.abs(tick - 0.5) < 0.2))
    c.over(0.90, cov(np.abs(R - 0.58) - 0.008))
    for k in range(4):
        aa = k * math.pi / 2 + math.pi / 4
        cx, cy = 0.83 * math.cos(aa), 0.83 * math.sin(aa)
        dd = (np.abs(X - cx) + np.abs(Y - cy)) / math.sqrt(2) - 0.035
        c.over(0.05, cov(dd - 0.012))
        c.over(1.0, cov(dd))
    return c


STYLES = [
    ("1_ki_orb", "1  KI ORB", ki_orb),
    ("2_aura_flame", "2  AURA FLAME", aura_flame),
    ("3_hud_hex", "3  SCOUTER HEX", hud_hex),
    ("4_ink_enso", "4  INK ENSO", ink_enso),
    ("5_shonen_burst", "5  SHONEN BURST", shonen_burst),
    ("6_seal_coin", "6  MARTIAL SEAL", seal_coin),
]

# (label, x, y, size, rgb, held) from TouchControls.cs, anchored bottom-right
LAYOUT = [
    ("LIGHT", -150, 120, 150, (1, .55, .2), False),
    ("HEAVY\n(hold)", -320, 70, 110, (1, .35, .2), False),
    ("BLOCK", -300, 220, 100, (.9, .8, .3), False),
    ("JUMP", -150, 290, 110, (.5, .85, 1), True),
    ("DASH", -440, 60, 90, (.6, .9, .7), False),
    ("FLASH", -440, 170, 90, (.6, .9, .7), False),
    ("WEAPON", -440, 280, 90, (.7, .85, 1), False),
    ("BLAST", -60, 440, 96, (.3, .75, 1), False),
    ("BEAM\n(hold)", -170, 440, 96, (.3, .6, 1), False),
    ("SURGE", -280, 440, 96, (1, .6, .2), False),
    ("CHARGE", -390, 440, 96, (.4, .9, 1), False),
]


def tinted(tex, rgb, alpha):
    a = np.asarray(tex, float) / 255
    out = a.copy()
    out[..., :3] *= rgb
    out[..., 3] *= alpha
    return Image.fromarray((out * 255 + 0.5).astype(np.uint8), "RGBA")


def panel(tex, title, W=620, H=580):
    yy = np.linspace(0, 1, H)[:, None, None]
    top, bot = np.array([62, 98, 158]), np.array([28, 34, 54])
    bg = np.broadcast_to(top * (1 - yy) + bot * yy, (H, W, 3)).astype(np.uint8)
    im = Image.fromarray(bg, "RGB").convert("RGBA")
    f_big = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 26)
    dr = ImageDraw.Draw(im)
    dr.text((18, 14), title, font=f_big, fill=(255, 255, 255, 255))
    for label, x, y, size, rgb, held in LAYOUT:
        rgb = np.array(rgb)
        if held:
            rgb, alpha, size = rgb + (1 - rgb) * 0.3, 1.0, size * 0.92
        else:
            alpha = 0.9
        s = int(size)
        b = tinted(tex.resize((s, s), Image.LANCZOS), rgb, alpha)
        cx, cy = W - 10 + x, H - 10 - y
        im.alpha_composite(b, (int(cx - s / 2), int(cy - s / 2)))
        fs = 24 if size > 120 else 16
        f = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", fs)
        lines = label.split("\n")
        main = lines[0]
        dr.text((cx, cy - (7 if len(lines) > 1 else 0)), main, font=f, anchor="mm", fill="white",
                stroke_width=2, stroke_fill=(0, 0, 0))
        if len(lines) > 1:
            f2 = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 12)
            dr.text((cx, cy + 11), lines[1], font=f2, anchor="mm", fill="white", stroke_width=2, stroke_fill=(0, 0, 0))
    dr.text((18, 46), "JUMP = pressed", font=ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 15), fill=(200, 210, 230))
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
    sheet = Image.new("RGBA", (W * 3 + 8, H * 2 + 4), (10, 10, 14, 255))
    for i, p in enumerate(panels):
        sheet.alpha_composite(p, ((i % 3) * (W + 4), (i // 3) * (H + 4)))
    sheet.convert("RGB").save(os.path.join(out, "preview_sheet.png"))
    print("wrote preview_sheet.png")


if __name__ == "__main__":
    main()
