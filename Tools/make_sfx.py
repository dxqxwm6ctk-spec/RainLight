"""Synthesises every sound for Tiny (no samples, so no licence questions).

  MeshForge/.venv/Scripts/python.exe Tools/make_sfx.py

Writes 16-bit mono WAVs to Assets/Tiny/Audio. Loops are made seamless by
crossfading their tail into their head.
"""
from pathlib import Path

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets" / "Tiny" / "Audio"
rng = np.random.default_rng(7)


# ---------- building blocks ----------
def t(sec):
    return np.arange(int(sec * SR)) / SR


def noise(sec):
    return rng.standard_normal(int(sec * SR))


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, hi], "bandpass", fs=SR, output="sos"), x)


def low(x, hz, order=2):
    return sosfilt(butter(order, hz, "lowpass", fs=SR, output="sos"), x)


def high(x, hz, order=2):
    return sosfilt(butter(order, hz, "highpass", fs=SR, output="sos"), x)


def env(n, attack, decay_tau):
    """Fast attack, exponential decay (seconds)."""
    tt = np.arange(n) / SR
    a = np.clip(tt / max(attack, 1e-4), 0, 1)
    return a * np.exp(-tt / decay_tau)


def fade(x, fin=0.003, fout=0.01):
    x = x.copy()
    i, o = int(fin * SR), int(fout * SR)
    if i: x[:i] *= np.linspace(0, 1, i)
    if o: x[-o:] *= np.linspace(1, 0, o)
    return x


def make_loop(x, xfade=0.5):
    """Crossfade the end into the start so the clip loops without a click."""
    n = int(xfade * SR)
    head, body, tail = x[:n], x[n:-n], x[-n:]
    w = np.linspace(0, 1, n)
    return np.concatenate([tail * (1 - w) + head * w, body])


def norm(x, peak=0.9):
    m = np.max(np.abs(x))
    return x if m == 0 else x * (peak / m)


def save(name, x, peak=0.9):
    OUT.mkdir(parents=True, exist_ok=True)
    data = (np.clip(norm(x, peak), -1, 1) * 32767).astype("<i2")
    import wave
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"{name:14s} {len(x) / SR:5.2f}s")


# ---------- sounds ----------
def footstep(i):
    # Tiny feet on old wood: a soft low tap plus a little grit.
    n = int(0.09 * SR)
    body = band(noise(0.09), 180 + 30 * i, 700 + 60 * i) * env(n, 0.002, 0.018)
    grit = band(noise(0.09), 2500, 6000) * env(n, 0.001, 0.006) * 0.25
    return fade(body + grit)


def jump():
    n = int(0.16 * SR)
    sweep = np.linspace(400, 1800, n)
    x = noise(0.16)
    # Crude moving band: blend two bands by sweep position.
    a, b = band(x, 300, 900), band(x, 900, 2400)
    mix = (sweep - 400) / 1400
    return fade((a * (1 - mix) + b * mix) * env(n, 0.03, 0.06), 0.01, 0.04)


def land():
    n = int(0.22 * SR)
    thump = np.sin(2 * np.pi * 70 * t(0.22) * np.exp(-t(0.22) * 6)) * env(n, 0.001, 0.05)
    dust = band(noise(0.22), 300, 1500) * env(n, 0.002, 0.04) * 0.6
    return fade(thump + dust)


def scrape_loop():
    # Rusty can dragged across wood: gritty band noise with an uneven judder.
    sec = 2.0
    x = band(noise(sec), 700, 3200, 3)
    judder = 0.55 + 0.45 * np.abs(np.sin(2 * np.pi * 11 * t(sec) + 2 * np.sin(2 * np.pi * 1.7 * t(sec))))
    rough = low(np.abs(noise(sec)), 30) * 2
    groan = np.sin(2 * np.pi * (180 + 25 * np.sin(2 * np.pi * 0.8 * t(sec))) * t(sec)) * 0.15
    return make_loop(x * judder * (0.6 + rough) + groan, 0.25)


def clang():
    # Steel screwdriver hitting the tool chest: inharmonic partials, long ring.
    sec = 2.2
    tt = t(sec)
    partials = [(523, 1.0, 0.9), (1347, 0.6, 0.6), (2211, 0.45, 0.4), (3517, 0.3, 0.25), (4980, 0.2, 0.15)]
    x = sum(a * np.sin(2 * np.pi * f * tt * (1 + 0.0015 * np.sin(2 * np.pi * 5 * tt))) * np.exp(-tt / d)
            for f, a, d in partials)
    hit = band(noise(sec), 1500, 8000) * env(len(tt), 0.0005, 0.01) * 1.5
    thud = np.sin(2 * np.pi * 90 * tt) * env(len(tt), 0.001, 0.06) * 0.8
    return fade(x + hit + thud, 0.0005, 0.2)


def wood_thud():
    sec = 0.5
    tt = t(sec)
    x = np.sin(2 * np.pi * 95 * tt * np.exp(-tt * 3)) * env(len(tt), 0.001, 0.09)
    x += band(noise(sec), 200, 900) * env(len(tt), 0.001, 0.05) * 0.7
    return fade(x)


def rain_loop():
    # Rain on the shed roof: soft rumble + hiss + random drops.
    sec = 10.0
    n = int(sec * SR)
    rumble = low(noise(sec), 400) * 0.6
    hiss = band(noise(sec), 2000, 9000) * 0.25
    drops = np.zeros(n)
    for pos in rng.integers(0, n - 2000, 900):
        d = int(rng.uniform(0.003, 0.012) * SR)
        drops[pos:pos + d] += band(rng.standard_normal(d), 1500, 5000) * env(d, 0.0003, d / SR / 4) * rng.uniform(0.2, 1.0)
    swell = 0.85 + 0.15 * np.sin(2 * np.pi * 0.07 * t(sec))
    return make_loop((rumble + hiss + drops * 0.8) * swell, 1.0)


def drone_loop():
    # Low unease under everything. Frequencies chosen to repeat inside the clip.
    sec = 12.0
    tt = t(sec)
    lfo = 0.5 + 0.5 * np.sin(2 * np.pi * tt / sec)
    x = (np.sin(2 * np.pi * 55 * tt) * 0.6 + np.sin(2 * np.pi * 55.25 * tt) * 0.5
         + np.sin(2 * np.pi * 82.5 * tt) * 0.25 * lfo + np.sin(2 * np.pi * 110.5 * tt) * 0.1)
    air = low(noise(sec), 250) * 0.15
    return make_loop(x + air, 1.5)


def buzz_loop():
    # Old bulb hum: 100 Hz mains with harmonics and a rattle.
    sec = 2.0
    tt = t(sec)
    x = sum(np.sin(2 * np.pi * 100 * k * tt) / k for k in range(1, 8))
    rattle = band(noise(sec), 3000, 7000) * (0.5 + 0.5 * np.sin(2 * np.pi * 100 * tt)) * 0.15
    return make_loop(x * 0.3 + rattle, 0.2)


def death():
    sec = 1.1
    tt = t(sec)
    f = 160 * np.exp(-tt * 2.2) + 35
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * env(len(tt), 0.005, 0.35)
    x += low(noise(sec), 500) * env(len(tt), 0.01, 0.2) * 0.5
    return fade(x, 0.005, 0.2)


def end_swell():
    # Warm open chord rising as the door light floods in.
    sec = 6.0
    tt = t(sec)
    shape = np.clip(tt / 3.5, 0, 1) ** 2 * np.clip((sec - tt) / 1.5, 0, 1)
    notes = [110, 164.81, 220, 246.94, 329.63, 440]   # A, E, A, B, E, A
    x = sum(np.sin(2 * np.pi * f * tt + 0.3 * np.sin(2 * np.pi * 0.2 * tt + i)) / (1 + i * 0.4)
            for i, f in enumerate(notes))
    return x * shape


def skitter_loop():
    # Eight hard leg tips tapping wood, fast and uneven.
    sec = 2.0
    n = int(sec * SR)
    x = np.zeros(n)
    pos = 0
    while pos < n - 800:
        d = int(rng.uniform(0.002, 0.005) * SR)
        click = band(rng.standard_normal(d), 1800, 7000) * env(d, 0.0002, d / SR / 3)
        x[pos:pos + d] += click * rng.uniform(0.4, 1.0)
        pos += int(rng.uniform(0.018, 0.05) * SR)
    rustle = band(noise(sec), 400, 2500) * 0.12 * (0.6 + 0.4 * np.sin(2 * np.pi * 7 * t(sec)))
    return make_loop(x + rustle, 0.1)


def screech():
    # Hiss + a sour, wavering shriek. Short and nasty.
    sec = 1.3
    tt = t(sec)
    shape = env(len(tt), 0.04, 0.45)
    hiss = band(noise(sec), 2500, 9000) * shape * 0.8
    f = 900 + 350 * np.sin(2 * np.pi * 13 * tt) + 500 * np.exp(-tt * 3)
    shriek = np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)) * 0.25
    shriek = band(shriek, 600, 5000) * shape
    growl = np.sin(2 * np.pi * np.cumsum(70 + 20 * np.sin(2 * np.pi * 31 * tt)) / SR) * shape * 0.6
    return fade(hiss + shriek + growl, 0.005, 0.15)


def chase_loop():
    # 4 bars at 132 BPM: pounding low drums, heartbeat-like double hits, tense pulse.
    bpm = 132
    beat = 60 / bpm
    sec = beat * 16
    n = int(sec * SR)
    x = np.zeros(n)

    def hit(at, f0, dur, amp):
        i = int(at * SR)
        m = min(int(dur * SR), n - i)
        tt = np.arange(m) / SR
        tone = np.sin(2 * np.pi * np.cumsum(f0 * (1 + 2.5 * np.exp(-tt * 30))) / SR) * np.exp(-tt / (dur / 4))
        x[i:i + m] += tone * amp

    for b in range(16):
        hit(b * beat, 50, 0.45, 1.0)                     # kick on every beat
        hit(b * beat + beat * 0.25, 48, 0.3, 0.55)       # heartbeat "da-dum"
        if b % 2 == 1:                                   # snare-ish crack
            i = int((b * beat) * SR)
            m = int(0.18 * SR)
            x[i:i + m] += band(rng.standard_normal(m), 900, 5000) * env(m, 0.001, 0.04) * 0.45
    tt = t(sec)
    pulse = np.sin(2 * np.pi * 55 * tt) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * (bpm / 60) * 2 * tt))) * 0.18
    string = band(np.sign(np.sin(2 * np.pi * 220 * tt + 0.4 * np.sin(2 * np.pi * 5 * tt))), 300, 2500) * 0.06
    return x + pulse + string


def switch_click():
    # Heavy old switch: a sharp click and a low clunk, then the bulb's filament ping.
    sec = 0.35
    tt = t(sec)
    click = band(noise(sec), 2000, 9000) * env(len(tt), 0.0003, 0.004)
    clunk = np.sin(2 * np.pi * 140 * tt) * env(len(tt), 0.001, 0.03) * 0.7
    ping = np.sin(2 * np.pi * 2400 * tt) * env(len(tt), 0.04, 0.08) * 0.15
    return fade(click + clunk + ping)


def storm_loop():
    # Outdoors, and tiny: a wall of rain with heavy drops smacking the mud close by.
    sec = 12.0
    n = int(sec * SR)
    wall = band(noise(sec), 300, 8000) * 0.5 + low(noise(sec), 300) * 0.5
    splats = np.zeros(n)
    for pos in rng.integers(0, n - 6000, 260):
        d = int(rng.uniform(0.04, 0.12) * SR)
        thump = np.sin(2 * np.pi * rng.uniform(90, 180) * np.arange(d) / SR) * env(d, 0.001, 0.015)
        spray = band(rng.standard_normal(d), 1200, 6000) * env(d, 0.001, 0.03)
        splats[pos:pos + d] += (thump * 0.8 + spray) * rng.uniform(0.3, 1.0)
    gust = 0.75 + 0.25 * np.sin(2 * np.pi * 0.11 * t(sec)) * np.sin(2 * np.pi * 0.04 * t(sec) + 1)
    return make_loop((wall + splats * 0.9) * gust, 1.0)


def wind_loop():
    sec = 14.0
    tt = t(sec)
    x = noise(sec)
    gusts = 0.4 + 0.6 * np.clip(np.sin(2 * np.pi * 0.09 * tt) + 0.6 * np.sin(2 * np.pi * 0.23 * tt + 2), 0, None)
    howl = band(x, 250, 900) * gusts + band(x, 900, 2500) * gusts ** 2 * 0.4
    whistle = np.sin(2 * np.pi * (520 + 80 * np.sin(2 * np.pi * 0.3 * tt)) * tt) * gusts ** 3 * 0.05
    return make_loop(howl + whistle, 1.5)


def thunder():
    # Close strike: sharp crack, then a long rolling rumble.
    sec = 6.0
    tt = t(sec)
    crack = high(noise(sec), 800) * env(len(tt), 0.001, 0.08) * 1.2
    roll_env = np.clip(tt / 0.25, 0, 1) * np.exp(-tt / 1.8)
    wobble = 0.6 + 0.4 * np.abs(low(noise(sec), 4) * 6)
    rumble = low(noise(sec), 120, 4) * roll_env * wobble * 3
    mid = band(noise(sec), 120, 500) * roll_env * wobble * 0.8
    return fade(crack + rumble + mid, 0.001, 0.8)


def splash():
    sec = 0.6
    tt = t(sec)
    plop = np.sin(2 * np.pi * (300 + 900 * np.exp(-tt * 40)) * tt) * env(len(tt), 0.001, 0.05)
    spray = band(noise(sec), 800, 6000) * env(len(tt), 0.003, 0.12) * 0.8
    return fade(plop + spray)


def pour_loop():
    # Water gushing from a gutter onto mud: a heavy, frothy hiss.
    sec = 3.0
    x = band(noise(sec), 400, 5000, 3) * (0.8 + 0.2 * low(noise(sec), 6) * 8)
    gurgle = band(noise(sec), 150, 450) * 0.8
    return make_loop(x + gurgle, 0.3)


def zap():
    # Power line hit: violent crackle, a buzzing arc, and a pop as the transformer dies.
    sec = 1.6
    tt = t(sec)
    crackle = np.zeros(len(tt))
    for pos in rng.integers(0, int(0.9 * SR), 140):
        d = int(rng.uniform(0.001, 0.006) * SR)
        crackle[pos:pos + d] += high(rng.standard_normal(d), 2000) * rng.uniform(0.3, 1.0)
    arc = np.sign(np.sin(2 * np.pi * 120 * tt)) * band(noise(sec), 300, 4000) * np.exp(-tt / 0.4) * 0.5
    pop_at = int(0.95 * SR)
    pop = np.zeros(len(tt))
    m = int(0.25 * SR)
    pop[pop_at:pop_at + m] = low(rng.standard_normal(m), 400) * env(m, 0.001, 0.05) * 2.5
    return fade(crackle * np.exp(-tt / 0.7) + arc + pop, 0.001, 0.2)


def voice(f0, formants, sec, breath=0.15, vibrato=(5.5, 0.02)):
    """Source-filter voice: a buzzy glottal source with a pitch curve, through formant bands.
    f0: array of pitch (Hz) per sample; formants: list of (centre, width, gain)."""
    tt = t(sec)
    vib = 1 + vibrato[1] * np.sin(2 * np.pi * vibrato[0] * tt)
    phase = 2 * np.pi * np.cumsum(f0 * vib) / SR
    src = sum(np.sin(k * phase) / k for k in range(1, 30))          # saw-like, rich in harmonics
    src += breath * rng.standard_normal(len(tt))
    out = sum(g * band(src, max(40, c - w / 2), c + w / 2) for c, w, g in formants)
    return out


def cow_moo_scared():
    # A startled, rising-then-falling bellow with a wobble: "mMOOooh!"
    sec = 1.6
    tt = t(sec)
    f0 = 105 + 70 * np.sin(np.pi * np.clip(tt / 1.1, 0, 1)) ** 1.5 - 25 * np.clip((tt - 1.1) / 0.5, 0, 1)
    x = voice(f0, [(380, 220, 1.0), (850, 300, 0.55), (2500, 600, 0.12)], sec, breath=0.22, vibrato=(6.5, 0.035))
    shape = np.clip(tt / 0.12, 0, 1) * np.clip((sec - tt) / 0.35, 0, 1)
    return fade(x * shape, 0.01, 0.1)


def dog_bark(variant=0):
    # Barks with a different shape per take: 0 = double bark, 1 = single sharp bark,
    # 2 = a rough bark that ends in a yelp. Same dog (same formants), different delivery.
    sec = 0.75
    tt = t(sec)
    x = np.zeros(len(tt))
    pattern = {0: ((0.0, 620), (0.32, 560)), 1: ((0.0, 700),), 2: ((0.0, 540), (0.22, 820))}[variant]
    for start, f_hi in pattern:
        i = int(start * SR)
        m = int(0.2 * SR)
        lt = np.arange(m) / SR
        f0 = f_hi * np.exp(-lt * 3.5) + 180
        b = voice(f0, [(700, 400, 1.0), (1600, 600, 0.6), (3000, 900, 0.2)], 0.2, breath=0.5, vibrato=(0, 0))
        e = env(m, 0.004, 0.05)
        x[i:i + m] += b[:m] * e
        x[i:i + m] += low(rng.standard_normal(m), 300) * env(m, 0.002, 0.02) * 0.6
    return fade(x, 0.002, 0.05)


def dog_whine():
    sec = 1.2
    tt = t(sec)
    f0 = 900 + 380 * np.sin(np.pi * tt / sec) + 60 * np.sin(2 * np.pi * 7 * tt)
    x = voice(f0, [(1000, 500, 1.0), (2600, 800, 0.4)], sec, breath=0.3, vibrato=(7, 0.02))
    return fade(x * np.sin(np.pi * tt / sec) ** 0.7, 0.02, 0.15)


def dog_howl_scared():
    # A long, trembling, uncertain howl that cracks and trails into a whimper.
    sec = 3.4
    tt = t(sec)
    rise = np.clip(tt / 0.6, 0, 1)
    f0 = 420 + 260 * rise - 140 * np.clip((tt - 2.2) / 1.2, 0, 1) ** 1.5
    f0 = f0 * (1 + 0.035 * np.sin(2 * np.pi * 9 * tt) + 0.02 * np.sin(2 * np.pi * 3.1 * tt))   # shaky
    crack = (np.abs(tt - 1.55) < 0.06) * 180                                                      # voice breaks
    x = voice(f0 + crack, [(650, 300, 1.0), (1150, 400, 0.7), (2700, 700, 0.15)], sec, breath=0.35, vibrato=(0, 0))
    shape = np.clip(tt / 0.25, 0, 1) * np.clip((sec - tt) / 1.0, 0, 1) * (0.85 + 0.15 * np.sin(2 * np.pi * 4.5 * tt))
    return fade(x * shape, 0.02, 0.3)


def dog_whimpers(variant=0):
    # Short anxious whimpers with breathy pauses; the second take is two longer, lower whines.
    sec = 2.4
    n = int(sec * SR)
    x = np.zeros(n)
    beats = ((0.0, 1150), (0.75, 1300), (1.55, 1050)) if variant == 0 else ((0.1, 980), (1.05, 1120))
    for start, f in beats:
        m = int(0.45 * SR)
        lt = np.arange(m) / SR
        f0 = f + 250 * np.sin(np.pi * lt / 0.45) + 50 * np.sin(2 * np.pi * 11 * lt)
        w = voice(f0, [(1100, 500, 1.0), (2500, 700, 0.35)], 0.45, breath=0.45, vibrato=(0, 0))
        i = int(start * SR)
        x[i:i + m] += w[:m] * np.sin(np.pi * lt / 0.45) ** 0.6
    x += band(noise(sec), 300, 2500) * 0.04 * (0.5 + 0.5 * np.sin(2 * np.pi * 1.6 * t(sec)))     # panting
    return fade(x, 0.01, 0.2)


if __name__ == "__main__":
    # Animal sounds are real CC0 recordings now (Tools/prepare_recordings.py), not synthesized.
    save("zap", zap(), 0.9)
    save("storm_loop", storm_loop(), 0.75)
    save("wind_loop", wind_loop(), 0.6)
    save("thunder", thunder(), 0.95)
    save("splash", splash(), 0.8)
    save("pour_loop", pour_loop(), 0.7)
    save("switch_click", switch_click(), 0.8)
    save("skitter_loop", skitter_loop(), 0.6)
    save("screech", screech(), 0.9)
    save("chase_loop", chase_loop(), 0.75)
    for i in range(4):
        save(f"step_{i + 1}", footstep(i), 0.7)
    save("jump", jump(), 0.4)
    save("land", land(), 0.8)
    save("scrape_loop", scrape_loop(), 0.6)
    save("clang", clang(), 0.9)
    save("wood_thud", wood_thud(), 0.8)
    save("rain_loop", rain_loop(), 0.7)
    save("drone_loop", drone_loop(), 0.6)
    save("buzz_loop", buzz_loop(), 0.5)
    save("death", death(), 0.8)
    save("end_swell", end_swell(), 0.7)
