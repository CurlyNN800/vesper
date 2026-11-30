import json
import os
import subprocess
import sys
import tempfile

import numpy as np
from scipy import signal
from scipy.io import wavfile

ROOT = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(ROOT, "..", ".."))
AUDIO = os.path.join(REPO, "Assets", "_GAME", "Resources", "Audio")
TTS = os.path.join(ROOT, "tts.ps1")
SR = 48000

PROLOGUE = [
    {"breath": 0.26, "text": "Зажми.", "rate": "+6%", "pitch": "-8%", "gap": 0.12},
    {"text": "Сильнее зажми.", "rate": "+4%", "pitch": "-8%", "gap": 0.26},
    {"text": "Сейчас...", "rate": "-6%", "pitch": "-12%", "gap": 0.14},
    {"text": "сейчас что-нибудь придумаем.", "rate": "+8%", "pitch": "-12%", "gap": 0.12},
]

GRAVE = [
    {"breath": 0.36, "text": "Меня тоже зацепило.", "rate": "-10%", "pitch": "-14%", "gap": 0.3},
    {"text": "Я ненадолго.", "rate": "-14%", "pitch": "-16%", "gap": 0.2},
]

RECORD = [
    {"text": "Журнал.", "say": "Журнал.", "gap": 0.45},
    {"text": "23:40 — периметр прорван.", "say": "Двадцать три сорок. Периметр прорван.", "gap": 0.55},
    {"text": "23:52 — восточный блок не отвечает.", "say": "Двадцать три пятьдесят две. Восточный блок не отвечает.", "gap": 0.55},
    {"text": "00:10 — ставлю запись на автомат.", "say": "Ноль ноль десять. Ставлю запись на автомат.", "gap": 0.6},
    {"text": "Кто уцелел — уходите к лесу.", "say": "Кто уцелел — уходите к лесу.", "gap": 0.5},
    {"text": "Огни оставляю.", "say": "Огни оставляю.", "gap": 0.0},
]


def synth(text, rate, pitch, volume):
    with tempfile.TemporaryDirectory() as tmp:
        src = os.path.join(tmp, "line.txt")
        out = os.path.join(tmp, "line.wav")
        with open(src, "w", encoding="utf-8") as f:
            f.write(text)
        subprocess.run(
            ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", TTS,
             "-TextFile", src, "-Out", out, "-Rate", rate, "-Pitch", pitch, "-Volume", volume],
            check=True)
        rate_in, data = wavfile.read(out)
    if data.ndim > 1:
        data = data.mean(axis=1)
    x = data.astype(np.float64) / 32768.0
    x = signal.resample_poly(x, SR, rate_in)
    return trim(x)


def trim(x, threshold=0.004):
    env = np.abs(x)
    idx = np.where(env > threshold * max(env.max(), 1e-9) / 0.3)[0]
    if len(idx) == 0:
        return x
    a = max(idx[0] - int(0.01 * SR), 0)
    b = min(idx[-1] + int(0.04 * SR), len(x))
    return x[a:b]


def slow_pitch(x, factor):
    n = int(round(len(x) / factor))
    return signal.resample(x, n)


def envelope(x, ms=25):
    win = max(int(SR * ms / 1000), 1)
    k = np.hanning(win * 2 + 1)
    k /= k.sum()
    return np.convolve(np.abs(x), k, mode="same")


def band(x, lo, hi, order=4):
    sos = signal.butter(order, [lo, hi], btype="band", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def lowpass(x, hi, order=4):
    sos = signal.butter(order, hi, btype="low", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def highpass(x, lo, order=2):
    sos = signal.butter(order, lo, btype="high", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def peaking(x, freq, gain_db, q):
    a = 10 ** (gain_db / 40)
    w0 = 2 * np.pi * freq / SR
    alpha = np.sin(w0) / (2 * q)
    b = [1 + alpha * a, -2 * np.cos(w0), 1 - alpha * a]
    den = [1 + alpha / a, -2 * np.cos(w0), 1 - alpha / a]
    return signal.lfilter(np.array(b) / den[0], np.array(den) / den[0], x)


def saturate(x, drive):
    return np.tanh(x * drive) / np.tanh(drive)


def breath(rng, seconds, inhale=True):
    n = int(seconds * SR)
    noise = rng.standard_normal(n)
    noise = band(noise, 700, 3800, 2) * 0.6 + band(noise, 250, 900, 2) * 0.4
    t = np.linspace(0, 1, n)
    shape = np.sin(np.pi * t ** (0.6 if inhale else 1.4)) ** 1.6
    flutter = 1 + 0.25 * np.sin(2 * np.pi * rng.uniform(9, 15) * t * seconds)
    out = noise * shape * flutter
    return out / (np.abs(out).max() + 1e-9)


def hoarse(x, rng, amount):
    env = envelope(x, 15)
    env /= env.max() + 1e-9
    noise = band(rng.standard_normal(len(x)), 900, 6500, 2)
    noise /= np.abs(noise).max() + 1e-9
    rough = 1 + 0.18 * band(rng.standard_normal(len(x)), 40, 90, 2) / 0.05
    rough = np.clip(rough, 0.6, 1.4)
    y = x * rough + noise * env * amount * np.abs(x).max()
    return y


def companion(lines, seed, breath_gain, hoarse_amount, slow):
    rng = np.random.default_rng(seed)
    parts = [np.zeros(int(0.08 * SR))]
    breath_track = [np.zeros(int(0.08 * SR))]
    marks = []
    for line in lines:
        if line.get("breath"):
            b = breath(rng, line["breath"])
            parts.append(np.zeros(len(b)))
            breath_track.append(b * breath_gain)
        voice = synth(line["text"], line["rate"], line["pitch"], "soft")
        voice = slow_pitch(voice, slow)
        voice = hoarse(voice, rng, hoarse_amount)
        start = sum(len(p) for p in parts) / SR
        parts.append(voice)
        breath_track.append(np.zeros(len(voice)))
        marks.append((line["text"], start, start + len(voice) / SR))
        gap = int(line["gap"] * SR)
        exhale = breath(rng, line["gap"], inhale=False) * breath_gain * 0.35
        parts.append(np.zeros(gap))
        breath_track.append(exhale[:gap])
    voice = np.concatenate(parts)
    breaths = np.concatenate(breath_track)
    voice /= np.abs(voice).max() + 1e-9
    voice = highpass(voice, 110)
    voice = peaking(voice, 250, 3.0, 0.9)
    voice = peaking(voice, 2600, -4.0, 1.0)
    voice = lowpass(voice, 4200, 2)
    voice = saturate(voice * 1.0, 1.8)
    voice /= np.abs(voice).max() + 1e-9
    mix = voice + breaths
    mix = lowpass(highpass(mix, 90), 6000, 2)
    floor = band(rng.standard_normal(len(mix)), 200, 2500, 2) * 0.004
    mix = mix + floor
    return finish(mix, -5.0), marks


def radio(x, rng):
    y = band(x, 300, 3000, 4)
    y = peaking(y, 1400, 4.0, 1.2)
    y = saturate(y / (np.abs(y).max() + 1e-9), 3.2)
    return band(y, 300, 3000, 2)


def transmitter(lines, seed):
    rng = np.random.default_rng(seed)
    lead = int(0.55 * SR)
    voice_parts = [np.zeros(lead)]
    marks = []
    for line in lines:
        v = synth(line["say"], "-8%", "-6%", "medium")
        v = slow_pitch(v, 0.97)
        start = sum(len(p) for p in voice_parts) / SR
        voice_parts.append(v)
        end = start + len(v) / SR
        marks.append((line["text"], start, end))
        voice_parts.append(np.zeros(int(line["gap"] * SR)))
    tail = int(0.06 * SR)
    voice = np.concatenate(voice_parts)
    cut = int(marks[-1][2] * SR) + tail
    voice = np.concatenate([voice, np.zeros(max(cut - len(voice), 0))])[:cut]
    voice /= np.abs(voice).max() + 1e-9
    voice = radio(voice, rng)
    n = len(voice)
    t = np.arange(n) / SR

    hiss = band(rng.standard_normal(n), 300, 3000, 2)
    hiss /= np.abs(hiss).max()
    hiss_level = 0.05 + 0.025 * (1 + np.sin(2 * np.pi * 0.37 * t + 1.3))

    crackle = np.zeros(n)
    count = int(n / SR * 55)
    for pos in rng.integers(0, n - 200, count):
        length = int(rng.integers(8, 90))
        crackle[pos:pos + length] += rng.uniform(-1, 1) * np.exp(-np.arange(length) / (length / 4))
    crackle = band(crackle, 400, 3000, 2)
    crackle /= np.abs(crackle).max() + 1e-9

    bursts = np.zeros(n)
    spots = [0.0] + [m[2] + 0.08 for m in marks[:-1]]
    spots += list(rng.uniform(0.6, marks[-1][1], 3))
    for s in spots:
        length = rng.uniform(0.12, 0.35)
        a = int(s * SR)
        b = min(a + int(length * SR), n)
        if b <= a:
            continue
        seg = band(rng.standard_normal(b - a), 350, 2900, 2)
        shape = np.sin(np.linspace(0, np.pi, b - a)) ** 0.5
        bursts[a:b] += seg / (np.abs(seg).max() + 1e-9) * shape * rng.uniform(0.25, 0.45)

    gain = np.ones(n)
    for m in marks[1:-1]:
        if rng.random() < 0.75:
            mid = rng.uniform(m[1] + 0.25, m[2] - 0.2)
            length = rng.uniform(0.05, 0.11)
            a = int(mid * SR)
            b = int((mid + length) * SR)
            ramp = int(0.004 * SR)
            gain[a:b] = 0.08
            gain[a - ramp:a] = np.linspace(1, 0.08, ramp)
            gain[b:b + ramp] = np.linspace(0.08, 1, ramp)
    flutter = 1 - 0.12 * (0.5 + 0.5 * np.sin(2 * np.pi * 6.5 * t))

    mix = voice * gain * flutter + hiss * hiss_level + crackle * 0.11 + bursts
    click = int(0.03 * SR)
    key = band(rng.standard_normal(click), 300, 3000, 2) * np.exp(-np.arange(click) / (click / 5))
    mix[int(0.18 * SR):int(0.18 * SR) + click] += key * 0.6 / (np.abs(key).max() + 1e-9)
    mix = saturate(mix, 1.4)
    out = finish(mix, -3.0, fade_out=False)
    return out, marks


def finish(x, peak_db, fade_out=True):
    x = x - np.mean(x)
    fade = int(0.01 * SR)
    x[:fade] *= np.linspace(0, 1, fade)
    if fade_out:
        x[-fade * 4:] *= np.linspace(1, 0, fade * 4)
    x = x / (np.abs(x).max() + 1e-9) * 10 ** (peak_db / 20)
    return x


def write(name, x):
    path = os.path.join(AUDIO, name + ".wav")
    data = np.clip(np.round(x * 32767), -32768, 32767).astype(np.int16)
    wavfile.write(path, SR, data)
    return path, len(data) / SR


def main():
    report = {}
    only = set(sys.argv[1:])
    jobs = [
        ("voice_companion_prologue", lambda: companion(PROLOGUE, 11, 0.32, 0.55, 0.97)),
        ("voice_companion_grave", lambda: companion(GRAVE, 23, 0.36, 0.75, 0.96)),
        ("transmitter_record", lambda: transmitter(RECORD, 37)),
    ]
    for name, job in jobs:
        if only and name not in only:
            continue
        audio, marks = job()
        path, seconds = write(name, audio)
        report[name] = {
            "seconds": round(seconds, 3),
            "lines": [{"text": m[0], "start": round(m[1], 2), "end": round(m[2], 2)} for m in marks],
        }
        print(f"{name}: {seconds:.3f} s -> {path}")
        for m in marks:
            print(f"  {m[1]:6.2f}-{m[2]:6.2f}  {m[0]}")
    timings = os.path.join(ROOT, "timings.json")
    old = {}
    if os.path.exists(timings):
        with open(timings, encoding="utf-8") as f:
            old = json.load(f)
    old.update(report)
    with open(timings, "w", encoding="utf-8") as f:
        json.dump(old, f, ensure_ascii=False, indent=2)


if __name__ == "__main__":
    main()
