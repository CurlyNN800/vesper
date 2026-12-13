import argparse
import json
import re
import subprocess
import tempfile
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile

root = Path(__file__).resolve().parents[2]
audio = root / "Assets/_GAME/Resources/Audio"
titles = root / "Assets/_GAME/Resources/VoiceSubtitles.json"
source = Path(__file__).with_name("vesper-ru.txt")
rate = 24000

def render():
    blocks = re.split(r"^\[([a-z0-9_]+)\]\s*\n", source.read_text(encoding="utf-8-sig"), flags=re.M)
    scripts = dict(zip(blocks[1::2], (t.strip() for t in blocks[2::2])))
    if len(scripts) != 20:
        raise ValueError(f"Expected 20 clips, got {len(scripts)}")
    rows = []
    for key, script in scripts.items():
        beats = re.split(r"(?<=[.!?])\s+|\n", script)
        for i, beat in enumerate(beats):
            tempo = "+7%" if key.startswith("vesper_thought") else "-1%"
            if key == "voice_companion_prologue":
                tempo = "+12%"
            if key == "voice_companion_grave":
                tempo = "-6%"
            rows.append(dict(id=f"{key}_{i:02}", key=key, spoken=beat, rate=tempo, pitch="-7%"))

    with tempfile.TemporaryDirectory() as work:
        work = Path(work)
        manifest = work / "lines.json"
        manifest.write_text(json.dumps(rows, ensure_ascii=False), encoding="utf-8")
        command = (
            "& ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 " + quote(Path(__file__).with_name("render-ru.ps1")) +
            "))) -Manifest " + quote(manifest) + " -Output " + quote(work)
        )
        subprocess.run(["powershell.exe", "-NoProfile", "-Command", command], check=True)

        index = []
        for key in scripts:
            chunks = []
            entries = []
            samples = 0
            is_radio = key == "transmitter_record"
            for row in (r for r in rows if r["key"] == key):
                file_rate, pcm = wavfile.read(work / (row["id"] + ".wav"))
                x = pcm.astype(np.float64) / 32768
                if x.ndim > 1:
                    x = x.mean(axis=1)
                audible = np.flatnonzero(np.abs(x) > .005)
                if not audible.size:
                    raise RuntimeError(f"No speech in {row['id']}")
                x = x[max(0, audible[0]-file_rate//32):audible[-1]+file_rate//16]
                x = signal.resample_poly(x, rate, file_rate)
                if is_radio:
                    sos = signal.butter(2, (240, 3100), btype="bandpass", fs=rate, output="sos")
                    x = signal.sosfilt(sos, x)
                peak = np.max(np.abs(x))
                x *= .70 / peak
                display = {"Двадцать три сорок.": "23:40", "Двадцать три пятьдесят две.": "23:52",
                           "Ноль ноль десять.": "00:10"}.get(row["spoken"], row["spoken"])
                entries.append(dict(time=round(samples/rate, 4), text=display))
                gap = np.zeros(int(rate * (.31 if is_radio else .17)))
                chunks.extend((x, gap))
                samples += len(x) + len(gap)
            pcm = np.concatenate(chunks)
            wavfile.write(audio / (key + ".wav"), rate, np.int16(np.clip(pcm, -1, 1)*32767))
            index.append(dict(id=key, seconds=round(samples/rate, 4), lines=entries))
            print(f"{key}: {samples/rate:.2f}s")
        titles.write_text(json.dumps({"tracks": index}, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")

def quote(path):
    return "'" + str(path).replace("'", "''") + "'"

if __name__ == "__main__":
    render()
