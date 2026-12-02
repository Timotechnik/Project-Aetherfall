#!/usr/bin/env python3
"""Offline speech asset production, not a Unity build. Standard library + eSpeak NG + FFmpeg.
Optional Piper: supply local ONNX models and a JSON speaker -> model mapping.
All variants, conditional lines, decisions and epilogues are rendered ahead of time.
"""
import argparse
import hashlib
import json
import pathlib
import re
import shutil
import subprocess
import tempfile
import wave

ROOT = pathlib.Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "Assets" / "Resources"
OUT = RESOURCES / "Voice"
VERSION = "voice-v1"
# voice variant, speed (words/min), pitch
PROFILES = {
    "Kaelen": ("m3", 151, 43), "Lyra": ("f3", 155, 54),
    "Nera": ("f2", 140, 43), "Selin": ("f4", 148, 50),
    "Oren": ("m2", 138, 35), "Asra": ("f1", 150, 47),
    "Yara": ("f3", 143, 49), "Meret": ("f2", 135, 57),
    "Bo": ("m4", 145, 34), "Imani": ("f4", 152, 46),
    "Mara": ("f1", 140, 54), "Tarek": ("m2", 130, 39),
    "Vex": ("m5", 147, 31), "Erzähler": ("m1", 136, 42),
    "Kind": ("f5", 165, 76), "Yaras Sohn": ("m1", 166, 68),
    "Angehörige": ("f2", 142, 50), "Familie": ("f1", 140, 48),
    "Kesselwart Jori": ("m4", 140, 38), "Zeichnerin Ada": ("f3", 155, 58),
    "Windenführer Tam": ("m2", 138, 35), "Stadtschreiberin Lio": ("f4", 150, 52),
    "Wartungshelferin Esra": ("f2", 155, 55), "Ankervertreterin Jale": ("f1", 143, 48),
}
FEMALE = {"Funkerin","Sanitäterin","Kinderwache","Kesselwärterin","Verfasserin","Gartenwache",
          "Archivarin","Ratskartografin","Ehemalige Ankerin"}
# Spoken outro lines are authored in CampaignDirector. Match them explicitly via IDs.
OUTRO_RE = re.compile(r'\{\s*"N\d{2}",\s*"([^"]+)"\s*\}')
def key(speaker, text):
    return hashlib.sha256((speaker + "\n" + text).encode("utf-8")).hexdigest()

def collect():
    lines = set()
    for folder in ("Dialogue", "Settlements"):
        for path in sorted((RESOURCES / folder).glob("*.txt")):
            for lineno, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
                if not line.strip():
                    continue
                f = line.strip().split("|")
                try:
                    if f[0] == "L": lines.add((f[1], f[2]))
                    elif f[0] == "R": lines.add((f[3], f[4]))
                    elif f[0] == "C":
                        lines.add(("Kaelen", f[3]))
                        lines.add((f[4], f[5]))
                    elif f[0] == "Z": lines.add(("Erzähler", f[3]))
                except IndexError as e:
                    raise ValueError(f"{path}:{lineno}: incomplete dialogue") from e
    director = (ROOT / "Assets/Scripts/Campaign/CampaignDirector.cs").read_text(encoding="utf-8")
    outro = OUTRO_RE.findall(director)
    if len(outro) != 6:
        raise ValueError("Expected six side-mission epilogue voice lines")
    lines.update(("Erzähler", t) for t in outro)
    # Include the final mission outcome as fallback if no epilogue choices exist.
    for path in sorted((RESOURCES / "Campaign").glob("*.txt")):
        for line in path.read_text(encoding="utf-8").splitlines():
            f = line.strip().split("|")
            if f[:2] == ["M", "H30"]:
                lines.add(("Erzähler", f[6]))
    if not lines or any(not s or not t for s,t in lines):
        raise ValueError("Empty speech catalog")
    return sorted(lines)

def profile(speaker):
    if speaker in PROFILES:
        return PROFILES[speaker]
    n = int(hashlib.sha256(speaker.encode()).hexdigest()[:8], 16)
    female = speaker in FEMALE or speaker.endswith("in")
    return (("f" if female else "m") + str(n % 4 + 1), 139 + n % 23, (47 if female else 34) + n % 15)

def render(speaker, text, dest, engine, models):
    with tempfile.TemporaryDirectory() as tmp:
        wav = pathlib.Path(tmp) / "line.wav"
        if engine == "piper":
            model = models.get(speaker, models.get("default"))
            if not model or not pathlib.Path(model).is_file():
                raise ValueError("Missing local Piper model for " + speaker)
            subprocess.run(["piper", "--model", model, "--output_file", str(wav)],
                           input=text, text=True, encoding="utf-8", check=True)
        else:
            exe = shutil.which("espeak-ng") or shutil.which("espeak")
            if not exe:
                raise RuntimeError("Install espeak-ng or espeak")
            variant, speed, pitch = profile(speaker)
            subprocess.run([exe, "-v", "de+"+variant, "-s", str(speed), "-p", str(pitch),
                            "-w", str(wav), "--stdin"], input=text, text=True, encoding="utf-8", check=True)
        with wave.open(str(wav), "rb") as audio:
            if audio.getnframes() < audio.getframerate() / 5:
                raise ValueError("Empty voice: " + speaker)
        temp = dest.with_suffix(".tmp.ogg")
        try:
            subprocess.run(["ffmpeg","-nostdin","-loglevel","error","-y","-i",str(wav),
                            "-af","highpass=f=75,alimiter=limit=0.85","-ac","1","-ar","24000",
                            "-c:a","libvorbis","-q:a","3",str(temp)], check=True)
            if temp.stat().st_size < 500 or temp.read_bytes()[:4] != b"OggS":
                raise ValueError("Invalid Ogg file")
            temp.replace(dest)
        finally:
            temp.unlink(missing_ok=True)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--engine", choices=("espeak","piper"), default="espeak")
    parser.add_argument("--models", type=pathlib.Path, help="Local Piper speaker-to-ONNX JSON mapping")
    parser.add_argument("--verify", action="store_true", help="Verify existing assets; never render")
    parser.add_argument("--list", action="store_true", help="Show coverage without rendering")
    args = parser.parse_args()
    entries = collect()
    print(f"{len(entries)} unique voice lines, {len(set(s for s,_ in entries))} speakers")
    if args.list:
        return
    models = json.loads(args.models.read_text(encoding="utf-8")) if args.models else {}
    ids = {key(s,t):(s,t) for s,t in entries}
    if len(ids) != len(entries):
        raise ValueError("Voice key collision")
    if not args.verify:
        OUT.mkdir(parents=True, exist_ok=True)
        for k,(s,t) in ids.items():
            dest = OUT / (k+".ogg")
            render(s,t,dest,args.engine,models)
        for old in OUT.glob("*.ogg"):
            if old.stem not in ids:
                old.unlink()
                old.with_suffix(".ogg.meta").unlink(missing_ok=True)
        # Deterministic GUIDs, stable across machines and both exports.
        for k in ids:
            guid = hashlib.sha256(("aetherfall-voice/"+k).encode()).hexdigest()[:32]
            (OUT/(k+".ogg.meta")).write_text(
                "fileFormatVersion: 2\nguid: "+guid+"\nAudioImporter:\n  externalObjects: {}\n"
                "  serializedVersion: 7\n  defaultSettings:\n    serializedVersion: 2\n"
                "    loadType: 1\n    sampleRateSetting: 0\n    sampleRateOverride: 24000\n"
                "    compressionFormat: 1\n    quality: 0.6\n    conversionMode: 0\n"
                "  platformSettingOverrides: {}\n  forceToMono: 1\n  normalize: 0\n"
                "  preloadAudioData: 0\n  loadInBackground: 0\n  ambisonic: 0\n"
                "  3D: 0\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n", encoding="utf-8")
        (OUT/"manifest.txt").write_text("\n".join(sorted(ids))+"\n",encoding="utf-8")
        (OUT/"manifest.txt.meta").write_text("fileFormatVersion: 2\nguid: 8f6783452ad94fb0a618539cab013901\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",encoding="utf-8")
        (OUT/"engine.txt").write_text(VERSION+" "+args.engine+"\n",encoding="utf-8")
        (OUT/"engine.txt.meta").write_text("fileFormatVersion: 2\nguid: 8f6783452ad94fb0a618539cab013902\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",encoding="utf-8")
    manifest = set((OUT/"manifest.txt").read_text(encoding="utf-8").splitlines())
    if manifest != set(ids):
        raise ValueError("Voice manifest does not match dialogue")
    for k in ids:
        path = OUT/(k+".ogg")
        if not path.is_file() or path.stat().st_size < 500 or path.read_bytes()[:4] != b"OggS":
            raise ValueError("Missing or invalid voice " + k)
    print("VOICE_COVERAGE_OK",len(ids))

if __name__ == "__main__":
    main()
