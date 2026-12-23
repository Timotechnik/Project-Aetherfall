#!/usr/bin/env python3
"""Create a hash-backed inventory of project assets and declared build content."""

import argparse
import csv
import hashlib
import io
from pathlib import Path
import runpy
import subprocess


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "docs/ASSET_RIGHTS_INVENTORY.csv"
FIELDS = ("path", "evidence_sha256", "evidence_type", "content_type", "source_evidence", "rights_attribution_status")


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def asset_rows():
    voice_generator = ROOT / "Tools/generate_voices.py"
    voice_catalog = runpy.run_path(str(voice_generator), run_name="aetherfall_voice_catalog")
    voice_entries = voice_catalog["collect"]()
    voice_key = voice_catalog["key"]
    voice_output = ROOT / "Assets/Resources/Voice"
    music_generator = ROOT / "Tools/generate_soundtrack.py"
    music_source = "Tools/generate_soundtrack.py SHA-256 " + sha256(music_generator)
    weapon_generator = ROOT / "Tools/generate_weapon_textures.py"
    blender_generator = ROOT / "Tools/build_weapon_blender.py"
    weapon_source = "Tools/generate_weapon_textures.py SHA-256 " + sha256(weapon_generator)
    blender_source = "Tools/build_weapon_blender.py SHA-256 " + sha256(blender_generator)
    engine_path = voice_output / "engine.txt"
    engine_description = engine_path.read_text(encoding="utf-8").strip() if engine_path.is_file() else "voice-v2 espeak"

    result = subprocess.run(
        ["git", "ls-files", "--cached", "--others", "--exclude-standard", "-z", "--", "Assets"],
        cwd=ROOT, check=True, capture_output=True,
    )
    paths = sorted(path.decode("utf-8") for path in result.stdout.split(b"\0") if path)
    rows = []
    for relative in paths:
        path = ROOT / relative
        if not path.is_file() or relative.endswith(".meta"):
            continue
        if relative.startswith("Assets/Resources/Voice/") and (
            path.suffix.lower() == ".ogg" or
            path.name in {"engine.txt", "manifest.txt", "envelopes.txt"}
        ):
            continue
        suffix = path.suffix.lower()
        content_type = {
            ".cs": "Unity C# source",
            ".png": "Raster texture",
            ".shader": "Unity shader source",
            ".txt": "Campaign, dialogue, or game-data text",
            ".unity": "Unity scene",
            ".xml": "Unity linker configuration",
        }.get(suffix, "Project asset")
        source_evidence = "Repository copy inventoried; original author/source not evidenced in repository"
        rights_status = "Unverified; no license or attribution evidence recorded, owner review required"
        if relative.startswith("Assets/Resources/Music/"):
            source_evidence = music_source + "; manifest and LICENSE.txt declare original offline generation under CC0-1.0, without third-party samples"
            rights_status = "CC0-1.0 declared in repository; owner confirmation of authorship and redistribution scope remains required"
            if suffix == ".wav":
                content_type = "Original generated soundtrack audio"
            elif path.name in {"manifest.json", "LICENSE.txt"}:
                content_type = "Soundtrack provenance or license declaration"
        elif relative.startswith("Assets/Resources/Weapons/"):
            if suffix == ".fbx":
                source_evidence = blender_source + "; PROVENANCE.txt declares original fictional non-functional Blender geometry"
                rights_status = "Original project-generated Blender export; no third-party model; owner confirmation of authorship and redistribution scope remains required"
                content_type = "Original Blender-exported fictional weapon exterior mesh"
            elif suffix in {".png", ".jpg", ".jpeg"} or path.name in {"PROVENANCE.txt", "manifest.json"}:
                source_evidence = weapon_source + "; PROVENANCE.txt and manifest.json declare original deterministic generation without third-party source assets"
                rights_status = "Original procedural generation; no third-party assets; owner confirmation of authorship and redistribution scope remains required"
                if suffix in {".png", ".jpg", ".jpeg"}:
                    content_type = "Original generated PBR texture or particle sprite"
                else:
                    content_type = "Weapon asset provenance or hash manifest"
            else:
                source_evidence = "Original project-authored Unity shader/source; no third-party asset incorporated"
                rights_status = "Original project source; owner confirmation of authorship and redistribution scope remains required"
        rows.append({
            "path": relative,
            "evidence_sha256": sha256(path),
            "evidence_type": "file-bytes-sha256",
            "content_type": content_type,
            "source_evidence": source_evidence,
            "rights_attribution_status": rights_status,
        })

    # Committed generated ground maps are outside Assets to avoid packaging duplicate PNGs.
    # The checked editor importer produces two ignored arrays from these exact hashed files.
    from verify_ground_assets import verify as verify_ground_assets
    ground_manifest=verify_ground_assets(ROOT)
    ground_source="Tools/bake_ground_materials.py SHA-256 "+ground_manifest["sourceSha256"]
    for relative in ["Tools/bake_ground_materials.py","GroundMaterials/Runtime/manifest.json"]+[
        "GroundMaterials/Runtime/"+entry["name"] for entry in ground_manifest["files"]]:
        rows.append({
            "path": relative,
            "evidence_sha256": sha256(ROOT/relative),
            "evidence_type": "file-bytes-sha256",
            "content_type": "Original procedural ground texture" if relative.endswith(".png") else "Ground generation/provenance",
            "source_evidence": ground_source+"; deterministic procedural pigments, relief and geometry-derived normals, no third-party images",
            "rights_attribution_status": "Original procedural generation documented; owner confirmation of authorship and redistribution scope remains required",
        })

    package_manifest = ROOT / "Packages/manifest.json"
    rows.append({
        "path": "Packages/manifest.json (declared runtime dependencies)",
        "evidence_sha256": sha256(package_manifest),
        "evidence_type": "file-bytes-sha256",
        "content_type": "Unity Package Manager dependency declaration",
        "source_evidence": "Manifest declares com.unity.inputsystem 1.7.0 and Unity built-in modules",
        "rights_attribution_status": "Package notices and redistribution terms must be verified before release",
    })
    package_lock = ROOT / "Packages/packages-lock.json"
    rows.append({
        "path": "Packages/packages-lock.json (resolved packages)",
        "evidence_sha256": sha256(package_lock),
        "evidence_type": "file-bytes-sha256",
        "content_type": "Unity Package Manager lockfile",
        "source_evidence": "com.unity.inputsystem 1.7.0 from packages.unity.com; com.unity.ugui 2.0.0 and Unity modules marked builtin",
        "rights_attribution_status": "Input System 1.7.0 official license identified as Unity Companion License; confirm Engine License/notice obligations before redistribution",
    })
    unity_version = ROOT / "ProjectSettings/ProjectVersion.txt"
    rows.append({
        "path": "ProjectSettings/ProjectVersion.txt (Unity Editor and Android build toolchain)",
        "evidence_sha256": sha256(unity_version),
        "evidence_type": "file-bytes-sha256",
        "content_type": "Unity toolchain version declaration",
        "source_evidence": unity_version.read_text(encoding="utf-8").splitlines()[0],
        "rights_attribution_status": "Unity Editor/build modules are external proprietary tooling; license and redistribution terms remain applicable",
    })
    build_workflow = ROOT / ".github/workflows/build.yml"
    rows.append({
        "path": ".github/workflows/build.yml (pinned build actions)",
        "evidence_sha256": sha256(build_workflow),
        "evidence_type": "file-bytes-sha256",
        "content_type": "Build-only third-party action references",
        "source_evidence": "actions/checkout and game-ci/unity-builder are pinned by full commit SHA",
        "rights_attribution_status": "Build-only; not bundled into the game. Review action license/terms before changing or redistributing action code",
    })
    voice_source = (
        f"Tools/generate_voices.py SHA-256 {sha256(voice_generator)}; source catalog in Dialogue/, "
        f"Settlements/, Campaign/ and CampaignDirector.cs; generated pack engine={engine_description}"
    )
    for metadata_name, description in (
        ("engine.txt", "Speech engine/version metadata"),
        ("manifest.txt", "Generated speech file key manifest"),
        ("envelopes.txt", "Decoded voice animation-envelope data"),
    ):
        metadata_path = voice_output / metadata_name
        present = metadata_path.is_file()
        rows.append({
            "path": f"Assets/Resources/Voice/{metadata_name}",
            "evidence_sha256": sha256(metadata_path) if present else "not generated in source checkout",
            "evidence_type": "file-bytes-sha256" if present else "generated-file-not-in-checkout",
            "content_type": description,
            "source_evidence": voice_source,
            "rights_attribution_status": "Generated build metadata; source/voice output rights remain unverified",
        })

    expected_voice_paths = set()
    for speaker, text in voice_entries:
        key = voice_key(speaker, text)
        relative = f"Assets/Resources/Voice/{key}.ogg"
        output_path = voice_output / f"{key}.ogg"
        expected_voice_paths.add(output_path)
        audio_exists = output_path.is_file()
        rows.append({
            "path": relative,
            "evidence_sha256": sha256(output_path) if audio_exists else key,
            "evidence_type": "audio-file-bytes-sha256" if audio_exists else "speaker-plus-text identity-key SHA-256; audio absent",
            "content_type": "Generated German speech audio",
            "source_evidence": voice_source,
            "rights_attribution_status": "Speaker/text provenance and generated-audio redistribution rights are unverified; release blocker",
        })
    if voice_output.is_dir():
        for output_path in sorted(voice_output.glob("*.ogg")):
            if output_path not in expected_voice_paths:
                rows.append({
                    "path": output_path.relative_to(ROOT).as_posix(),
                    "evidence_sha256": sha256(output_path),
                    "evidence_type": "audio-file-bytes-sha256",
                    "content_type": "Uncatalogued generated speech audio",
                    "source_evidence": "File exists in generated output but is not present in the current dialogue voice catalog",
                    "rights_attribution_status": "Unexpected voice file; do not redistribute until source and rights are verified",
                })
    # Include the editable art masters and their review evidence as well as
    # runtime assets. These are project-generated review artifacts, not external
    # reference material; owner approval is still tracked separately.
    for base in (ROOT / "art" / "weapon-photorealism", ROOT / "docs" / "weapon-photorealism"):
        if not base.is_dir():
            continue
        for path in sorted(base.rglob("*")):
            if not path.is_file() or path.name.endswith(".blend1"):
                continue
            relative = path.relative_to(ROOT).as_posix()
            suffix = path.suffix.lower()
            if relative.startswith("docs/weapon-photorealism/baseline/"):
                source_evidence = "Original Vibe preview preserved unchanged as the V2 comparison baseline"
            elif suffix == ".blend":
                source_evidence = blender_source + "; editable original fictional exterior master"
            elif suffix in {".png", ".jpg", ".jpeg"}:
                source_evidence = "Original project-generated Blender/Unity review image; no external reference imagery"
            else:
                source_evidence = blender_source + "; project-authored pipeline documentation or manifest"
            rows.append({
                "path": relative,
                "evidence_sha256": sha256(path),
                "evidence_type": "file-bytes-sha256",
                "content_type": "Editable Blender master" if suffix == ".blend" else "Weapon V2 review evidence or documentation",
                "source_evidence": source_evidence,
                "rights_attribution_status": "Original project-generated review artifact; owner confirmation of authorship and redistribution scope remains required",
            })
    return rows


def render(rows):
    stream = io.StringIO(newline="")
    writer = csv.DictWriter(stream, fieldnames=FIELDS, lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)
    return stream.getvalue()


def verify_inventory_rows(current_rows, existing_rows):
    existing = {row["path"]: row for row in existing_rows}
    current = {row["path"]: row for row in current_rows}
    if len(existing) != len(existing_rows) or len(current) != len(current_rows) or existing.keys() != current.keys():
        raise ValueError("Asset inventory paths are missing, duplicated, or stale")
    unverified_generated_hashes = 0
    for path, row in current.items():
        recorded = existing[path]
        if row["evidence_type"] in {"speaker-plus-text identity-key SHA-256; audio absent", "generated-file-not-in-checkout"} and \
                recorded["evidence_type"] in {"audio-file-bytes-sha256", "file-bytes-sha256"}:
            for field in FIELDS:
                if field in {"evidence_sha256", "evidence_type"}:
                    continue
                if recorded[field] != row[field]:
                    raise ValueError(f"Asset inventory metadata is stale for {path}")
            if row["evidence_type"].startswith("speaker-plus-text") and Path(path).stem != row["evidence_sha256"]:
                raise ValueError(f"Generated audio key does not match path: {path}")
            unverified_generated_hashes += 1
        elif recorded != row:
            raise ValueError(f"Asset inventory is stale for {path}")
    return unverified_generated_hashes


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="Rewrite the inventory CSV from current project bytes")
    args = parser.parse_args()
    rows = asset_rows()
    expected = render(rows)
    if args.write:
        OUTPUT.parent.mkdir(parents=True, exist_ok=True)
        OUTPUT.write_text(expected, encoding="utf-8", newline="")
        print(f"Asset inventory written: {OUTPUT.relative_to(ROOT)}")
        return
    if not OUTPUT.is_file():
        raise SystemExit("Asset inventory is stale; run Tools/update_asset_rights_inventory.py --write")
    with OUTPUT.open(encoding="utf-8", newline="") as inventory_file:
        existing_rows = list(csv.DictReader(inventory_file))
    expected_rows = list(csv.DictReader(io.StringIO(expected)))
    try:
        unverified_generated_hashes = verify_inventory_rows(expected_rows, existing_rows)
    except ValueError as exception:
        old_by_path = {row["path"]: row for row in existing_rows}
        current_by_path = {row["path"]: row for row in expected_rows}
        for path in sorted(current_by_path.keys() - old_by_path.keys()):
            print(f"INVENTORY_MISSING {path} SHA256={current_by_path[path]['evidence_sha256']}")
        for path in sorted(old_by_path.keys() - current_by_path.keys()):
            print(f"INVENTORY_OBSOLETE {path}")
        for path in sorted(old_by_path.keys() & current_by_path.keys()):
            row, old = current_by_path[path], old_by_path[path]
            if row["evidence_type"] in {"speaker-plus-text identity-key SHA-256; audio absent",
                                       "generated-file-not-in-checkout"} and old["evidence_type"] in {
                                       "audio-file-bytes-sha256", "file-bytes-sha256"}:
                if all(row[field] == old[field] for field in FIELDS if field not in {"evidence_sha256", "evidence_type"}):
                    continue
            if row != old:
                print(f"INVENTORY_STALE {path} SHA256={row['evidence_sha256']}")
        raise SystemExit(f"{exception}; run Tools/update_asset_rights_inventory.py --write")
    print(f"Asset inventory current: {len(rows)} rows; {unverified_generated_hashes} ignored generated-file hashes not present to recheck")


if __name__ == "__main__":
    main()