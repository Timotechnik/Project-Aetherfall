#!/usr/bin/env python3
"""Offline speech asset production, not a Unity build. Standard library + eSpeak NG + FFmpeg.
Optional Piper: supply local ONNX models and a JSON speaker -> model mapping.
All variants, conditional lines, decisions and epilogues are rendered ahead of time.
"""
import argparse
import array
import math
import sys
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
VERSION = "voice-v2"
ENVELOPE_HZ = 50
PCM_RATE = 24000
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
    side_ids = set()
    for path in sorted((RESOURCES / "Campaign").glob("*.txt")):
        for line in path.read_text(encoding="utf-8").splitlines():
            fields = line.strip().split("|")
            if fields[0] == "N":
                side_ids.add(fields[1])
    entries = re.findall(r'\{\s*"(N\d+)"\s*,\s*"([^"]+)"\s*\}', director)
    ids = [identity for identity, _ in entries]
    if not ids or len(ids) != len(set(ids)) or set(ids) != side_ids:
        raise ValueError("Invalid or duplicate side-mission epilogue IDs")
    if len(entries) != len(outro):
        raise ValueError("Side-mission epilogue extraction mismatch")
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

def toolchain():
    return {
        "ffmpeg": shutil.which("ffmpeg"),
        "espeakNg": shutil.which("espeak-ng"),
        "espeak": shutil.which("espeak"),
        "piper": shutil.which("piper"),
    }

def inventory(entries):
    speakers = sorted(set(speaker for speaker, _ in entries))
    return {
        "status": "VOICE_INVENTORY_OK",
        "version": VERSION,
        "lines": len(entries),
        "speakers": len(speakers),
        "characters": sum(len(text) for _, text in entries),
        "bySpeaker": {speaker: sum(1 for current, _ in entries if current == speaker) for speaker in speakers},
        "toolchain": toolchain(),
    }

def render(speaker, text, dest, engine, models, recordings=None):
    with tempfile.TemporaryDirectory() as tmp:
        wav = pathlib.Path(tmp) / "line.wav"
        if engine == "recorded":
            source = recordings / (key(speaker,text)+".wav")
            if not source.is_file():
                raise ValueError("Missing recorded line: "+speaker+" "+str(source))
            # Normalize any input WAV to mono PCM before the common encoding step.
            subprocess.run(["ffmpeg","-nostdin","-v","error","-y","-i",str(source),
                            "-ac","1","-ar",str(PCM_RATE),"-c:a","pcm_s16le",str(wav)],check=True)
        elif engine == "piper":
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

def inspect_audio(path):
    # Decode the entire asset, not just its header. A truncated or silent file must not ship.
    pcm = subprocess.check_output(["ffmpeg","-nostdin","-v","error","-xerror","-i",str(path),
                                   "-ac","1","-ar",str(PCM_RATE),"-f","s16le","-"])
    if len(pcm) % 2:
        raise ValueError("Invalid PCM byte count: "+str(path))
    samples = array.array("h")
    samples.frombytes(pcm)
    if sys.byteorder != "little":
        samples.byteswap()
    seconds = len(samples)/PCM_RATE
    if not .2 <= seconds <= 120:
        raise ValueError("Invalid speech duration: "+str(path))
    block = PCM_RATE // ENVELOPE_HZ
    frames = []
    peak = 0
    non_silent = 0
    for start in range(0,len(samples),block):
        part = samples[start:start+block]
        rms = math.sqrt(sum(v*v for v in part)/len(part))/32768
        peak = max(peak,max(abs(v) for v in part))
        non_silent += rms > .009
        # The byte value represents RMS in [0,1]; the animation amplifies it at runtime.
        frames.append(min(255,round(rms*255)))
    if peak < 600 or non_silent < 3 or non_silent / len(frames) < .045:
        raise ValueError("Silent or near-silent voice: "+str(path))
    return seconds, bytes(frames).hex()

def write_text_asset(name,text,guid):
    (OUT/name).write_text(text,encoding="utf-8")
    (OUT/(name+".meta")).write_text("fileFormatVersion: 2\nguid: "+guid+
        "\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",encoding="utf-8")

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--engine", choices=("espeak","piper","recorded"), default="espeak")
    parser.add_argument("--models", type=pathlib.Path, help="Local Piper speaker-to-ONNX JSON mapping")
    parser.add_argument("--recordings",type=pathlib.Path,help="Folder of approved WAV recordings named by line SHA-256")
    parser.add_argument("--catalog",type=pathlib.Path,help="Export recording script as UTF-8 TSV, no synthesis")
    parser.add_argument("--inventory",type=pathlib.Path,help="Write counted speaker/line inventory as JSON")
    parser.add_argument("--report",type=pathlib.Path,help="Write decoded-audio QA report as JSON")
    parser.add_argument("--verify", action="store_true", help="Verify existing assets; never render")
    parser.add_argument("--list", action="store_true", help="Show coverage without rendering")
    args = parser.parse_args()
    entries = collect()
    print(f"{len(entries)} unique voice lines, {len(set(s for s,_ in entries))} speakers")
    if args.catalog:
        args.catalog.parent.mkdir(parents=True,exist_ok=True)
        args.catalog.write_text("id\tspeaker\ttext\n"+"\n".join(
            key(s,t)+"\t"+s+"\t"+t.replace("\t"," ") for s,t in entries)+"\n",encoding="utf-8")
        return
    if args.inventory:
        args.inventory.parent.mkdir(parents=True,exist_ok=True)
        args.inventory.write_text(json.dumps(inventory(entries),ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        return
    if args.list:
        return
    if args.engine=="recorded" and not args.verify and not args.recordings:
        parser.error("--engine recorded requires --recordings")
    if args.engine=="piper" and not args.verify and not args.models:
        parser.error("--engine piper requires --models")
    available = toolchain()
    needed = ["ffmpeg"]
    if not args.verify:
        needed += ["piper"] if args.engine == "piper" else ["espeak"] if args.engine == "espeak" else []
    missing = [name for name in needed if not (available[name] or (name == "espeak" and available["espeakNg"]))]
    if missing:
        raise SystemExit("VOICE_TOOLCHAIN_BLOCKED: missing local tools: " + ", ".join(missing) +
                         "; no download or paid fallback attempted")
    models = json.loads(args.models.read_text(encoding="utf-8")) if args.models else {}
    ids = {key(s,t):(s,t) for s,t in entries}
    if len(ids) != len(entries):
        raise ValueError("Voice key collision")
    if not args.verify:
        OUT.mkdir(parents=True, exist_ok=True)
        for k,(s,t) in ids.items():
            dest = OUT / (k+".ogg")
            render(s,t,dest,args.engine,models,args.recordings)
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
    durations, envelopes = {}, {}
    for k in sorted(ids):
        path=OUT/(k+".ogg")
        if not path.is_file() or path.stat().st_size < 500 or path.read_bytes()[:4] != b"OggS":
            raise ValueError("Missing or invalid voice "+k)
        duration, envelope=inspect_audio(path)
        durations[k]=round(duration,3)
        envelopes[k]=envelope
    envelope_text="\n".join(k+"|"+v for k,v in envelopes.items())+"\n"
    if not args.verify:
        write_text_asset("envelopes.txt",envelope_text,"8f6783452ad94fb0a618539cab013908")
    else:
        stored=(OUT/"envelopes.txt").read_text(encoding="utf-8")
        if stored != envelope_text:
            raise ValueError("Voice envelope does not match decoded speech")
    engine_text=(OUT/"engine.txt").read_text(encoding="utf-8").strip()
    if engine_text not in {VERSION+" "+kind for kind in ("espeak","piper","recorded")}:
        raise ValueError("Unknown or outdated voice engine metadata; regenerate the pack")
    manifest = set((OUT/"manifest.txt").read_text(encoding="utf-8").splitlines())
    actual = {path.stem for path in OUT.glob('*.ogg')}
    if actual != set(ids):
        raise ValueError('Missing or obsolete voice files in pack')
    if manifest != set(ids):
        raise ValueError("Voice manifest does not match dialogue")
    for k in ids:
        path = OUT/(k+".ogg")
        if not path.is_file() or path.stat().st_size < 500 or path.read_bytes()[:4] != b"OggS":
            raise ValueError("Missing or invalid voice " + k)
    if args.report:
        args.report.parent.mkdir(parents=True,exist_ok=True)
        args.report.write_text(json.dumps({"status":"VOICE_COVERAGE_OK","engine":engine_text,
            "lines":len(ids),"speakers":len(set(s for s,_ in entries)),
            "seconds":round(sum(durations.values()),2),
            "durations":durations},ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print("VOICE_COVERAGE_OK",len(ids))

if __name__ == "__main__":
    main()
