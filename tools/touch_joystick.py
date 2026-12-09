"""Touch joystick textures: a crisp glowing "ki core" HUD stick (owner: away from the ink-brush buttons,
easy to see and use).

Three full-colour RGBA textures (no tint in Unity):
  JoystickBase  - dark glass well, bright azure ring with glow, tick marks, 4 direction chevrons
  JoystickKnob  - glossy blue orb with a white-cyan rim, grip ring and a glowing core, soft drop shadow
  JoystickGlow  - a bright arc on the ring, pointing +x; TouchJoystick rotates it toward the drag and
                  fades it in with how far the stick is pushed
The base ring sits at RING of the half-size (glow spills outside it), so Unity sizes the base rect
Radius * 2 / RING. The knob body sits at KNOB of its half-size (shadow outside it).
Rendered at 1024, box-downsampled to 512 (base, glow) / 256 (knob), premultiplied.

    python tools/touch_joystick.py  -> Assets/_Project/Resources/UI/Joystick*.png
                                       + ArtSource/UI/TouchJoystick/preview.png
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

S = 1024
PX = 2.0 / S
_t = (np.arange(S) + 0.5) / S * 2 - 1
X, Y = np.meshgrid(_t, -_t)          # y up
R = np.hypot(X, Y)
A = np.arctan2(Y, X)

RING = 0.86   # keep in step with TouchJoystick.RingFrac
KNOB = 0.80   # keep in step with TouchJoystick.KnobFrac

NAVY = np.array([0.03, 0.06, 0.15])
DEEP = np.array([0.12, 0.32, 1.0])
AZURE = np.array([0.22, 0.62, 1.0])
CYAN = np.array([0.45, 0.88, 1.0])
ICE = np.array([0.80, 0.96, 1.0])


def cov(d, soft=1.0):
    """Coverage of a signed distance (negative = inside), anti-aliased over ~1 px."""
    return np.clip(0.5 - d / (PX * soft), 0, 1)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def seg_dist(px, py, ax, ay, bx, by):
    vx, vy = bx - ax, by - ay
    t = np.clip(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy), 0, 1)
    return np.hypot(px - ax - t * vx, py - ay - t * vy)


class Canvas:
    def __init__(self):
        self.p = np.zeros((S, S, 3))   # premultiplied rgb
        self.a = np.zeros((S, S))

    def over(self, rgb, al):
        al = np.clip(np.broadcast_to(al, (S, S)), 0, 1)
        rgb = np.broadcast_to(rgb, (S, S, 3))
        self.p = rgb * al[..., None] + self.p * (1 - al[..., None])
        self.a = al + self.a * (1 - al)

    def add(self, rgb, al):
        """Additive glow (keeps alpha in step)."""
        al = np.clip(np.broadcast_to(al, (S, S)), 0, 1)
        self.p = np.clip(self.p + np.broadcast_to(rgb, (S, S, 3)) * al[..., None], 0, 1)
        self.a = np.clip(self.a + al * (1 - self.a), 0, 1)
        self.p = np.minimum(self.p, self.a[..., None])

    def image(self, size):
        f = S // size
        p = self.p.reshape(size, f, size, f, 3).mean((1, 3))
        a = self.a.reshape(size, f, size, f).mean((1, 3))
        rgb = np.where(a[..., None] > 1e-4, p / np.maximum(a, 1e-4)[..., None], 0)
        rgba = np.dstack([rgb, a])
        return Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


def lerp(c0, c1, t):
    t = np.clip(t, 0, 1)[..., None]
    return c0 * (1 - t) + c1 * t


def base():
    c = Canvas()
    # dark glass well: a touch darker at the rim so it reads as a recess
    c.over(NAVY, cov(R - RING) * (0.42 + 0.22 * smooth(0.25, RING, R)))
    # soft outer glow
    out = np.clip(R - RING, 0, None)
    c.add(AZURE, 0.55 * np.exp(-(out / 0.045) ** 2) * (R > RING - 0.01))
    # faint inner glow hugging the ring
    inn = np.clip(RING - R, 0, None)
    c.add(DEEP, 0.35 * np.exp(-(inn / 0.06) ** 2) * (R < RING))
    # tick marks: 48 around, every 4th longer
    k = np.round(A / (2 * math.pi / 48))
    ang = np.abs(A - k * 2 * math.pi / 48) * R
    major = (k.astype(int) % 4 == 0)
    r0 = np.where(major, 0.70, 0.745)
    tick = cov(ang - np.where(major, 0.008, 0.005)) * cov(r0 - R) * cov(R - 0.79)
    c.over(np.where(major[..., None], CYAN, AZURE), tick * np.where(major, 0.85, 0.55))
    # the ring: bright, lit from the top
    ring = cov(np.abs(R - RING) - 0.024)
    c.over(lerp(AZURE, CYAN, 0.5 + 0.5 * Y), ring)
    c.over(ICE, cov(np.abs(R - (RING - 0.012)) - 0.005) * (0.45 + 0.4 * Y.clip(0)))
    # 4 chevrons pointing outward
    chev = np.zeros((S, S))
    for k in range(4):
        th = k * math.pi / 2
        u = X * math.cos(th) + Y * math.sin(th)
        v = -X * math.sin(th) + Y * math.cos(th)
        d = np.minimum(seg_dist(u, v, 0.645, 0, 0.555, 0.085), seg_dist(u, v, 0.645, 0, 0.555, -0.085))
        chev = np.maximum(chev, cov(d - 0.021))
    c.over(ICE, chev * 0.92)
    # diagonal dots
    for k in range(4):
        th = math.pi / 4 + k * math.pi / 2
        c.over(CYAN, 0.6 * cov(np.hypot(X - 0.6 * math.cos(th), Y - 0.6 * math.sin(th)) - 0.018))
    return c


def knob():
    c = Canvas()
    # drop shadow
    sh = np.hypot(X, Y + 0.06)
    c.over(np.zeros(3), 0.55 * smooth(KNOB + 0.16, KNOB - 0.06, sh))
    body = cov(R - KNOB)
    # body: deep navy at the rim to azure toward the top-left light
    lr = np.hypot(X + 0.22, Y - 0.28)
    c.over(lerp(np.array([0.05, 0.12, 0.40]), np.array([0.20, 0.52, 1.0]), 1 - lr / 1.05), body)
    # grip ring
    c.over(ICE, 0.35 * cov(np.abs(R - 0.50) - 0.012))
    # glowing ki core
    c.add(CYAN, 0.9 * np.exp(-(R / 0.20) ** 2))
    c.add(np.ones(3), 0.8 * np.exp(-(R / 0.09) ** 2))
    # rim: thick, white-cyan, brighter on top
    rim = cov(np.abs(R - (KNOB - 0.035)) - 0.035)
    c.over(lerp(AZURE, ICE, 0.45 + 0.55 * Y), rim)
    # specular crescent top-left
    sp = np.hypot((X + 0.22) / 1.25, Y - 0.36)
    c.add(np.ones(3), 0.45 * smooth(0.26, 0.05, sp) * body)
    return c


def glow():
    c = Canvas()
    wide = np.exp(-(A / 0.75) ** 2)
    ang = np.exp(-(A / 0.45) ** 2)
    # a faint wedge of light in the well, pointing the way the stick is pushed
    c.add(AZURE, 0.30 * wide * smooth(0.15, RING - 0.02, R) * cov(R - RING))
    c.add(AZURE, 0.75 * wide * np.exp(-((R - RING) / 0.08) ** 2))
    c.add(CYAN, 0.95 * ang * np.exp(-((R - RING) / 0.035) ** 2))
    c.add(np.ones(3), 0.95 * np.exp(-(A / 0.35) ** 2) * cov(np.abs(R - RING) - 0.02))
    return c


# ---------------------------------------------------------------- preview

FONT = "C:/Windows/Fonts/arialbd.ttf"


def sky(W, H):
    yy = np.linspace(0, 1, H)[:, None, None]
    top, bot = np.array([62, 98, 158]), np.array([28, 34, 54])
    return Image.fromarray(np.broadcast_to(top * (1 - yy) + bot * yy, (H, W, 3)).astype(np.uint8), "RGB").convert("RGBA")


def with_alpha(im, a):
    arr = np.asarray(im, float).copy()
    arr[..., 3] *= a
    return Image.fromarray((arr + 0.5).astype(np.uint8), "RGBA")


def stick(im, tb, tk, tg, cx, cy, radius, push=None, idle=False):
    bs = int(radius * 2 / RING)
    ks = int(radius * 0.91 / KNOB)   # knob body = 0.91 x radius across, as TouchJoystick.KnobBody
    a = 0.75 if idle else 1.0
    im.alpha_composite(with_alpha(tb.resize((bs, bs), Image.LANCZOS), a), (int(cx - bs / 2), int(cy - bs / 2)))
    kx, ky = cx, cy
    if push is not None:
        ang, m = push
        g = tg.rotate(math.degrees(ang), Image.BICUBIC).resize((bs, bs), Image.LANCZOS)
        im.alpha_composite(with_alpha(g, m), (int(cx - bs / 2), int(cy - bs / 2)))
        kx, ky = cx + math.cos(ang) * m * radius, cy - math.sin(ang) * m * radius
    im.alpha_composite(with_alpha(tk.resize((ks, ks), Image.LANCZOS), 0.85 if idle else 1.0),
                       (int(kx - ks / 2), int(ky - ks / 2)))


def preview(tb, tk, tg):
    W, H = 900, 760
    im = sky(W, H)
    dr = ImageDraw.Draw(im)
    dr.text((18, 14), "JOYSTICK - ki core", font=ImageFont.truetype(FONT, 26), fill="white")
    small = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 15)
    # game size (Radius 110)
    stick(im, tb, tk, tg, 170, 260, 110, idle=True)
    dr.text((170, 400), "idle (game size)", font=small, anchor="mm", fill=(200, 210, 230))
    stick(im, tb, tk, tg, 450, 260, 110, push=(math.radians(55), 1.0))
    dr.text((450, 400), "pushed up-right", font=small, anchor="mm", fill=(200, 210, 230))
    stick(im, tb, tk, tg, 730, 260, 110, push=(math.radians(190), 0.45))
    dr.text((730, 400), "half push left", font=small, anchor="mm", fill=(200, 210, 230))
    # close-up
    stick(im, tb, tk, tg, 450, 590, 140, push=(math.radians(100), 0.7))
    return im


def main():
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    res = os.path.join(root, "Assets", "_Project", "Resources", "UI")
    art = os.path.join(root, "ArtSource", "UI", "TouchJoystick")
    os.makedirs(res, exist_ok=True)
    os.makedirs(art, exist_ok=True)
    tb, tk, tg = base().image(512), knob().image(256), glow().image(512)
    tb.save(os.path.join(res, "JoystickBase.png"))
    tk.save(os.path.join(res, "JoystickKnob.png"))
    tg.save(os.path.join(res, "JoystickGlow.png"))
    preview(tb, tk, tg).convert("RGB").save(os.path.join(art, "preview.png"))
    print("wrote JoystickBase/Knob/Glow.png + preview.png")


if __name__ == "__main__":
    main()
