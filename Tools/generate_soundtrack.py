#!/usr/bin/env python3
import argparse
import array
import hashlib
import json
import math
import pathlib
import random
import wave

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets" / "Resources" / "Music"
RATE = 16000
BPM = 120
BEATS = 16
DURATION = BEATS * 60 / BPM
VERSION = "soundtrack-v1"
LICENSE = "CC0-1.0"

REGIONS = [
    {"id": "hafen", "name": "Hafen", "root": 50, "scale": [0, 2, 3, 5, 7, 8, 10],
     "chords": [[0, 3, 7], [5, 8, 12], [3, 7, 10], [7, 10, 14]], "texture": "water"},
    {"id": "brueche", "name": "Brueche", "root": 52, "scale": [0, 3, 5, 6, 7, 10, 12],
     "chords": [[0, 3, 7], [6, 10, 13], [3, 7, 10], [10, 12, 15]], "texture": "crystal"},
    {"id": "industrie", "name": "Industrie", "root": 43, "scale": [0, 2, 3, 5, 7, 8, 10],
     "chords": [[0, 3, 7], [5, 8, 12], [3, 7, 10], [10, 14, 17]], "texture": "machine"},
    {"id": "oberstadt", "name": "Oberstadt", "root": 57, "scale": [0, 2, 4, 6, 7, 9, 11],
     "chords": [[0, 4, 7], [5, 9, 12], [7, 11, 14], [2, 5, 9]], "texture": "air"},
    {"id": "monolith", "name": "Monolith", "root": 49, "scale": [0, 1, 3, 5, 7, 8, 11],
     "chords": [[0, 3, 7], [1, 5, 8], [0, 3, 6], [7, 10, 14]], "texture": "reactor"},
]

MOODS = {
    "exploration": {"density": 0.55, "drums": 0, "lead": 0.13, "bass": 0.12, "pad": 0.15, "pulse": 0.0},
    "tension": {"density": 0.7, "drums": 1, "lead": 0.1, "bass": 0.15, "pad": 0.13, "pulse": 0.07},
    "combat": {"density": 1.0, "drums": 2, "lead": 0.16, "bass": 0.2, "pad": 0.11, "pulse": 0.1},
}


def hz(midi):
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


def seed(*parts):
    return int(hashlib.sha256("|".join(str(p) for p in parts).encode()).hexdigest()[:16], 16)


def add_note(buffer, start, duration, midi, gain, kind="soft", attack=0.02, release=0.4):
    begin = max(0, int(start * RATE))
    end = min(len(buffer), int((start + duration + release) * RATE))
    frequency = hz(midi)
    for index in range(begin, end):
        t = (index - begin) / RATE
        if t < attack:
            env = t / attack
        elif t < duration:
            env = 1.0
        else:
            env = max(0.0, 1.0 - (t - duration) / release)
        phase = 2.0 * math.pi * frequency * t
        if kind == "sine":
            sample = math.sin(phase)
        elif kind == "bell":
            sample = 0.58 * math.sin(phase) + 0.27 * math.sin(phase * 2.01) + 0.12 * math.sin(phase * 3.99)
        elif kind == "reed":
            sample = 0.62 * math.sin(phase) + 0.24 * math.sin(phase * 3.0) + 0.1 * math.sin(phase * 5.0)
        elif kind == "pad":
            sample = 0.55 * math.sin(phase) + 0.28 * math.sin(phase * 1.002) + 0.13 * math.sin(phase * 0.998)
        else:
            sample = 0.72 * math.sin(phase) + 0.2 * math.sin(phase * 2.0) + 0.08 * math.sin(phase * 3.0)
        buffer[index] += sample * env * gain


def add_noise(buffer, start, duration, gain, rng, brightness=0.4, decay=18.0):
    begin = max(0, int(start * RATE))
    end = min(len(buffer), int((start + duration) * RATE))
    last = 0.0
    for index in range(begin, end):
        t = (index - begin) / RATE
        white = rng.random() * 2.0 - 1.0
        last += brightness * (white - last)
        value = white - last * 0.6
        buffer[index] += value * math.exp(-t * decay) * gain


def add_kick(buffer, start, gain, rng):
    begin = max(0, int(start * RATE))
    end = min(len(buffer), int((start + 0.42) * RATE))
    phase = 0.0
    for index in range(begin, end):
        t = (index - begin) / RATE
        frequency = 46.0 + 92.0 * math.exp(-t * 22.0)
        phase += 2.0 * math.pi * frequency / RATE
        env = math.exp(-t * 9.0)
        buffer[index] += (math.sin(phase) * 0.8 + (rng.random() * 2.0 - 1.0) * 0.08) * env * gain


def add_texture(buffer, region, rng):
    last = 0.0
    for index in range(len(buffer)):
        t = index / RATE
        white = rng.random() * 2.0 - 1.0
        last += 0.006 * (white - last)
        if region["texture"] == "water":
            value = last * (0.55 + 0.18 * math.sin(2.0 * math.pi * 0.083 * t))
        elif region["texture"] == "crystal":
            value = last * 0.35 + 0.018 * math.sin(2.0 * math.pi * 742.0 * t) * (0.5 + 0.5 * math.sin(2.0 * math.pi * 0.25 * t))
        elif region["texture"] == "machine":
            value = last * 0.7 + 0.035 * math.sin(2.0 * math.pi * 48.0 * t) + 0.012 * math.sin(2.0 * math.pi * 96.0 * t)
        elif region["texture"] == "air":
            value = last * (0.65 + 0.2 * math.sin(2.0 * math.pi * 0.0625 * t))
        else:
            value = last * 0.5 + 0.03 * math.sin(2.0 * math.pi * 36.0 * t) + 0.012 * math.sin(2.0 * math.pi * 72.0 * t)
        buffer[index] += value * 0.35


def render_track(region, mood_name):
    mood = MOODS[mood_name]
    rng = random.Random(seed(VERSION, region["id"], mood_name))
    data = [0.0] * int(RATE * DURATION)
    beat = 60.0 / BPM
    scale = region["scale"]
    chords = region["chords"]
    add_texture(data, region, rng)
    for bar in range(4):
        chord = chords[bar % len(chords)]
        bar_start = bar * 4 * beat
        for degree in chord:
            add_note(data, bar_start, beat * 3.8, region["root"] + degree, mood["pad"], "pad", 0.28, 0.65)
        bass_note = region["root"] - 12 + chord[0]
        if mood_name == "exploration":
            add_note(data, bar_start, beat * 1.7, bass_note, mood["bass"], "sine", 0.02, 0.55)
            add_note(data, bar_start + beat * 2, beat * 1.7, bass_note, mood["bass"] * 0.8, "sine", 0.02, 0.55)
        elif mood_name == "tension":
            for step in range(4):
                add_note(data, bar_start + step * beat, beat * 0.45, bass_note, mood["bass"], "sine", 0.01, 0.2)
        else:
            for step in range(8):
                note = bass_note if step % 2 == 0 else bass_note + 7
                add_note(data, bar_start + step * beat * 0.5, beat * 0.34, note, mood["bass"], "reed", 0.005, 0.12)
        motif = [0, 2, 4, 3, 2, 1, 0, 4, 2, 3, 4, 2]
        for step, degree_index in enumerate(motif):
            if step % 2 and mood_name == "exploration":
                continue
            if step % 3 and mood_name == "tension":
                continue
            note = region["root"] + 12 + scale[degree_index % len(scale)]
            if mood_name == "combat" and step % 4 == 0:
                note += 1
            start = bar_start + step * beat * 0.75
            add_note(data, start, beat * 0.48, note, mood["lead"], "bell" if mood_name == "exploration" else "reed", 0.012, 0.22)
    if mood["pulse"]:
        for step in range(32):
            add_note(data, step * beat * 0.5, beat * 0.18, region["root"] + 7, mood["pulse"], "sine", 0.005, 0.08)
    if mood["drums"] >= 1:
        for step in (0, 8):
            add_kick(data, step * beat, 0.3, rng)
    if mood["drums"] >= 2:
        for step in (0, 4, 8, 12):
            add_kick(data, step * beat, 0.55, rng)
        for step in (2, 6, 10, 14):
            add_noise(data, step * beat, 0.22, 0.18, rng, 0.55, 16.0)
        for step in range(32):
            if step % 2 == 0:
                add_noise(data, step * beat * 0.5, 0.05, 0.065, rng, 0.85, 42.0)
    peak = max(abs(value) for value in data) or 1.0
    scale_factor = 0.86 / peak
    fade = int(RATE * 0.06)
    for index, value in enumerate(data):
        shaped = math.tanh(value * scale_factor * 1.15)
        if index < fade:
            shaped *= index / fade
        if index >= len(data) - fade:
            shaped *= (len(data) - index - 1) / fade
        data[index] = max(-1.0, min(1.0, shaped))
    return data


def wav_bytes(data):
    samples = array.array("h", (int(max(-1.0, min(1.0, value)) * 32767) for value in data))
    return samples.tobytes()


def track_guid(path):
    return hashlib.sha256(("aetherfall-music/" + path.stem).encode()).hexdigest()[:32]


def track_meta(guid):
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "AudioImporter:\n  externalObjects: {}\n  serializedVersion: 7\n"
        "  defaultSettings:\n    serializedVersion: 2\n    loadType: 2\n"
        f"    sampleRateSetting: 0\n    sampleRateOverride: {RATE}\n"
        "    compressionFormat: 0\n    quality: 1\n    conversionMode: 0\n"
        "  platformSettingOverrides: {}\n  forceToMono: 1\n  normalize: 0\n"
        "  preloadAudioData: 0\n  loadInBackground: 0\n  ambisonic: 0\n  3D: 0\n"
        "  userData:\n  assetBundleName:\n  assetBundleVariant:\n"
    )


def text_asset_meta(guid):
    return (
        "fileFormatVersion: 2\n"
        "guid: " + guid +
        "\nTextScriptImporter:\n  externalObjects: {}\n  userData:\n"
        "  assetBundleName:\n  assetBundleVariant:\n"
    )


def folder_meta():
    return (
        "fileFormatVersion: 2\n"
        "guid: 3e6f19b27c4d4e9a8b1f5d3c7a2e6b40\nfolderAsset: yes\n"
        "DefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n"
    )


def write_track(path, frames):
    with wave.open(str(path), "wb") as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(RATE)
        handle.writeframes(frames)
    guid = track_guid(path)
    (OUT / (path.name + ".meta")).write_text(track_meta(guid), encoding="utf-8")
    return path.read_bytes(), guid


def verify_track(path, expected_frames):
    if not path.is_file():
        raise SystemExit(f"missing asset: {path.name}")
    try:
        with wave.open(str(path), "rb") as handle:
            if (handle.getnchannels(), handle.getsampwidth(), handle.getframerate(), handle.getnframes()) != (
                1, 2, RATE, int(RATE * DURATION)
            ):
                raise SystemExit(f"invalid WAV header: {path.name}")
            actual_frames = handle.readframes(handle.getnframes())
    except (wave.Error, EOFError) as exception:
        raise SystemExit(f"invalid WAV file {path.name}: {exception}")
    if actual_frames != expected_frames:
        raise SystemExit(f"asset mismatch: {path.name}")
    return path.read_bytes()


def analyze(data):
    peak = max(abs(value) for value in data)
    rms = math.sqrt(sum(value * value for value in data) / len(data))
    silent = sum(1 for value in data if abs(value) < 0.001) / len(data)
    buckets = 16
    size = max(1, len(data) // buckets)
    envelope = []
    for start in range(0, len(data), size):
        part = data[start:start + size]
        if not part:
            continue
        value = math.sqrt(sum(sample * sample for sample in part) / len(part))
        envelope.append(round(value, 4))
    return {"peak": round(peak, 4), "rms": round(rms, 4),
            "silenceFraction": round(silent, 4), "envelope": envelope}


def main():
    parser = argparse.ArgumentParser(description="Generate the original Aetherfall soundtrack offline.")
    parser.add_argument("--verify", action="store_true", help="Regenerate in memory and compare without modifying assets.")
    args = parser.parse_args()
    if args.verify:
        if not OUT.is_dir():
            raise SystemExit("missing soundtrack directory: " + str(OUT))
    else:
        OUT.mkdir(parents=True, exist_ok=True)
        (ROOT / "Assets" / "Resources" / "Music.meta").write_text(folder_meta(), encoding="utf-8")
    manifest = {
        "format": VERSION,
        "license": LICENSE,
        "provenance": "Deterministic original synthesis; no third-party samples or network services.",
        "sampleRate": RATE,
        "channels": 1,
        "bitsPerSample": 16,
        "bpm": BPM,
        "beats": BEATS,
        "durationSeconds": DURATION,
        "tracks": [],
    }
    for region in REGIONS:
        for mood_name in MOODS:
            print(f"{'verifying' if args.verify else 'generating'} {region['id']}-{mood_name}", flush=True)
            data = render_track(region, mood_name)
            path = OUT / f"{region['id']}-{mood_name}.wav"
            expected_frames = wav_bytes(data)
            if args.verify:
                actual = verify_track(path, expected_frames)
                guid = track_guid(path)
                meta_path = OUT / (path.name + ".meta")
                if not meta_path.is_file() or meta_path.read_text(encoding="utf-8") != track_meta(guid):
                    raise SystemExit(f"asset metadata mismatch: {meta_path.name}")
            else:
                actual, guid = write_track(path, expected_frames)
            manifest["tracks"].append({
                "file": path.name,
                "region": region["name"],
                "mood": mood_name,
                "guid": guid,
                "bytes": len(actual),
                "sha256": hashlib.sha256(actual).hexdigest(),
                **analyze(data),
            })
    manifest_path = OUT / "manifest.json"
    manifest_text = json.dumps(manifest, ensure_ascii=False, indent=2) + "\n"
    license_text = (
        "Original Aetherfall soundtrack generated by Tools/generate_soundtrack.py.\n"
        "License: CC0-1.0. No third-party recordings, samples or network services were used.\n"
    )
    for name, guid in (("manifest.json", "9c4d7a1e6b2f4a8d95e3c0b7f6a1d284"),
                       ("LICENSE.txt", "1f7b3d9e5a2c4f8b96d0e4c7a3b5f219")):
        meta = OUT / (name + ".meta")
        if args.verify:
            expected = manifest_text if name == "manifest.json" else license_text
            asset = OUT / name
            if not asset.is_file() or asset.read_text(encoding="utf-8") != expected:
                raise SystemExit(f"asset mismatch: {asset.name}")
            if not meta.is_file() or meta.read_text(encoding="utf-8") != text_asset_meta(guid):
                raise SystemExit(f"asset metadata mismatch: {meta.name}")
        else:
            (OUT / name).write_text(manifest_text if name == "manifest.json" else license_text, encoding="utf-8")
            meta.write_text(text_asset_meta(guid), encoding="utf-8")
    if args.verify:
        music_meta = ROOT / "Assets" / "Resources" / "Music.meta"
        if not music_meta.is_file() or music_meta.read_text(encoding="utf-8") != folder_meta():
            raise SystemExit("asset metadata mismatch: Music.meta")
    print(f"soundtrack {VERSION}: {len(manifest['tracks'])} tracks {'verified' if args.verify else 'generated'}, "
          f"{DURATION:.1f}s each, {RATE} Hz mono")
    print(f"manifest: {manifest_path.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
