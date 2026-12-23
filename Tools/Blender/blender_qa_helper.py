"""
Headless Blender 5.3.1 Self-QA Audit & 2x2 Contact Sheet Utility
Project: Bedroom Doll Game (10x real-world scale, 1 BU = 1 UU)

Usable in two modes:
1. CLI on one or more exported .fbx files:
     blender.exe --background --factory-startup --python Tools/Blender/blender_qa_helper.py -- ^
       --fbx "Assets/_Project/Art/Models/SmokeTest/ENV_TestBed.fbx" ^
       --out-dir "QA_Reports"
   Or on an entire directory of .fbx files:
     blender.exe --background --factory-startup --python Tools/Blender/blender_qa_helper.py -- ^
       --fbx-dir "Assets/_Project/Art/Models/SmokeTest" ^
       --out-dir "QA_Reports"

2. Importable Python module on a live generated scene/collection:
     import blender_qa_helper
     report = blender_qa_helper.run_qa_on_scene(
         asset_name="ENV_Bed",
         output_dir="QA_Reports",
         objects=None,
         collection_name=None,
         fbx_source_path=None,
         extra_views=None,
     )
"""

import argparse
import json
import math
import os
import sys
import tempfile
from datetime import datetime, timezone

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector


# Minimal 5x7 uppercase/symbol bitmap font for crisp panel labels on the 2x2 contact sheet.
_FONT_5X7 = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    "B": ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    "C": ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
    "D": ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    "G": ["01111", "10000", "10000", "10111", "10001", "10001", "01110"],
    "H": ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
    "I": ["01110", "00100", "00100", "00100", "00100", "00100", "01110"],
    "J": ["00111", "00010", "00010", "00010", "10010", "10010", "01100"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
    "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "Q": ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "V": ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
    "W": ["10001", "10001", "10001", "10101", "10101", "11011", "10001"],
    "X": ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
    "Y": ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
    "Z": ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
    "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
    "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    "2": ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
    "3": ["11110", "00001", "00001", "01110", "00001", "00001", "11110"],
    "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
    "5": ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
    "6": ["01110", "10000", "11110", "10001", "10001", "10001", "01110"],
    "7": ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    "8": ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
    "9": ["01110", "10001", "10001", "01111", "00001", "00001", "01110"],
    " ": ["00000", "00000", "00000", "00000", "00000", "00000", "00000"],
    "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
    "+": ["00000", "00100", "00100", "11111", "00100", "00100", "00000"],
    "/": ["00001", "00010", "00010", "00100", "01000", "01000", "10000"],
    ".": ["00000", "00000", "00000", "00000", "00000", "01100", "01100"],
    ":": ["00000", "01100", "01100", "00000", "01100", "01100", "00000"],
    "_": ["00000", "00000", "00000", "00000", "00000", "00000", "11111"],
    "(": ["00010", "00100", "01000", "01000", "01000", "00100", "00010"],
    ")": ["01000", "00100", "00010", "00010", "00010", "00100", "01000"],
    "|": ["00100", "00100", "00100", "00100", "00100", "00100", "00100"],
}


def _clean_zero(val, digits=4):
    r = round(float(val), digits)
    return 0.0 if abs(r) < (10.0 ** (-digits)) else r


def _round_vec(vec, digits=4):
    return [_clean_zero(c, digits) for c in vec]


def _draw_text_on_rgba(img_rgba, text, x_px, y_top_px, scale=2, color=(0.95, 0.97, 1.0, 1.0), bg=(0.05, 0.06, 0.09, 0.80)):
    """
    Draw crisp text onto a bottom-up (H, W, 4) float32 RGBA numpy array.
    x_px, y_top_px are measured from the top-left corner of the image.
    """
    h, w, _ = img_rgba.shape
    text_u = text.upper()
    pad = 4 * scale
    char_w = 6 * scale
    char_h = 7 * scale
    box_w = len(text_u) * char_w - scale + pad * 2
    box_h = char_h + pad * 2

    y0_top = max(0, y_top_px)
    y1_top = min(h, y_top_px + box_h)
    x0 = max(0, x_px)
    x1 = min(w, x_px + box_w)

    if y1_top > y0_top and x1 > x0:
        # Convert top-down slice to bottom-up row indices.
        b0 = h - y1_top
        b1 = h - y0_top
        alpha = bg[3]
        img_rgba[b0:b1, x0:x1, :3] = img_rgba[b0:b1, x0:x1, :3] * (1.0 - alpha) + np.array(bg[:3], dtype=np.float32) * alpha
        img_rgba[b0:b1, x0:x1, 3] = 1.0

    cursor_x = x_px + pad
    cursor_y = y_top_px + pad
    fg = np.array(color, dtype=np.float32)

    for ch in text_u:
        glyph = _FONT_5X7.get(ch, _FONT_5X7[" "])
        for row_idx, row_str in enumerate(glyph):
            for col_idx, bit in enumerate(row_str):
                if bit != "1":
                    continue
                px0 = cursor_x + col_idx * scale
                py0_top = cursor_y + row_idx * scale
                px1 = min(w, px0 + scale)
                py1_top = min(h, py0_top + scale)
                if px0 < 0 or py0_top < 0 or px0 >= w or py0_top >= h:
                    continue
                b0 = h - py1_top
                b1 = h - py0_top
                img_rgba[b0:b1, px0:px1] = fg
        cursor_x += char_w


def _collect_target_objects(objects=None, collection_name=None):
    """Collect target Mesh and Empty objects to audit and render."""
    if objects is not None:
        pool = list(objects)
    elif collection_name is not None:
        coll = bpy.data.collections.get(collection_name)
        if coll is None:
            raise ValueError(f"Collection '{collection_name}' not found in Blender scene.")
        pool = list(coll.all_objects)
    else:
        pool = list(bpy.context.scene.objects)

    result = [obj for obj in pool if obj.type in ("MESH", "EMPTY")]
    result.sort(key=lambda o: o.name)
    return result


def inspect_raw_fbx(fbx_path):
    """
    Parse raw binary FBX with Blender's io_scene_fbx.parse_fbx so we can inspect
    exact written GlobalSettings and Lcl Translation/Rotation/Scaling before any import conversion.
    """
    info = {
        "filepath": os.path.abspath(fbx_path),
        "file_size_bytes": os.path.getsize(fbx_path) if os.path.isfile(fbx_path) else 0,
        "fbx_version": None,
        "global_settings": {},
        "models": [],
        "geometries": [],
        "parse_error": None,
    }
    try:
        from io_scene_fbx import parse_fbx

        root, version = parse_fbx.parse(fbx_path)
        info["fbx_version"] = int(version)

        for elem in root.elems:
            if elem.id == b"GlobalSettings":
                for sub in elem.elems:
                    if sub.id == b"Properties70":
                        for p in sub.elems:
                            if p.id == b"P" and p.props:
                                pname = p.props[0].decode("utf-8", errors="replace")
                                if pname in (
                                    "UpAxis",
                                    "UpAxisSign",
                                    "FrontAxis",
                                    "FrontAxisSign",
                                    "CoordAxis",
                                    "CoordAxisSign",
                                    "UnitScaleFactor",
                                    "OriginalUnitScaleFactor",
                                ):
                                    info["global_settings"][pname] = p.props[4]
            elif elem.id == b"Objects":
                for obj_elem in elem.elems:
                    if obj_elem.id == b"Model":
                        raw_name = obj_elem.props[1].decode("utf-8", errors="replace").split("\x00")[0]
                        model_type = obj_elem.props[2].decode("utf-8", errors="replace")
                        props = {
                            "Lcl Translation": [0.0, 0.0, 0.0],
                            "Lcl Rotation": [0.0, 0.0, 0.0],
                            "Lcl Scaling": [1.0, 1.0, 1.0],
                            "PreRotation": [0.0, 0.0, 0.0],
                            "PostRotation": [0.0, 0.0, 0.0],
                        }
                        for sub in obj_elem.elems:
                            if sub.id == b"Properties70":
                                for p in sub.elems:
                                    if p.id == b"P" and p.props:
                                        pname = p.props[0].decode("utf-8", errors="replace")
                                        if pname in props and len(p.props) >= 7:
                                            props[pname] = [round(float(v), 4) for v in p.props[4:7]]
                        fbx_t = props["Lcl Translation"]
                        # Unity converts FBX right-handed Y-up to left-handed Y-up by negating X.
                        unity_predicted_t = [round(-fbx_t[0], 4), round(fbx_t[1], 4), round(fbx_t[2], 4)]
                        info["models"].append(
                            {
                                "name": raw_name,
                                "model_type": model_type,
                                "fbx_lcl_translation": fbx_t,
                                "fbx_lcl_rotation_deg": props["Lcl Rotation"],
                                "fbx_lcl_scaling": props["Lcl Scaling"],
                                "fbx_pre_rotation_deg": props["PreRotation"],
                                "unity_predicted_local_pos": unity_predicted_t,
                            }
                        )
                    elif obj_elem.id == b"Geometry":
                        raw_name = obj_elem.props[1].decode("utf-8", errors="replace").split("\x00")[0]
                        for sub in obj_elem.elems:
                            if sub.id == b"Vertices":
                                arr = sub.props[0]
                                xs = arr[0::3]
                                ys = arr[1::3]
                                zs = arr[2::3]
                                if xs:
                                    fbx_min = [round(float(min(xs)), 4), round(float(min(ys)), 4), round(float(min(zs)), 4)]
                                    fbx_max = [round(float(max(xs)), 4), round(float(max(ys)), 4), round(float(max(zs)), 4)]
                                    unity_min = [round(float(-max(xs)), 4), round(float(min(ys)), 4), round(float(min(zs)), 4)]
                                    unity_max = [round(float(-min(xs)), 4), round(float(max(ys)), 4), round(float(max(zs)), 4)]
                                    info["geometries"].append(
                                        {
                                            "name": raw_name,
                                            "vertex_count": len(xs),
                                            "fbx_bounds_min": fbx_min,
                                            "fbx_bounds_max": fbx_max,
                                            "unity_predicted_bounds_min": unity_min,
                                            "unity_predicted_bounds_max": unity_max,
                                            "unity_predicted_size": [
                                                round(unity_max[i] - unity_min[i], 4) for i in range(3)
                                            ],
                                        }
                                    )
    except Exception as exc:
        info["parse_error"] = str(exc)

    return info


def _audit_transform_common(obj):
    """Audit common transform fields for both Mesh and Empty objects."""
    loc_local = Vector(obj.location)
    rot_local_rad = obj.rotation_euler.copy()
    rot_local_deg = [math.degrees(rot_local_rad.x), math.degrees(rot_local_rad.y), math.degrees(rot_local_rad.z)]
    scale_local = Vector(obj.scale)

    world_mat = obj.matrix_world.copy()
    world_loc, world_rot_quat, world_scale = world_mat.decompose()
    world_rot_euler = world_rot_quat.to_euler("XYZ")
    world_rot_deg = [math.degrees(world_rot_euler.x), math.degrees(world_rot_euler.y), math.degrees(world_rot_euler.z)]

    rot_eps = 1e-3  # degrees
    scale_eps = 1e-4

    unapplied_rotation = any(abs(a) > rot_eps for a in rot_local_deg)
    unapplied_scale = any(abs(s - 1.0) > scale_eps for s in scale_local)
    negative_scale = any(s < 0.0 for s in scale_local) or (world_mat.determinant() < 0.0)
    non_uniform_scale = (
        abs(scale_local.x - scale_local.y) > scale_eps or abs(scale_local.y - scale_local.z) > scale_eps
    )

    return {
        "name": obj.name,
        "type": obj.type,
        "parent": obj.parent.name if obj.parent else None,
        "local_location": _round_vec(loc_local),
        "local_rotation_deg": _round_vec(rot_local_deg, 3),
        "local_scale": _round_vec(scale_local),
        "world_location": _round_vec(world_loc),
        "world_rotation_deg": _round_vec(world_rot_deg, 3),
        "world_scale": _round_vec(world_scale),
        "unapplied_rotation": unapplied_rotation,
        "unapplied_scale": unapplied_scale,
        "negative_scale": negative_scale,
        "non_uniform_scale": non_uniform_scale,
        "world_matrix_determinant": round(float(world_mat.determinant()), 6),
    }


def _audit_mesh_object(obj, fbx_raw_model=None):
    """Run detailed geometry, normal, manifold, bounds, and pivot audit on a Mesh object."""
    entry = _audit_transform_common(obj)
    if fbx_raw_model is not None:
        # In FBX import mode, Blender adds +90 deg X on root objects solely to map Y-up FBX to Z-up Blender.
        # Judge unapplied rotation/scale from the actual raw FBX node transform instead.
        fbx_rot = fbx_raw_model.get("fbx_lcl_rotation_deg", [0.0, 0.0, 0.0])
        fbx_scl = fbx_raw_model.get("fbx_lcl_scaling", [1.0, 1.0, 1.0])
        entry["unapplied_rotation"] = any(abs(a) > 1e-3 for a in fbx_rot)
        entry["unapplied_scale"] = any(abs(s - 1.0) > 1e-4 for s in fbx_scl)
        entry["negative_scale"] = any(s < 0.0 for s in fbx_scl) or entry["negative_scale"]
        entry["fbx_lcl_rotation_deg"] = fbx_rot
        entry["fbx_lcl_scaling"] = fbx_scl
    mesh = obj.data
    world_mat = obj.matrix_world.copy()
    normal_mat = world_mat.to_3x3().inverted_safe().transposed()
    world_det = world_mat.determinant()

    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    vert_count = len(bm.verts)
    edge_count = len(bm.edges)
    poly_count = len(bm.faces)

    # Exact triangle count (without mutating the original mesh).
    tri_count = sum(max(0, len(f.verts) - 2) for f in bm.faces)

    non_manifold_edges = 0
    boundary_edges = 0
    multi_face_edges = 0
    wire_edges = 0
    inconsistent_winding_edges = 0
    zero_length_edges = 0

    for edge in bm.edges:
        if edge.calc_length() < 1e-6:
            zero_length_edges += 1
        link_count = len(edge.link_faces)
        if not edge.is_manifold:
            non_manifold_edges += 1
            if link_count == 0:
                wire_edges += 1
            elif link_count == 1:
                boundary_edges += 1
            else:
                multi_face_edges += 1
        else:
            if not edge.is_contiguous:
                inconsistent_winding_edges += 1

    degenerate_faces = 0
    for face in bm.faces:
        if face.calc_area() < 1e-7:
            degenerate_faces += 1

    # World-space vertex bounds.
    if vert_count > 0:
        world_verts = [world_mat @ v.co for v in bm.verts]
        min_v = Vector((min(v.x for v in world_verts), min(v.y for v in world_verts), min(v.z for v in world_verts)))
        max_v = Vector((max(v.x for v in world_verts), max(v.y for v in world_verts), max(v.z for v in world_verts)))
        dims = max_v - min_v
        center = (min_v + max_v) * 0.5
    else:
        min_v = Vector((0.0, 0.0, 0.0))
        max_v = Vector((0.0, 0.0, 0.0))
        dims = Vector((0.0, 0.0, 0.0))
        center = Vector((0.0, 0.0, 0.0))

    # Signed volume (exact inverted-normal check for closed manifold meshes) & radial outward heuristic.
    bm_tri = bm.copy()
    bmesh.ops.triangulate(bm_tri, faces=bm_tri.faces[:])
    bm_tri.faces.ensure_lookup_table()

    signed_volume = 0.0
    outward_dot_sum = 0.0
    total_area = 0.0
    for face in bm_tri.faces:
        if len(face.verts) != 3:
            continue
        p0 = world_mat @ face.verts[0].co
        p1 = world_mat @ face.verts[1].co
        p2 = world_mat @ face.verts[2].co
        signed_volume += p0.dot(p1.cross(p2)) / 6.0

        f_area = (p1 - p0).cross(p2 - p0).length * 0.5
        if f_area > 1e-8:
            f_center = (p0 + p1 + p2) / 3.0
            f_norm = (normal_mat @ face.normal).normalized()
            if world_det < 0.0:
                f_norm = -f_norm
            radial = f_center - center
            if radial.length > 1e-6:
                outward_dot_sum += f_norm.dot(radial.normalized()) * f_area
                total_area += f_area

    bm_tri.free()
    bm.free()

    is_closed_manifold = non_manifold_edges == 0 and poly_count > 0
    outward_score = (outward_dot_sum / total_area) if total_area > 1e-8 else 0.0

    # Heuristic conclusion for normals:
    # - Closed manifold with inconsistent winding edges -> inconsistent_normals
    # - Closed manifold with negative signed volume -> inverted_normals
    # - Open mesh with strongly negative radial dot (< -0.25) -> suspect_inverted_open_mesh
    normals_status = "ok"
    normals_issue = False
    if inconsistent_winding_edges > 0:
        normals_status = "inconsistent_winding"
        normals_issue = True
    elif is_closed_manifold and signed_volume < -1e-6:
        normals_status = "inverted_closed_shell"
        normals_issue = True
    elif (not is_closed_manifold) and outward_score < -0.25:
        normals_status = "suspect_inverted_open_mesh"
        normals_issue = True

    pivot_world = world_mat.translation
    pivot_z_offset_from_zero = float(pivot_world.z)
    bottom_z_offset_from_zero = float(min_v.z)
    bottom_z_relative_to_pivot = float(min_v.z - pivot_world.z)

    issues = []
    warnings = []

    if entry["negative_scale"]:
        issues.append(f"Negative scale detected: {entry['local_scale']}")
    if entry["unapplied_rotation"]:
        warnings.append(f"Unapplied local rotation (deg): {entry['local_rotation_deg']}")
    if entry["unapplied_scale"]:
        warnings.append(f"Unapplied local scale: {entry['local_scale']}")
    if non_manifold_edges > 0:
        warnings.append(
            f"{non_manifold_edges} non-manifold edge(s) (boundary={boundary_edges}, multi_face={multi_face_edges}, wire={wire_edges})"
        )
    if degenerate_faces > 0:
        issues.append(f"{degenerate_faces} degenerate/zero-area face(s)")
    if normals_issue:
        issues.append(
            f"Normals check flagged '{normals_status}' (inconsistent_edges={inconsistent_winding_edges}, signed_vol={signed_volume:.4f}, radial_score={outward_score:.3f})"
        )
    if abs(bottom_z_offset_from_zero) > 0.02 and obj.parent is None:
        warnings.append(f"Root mesh bottom Z is {bottom_z_offset_from_zero:.4f} (expected ~0.0)")
    if len(mesh.uv_layers) == 0:
        warnings.append("Mesh has no UV map (UV0 missing)")

    entry.update(
        {
            "vertex_count": vert_count,
            "edge_count": edge_count,
            "polygon_count": poly_count,
            "triangle_count": tri_count,
            "uv_layer_count": len(mesh.uv_layers),
            "material_slot_count": len(obj.material_slots),
            "non_manifold_edges": non_manifold_edges,
            "boundary_edges": boundary_edges,
            "multi_face_edges": multi_face_edges,
            "wire_edges": wire_edges,
            "zero_length_edges": zero_length_edges,
            "degenerate_faces": degenerate_faces,
            "inconsistent_winding_edges": inconsistent_winding_edges,
            "is_closed_manifold": is_closed_manifold,
            "signed_volume": round(float(signed_volume), 5),
            "outward_normal_score": round(float(outward_score), 4),
            "normals_status": normals_status,
            "normals_issue": normals_issue,
            "bounds_world_min": _round_vec(min_v),
            "bounds_world_max": _round_vec(max_v),
            "dimensions_xyz": _round_vec(dims),
            "bounds_world_center": _round_vec(center),
            "pivot_world_z": round(pivot_z_offset_from_zero, 4),
            "bottom_world_z": round(bottom_z_offset_from_zero, 4),
            "bottom_z_relative_to_pivot": round(bottom_z_relative_to_pivot, 4),
            "pivot_xy_offset_from_bounds_center": _round_vec(
                [pivot_world.x - center.x, pivot_world.y - center.y]
            ),
            "issues": issues,
            "warnings": warnings,
        }
    )
    return entry


def _audit_empty_object(obj, fbx_raw_model=None):
    """Audit an Empty marker object (ANCHOR_Grapple_*, LightOrigin, etc.)."""
    entry = _audit_transform_common(obj)
    if fbx_raw_model is not None:
        fbx_rot = fbx_raw_model.get("fbx_lcl_rotation_deg", [0.0, 0.0, 0.0])
        fbx_scl = fbx_raw_model.get("fbx_lcl_scaling", [1.0, 1.0, 1.0])
        entry["unapplied_rotation"] = any(abs(a) > 1e-3 for a in fbx_rot)
        entry["unapplied_scale"] = any(abs(s - 1.0) > 1e-4 for s in fbx_scl)
        entry["negative_scale"] = any(s < 0.0 for s in fbx_scl) or entry["negative_scale"]
        entry["fbx_lcl_rotation_deg"] = fbx_rot
        entry["fbx_lcl_scaling"] = fbx_scl
        entry["unity_predicted_local_pos"] = fbx_raw_model.get("unity_predicted_local_pos")
    world_loc = obj.matrix_world.translation
    issues = []
    warnings = []

    if entry["negative_scale"]:
        issues.append(f"Negative scale on Empty: {entry['local_scale']}")
    if entry["unapplied_scale"]:
        warnings.append(f"Non-unit local scale on Empty: {entry['local_scale']}")
    if entry["unapplied_rotation"]:
        warnings.append(f"Non-zero local rotation (deg) on Empty: {entry['local_rotation_deg']}")

    entry.update(
        {
            "empty_display_type": obj.empty_display_type,
            "empty_display_size": round(float(obj.empty_display_size), 4),
            "pivot_world_z": round(float(world_loc.z), 4),
            "issues": issues,
            "warnings": warnings,
        }
    )
    return entry


def _compute_combined_bounds(target_objects):
    """Compute world-space AABB enclosing all Meshes and Empties."""
    xs, ys, zs = [], [], []
    mesh_xs, mesh_ys, mesh_zs = [], [], []

    for obj in target_objects:
        if obj.type == "MESH" and obj.data and len(obj.data.vertices) > 0:
            mat = obj.matrix_world
            for corner in obj.bound_box:
                wc = mat @ Vector(corner)
                xs.append(wc.x)
                ys.append(wc.y)
                zs.append(wc.z)
                mesh_xs.append(wc.x)
                mesh_ys.append(wc.y)
                mesh_zs.append(wc.z)
        elif obj.type == "EMPTY":
            wc = obj.matrix_world.translation
            xs.append(wc.x)
            ys.append(wc.y)
            zs.append(wc.z)

    if not xs:
        return Vector((-0.5, -0.5, 0.0)), Vector((0.5, 0.5, 1.0)), Vector((-0.5, -0.5, 0.0)), Vector((0.5, 0.5, 1.0))

    all_min = Vector((min(xs), min(ys), min(zs)))
    all_max = Vector((max(xs), max(ys), max(zs)))
    if mesh_xs:
        m_min = Vector((min(mesh_xs), min(mesh_ys), min(mesh_zs)))
        m_max = Vector((max(mesh_xs), max(mesh_ys), max(mesh_zs)))
    else:
        m_min, m_max = all_min.copy(), all_max.copy()

    return all_min, all_max, m_min, m_max


def _create_empty_marker_proxy(scene, empty_obj, radius):
    """Create a temporary visible octahedron proxy at an Empty's world location for Workbench renders."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=radius)
    mesh = bpy.data.meshes.new(f"__QA_EmptyProxy_{empty_obj.name}")
    bm.to_mesh(mesh)
    bm.free()

    proxy = bpy.data.objects.new(f"__QA_EmptyProxy_{empty_obj.name}", mesh)
    scene.collection.objects.link(proxy)
    proxy.location = empty_obj.matrix_world.translation.copy()
    name_upper = empty_obj.name.upper()
    if "ANCHOR" in name_upper:
        proxy.color = (0.12, 0.92, 0.95, 1.0)  # Cyan for grapple anchors
    elif "LIGHT" in name_upper or "BULB" in name_upper:
        proxy.color = (1.0, 0.85, 0.20, 1.0)   # Warm yellow for light origins
    else:
        proxy.color = (0.95, 0.35, 0.75, 1.0)  # Magenta for generic markers
    return proxy, mesh


def _create_ground_reference_plane(scene, center_xy, extent):
    """Create a thin reference ground plane right at Z = 0 so floating/sinking legs read immediately."""
    half = max(1.0, extent * 0.95)
    bm = bmesh.new()
    # Thin slab from Z = -0.02 to Z = -0.001 so it sits cleanly beneath Z = 0 without Z-fighting.
    thickness = max(0.008, min(0.04, extent * 0.002))
    mat = Matrix.Translation((center_xy[0], center_xy[1], -thickness * 0.5 - 0.001)) @ Matrix.Diagonal(
        (half * 2.0, half * 2.0, thickness, 1.0)
    )
    bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    mesh = bpy.data.meshes.new("__QA_GroundPlane")
    bm.to_mesh(mesh)
    bm.free()

    ground = bpy.data.objects.new("__QA_GroundPlane", mesh)
    scene.collection.objects.link(ground)
    ground.color = (0.24, 0.26, 0.30, 1.0)
    return ground, mesh


def _aim_camera_at(cam_obj, eye, target, up_hint=Vector((0.0, 0.0, 1.0))):
    """Position camera at `eye` looking cleanly toward `target` with explicit up alignment."""
    cam_obj.location = eye
    forward = (target - eye).normalized()
    # Camera looks along local -Z, with local +Y as up.
    right = forward.cross(up_hint)
    if right.length < 1e-6:
        right = Vector((1.0, 0.0, 0.0))
    else:
        right.normalize()
    true_up = right.cross(forward).normalized()
    rot_mat = Matrix(
        (
            (right.x, true_up.x, -forward.x, 0.0),
            (right.y, true_up.y, -forward.y, 0.0),
            (right.z, true_up.z, -forward.z, 0.0),
            (0.0, 0.0, 0.0, 1.0),
        )
    )
    cam_obj.rotation_euler = rot_mat.to_euler("XYZ")


def _compute_perspective_distance(corners, target, view_dir, up_hint, fov_rad, margin=1.22):
    """Compute exact perspective distance so all 8 bounding-box corners fit comfortably in a square frame."""
    fwd = (-view_dir).normalized()
    right = fwd.cross(up_hint)
    if right.length < 1e-6:
        right = Vector((1.0, 0.0, 0.0))
    else:
        right.normalize()
    up = right.cross(fwd).normalized()

    tan_half = math.tan(fov_rad * 0.5)
    required = 0.5
    for c in corners:
        rel = c - target
        x_proj = abs(rel.dot(right))
        y_proj = abs(rel.dot(up))
        z_along_view = rel.dot(view_dir)  # positive toward camera
        needed_x = z_along_view + (x_proj * margin) / tan_half
        needed_y = z_along_view + (y_proj * margin) / tan_half
        required = max(required, needed_x, needed_y)
    return required


def _configure_workbench_render(scene, resolution=512):
    """Configure crisp Blender 5.3 Workbench studio+cavity rendering for silhouette & bevel inspection."""
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = resolution
    scene.render.resolution_y = resolution
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.film_transparent = False

    shading = scene.display.shading
    shading.light = "STUDIO"
    available_lights = {sl.name for sl in bpy.context.preferences.studio_lights if sl.type == "STUDIO"}
    for candidate in ("studio.sl", "paint.sl", "Default"):
        if candidate in available_lights:
            shading.studio_light = candidate
            break

    shading.color_type = "OBJECT"
    shading.show_cavity = True
    shading.cavity_type = "BOTH"
    shading.cavity_ridge_factor = 1.45
    shading.cavity_valley_factor = 1.45
    shading.show_shadows = True
    shading.shadow_intensity = 0.45
    shading.show_object_outline = True
    shading.object_outline_color = (0.06, 0.07, 0.09)
    shading.show_specular_highlight = True

    if hasattr(shading, "background_type"):
        shading.background_type = "VIEWPORT"
    shading.background_color = (0.13, 0.15, 0.18)

    if scene.world is None:
        world = bpy.data.worlds.new("__QA_World")
        scene.world = world
    if bpy.app.version < (5, 0, 0):
        scene.world.use_nodes = False
    scene.world.color = (0.13, 0.15, 0.18)

    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0
    scene.view_settings.gamma = 1.0


def _load_png_as_rgba(filepath):
    """Load a rendered PNG into a (H, W, 4) float32 bottom-up numpy array and remove the temp image."""
    img = bpy.data.images.load(filepath, check_existing=False)
    try:
        w, h = img.size[0], img.size[1]
        buf = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(buf)
        return buf.reshape((h, w, 4))
    finally:
        bpy.data.images.remove(img)


def _save_rgba_as_png(rgba, out_path):
    """Save a (H, W, 4) float32 bottom-up numpy array cleanly to a PNG file."""
    h, w, _ = rgba.shape
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    out_img = bpy.data.images.new("__QA_ContactSheet", width=w, height=h, alpha=True)
    try:
        out_img.pixels.foreach_set(np.clip(rgba, 0.0, 1.0).ravel())
        out_img.filepath_raw = os.path.abspath(out_path)
        out_img.file_format = "PNG"
        out_img.save()
    finally:
        bpy.data.images.remove(out_img)


def render_contact_sheet(
    asset_name,
    output_png_path,
    target_objects,
    quad_size=512,
    show_ground=True,
    extra_views=None,
):
    """
    Render a 2x2 contact sheet (Front, Right Side, Top, 3/4 Perspective) using Blender Workbench
    with studio lighting and cavity edge highlights.
    Optionally renders extra custom camera views (list of dicts: {name, eye, target, lens, output_path}).
    """
    scene = bpy.context.scene
    all_min, all_max, mesh_min, mesh_max = _compute_combined_bounds(target_objects)
    center = (all_min + all_max) * 0.5
    dims = all_max - all_min
    mesh_dims = mesh_max - mesh_min
    max_dim = max(dims.x, dims.y, dims.z, 0.5)
    diag = max(dims.length, 0.5)

    corners = [
        Vector((x, y, z))
        for x in (all_min.x, all_max.x)
        for y in (all_min.y, all_max.y)
        for z in (all_min.z, all_max.z)
    ]

    # Save original render/object color state so live scenes remain untouched.
    prev_camera = scene.camera
    prev_engine = scene.render.engine
    saved_obj_colors = {}
    temp_objects = []
    temp_meshes = []
    temp_cameras = []

    try:
        _configure_workbench_render(scene, resolution=quad_size)

        # Give each target Mesh a distinct, readable neutral clay shade (without mutating materials).
        palette = [
            (0.76, 0.74, 0.70, 1.0),
            (0.68, 0.72, 0.77, 1.0),
            (0.78, 0.71, 0.63, 1.0),
            (0.66, 0.74, 0.69, 1.0),
        ]
        mesh_idx = 0
        for obj in target_objects:
            if obj.type == "MESH":
                saved_obj_colors[obj] = tuple(obj.color)
                name_u = obj.name.upper()
                if name_u.startswith("COL_") or name_u.startswith("UCX_"):
                    obj.color = (0.35, 0.85, 0.45, 1.0)
                else:
                    obj.color = palette[mesh_idx % len(palette)]
                    mesh_idx += 1

        # Add temporary ground plane at Z = 0 and visible markers for all Empties.
        if show_ground:
            ground_obj, ground_mesh = _create_ground_reference_plane(
                scene, (center.x, center.y), max(dims.x, dims.y, 1.0)
            )
            temp_objects.append(ground_obj)
            temp_meshes.append(ground_mesh)

        marker_radius = max(0.06, min(0.45, diag * 0.025))
        for obj in target_objects:
            if obj.type == "EMPTY":
                proxy, pmesh = _create_empty_marker_proxy(scene, obj, marker_radius)
                temp_objects.append(proxy)
                temp_meshes.append(pmesh)

        cam_data = bpy.data.cameras.new("__QA_Camera")
        cam_obj = bpy.data.objects.new("__QA_Camera", cam_data)
        scene.collection.objects.link(cam_obj)
        scene.camera = cam_obj
        temp_objects.append(cam_obj)
        temp_cameras.append(cam_data)

        ortho_dist = max(diag * 2.5, 5.0)
        cam_data.clip_start = max(0.01, diag * 0.001)
        cam_data.clip_end = max(500.0, diag * 25.0)

        # Build the 4 canonical views.
        views = []

        # 1. Front (-Y looking +Y)
        views.append(
            {
                "label": "FRONT (-Y)",
                "type": "ORTHO",
                "eye": Vector((center.x, center.y - ortho_dist, center.z)),
                "target": center,
                "up": Vector((0.0, 0.0, 1.0)),
                "ortho_scale": max(dims.x, dims.z, 0.4) * 1.28,
            }
        )
        # 2. Right Side (+X looking -X)
        views.append(
            {
                "label": "RIGHT (+X)",
                "type": "ORTHO",
                "eye": Vector((center.x + ortho_dist, center.y, center.z)),
                "target": center,
                "up": Vector((0.0, 0.0, 1.0)),
                "ortho_scale": max(dims.y, dims.z, 0.4) * 1.28,
            }
        )
        # 3. Top (+Z looking -Z, +Y up)
        views.append(
            {
                "label": "TOP (+Z)",
                "type": "ORTHO",
                "eye": Vector((center.x, center.y, center.z + ortho_dist)),
                "target": center,
                "up": Vector((0.0, 1.0, 0.0)),
                "ortho_scale": max(dims.x, dims.y, 0.4) * 1.28,
            }
        )
        # 4. 3/4 Perspective (front-right-elevated)
        persp_dir = Vector((0.82, -1.0, 0.62)).normalized()
        cam_data.lens = 45.0
        cam_data.sensor_width = 36.0
        fov_rad = 2.0 * math.atan((cam_data.sensor_width * 0.5) / cam_data.lens)
        persp_dist = _compute_perspective_distance(
            corners, center, persp_dir, Vector((0.0, 0.0, 1.0)), fov_rad, margin=1.24
        )
        views.append(
            {
                "label": "3/4 PERSP",
                "type": "PERSP",
                "eye": center + persp_dir * persp_dist,
                "target": center,
                "up": Vector((0.0, 0.0, 1.0)),
                "lens": 45.0,
            }
        )

        quad_arrays = []
        with tempfile.TemporaryDirectory(prefix="blender_qa_") as tmpdir:
            for idx, v in enumerate(views):
                cam_data.type = v["type"]
                if v["type"] == "ORTHO":
                    cam_data.ortho_scale = v["ortho_scale"]
                else:
                    cam_data.lens = v.get("lens", 45.0)

                _aim_camera_at(cam_obj, v["eye"], v["target"], v["up"])
                bpy.context.view_layer.update()

                tmp_png = os.path.join(tmpdir, f"quad_{idx}.png")
                scene.render.filepath = tmp_png
                bpy.ops.render.render(write_still=True)

                arr = _load_png_as_rgba(tmp_png)
                _draw_text_on_rgba(arr, v["label"], x_px=10, y_top_px=10, scale=2)
                quad_arrays.append(arr)

            # Optional extra custom views (e.g., interior hero camera for Bedroom Blockout).
            if extra_views:
                for ev in extra_views:
                    scene.render.resolution_x = int(ev.get("width", 1024))
                    scene.render.resolution_y = int(ev.get("height", 768))
                    cam_data.type = ev.get("type", "PERSP")
                    if cam_data.type == "ORTHO":
                        cam_data.ortho_scale = float(ev.get("ortho_scale", max_dim * 1.25))
                    else:
                        cam_data.lens = float(ev.get("lens", 28.0))
                    _aim_camera_at(
                        cam_obj,
                        Vector(ev["eye"]),
                        Vector(ev["target"]),
                        Vector(ev.get("up", (0.0, 0.0, 1.0))),
                    )
                    bpy.context.view_layer.update()
                    ev_path = os.path.abspath(ev["output_path"])
                    os.makedirs(os.path.dirname(ev_path), exist_ok=True)
                    scene.render.filepath = ev_path
                    bpy.ops.render.render(write_still=True)

        # Stitch 2x2 contact sheet with 2px crisp divider + footer info bar.
        div = 2
        header_h = 34
        out_w = quad_size * 2 + div
        out_h = quad_size * 2 + div + header_h
        canvas = np.zeros((out_h, out_w, 4), dtype=np.float32)
        canvas[:, :, :3] = (0.07, 0.08, 0.10)
        canvas[:, :, 3] = 1.0

        # Remember arrays are bottom-up: row 0 is bottom of image, row out_h-1 is top.
        # Top row of quads sits directly below the top header bar.
        top_quad_y0 = quad_size + div
        top_quad_y1 = quad_size * 2 + div
        bot_quad_y0 = 0
        bot_quad_y1 = quad_size

        # Top-Left: Front, Top-Right: Right, Bottom-Left: Top, Bottom-Right: 3/4 Persp
        canvas[top_quad_y0:top_quad_y1, 0:quad_size] = quad_arrays[0]
        canvas[top_quad_y0:top_quad_y1, quad_size + div : out_w] = quad_arrays[1]
        canvas[bot_quad_y0:bot_quad_y1, 0:quad_size] = quad_arrays[2]
        canvas[bot_quad_y0:bot_quad_y1, quad_size + div : out_w] = quad_arrays[3]

        header_text = (
            f"{asset_name} | MESH XYZ: {_clean_zero(mesh_dims.x, 2):.2f} X {_clean_zero(mesh_dims.y, 2):.2f} X {_clean_zero(mesh_dims.z, 2):.2f} "
            f"| MIN Z: {_clean_zero(mesh_min.z, 2):.2f}"
        )
        _draw_text_on_rgba(
            canvas,
            header_text,
            x_px=10,
            y_top_px=5,
            scale=2,
            color=(0.94, 0.96, 1.0, 1.0),
            bg=(0.07, 0.08, 0.10, 1.0),
        )

        _save_rgba_as_png(canvas, output_png_path)
    finally:
        scene.camera = prev_camera
        scene.render.engine = prev_engine
        for obj, col in saved_obj_colors.items():
            if obj and obj.name in bpy.data.objects:
                obj.color = col
        for obj in temp_objects:
            if obj and obj.name in bpy.data.objects:
                bpy.data.objects.remove(obj, do_unlink=True)
        for m in temp_meshes:
            if m and m.name in bpy.data.meshes:
                bpy.data.meshes.remove(m)
        for c in temp_cameras:
            if c and c.name in bpy.data.cameras:
                bpy.data.cameras.remove(c)


def run_qa_on_scene(
    asset_name,
    output_dir="QA_Reports",
    objects=None,
    collection_name=None,
    fbx_source_path=None,
    quad_size=512,
    show_ground=True,
    extra_views=None,
):
    """
    Audit all target Meshes and Empties in the current Blender scene, render a 2x2 contact sheet,
    and write QA_Reports/blender_<assetName>.json + QA_Reports/blender_<assetName>.png.
    """
    bpy.context.view_layer.update()
    target_objects = _collect_target_objects(objects=objects, collection_name=collection_name)

    mesh_audits = []
    empty_audits = []
    all_issues = []
    all_warnings = []

    total_tris = 0
    total_non_manifold = 0
    total_degenerate = 0
    any_inverted_or_inconsistent = False
    any_unapplied_rot_or_scale = False
    any_negative_scale = False

    fbx_raw = inspect_raw_fbx(fbx_source_path) if fbx_source_path and os.path.isfile(fbx_source_path) else None
    fbx_models_by_name = {}
    if fbx_raw and not fbx_raw.get("parse_error"):
        for model in fbx_raw["models"]:
            fbx_models_by_name[model["name"]] = model

    for obj in target_objects:
        raw_model = fbx_models_by_name.get(obj.name)
        if obj.type == "MESH":
            res = _audit_mesh_object(obj, fbx_raw_model=raw_model)
            mesh_audits.append(res)
            total_tris += res["triangle_count"]
            total_non_manifold += res["non_manifold_edges"]
            total_degenerate += res["degenerate_faces"]
            any_inverted_or_inconsistent |= res["normals_issue"]
            any_unapplied_rot_or_scale |= res["unapplied_rotation"] or res["unapplied_scale"]
            any_negative_scale |= res["negative_scale"]
            for msg in res["issues"]:
                all_issues.append(f"[{obj.name}] {msg}")
            for msg in res["warnings"]:
                all_warnings.append(f"[{obj.name}] {msg}")
        elif obj.type == "EMPTY":
            res = _audit_empty_object(obj, fbx_raw_model=raw_model)
            empty_audits.append(res)
            any_unapplied_rot_or_scale |= res["unapplied_rotation"] or res["unapplied_scale"]
            any_negative_scale |= res["negative_scale"]
            for msg in res["issues"]:
                all_issues.append(f"[{obj.name}] {msg}")
            for msg in res["warnings"]:
                all_warnings.append(f"[{obj.name}] {msg}")

    all_min, all_max, mesh_min, mesh_max = _compute_combined_bounds(target_objects)
    mesh_dims = mesh_max - mesh_min
    all_dims = all_max - all_min

    out_dir_abs = os.path.abspath(output_dir)
    os.makedirs(out_dir_abs, exist_ok=True)
    png_path = os.path.join(out_dir_abs, f"blender_{asset_name}.png")
    json_path = os.path.join(out_dir_abs, f"blender_{asset_name}.json")

    render_contact_sheet(
        asset_name=asset_name,
        output_png_path=png_path,
        target_objects=target_objects,
        quad_size=quad_size,
        show_ground=show_ground,
        extra_views=extra_views,
    )

    # Check raw FBX for non-zero rotation/scale baked or unbaked on Empties vs Meshes.
    if fbx_raw and not fbx_raw.get("parse_error"):
        for model in fbx_raw["models"]:
            rot = model["fbx_lcl_rotation_deg"]
            scl = model["fbx_lcl_scaling"]
            if any(abs(r) > 0.01 for r in rot):
                all_warnings.append(
                    f"[FBX Raw:{model['name']}] Non-zero Lcl Rotation {rot} (model_type={model['model_type']})"
                )
            if any(abs(s - 1.0) > 0.001 for s in scl):
                all_warnings.append(
                    f"[FBX Raw:{model['name']}] Non-unit Lcl Scaling {scl} (model_type={model['model_type']})"
                )

    report = {
        "asset_name": asset_name,
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "blender_version": bpy.app.version_string,
        "source_mode": "fbx_import" if fbx_source_path else "live_scene",
        "source_fbx": os.path.abspath(fbx_source_path) if fbx_source_path else None,
        "contact_sheet_png": png_path,
        "summary": {
            "passed": len(all_issues) == 0,
            "mesh_count": len(mesh_audits),
            "empty_count": len(empty_audits),
            "total_triangles": total_tris,
            "total_non_manifold_edges": total_non_manifold,
            "total_degenerate_faces": total_degenerate,
            "any_normals_issue": any_inverted_or_inconsistent,
            "any_unapplied_rotation_or_scale": any_unapplied_rot_or_scale,
            "any_negative_scale": any_negative_scale,
            "mesh_bounds_world_min": _round_vec(mesh_min),
            "mesh_bounds_world_max": _round_vec(mesh_max),
            "mesh_dimensions_xyz": _round_vec(mesh_dims),
            "combined_bounds_world_min": _round_vec(all_min),
            "combined_bounds_world_max": _round_vec(all_max),
            "combined_dimensions_xyz": _round_vec(all_dims),
            "issue_count": len(all_issues),
            "warning_count": len(all_warnings),
        },
        "issues": all_issues,
        "warnings": all_warnings,
        "meshes": mesh_audits,
        "empties": empty_audits,
        "fbx_raw_inspection": fbx_raw,
    }

    with open(json_path, "w", encoding="utf-8") as fh:
        json.dump(report, fh, indent=2)

    status = "PASS" if report["summary"]["passed"] else "FAIL"
    print(
        f"[Blender QA] {status} '{asset_name}': meshes={len(mesh_audits)}, empties={len(empty_audits)}, "
        f"tris={total_tris}, non_manifold={total_non_manifold}, degen={total_degenerate}, "
        f"issues={len(all_issues)}, warnings={len(all_warnings)} -> {json_path}"
    )
    return report


def run_qa_on_fbx(fbx_path, output_dir="QA_Reports", asset_name=None, quad_size=512, show_ground=True):
    """Reset to an empty Metric scene, import `fbx_path` cleanly without hiding transforms, and run full QA."""
    fbx_abs = os.path.abspath(fbx_path)
    if not os.path.isfile(fbx_abs):
        raise FileNotFoundError(f"FBX file not found: {fbx_abs}")

    if not asset_name:
        asset_name = os.path.splitext(os.path.basename(fbx_abs))[0]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = "METERS"

    # Import preserving FBX orientation & raw transforms so unapplied rotations/scales remain visible.
    res = bpy.ops.import_scene.fbx(
        filepath=fbx_abs,
        global_scale=1.0,
        use_manual_orientation=False,
        bake_space_transform=False,
        use_prepost_rot=True,
        use_anim=False,
    )
    if res != {"FINISHED"}:
        raise RuntimeError(f"FBX import failed for '{fbx_abs}': {res}")

    return run_qa_on_scene(
        asset_name=asset_name,
        output_dir=output_dir,
        fbx_source_path=fbx_abs,
        quad_size=quad_size,
        show_ground=show_ground,
    )


def _parse_cli_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []

    parser = argparse.ArgumentParser(description="Headless Blender Self-QA Audit & 2x2 Contact Sheet")
    parser.add_argument("--fbx", action="append", default=[], help="Path to an FBX file to audit (repeatable).")
    parser.add_argument("--fbx-dir", default=None, help="Directory of .fbx files to audit.")
    parser.add_argument("--out-dir", default="QA_Reports", help="Output directory for JSON and PNG reports.")
    parser.add_argument("--quad-size", type=int, default=512, help="Per-quadrant render resolution (default 512 -> 1026x1060 sheet).")
    parser.add_argument("--no-ground", action="store_true", help="Disable Z=0 reference ground slab in renders.")
    return parser.parse_args(argv)


def main():
    args = _parse_cli_args()
    fbx_files = [os.path.abspath(p) for p in args.fbx]

    if args.fbx_dir:
        dir_abs = os.path.abspath(args.fbx_dir)
        if not os.path.isdir(dir_abs):
            raise FileNotFoundError(f"FBX directory not found: {dir_abs}")
        for entry in sorted(os.listdir(dir_abs)):
            if entry.lower().endswith(".fbx"):
                fbx_files.append(os.path.join(dir_abs, entry))

    if not fbx_files:
        print("Usage: blender --background --factory-startup --python Tools/Blender/blender_qa_helper.py -- --fbx <file.fbx> [--out-dir QA_Reports]")
        return

    all_passed = True
    for fbx_path in fbx_files:
        report = run_qa_on_fbx(
            fbx_path=fbx_path,
            output_dir=args.out_dir,
            quad_size=args.quad_size,
            show_ground=not args.no_ground,
        )
        if not report["summary"]["passed"]:
            all_passed = False

    if not all_passed:
        print("[Blender QA] One or more assets reported critical QA issues (see JSON reports).", file=sys.stderr)


if __name__ == "__main__":
    main()
