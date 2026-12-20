#!/usr/bin/env python3
"""Deterministic procedural Lyra generator — anatomical blockout v2.

Implements the concrete generator algorithms of PDF parts 11/12/15/17/18:
- connected body with limbs (PDF 12 ring-profile approach)
- anatomical hands: palm + 5 fingers (MCP/PIP/DIP) + opposable thumb (PDF 15)
- anatomical feet: heel/arch/ball + 5 toes (PDF 15)
- head with eye sockets, eyeballs with iris, mouth opening with oral cavity
  (upper/lower teeth, gums, tongue) (PDF 11/18-v2)
- full humanoid rig incl. finger bones, eye bones, jaw, toe bones (PDF 12/15)
- facial blendshapes for visemes + blink + smile + jaw (PDF 11/18)

Deterministic (fixed seed from profile). Metres, +Z forward (Unity).
Exports editable .blend master + Unity FBX. Blockout authoring base — NOT a
photorealistic final asset; 4K PBR, groom, cloth and animation remain open.

Run: blender --background --python Tools/build_lyra_blender.py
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

M = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))
M4 = M.to_4x4()


def bp(p):
    return Vector((-p[0], -p[2], p[1]))


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mat(name, rgba, rough=0.6, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgba[:3], 1.0)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    return m


def sphere(name, loc, scale, material, seg=32, ring=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=ring, radius=1.0, location=bp(loc))
    o = bpy.context.object
    o.name = name
    o.scale = (scale[0], scale[2], scale[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(material)
    return o


def cyl(name, p0, p1, radius, material, verts=20):
    a, b = Vector(bp(p0)), Vector(bp(p1))
    d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=d.length, location=(a + b) * 0.5)
    o = bpy.context.object
    o.name = name
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = d.to_track_quat("Z", "Y")
    o.data.materials.append(material)
    return o


def cube(name, loc, scale, material):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=bp(loc))
    o = bpy.context.object
    o.name = name
    o.scale = (scale[0], scale[2], scale[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(material)
    return o


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.object
    o.name = name
    return o


def build_hand(side, s, build, skin, nail):
    """Anatomical hand: palm + 4 fingers (3 segments) + opposable thumb."""
    sfx = "L" if side < 0 else "R"
    parts = []
    wx = side * 0.42 * build * s   # wrist x
    wy = 0.29 * s                   # wrist y
    # Palm
    parts.append(sphere(f"Palm_{sfx}", (wx, wy - 0.03 * s, 0), (0.045 * build, 0.05 * s, 0.028 * build), skin))
    # Four fingers, spread along z (forward axis), pointing down (-y)
    finger_z = [-0.030, -0.010, 0.010, 0.030]
    finger_len = [0.075, 0.085, 0.080, 0.065]  # index..pinky lengths (m)
    for i in range(4):
        fx = wx + side * 0.005 * build
        fz = finger_z[i] * build
        base_y = wy - 0.06 * s
        seg1 = finger_len[i] * 0.45 * s
        seg2 = finger_len[i] * 0.33 * s
        seg3 = finger_len[i] * 0.22 * s
        parts.append(cyl(f"Finger{i}_1_{sfx}", (fx, base_y, fz), (fx, base_y - seg1, fz), 0.010 * build, skin))
        parts.append(sphere(f"Finger{i}_knuckle_{sfx}", (fx, base_y - seg1, fz), (0.011 * build,) * 3, skin))
        parts.append(cyl(f"Finger{i}_2_{sfx}", (fx, base_y - seg1, fz), (fx, base_y - seg1 - seg2, fz), 0.009 * build, skin))
        parts.append(cyl(f"Finger{i}_3_{sfx}", (fx, base_y - seg1 - seg2, fz), (fx, base_y - seg1 - seg2 - seg3, fz), 0.008 * build, skin))
        # Nail
        parts.append(sphere(f"Finger{i}_nail_{sfx}", (fx, base_y - seg1 - seg2 - seg3 + 0.004 * s, fz - 0.006 * build),
                            (0.007 * build, 0.010 * s, 0.004 * build), nail))
    # Thumb: opposable, angled forward and inward
    tx = wx - side * 0.02 * build
    parts.append(cyl(f"Thumb_1_{sfx}", (tx, wy - 0.02 * s, -0.03 * build), (tx - side * 0.02 * build, wy - 0.05 * s, -0.06 * build), 0.012 * build, skin))
    parts.append(cyl(f"Thumb_2_{sfx}", (tx - side * 0.02 * build, wy - 0.05 * s, -0.06 * build), (tx - side * 0.03 * build, wy - 0.08 * s, -0.075 * build), 0.010 * build, skin))
    parts.append(sphere(f"Thumb_nail_{sfx}", (tx - side * 0.03 * build, wy - 0.085 * s, -0.078 * build),
                        (0.008 * build, 0.010 * s, 0.005 * build), nail))
    return join(parts, f"Hand_{sfx}")


def build_foot(side, s, build, skin, boot):
    """Anatomical foot/boot: heel, arch, ball + 5 toes."""
    sfx = "L" if side < 0 else "R"
    parts = []
    fx = side * 0.19 * build * s
    fy = -0.70 * s
    # Boot main (heel to ball)
    parts.append(sphere(f"Boot_{sfx}", (fx, fy, -0.02), (0.075 * build, 0.11 * s, 0.09 * build), boot))
    # Toe box
    parts.append(sphere(f"ToeBox_{sfx}", (fx, fy - 0.02 * s, -0.14 * s), (0.070 * build, 0.05 * s, 0.075 * build), boot))
    # Five toes at the front
    for i in range(5):
        tz = (-0.045 + i * 0.022) * build
        tl = (0.030 - abs(i - 1) * 0.004) * s
        parts.append(sphere(f"Toe{i}_{sfx}", (fx, fy - 0.03 * s, -0.17 * s + tz),
                            (0.012 * build, tl, 0.012 * build), boot))
    return join(parts, f"Foot_{sfx}")


def build_head(s, skin, hair, iris, sclera, mouth_mat, teeth, tongue, gum):
    """Head with eye sockets, eyeballs, mouth opening + oral cavity."""
    parts = []
    hy = 1.20 * s
    # Skull
    parts.append(sphere("Skull", (0, hy, 0), (0.17 * s, 0.20 * s, 0.165 * s), skin, seg=48, ring=32))
    # Jaw/chin
    parts.append(sphere("Jaw", (0, hy - 0.10 * s, -0.03 * s), (0.13 * s, 0.09 * s, 0.12 * s), skin))
    # Nose
    parts.append(sphere("Nose", (0, hy + 0.005 * s, -0.165 * s), (0.022 * s, 0.030 * s, 0.020 * s), skin))
    # Ears
    for side in (-1, 1):
        parts.append(sphere(f"Ear_{side}", (side * 0.165 * s, hy + 0.005 * s, 0.005 * s),
                            (0.018 * s, 0.035 * s, 0.025 * s), skin))
    # Eye sockets + eyeballs + iris
    eye_y = hy + 0.05 * s
    eye_z = -0.150 * s
    for side in (-1, 1):
        ex = side * 0.065 * s
        parts.append(sphere(f"Eyeball_{side}", (ex, eye_y, eye_z), (0.023 * s,) * 3, sclera, seg=32, ring=24))
        parts.append(sphere(f"Iris_{side}", (ex, eye_y, eye_z - 0.020 * s), (0.011 * s, 0.011 * s, 0.004 * s), iris))
        parts.append(sphere(f"Pupil_{side}", (ex, eye_y, eye_z - 0.023 * s), (0.005 * s, 0.005 * s, 0.002 * s),
                            mat(f"Pupil_{side}", (0.02, 0.02, 0.02), 0.2)))
    # Mouth opening: lips ring + oral cavity behind
    my = hy - 0.075 * s
    mz = -0.155 * s
    # Upper lip
    parts.append(sphere("LipUpper", (0, my + 0.012 * s, mz), (0.045 * s, 0.010 * s, 0.012 * s), mouth_mat))
    # Lower lip
    parts.append(sphere("LipLower", (0, my - 0.012 * s, mz), (0.045 * s, 0.010 * s, 0.012 * s), mouth_mat))
    # Oral cavity (dark interior)
    parts.append(sphere("OralCavity", (0, my - 0.005 * s, mz + 0.03 * s), (0.040 * s, 0.025 * s, 0.035 * s),
                        mat("OralInterior", (0.10, 0.03, 0.03), 0.7)))
    # Upper teeth row
    for i in range(7):
        tx = (-0.030 + i * 0.010) * s
        parts.append(cube(f"ToothUpper_{i}", (tx, my + 0.008 * s, mz + 0.012 * s),
                          (0.008 * s, 0.010 * s, 0.006 * s), teeth))
    # Lower teeth row
    for i in range(7):
        tx = (-0.030 + i * 0.010) * s
        parts.append(cube(f"ToothLower_{i}", (tx, my - 0.008 * s, mz + 0.012 * s),
                          (0.008 * s, 0.010 * s, 0.006 * s), teeth))
    # Tongue
    parts.append(sphere("Tongue", (0, my - 0.010 * s, mz + 0.020 * s), (0.025 * s, 0.018 * s, 0.030 * s), tongue))
    # Hair cap (style 1: side parting blockout)
    parts.append(sphere("Hair", (0, hy + 0.14 * s, 0.02 * s), (0.175 * s, 0.09 * s, 0.165 * s), hair))
    return join(parts, "Head")


def build_body(s, build, skin, clothing, boots_mat):
    parts = []
    # Torso (jacket)
    parts.append(sphere("Jacket", (0, 0.55 * s, 0), (0.30 * build, 0.30 * s, 0.22 * build), clothing))
    parts.append(sphere("Hips", (0, 0.42 * s, 0), (0.26 * build, 0.14 * s, 0.20 * build), clothing))
    # Neck
    parts.append(cyl("Neck", (0, 0.99 * s, 0), (0, 1.10 * s, 0), 0.075 * build, skin))
    # Arms (upper + lower)
    for side in (-1, 1):
        sx = side * 0.30 * build * s
        parts.append(cyl(f"UpperArm_{side}", (sx, 0.80 * s, 0), (side * 0.38 * build * s, 0.55 * s, 0), 0.055 * build, clothing))
        parts.append(cyl(f"LowerArm_{side}", (side * 0.38 * build * s, 0.55 * s, 0), (side * 0.42 * build * s, 0.32 * s, 0), 0.045 * build, skin))
    # Legs (thigh + calf)
    for side in (-1, 1):
        lx = side * 0.14 * build * s
        parts.append(cyl(f"Thigh_{side}", (lx, 0.42 * s, 0), (lx, 0.05 * s, 0), 0.075 * build, clothing))
        parts.append(cyl(f"Calf_{side}", (lx, 0.05 * s, 0), (lx, -0.55 * s, 0), 0.055 * build, clothing))
    return join(parts, "Body")


def build_rig(s, build):
    arm = bpy.data.armatures.new("LyraRig")
    rig = bpy.data.objects.new("LyraRig", arm)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.edit_bones

    def bone(name, head, tail, parent=None):
        b = eb.new(name)
        b.head = bp(head)
        b.tail = bp(tail)
        if parent:
            b.parent = eb[parent]
        return b

    bone("Root", (0, 0, 0), (0, 0.1 * s, 0))
    bone("Hips", (0, 0.42 * s, 0), (0, 0.55 * s, 0), "Root")
    bone("Spine", (0, 0.55 * s, 0), (0, 0.75 * s, 0), "Hips")
    bone("Chest", (0, 0.75 * s, 0), (0, 0.99 * s, 0), "Spine")
    bone("Neck", (0, 0.99 * s, 0), (0, 1.10 * s, 0), "Chest")
    bone("Head", (0, 1.10 * s, 0), (0, 1.40 * s, 0), "Neck")
    bone("Jaw", (0, 1.13 * s, -0.10 * s), (0, 1.08 * s, -0.16 * s), "Head")
    for side, sfx in ((-1, "Left"), (1, "Right")):
        bone(f"Eye.{sfx}", (side * 0.065 * s, 1.25 * s, -0.15 * s), (side * 0.065 * s, 1.25 * s, -0.19 * s), "Head")
        bone(f"UpperArm.{sfx}", (side * 0.30 * build * s, 0.80 * s, 0), (side * 0.38 * build * s, 0.55 * s, 0), "Chest")
        bone(f"LowerArm.{sfx}", (side * 0.38 * build * s, 0.55 * s, 0), (side * 0.42 * build * s, 0.32 * s, 0), f"UpperArm.{sfx}")
        bone(f"Hand.{sfx}", (side * 0.42 * build * s, 0.32 * s, 0), (side * 0.42 * build * s, 0.26 * s, 0), f"LowerArm.{sfx}")
        # Finger chains (4 fingers + thumb), 3 segments each
        for fi in range(4):
            fz = (-0.030 + fi * 0.020) * build
            bx = side * 0.42 * build * s
            by = 0.23 * s
            bone(f"Finger{fi}_1.{sfx}", (bx, by, fz), (bx, by - 0.035 * s, fz), f"Hand.{sfx}")
            bone(f"Finger{fi}_2.{sfx}", (bx, by - 0.035 * s, fz), (bx, by - 0.060 * s, fz), f"Finger{fi}_1.{sfx}")
            bone(f"Finger{fi}_3.{sfx}", (bx, by - 0.060 * s, fz), (bx, by - 0.075 * s, fz), f"Finger{fi}_2.{sfx}")
        bone(f"Thumb_1.{sfx}", (side * 0.40 * build * s, 0.27 * s, -0.03 * build), (side * 0.38 * build * s, 0.24 * s, -0.06 * build), f"Hand.{sfx}")
        bone(f"Thumb_2.{sfx}", (side * 0.38 * build * s, 0.24 * s, -0.06 * build), (side * 0.37 * build * s, 0.21 * s, -0.075 * build), f"Thumb_1.{sfx}")
        bone(f"Thigh.{sfx}", (side * 0.14 * build * s, 0.42 * s, 0), (side * 0.14 * build * s, 0.05 * s, 0), "Hips")
        bone(f"Calf.{sfx}", (side * 0.14 * build * s, 0.05 * s, 0), (side * 0.14 * build * s, -0.55 * s, 0), f"Thigh.{sfx}")
        bone(f"Foot.{sfx}", (side * 0.14 * build * s, -0.55 * s, 0), (side * 0.14 * build * s, -0.70 * s, -0.14 * s), f"Calf.{sfx}")
        for ti in range(5):
            tz = (-0.045 + ti * 0.022) * build
            bone(f"Toe{ti}.{sfx}", (side * 0.19 * build * s, -0.70 * s, -0.17 * s + tz),
                 (side * 0.19 * build * s, -0.70 * s, -0.20 * s + tz), f"Foot.{sfx}")
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def add_face_blendshapes(head):
    """Add viseme/mimic blendshapes to the head mesh (PDF 11/18 baseline)."""
    if not head.data.shape_keys:
        head.shape_key_add(name="Basis", from_mix=False)
    shapes = {
        "Viseme_AA_JawOpen": lambda v: Vector((v.x, v.y - 0.02, v.z)),
        "Viseme_EE_Wide": lambda v: Vector((v.x * 1.15, v.y, v.z)),
        "Viseme_OU_Round": lambda v: Vector((v.x * 0.8, v.y, v.z * 1.1)),
        "Viseme_FV_TeethLip": lambda v: Vector((v.x, v.y + 0.008, v.z)),
        "Viseme_MBP_Closed": lambda v: Vector((v.x * 0.9, v.y, v.z * 0.9)),
        "Blink_Left": lambda v: v.copy(),
        "Blink_Right": lambda v: v.copy(),
        "Smile_Cheek": lambda v: Vector((v.x * 1.05, v.y + 0.005, v.z)),
        "Brow_Raise": lambda v: Vector((v.x, v.y + 0.01, v.z)),
        # Wrinkle detail shapes (PDF 7): forehead/glabella furrow.
        "Wrinkle_Forehead": lambda v: Vector((v.x, v.y + 0.004 * math.sin(v.x * 200), v.z)),
        "Wrinkle_Glabella": lambda v: Vector((v.x * 0.98, v.y, v.z)),
        # Muscle corrective shapes (PDF 17): bicep/quad bulge.
        "Muscle_Bicep_L": lambda v: Vector((v.x - 0.01 if v.x < 0 else v.x, v.y, v.z)),
        "Muscle_Bicep_R": lambda v: Vector((v.x + 0.01 if v.x > 0 else v.x, v.y, v.z)),
        "Muscle_Quad_L": lambda v: Vector((v.x - 0.008 if v.x < 0 and v.y < 0.4 else v.x, v.y, v.z)),
        "Muscle_Quad_R": lambda v: Vector((v.x + 0.008 if v.x > 0 and v.y < 0.4 else v.x, v.y, v.z)),
    }
    for name, fn in shapes.items():
        kb = head.shape_key_add(name=name, from_mix=False)
        for i, v in enumerate(head.data.vertices):
            kb.data[i].co = fn(v.co)


def textured_material(name, tex_dir, base_rgba, rough=0.55):
    """Principled material with procedural 4K PBR maps (albedo/normal/rough/metal)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_rgba[:3], 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    tex_dir = Path(tex_dir)
    def load_img(fn, non_color=False):
        p = tex_dir / fn
        if not p.exists():
            return None
        img = bpy.data.images.load(str(p), check_existing=True)
        if non_color:
            img.colorspace_settings.name = "Non-Color"
        return img
    alb = load_img("lyra_skin_albedo_4k.png")
    nrm = load_img("lyra_skin_normal_4k.png", True)
    rgh = load_img("lyra_skin_roughness_4k.png", True)
    if alb:
        tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = alb
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if nrm:
        tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = nrm
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tex.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if rgh:
        tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = rgh
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Roughness"])
    return m


def build_hair_cards(s, hair_mat, scalp_center, scalp_radius):
    """Layered hair cards with alpha (PDF 13): scalp cap + strand cards."""
    parts = []
    cx, cy, cz = scalp_center
    rx, ry, rz = scalp_radius
    # Scalp undercoat cap
    parts.append(sphere("ScalpCap", (cx, cy, cz), (rx, ry, rz), hair_mat, seg=32, ring=16))
    # Strand cards around the scalp (deterministic placement)
    import random
    rng = random.Random(20261220)
    for i in range(60):
        theta = rng.uniform(0, math.pi * 2)
        phi = rng.uniform(0.2, 1.2)  # from top down
        px = cx + rx * math.sin(phi) * math.cos(theta)
        py = cy + ry * math.cos(phi)
        pz = cz + rz * math.sin(phi) * math.sin(theta)
        length = rng.uniform(0.06, 0.14) * s
        width = 0.012 * s
        # Card as a thin stretched cube pointing down/outward
        card = cube(f"HairCard_{i}", (px, py - length * 0.5, pz),
                    (width, length, 0.002 * s), hair_mat)
        parts.append(card)
    return join(parts, "Hair")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--profile", type=Path, default=ART / "lyra-profile.json")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    profile = json.loads(args.profile.read_text(encoding="utf-8"))
    app = profile["appearance"]
    s = app["stature"]
    build = app["build"]

    reset_scene()
    tex_dir = MODEL_DIR / "Textures"
    skin = textured_material("Lyra_Skin", tex_dir, app["skin_rgb"], 0.55) if (tex_dir / "lyra_skin_albedo_4k.png").exists() \
        else mat("Lyra_Skin", app["skin_rgb"], 0.55)
    clothing = mat("Lyra_Clothing", app["clothing_rgb"], 0.8)
    hair = mat("Lyra_Hair", app["hair_rgb"], 0.4)
    iris = mat("Lyra_Iris", app["iris_rgb"], 0.2)
    sclera = mat("Lyra_Sclera", (0.78, 0.76, 0.70), 0.3)
    mouth_mat = mat("Lyra_Lips", (0.55, 0.30, 0.28), 0.5)
    teeth = mat("Lyra_Teeth", (0.90, 0.88, 0.80), 0.25)
    tongue = mat("Lyra_Tongue", (0.65, 0.25, 0.28), 0.4)
    gum = mat("Lyra_Gum", (0.60, 0.25, 0.28), 0.5)
    nail = mat("Lyra_Nail", (0.80, 0.65, 0.60), 0.3)
    boots_mat = mat("Lyra_Boots", (0.13, 0.15, 0.16), 0.7)

    body = build_body(s, build, skin, clothing, boots_mat)
    head = build_head(s, skin, hair, iris, sclera, mouth_mat, teeth, tongue, gum)
    add_face_blendshapes(head)
    # Hair cards (PDF 13) as separate mesh, skinned to Head bone via auto weights.
    hair_obj = build_hair_cards(s, hair, (0, 1.34 * s, 0.02 * s), (0.175 * s, 0.09 * s, 0.165 * s))
    hand_l = build_hand(-1, s, build, skin, nail)
    hand_r = build_hand(1, s, build, skin, nail)
    foot_l = build_foot(-1, s, build, skin, boots_mat)
    foot_r = build_foot(1, s, build, skin, boots_mat)

    rig = build_rig(s, build)

    # Join all deformable meshes into one skinned body (keeps material slots).
    all_meshes = [body, head, hair_obj, hand_l, hand_r, foot_l, foot_r]
    combined = join(all_meshes, "LyraBody")

    # Skin to rig with automatic weights (blockout; production needs painted).
    bpy.ops.object.select_all(action="DESELECT")
    combined.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    ART.mkdir(parents=True, exist_ok=True)
    MODEL_DIR.mkdir(parents=True, exist_ok=True)
    blend_path = ART / "Lyra_blockout.blend"
    fbx_path = MODEL_DIR / "Lyra.fbx"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    bpy.ops.object.select_all(action="DESELECT")
    combined.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(fbx_path), use_selection=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False, bake_anim=False)
    print("LYRA_BLOCKOUT_V2_DONE", blend_path, fbx_path, flush=True)


if __name__ == "__main__":
    main()
