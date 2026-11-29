#!/usr/bin/env python3
"""The interface sounds (Assets/Resources/Audio/*.ogg), made for this game with Seed Audio on Higgsfield.

  python3 -I Tools/art/ui_sounds.py prompts            # prints a higgsfield command for each sound
  python3 -I Tools/art/ui_sounds.py trim <raw-dir>     # <raw-dir>/<name>.wav -> trimmed, faded, normalised .ogg here

Each generated clip is cut to its main hit (the first moment over a quarter of its loudness; the loudest moment for the
click, the peak of the run of bells for star), faded out and encoded with ffmpeg (libvorbis q5)."""
import os, subprocess, sys, wave
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "Resources", "Audio")
TAIL = ", isolated game interface sound, no music"
SOUNDS = {   # name: (seconds kept, prompt)
    "click": (0.06, "one tiny dry metallic latch tick, a single very short crisp click, close microphone, no reverb"),
    "open": (0.45, "a small iron door snapping open, one quick bright metallic clack with a short whoosh, loud and close"),
    "close": (0.40, "a small iron latch clunking shut, single short solid metal clunk"),
    "build": (0.45, "a single blacksmith hammer strike on an anvil, one short bright metallic clang"),
    "chime": (0.40, "a single tiny brass bell ting, bright and very short"),
    "claim": (1.90, "a cheerful old railway station brass hand bell rung briskly three times then ringing out"),
    "coin": (0.30, "one small brass token dropping into a tin cup, single short clink"),
    "coin_2": (0.35, "one small brass coin landing on a wooden counter, single short bright clink"),
    "coin_3": (0.30, "two small brass tokens clinking together once, very short"),
    "confirm": (0.60, "a railway signal lever pulled into place, a solid mechanical clunk with a short ratchet"),
    "dispatch": (0.45, "a quick short pop of a steam valve releasing, a sharp little hiss"),
    "error": (0.32, "a dull low wooden thunk with a short muted buzz"),
    "star": (1.00, "a bright quick ascending run of small brass bells, short celebratory sparkle"),
}


def trim(raw):
    import numpy as np
    for k, (ln, _) in SOUNDS.items():
        w = wave.open(os.path.join(raw, k + ".wav")); sr = w.getframerate()
        a = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(float)
        if w.getnchannels() > 1: a = a.reshape(-1, w.getnchannels()).mean(1)
        a /= np.abs(a).max() + 1e-9
        hop = int(sr * 0.01); env = np.array([np.sqrt((a[i:i + hop] ** 2).mean()) for i in range(0, len(a) - hop, hop)])
        if k == "click": st = int(np.argmax(np.abs(a))) - int(0.003 * sr)
        elif k == "star": st = int(np.argmax(env)) * hop - int(0.65 * sr)
        else: st = int(np.argmax(env > (0.3 if k == "confirm" else 0.25) * env.max())) * hop - int(0.006 * sr)
        seg = a[max(0, st):max(0, st) + int(ln * sr)].copy(); n = len(seg)
        fi = int(0.002 * sr); seg[:fi] *= np.linspace(0, 1, fi)
        fo = int(n * (0.6 if k == "click" else 0.35)); seg[-fo:] *= np.linspace(1, 0, fo) ** 1.5
        seg *= (0.94 if k in ("click", "open", "star") else 0.8) / (np.abs(seg).max() + 1e-9)
        tmp = os.path.join(raw, k + ".cut.wav")
        o = wave.open(tmp, "wb"); o.setnchannels(1); o.setsampwidth(2); o.setframerate(sr); o.writeframes((seg * 32767).astype(np.int16).tobytes()); o.close()
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", "5", os.path.join(OUT, k + ".ogg")], check=True)
        print(k)


if __name__ == "__main__":
    if len(sys.argv) > 2 and sys.argv[1] == "trim": trim(sys.argv[2])
    else:
        for k, (_, p) in SOUNDS.items():
            print(f'higgsfield generate create seed_audio --prompt "{p}{TAIL}" --format wav --sample_rate 44100 --wait --json > {k}.json')
