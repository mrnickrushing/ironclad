#!/usr/bin/env python3
"""Ironclad's two music loops, synthesised from scratch (no samples, nothing to license), into
Assets/Resources/Audio/Music/<name>.ogg:

    day     a fiddle reel in A, 4/4 at 132: fiddle tune, accordion chords on the off-beats, a walking upright bass,
            washboard scrapes and a rim knock. Plays while the train rolls.
    night   a slow waltz in F, 3/4 at 84: accordion swells on two and three, bass on one, the fiddle in long notes.
            Plays at the depot and in stations.

    python3 -I Tools/art/score.py [day|night]       # needs numpy, scipy and ffmpeg

The loop is rendered three times over and the middle pass kept, so the reverb and every ringing note that crosses
the seam are already there when it starts again: no click at the join.
"""
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy.signal import butter, lfilter, sosfilt

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Audio", "Music")
PITCH = {"C": 0, "C#": 1, "D": 2, "D#": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "G#": 8, "A": 9, "A#": 10, "B": 11}


def freq(midi):
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


def midi(name, octave):
    return 12 * (octave + 1) + PITCH[name]


def band(x, lo=None, hi=None, order=2):
    if lo and hi:
        sos = butter(order, [lo / (RATE / 2), hi / (RATE / 2)], "bandpass", output="sos")
    elif lo:
        sos = butter(order, lo / (RATE / 2), "highpass", output="sos")
    else:
        sos = butter(order, hi / (RATE / 2), "lowpass", output="sos")
    return sosfilt(sos, x)


def shape(n, rise, fall, curve=1.0):
    """An amplitude curve over n samples: a linear rise, a flat middle, an exponential-ish fall."""
    e = np.ones(n)
    r, f = min(n, int(rise * RATE)), min(n, int(fall * RATE))
    if r:
        e[:r] = np.linspace(0, 1, r) ** curve
    if f:
        e[n - f:] *= np.linspace(1, 0, f) ** 1.6
    return e


# ------------------------------------------------------------------------------------------------ instruments


def fiddle(m, seconds, rng, bow=1.0):
    """A bowed string: a bright harmonic series with a vibrato that arrives late, a little bow hiss, and a body
    resonance (two broad peaks) to make it woody rather than buzzy."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    vib = 1 + 0.0045 * np.sin(2 * np.pi * 5.6 * t + rng.uniform(0, 6)) * np.clip((t - 0.12) / 0.25, 0, 1)
    phase = 2 * np.pi * np.cumsum(freq(m) * vib) / RATE
    tone = sum((0.92 ** h) / h * np.sin(h * phase) for h in range(1, 14))
    hiss = band(rng.standard_normal(n), 2500, 7000) * 0.04
    body = band(tone, 380, 620) * 0.9 + band(tone, 2400, 3600) * 0.5 + tone * 0.25
    return (body + hiss) * shape(n, 0.035 / bow, 0.08) * (0.8 + 0.2 * bow)


def accordion(ms, seconds, rng, breath=0.03):
    """Free reeds: each note two square-ish reeds tuned a few cents apart (the 'wet' musette beat)."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    out = np.zeros(n)
    for m in ms:
        for cents in (-6, 7):
            f = freq(m) * 2 ** (cents / 1200)
            ph = 2 * np.pi * f * t + rng.uniform(0, 6)
            out += np.tanh(2.2 * np.sin(ph)) * 0.6 + 0.25 * np.sin(2 * ph)
    out = band(out, 120, 3800)
    return out * shape(n, breath, 0.09, 0.7) / max(1, len(ms))


def upright(m, seconds):
    """A plucked upright bass: the fundamental and an octave falling away, and a short finger thump."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    f = freq(m)
    tone = np.sin(2 * np.pi * f * t) * np.exp(-t * 3.2) + 0.4 * np.sin(4 * np.pi * f * t) * np.exp(-t * 7)
    thump = np.sin(2 * np.pi * 70 * t) * np.exp(-t * 60) * 0.5
    return (tone + thump) * shape(n, 0.004, 0.05)


def washboard(seconds, rng, hard=1.0):
    """A thimble raked down the board: a quick ratchet of tiny clicks through a hollow tin resonance."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    clicks = (np.sin(2 * np.pi * (150 + 90 * hard) * t) > 0.2).astype(float) * rng.uniform(0.5, 1, n)
    grit = band(clicks * rng.standard_normal(n), 1800, 9000)
    return grit * np.exp(-t * (26 / hard))


def rim(seconds=0.12):
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    return (np.sin(2 * np.pi * 1650 * t) + 0.6 * np.sin(2 * np.pi * 410 * t)) * np.exp(-t * 55)


# ------------------------------------------------------------------------------------------------ arranging


class Tape:
    """A stereo tape the parts are laid onto; sounds are panned as they go down."""

    def __init__(self, seconds):
        self.lr = np.zeros((int(seconds * RATE), 2))

    def lay(self, at, mono, gain, pan=0.0):
        i = int(at * RATE)
        if i >= len(self.lr) or i < 0:
            return
        j = min(len(self.lr), i + len(mono))
        left, right = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
        self.lr[i:j, 0] += mono[:j - i] * gain * left
        self.lr[i:j, 1] += mono[:j - i] * gain * right


def hall(lr, size=1.0, mix=0.25):
    """A small wooden hall: four feedback combs per side (different lengths left and right) into two all-passes."""
    out = np.zeros_like(lr)
    for side, combs in enumerate(((1116, 1188, 1277, 1356), (1139, 1211, 1300, 1379))):
        wet = np.zeros(len(lr))
        for d in combs:
            d = int(d * size)
            a = np.zeros(d + 1); a[0] = 1; a[d] = -0.8
            wet += lfilter([1.0], a, band(lr[:, side], hi=4200, order=1))
        for d, g in ((556, 0.5), (225, 0.5)):
            b = np.zeros(d + 1); b[0] = -g; b[d] = 1
            a = np.zeros(d + 1); a[0] = 1; a[d] = -g
            wet = lfilter(b, a, wet)
        out[:, side] = lr[:, side] * (1 - mix) + wet * mix / 4
    return out


def press(name, loop):
    loop = loop - loop.mean(axis=0)
    loop *= 0.7 / np.abs(loop).max()
    os.makedirs(OUT, exist_ok=True)
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as f:
        tmp = f.name
    with wave.open(tmp, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((np.clip(loop, -1, 1) * 32767).astype("<i2").tobytes())
    dest = os.path.join(OUT, name + ".ogg")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", "5", dest], check=True)
    os.unlink(tmp)
    print("%s: %.1f s, %d KB" % (name, len(loop) / RATE, os.path.getsize(dest) // 1024))


def render(name, beats_per_bar, bpm, bars, play, wet, size):
    """play(tape, start_of_bar, bar_index, beat, rng) lays one bar; the loop is laid three times and the middle kept."""
    beat = 60.0 / bpm
    bar_len = beat * beats_per_bar
    loop_len = bar_len * bars
    tape = Tape(loop_len * 3 + 4)
    for lap in range(3):
        rng = np.random.default_rng(7)                    # the same performance every lap, so the seam matches
        for b in range(bars):
            play(tape, lap * loop_len + b * bar_len, b, beat, rng)
    mixed = hall(tape.lr, size, wet)
    mixed = np.stack([band(mixed[:, c], 30, 11000) for c in range(2)], axis=1)
    n = int(loop_len * RATE)
    press(name, mixed[n:2 * n].copy())


# ------------------------------------------------------------------------------------------------ the tunes

A, D, E, F_SHARP_MIN = (midi("A", 3), [0, 4, 7]), (midi("D", 3), [0, 4, 7]), (midi("E", 3), [0, 4, 7, 10]), (midi("F#", 3), [0, 3, 7])
REEL_CHORDS = [A, A, D, A, A, F_SHARP_MIN, E, E, A, A, D, D, A, E, A, A]
# The reel's tune, two notes to a beat, as MIDI numbers (0 = rest); one row per bar.
REEL_TUNE = [
    [76, 73, 69, 73, 76, 78, 81, 78], [76, 73, 71, 69, 71, 73, 76, 0], [74, 78, 81, 78, 74, 78, 81, 83], [81, 78, 76, 73, 76, 0, 76, 78],
    [81, 76, 73, 76, 81, 83, 85, 81], [78, 73, 69, 73, 78, 81, 78, 76], [76, 80, 83, 80, 76, 74, 71, 74], [76, 0, 80, 83, 86, 83, 80, 76],
    [69, 73, 76, 81, 76, 73, 69, 73], [76, 78, 76, 73, 71, 69, 71, 73], [74, 78, 81, 86, 81, 78, 74, 78], [81, 83, 81, 78, 74, 78, 81, 0],
    [85, 83, 81, 76, 73, 76, 81, 85], [83, 80, 76, 74, 71, 74, 76, 80], [81, 76, 73, 69, 73, 76, 73, 71], [69, 0, 0, 0, 64, 68, 71, 74],
]


def reel_bar(tape, t0, b, beat, rng):
    root, chord = REEL_CHORDS[b]
    nxt = REEL_CHORDS[(b + 1) % len(REEL_CHORDS)][0]
    # Walking bass: root, fifth, octave-ish, then a step toward the next bar's root.
    walk = [root - 12, root - 5, root, nxt - 12 + (1 if nxt > root else -1)]
    for q, m in enumerate(walk):
        tape.lay(t0 + q * beat, upright(m, beat * 1.05), 0.55, -0.1)
    # Accordion: short chords on the off-beats ("and" of each beat), louder on the backbeat.
    voicing = [root + 12 + i for i in chord[:3]]
    for q in range(4):
        tape.lay(t0 + (q + 0.5) * beat, accordion(voicing, beat * 0.38, rng, 0.012), 0.26 if q % 2 else 0.2, 0.35)
    # Washboard: eighths, scraped down on the beat, flicked up between.
    for q in range(8):
        tape.lay(t0 + q * beat / 2 + (0.018 if q % 2 else 0), washboard(beat * 0.45, rng, 1.0 if q % 2 == 0 else 0.6), 0.09 if q % 2 == 0 else 0.05, -0.4)
    tape.lay(t0 + beat, rim(), 0.12, 0.2)
    tape.lay(t0 + 3 * beat, rim(), 0.14, 0.2)
    # Fiddle: the tune, with the next note's onset a hair late on the off-beats (a reel's lilt).
    row = REEL_TUNE[b]
    for q, m in enumerate(row):
        if not m:
            continue
        held = 1
        while q + held < len(row) and row[q + held] == 0 and held < 3:
            held += 1
        tape.lay(t0 + q * beat / 2 + (0.022 if q % 2 else 0), fiddle(m, beat / 2 * held + 0.05, rng, 1.3), 0.3 if q % 2 == 0 else 0.24, 0.05)


F, B_FLAT, C7, D_MIN, G_MIN = (midi("F", 3), [0, 4, 7]), (midi("A#", 2), [0, 4, 7]), (midi("C", 3), [0, 4, 7, 10]), (midi("D", 3), [0, 3, 7]), (midi("G", 2), [0, 3, 7])
WALTZ_CHORDS = [F, F, B_FLAT, F, D_MIN, G_MIN, C7, C7, F, F, B_FLAT, G_MIN, F, C7, F, F]
# The waltz tune: (beat in the bar, length in beats, MIDI note).
WALTZ_TUNE = [
    [(0, 2, 72), (2, 1, 69)], [(0, 3, 77)], [(0, 2, 74), (2, 1, 70)], [(0, 3, 72)],
    [(0, 2, 74), (2, 1, 77)], [(0, 1.5, 79), (1.5, 1.5, 74)], [(0, 2, 76), (2, 1, 72)], [(0, 3, 70)],
    [(0, 2, 69), (2, 1, 72)], [(0, 3, 77)], [(0, 1, 74), (1, 1, 77), (2, 1, 82)], [(0, 3, 79)],
    [(0, 2, 81), (2, 1, 77)], [(0, 2, 79), (2, 1, 76)], [(0, 3, 77)], [(1, 2, 72)],
]


def waltz_bar(tape, t0, b, beat, rng):
    root, chord = WALTZ_CHORDS[b]
    tape.lay(t0, upright(root - 12, beat * 2.6), 0.5, -0.1)
    voicing = [root + 12 + i for i in chord[:3]]
    for q in (1, 2):
        tape.lay(t0 + q * beat, accordion(voicing, beat * 0.9, rng, 0.07), 0.16, 0.3)
    for at, length, m in WALTZ_TUNE[b]:
        tape.lay(t0 + at * beat, fiddle(m, length * beat + 0.15, rng, 0.7), 0.26, -0.05)


if __name__ == "__main__":
    want = sys.argv[1:] or ["day", "night"]
    if "day" in want:
        render("day", 4, 132, len(REEL_CHORDS), reel_bar, wet=0.22, size=0.9)
    if "night" in want:
        render("night", 3, 84, len(WALTZ_CHORDS), waltz_bar, wet=0.34, size=1.15)
