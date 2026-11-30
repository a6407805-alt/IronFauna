"""Small numpy synth + arranger for IronFauna's original fight music.

Everything is synthesised from scratch (no samples): band-limited saws (polyBLEP), supersaws, block-processed
resonant filters for sweeps, synthetic drums, metal clanks/anvils, risers and impacts, a noise-IR stereo room,
sidechain pumping and a simple master bus. Songs are rendered with a tail that wraps onto the start so the
.ogg loops seamlessly in Unity.
"""
import numpy as np
from scipy import signal

SR = 44100
RNG = np.random.default_rng(1234)


def hz(m):
    return 440.0 * 2.0 ** ((np.asarray(m, dtype=float) - 69.0) / 12.0)


# ----------------------------------------------------------------------------------------------- oscillators
def _phase(freq, n, ph0=0.0):
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    return (ph0 + np.cumsum(f) / SR) % 1.0, f / SR


def saw(freq, n, ph0=None):
    if ph0 is None:
        ph0 = RNG.random()
    t, dt = _phase(freq, n, ph0)
    y = 2.0 * t - 1.0
    dt = np.maximum(dt, 1e-9)
    a = t < dt
    x = t[a] / dt[a]
    y[a] -= x + x - x * x - 1.0
    b = t > 1.0 - dt
    x = (t[b] - 1.0) / dt[b]
    y[b] -= x * x + x + x + 1.0
    return y


def square(freq, n, width=0.5):
    ph = RNG.random()
    s1 = saw(freq, n, ph)
    s2 = saw(freq, n, (ph + width) % 1.0)
    return 0.5 * (s1 - s2)


def sine(freq, n, ph0=0.0):
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    return np.sin(2 * np.pi * (ph0 + np.cumsum(f) / SR))


def tri(freq, n):
    t, _ = _phase(freq, n, RNG.random())
    return 4.0 * np.abs(t - 0.5) - 1.0


def noise(n):
    return RNG.standard_normal(n)


def supersaw(midi, n, voices=7, spread=0.22, bend=None):
    """Stereo detuned saw stack. spread = semitones between outermost voices / 2."""
    out = np.zeros((n, 2))
    base = hz(midi)
    for v in range(voices):
        d = (v / (voices - 1) * 2 - 1) * spread if voices > 1 else 0.0
        f = base * 2 ** (d / 12)
        if bend is not None:
            f = f * bend
        s = saw(f, n)
        pan = 0.5 + 0.45 * (v / (voices - 1) * 2 - 1) if voices > 1 else 0.5
        out[:, 0] += s * np.cos(pan * np.pi / 2)
        out[:, 1] += s * np.sin(pan * np.pi / 2)
    return out / np.sqrt(voices)


# ----------------------------------------------------------------------------------------------- envelopes
def env_adsr(n, a=0.005, d=0.1, s=0.7, r=0.05, gate=None):
    gate = n if gate is None else min(gate, n)
    e = np.zeros(n)
    ia, idd, ir = int(a * SR), int(d * SR), int(r * SR)
    i = 0
    if ia > 0:
        k = min(ia, gate)
        e[:k] = np.linspace(0, 1, ia, endpoint=False)[:k]
        i = k
    if i < gate:
        k = min(idd, gate - i)
        if k > 0:
            e[i:i + k] = 1 - (1 - s) * np.linspace(0, 1, idd, endpoint=False)[:k]
        i += k
        e[i:gate] = s
    lvl = e[gate - 1] if gate > 0 else 0
    k = min(ir, n - gate)
    if k > 0:
        e[gate:gate + k] = lvl * np.linspace(1, 0, ir, endpoint=False)[:k]
    return e


def env_exp(n, tau):
    return np.exp(-np.arange(n) / (tau * SR))


# ----------------------------------------------------------------------------------------------- filters
def biquad_lp(fc, q):
    w = 2 * np.pi * np.clip(fc, 20, SR * 0.45) / SR
    al = np.sin(w) / (2 * q)
    c = np.cos(w)
    b = np.array([(1 - c) / 2, 1 - c, (1 - c) / 2])
    a = np.array([1 + al, -2 * c, 1 - al])
    return b / a[0], a / a[0]


def biquad_hp(fc, q):
    w = 2 * np.pi * np.clip(fc, 20, SR * 0.45) / SR
    al = np.sin(w) / (2 * q)
    c = np.cos(w)
    b = np.array([(1 + c) / 2, -(1 + c), (1 + c) / 2])
    a = np.array([1 + al, -2 * c, 1 - al])
    return b / a[0], a / a[0]


def biquad_bp(fc, q):
    w = 2 * np.pi * np.clip(fc, 20, SR * 0.45) / SR
    al = np.sin(w) / (2 * q)
    c = np.cos(w)
    b = np.array([al, 0, -al])
    a = np.array([1 + al, -2 * c, 1 - al])
    return b / a[0], a / a[0]


def sweep(x, fc, q=0.707, kind="lp", block=64):
    """Time-varying biquad. fc = per-sample cutoff array (or scalar). Works on mono or stereo."""
    if x.ndim == 2:
        return np.stack([sweep(x[:, c], fc, q, kind, block) for c in range(x.shape[1])], axis=1)
    n = len(x)
    fc = np.broadcast_to(np.asarray(fc, dtype=float), (n,))
    design = {"lp": biquad_lp, "hp": biquad_hp, "bp": biquad_bp}[kind]
    y = np.empty(n)
    zi = np.zeros(2)
    for i in range(0, n, block):
        j = min(n, i + block)
        b, a = design(fc[i], q)
        y[i:j], zi = signal.lfilter(b, a, x[i:j], zi=zi)
    return y


def lp(x, fc, order=2):
    sos = signal.butter(order, min(fc, SR * 0.45), "low", fs=SR, output="sos")
    return signal.sosfilt(sos, x, axis=0)


def hp(x, fc, order=2):
    sos = signal.butter(order, fc, "high", fs=SR, output="sos")
    return signal.sosfilt(sos, x, axis=0)


def bp(x, lo, hi, order=2):
    sos = signal.butter(order, [lo, min(hi, SR * 0.45)], "band", fs=SR, output="sos")
    return signal.sosfilt(sos, x, axis=0)


def shelf_db(x, fc, db, kind="low"):
    """Gentle shelf: split with a 1st-order filter and scale one side."""
    g = 10 ** (db / 20)
    sos = signal.butter(1, fc, "low" if kind == "low" else "high", fs=SR, output="sos")
    part = signal.sosfilt(sos, x, axis=0)
    return x + (g - 1) * part


def drive(x, amt):
    return np.tanh(x * amt) / np.tanh(amt)


def stereo(m, pan=0.5, width=0.0):
    out = np.zeros((len(m), 2))
    out[:, 0] = m * np.cos(pan * np.pi / 2)
    out[:, 1] = m * np.sin(pan * np.pi / 2)
    if width > 0:
        d = int(0.011 * SR)
        delayed = np.concatenate([np.zeros(d), m[:-d]]) if len(m) > d else m
        out[:, 1] = out[:, 1] * (1 - width) + delayed * width * np.sin(pan * np.pi / 2)
    return out


# ----------------------------------------------------------------------------------------------- drums
def kick_edm(len_s=0.45, punch=1.0, tune=45.0):
    n = int(len_s * SR)
    t = np.arange(n) / SR
    f = tune + 260 * np.exp(-t / 0.022) + 60 * np.exp(-t / 0.08)
    body = sine(f, n) * env_exp(n, 0.16) ** 0.8
    click = hp(noise(n), 2500) * env_exp(n, 0.004) * 0.6
    k = drive(body * 1.4 + click * punch, 1.8)
    k *= np.minimum(1, (n - np.arange(n)) / (0.02 * SR))
    return k


def kick_hard(len_s=0.42, tune=46.25):
    """Hardstyle kick: fast pitch punch into a long distorted tail at the root."""
    n = int(len_s * SR)
    t = np.arange(n) / SR
    f = tune + 900 * np.exp(-t / 0.012) + 120 * np.exp(-t / 0.05) - 6 * t
    body = sine(f, n)
    tail = drive(body * 1.0, 9.0)
    tail = lp(tail, 2600)
    tail = sweep(tail, 1800 * np.exp(-t / 0.25) + 220, 1.2, "lp", 128)
    amp = np.clip(1.15 - t / len_s, 0, 1) ** 1.3
    attack = hp(noise(n), 1800) * env_exp(n, 0.006) * 0.8
    k = tail * amp * 0.95 + attack
    k = drive(k * 1.2, 1.6)
    fade = int(0.015 * SR)
    k[-fade:] *= np.linspace(1, 0, fade)
    return k


def snare(len_s=0.28, tone=190, crack=1.0):
    n = int(len_s * SR)
    t = np.arange(n) / SR
    body = sine(tone * (1 + 0.6 * np.exp(-t / 0.01)), n) * env_exp(n, 0.06)
    nz = bp(noise(n), 1200, 9000) * env_exp(n, 0.09) * crack
    return drive(body * 0.7 + nz * 0.8, 1.6)


def clap(len_s=0.3):
    n = int(len_s * SR)
    nz = bp(noise(n), 900, 6000)
    e = np.zeros(n)
    for off in (0.0, 0.009, 0.019, 0.03):
        i = int(off * SR)
        e[i:] += env_exp(n - i, 0.012 if off < 0.03 else 0.11)
    return drive(nz * e * 0.6, 1.5)


def hat(len_s=0.05, open_=False):
    n = int((0.35 if open_ else len_s) * SR)
    nz = hp(noise(n), 7000, 4)
    metal = sum(square(f, n) for f in (3150, 4210, 5280, 6410)) * 0.15
    x = hp(nz * 0.8 + metal, 6000) * env_exp(n, 0.12 if open_ else 0.018)
    return x * 0.5


def ride(len_s=0.6):
    n = int(len_s * SR)
    metal = sum(sine(f, n) for f in (2110, 3370, 5220, 7180, 8700)) / 5
    return hp(metal * 0.4 + hp(noise(n), 6000) * 0.25, 3000) * env_exp(n, 0.28) * 0.45


def crash(len_s=2.4):
    n = int(len_s * SR)
    x = hp(noise(n), 3500) * env_exp(n, 0.7) + hp(noise(n), 8000) * env_exp(n, 0.25) * 0.5
    return x * 0.35


def tom(freq=110, len_s=0.4):
    n = int(len_s * SR)
    t = np.arange(n) / SR
    return drive(sine(freq * (1 + 0.5 * np.exp(-t / 0.03)), n) * env_exp(n, 0.13), 1.5)


def clank(freq=420, len_s=0.6, bright=1.0):
    """Struck metal: inharmonic partials + a noise strike (anvils, robot joints)."""
    n = int(len_s * SR)
    ratios = (1.0, 2.76, 5.40, 8.93, 13.34)
    x = np.zeros(n)
    for i, r in enumerate(ratios):
        x += sine(freq * r, n, RNG.random()) * env_exp(n, len_s * 0.35 / (1 + i * 0.6)) / (1 + i * 0.5)
    x += hp(noise(n), 3000) * env_exp(n, 0.008) * bright
    return x * 0.35


def riser(len_s, lo=300, hi=9000, tone_from=48, tone_to=84):
    n = int(len_s * SR)
    t = np.linspace(0, 1, n)
    fc = lo * (hi / lo) ** (t ** 1.6)
    nz = sweep(noise(n), fc, 2.5, "bp", 128) * 0.6
    pitch = hz(tone_from + (tone_to - tone_from) * t ** 1.4)
    tone = supersaw(0, n, 5, 0.3, bend=pitch / hz(0))
    tone = sweep(tone, fc * 0.8 + 200, 0.9, "lp", 128) * 0.25
    amp = t ** 1.5
    return stereo(nz * amp, 0.5, 0.6) + tone * amp[:, None]


def downlifter(len_s=2.0):
    n = int(len_s * SR)
    t = np.linspace(0, 1, n)
    fc = 9000 * (300 / 9000) ** t
    nz = sweep(noise(n), fc, 1.5, "bp", 128) * (1 - t) ** 1.5 * 0.5
    return stereo(nz, 0.5, 0.6)


def impact(len_s=2.5):
    n = int(len_s * SR)
    t = np.arange(n) / SR
    sub = sine(38 + 90 * np.exp(-t / 0.05), n) * env_exp(n, 0.6)
    boom = lp(noise(n), 400) * env_exp(n, 0.25) * 0.6
    return stereo(drive(sub * 1.2 + boom, 1.4), 0.5) + stereo(hp(noise(n), 3000) * env_exp(n, 0.3) * 0.15, 0.5, 0.8)


def siren(len_s, base=72, depth=7, rate=0.55):
    n = int(len_s * SR)
    t = np.arange(n) / SR
    m = base + depth * (0.5 - 0.5 * np.cos(2 * np.pi * rate * t))
    s = square(hz(m), n, 0.3) * 0.5 + saw(hz(m + 0.08), n) * 0.5
    s = lp(s, 4000)
    return s * np.minimum(1, t / 0.4) * np.minimum(1, (len_s - t) / 0.4)


# ----------------------------------------------------------------------------------------------- song
class Song:
    BUSES = ("drums", "kick", "bass", "music", "lead", "fx")

    def __init__(self, bpm, bars, tail_s=3.0):
        self.bpm = bpm
        self.beat = 60.0 / bpm
        self.bars = bars
        self.length = bars * 4 * self.beat
        self.n = int(round(self.length * SR))
        self.N = self.n + int(tail_s * SR)
        self.bus = {b: np.zeros((self.N, 2)) for b in self.BUSES}
        self.verb = np.zeros((self.N, 2))
        self.kicks = []

    def t(self, bar, beat=0.0):
        return (bar * 4 + beat) * self.beat

    def at(self, bar, step):
        """16th-note step inside a bar."""
        return self.t(bar, step / 4.0)

    def add(self, bus, x, start_s, gain=1.0, pan=0.5, send=0.0):
        if x.ndim == 1:
            x = stereo(x, pan)
        i = int(round(start_s * SR))
        if i >= self.N or i + len(x) <= 0:
            return
        j = min(self.N, i + len(x))
        seg = x[: j - i] * gain
        self.bus[bus][i:j] += seg
        if send > 0:
            self.verb[i:j] += seg * send

    def kick(self, sample, bar, beat, gain=1.0):
        s = self.t(bar, beat)
        self.add("kick", sample, s, gain)
        self.kicks.append(s)

    def sidechain(self, depth=0.75, recover_beats=0.7):
        g = np.ones(self.N)
        rec = int(recover_beats * self.beat * SR)
        shape = 1 - depth * (1 - np.linspace(0, 1, rec)) ** 2
        for s in self.kicks:
            i = int(s * SR)
            j = min(self.N, i + rec)
            if i < self.N:
                g[i:j] = np.minimum(g[i:j], shape[: j - i])
        # also wrap the first kick's duck back into the tail region (loop seamless)
        return g

    def render(self, sc_depth=0.75, sc_recover=0.7, verb_decay=1.8, verb_mix=0.22, bus_gain=None):
        bus_gain = bus_gain or {}
        g = self.sidechain(sc_depth, sc_recover)
        mix = np.zeros((self.N, 2))
        for name, x in self.bus.items():
            gain = bus_gain.get(name, 1.0)
            if name in ("bass", "music", "lead"):
                x = x * g[:, None] ** (1.0 if name != "lead" else 0.55)
            mix += x * gain
        # stereo noise-IR room on the send bus
        ir_n = int(verb_decay * 1.5 * SR)
        t = np.arange(ir_n) / SR
        ir = np.stack([lp(noise(ir_n), 6500), lp(noise(ir_n), 6500)], axis=1) * np.exp(-t / (verb_decay / 6.9 * 1.0))[:, None]
        ir[: int(0.012 * SR)] = 0  # pre-delay
        ir /= np.sqrt(np.sum(ir ** 2, axis=0, keepdims=True))
        wet = np.stack([signal.fftconvolve(hp(self.verb[:, c], 250), ir[:, c])[: self.N] for c in range(2)], axis=1)
        wet *= g[:, None] ** 0.5
        mix += wet * verb_mix
        # wrap the tail onto the start so the loop is seamless
        out = mix[: self.n].copy()
        tail = mix[self.n:]
        out[: len(tail)] += tail
        return master(out)


def master(x):
    x = hp(x, 28, 2)
    x = shelf_db(x, 120, 1.5, "low")
    x = shelf_db(x, 6000, 1.5, "high")
    # slow RMS glue compressor
    m = np.mean(x ** 2, axis=1)
    env = np.sqrt(signal.lfilter([0.0008], [1, -0.9992], m) + 1e-12)
    thr = np.percentile(env, 70)
    gain = np.where(env > thr, (thr / env) ** 0.35, 1.0)
    x = x * gain[:, None]
    x /= np.max(np.abs(x)) + 1e-9
    x = np.tanh(x * 1.6) / np.tanh(1.6)
    return x * 0.95
