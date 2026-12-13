"""Google Play screenshots with captions: each App Store phone shot (docs/appstore/screens/iphone_N.jpg) on a
1920x1080 canvas under an iron caption band with a brass rule, in the game's own type (Patua One, Bree Serif).

    python3 Tools/art/play_shots.py        -> docs/play/screens/phone_1..6.jpg (upload: play-publish images com.rushingtech.ironclad docs/play/screens)
"""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "docs", "appstore", "screens")
OUT = os.path.join(ROOT, "docs", "play", "screens")
HEAD = os.path.join(ROOT, "Assets", "Resources", "Fonts", "PatuaOne-Regular.ttf")
BODY = os.path.join(ROOT, "Assets", "Resources", "Fonts", "BreeSerif-Regular.ttf")

# (source shot, caption, the line under it), in the order a shopper should see them.
SHOTS = [
    (1, "PICK YOUR ROUTE AT EVERY JUNCTION", "Throw the switch: trestle, gulch, freight siding or the safe main line"),
    (2, "EVERY WAGON IS A WEAPON", "Gatling, cannon, mortar, sharpshooter, furnace and more"),
    (4, "TAKE DOWN FOUR BOSSES", "The Baron's Carriage, the Baron's Convoy, the Long Gun and the Mending Wagon"),
    (3, "A TACTIC CARD AT EVERY STATION", "Each one changes how the rest of the run is fought"),
    (6, "COUPLE YOUR TRAIN IN THE ORDER THAT WINS", "Supply and armoured wagons boost their neighbours. Save three formations"),
    (5, "A STRONGER TRAIN EVERY RUN", "Steel from every mile buys upgrades that carry from run to run"),
]

W, H, BAND = 1920, 1080, 196
IRON, IRON_DARK = (43, 36, 31), (26, 21, 18)
BRASS, CREAM, GOLD = (201, 152, 74), (247, 236, 214), (236, 190, 96)


def fit(font_path, text, size, width):
    while size > 20:
        f = ImageFont.truetype(font_path, size)
        if f.getlength(text) <= width: return f
        size -= 2
    return ImageFont.truetype(font_path, size)


def band(draw):
    for y in range(BAND):   # iron plate, a touch lighter at the top
        t = y / BAND
        c = tuple(int(IRON[i] * (1 - t) + IRON_DARK[i] * t) for i in range(3))
        draw.line([(0, y), (W, y)], fill=c)
    draw.rectangle([0, BAND - 8, W, BAND - 1], fill=BRASS)
    draw.rectangle([0, BAND - 8, W, BAND - 6], fill=(240, 200, 120))
    for x in range(40, W, 120):   # rivets along the rule
        draw.ellipse([x - 7, BAND - 30, x + 7, BAND - 16], fill=(120, 92, 52))
        draw.ellipse([x - 5, BAND - 29, x + 4, BAND - 20], fill=BRASS)


def make(n, caption, sub, index):
    shot = Image.open(os.path.join(SRC, "iphone_%d.jpg" % n)).convert("RGB")
    h = int(shot.height * W / shot.width)
    shot = shot.resize((W, h), Image.LANCZOS)
    canvas = Image.new("RGB", (W, H), IRON_DARK)
    top = H - (H - BAND)
    canvas.paste(shot.crop((0, (h - (H - BAND)) // 2, W, (h - (H - BAND)) // 2 + H - BAND)), (0, top))
    shade = Image.new("L", (W, 40), 0)   # a soft shadow under the band
    sd = ImageDraw.Draw(shade)
    for y in range(40): sd.line([(0, y), (W, y)], fill=int(110 * (1 - y / 40)))
    canvas.paste((0, 0, 0), (0, BAND, W, BAND + 40), shade)
    d = ImageDraw.Draw(canvas)
    band(d)
    f = fit(HEAD, caption, 78, W - 160)
    d.text((W // 2 + 3, 72 + 4), caption, font=f, fill=(0, 0, 0), anchor="mm")
    d.text((W // 2, 72), caption, font=f, fill=CREAM, anchor="mm")
    s = fit(BODY, sub, 38, W - 200)
    d.text((W // 2, 140), sub, font=s, fill=GOLD, anchor="mm")
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, "phone_%d.jpg" % index)
    canvas.save(path, quality=92)
    return path


if __name__ == "__main__":
    for i, (n, c, s) in enumerate(SHOTS, 1):
        print(make(n, c, s, i))
