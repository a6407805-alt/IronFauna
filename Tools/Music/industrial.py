"""More industrial electro-metal fight tracks (owner 2026-11-29: "I like industrial, make more like that").
Same DNA as fight_industrial: chugging distorted power-chord riff, galloping 16th bass, metal-clank percussion,
sirens, a soaring lead, a half-time heavy bridge. Each track changes tempo, key, riff, lead, drums and one or two
signature elements.
Run: python3 industrial.py [name ...] -> out/<name>.wav
"""
import sys
import numpy as np
from scipy.io import wavfile
import engine as E
from engine import Song, SR
import voices as V
from tracks import snare_roll, melody


def harmony(phrase, interval):
    return [(b, st, m + interval, ln) for (b, st, m, ln) in phrase]


def build(c):
    s = Song(c["bpm"], c["bars"])
    K = E.kick_edm(0.4, 1.25, c.get("kick_tune", 48))
    SN = E.snare(0.32, c.get("snare_tone", 180), 1.25)
    HC, HO, CR, RD = E.hat(), E.hat(open_=True), E.crash(), E.ride()
    CLK = [E.clank(f, 0.35, 1.2) for f in c.get("clanks", (610, 880, 1240, 455))]
    HAMMER = E.clank(c.get("hammer", 300), 1.1, 1.6)
    step = s.beat / 4
    riff = c["riff"]
    lead = c["lead"]
    pads = c["pads"]
    rlen = 1 + max(r[0] for r in riff)  # riff length in bars

    def riff_bar(bar, gain=1.0, power=True, bass=True, bass_fc=1800, oct_bass=False):
        part = bar % rlen
        notes = [r for r in riff if r[0] == part]
        root_at = {}
        for (_, st, root, ln, mute) in notes:
            for k in range(st, st + ln):
                root_at[k] = root
            if power:
                s.add("music", V.power_chord(root, ln * step * (0.6 if mute else 0.95), mute, c.get("guitar_fc", 3800)),
                      s.at(bar, st), 0.85 * gain, 0.5, 0.08)
        if bass:
            default = c["tonic"]
            for k in range(16):
                r = root_at.get(k, default) - 12
                if oct_bass and k % 4 == 2:
                    r += 12
                acc = 1.3 if k % 4 == 0 else (0.8 if k % 2 else 1.0)
                s.add("bass", V.gallop_bass(r, step * 0.9, bass_fc, acc), s.at(bar, k), 0.75 * gain)

    def drums(bar, snare=True, hat16=True, clanks=True, fill=False, double_kick=False):
        if double_kick:
            for q in range(16):
                if q % 2 == 0 or q in (3, 7, 11, 15):
                    s.kick(K, bar, q / 4.0, 1.0 if q % 4 == 0 else 0.7)
        else:
            for b in range(4):
                s.kick(K, bar, b, 1.0)
        for b in range(4):
            s.add("drums", HO, s.t(bar, b + 0.5), 0.28, 0.6)
        if snare:
            for b in (1, 3):
                s.add("drums", SN, s.t(bar, b), 0.8, 0.5, 0.2)
        if hat16:
            for q in range(16):
                if q % 2:
                    s.add("drums", HC, s.at(bar, q), 0.22 + 0.08 * (q % 4 == 3), 0.35 + 0.3 * (q % 3 == 0))
        if clanks:
            for i, st in enumerate(c.get("clank_steps", (2, 7, 11, 14))):
                s.add("fx", CLK[(i + bar) % len(CLK)], s.at(bar, st), 0.33, 0.2 + 0.2 * (i % 4), 0.15)
        if fill:
            for st in range(8, 16):
                s.add("drums", E.tom(155 - 9 * (st - 8)), s.at(bar, st), 0.5, 0.3 + 0.05 * (st - 8))

    def hammer_hits(bar, steps=(0,)):
        for st in steps:
            s.add("fx", HAMMER, s.at(bar, st), 0.45, 0.5, 0.35)

    sec = c["sections"]
    for kind, start, bars in sec:
        end = start + bars
        if kind == "intro":
            for bar in range(start, end):
                drums(bar, snare=bar >= start + bars // 2, hat16=bar >= start + 2, fill=(bar == end - 1))
                riff_bar(bar, 0.8, power=c.get("intro_power", False), bass=True, bass_fc=250 + 1500 * (bar - start) / bars)
                if bar % 4 == 0:
                    hammer_hits(bar)
            s.add("fx", E.riser(4 * 4 * s.beat), s.t(end - 4), 0.35)
        elif kind == "verse":
            s.add("fx", E.impact(), s.t(start), 0.6)
            for bar in range(start, end):
                drums(bar, fill=(bar % 8 == 7), double_kick=c.get("verse_double", False) and bar % 8 >= 4)
                riff_bar(bar, oct_bass=c.get("oct_bass", False))
                if bar % 8 == 0:
                    s.add("drums", CR, s.t(bar), 0.6, 0.5, 0.3)
            for bar in range(start + bars // 2, end, 2):
                s.add("fx", E.siren(8 * s.beat, c.get("siren", 76), 7, 0.45), s.t(bar), 0.15, 0.5, 0.45)
        elif kind == "break":
            s.add("fx", E.downlifter(2.5), s.t(start), 0.5)
            for i, bar in enumerate(range(start, end)):
                ch = pads[(bar // 2) % len(pads)]
                if bar % 2 == 0:
                    s.add("music", V.pad(ch, 8 * s.beat - 0.05, fc=1400 + 250 * i), s.t(bar), 0.7, 0.5, 0.5)
                for q in range(16):
                    m = ch[c.get("arp", (0, 1, 2, 1))[q % len(c.get("arp", (0, 1, 2, 1)))]] + 12 + (12 if q % 8 == 7 else 0)
                    s.add("lead", V.pluck(m, step * 0.9, bright=2500 + 400 * i), s.at(bar, q), 0.36, 0.3 + 0.4 * (q % 2), 0.35)
                s.add("bass", V.sub(ch[0] - 24, 4 * s.beat - 0.05), s.t(bar), 0.5)
                if bar >= end - 4:
                    s.kick(K, bar, 0, 0.8)
                    hammer_hits(bar, (8,))
            snare_roll(s, end - 4, 4, SN, 0.6)
            s.add("fx", E.riser(4 * 4 * s.beat), s.t(end - 4), 0.55)
        elif kind in ("drop", "final"):
            up = 12 if kind == "final" else 0
            s.add("fx", E.impact(), s.t(start), 0.75)
            for bar in range(start, end):
                last = bar == end - 1
                drums(bar, fill=(bar % 8 == 7 and not last), double_kick=c.get("drop_double", False) or (kind == "final" and bar % 8 >= 4))
                riff_bar(bar, oct_bass=c.get("oct_bass", False))
                for b in range(4):
                    s.add("drums", RD, s.t(bar, b + 0.5), 0.22, 0.65)
                if bar % 8 == 0:
                    s.add("drums", CR, s.t(bar), 0.7, 0.5, 0.3)
                if c.get("drop_hammer") and bar % 2 == 1:
                    hammer_hits(bar, (14,))
            llen = 1 + max(b for (b, _, _, _) in lead)
            for rep in range(bars // llen):
                if kind == "final" and start + (rep + 1) * llen > end - 1:
                    break
                melody(s, "lead", lead, start + rep * llen, V.square_lead, transpose=up, gain=0.8, send=0.28)
                if up:
                    melody(s, "lead", lead, start + rep * llen, V.square_lead, gain=0.35, send=0.2)
                elif c.get("harmony") is not None and rep % 2 == 1:
                    melody(s, "lead", harmony(lead, c["harmony"]), start + rep * llen, V.square_lead, gain=0.35, send=0.25)
            if up:
                for bar in range(start, end, 4):
                    s.add("fx", E.siren(8 * s.beat, c.get("siren", 76) + 3, 5, 0.6), s.t(bar + 2), 0.12, 0.5, 0.4)
        elif kind == "heavy":
            s.add("fx", E.crash(), s.t(start), 0.6)
            hv = c.get("heavy_roots", [40, 40, 36, 38])
            for bar in range(start, end):
                s.kick(K, bar, 0, 1.0)
                s.kick(K, bar, 2.5, 0.9)
                if c.get("heavy_kick3"):
                    s.kick(K, bar, 1.75, 0.8)
                s.add("drums", SN, s.t(bar, 2), 0.95, 0.5, 0.3)
                for b in range(4):
                    s.add("drums", HC, s.t(bar, b + 0.5), 0.25, 0.5)
                r = hv[(bar // 2) % len(hv)]
                if bar % 2 == 0:
                    s.add("music", V.power_chord(r, 7.6 * s.beat, False, fc=3000), s.t(bar), 0.9, 0.5, 0.15)
                    s.add("bass", V.reese(r - 12, 8 * s.beat - 0.05, 0.25), s.t(bar), 0.85)
                s.add("fx", CLK[bar % len(CLK)], s.t(bar, 3.5), 0.4, 0.7, 0.3)
                if bar % 2 == 0:
                    hammer_hits(bar, (0,))
            snare_roll(s, end - 2, 2, SN, 0.6)
            s.add("fx", E.riser(2 * 4 * s.beat), s.t(end - 2), 0.5)
        elif kind == "outro":
            for bar in range(start, end):
                drums(bar, snare=False, hat16=False)
                riff_bar(bar, 0.7, power=False, bass_fc=900 - 150 * (bar - start))
            s.add("fx", E.downlifter(3.0), s.t(start), 0.45)
    return s.render(sc_depth=0.55, sc_recover=0.6, verb_mix=0.2,
                    bus_gain={"kick": 1.0, "bass": 0.8, "music": 0.75, "lead": 0.85, "drums": 0.85, "fx": 0.85})


# ---------------------------------------------------------------------------------------------- configs
FOUNDRY = dict(  # 124 BPM D minor: slower, heavier, drop-tuned stomp with forge hammers
    bpm=124, bars=72, tonic=38, kick_tune=44, snare_tone=165, hammer=240, clanks=(520, 700, 980, 390),
    guitar_fc=3200, drop_hammer=True, siren=74, heavy_kick3=True,
    riff=[(0, 0, 38, 3, True), (0, 3, 38, 3, True), (0, 6, 38, 2, True), (0, 8, 41, 4, False), (0, 12, 40, 2, False), (0, 14, 38, 2, True),
          (1, 0, 38, 3, True), (1, 3, 38, 3, True), (1, 6, 38, 2, True), (1, 8, 44, 3, False), (1, 11, 43, 3, False), (1, 14, 41, 2, False)],
    lead=[(0, 0, 74, 6), (0, 6, 72, 2), (0, 8, 69, 4), (0, 12, 72, 4),
          (1, 0, 74, 4), (1, 4, 77, 4), (1, 8, 76, 6), (1, 14, 72, 2),
          (2, 0, 74, 6), (2, 6, 72, 2), (2, 8, 69, 4), (2, 12, 65, 4),
          (3, 0, 67, 4), (3, 4, 69, 4), (3, 8, 62, 8)],
    harmony=-5,
    pads=[[50, 53, 57], [46, 50, 53], [48, 52, 55], [45, 49, 52]],
    heavy_roots=[38, 38, 34, 36],
    sections=[("intro", 0, 8), ("verse", 8, 16), ("break", 24, 8), ("drop", 32, 16), ("heavy", 48, 8), ("final", 56, 14), ("outro", 70, 2)],
)

OVERDRIVE = dict(  # 146 BPM C# minor: fast thrash chugs, double kicks in the drops, harmonised lead
    bpm=146, bars=80, tonic=37, kick_tune=50, snare_tone=200, hammer=360, clanks=(700, 1020, 1400, 520),
    guitar_fc=4200, drop_double=True, verse_double=True, oct_bass=True, siren=78, harmony=-3, intro_power=True,
    clank_steps=(3, 6, 10, 13),
    riff=[(0, 0, 37, 1, True), (0, 1, 37, 1, True), (0, 2, 37, 1, True), (0, 3, 40, 2, False), (0, 5, 37, 1, True), (0, 6, 37, 1, True),
          (0, 7, 42, 2, False), (0, 9, 37, 1, True), (0, 10, 37, 1, True), (0, 11, 44, 2, False), (0, 13, 43, 1, False), (0, 14, 42, 2, False),
          (1, 0, 37, 1, True), (1, 1, 37, 1, True), (1, 2, 37, 1, True), (1, 3, 40, 2, False), (1, 5, 37, 1, True), (1, 6, 37, 1, True),
          (1, 7, 35, 3, False), (1, 10, 33, 3, False), (1, 13, 35, 3, False)],
    lead=[(0, 0, 73, 2), (0, 2, 76, 2), (0, 4, 80, 4), (0, 8, 78, 2), (0, 10, 76, 2), (0, 12, 75, 4),
          (1, 0, 76, 3), (1, 3, 73, 3), (1, 6, 71, 2), (1, 8, 73, 8),
          (2, 0, 73, 2), (2, 2, 76, 2), (2, 4, 80, 4), (2, 8, 81, 4), (2, 12, 83, 4),
          (3, 0, 80, 6), (3, 6, 78, 2), (3, 8, 76, 4), (3, 12, 75, 4)],
    pads=[[49, 52, 56], [45, 49, 52], [47, 51, 54], [44, 47, 51]],
    heavy_roots=[37, 37, 33, 35],
    sections=[("intro", 0, 8), ("verse", 8, 16), ("drop", 24, 16), ("break", 40, 8), ("heavy", 48, 8), ("final", 56, 22), ("outro", 78, 2)],
)

SCRAPHEAP = dict(  # 132 BPM G minor: syncopated groove riff, octave-bouncing bass, big hammer accents
    bpm=132, bars=72, tonic=43, kick_tune=47, snare_tone=175, hammer=280, clanks=(560, 830, 1170, 430),
    guitar_fc=3600, oct_bass=True, drop_hammer=True, siren=79, harmony=-4,
    clank_steps=(2, 5, 10, 14),
    riff=[(0, 0, 43, 2, False), (0, 3, 43, 2, True), (0, 6, 46, 2, False), (0, 9, 43, 1, True), (0, 10, 48, 3, False), (0, 14, 46, 2, True),
          (1, 0, 43, 2, False), (1, 3, 43, 2, True), (1, 6, 50, 2, False), (1, 9, 48, 2, False), (1, 11, 46, 3, False), (1, 14, 41, 2, False)],
    lead=[(0, 0, 79, 3), (0, 3, 77, 1), (0, 4, 74, 4), (0, 8, 77, 2), (0, 10, 79, 2), (0, 12, 82, 4),
          (1, 0, 81, 4), (1, 4, 79, 4), (1, 8, 77, 2), (1, 10, 74, 6),
          (2, 0, 79, 3), (2, 3, 77, 1), (2, 4, 74, 4), (2, 8, 70, 2), (2, 10, 72, 2), (2, 12, 74, 4),
          (3, 0, 75, 4), (3, 4, 74, 4), (3, 8, 70, 2), (3, 10, 67, 6)],
    pads=[[55, 58, 62], [51, 55, 58], [53, 57, 60], [50, 53, 57]],
    heavy_roots=[43, 43, 39, 41],
    sections=[("intro", 0, 8), ("verse", 8, 16), ("break", 24, 8), ("drop", 32, 16), ("heavy", 48, 8), ("final", 56, 14), ("outro", 70, 2)],
)

TRACKS = {"fight_foundry": FOUNDRY, "fight_overdrive": OVERDRIVE, "fight_scrapheap": SCRAPHEAP}

if __name__ == "__main__":
    for name in sys.argv[1:] or list(TRACKS):
        x = build(TRACKS[name])
        assert np.all(np.isfinite(x)), name
        wavfile.write(f"out/{name}.wav", SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))
        print(name, f"{len(x) / SR:.1f}s")
