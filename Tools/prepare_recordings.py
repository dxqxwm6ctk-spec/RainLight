"""Turn downloaded CC0 recordings into clean, distinct game takes.

  MeshForge/.venv/Scripts/python.exe -I Tools/prepare_recordings.py <download folder>

Expects (inside the folder, as downloaded/extracted):
  extract/dog/Dog/*.wav      "Dog sounds" by pauliuw, OpenGameArt, CC0
  extract/rain/*.ogg         "Rain (loopable)" by Ylmir, OpenGameArt, CC0
  rain-thunder.ogg           "Rain + Long Thunder" by WuxiaScrub, OpenGameArt, CC0
  cow*.ogg|wav (optional)    "Cow Moos #1" by Joseph Sardin, BigSoundBank, CC0

Writes 44.1 kHz WAVs to Assets/Tiny/Audio/Recorded, each a different take (never a copy
of another), plus CREDITS.txt. Thunder is cut into three takes (close / far / rolling)
from the one recording so consecutive strikes don't sound identical.
"""
import sys
from pathlib import Path

import numpy as np
import soundfile as sf
from scipy.signal import butter, resample_poly, sosfilt

OUT = Path(__file__).resolve().parent.parent / "Assets" / "Tiny" / "Audio" / "Recorded"
SR = 44100


def load(path):
    x, sr = sf.read(str(path), always_2d=True)
    x = x.mean(axis=1)
    if sr != SR:
        g = np.gcd(sr, SR)
        x = resample_poly(x, SR // g, sr // g)
    return x


def trim_silence(x, thresh=0.02, pad=0.03):
    idx = np.where(np.abs(x) > thresh * np.abs(x).max())[0]
    if len(idx) == 0:
        return x
    a = max(0, idx[0] - int(pad * SR)); b = min(len(x), idx[-1] + int(pad * SR))
    return x[a:b]


def fade(x, fin=0.005, fout=0.05):
    x = x.copy()
    i, o = int(fin * SR), int(fout * SR)
    if i: x[:i] *= np.linspace(0, 1, i)
    if o: x[-o:] *= np.linspace(1, 0, o)
    return x


def normalize(x, peak=0.85):
    m = np.abs(x).max()
    return x if m == 0 else x * (peak / m)


def soft_clip(x):
    # Tame the one bark that was recorded clipped, without a hard edge.
    return np.tanh(x * 1.2) / np.tanh(1.2)


def lowpass(x, hz):
    return sosfilt(butter(4, hz, "lowpass", fs=SR, output="sos"), x)


def save(name, x, credits, source):
    OUT.mkdir(parents=True, exist_ok=True)
    sf.write(str(OUT / f"{name}.wav"), np.clip(x, -1, 1).astype(np.float32), SR, subtype="PCM_16")
    credits.append(f"{name}.wav  <-  {source}")
    print(f"{name:24s} {len(x) / SR:5.2f}s")


def main(src: Path):
    credits = []
    dog = src / "extract" / "dog" / "Dog"
    dog_src = '"Dog sounds" by pauliuw (OpenGameArt) - CC0'
    if dog.exists():
        # Four genuinely different barks, used once each.
        for i, f in enumerate(["Dog Bark.wav", "Dog Bark 1.wav", "Dog Bark 2.wav", "Dog Bark 3.wav"], 1):
            if (dog / f).exists():
                x = trim_silence(load(dog / f))
                save(f"dog_bark_rec_{i}", fade(normalize(soft_clip(x), 0.9)), credits, f"{dog_src}: {f}")
        # Two different whimpers (quiet in the original: lifted).
        for i, f in enumerate(["Sad Dog.wav", "Sad Dog 1.wav"], 1):
            if (dog / f).exists():
                save(f"dog_whimper_rec_{i}", fade(normalize(trim_silence(load(dog / f), 0.04), 0.8), 0.02, 0.3),
                     credits, f"{dog_src}: {f}")

    rain = src / "extract" / "rain"
    rain_src = '"Rain (loopable)" by Ylmir (OpenGameArt) - CC0'
    if rain.exists():
        # Already seamless loops: only level-matched, never cut (a cut would break the loop).
        for tag, f in zip("abcd", ["2.ogg", "1.ogg", "3.ogg", "4.ogg"]):
            if (rain / f).exists():
                save(f"rain_loop_rec_{tag}", normalize(load(rain / f), 0.7), credits, f"{rain_src}: {f}")

    storm = src / "rain-thunder.ogg"
    storm_src = '"Rain + Long Thunder" by WuxiaScrub (OpenGameArt) - CC0'
    if storm.exists():
        x = load(storm)
        def cut(a, b): return x[int(a * SR):int(b * SR)]
        save("thunder_rec_close", fade(normalize(cut(19.0, 34.0), 0.95), 0.08, 2.0), credits, f"{storm_src}: 19-34 s")
        save("thunder_rec_far", fade(normalize(lowpass(cut(22.0, 37.0), 900), 0.6), 0.6, 2.5), credits,
             f"{storm_src}: 22-37 s, low-passed (distant)")
        save("thunder_rec_roll", fade(normalize(lowpass(cut(26.0, 42.0), 1800), 0.75), 0.4, 3.0), credits,
             f"{storm_src}: 26-42 s, rolling tail")

    for f in sorted(list(src.glob("cow*.ogg")) + list(src.glob("cow*.wav")) + list(src.glob("Cow*.*"))):
        # "Cow Moos #1" holds five separate moos: split them into five takes.
        x = load(f)
        env = np.convolve(np.abs(x), np.ones(int(0.05 * SR)) / int(0.05 * SR), mode="same")
        on = env > 0.15 * env.max()
        edges = np.flatnonzero(np.diff(on.astype(int)))
        spans = [(edges[i], edges[i + 1]) for i in range(0, len(edges) - 1, 2)]
        spans = [(a, b) for a, b in spans if (b - a) > 0.35 * SR][:5]
        for i, (a, b) in enumerate(spans, 1):
            seg = x[max(0, a - int(0.08 * SR)):min(len(x), b + int(0.25 * SR))]
            save(f"cow_moo_rec_{i}", fade(normalize(seg, 0.9), 0.02, 0.2), credits,
                 f'"Cow Moos #1" by Joseph Sardin (BigSoundBank) - CC0: moo {i}')
        break

    (OUT / "CREDITS.txt").write_text(
        "Real recordings used in Tiny (all CC0 / public domain - credit optional, given anyway):\n\n"
        + "\n".join(credits) + "\n", encoding="utf-8")
    print(f"{len(credits)} takes -> {OUT}")


if __name__ == "__main__":
    main(Path(sys.argv[1]))
