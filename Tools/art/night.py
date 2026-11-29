"""Ironclad's night pictures (the app icon, the loading screen): the train rendered in Blender, a moonlit frontier
painted round it. Used by Tools/art/app_icon.py and Tools/art/loading_art.py."""
import json
import math
import os
import random
import re
import subprocess

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
TRAIN = os.path.join(ROOT, "art-src", "free", "train-kit", "Models", "GLB format")
GUNS = os.path.join(ROOT, "art-src", "free", "tower-defense-kit", "Models", "GLB format")
NAVY = [0.16, 0.26, 0.7]
KIT = 3.0          # the kit's models, three times their own size: a rail tile is then 12 long, the engine 7.8

# What rides behind the engine, in order: (wagon model, gun model or None, gun scale, gun turn).
WAGONS = [("train-carriage-flatbed", "weapon-cannon", 1.6, 110), ("train-carriage-box", None, 0, 0),
          ("train-carriage-flatbed-wood", "weapon-turret", 1.3, 40), ("train-carriage-coal", None, 0, 0),
          ("train-carriage-flatbed", "weapon-ballista", 1.3, -60), ("train-carriage-tank", None, 0, 0)]


def train_scene(out, width, height, wagons, camera, samples=96):
    parts = [{"file": os.path.join(TRAIN, "train-locomotive-b.glb"), "at": [0, 0, 0.3], "scale": KIT,
              "swaps": [{"hue": 0.0, "width": 0.06, "to": NAVY}], "shade": 0.85}]
    y = 3.9
    for wagon, gun, gun_scale, turn in WAGONS[:wagons]:
        y += 4.5
        parts.append({"file": os.path.join(TRAIN, wagon + ".glb"), "at": [0, y, 0.3], "scale": KIT, "shade": 0.6})
        if gun:
            parts.append({"file": os.path.join(GUNS, gun + ".glb"), "at": [0, y + 0.2, 1.75], "scale": KIT * gun_scale,
                          "turn": turn, "shade": 0.75, "tip": True})
        y += 4.0
    for k in range(-3, int(y / 12) + 7):
        parts.append({"file": os.path.join(TRAIN, "railroad-straight.glb"), "at": [0, k * 12, 0], "scale": KIT, "shade": 0.7})
    return {"out": out, "width": width, "height": height, "samples": samples, "camera": camera, "parts": parts,
            "lights": [{"from": [-6, 7, 5], "power": 2.0, "colour": [0.6, 0.72, 1.0], "soft": 5},
                       {"from": [8, -6, 2.0], "power": 0.9, "colour": [1.0, 0.76, 0.46], "soft": 30}],
            "ambient": [0.12, 0.16, 0.32, 0.38]}


def mix(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


class Night:
    SKY_TOP, SKY_LOW = (10, 16, 40), (44, 78, 112)
    MESA, GROUND, GROUND_FAR = (22, 26, 52), (20, 22, 34), (30, 36, 58)

    def __init__(self, w, h, horizon, moon, seed):
        self.w, self.h = w, h
        self.horizon = int(h * horizon)
        self.moon = (moon[0] * w, moon[1] * h, moon[2] * min(w, h))
        self.rng = random.Random(seed)
        self.img = Image.new("RGB", (w, h))

    @staticmethod
    def render(scene, tmp):
        path = os.path.join(tmp, "scene.json")
        json.dump(scene, open(path, "w"))
        log = subprocess.run(["blender", "-b", "--factory-startup", "-P", os.path.join(ROOT, "Tools", "blender", "studio_shot.py"), "--", path],
                             capture_output=True, text=True)
        if not os.path.exists(scene["out"]):
            raise SystemExit("Blender made no picture:\n" + log.stdout[-3000:] + log.stderr[-2000:])
        tips = {m.group(1): tuple(float(m.group(k)) for k in range(2, 6))
                for m in re.finditer(r"\[tip\] (\S+) ([\d.-]+) ([\d.-]+) ([\d.-]+) ([\d.-]+)", log.stdout)}
        return {"image": Image.open(scene["out"]).convert("RGBA"), "tips": tips}

    def paint_sky(self):
        d = ImageDraw.Draw(self.img)
        for y in range(self.horizon + 1):
            d.line([(0, y), (self.w, y)], fill=mix(self.SKY_TOP, self.SKY_LOW, (y / self.horizon) ** 1.6))
        stars = Image.new("RGBA", self.img.size, (0, 0, 0, 0))
        sd = ImageDraw.Draw(stars)
        for _ in range(int(self.w * self.h / 9000)):
            x, y = self.rng.uniform(0, self.w), self.rng.uniform(0, self.horizon * 0.8)
            r = self.rng.choice((1, 1, 1.5, 2, 2.5)) * self.w / 1024
            sd.ellipse([x - r, y - r, x + r, y + r], fill=(236, 240, 255, int(120 + 120 * (1 - y / self.horizon))))
        self.img.paste(stars, (0, 0), stars)
        mx, my, mr = self.moon
        glow = Image.new("L", self.img.size, 0)
        ImageDraw.Draw(glow).ellipse([mx - mr * 2.6, my - mr * 2.6, mx + mr * 2.6, my + mr * 2.6], fill=90)
        self.img.paste((120, 150, 190), (0, 0), glow.filter(ImageFilter.GaussianBlur(mr * 0.9)))
        d = ImageDraw.Draw(self.img)
        d.ellipse([mx - mr, my - mr, mx + mr, my + mr], fill=(240, 238, 218))
        for dx, dy, k in ((-0.3, -0.2, 0.22), (0.25, 0.15, 0.16), (-0.05, 0.4, 0.12), (0.4, -0.35, 0.09)):
            cx, cy, cr = mx + dx * mr, my + dy * mr, k * mr
            d.ellipse([cx - cr, cy - cr, cx + cr, cy + cr], fill=(214, 214, 198))
        # Long thin clouds drifting across the moon's light.
        clouds = Image.new("L", self.img.size, 0)
        cd = ImageDraw.Draw(clouds)
        for _ in range(7):
            y = self.rng.uniform(self.h * 0.08, self.horizon * 0.75)
            x = self.rng.uniform(-0.2, 0.9) * self.w
            length, thick = self.rng.uniform(0.25, 0.55) * self.w, self.rng.uniform(0.008, 0.02) * self.h
            cd.ellipse([x, y - thick, x + length, y + thick], fill=self.rng.randint(60, 120))
        self.img.paste((70, 92, 132), (0, 0), clouds.filter(ImageFilter.GaussianBlur(self.h * 0.006)))

    def paint_country(self):
        d = ImageDraw.Draw(self.img)
        h0 = self.horizon
        x = -self.w * 0.05
        while x < self.w * 1.05:
            width = self.rng.uniform(0.12, 0.3) * self.w
            height = self.rng.uniform(0.03, 0.1) * self.h
            if self.rng.random() < 0.7:
                d.polygon([(x, h0 + 2), (x + width * 0.14, h0 - height), (x + width * 0.86, h0 - height), (x + width, h0 + 2)], fill=self.MESA)
            x += width * self.rng.uniform(0.7, 1.2)
        for y in range(h0, self.h):
            d.line([(0, y), (self.w, y)], fill=mix(self.GROUND_FAR, self.GROUND, ((y - h0) / max(1, self.h - h0)) ** 0.7))
        # Moonlight lying on the far plain.
        sheen = Image.new("L", self.img.size, 0)
        ImageDraw.Draw(sheen).ellipse([self.moon[0] - self.w * 0.5, h0 - self.h * 0.01, self.moon[0] + self.w * 0.5, h0 + self.h * 0.06], fill=70)
        self.img.paste((84, 104, 140), (0, 0), sheen.filter(ImageFilter.GaussianBlur(self.h * 0.02)))

    def add_train(self, train, at):
        self.img.paste(train.convert("RGB"), at, train.getchannel("A"))
        self.train_at = at

    def lamp_spots(self, train):
        px = train.load()
        xs, ys = [], []
        for y in range(0, train.height, 2):
            for x in range(0, train.width, 2):
                r, g, b, a = px[x, y]
                if a > 200 and r > 120 and 50 < g < r * 0.85 and r - b > 80:
                    xs.append(x)
                    ys.append(y)
        if not xs:
            return []
        # Two lamps side by side: split at the middle of the orange pixels.
        mid = sorted(xs)[len(xs) // 2]
        spots = []
        for side in (lambda v: v <= mid, lambda v: v > mid):
            pts = [(x, y) for x, y in zip(xs, ys) if side(x)]
            if pts:
                spots.append((sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)))
        return spots

    def headlamp(self, train, reach=1.0, angle=200):
        """A warm beam from the lamps, thrown along the track toward the lower left, and a glow on each lamp."""
        spots = self.lamp_spots(train)
        if not spots:
            print("night: no lamp found in the render")
            return
        ox, oy = getattr(self, "train_at", (0, 0))
        cx = sum(s[0] for s in spots) / len(spots) + ox
        cy = sum(s[1] for s in spots) / len(spots) + oy
        length = reach * self.w
        beam = Image.new("L", self.img.size, 0)
        bd = ImageDraw.Draw(beam)
        for spread, alpha in ((15, 70), (9, 90), (4, 110)):
            a0, a1 = math.radians(angle - spread), math.radians(angle + spread)
            bd.polygon([(cx, cy), (cx + math.cos(a0) * length, cy - math.sin(a0) * length), (cx + math.cos(a1) * length, cy - math.sin(a1) * length)], fill=alpha)
        fade = Image.new("L", self.img.size, 0)
        fd = ImageDraw.Draw(fade)
        for k in range(40, 0, -1):
            r = length * k / 40
            fd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=int(255 * (1 - k / 40) ** 0.8))
        beam = ImageChops.multiply(beam, fade).filter(ImageFilter.GaussianBlur(self.w * 0.006))
        light = Image.new("RGB", self.img.size, (255, 214, 130))
        self.img = Image.composite(ImageChops.screen(self.img, light), self.img, beam)
        glow = Image.new("L", self.img.size, 0)
        gd = ImageDraw.Draw(glow)
        for sx, sy in spots:
            r = self.w * 0.03
            gd.ellipse([sx + ox - r, sy + oy - r, sx + ox + r, sy + oy + r], fill=200)
        self.img = Image.composite(ImageChops.screen(self.img, Image.new("RGB", self.img.size, (255, 226, 150))), self.img, glow.filter(ImageFilter.GaussianBlur(self.w * 0.012)))

    def muzzle_flash(self, tip, size=0.1):
        """A flash just beyond the muzzle, out along the line from the gun's middle through its tip."""
        ox, oy = getattr(self, "train_at", (0, 0))
        tx, ty, cx, cy = tip
        r = size * self.w
        dx, dy = tx - cx, ty - cy
        n = max(1e-6, math.hypot(dx, dy))
        x, y = tx + ox + dx / n * r * 0.45, ty + oy + dy / n * r * 0.45
        smoke = Image.new("L", self.img.size, 0)
        sd = ImageDraw.Draw(smoke)
        for _ in range(9):
            px, py = x + self.rng.uniform(-0.6, 0.9) * r, y + self.rng.uniform(-0.9, 0.2) * r
            pr = self.rng.uniform(0.25, 0.5) * r
            sd.ellipse([px - pr, py - pr, px + pr, py + pr], fill=self.rng.randint(90, 150))
        self.img.paste((96, 104, 124), (0, 0), smoke.filter(ImageFilter.GaussianBlur(r * 0.12)))
        flash = Image.new("L", self.img.size, 0)
        fd = ImageDraw.Draw(flash)
        points = []
        for k in range(16):
            a = k * math.pi / 8 + 0.2
            rr = r * (0.75 if k % 2 == 0 else 0.3) * self.rng.uniform(0.8, 1.15)
            points.append((x + math.cos(a) * rr, y + math.sin(a) * rr))
        fd.polygon(points, fill=255)
        self.img.paste((255, 150, 40), (0, 0), flash.filter(ImageFilter.GaussianBlur(r * 0.04)))
        core = Image.new("L", self.img.size, 0)
        ImageDraw.Draw(core).ellipse([x - r * 0.28, y - r * 0.28, x + r * 0.28, y + r * 0.28], fill=255)
        self.img.paste((255, 244, 200), (0, 0), core.filter(ImageFilter.GaussianBlur(r * 0.06)))
        halo = Image.new("L", self.img.size, 0)
        ImageDraw.Draw(halo).ellipse([x - r * 1.6, y - r * 1.6, x + r * 1.6, y + r * 1.6], fill=110)
        self.img = Image.composite(ImageChops.screen(self.img, Image.new("RGB", self.img.size, (255, 170, 80))), self.img, halo.filter(ImageFilter.GaussianBlur(r * 0.5)))

    def vignette(self, strength):
        mask = Image.new("L", self.img.size, 0)
        d = ImageDraw.Draw(mask)
        for k in range(30):
            inset = k / 30
            d.rectangle([self.w * inset * 0.12, self.h * inset * 0.12, self.w * (1 - inset * 0.12), self.h * (1 - inset * 0.12)], fill=int(255 * inset))
        mask = mask.filter(ImageFilter.GaussianBlur(self.w * 0.05))
        dark = Image.new("RGB", self.img.size, (4, 6, 16))
        self.img = Image.composite(self.img, Image.blend(self.img, dark, strength), mask)

    def finish(self, w, h):
        return self.img.resize((w, h), Image.LANCZOS)
