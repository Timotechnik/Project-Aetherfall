#!/usr/bin/env python3
"""Deterministic procedural Lyra base generator (P1 starting point).

Reads art/character-photorealism/lyra/lyra-profile.json and builds a
metric, seed-fixed base humanoid: connected body mesh, head, simple hands/
feet, and a humanoid skeleton with skinning.  Exports an editable .blend
master and a Unity FBX.

THIS IS A BLOCKOUT AUTHORING BASE, NOT A PHOTOREALISTIC FINAL ASSET.
Final anatomy, retopology, 4K PBR, hair groom, facial blendshapes,
animation clips and owner visual approval remain open gates (see
docs/character-photorealism/v4-style status document for Lyra).

Run:  blender --background --python Tools/build_lyra_blender.py -- --profile art/character-photorealism/lyra/lyra-profile.json
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "art" / "character-photorealism" / "lyra"
MODEL_DIR = ROOT / "Assets" / "Resources" / "Characters" / "Lyra"

# Unity (x, y, z) -> Blender (x, -z, y); FBX exporter converts back.
M = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))
M4 = M.to_4x4()
MI4 = M.inverted()


def bp(p):
    """Unity position -> Blender position (with FBX X pre-compensation)."""
    return Vector((-p[0], -p[2], p[1]))


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name, rgba, roughness=0.6, metallic=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgba[:3], 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


def add_uv_sphere(name, location, scale, mat, segments=32, rings=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=1.0, location=bp(location))
    obj = bpy.context.object
    obj.name = name
    obj.scale = (scale[0], scale[2], scale[1])  # bd(): size (x,y,z)->(x,z,y)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    return obj


def add_cylinder_between(name, p0, p1, radius, mat, vertices=24):
    """Cylinder between two Unity-space points."""
    a, b = Vector(bp(p0)), Vector(bp(p1))
    mid = (a + b) * 0.5
    direction = b - a
    length = direction.length
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=length, location=mid)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = direction.to_track_quat("Z", "Y")
    obj.data.materials.append(mat)
    return obj


def add_cube(name, location, scale, mat):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=bp(location))
    obj = bpy.context.object
    obj.name = name
    obj.scale = (scale[0], scale[2], scale[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    return obj


def build_body(profile):
    """Build a connected-ish base body from primitives, then join into one mesh."""
    app = profile["appearance"]
    stature = app["stature"]
    build = app["build"]
    skin = make_material("Lyra_Skin", app["skin_rgb"], roughness=0.55)
    clothing = make_material("Lyra_Clothing", app["clothing_rgb"], roughness=0.8)
    hair = make_material("Lyra_Hair", app["hair_rgb"], roughness=0.4)
    iris = make_material("Lyra_Iris", app["iris_rgb"], roughness=0.2)
    boots = make_material("Lyra_Boots", (0.13, 0.15, 0.16), roughness=0.7)

    parts = []
    # Torso (jacket) — scaled to stature/build like the existing StoryActor.
    parts.append(add_uv_sphere("Jacket", (0, 0.39 * stature, 0),
                               (0.35 * build, 0.36 * stature, 0.275 * build), clothing))
    # Hips / legs
    for side in (-1, 1):
        parts.append(add_cylinder_between(f"Leg_{side}", (side * 0.19 * build, -0.12 * stature, 0),
                                          (side * 0.19 * build, -0.62 * stature, 0), 0.11 * build, clothing))
        parts.append(add_uv_sphere(f"Boot_{side}", (side * 0.19 * build, -0.70 * stature, -0.02),
                                   (0.095 * build, 0.18 * stature, 0.105 * build), boots))
    # Arms
    for side in (-1, 1):
        parts.append(add_cylinder_between(f"Arm_{side}", (side * 0.35 * build, 0.83 * stature, 0),
                                          (side * 0.42 * build, 0.31 * stature, 0), 0.095 * build, clothing))
        parts.append(add_uv_sphere(f"Hand_{side}", (side * 0.42 * build, 0.29 * stature, 0),
                                   (0.07 * build, 0.09 * stature, 0.065 * build), skin))
    # Neck + head
    parts.append(add_cylinder_between("Neck", (0, 0.99 * stature, 0), (0, 1.10 * stature, 0), 0.085 * build, skin))
    parts.append(add_uv_sphere("Head", (0, 1.20 * stature, 0),
                               (0.18 * stature, 0.21 * stature, 0.175 * stature), skin, segments=48, rings=32))
    # Simple facial landmarks (blockout only)
    eye_y = 1.25 * stature
    eye_z = -0.163 * stature
    for side in (-1, 1):
        parts.append(add_uv_sphere(f"Eye_{side}", (side * 0.073 * stature, eye_y, eye_z),
                                   (0.022, 0.016, 0.022), make_material(f"Lyra_Sclera_{side}", (0.78, 0.76, 0.70), 0.3)))
        parts.append(add_uv_sphere(f"Iris_{side}", (side * 0.073 * stature, eye_y, eye_z - 0.012),
                                   (0.010, 0.006, 0.010), iris))
    parts.append(add_uv_sphere("Nose", (0, 1.205 * stature, -0.176 * stature),
                               (0.025, 0.022, 0.015), skin))
    parts.append(add_uv_sphere("Mouth", (0, 1.13 * stature, -0.169 * stature),
                               (0.048, 0.007, 0.010), make_material("Lyra_Mouth", (0.19, 0.065, 0.052), 0.5)))
    # Hair cap (style 1 = side parting blockout)
    parts.append(add_uv_sphere("Hair", (0, 1.34 * stature, 0.025 * stature),
                               (0.185 * stature, 0.095 * stature, 0.175 * stature), hair))

    # Join all body parts into a single mesh object "LyraBody".
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    body = bpy.context.object
    body.name = "LyraBody"
    return body


def build_rig(stature):
    """Humanoid skeleton: Root->Hips->Spine->Chest->Neck->Head + arms/legs."""
    arm_data = bpy.data.armatures.new("LyraRig")
    rig = bpy.data.objects.new("LyraRig", arm_data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def bone(name, head, tail, parent=None):
        b = eb.new(name)
        b.head = bp(head)
        b.tail = bp(tail)
        if parent:
            b.parent = eb[parent]
        return b

    s = stature
    bone("Root", (0, 0, 0), (0, 0.1 * s, 0))
    bone("Hips", (0, 0.45 * s, 0), (0, 0.60 * s, 0), "Root")
    bone("Spine", (0, 0.60 * s, 0), (0, 0.80 * s, 0), "Hips")
    bone("Chest", (0, 0.80 * s, 0), (0, 0.99 * s, 0), "Spine")
    bone("Neck", (0, 0.99 * s, 0), (0, 1.10 * s, 0), "Chest")
    bone("Head", (0, 1.10 * s, 0), (0, 1.41 * s, 0), "Neck")
    for side, sfx in ((-1, "Left"), (1, "Right")):
        bone(f"UpperArm.{sfx}", (side * 0.35 * 0.92 * s, 0.83 * s, 0), (side * 0.42 * 0.92 * s, 0.55 * s, 0), "Chest")
        bone(f"LowerArm.{sfx}", (side * 0.42 * 0.92 * s, 0.55 * s, 0), (side * 0.42 * 0.92 * s, 0.29 * s, 0), f"UpperArm.{sfx}")
        bone(f"Hand.{sfx}", (side * 0.42 * 0.92 * s, 0.29 * s, 0), (side * 0.42 * 0.92 * s, 0.20 * s, 0), f"LowerArm.{sfx}")
        bone(f"Thigh.{sfx}", (side * 0.19 * 0.92 * s, 0.45 * s, 0), (side * 0.19 * 0.92 * s, 0.10 * s, 0), "Hips")
        bone(f"Calf.{sfx}", (side * 0.19 * 0.92 * s, 0.10 * s, 0), (side * 0.19 * 0.92 * s, -0.55 * s, 0), f"Thigh.{sfx}")
        bone(f"Foot.{sfx}", (side * 0.19 * 0.92 * s, -0.55 * s, 0), (side * 0.19 * 0.92 * s, -0.70 * s, -0.15 * s), f"Calf.{sfx}")
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def skin_body(body, rig):
    """Simple envelope-based skinning as an authoring starting point."""
    mod = body.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    body.parent = rig
    # Automatic weights from bone envelopes (blockout; production needs painted weights).
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--profile", type=Path, default=ART / "lyra-profile.json")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    profile = json.loads(args.profile.read_text(encoding="utf-8"))
    stature = profile["appearance"]["stature"]

    reset_scene()
    body = build_body(profile)
    rig = build_rig(stature)
    skin_body(body, rig)

    ART.mkdir(parents=True, exist_ok=True)
    MODEL_DIR.mkdir(parents=True, exist_ok=True)
    blend_path = ART / "Lyra_blockout.blend"
    fbx_path = MODEL_DIR / "Lyra.fbx"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    # Export FBX (selected: rig + body).
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(fbx_path), use_selection=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y")
    print("LYRA_BLOCKOUT_DONE", blend_path, fbx_path, flush=True)


if __name__ == "__main__":
    main()
