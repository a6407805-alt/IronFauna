"""Three new IronFauna fight tracks (owner 2026-11-29: "more soundtracks, fun and exciting, high energy, same theme").
Run: python3 tracks.py [name ...]   -> out/<name>.wav
"""
import sys
import numpy as np
from scipy.io import wavfile
import engine as E
from engine import Song, SR
import voices as V


def snare_roll(s, bar_from, bars, sample, gain=0.5):
    """8ths -> 16ths -> 32nds, rising in level, ending on the downbeat after."""
    total = bars * 16
    for k in range(bars):
        div = 2 if k < bars // 2 else (4 if k < bars - 1 else 8)
        for q in range(div * 4):
            beat = q * 4.0 / (div * 4)
            prog = (k * 16 + beat * 4) / total
            s.add("drums", sample, s.t(bar_from + k, beat), gain * (0.35 + 0.65 * prog), 0.5, 0.15)


def melody(s, bus, phrase, bar0, voice, transpose=0, gain=1.0, send=0.2, **kw):
    step = s.beat / 4
    for (b, st, m, ln) in phrase:
        s.add(bus, voice(m + transpose, ln * step, **kw), s.at(bar0 + b, st), gain, 0.5, send)


# =================================================================================== 1) FIGHT_HARDSTYLE
def fight_hardstyle():
    """150 BPM F# minor hardstyle: punchy distorted kick, off-beat reverse bass, screeches, a big
    supersaw anthem, anvil hits for the robot arena."""
    s = Song(150, 76)
    K = E.kick_hard(0.4)
    CL, SN, HO, HC, RD = E.clap(), E.snare(0.22, 210), E.hat(open_=True), E.hat(), E.ride()
    CR = E.crash()
    ANV = E.clank(520, 0.9)
    ANV2 = E.clank(780, 0.7)
    roots = [42, 42, 38, 38, 45, 45, 40, 40]
    chords = [[54, 57, 61], [54, 57, 61], [50, 54, 57], [50, 54, 57], [52, 57, 61], [52, 57, 61], [52, 56, 59], [52, 56, 59]]
    anthem = [
        (0, 0, 73, 4), (0, 4, 69, 2), (0, 6, 71, 2), (0, 8, 73, 4), (0, 12, 76, 4),
        (1, 0, 78, 6), (1, 6, 76, 2), (1, 8, 73, 4), (1, 12, 69, 4),
        (2, 0, 74, 4), (2, 4, 73, 2), (2, 6, 71, 2), (2, 8, 69, 4), (2, 12, 66, 4),
        (3, 0, 69, 6), (3, 6, 71, 2), (3, 8, 69, 8),
        (4, 0, 73, 4), (4, 4, 76, 4), (4, 8, 81, 6), (4, 14, 80, 2),
        (5, 0, 76, 8), (5, 8, 73, 4), (5, 12, 76, 4),
        (6, 0, 80, 4), (6, 4, 78, 4), (6, 8, 76, 4), (6, 12, 71, 4),
        (7, 0, 71, 4), (7, 4, 73, 4), (7, 8, 76, 4), (7, 12, 80, 4),
    ]
    step = s.beat / 4

    def kicks(bar, bass=True, every=1, skip_last=False):
        for beat in range(0, 4, every):
            if skip_last and beat == 3:
                continue
            s.kick(K, bar, beat, 0.95)
            if bass:
                r = roots[bar % 8]
                s.add("bass", V.reverse_bass(r, 2 * step), s.at(bar, beat * 4 + 2), 0.9)

    def chords_bar(bar, fc, gain=0.55, send=0.3):
        if bar % 2 == 0:
            s.add("music", V.pad(chords[bar % 8], 2 * 4 * s.beat - 0.05, fc=fc), s.t(bar), gain, 0.5, send)

    def hats(bar, sixteenth=False):
        for b in range(4):
            s.add("drums", HO, s.t(bar, b + 0.5), 0.35, 0.55)
            if sixteenth:
                for q in (0.25, 0.75):
                    s.add("drums", HC, s.t(bar, b + q), 0.25, 0.4)

    def claps(bar):
        for b in (1, 3):
            s.add("drums", CL, s.t(bar, b), 0.75, 0.5, 0.15)

    # 0-8 intro
    for bar in range(0, 8):
        kicks(bar, bass=bar >= 4)
        hats(bar)
        chords_bar(bar, 500 + 300 * bar)
        if bar % 4 == 0:
            s.add("fx", ANV, s.t(bar), 0.55, 0.35, 0.35)
    melody(s, "lead", [(b + 4 - 4, st, m, ln) for (b, st, m, ln) in anthem if b < 4], 4, V.pluck, gain=0.55)
    s.add("fx", E.riser(4 * 4 * s.beat), s.t(4), 0.35)
    # 8-16 build
    for bar in range(8, 16):
        kicks(bar, skip_last=(bar == 15))
        hats(bar, sixteenth=True)
        claps(bar)
        chords_bar(bar, 2400)
        if bar % 2 == 1:
            s.add("fx", ANV2, s.t(bar, 3.5), 0.4, 0.7, 0.3)
    melody(s, "lead", anthem, 8, V.pluck, gain=0.6)
    s.add("fx", E.crash(), s.t(8), 0.6)
    # screech stabs on the last two build bars
    for bar in (14, 15):
        for st in (0, 3, 6, 10, 12):
            s.add("lead", V.screech(roots[bar % 8] + 24, 1.6 * step), s.at(bar, st), 0.55)
    # 16-24 breakdown
    s.add("fx", E.downlifter(2.0), s.t(16), 0.5)
    for bar in range(16, 24):
        chords_bar(bar, 1200 + 600 * (bar - 16), 0.75, 0.45)
        s.add("bass", V.sub(roots[bar % 8] - 12, 4 * s.beat - 0.05), s.t(bar), 0.55)
    melody(s, "lead", anthem, 16, V.lead_super, gain=0.55, send=0.45, bright=2500)
    snare_roll(s, 20, 4, SN, 0.6)
    s.add("fx", E.riser(4 * 4 * s.beat), s.t(20), 0.5)
    # 24-40 drop 1
    for drop_start, bars, oct_up in ((24, 16, 0), (56, 16, 12)):
        s.add("fx", E.impact(), s.t(drop_start), 0.7)
        for bar in range(drop_start, drop_start + bars):
            kicks(bar)
            claps(bar)
            hats(bar, sixteenth=True)
            for b in range(4):
                s.add("drums", RD, s.t(bar, b + 0.5), 0.3, 0.6)
            chords_bar(bar, 3200, 0.5, 0.25)
            if bar % 8 == 0:
                s.add("drums", CR, s.t(bar), 0.7, 0.5, 0.3)
            if bar % 8 == 7:
                for st in (8, 11, 14):
                    s.add("fx", ANV, s.at(bar, st), 0.45, 0.5, 0.3)
        for rep in range(bars // 8):
            melody(s, "lead", anthem, drop_start + rep * 8, V.lead_super, gain=0.75, send=0.3)
            if oct_up:
                melody(s, "lead", anthem, drop_start + rep * 8, V.lead_super, transpose=12, gain=0.32, send=0.35)
                for bar in range(drop_start + rep * 8, drop_start + rep * 8 + 8, 2):
                    s.add("lead", V.screech(roots[bar % 8] + 24, 2 * step), s.at(bar + 1, 14), 0.4)
    # 40-48 screech section
    screech_rhythm = (0, 3, 6, 8, 11, 14)
    for bar in range(40, 48):
        kicks(bar, skip_last=(bar == 47))
        claps(bar)
        hats(bar, sixteenth=True)
        for i, st in enumerate(screech_rhythm):
            up = 7 if (bar % 2 == 1 and i >= 4) else 0
            s.add("lead", V.screech(roots[bar % 8] + 24 + up, 1.7 * step), s.at(bar, st), 0.6, 0.5, 0.12)
    for st in range(0, 16, 2):
        s.add("drums", E.tom(140 - st * 4), s.at(47, st), 0.55)
    s.add("fx", E.riser(4 * 4 * s.beat), s.t(44), 0.4)
    # 48-56 breakdown 2
    s.add("fx", E.crash(), s.t(48), 0.6)
    for bar in range(48, 56):
        chords_bar(bar, 1800, 0.65, 0.5)
        if bar < 52:
            s.add("fx", E.siren(4 * s.beat * 2, 74, 5, 0.5), s.t(bar), 0.18 if bar % 2 == 0 else 0, 0.5, 0.4)
    melody(s, "lead", anthem, 48, V.pluck, transpose=12, gain=0.5, send=0.5)
    snare_roll(s, 52, 4, SN, 0.65)
    s.add("fx", E.riser(4 * 4 * s.beat), s.t(52), 0.55)
    # 72-76 outro (flows back into the intro)
    for bar in range(72, 76):
        kicks(bar, bass=bar < 74)
        hats(bar, sixteenth=bar < 74)
        chords_bar(bar, 2600 - 450 * (bar - 72))
    s.add("fx", E.downlifter(3.0), s.t(72), 0.5)
    s.add("fx", ANV, s.t(75, 3), 0.4, 0.4, 0.4)
    return s.render(sc_depth=0.8, sc_recover=0.75, verb_mix=0.24,
                    bus_gain={"kick": 1.0, "bass": 0.9, "music": 0.75, "lead": 0.85, "drums": 0.8, "fx": 0.8})


# =================================================================================== 2) FIGHT_INDUSTRIAL
def fight_industrial():
    """132 BPM E minor industrial electro-metal: chugging distorted power-chord riff, galloping 16th bass,
    metal-clank percussion, sirens, a soaring square lead."""
    s = Song(132, 72)
    K = E.kick_edm(0.42, 1.2, 48)
    SN, HC, HO, CR, RD = E.snare(0.3, 180, 1.2), E.hat(), E.hat(open_=True), E.crash(), E.ride()
    CLK = [E.clank(f, 0.35, 1.2) for f in (610, 880, 1240, 455)]
    step = s.beat / 4
    riff = [  # (bar in 2-bar riff, step, root, length, muted)
        (0, 0, 40, 2, True), (0, 2, 40, 1, True), (0, 3, 40, 2, True), (0, 6, 43, 2, False), (0, 8, 40, 2, True),
        (0, 10, 45, 3, False), (0, 13, 43, 3, False),
        (1, 0, 40, 2, True), (1, 2, 40, 1, True), (1, 3, 40, 2, True), (1, 6, 46, 2, False), (1, 8, 45, 2, False),
        (1, 10, 43, 2, False), (1, 12, 38, 4, False),
    ]
    lead = [
        (0, 0, 76, 4), (0, 4, 79, 2), (0, 6, 78, 2), (0, 8, 76, 2), (0, 10, 74, 2), (0, 12, 71, 4),
        (1, 0, 74, 2), (1, 2, 76, 6), (1, 8, 71, 4), (1, 12, 67, 4),
        (2, 0, 69, 4), (2, 4, 71, 2), (2, 6, 74, 2), (2, 8, 76, 4), (2, 12, 79, 4),
        (3, 0, 78, 6), (3, 6, 76, 2), (3, 8, 74, 2), (3, 10, 71, 6),
    ]
    pad_ch = [[52, 55, 59], [48, 52, 55], [55, 59, 62], [50, 54, 57]]

    def riff_bar(bar, gain=1.0, power=True, bass=True, bass_fc=1800):
        half = bar % 2
        notes = [r for r in riff if r[0] == half]
        root_at = {}
        for (_, st, root, ln, mute) in notes:
            for k in range(st, st + ln):
                root_at[k] = root
            if power:
                s.add("music", V.power_chord(root, ln * step * (0.6 if mute else 0.95), mute), s.at(bar, st), 0.85 * gain, 0.5, 0.08)
        if bass:
            for k in range(16):
                r = root_at.get(k, 40) - 12
                acc = 1.3 if k % 4 == 0 else (0.8 if k % 2 else 1.0)
                s.add("bass", V.gallop_bass(r, step * 0.9, bass_fc, acc), s.at(bar, k), 0.75 * gain)

    def drums(bar, snare=True, hat16=True, clanks=True, fill=False):
        for b in range(4):
            s.kick(K, bar, b, 1.0)
            s.add("drums", HO, s.t(bar, b + 0.5), 0.3, 0.6)
        if snare:
            for b in (1, 3):
                s.add("drums", SN, s.t(bar, b), 0.8, 0.5, 0.18)
        if hat16:
            for q in range(16):
                if q % 2:
                    s.add("drums", HC, s.at(bar, q), 0.22 + 0.08 * (q % 4 == 3), 0.35 + 0.3 * (q % 3 == 0))
        if clanks:
            for i, st in enumerate((2, 7, 11, 14)):
                s.add("fx", CLK[(i + bar) % 4], s.at(bar, st), 0.33, 0.2 + 0.2 * i, 0.15)
        if fill:
            for st in range(8, 16):
                s.add("drums", E.tom(150 - 9 * (st - 8)), s.at(bar, st), 0.5, 0.3 + 0.05 * (st - 8))

    # 0-8 intro
    for bar in range(8):
        drums(bar, snare=bar >= 4, hat16=bar >= 2, fill=(bar == 7))
        riff_bar(bar, 0.8, power=False, bass=True, bass_fc=250 + 220 * bar)
    s.add("fx", E.riser(4 * 4 * s.beat), s.t(4), 0.35)
    # 8-24 riff A
    s.add("fx", E.impact(), s.t(8), 0.6)
    for bar in range(8, 24):
        drums(bar, fill=(bar % 8 == 7))
        riff_bar(bar)
        if bar % 8 == 0:
            s.add("drums", CR, s.t(bar), 0.6, 0.5, 0.3)
    for bar in (16, 18, 20, 22):
        s.add("fx", E.siren(8 * s.beat, 76, 7, 0.45), s.t(bar), 0.16, 0.5, 0.45)
    # 24-32 breakdown
    s.add("fx", E.downlifter(2.5), s.t(24), 0.5)
    for i, bar in enumerate(range(24, 32)):
        ch = pad_ch[(bar // 2) % 4]
        if bar % 2 == 0:
            s.add("music", V.pad(ch, 8 * s.beat - 0.05, fc=1400 + 300 * i), s.t(bar), 0.7, 0.5, 0.5)
        for q in range(16):
            m = ch[q % 3] + 12 + (12 if q % 8 == 7 else 0)
            s.add("lead", V.pluck(m, step * 0.9, bright=2500 + 400 * i), s.at(bar, q), 0.38, 0.3 + 0.4 * (q % 2), 0.35)
        s.add("bass", V.sub(ch[0] - 24, 4 * s.beat - 0.05), s.t(bar), 0.5)
        if bar >= 28:
            s.kick(K, bar, 0, 0.8)
    snare_roll(s, 28, 4, SN, 0.6)
    s.add("fx", E.riser(4 * 4 * s.beat), s.t(28), 0.55)
    # 32-48 drop + 56-72 final drop
    for start, bars, up in ((32, 16, 0), (56, 16, 12)):
        s.add("fx", E.impact(), s.t(start), 0.75)
        for bar in range(start, start + bars):
            last = bar == start + bars - 1
            drums(bar, fill=(bar % 8 == 7 and not last))
            riff_bar(bar)
            for b in range(4):
                s.add("drums", RD, s.t(bar, b + 0.5), 0.22, 0.65)
            if bar % 8 == 0:
                s.add("drums", CR, s.t(bar), 0.7, 0.5, 0.3)
        for rep in range(bars // 4):
            if up and start + rep * 4 >= start + bars - 2:
                break
            melody(s, "lead", lead, start + rep * 4, V.square_lead, transpose=up, gain=0.8, send=0.28)
            if up:
                melody(s, "lead", lead, start + rep * 4, V.square_lead, transpose=0, gain=0.35, send=0.2)
        if up:
            for bar in range(start, start + bars, 4):
                s.add("fx", E.siren(8 * s.beat, 79, 5, 0.6), s.t(bar + 2), 0.12, 0.5, 0.4)
    # 48-56 half-time heavy section
    s.add("fx", E.crash(), s.t(48), 0.6)
    for bar in range(48, 56):
        s.kick(K, bar, 0, 1.0)
        s.kick(K, bar, 2.5, 0.9)
        s.add("drums", SN, s.t(bar, 2), 0.95, 0.5, 0.3)
        for b in range(4):
            s.add("drums", HC, s.t(bar, b + 0.5), 0.25, 0.5)
        r = [40, 40, 36, 38][(bar // 2) % 4]
        if bar % 2 == 0:
            s.add("music", V.power_chord(r, 7.6 * s.beat, False, fc=3000), s.t(bar), 0.9, 0.5, 0.15)
            s.add("bass", V.reese(r - 12, 8 * s.beat - 0.05, 0.25), s.t(bar), 0.85)
        s.add("fx", CLK[bar % 4], s.t(bar, 3.5), 0.4, 0.7, 0.3)
    snare_roll(s, 54, 2, SN, 0.6)
    s.add("fx", E.riser(2 * 4 * s.beat), s.t(54), 0.5)
    # 70-72 back toward the intro
    s.add("fx", E.downlifter(3.0), s.t(70), 0.45)
    return s.render(sc_depth=0.55, sc_recover=0.6, verb_mix=0.2,
                    bus_gain={"kick": 1.0, "bass": 0.8, "music": 0.75, "lead": 0.85, "drums": 0.85, "fx": 0.85})


# =================================================================================== 3) FIGHT_ACID
def fight_acid():
    """140 BPM A minor electro breaks: chopped break, squelching acid line, rave hoover stabs, zap lead,
    sirens and a reese half-time bridge."""
    s = Song(140, 72)
    K = E.kick_edm(0.38, 1.4, 50)
    SN, CL, HC, HO, CR = E.snare(0.26, 200, 1.3), E.clap(), E.hat(), E.hat(open_=True), E.crash()
    step = s.beat / 4
    # acid patterns (note, accent, slide); None = rest
    A = [(45, True, False), (45, False, False), (57, True, True), (55, False, False), (None, 0, 0), (45, False, False),
         (48, True, False), (45, False, True), (52, False, False), (45, False, False), (57, True, True), (45, False, False),
         (50, True, False), (None, 0, 0), (52, False, True), (55, True, False)]
    B = [(45, True, False), (57, False, True), (45, False, False), (45, True, False), (53, False, False), (45, False, False),
         (55, True, True), (57, False, False), (45, False, False), (60, True, False), (45, False, True), (57, False, False),
         (52, True, False), (45, False, False), (48, False, True), (50, True, False)]
    roots = [45, 41, 43, 40]                       # Am F G Em (one chord per 2 bars)
    hoov = [[57, 60, 64], [53, 57, 60], [55, 59, 62], [52, 55, 59]]
    zapmel = [(0, 0, 81, 2), (0, 3, 79, 1), (0, 4, 76, 2), (0, 6, 79, 2), (0, 8, 81, 3), (0, 11, 84, 2), (0, 14, 83, 2),
              (1, 0, 81, 3), (1, 3, 76, 1), (1, 4, 77, 4), (1, 8, 76, 2), (1, 10, 72, 2), (1, 12, 74, 4)]

    def breaks(bar, full=True, half=False):
        if half:
            s.kick(K, bar, 0, 1.0)
            s.kick(K, bar, 2.75, 0.8)
            s.add("drums", SN, s.t(bar, 2), 0.95, 0.5, 0.3)
            for b in range(4):
                s.add("drums", HC, s.t(bar, b + 0.5), 0.25, 0.6)
            return
        for st in (0, 6, 10) + ((3,) if bar % 2 else ()):
            s.kick(K, bar, st / 4.0, 1.0 if st == 0 else 0.85)
        for st in (4, 12):
            s.add("drums", SN, s.at(bar, st), 0.9, 0.5, 0.2)
            if full:
                s.add("drums", CL, s.at(bar, st), 0.4, 0.5, 0.2)
        for st in (7, 15) if bar % 4 == 3 else (7,):
            s.add("drums", SN, s.at(bar, st), 0.25, 0.45)
        for st in range(0, 16, 2):
            s.add("drums", HO if st == 14 else HC, s.at(bar, st), 0.28 if st != 14 else 0.25, 0.4 + 0.2 * ((st // 2) % 2))
        if full:
            for st in range(1, 16, 2):
                s.add("drums", HC, s.at(bar, st), 0.12, 0.65)

    def acid(bar, cut, pat=None, gain=1.0, transpose=0):
        p = pat if pat is not None else (A if bar % 2 == 0 else B)
        if transpose:
            p = [((n + transpose) if n is not None else None, a, sl) for (n, a, sl) in p]
        s.add("bass", E.stereo(V.acid_bar(p, step, cut), 0.5, 0.25), s.t(bar), 0.85 * gain, 0.5, 0.12)

    def hoover_bar(bar, gain=0.55):
        ch = hoov[(bar // 2) % 4]
        if bar % 2 == 0:
            s.add("music", V.hoover(ch, 1.4 * s.beat), s.t(bar), gain, 0.5, 0.3)
            s.add("music", V.hoover(ch, 0.6 * s.beat), s.t(bar, 2.5), gain * 0.8, 0.5, 0.3)
        else:
            s.add("music", V.hoover(ch, 0.4 * s.beat), s.t(bar, 3.5), gain * 0.7, 0.5, 0.3)

    def subline(bar):
        if bar % 2 == 0:
            s.add("bass", V.sub(roots[(bar // 2) % 4] - 12, 8 * s.beat - 0.05), s.t(bar), 0.55)

    lfo = lambda bar: 0.5 - 0.5 * np.cos(2 * np.pi * (bar % 8) / 8)
    # 0-8 intro
    for bar in range(8):
        breaks(bar, full=bar >= 4)
        acid(bar, 280 + 140 * bar)
    s.add("fx", E.riser(4 * 4 * s.beat), s.t(4), 0.3)
    # 8-16
    s.add("fx", E.crash(), s.t(8), 0.5)
    for bar in range(8, 16):
        breaks(bar)
        acid(bar, 900 + 600 * lfo(bar))
        subline(bar)
        hoover_bar(bar, 0.4)
    snare_roll(s, 14, 2, SN, 0.55)
    s.add("fx", E.riser(2 * 4 * s.beat), s.t(14), 0.45)
    # 16-32 drop 1 / 40-56 drop 2
    for start, double in ((16, False), (40, True)):
        s.add("fx", E.impact(), s.t(start), 0.75)
        for bar in range(start, start + 16):
            breaks(bar)
            acid(bar, 1300 + 2200 * lfo(bar), B if double and bar % 2 == 0 else None)
            subline(bar)
            hoover_bar(bar, 0.6)
            if bar % 8 == 0:
                s.add("drums", CR, s.t(bar), 0.65, 0.5, 0.3)
        for rep in range(8):
            if not double and rep < 4:
                continue
            melody(s, "lead", zapmel, start + rep * 2, V.zap, transpose=0 if not double else 12 * (rep % 2), gain=0.55, send=0.35)
        for bar in range(start, start + 16, 4):
            s.add("fx", E.siren(4 * s.beat * 2, 81, 6, 0.8), s.t(bar + 2), 0.12, 0.5, 0.4)
    # 32-40 breakdown: acid alone with a resonance sweep, siren, riser
    s.add("fx", E.downlifter(2.5), s.t(32), 0.5)
    for i, bar in enumerate(range(32, 40)):
        acid(bar, 400 + 450 * i, gain=0.9)
        if bar % 2 == 0:
            s.add("music", V.pad(hoov[(bar // 2) % 4], 8 * s.beat - 0.05, fc=1600, att=0.8), s.t(bar), 0.6, 0.5, 0.5)
        if bar >= 36:
            for b in range(4):
                s.add("drums", HC, s.t(bar, b + 0.5), 0.25)
    s.add("fx", E.siren(8 * 4 * s.beat * 0.5, 76, 8, 0.4), s.t(32), 0.15, 0.5, 0.5)
    snare_roll(s, 36, 4, SN, 0.6)
    s.add("fx", E.riser(4 * 4 * s.beat), s.t(36), 0.55)
    # 56-64 half-time reese bridge
    s.add("fx", E.crash(), s.t(56), 0.6)
    for bar in range(56, 64):
        breaks(bar, half=True)
        if bar % 2 == 0:
            s.add("bass", V.reese(roots[(bar // 2) % 4] - 12, 8 * s.beat - 0.05, 0.6), s.t(bar), 0.9)
            s.add("music", V.hoover(hoov[(bar // 2) % 4], 1.8 * s.beat), s.t(bar), 0.5, 0.5, 0.35)
    snare_roll(s, 62, 2, SN, 0.6)
    s.add("fx", E.riser(2 * 4 * s.beat), s.t(62), 0.5)
    # 64-72 last drop then fold back into the intro
    s.add("fx", E.impact(), s.t(64), 0.7)
    for bar in range(64, 72):
        breaks(bar, full=bar < 70)
        acid(bar, 2200 if bar < 70 else 900 - 200 * (bar - 70))
        if bar < 70:
            subline(bar)
            hoover_bar(bar, 0.55)
    melody(s, "lead", zapmel, 64, V.zap, gain=0.5, send=0.35)
    melody(s, "lead", zapmel, 66, V.zap, transpose=12, gain=0.45, send=0.35)
    s.add("fx", E.downlifter(2.5), s.t(70), 0.45)
    return s.render(sc_depth=0.5, sc_recover=0.55, verb_mix=0.2,
                    bus_gain={"kick": 1.0, "bass": 0.85, "music": 0.7, "lead": 0.85, "drums": 0.85, "fx": 0.85})


TRACKS = {"fight_hardstyle": fight_hardstyle, "fight_industrial": fight_industrial, "fight_acid": fight_acid}

if __name__ == "__main__":
    names = sys.argv[1:] or list(TRACKS)
    for name in names:
        x = TRACKS[name]()
        assert np.all(np.isfinite(x)), name
        wavfile.write(f"out/{name}.wav", SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))
        print(name, f"{len(x) / SR:.1f}s", "peak", float(np.max(np.abs(x))))
