"""Instrument voices built on engine.py. Each returns a mono or stereo array for one note."""
import numpy as np
from engine import (SR, hz, saw, square, sine, tri, noise, supersaw, env_adsr, env_exp, sweep, lp, hp, bp,
                    drive, stereo)


def n_of(sec):
    return max(1, int(sec * SR))


def lead_super(midi, dur, rel=0.12, bright=7000, vib=True):
    n = n_of(dur + rel)
    t = np.arange(n) / SR
    bend = 1 + (0.0035 * np.sin(2 * np.pi * 5.6 * t) * np.clip((t - 0.18) / 0.2, 0, 1) if vib else 0)
    x = supersaw(midi, n, 7, 0.24, bend=bend) + supersaw(midi + 12, n, 3, 0.12, bend=bend) * 0.35
    fc = bright * (0.55 + 0.45 * env_exp(n, 0.25)) + 1200
    x = sweep(x, fc, 0.9, "lp", 128)
    e = env_adsr(n, 0.004, 0.25, 0.75, rel, n_of(dur))
    return x * e[:, None] * 0.55


def pluck(midi, dur, rel=0.08, bright=5000):
    n = n_of(dur + rel)
    x = supersaw(midi, n, 3, 0.1)
    fc = 300 + bright * env_exp(n, 0.07)
    x = sweep(x, fc, 1.3, "lp", 64)
    e = env_adsr(n, 0.002, 0.18, 0.25, rel, n_of(dur))
    return x * e[:, None] * 0.6


def pad(chord, dur, fc=2400, att=0.4, rel=0.6):
    n = n_of(dur + rel)
    x = np.zeros((n, 2))
    for m in chord:
        x += supersaw(m, n, 5, 0.18)
    x = lp(x, fc, 2) / len(chord)
    e = env_adsr(n, att, 0.5, 0.85, rel, n_of(dur))
    return x * e[:, None] * 0.7


def screech(midi, dur):
    """Hardstyle screech: distorted saw pair, falling bend, a moving vowel-ish band."""
    n = n_of(dur + 0.04)
    t = np.arange(n) / SR
    bend = 2 ** ((5.0 * np.exp(-t / 0.05) - 0.7 * t / max(dur, 0.01)) / 12)
    f = hz(midi) * bend
    x = saw(f, n) + saw(f * 1.006, n) + square(f * 0.5, n) * 0.6
    x = drive(x * 2.5, 4.0)
    form = sweep(x, 900 + 2600 * (0.5 + 0.5 * np.sin(2 * np.pi * 7 * t)), 4.0, "bp", 64)
    x = lp(x, 6500) * 0.5 + form * 0.9
    e = env_adsr(n, 0.003, 0.05, 0.9, 0.04, n_of(dur))
    return stereo(x * e * 0.42, 0.5, 0.5)


def reverse_bass(midi, dur):
    """The hardstyle off-beat bass: rises into the next kick."""
    n = n_of(dur)
    t = np.arange(n) / SR
    f = hz(midi)
    x = saw(f, n) + saw(f * 1.004, n) + sine(f * 0.5, n) * 1.2
    x = drive(x * 2.0, 3.0)
    x = sweep(x, 300 + 2200 * (t / (dur + 1e-6)) ** 1.5, 1.6, "lp", 128)
    e = (t / (dur + 1e-6)) ** 1.4
    e *= np.minimum(1, (n - np.arange(n)) / (0.006 * SR))
    return x * e * 0.55


def sub(midi, dur, rel=0.03):
    n = n_of(dur + rel)
    x = sine(hz(midi), n) + 0.15 * sine(hz(midi) * 2, n)
    return drive(x, 1.3) * env_adsr(n, 0.004, 0.05, 0.95, rel, n_of(dur)) * 0.6


def gallop_bass(midi, dur, fc=1800, accent=1.0):
    n = n_of(dur)
    x = saw(hz(midi), n) + saw(hz(midi) * 1.003, n) + sine(hz(midi), n)
    x = drive(x * 1.8 * accent, 3.5)
    x = sweep(x, 200 + fc * env_exp(n, 0.06), 1.2, "lp", 64)
    e = env_adsr(n, 0.002, 0.06, 0.6, 0.015, n - n_of(0.015))
    return x * e * 0.5


def power_chord(root, dur, mute=False, fc=3800):
    n = n_of(dur + (0.02 if mute else 0.15))
    x = np.zeros((n, 2))
    for i, (iv, pan) in enumerate(((0, 0.25), (7, 0.75), (12, 0.4), (0, 0.6))):
        s = saw(hz(root + iv) * (1 + 0.003 * (i - 1.5)), n)
        s = drive(s * 4.0, 5.0)
        x += stereo(s, pan)
    x = lp(x, fc, 4)
    x = x + lp(x, 180) * 0.6  # chug body
    e = env_adsr(n, 0.002, 0.08 if mute else 0.3, 0.35 if mute else 0.75, 0.02 if mute else 0.15, n_of(dur))
    return x * e[:, None] * 0.22


def square_lead(midi, dur, rel=0.1, glide_from=None):
    n = n_of(dur + rel)
    t = np.arange(n) / SR
    m = np.full(n, float(midi))
    if glide_from is not None:
        g = n_of(0.06)
        m[:g] = np.linspace(glide_from, midi, g)
    vib = 0.12 * np.sin(2 * np.pi * 6 * t) * np.clip((t - 0.15) / 0.2, 0, 1)
    f = hz(m + vib)
    x = square(f, n, 0.5) * 0.6 + saw(f * 1.005, n) * 0.5
    x = drive(x * 1.5, 2.0)
    x = sweep(x, 1500 + 5000 * env_exp(n, 0.12), 1.4, "lp", 64)
    e = env_adsr(n, 0.004, 0.2, 0.8, rel, n_of(dur))
    return stereo(x * e * 0.4, 0.5, 0.45)


def hoover(chord, dur):
    """Rave hoover stab: detuned PWM-ish saws with the classic pitch dip-and-rise."""
    n = n_of(dur + 0.25)
    t = np.arange(n) / SR
    bend = 2 ** ((-2.5 * np.exp(-t / 0.06) + 0.4 * np.clip(t - dur, 0, None) * -6) / 12)
    x = np.zeros((n, 2))
    for m in chord:
        for k, d in enumerate((-0.18, -0.06, 0.07, 0.19)):
            f = hz(m + d) * bend
            s = saw(f, n) + square(f * 0.5, n, 0.3 + 0.15 * np.sin(2 * np.pi * (1.3 + k) * t)) * 0.5
            x += stereo(s, 0.2 + 0.2 * k)
    x = lp(x, 5200, 2) / (len(chord) * 3)
    x = drive(x * 1.6, 1.8)
    e = env_adsr(n, 0.01, 0.3, 0.7, 0.25, n_of(dur))
    return x * e[:, None] * 0.6


def zap(midi, dur):
    n = n_of(dur + 0.05)
    t = np.arange(n) / SR
    f = hz(midi) * 2 ** (12 * np.exp(-t / 0.015) / 12)
    x = square(f, n, 0.25)
    x = sweep(x, 800 + 6000 * env_exp(n, 0.05), 2.0, "lp", 64)
    e = env_adsr(n, 0.001, 0.12, 0.5, 0.05, n_of(dur))
    return stereo(x * e * 0.4, 0.5, 0.5)


def reese(midi, dur, rate=0.4):
    n = n_of(dur + 0.05)
    t = np.arange(n) / SR
    f = hz(midi)
    x = saw(f * 2 ** (0.13 / 12), n) + saw(f * 2 ** (-0.13 / 12), n) + sine(f, n) * 0.8
    x = drive(x * 1.5, 2.5)
    x = sweep(x, 350 + 1400 * (0.5 + 0.5 * np.sin(2 * np.pi * rate * t)), 1.5, "lp", 128)
    e = env_adsr(n, 0.01, 0.1, 0.9, 0.05, n_of(dur))
    return stereo(x * e * 0.45, 0.5, 0.3)


def acid_bar(steps, step_s, cutoff, reso=9.0, slide_s=0.05):
    """Monophonic TB-style line for one bar. steps = list of 16 (midi or None, accent bool, slide bool).
    cutoff = base cutoff Hz for this bar."""
    n = n_of(step_s * 16 + 0.05)
    m = np.full(n, np.nan)
    env = np.zeros(n)
    amp = np.zeros(n)
    last = None
    for i, (note, acc, sl) in enumerate(steps):
        a = n_of(step_s * i)
        b = n_of(step_s * (i + 1)) if i < 15 else n
        if note is None:
            last = None
            continue
        seg = b - a
        mm = np.full(seg, float(note))
        if last is not None and steps[i - 1][2]:   # slide from the previous note
            g = min(seg, n_of(slide_s))
            mm[:g] = np.linspace(last, note, g)
        m[a:b] = mm
        retrig = not (last is not None and steps[i - 1][2])
        k = np.arange(seg) / SR
        if retrig:
            env[a:b] = np.exp(-k / (0.16 if acc else 0.09)) * (1.6 if acc else 1.0)
        else:
            env[a:b] = env[a - 1] * np.exp(-k / 0.2) if a > 0 else 0
        gate = seg if sl else int(seg * 0.65)
        amp[a:a + gate] = 1.25 if acc else 0.9
        last = note
    filled = np.where(np.isnan(m), 45.0, m)
    f = hz(filled)
    x = saw(f, n) * 0.7 + square(f, n) * 0.3
    fc = cutoff * (0.35 + 1.4 * env) + 120
    x = sweep(x, np.clip(fc, 80, 12000), reso, "lp", 32)
    amp = sweep(amp, 180.0, 0.7, "lp", 256)  # de-click
    x = drive(x * amp * 1.6, 2.2)
    return x * 0.38
