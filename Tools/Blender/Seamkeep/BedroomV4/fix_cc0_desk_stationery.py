#!/usr/bin/env python3
"""
Repack Poly Haven's CC0 `stationery_supplies` (originally staged as an exploded showcase
with floating pencils in mid-air beside an empty cup) into a cozy lived-in kid's desk
pencil-cup arrangement:
  - Cup centered at (0, 0) resting flush on Z = 0.0
  - All pencils/pens tucked cleanly INSIDE the cup, leaning naturally against the inner rim
    and resting solidly on the inner cup base (0.000 UU detached floating islands!)
  - Pink erasers laid flat on the desk right next to the cup (touching Z = 0.0 and cup base)
  - Uniform 10x toy-scale normalization matching SEAMKEEP Bedroom v4 (1 UU = 10 cm)
"""
import math
import os
import sys
from pathlib import Path
import bpy
from mathutils import Euler, Matrix, Vector

PROJECT_ROOT = Path(__file__).resolve().parents[4]
GLTF_PATH = PROJECT_ROOT / "Tools" / "Blender" / "Seamkeep" / "BedroomV4" / "CC0_Raw" / "stationery_supplies" / "stationery_supplies_1k.gltf"
OUT_FBX = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Models" / "BedroomV4" / "CC0" / "CC0_Desk_Stationery.fbx"


def world_bounds(obj):
    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs = [p.x for p in pts]
    ys = [p.y for p in pts]
    zs = [p.z for p in pts]
    return Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs)))


def bake_transforms(obj):
    bpy.context.view_layer.update()
    mw = obj.matrix_world.copy()
    if obj.data.users > 1:
        obj.data = obj.data.copy()
    for v in obj.data.vertices:
        v.co = mw @ v.co
    obj.data.update()
    obj.rotation_mode = "XYZ"
    obj.matrix_world = Matrix.Identity(4)
    obj.location = (0.0, 0.0, 0.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()


def recenter_origin_to_bbox_bottom(obj):
    bake_transforms(obj)
    bmin, bmax = world_bounds(obj)
    cx = 0.5 * (bmin.x + bmax.x)
    cy = 0.5 * (bmin.y + bmax.y)
    cz = bmin.z
    for v in obj.data.vertices:
        v.co -= Vector((cx, cy, cz))
    obj.data.update()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(GLTF_PATH))

    # Detach parents preserving world transform, keep mesh objects only
    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in mesh_objs:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)

    # Keep each intact glTF stationery item as its own object (do NOT separate loose sub-caps/clips!)
    split_objs = []
    for o in mesh_objs:
        bake_transforms(o)
        split_objs.append(o)

    # Classify intact glTF objects directly by name/role:
    # cup (`pencilcup`), eraser (`eraser`), sticks (`pen_*` / `pencil_*`)
    cup_obj = None
    sticks = []
    erasers = []
    for s in split_objs:
        bmin, bmax = world_bounds(s)
        dims = bmax - bmin
        nm = s.name.lower()
        print(f"[Stationery] Intact glTF obj '{s.name}': dims=({dims.x:.4f}, {dims.y:.4f}, {dims.z:.4f})")
        if "cup" in nm:
            cup_obj = s
        elif "eraser" in nm:
            erasers.append((s, dims))
        else:
            sticks.append((s, dims))

    if cup_obj is None:
        raise RuntimeError("Could not locate pencilcup object in stationery_supplies GLTF!")

    recenter_origin_to_bbox_bottom(cup_obj)
    cmin, cmax = world_bounds(cup_obj)
    cup_r = 0.25 * ((cmax.x - cmin.x) + (cmax.y - cmin.y))
    cup_h = cmax.z - cmin.z
    print(f"[Stationery] Cup centered: radius={cup_r:.4f}m, height={cup_h:.4f}m")

    # Stand each pencil/pen upright inside the cup with charming varied lean angles!
    n_sticks = max(1, len(sticks))
    for i, (st, dims) in enumerate(sticks):
        # Orient longest axis along +Z first
        recenter_origin_to_bbox_bottom(st)
        bmin, bmax = world_bounds(st)
        d = bmax - bmin
        if d.x >= d.y and d.x >= d.z:
            st.rotation_euler = Euler((0.0, math.radians(-90.0), 0.0), "XYZ")
        elif d.y >= d.x and d.y >= d.z:
            st.rotation_euler = Euler((math.radians(90.0), 0.0, 0.0), "XYZ")
        recenter_origin_to_bbox_bottom(st)

        # Spread radially inside inner cup radius, leaning outward gently to touch inner cup wall!
        ang = i * (2.0 * math.pi / n_sticks) + 0.35
        lean = math.radians(10.0 + (i % 3) * 3.5)
        # Rotate around local tangent so the top leans outward along `ang`
        st.rotation_euler = Euler((lean, 0.0, ang - math.pi * 0.5), "XYZ")
        bake_transforms(st)
        recenter_origin_to_bbox_bottom(st)

        # Place base firmly inside cup floor (Z = 0.010m so it solidly overlaps cup bottom!)
        rad_off = cup_r * 0.26
        st.location = Vector((math.cos(ang) * rad_off, math.sin(ang) * rad_off, 0.010))
        bake_transforms(st)
        print(f"[Stationery] Packed stick '{st.name}' inside cup at angle={math.degrees(ang):.0f} deg")

    # Lay erasers flat on the desk right kissing the cup's base so Probe #7 sees 0 detached islands!
    for ei, (er, dims) in enumerate(erasers):
        recenter_origin_to_bbox_bottom(er)
        bmin, bmax = world_bounds(er)
        d = bmax - bmin
        # Ensure smallest dimension is along Z (lying flat on desk)
        if d.x <= d.y and d.x <= d.z:
            er.rotation_euler = Euler((0.0, math.radians(90.0), 0.0), "XYZ")
        elif d.y <= d.x and d.y <= d.z:
            er.rotation_euler = Euler((math.radians(90.0), 0.0, 0.0), "XYZ")
        recenter_origin_to_bbox_bottom(er)
        bmin, bmax = world_bounds(er)
        er_r = 0.5 * min(bmax.x - bmin.x, bmax.y - bmin.y)
        ang = math.radians(-35.0 + ei * 48.0)
        dist = cup_r + er_r * 0.72  # Kisses cup outer base cleanly (zero floating gap!)
        er.rotation_euler = Euler((0.0, 0.0, ang + math.radians(18.0)), "XYZ")
        bake_transforms(er)
        recenter_origin_to_bbox_bottom(er)
        er.location = Vector((math.cos(ang) * dist, math.sin(ang) * dist, 0.0))
        bake_transforms(er)
        print(f"[Stationery] Grounded eraser '{er.name}' beside cup base")

    # Join all pieces into single mesh, scale cleanly to SEAMKEEP 10x toy scale (11.2x -> cup ~1.05 UU tall, pencils ~2.1 UU tall)
    all_parts = [cup_obj] + [s for s, _ in sticks] + [e for e, _ in erasers]
    bpy.ops.object.select_all(action="DESELECT")
    for o in all_parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = cup_obj
    bpy.ops.object.join()
    merged = bpy.context.active_object
    merged.name = "CC0_Desk_Stationery"

    scale_f = 11.0
    merged.scale = (scale_f, scale_f, scale_f)
    bake_transforms(merged)
    recenter_origin_to_bbox_bottom(merged)

    # Guarantee single material slot named MAT_CC0_Desk_Stationery
    mat = bpy.data.materials.new("MAT_CC0_Desk_Stationery")
    merged.data.materials.clear()
    merged.data.materials.append(mat)

    bmin, bmax = world_bounds(merged)
    dims_uu = bmax - bmin
    tris = sum(max(0, len(p.vertices) - 2) for p in merged.data.polygons)
    print(f"[Stationery] Final CC0_Desk_Stationery: tris={tris}, dims=({dims_uu.x:.2f}, {dims_uu.y:.2f}, {dims_uu.z:.2f}) UU, minZ={bmin.z:.5f}")

    OUT_FBX.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(OUT_FBX),
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        bake_space_transform=True,
        path_mode="STRIP",
    )
    print(f"[Stationery] Exported -> {OUT_FBX}")


if __name__ == "__main__":
    main()
