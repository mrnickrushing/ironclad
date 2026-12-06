#!/usr/bin/env python3
"""Christmas on the line: installs the season's pictures and music from art-src/xmas/ (ignored by git).

Made with Higgsfield on 2026-12-06 (prompts in art-src/xmas/prompts.sh, kept below in short):
    loading.png      GPT Image 2, 16:9 2k high, 7 credits, reference Assets/Resources/UI/Loading/hero.jpg: Christmas Eve
                     on the snowy frontier, the navy armoured train in garlands and lanterns with a present on board,
                     guns firing at raiders in the snow, a full moon; the top third open sky for the title.
    card.png         GPT Image 2, 16:9, 7 credits: the decorated train at blue dusk in a snowy valley, no raiders.
    detail.png       the same picture, 9:16, 7 credits.
    music_day.m4a    Sonilo Music, 60 s: a merry Western Christmas reel (sleigh bells, banjo, fiddle, glockenspiel).
    music_night.m4a  Sonilo Music, 60 s: a gentle Christmas night (music box, guitar, celesta).

Writes
    Assets/Resources/UI/Loading/hero_christmas.jpg      the loading screen in December (2048 wide, like hero.jpg)
    Assets/Resources/Audio/Music/christmas_day.ogg      in place of day.ogg (while the train rolls) in the season
    Assets/Resources/Audio/Music/christmas_night.ogg    in place of night.ogg (at the depot and in stations)
    docs/appstore/christmas/event_card.jpg              App Store in-app event card, 1920x1080
    docs/appstore/christmas/event_detail.jpg            App Store in-app event details page, 1080x1920

    python3 -I Tools/art/christmas_art.py           # needs pillow, numpy and ffmpeg
"""
import os
import subprocess
import tempfile
import wave

import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "art-src", "xmas")
RATE, FADE, LOUD = 44100, 2.5, -15.0      # the loops are levelled a little under day.ogg (-13.7 LUFS): it plays under the guns


def cover(img, w, h):
    """Scales and crops to fill w x h, keeping the middle."""
    k = max(w / img.width, h / img.height)
    img = img.resize((round(img.width * k), round(img.height * k)), Image.LANCZOS)
    x, y = (img.width - w) // 2, (img.height - h) // 2
    return img.crop((x, y, x + w, y + h))


def pictures():
    hero = Image.open(os.path.join(SRC, "loading.png")).convert("RGB")
    w = 2048
    hero.resize((w, round(hero.height * w / hero.width)), Image.LANCZOS).save(
        os.path.join(ROOT, "Assets", "Resources", "UI", "Loading", "hero_christmas.jpg"), quality=90, optimize=True, progressive=True)
    out = os.path.join(ROOT, "docs", "appstore", "christmas")
    os.makedirs(out, exist_ok=True)
    cover(Image.open(os.path.join(SRC, "card.png")).convert("RGB"), 1920, 1080).save(os.path.join(out, "event_card.jpg"), quality=92)
    cover(Image.open(os.path.join(SRC, "detail.png")).convert("RGB"), 1080, 1920).save(os.path.join(out, "event_detail.jpg"), quality=92)


def loop(name, out):
    """A seamless loop: the last FADE seconds are blended into the first FADE, and the loop starts just after them."""
    tmp = tempfile.mkdtemp()
    raw = os.path.join(tmp, "raw.wav")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", os.path.join(SRC, name), "-ac", "2", "-ar", str(RATE),
                    "-af", "loudnorm=I=%g:TP=-2:LRA=11" % LOUD, raw], check=True)
    with wave.open(raw) as f:
        x = np.frombuffer(f.readframes(f.getnframes()), dtype=np.int16).reshape(-1, 2).astype(np.float32)
    d = int(FADE * RATE)
    y = x[d:].copy()
    t = np.linspace(0, 1, d, dtype=np.float32)[:, None]
    y[-d:] = x[-d:] * np.cos(t * np.pi / 2) + x[:d] * np.sin(t * np.pi / 2)      # equal power
    seam = os.path.join(tmp, "loop.wav")
    with wave.open(seam, "wb") as f:
        f.setnchannels(2); f.setsampwidth(2); f.setframerate(RATE)
        f.writeframes(np.clip(y, -32768, 32767).astype(np.int16).tobytes())
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", seam, "-c:a", "libvorbis", "-q:a", "5", out], check=True)
    print("music", os.path.relpath(out, ROOT), "%.1f s" % (len(y) / RATE))


def main():
    pictures()
    music = os.path.join(ROOT, "Assets", "Resources", "Audio", "Music")
    loop("music_day.m4a", os.path.join(music, "christmas_day.ogg"))
    loop("music_night.m4a", os.path.join(music, "christmas_night.ogg"))
    print("pictures installed")


if __name__ == "__main__":
    main()
