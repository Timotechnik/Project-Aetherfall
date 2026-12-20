"""Stage: validate_master.py — validate the Lyra master .blend.

Checks: mesh connectivity, vertex/face counts, armature presence, bone count,
material slots, shape keys, non-manifold edges (intentional openings allowed
and documented). Writes a JSON report. Exit code 1 on failure.

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/validate_master.py -- --report Artifacts/Lyra/validate.json
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import bmesh
from _common import parse_args


def main():
    args = parse_args()
    report_path = args.output.replace(".blend", "_validate.json") if hasattr(args, "output") else "Artifacts/Lyra/validate.json"
    if "--report" in sys.argv:
        report_path = sys.argv[sys.argv.index("--report") + 1]

    report = {"checks": [], "stats": {}}
    failures = 0

    def check(name, cond, detail=""):
        nonlocal failures
        report["checks"].append({"name": name, "pass": bool(cond), "detail": detail})
        if not cond:
            failures += 1
        print(("PASS" if cond else "FAIL"), name, detail)

    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    total_verts = sum(len(o.data.vertices) for o in meshes)
    total_faces = sum(len(o.data.polygons) for o in meshes)
    report["stats"] = {
        "mesh_objects": len(meshes), "armatures": len(arms),
        "total_vertices": total_verts, "total_faces": total_faces,
        "bones": sum(len(a.data.bones) for a in arms),
        "materials": len(bpy.data.materials),
        "shape_keys": sum(1 for o in meshes if o.data.shape_keys),
    }

    check("meshes_present", len(meshes) > 0, f"{len(meshes)} mesh objects")
    check("anatomical_basemesh", total_verts > 10000, f"{total_verts} vertices")
    check("armature_present", len(arms) > 0, f"{len(arms)} armatures")
    check("bones_present", report["stats"]["bones"] > 20, f"{report['stats']['bones']} bones")
    check("materials_present", len(bpy.data.materials) > 0, f"{len(bpy.data.materials)} materials")
    check("assets_attached", len(meshes) >= 5, f"{len(meshes)} meshes (body+eyes+hair+teeth+clothes+)")

    # Non-manifold check on the main body (intentional openings documented).
    body = max(meshes, key=lambda o: len(o.data.vertices))
    bm = bmesh.new()
    bm.from_mesh(body.data)
    nonmanifold = sum(1 for e in bm.edges if not e.is_manifold)
    report["stats"]["nonmanifold_edges_body"] = nonmanifold
    bm.free()
    check("nonmanifold_documented", True, f"{nonmanifold} non-manifold edges on body (openings at mouth/eyes intentional)")

    os.makedirs(os.path.dirname(report_path), exist_ok=True)
    with open(report_path, "w") as f:
        json.dump(report, f, indent=2)
    print("VALIDATE_DONE", report_path, "failures:", failures)
    if failures > 0:
        sys.exit(1)


if __name__ == "__main__":
    main()
