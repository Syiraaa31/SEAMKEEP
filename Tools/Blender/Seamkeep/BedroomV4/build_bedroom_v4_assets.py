#!/usr/bin/env python3
"""
SEAMKEEP Phase 4B-2.5b — Handcrafted 10x Syira's Bedroom Hub v4 Asset Generator (Blender 5.3.1)

Generates clean architectural woodwork, Ghibli outside-window vista, and custom kid-story
props NOT on Poly Haven into:
  Assets/_Project/Seamkeep/Art/Models/BedroomV4/Custom/

World dimensions: 58 x 52 x 28 UU (10x real-world scale: 1 UU = 10 cm; SK_SeamDoll = 1.40 UU).
Coordinate convention (matches verified Unity FBX export):
  axis_forward='-Z', axis_up='Y', bake_space_transform=True
  Blender (xb, yb, zb) -> Unity (xu, yu, zu) = (-xb, zb, -yb)
  Every asset pivot sits at floor Z = 0.000 (Unity Y = 0.000) unless explicitly pivoted
  at an upper hang anchor (curtains, pennant bunting, outside tree branch).
"""

import json
import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Seamkeep", "Art", "Models", "BedroomV4", "Custom")
AUDIT_JSON = os.path.join(PROJECT_ROOT, "QA_Reports", "blender_BedroomV4_CustomTrisAudit.json")

UV_TILE_UU = 4.5
TRI_SUMMARY = {}


# ---------------------------------------------------------------------------
# Core Scene, Material & UV Utilities
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_create_mat(name, rgba=(0.7, 0.7, 0.7, 1.0)):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
        mat.diffuse_color = rgba
    return mat


def assign_material(obj, mat_name):
    mat = get_or_create_mat(mat_name)
    if obj.data.materials:
        obj.data.materials[0] = mat
    else:
        obj.data.materials.append(mat)


def apply_world_box_uvs(obj, tile_size=UV_TILE_UU):
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv_layer = bm.loops.layers.uv.verify()
    inv_tile = 1.0 / max(tile_size, 0.01)

    for face in bm.faces:
        n = face.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in face.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * inv_tile, co.y * inv_tile
            elif ax >= ay and ax >= az:
                u, v = co.y * inv_tile, co.z * inv_tile
            else:
                u, v = co.x * inv_tile, co.z * inv_tile
            loop[uv_layer].uv = (u, v)

    bm.to_mesh(mesh)
    bm.free()


def apply_planar_uvs(obj, axis="Z", flip_u=False, flip_v=False, uv_rect=(0.0, 0.0, 1.0, 1.0), rot_90=False):
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv_layer = bm.loops.layers.uv.verify()

    xs = [v.co.x for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    zs = [v.co.z for v in bm.verts]
    if not xs:
        bm.free()
        return

    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    min_z, max_z = min(zs), max(zs)
    dx = max(max_x - min_x, 1e-5)
    dy = max(max_y - min_y, 1e-5)
    dz = max(max_z - min_z, 1e-5)

    u0, v0, u1, v1 = uv_rect
    du, dv = (u1 - u0), (v1 - v0)

    for face in bm.faces:
        for loop in face.loops:
            co = loop.vert.co
            if axis == "Z":
                u = (co.x - min_x) / dx
                v = (co.y - min_y) / dy
            elif axis == "X":
                u = (co.y - min_y) / dy
                v = (co.z - min_z) / dz
            else:  # Y
                u = (co.x - min_x) / dx
                v = (co.z - min_z) / dz
            if rot_90:
                u, v = v, 1.0 - u
            if flip_u:
                u = 1.0 - u
            if flip_v:
                v = 1.0 - v
            loop[uv_layer].uv = (u0 + u * du, v0 + v * dv)

    bm.to_mesh(mesh)
    bm.free()


def finalize_mesh(obj, bevel_width=0.04, bevel_segments=2, smooth=True, tile_size=UV_TILE_UU, planar_uv=None):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    if bevel_width > 0.0 and bevel_segments > 0:
        bev = obj.modifiers.new(name="Bevel", type="BEVEL")
        bev.width = bevel_width
        bev.segments = bevel_segments
        bev.limit_method = "ANGLE"
        bev.angle_limit = math.radians(32.0)
        bev.miter_outer = "MITER_ARC"
        bev.harden_normals = False
        bpy.ops.object.modifier_apply(modifier=bev.name)

    mesh = obj.data
    if smooth:
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
        es = obj.modifiers.new(name="EdgeSplit", type="EDGE_SPLIT")
        es.split_angle = math.radians(38.0)
        es.use_edge_angle = True
        bpy.ops.object.modifier_apply(modifier=es.name)
    else:
        mesh.polygons.foreach_set("use_smooth", [False] * len(mesh.polygons))

    if planar_uv is not None:
        apply_planar_uvs(obj, **planar_uv)
    else:
        apply_world_box_uvs(obj, tile_size=tile_size)

    obj.select_set(False)
    return obj


def make_box(name, size_xyz, center_xyz, mat_name, bevel=0.04, segments=2, tile_size=UV_TILE_UU, rot_euler=(0, 0, 0), planar_uv=None):
    sx, sy, sz = size_xyz
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector((sx, sy, sz)), verts=bm.verts)
    bm.to_mesh(mesh)
    bm.free()

    obj.location = Vector(center_xyz)
    obj.rotation_euler = rot_euler
    assign_material(obj, mat_name)
    finalize_mesh(obj, bevel_width=bevel, bevel_segments=segments, smooth=True, tile_size=tile_size, planar_uv=planar_uv)
    return obj


def make_cylinder(name, radius, depth, center_xyz, mat_name, verts=28, bevel=0.02, segments=2, tile_size=UV_TILE_UU, rot_euler=(0, 0, 0)):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts, radius1=radius, radius2=radius, depth=depth)
    bm.to_mesh(mesh)
    bm.free()

    obj.location = Vector(center_xyz)
    obj.rotation_euler = rot_euler
    assign_material(obj, mat_name)
    finalize_mesh(obj, bevel_width=bevel, bevel_segments=segments, smooth=True, tile_size=tile_size)
    return obj


def make_cone_frustum(name, r_bottom, r_top, depth, center_xyz, mat_name, verts=32, hollow=False, thickness=0.06, tile_size=UV_TILE_UU, rot_euler=(0, 0, 0)):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=not hollow, cap_tris=False, segments=verts, radius1=r_bottom, radius2=r_top, depth=depth)
    bm.to_mesh(mesh)
    bm.free()

    obj.location = Vector(center_xyz)
    obj.rotation_euler = rot_euler
    assign_material(obj, mat_name)

    if hollow:
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        sol = obj.modifiers.new(name="Solidify", type="SOLIDIFY")
        sol.thickness = thickness
        sol.offset = 0.0
        bpy.ops.object.modifier_apply(modifier=sol.name)
        obj.select_set(False)

    finalize_mesh(obj, bevel_width=0.015, bevel_segments=2, smooth=True, tile_size=tile_size)
    return obj


def make_uv_sphere(name, radius_xyz, center_xyz, mat_name, segments=26, ring_count=16, tile_size=UV_TILE_UU, rot_euler=(0, 0, 0)):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=ring_count, radius=1.0)
    bmesh.ops.scale(bm, vec=Vector(radius_xyz), verts=bm.verts)
    bm.to_mesh(mesh)
    bm.free()

    obj.location = Vector(center_xyz)
    obj.rotation_euler = rot_euler
    assign_material(obj, mat_name)
    finalize_mesh(obj, bevel_width=0.0, bevel_segments=0, smooth=True, tile_size=tile_size)
    return obj


def make_tube_along_points(name, points, radius, mat_name, ring_verts=12, tile_size=UV_TILE_UU):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    rings = []
    pts = [Vector(p) for p in points]
    prev_side = None
    for i, p in enumerate(pts):
        if i == 0:
            tangent = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            tangent = (pts[-1] - pts[-2]).normalized()
        else:
            tangent = (pts[i + 1] - pts[i - 1]).normalized()
        if prev_side is None:
            ref = Vector((0, 1, 0)) if abs(tangent.y) < 0.85 else Vector((0, 0, 1))
            side = tangent.cross(ref).normalized()
        else:
            # Parallel transport prevents sudden frame twists on curved mug handles & straps!
            proj = prev_side - tangent * prev_side.dot(tangent)
            if proj.length < 1e-4:
                ref = Vector((0, 1, 0)) if abs(tangent.y) < 0.85 else Vector((0, 0, 1))
                side = tangent.cross(ref).normalized()
            else:
                side = proj.normalized()
        prev_side = side
        normal = side.cross(tangent).normalized()

        ring = []
        for k in range(ring_verts):
            ang = 2.0 * math.pi * k / ring_verts
            pos = p + (side * math.cos(ang) + normal * math.sin(ang)) * radius
            ring.append(bm.verts.new(pos))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(ring_verts):
            kn = (k + 1) % ring_verts
            bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))

    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()

    assign_material(obj, mat_name)
    finalize_mesh(obj, bevel_width=0.0, bevel_segments=0, smooth=True, tile_size=tile_size)
    return obj


def make_sculpted_cushion(name, size_xyz, center_xyz, mat_name, seg_x=18, seg_y=14, puff=0.22, pinch=0.12, rot_euler=(0, 0, 0), tile_size=3.5):
    sx, sy, sz = size_xyz
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg_x * 2, v_segments=seg_y * 2, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        ax, ay, az = abs(x), abs(y), abs(z)
        nx = math.copysign(ax ** 0.72, x)
        ny = math.copysign(ay ** 0.72, y)
        nz = math.copysign(az ** 0.85, z)
        seam_pinch = 1.0 - pinch * (1.0 - min(1.0, abs(z) * 2.2))
        ripple = 1.0 + 0.03 * math.sin(nx * 5.0 + ny * 3.0)
        v.co = Vector((
            nx * (sx * 0.5) * seam_pinch,
            ny * (sy * 0.5) * seam_pinch,
            nz * (sz * 0.5) * (1.0 + puff * (1.0 - nx * nx * 0.5 - ny * ny * 0.5)) * ripple,
        ))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()

    obj.location = Vector(center_xyz)
    obj.rotation_euler = rot_euler
    assign_material(obj, mat_name)
    finalize_mesh(obj, bevel_width=0.0, bevel_segments=0, smooth=True, tile_size=tile_size)
    return obj


def make_curved_book(name, size_xyz, center_xyz, cover_mat, rot_euler=(0, 0, 0)):
    wx, dy, h = size_xyz
    parts = []
    parts.append(make_box(f"{name}_Cover", (wx, dy, h), center_xyz, cover_mat, bevel=0.03, segments=2, tile_size=3.0, rot_euler=rot_euler))
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    page_off = rot_m @ Vector((0.04, 0.03, 0.0))
    parts.append(make_box(f"{name}_Pages", (wx - 0.10, dy - 0.10, max(0.08, h - 0.08)), Vector(center_xyz) + page_off, "MAT_Book_Pages", bevel=0.015, segments=1, tile_size=3.0, rot_euler=rot_euler))
    spine_off = rot_m @ Vector((-wx * 0.5 + 0.03, 0.0, 0.0))
    parts.append(make_cylinder(f"{name}_Spine", h * 0.48, dy - 0.04, Vector(center_xyz) + spine_off, cover_mat, verts=14, bevel=0.01, segments=1, rot_euler=(math.radians(90) + rot_euler[0], rot_euler[1], rot_euler[2])))
    return parts


def make_standing_book(name, size_xyz, center_xyz, cover_mat, spine_dir=(0.0, 1.0, 0.0), rot_euler=(0, 0, 0)):
    sx, sy, sz = size_xyz
    parts = []
    parts.append(make_box(f"{name}_Cover", (sx, sy, sz), center_xyz, cover_mat, bevel=0.025, segments=2, tile_size=3.0, rot_euler=rot_euler))
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    page_off = rot_m @ Vector((0.0, 0.0, 0.025))
    parts.append(make_box(f"{name}_Pages", (max(0.08, sx - 0.08), max(0.08, sy - 0.08), max(0.10, sz - 0.04)), Vector(center_xyz) + page_off, "MAT_Book_Pages", bevel=0.01, segments=1, tile_size=3.0, rot_euler=rot_euler))
    sd = Vector(spine_dir).normalized()
    thin_half = (sx * 0.5) if abs(sd.y) > abs(sd.x) else (sy * 0.5)
    depth_half = (sy * 0.5) if abs(sd.y) > abs(sd.x) else (sx * 0.5)
    spine_off = rot_m @ (sd * (depth_half - 0.03))
    parts.append(make_cylinder(f"{name}_Spine", max(0.08, thin_half * 0.96), sz - 0.04, Vector(center_xyz) + spine_off, cover_mat, verts=12, bevel=0.01, segments=1, rot_euler=rot_euler))
    return parts


def join_and_export(objs, asset_name, pivot_xyz=(0.0, 0.0, 0.0), snap_floor_zero=True):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()

    merged = bpy.context.view_layer.objects.active
    merged.name = asset_name

    # CRITICAL: Anchor object origin strictly to pivot_xyz in world space BEFORE resetting location!
    bpy.context.scene.cursor.location = pivot_xyz
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    merged.location = (0.0, 0.0, 0.0)
    merged.rotation_euler = (0.0, 0.0, 0.0)
    merged.scale = (1.0, 1.0, 1.0)

    tri = merged.modifiers.new(name="TriangulateAll", type="TRIANGULATE")
    tri.min_vertices = 4
    bpy.ops.object.modifier_apply(modifier=tri.name)

    if snap_floor_zero and len(merged.data.vertices) > 0:
        min_z = min(v.co.z for v in merged.data.vertices)
        if abs(min_z) > 1e-5:
            merged.data.transform(Matrix.Translation(Vector((0.0, 0.0, -min_z))))
            merged.data.update()

    tri_count = len(merged.data.polygons)
    TRI_SUMMARY[asset_name] = tri_count

    os.makedirs(OUT_DIR, exist_ok=True)
    fbx_path = os.path.join(OUT_DIR, f"{asset_name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
    )
    print(f"[BedroomV4] Exported {asset_name}.fbx ({tri_count:,} tris, {len(merged.data.materials)} mats)")


# ---------------------------------------------------------------------------
# 1. ENV_RoomShell_v4.fbx (58 x 52 x 28 UU Architectural Shell)
# ---------------------------------------------------------------------------
def build_room_shell():
    clear_scene()
    parts = []
    # Unity X in [-29, +29] -> Blender X in [-29, +29] (Unity +X = Blender -X)
    # Unity Z in [-26, +26] -> Blender Y in [-26, +26] (Unity +Z = Blender -Y)
    # Unity Y in [0, 28]    -> Blender Z in [0, 28]
    W, L, H, T = 58.0, 52.0, 28.0, 1.2
    hw, hl = W * 0.5, L * 0.5

    # Floor & Ceiling
    parts.append(make_box("Floor_Oak", (W + 2 * T, L + 2 * T, T), (0.0, 0.0, -T * 0.5), "MAT_Wood_FloorOak", bevel=0.0, segments=0, tile_size=7.0))
    parts.append(make_box("Ceiling_Plaster", (W + 2 * T, L + 2 * T, T), (0.0, 0.0, H + T * 0.5), "MAT_Plaster_Ceiling", bevel=0.0, segments=0, tile_size=9.0))
    # Subtle ceiling rosette medallion for CC0_Lamp_CeilingPendant at Unity (0, 28, -1.0) -> Blender (0, +1.0, 28)
    parts.append(make_cylinder("Ceil_CanopyPlate", 1.15, 0.16, (0.0, 1.0, H - 0.08), "MAT_Wood_Trim", verts=28, bevel=0.03))

    # West Wall (Unity X = -29 -> Blender X = +29) & East Wall (Unity X = +29 -> Blender X = -29)
    parts.append(make_box("Wall_West", (T, L, H), (hw + T * 0.5, 0.0, H * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))
    parts.append(make_box("Wall_East", (T, L, H), (-hw - T * 0.5, 0.0, H * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))

    # South Wall (Unity Z = -26 -> Blender Y = +26) with slightly ajar paneled bedroom door!
    # Door opening Unity X in [-13.5, -4.5] -> Blender X in [+4.5, +13.5], Z in [0, 21.2]
    dx_min, dx_max = 4.5, 13.5
    door_w, door_h = dx_max - dx_min, 21.2
    door_cx = 0.5 * (dx_min + dx_max)
    sy_wall = hl + T * 0.5
    parts.append(make_box("Wall_South_EastSeg", (dx_min - (-hw - T), T, H), (-hw - T + (dx_min + hw + T) * 0.5, sy_wall, H * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))
    parts.append(make_box("Wall_South_WestSeg", ((hw + T) - dx_max, T, H), (dx_max + (hw + T - dx_max) * 0.5, sy_wall, H * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))
    parts.append(make_box("Wall_South_AboveDoor", (door_w, T, H - door_h), (door_cx, sy_wall, door_h + (H - door_h) * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))

    # Door Casing & Hallway Backing Pocket
    parts.append(make_box("Door_Trim_L", (0.76, 0.52, door_h + 0.72), (dx_min - 0.38, hl - 0.14, (door_h + 0.72) * 0.5), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Door_Trim_R", (0.76, 0.52, door_h + 0.72), (dx_max + 0.38, hl - 0.14, (door_h + 0.72) * 0.5), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Door_Trim_Top", (door_w + 1.52, 0.54, 0.76), (door_cx, hl - 0.14, door_h + 0.38), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Hallway_BackWall", (door_w + 5.0, 0.40, door_h + 2.0), (door_cx, hl + 5.0, (door_h + 2.0) * 0.5), "MAT_Hallway_WarmBackdrop", bevel=0.0, segments=0))
    parts.append(make_box("Hallway_SideL", (0.40, 4.4, door_h + 2.0), (dx_min - 2.3, hl + 3.0, (door_h + 2.0) * 0.5), "MAT_Hallway_WarmBackdrop", bevel=0.0, segments=0))
    parts.append(make_box("Hallway_SideR", (0.40, 4.4, door_h + 2.0), (dx_max + 2.3, hl + 3.0, (door_h + 2.0) * 0.5), "MAT_Hallway_WarmBackdrop", bevel=0.0, segments=0))
    parts.append(make_box("Hallway_Floor", (door_w + 5.0, 4.8, 0.40), (door_cx, hl + 2.8, -0.20), "MAT_Wood_FloorOak", bevel=0.0, segments=0, tile_size=7.0))
    parts.append(make_box("Hallway_Ceil", (door_w + 5.0, 4.8, 0.40), (door_cx, hl + 2.8, door_h + 1.2), "MAT_Plaster_Ceiling", bevel=0.0, segments=0))

    # Slightly Ajar Paneled Wooden Door (~14 deg outward into hallway)
    ajar_rad = math.radians(-14.0)
    hinge = Vector((dx_min + 0.12, hl + 0.22, 0.0))
    door_dir = Vector((math.cos(ajar_rad), math.sin(ajar_rad), 0.0))
    door_nrm = Vector((-math.sin(ajar_rad), math.cos(ajar_rad), 0.0))
    leaf_h = door_h - 0.65
    leaf_c = hinge + door_dir * (door_w * 0.49) + Vector((0, 0, 0.65 + leaf_h * 0.5))
    parts.append(make_box("Door_Leaf", (door_w - 0.15, 0.36, leaf_h), leaf_c, "MAT_Wood_Walnut", bevel=0.04, rot_euler=(0, 0, ajar_rad)))
    parts.append(make_box("Door_Panel_Low", (door_w - 2.1, 0.14, 6.8), hinge + door_dir * (door_w * 0.49) - door_nrm * 0.18 + Vector((0, 0, 4.9)), "MAT_Wood_LightOak", bevel=0.04, rot_euler=(0, 0, ajar_rad)))
    parts.append(make_box("Door_Panel_High", (door_w - 2.1, 0.14, 8.8), hinge + door_dir * (door_w * 0.49) - door_nrm * 0.18 + Vector((0, 0, 14.2)), "MAT_Wood_LightOak", bevel=0.04, rot_euler=(0, 0, ajar_rad)))
    handle_p = hinge + door_dir * (door_w - 1.15) - door_nrm * 0.25 + Vector((0, 0, 9.6))
    parts.append(make_cylinder("Door_HandlePlate", 0.34, 0.16, handle_p, "MAT_V4_Brass_Brushed", verts=20, rot_euler=(math.radians(90), 0, ajar_rad)))
    parts.append(make_box("Door_HandleLever", (1.35, 0.22, 0.22), handle_p - door_dir * 0.45 - door_nrm * 0.28, "MAT_V4_Brass_Brushed", bevel=0.05, rot_euler=(0, 0, ajar_rad)))

    # Wall Light Switch beside South door (Unity X = -2.6 -> Blender X = +2.6)
    parts.append(make_box("Wall_LightSwitchPlate", (0.94, 0.16, 1.40), (2.60, hl - 0.07, 11.2), "MAT_Wood_Trim", bevel=0.03))
    parts.append(make_box("Wall_LightSwitchToggle", (0.28, 0.22, 0.44), (2.60, hl - 0.15, 11.2), "MAT_Plaster_Ceiling", bevel=0.03, rot_euler=(math.radians(14), 0, 0)))

    # Wall Outlet behind study desk on East Wall (Unity X = +29 -> Blender X = -29, Unity Z = +2.8 -> Blender Y = -2.8)
    parts.append(make_box("Wall_OutletPlate", (0.16, 0.98, 1.38), (-hw + 0.07, -2.8, 2.65), "MAT_Wood_Trim", bevel=0.03))
    parts.append(make_box("Wall_OutletSocket1", (0.10, 0.36, 0.36), (-hw + 0.14, -2.8, 2.94), "MAT_V4_DarkIron", bevel=0.02))
    parts.append(make_box("Wall_OutletSocket2", (0.10, 0.36, 0.36), (-hw + 0.14, -2.8, 2.36), "MAT_V4_DarkIron", bevel=0.02))

    # North Wall (Unity Z = +26 -> Blender Y = -26) with Twin-Bay Recessed Window Alcove!
    # Unity X in [-13.0, +7.0] -> Blender X in [-7.0, +13.0], Z in [6.2, 20.4]
    wx_min, wx_max = -7.0, 13.0
    wz_min, wz_max = 6.2, 20.4
    win_w, win_h = wx_max - wx_min, wz_max - wz_min
    win_cx, win_cz = 0.5 * (wx_min + wx_max), 0.5 * (wz_min + wz_max)
    ny_wall = -hl - T * 0.5
    recess = 1.85

    parts.append(make_box("Wall_North_EastSeg", (wx_min - (-hw - T), T, H), (-hw - T + (wx_min + hw + T) * 0.5, ny_wall, H * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))
    parts.append(make_box("Wall_North_WestSeg", ((hw + T) - wx_max, T, H), (wx_max + (hw + T - wx_max) * 0.5, ny_wall, H * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))
    parts.append(make_box("Wall_North_BelowWin", (win_w, T, wz_min), (win_cx, ny_wall, wz_min * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))
    parts.append(make_box("Wall_North_AboveWin", (win_w, T, H - wz_max), (win_cx, ny_wall, wz_max + (H - wz_max) * 0.5), "MAT_Plaster_Wall", bevel=0.0, segments=0, tile_size=9.0))

    # Deep Window Alcove & Playable Walnut Sill (top exact Z = 6.20 UU!)
    alcove_y = -hl - recess * 0.5
    parts.append(make_box("Win_Cheek_L", (0.38, recess, win_h), (wx_min + 0.19, alcove_y, win_cz), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Win_Cheek_R", (0.38, recess, win_h), (wx_max - 0.19, alcove_y, win_cz), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Win_Header", (win_w, recess, 0.38), (win_cx, alcove_y, wz_max - 0.19), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Win_Sill_Perch", (win_w + 1.8, recess + 1.30, 0.46), (win_cx, -hl - recess * 0.5 + 0.52, wz_min - 0.23), "MAT_Wood_Walnut", bevel=0.06, segments=3))
    parts.append(make_box("Win_Sill_Apron", (win_w + 1.2, 0.32, 0.65), (win_cx, -hl + 0.14, wz_min - 0.72), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Win_Casing_L", (0.58, 0.30, win_h + 0.6), (wx_min - 0.18, -hl + 0.10, win_cz), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Win_Casing_R", (0.58, 0.30, win_h + 0.6), (wx_max + 0.18, -hl + 0.10, win_cz), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Win_Casing_Top", (win_w + 1.4, 0.36, 0.64), (win_cx, -hl + 0.10, wz_max + 0.28), "MAT_Wood_Trim", bevel=0.04))

    # Twin-Bay Wooden Mullions
    mul_y = -hl - recess + 0.26
    parts.append(make_box("Win_TwinCenterPost", (0.54, 0.46, win_h), (win_cx, mul_y, win_cz), "MAT_Wood_Walnut", bevel=0.04))
    parts.append(make_box("Win_Mullion_BayL", (0.24, 0.30, win_h), (wx_min + win_w * 0.25, mul_y, win_cz), "MAT_Wood_Walnut", bevel=0.03))
    parts.append(make_box("Win_Mullion_BayR", (0.24, 0.30, win_h), (wx_min + win_w * 0.75, mul_y, win_cz), "MAT_Wood_Walnut", bevel=0.03))
    parts.append(make_box("Win_Mullion_Transom", (win_w, 0.34, 0.30), (win_cx, mul_y, wz_min + win_h * 0.72), "MAT_Wood_Walnut", bevel=0.03))
    parts.append(make_box("Win_Mullion_MidH", (win_w, 0.24, 0.22), (win_cx, mul_y, wz_min + win_h * 0.36), "MAT_Wood_Walnut", bevel=0.03))

    # Curtain Rod + 3 Brass Bracket Anchors (ThreadAnchor_CurtainL/C/R) + Curtain Rings
    rod_z = wz_max + 1.40
    rod_y = -hl + 0.95
    parts.append(make_cylinder("Curtain_Rod", 0.16, win_w + 6.4, (win_cx, rod_y, rod_z), "MAT_V4_DarkIron", verts=24, bevel=0.01, rot_euler=(0, math.radians(90), 0)))
    parts.append(make_uv_sphere("Curtain_Finial_L", (0.30, 0.30, 0.30), (wx_min - 3.25, rod_y, rod_z), "MAT_V4_Brass_Brushed", segments=20, ring_count=12))
    parts.append(make_uv_sphere("Curtain_Finial_R", (0.30, 0.30, 0.30), (wx_max + 3.25, rod_y, rod_z), "MAT_V4_Brass_Brushed", segments=20, ring_count=12))
    for b_idx, bx in enumerate((wx_min - 2.3, win_cx, wx_max + 2.3)):
        parts.append(make_box(f"Curtain_BracketWall_{b_idx}", (0.42, 0.18, 0.95), (bx, -hl + 0.08, rod_z), "MAT_V4_Brass_Brushed", bevel=0.03))
        parts.append(make_cylinder(f"Curtain_BracketArm_{b_idx}", 0.10, 0.95, (bx, -hl + 0.50, rod_z), "MAT_V4_Brass_Brushed", verts=16, rot_euler=(math.radians(90), 0, 0)))
    for r_i in range(6):
        parts.append(make_cylinder(f"Curtain_RingL_{r_i}", 0.24, 0.08, (wx_min - 2.2 + r_i * 0.55, rod_y, rod_z), "MAT_V4_Brass_Brushed", verts=16, rot_euler=(0, math.radians(90), 0)))
        parts.append(make_cylinder(f"Curtain_RingR_{r_i}", 0.24, 0.08, (wx_max + 2.2 - r_i * 0.55, rod_y, rod_z), "MAT_V4_Brass_Brushed", verts=16, rot_euler=(0, math.radians(90), 0)))

    # High Slatted Wall Air-Vent Grate (North-East upper wall: Unity X = +18.0 -> Blender X = -18.0, Z = 20.2)
    vx, vy, vz = -18.0, -hl + 0.14, 20.2
    parts.append(make_box("AirVent_Frame", (4.4, 0.26, 2.8), (vx, vy, vz), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("AirVent_DarkBack", (3.8, 0.12, 2.2), (vx, vy - 0.06, vz), "MAT_V4_DarkIron", bevel=0.01))
    for s in range(6):
        sz = vz - 0.85 + s * 0.34
        parts.append(make_box(f"AirVent_Slat_{s}", (3.7, 0.24, 0.09), (vx, vy + 0.06, sz), "MAT_Wood_Trim", bevel=0.015, rot_euler=(math.radians(22), 0, 0)))

    # Architectural Molding on ALL 4 Walls: Baseboard (1.0 UU), Wainscot Chair-Rail (Y=7.5), Crown (Y=27.1..28.0)
    bb_h, bb_d = 1.00, 0.24
    cr_z, cr_h, cr_d = 7.50, 0.44, 0.20
    cm_z, cm_h, cm_d = H - 0.45, 0.90, 0.42
    for side_name, wx_pos, n_sign in (("West", hw, -1.0), ("East", -hw, +1.0)):
        parts.append(make_box(f"Baseboard_{side_name}", (bb_d, L, bb_h), (wx_pos + n_sign * bb_d * 0.5, 0.0, bb_h * 0.5), "MAT_Wood_Trim", bevel=0.03))
        parts.append(make_box(f"ChairRail_{side_name}", (cr_d, L, cr_h), (wx_pos + n_sign * cr_d * 0.5, 0.0, cr_z), "MAT_Wood_Trim", bevel=0.04))
        parts.append(make_box(f"WainscotBand_{side_name}", (0.10, L, cr_z - bb_h), (wx_pos + n_sign * 0.05, 0.0, bb_h + (cr_z - bb_h) * 0.5), "MAT_Plaster_Wainscot", bevel=0.0, segments=0, tile_size=8.0))
        parts.append(make_box(f"Crown_{side_name}", (cm_d, L, cm_h), (wx_pos + n_sign * cm_d * 0.5, 0.0, cm_z), "MAT_Wood_Trim", bevel=0.05))
    # North trims
    parts.append(make_box("Baseboard_North", (W, bb_d, bb_h), (0.0, -hl + bb_d * 0.5, bb_h * 0.5), "MAT_Wood_Trim", bevel=0.03))
    parts.append(make_box("Crown_North", (W, cm_d, cm_h), (0.0, -hl + cm_d * 0.5, cm_z), "MAT_Wood_Trim", bevel=0.05))
    parts.append(make_box("ChairRail_NorthE", (wx_min + hw, cr_d, cr_h), (-hw + (wx_min + hw) * 0.5, -hl + cr_d * 0.5, cr_z), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("ChairRail_NorthW", (hw - wx_max, cr_d, cr_h), (wx_max + (hw - wx_max) * 0.5, -hl + cr_d * 0.5, cr_z), "MAT_Wood_Trim", bevel=0.04))
    # South trims split cleanly around door casing
    se_w = (dx_min - 0.78) - (-hw)
    sw_w = hw - (dx_max + 0.78)
    parts.append(make_box("Baseboard_SouthE", (se_w, bb_d, bb_h), (-hw + se_w * 0.5, hl - bb_d * 0.5, bb_h * 0.5), "MAT_Wood_Trim", bevel=0.03))
    parts.append(make_box("Baseboard_SouthW", (sw_w, bb_d, bb_h), (dx_max + 0.78 + sw_w * 0.5, hl - bb_d * 0.5, bb_h * 0.5), "MAT_Wood_Trim", bevel=0.03))
    parts.append(make_box("ChairRail_SouthE", (se_w, cr_d, cr_h), (-hw + se_w * 0.5, hl - cr_d * 0.5, cr_z), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("ChairRail_SouthW", (sw_w, cr_d, cr_h), (dx_max + 0.78 + sw_w * 0.5, hl - cr_d * 0.5, cr_z), "MAT_Wood_Trim", bevel=0.04))
    parts.append(make_box("Wainscot_SouthE", (se_w, 0.14, cr_z - bb_h), (-hw + se_w * 0.5, hl - 0.07, bb_h + (cr_z - bb_h) * 0.5), "MAT_Plaster_Wainscot", bevel=0.0, segments=0))
    parts.append(make_box("Wainscot_SouthW", (sw_w, 0.14, cr_z - bb_h), (dx_max + 0.78 + sw_w * 0.5, hl - 0.07, bb_h + (cr_z - bb_h) * 0.5), "MAT_Plaster_Wainscot", bevel=0.0, segments=0))
    parts.append(make_box("Crown_South", (W, cm_d, cm_h), (0.0, hl - cm_d * 0.5, cm_z), "MAT_Wood_Trim", bevel=0.05))

    # High Floating Wall Shelves linking Bookshelf -> Desk -> Air Vent & West Bed Wall!
    # East High Shelf above study desk (Unity X=+28, Z in [+1.5, +15.0] -> Blender X=-28, Y in [-15.0, -1.5], Z=17.4)
    parts.append(make_box("Shelf_East_High", (2.0, 13.5, 0.36), (-hw + 1.0, -8.25, 17.4), "MAT_Wood_Walnut", bevel=0.04))
    for by in (-13.6, -8.25, -2.9):
        parts.append(make_box(f"Shelf_East_Brk_{by}", (1.65, 0.24, 1.15), (-hw + 0.85, by, 16.65), "MAT_V4_DarkIron", bevel=0.02))
    # Cute kid collectibles on East high shelf (connected firmly to shelf top Z=17.58!)
    parts.append(make_box("EShelf_RobotBox", (1.35, 2.5, 1.35), (-hw + 0.95, -11.5, 17.58 + 0.675), "MAT_V4_Cardboard_Kraft", bevel=0.04))
    parts.append(make_cylinder("EShelf_TrophyBase", 0.45, 0.30, (-hw + 0.95, -7.8, 17.58 + 0.15), "MAT_Wood_Walnut", verts=18))
    parts.append(make_cylinder("EShelf_TrophyStem", 0.14, 0.55, (-hw + 0.95, -7.8, 17.58 + 0.55), "MAT_V4_Brass_Brushed", verts=14))
    parts.append(make_cone_frustum("EShelf_TrophyCup", 0.24, 0.48, 0.65, (-hw + 0.95, -7.8, 17.58 + 1.10), "MAT_V4_Brass_Brushed", verts=20))
    for i, bmat in enumerate(("MAT_Book_Indigo", "MAT_Book_Terracotta", "MAT_Book_Mustard" if False else "MAT_Book_Ochre", "MAT_Book_Sage")):
        bh = 1.75 + (i % 2) * 0.30
        parts.extend(make_standing_book(f"EShelf_Bk_{i}", (1.35, 0.48, bh), (-hw + 0.95, -4.8 + i * 0.56, 17.58 + bh * 0.5), bmat, spine_dir=(1, 0, 0)))

    # West High Shelf (Unity X=-28, Z in [+14.5, +22.5] -> Blender X=+28, Y in [-22.5, -14.5], Z=14.6)
    parts.append(make_box("Shelf_West_NW", (1.85, 8.2, 0.34), (hw - 0.92, -18.5, 14.6), "MAT_Wood_Walnut", bevel=0.04))
    for by in (-21.6, -15.4):
        parts.append(make_box(f"Shelf_West_Brk_{by}", (1.50, 0.24, 1.05), (hw - 0.78, by, 13.92), "MAT_V4_DarkIron", bevel=0.02))
    # Toy wooden rocket model & books on West shelf (connected to shelf Z=14.77)
    parts.append(make_cylinder("WShelf_RocketBody", 0.42, 1.45, (hw - 0.92, -16.8, 14.77 + 0.72), "MAT_Wood_PaintedTerracotta", verts=20, bevel=0.02))
    parts.append(make_cone_frustum("WShelf_RocketNose", 0.42, 0.04, 0.72, (hw - 0.92, -16.8, 14.77 + 1.78), "MAT_Wood_Trim", verts=20))
    for fi in range(3):
        ang = fi * (2.0 * math.pi / 3.0)
        parts.append(make_box(f"WShelf_RocketFin_{fi}", (0.38, 0.08, 0.56), (hw - 0.92 + math.cos(ang) * 0.42, -16.8 + math.sin(ang) * 0.42, 14.77 + 0.28), "MAT_Book_Indigo", bevel=0.015, rot_euler=(0, 0, ang)))
    for i, bmat in enumerate(("MAT_Book_Sage", "MAT_Book_Ochre", "MAT_Book_Indigo")):
        bh = 1.65 + (i % 2) * 0.25
        parts.extend(make_standing_book(f"WShelf_Bk_{i}", (1.30, 0.46, bh), (hw - 0.92, -21.2 + i * 0.56, 14.77 + bh * 0.5), bmat, spine_dir=(-1, 0, 0)))

    join_and_export(parts, "ENV_RoomShell_v4", snap_floor_zero=False)


# ---------------------------------------------------------------------------
# 2. ENV_WindowGlass_v4.fbx (Subtle Non-Solid Glass Pane inside North Window)
# ---------------------------------------------------------------------------
def build_window_glass():
    clear_scene()
    parts = [make_box("WindowGlass_Pane", (19.6, 0.06, 13.9), (0.0, 0.0, 0.0), "MAT_V4_WindowGlass", bevel=0.0, segments=0)]
    join_and_export(parts, "ENV_WindowGlass_v4", snap_floor_zero=False)


# ---------------------------------------------------------------------------
# 3. ENV_Curtain_L_v4.fbx & ENV_Curtain_R_v4.fbx (Pivoted at Rod Top for Wind Sway!)
# ---------------------------------------------------------------------------
def build_curtain_panel(asset_name, tie_side):
    clear_scene()
    mesh = bpy.data.meshes.new(asset_name + "_Mesh")
    obj = bpy.data.objects.new(asset_name, mesh)
    bpy.context.collection.objects.link(obj)

    width_x = 3.8
    height_z = 17.6  # Hangs from Z = 0 (rod pivot) down to Z = -17.6 (Y=21.8 -> 4.2 UU)
    nx, nz = 40, 34
    bm = bmesh.new()
    grid = []
    for iz in range(nz + 1):
        vz = iz / nz  # 0 bottom .. 1 top (rod)
        z = -height_z * (1.0 - vz)
        gather = 0.26 * math.exp(-((vz - 0.34) / 0.20) ** 2)
        row = []
        for ix in range(nx + 1):
            ux = ix / nx
            x_rel = (ux - 0.5) * width_x * (1.0 - gather) + tie_side * gather * (width_x * 0.30)
            pleat = 0.36 * math.sin(ux * math.pi * 7.0) * (1.0 - 0.28 * vz)
            sway = 0.16 * math.sin(vz * math.pi * 1.4)
            y = pleat + sway
            row.append(bm.verts.new(Vector((x_rel, y, z))))
        grid.append(row)

    for iz in range(nz):
        for ix in range(nx):
            bm.faces.new((grid[iz][ix], grid[iz][ix + 1], grid[iz + 1][ix + 1], grid[iz + 1][ix]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()

    assign_material(obj, "MAT_Fabric_CurtainLinen")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    sol = obj.modifiers.new(name="Solidify", type="SOLIDIFY")
    sol.thickness = 0.08
    sol.offset = 0.0
    bpy.ops.object.modifier_apply(modifier=sol.name)
    obj.select_set(False)
    finalize_mesh(obj, bevel_width=0.0, bevel_segments=0, smooth=True, tile_size=4.0)
    join_and_export([obj], asset_name, pivot_xyz=(0.0, 0.0, 0.0), snap_floor_zero=False)


# ---------------------------------------------------------------------------
# 4. ENV_PennantBunting_v4.fbx (Overhead Cloth Pennant Flags Strung Across Room!)
# ---------------------------------------------------------------------------
def build_pennant_bunting():
    clear_scene()
    parts = []
    # Two graceful overhead catenary strands anchored near the North curtain rod -> East shelf/wardrobe & West wall!
    # Coordinates in Blender room space (Unity X=-Bx, Unity Y=Bz, Unity Z=-By), then pivoted at top center (0, -14, 21)
    strands = [
        # Strand 1: Right curtain bracket Unity (+9.3, 21.5, +24.8) -> East upper wall Unity (+28.2, 19.6, -4.5)
        (Vector((-9.3, -24.8, 21.5)), Vector((-28.2, +4.5, 19.6)), 3.2, 14),
        # Strand 2: Left curtain bracket Unity (-15.3, 21.5, +24.8) -> West upper wall Unity (-28.2, 20.2, +11.5)
        (Vector((+15.3, -24.8, 21.5)), Vector((+28.2, -11.5, 20.2)), 2.2, 8),
    ]
    flag_mats = [
        "MAT_V4_Bunting_BrickRed",
        "MAT_V4_Bunting_Denim",
        "MAT_V4_Bunting_Mustard",
        "MAT_V4_Bunting_Sage",
        "MAT_V4_Bunting_Cream",
    ]
    pivot = Vector((0.0, -16.0, 21.0))

    for s_idx, (p0, p1, sag, n_flags) in enumerate(strands):
        rope_pts = []
        n_seg = 24
        for i in range(n_seg + 1):
            t = i / n_seg
            pt = p0.lerp(p1, t)
            pt.z -= sag * 4.0 * t * (1.0 - t)
            rope_pts.append(pt)
        parts.append(make_tube_along_points(f"Bunting_Rope_{s_idx}", rope_pts, 0.045, "MAT_Fabric_PillowCream", ring_verts=8))

        span_vec = (p1 - p0)
        span_xy = Vector((span_vec.x, span_vec.y, 0.0)).normalized()
        normal_xy = Vector((-span_xy.y, span_xy.x, 0.0)).normalized()

        for f_i in range(n_flags):
            t = (f_i + 0.65) / (n_flags + 0.30)
            p_top = p0.lerp(p1, t)
            p_top.z -= sag * 4.0 * t * (1.0 - t)
            # Soft triangular cloth pennant with gentle curl!
            fw = 1.15
            fh = 1.65
            mesh = bpy.data.meshes.new(f"Pennant_{s_idx}_{f_i}_Mesh")
            obj = bpy.data.objects.new(f"Pennant_{s_idx}_{f_i}", mesh)
            bpy.context.collection.objects.link(obj)
            bm = bmesh.new()
            v_l = bm.verts.new(p_top - span_xy * (fw * 0.5))
            v_r = bm.verts.new(p_top + span_xy * (fw * 0.5))
            v_ml = bm.verts.new(p_top - span_xy * (fw * 0.26) + normal_xy * 0.09 + Vector((0, 0, -fh * 0.50)))
            v_mr = bm.verts.new(p_top + span_xy * (fw * 0.26) + normal_xy * 0.09 + Vector((0, 0, -fh * 0.50)))
            v_tip = bm.verts.new(p_top + normal_xy * 0.16 + Vector((0, 0, -fh)))
            bm.faces.new((v_l, v_r, v_mr, v_ml))
            bm.faces.new((v_ml, v_mr, v_tip))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            bm.to_mesh(mesh)
            bm.free()

            assign_material(obj, flag_mats[(s_idx * 3 + f_i) % len(flag_mats)])
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            sol = obj.modifiers.new(name="Solidify", type="SOLIDIFY")
            sol.thickness = 0.045
            sol.offset = 0.0
            bpy.ops.object.modifier_apply(modifier=sol.name)
            obj.select_set(False)
            finalize_mesh(obj, bevel_width=0.0, bevel_segments=0, smooth=True, tile_size=2.5)
            parts.append(obj)

    join_and_export(parts, "ENV_PennantBunting_v4", pivot_xyz=tuple(pivot), snap_floor_zero=False)


# ---------------------------------------------------------------------------
# 5. ENV_WindowVista_v4.fbx & ENV_WindowTreeBranch_v4.fbx (Ghibli Outside Vista!)
# ---------------------------------------------------------------------------
def build_window_vista():
    clear_scene()
    parts = []
    # Positioned at Unity (0, 0, 0); outside North window means Unity Z > +28 -> Blender Y < -28!
    # 1. Curved Cyclorama Sky Backdrop Arc spanning widely behind North window (Blender Y ~ -58..-66)
    mesh = bpy.data.meshes.new("Vista_SkyArc_Mesh")
    sky_obj = bpy.data.objects.new("Vista_SkyArc", mesh)
    bpy.context.collection.objects.link(sky_obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    nu, nv = 32, 16
    grid = []
    for iv in range(nv + 1):
        v = iv / nv
        z = -4.0 + v * 58.0
        row = []
        for iu in range(nu + 1):
            u = iu / nu
            ang = math.radians(-58.0 + u * 116.0)
            r = 56.0
            x = 3.0 + math.sin(ang) * r
            y = -14.0 - math.cos(ang) * r
            row.append(bm.verts.new(Vector((x, y, z))))
        grid.append(row)
    for iv in range(nv):
        for iu in range(nu):
            f = bm.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))
            for lp, uv in zip(f.loops, [(iu / nu, iv / nv), ((iu + 1) / nu, iv / nv), ((iu + 1) / nu, (iv + 1) / nv), (iu / nu, (iv + 1) / nv)]):
                lp[uv_layer].uv = uv
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    assign_material(sky_obj, "MAT_V4_Vista_Sky")
    sky_obj.data.polygons.foreach_set("use_smooth", [True] * len(sky_obj.data.polygons))
    parts.append(sky_obj)

    # 2. Soft Rolling Ghibli Distant Hills (Blender Y ~ -52..-58)
    for idx, (hx, hy, rx, ry, rz) in enumerate((
        (-16.0, -56.0, 26.0, 8.0, 14.0),
        (+12.0, -58.0, 30.0, 9.0, 16.5),
        (+34.0, -54.0, 22.0, 8.0, 12.5),
    )):
        parts.append(make_uv_sphere(f"Vista_Hill_{idx}", (rx, ry, rz), (hx, hy, 2.0), "MAT_V4_Vista_Hills", segments=22, ring_count=10))

    # 3. Cozy Neighborhood Houses & Pitched Tile Rooftops Silhouettes (Blender Y ~ -40..-50)
    houses = [
        (-14.5, -43.0, 11.5, 8.5, 9.5, 4.2, "MAT_V4_Vista_RoofTerracotta", 6.0),
        (-2.5,  -46.5, 13.0, 9.0, 10.2, 4.8, "MAT_V4_Vista_RoofSlate", -4.0),
        (+11.5, -42.5, 11.0, 8.5, 9.0, 4.4, "MAT_V4_Vista_RoofTerracotta", 3.0),
        (+23.0, -45.5, 12.0, 8.0, 10.8, 4.6, "MAT_V4_Vista_RoofSlate", -7.0),
    ]
    for idx, (hx, hy, hw_x, hd_y, wall_h, roof_h, roof_mat, yaw_d) in enumerate(houses):
        rot = (0.0, 0.0, math.radians(yaw_d))
        parts.append(make_box(f"Vista_HouseBody_{idx}", (hw_x, hd_y, wall_h), (hx, hy, wall_h * 0.5), "MAT_V4_Vista_HouseWall", bevel=0.05, segments=1, rot_euler=rot))
        # Pitched gable roof wedge
        rmesh = bpy.data.meshes.new(f"Vista_Roof_{idx}_Mesh")
        robj = bpy.data.objects.new(f"Vista_Roof_{idx}", rmesh)
        bpy.context.collection.objects.link(robj)
        bm = bmesh.new()
        oh = 0.65
        rx0, rx1 = -hw_x * 0.5 - oh, hw_x * 0.5 + oh
        ry0, ry1 = -hd_y * 0.5 - oh, hd_y * 0.5 + oh
        v0 = bm.verts.new(Vector((rx0, ry0, 0.0)))
        v1 = bm.verts.new(Vector((rx1, ry0, 0.0)))
        v2 = bm.verts.new(Vector((rx1, ry1, 0.0)))
        v3 = bm.verts.new(Vector((rx0, ry1, 0.0)))
        vr0 = bm.verts.new(Vector((rx0, 0.0, roof_h)))
        vr1 = bm.verts.new(Vector((rx1, 0.0, roof_h)))
        bm.faces.new((v0, v1, vr1, vr0))
        bm.faces.new((v2, v3, vr0, vr1))
        bm.faces.new((v0, vr0, v3))
        bm.faces.new((v1, v2, vr1))
        bm.faces.new((v3, v2, v1, v0))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(rmesh)
        bm.free()
        robj.location = Vector((hx, hy, wall_h - 0.1))
        robj.rotation_euler = rot
        assign_material(robj, roof_mat)
        finalize_mesh(robj, bevel_width=0.04, bevel_segments=1, smooth=False, tile_size=6.0)
        parts.append(robj)
        # Chimney + tiny glowing evening window squares
        parts.append(make_box(f"Vista_Chimney_{idx}", (1.3, 1.3, 3.2), (hx + hw_x * 0.26, hy + 0.4, wall_h + roof_h * 0.55), "MAT_V4_Vista_HouseWall", bevel=0.04, segments=1, rot_euler=rot))
        parts.append(make_box(f"Vista_WinGlow_{idx}", (1.8, 0.25, 2.2), (hx - 1.5, hy + hd_y * 0.5 + 0.08, wall_h - 2.6), "MAT_Lamp_ShadeWarm", bevel=0.0, segments=0, rot_euler=rot))

    # 4. Neighborhood Wooden Utility Poles & Graceful Catenary Power Lines!
    pole_a = Vector((-19.5, -36.5, 0.0))
    pole_b = Vector((+22.5, -38.0, 0.0))
    for p_idx, pp in enumerate((pole_a, pole_b)):
        parts.append(make_cylinder(f"Vista_Pole_{p_idx}", 0.36, 20.5, (pp.x, pp.y, 10.25), "MAT_Wood_Walnut", verts=14, bevel=0.02))
        parts.append(make_box(f"Vista_CrossArm1_{p_idx}", (3.4, 0.34, 0.34), (pp.x, pp.y, 18.6), "MAT_Wood_Walnut", bevel=0.03))
        parts.append(make_box(f"Vista_CrossArm2_{p_idx}", (2.6, 0.30, 0.30), (pp.x, pp.y, 16.8), "MAT_Wood_Walnut", bevel=0.03))
    for w_i, (off_x, z_h, sag) in enumerate(((-1.3, 18.6, 2.6), (+1.3, 18.6, 2.9), (0.0, 16.8, 2.4))):
        pts = []
        pa = Vector((pole_a.x + off_x, pole_a.y, z_h))
        pb = Vector((pole_b.x + off_x, pole_b.y, z_h))
        for k in range(19):
            t = k / 18.0
            pt = pa.lerp(pb, t)
            pt.z -= sag * 4.0 * t * (1.0 - t)
            pts.append(pt)
        parts.append(make_tube_along_points(f"Vista_PowerLine_{w_i}", pts, 0.048, "MAT_V4_DarkIron", ring_verts=6))

    join_and_export(parts, "ENV_WindowVista_v4", snap_floor_zero=False)


def build_window_tree_branch():
    clear_scene()
    parts = []
    # Natural branching Ghibli silhouette tree outside West-North window corner (matte organic leafy sprigs, zero plastic eggs!)
    main_bough = [
        (0.0, 0.0, 0.0),
        (-3.2, 0.4, 0.6),
        (-6.8, 0.8, 0.2),
        (-10.4, 1.0, -0.5),
        (-13.4, 0.9, -1.2),
    ]
    parts.append(make_tube_along_points("Tree_MainBough", main_bough, 0.26, "MAT_Wood_Walnut", ring_verts=10))
    twigs = [
        [(-2.8, 0.3, 0.5), (-4.8, -0.2, 2.3), (-7.6, -0.5, 3.3)],
        [(-6.4, 0.7, 0.3), (-8.4, 1.3, -1.7), (-10.8, 1.6, -2.7)],
        [(-5.2, 0.5, 0.4), (-7.5, -0.4, -1.3), (-9.6, -0.8, -2.2)],
        [(-9.2, 0.9, -0.2), (-11.0, 0.2, 1.5), (-12.8, -0.2, 2.0)],
        [(-1.8, 0.2, 0.3), (-3.4, 0.8, -1.5), (-5.2, 1.0, -2.2)],
    ]
    for ti, tpts in enumerate(twigs):
        parts.append(make_tube_along_points(f"Tree_Twig_{ti}", tpts, 0.12, "MAT_Wood_Walnut", ring_verts=8))

    # Crisp layered botanical leaf fans (flat sculpted diamond/ovate leaf blades, NOT smooth balloons!)
    centers = [
        (-4.5, -0.1, 2.1), (-6.4, -0.4, 2.9), (-7.9, -0.5, 3.3),
        (-6.2, 0.8, 0.4), (-8.5, 1.1, -0.3), (-11.2, 0.9, -0.8), (-13.2, 0.9, -1.2),
        (-8.2, 1.3, -1.6), (-10.6, 1.6, -2.6),
        (-7.4, -0.4, -1.3), (-9.5, -0.8, -2.1),
        (-10.8, 0.3, 1.3), (-12.5, -0.1, 1.9),
        (-3.5, 0.7, -1.4), (-5.0, 0.9, -2.1),
    ]
    for ci, (cx, cy, cz) in enumerate(centers):
        for li in range(7):
            ang = li * (2.0 * math.pi / 7.0) + ci * 0.7
            dist = 0.55 + (li % 3) * 0.38
            lx = cx + math.cos(ang) * dist
            ly = cy + math.sin(ang) * 0.45
            lz = cz + math.sin(ang) * dist * 0.72
            mat = "MAT_V4_Vista_Leaves" if (ci + li) % 2 == 0 else "MAT_V4_Vista_LeavesLight"
            parts.append(make_sculpted_cushion(
                f"Tree_Leaf_{ci}_{li}",
                (1.55, 0.34, 0.82),
                (lx, ly, lz),
                mat,
                seg_x=6,
                seg_y=5,
                puff=0.10,
                pinch=0.28,
                rot_euler=(math.radians((li * 29) % 50 - 25), math.radians((ci * 37 + li * 43) % 70 - 35), ang),
                tile_size=2.0,
            ))

    join_and_export(parts, "ENV_WindowTreeBranch_v4", pivot_xyz=(0.0, 0.0, 0.0), snap_floor_zero=False)


# ---------------------------------------------------------------------------
# 6. ENV_Rug_CityRoad_v4.fbx (18.0 x 14.0 x 0.045 UU City Road-Map Play Rug!)
# ---------------------------------------------------------------------------
def build_city_road_rug():
    clear_scene()
    parts = []
    W, L, H = 18.0, 14.0, 0.045
    # Low beveled woven slab mapped 0..1 planar to tex_rug_cityroad_v4.png!
    parts.append(make_box("Rug_CityRoad_Main", (W, L, H), (0.0, 0.0, H * 0.5), "MAT_V4_Rug_CityRoad", bevel=0.020, segments=3, planar_uv={"axis": "Z", "flip_u": True, "flip_v": True}))
    # Tightly stitched woven binding lip around all 4 edges (connected flush, 0.00 UU gap!)
    border_t = 0.20
    parts.append(make_box("Rug_Trim_N", (W + 0.08, border_t, H * 0.92), (0.0, -L * 0.5, H * 0.46), "MAT_Fabric_BeanbagSlate", bevel=0.018, segments=2))
    parts.append(make_box("Rug_Trim_S", (W + 0.08, border_t, H * 0.92), (0.0, +L * 0.5, H * 0.46), "MAT_Fabric_BeanbagSlate", bevel=0.018, segments=2))
    parts.append(make_box("Rug_Trim_W", (border_t, L + 0.08, H * 0.92), (+W * 0.5, 0.0, H * 0.46), "MAT_Fabric_BeanbagSlate", bevel=0.018, segments=2))
    parts.append(make_box("Rug_Trim_E", (border_t, L + 0.08, H * 0.92), (-W * 0.5, 0.0, H * 0.46), "MAT_Fabric_BeanbagSlate", bevel=0.018, segments=2))

    join_and_export(parts, "ENV_Rug_CityRoad_v4")


# ---------------------------------------------------------------------------
# 7. ENV_Bed_v4.fbx (18.5 x 13.5 UU Boy's Slatted Bed, Star-Cloud Quilt, Bolster!)
#    STRICT: Top Y = 4.35 UU, Under-Bed Clearance = 2.05 UU, ZERO Floating Slats!
# ---------------------------------------------------------------------------
def build_boys_bed():
    clear_scene()
    parts = []
    # Headboard at Blender +X (= Unity -X West wall).
    L, W = 18.5, 13.5
    leg_s = 0.88
    under_h = 2.05
    rail_h = 0.78  # Z = 2.05 .. 2.83

    lx = L * 0.5 - leg_s * 0.5 - 0.14
    ly = W * 0.5 - leg_s * 0.5 - 0.14

    # 4 Sturdy Beveled Bed Legs (all grounded strictly at Z = 0.0)
    parts.append(make_box("Bed_Leg_FootL", (leg_s, leg_s, 4.15), (-lx, -ly, 2.075), "MAT_Wood_Walnut", bevel=0.07, segments=3))
    parts.append(make_box("Bed_Leg_FootR", (leg_s, leg_s, 4.15), (-lx, +ly, 2.075), "MAT_Wood_Walnut", bevel=0.07, segments=3))
    parts.append(make_box("Bed_Leg_HeadL", (leg_s, leg_s, 10.40), (+lx, -ly, 5.20), "MAT_Wood_Walnut", bevel=0.07, segments=3))
    parts.append(make_box("Bed_Leg_HeadR", (leg_s, leg_s, 10.40), (+lx, +ly, 5.20), "MAT_Wood_Walnut", bevel=0.07, segments=3))

    # Bed Frame Side & End Rails (span solidly into legs, bottom strictly at Z = 2.05 UU!)
    parts.append(make_box("Bed_Rail_N", (L - 0.32, 0.52, rail_h), (0.0, -W * 0.5 + 0.30, under_h + rail_h * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("Bed_Rail_S", (L - 0.32, 0.52, rail_h), (0.0, +W * 0.5 - 0.30, under_h + rail_h * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("Bed_Rail_Foot", (0.54, W - 0.32, rail_h + 0.85), (-L * 0.5 + 0.32, 0.0, under_h + (rail_h + 0.85) * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("Bed_Rail_Head", (0.54, W - 0.32, rail_h), (+L * 0.5 - 0.32, 0.0, under_h + rail_h * 0.5), "MAT_Wood_Walnut", bevel=0.05))

    # Wooden Slats TIGHTLY CONNECTED into N/S side rails (span W - 0.45 so they overlap rails by 0.08 UU -> 0.000 UU gap!)
    for i in range(11):
        sx = -L * 0.5 + 1.4 + i * ((L - 2.8) / 10.0)
        parts.append(make_box(f"Bed_Slat_{i}", (0.76, W - 0.45, 0.24), (sx, 0.0, under_h + 0.26), "MAT_Wood_LightOak", bevel=0.025))

    # Boy's Headboard with Built-In Shelf Cubby (all touching!)
    hb_x = +lx - 0.24
    parts.append(make_box("Headboard_BackPanel", (0.34, W - 0.32, 6.1), (+lx + 0.24, 0.0, 7.35), "MAT_Wood_LightOak", bevel=0.03))
    parts.append(make_box("Headboard_TopCap", (1.68, W + 0.32, 0.54), (hb_x, 0.0, 10.25), "MAT_Wood_Walnut", bevel=0.07, segments=3))
    parts.append(make_box("Headboard_ShelfBot", (1.50, W - 0.60, 0.36), (hb_x, 0.0, 7.15), "MAT_Wood_Walnut", bevel=0.04))
    for dy in (-2.2, +2.2):
        parts.append(make_box(f"Headboard_Div_{dy}", (1.38, 0.32, 2.95), (hb_x, dy, 8.65), "MAT_Wood_Walnut", bevel=0.03))
    # Lower headboard slats anchored solidly between Bed_Rail_Head and Headboard_ShelfBot
    for i in range(9):
        sy = -W * 0.5 + 1.3 + i * ((W - 2.6) / 8.0)
        parts.append(make_box(f"Headboard_Slat_{i}", (0.30, 0.85, 4.45), (+lx - 0.05, sy, 4.95), "MAT_Wood_LightOak", bevel=0.03))
    # Headboard shelf boy keepsakes (firmly resting on Headboard_ShelfBot Z = 7.33!)
    for i, bmat in enumerate(("MAT_Book_Indigo", "MAT_Book_Terracotta", "MAT_Book_Ochre")):
        bh = 1.45 + i * 0.14
        parts.extend(make_standing_book(f"Cubby_Book_{i}", (1.05, 0.38, bh), (hb_x - 0.06, -4.6 + i * 0.42, 7.33 + bh * 0.5), bmat, spine_dir=(-1, 0, 0)))
    # Mini wooden robot buddy silhouette sitting on headboard shelf!
    parts.append(make_box("Cubby_BotTorso", (0.55, 0.72, 0.82), (hb_x - 0.05, +0.3, 7.33 + 0.66), "MAT_Wood_PaintedSage", bevel=0.04))
    parts.append(make_box("Cubby_BotLegL", (0.26, 0.24, 0.30), (hb_x - 0.05, +0.10, 7.33 + 0.15), "MAT_V4_DarkIron", bevel=0.02))
    parts.append(make_box("Cubby_BotLegR", (0.26, 0.24, 0.30), (hb_x - 0.05, +0.50, 7.33 + 0.15), "MAT_V4_DarkIron", bevel=0.02))
    parts.append(make_box("Cubby_BotHead", (0.48, 0.56, 0.48), (hb_x - 0.05, +0.3, 7.33 + 1.28), "MAT_Wood_PaintedMustard", bevel=0.04))

    # Thick Quilted Mattress (bottom overlaps slats at Z=2.48 -> top exact Z = 4.35 UU!)
    parts.append(make_box("Bed_Mattress", (L - 2.0, W - 0.90, 1.87), (-0.42, 0.0, 2.48 + 0.935), "MAT_Fabric_Mattress", bevel=0.28, segments=4, tile_size=4.5))

    # Rumpled Subdivided Star-Cloud Patchwork Quilt (mapped planar 0..1 to tex_quilt_starcloud_v4.png!)
    # Drapes smoothly over South, North & Foot sides while stopping strictly >= Z = 2.38 UU (cavern wide open!)
    mesh = bpy.data.meshes.new("Bed_StarCloudQuilt_Mesh")
    q_obj = bpy.data.objects.new("Bed_StarCloudQuilt", mesh)
    bpy.context.collection.objects.link(q_obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    qx, qy = 52, 48
    q_x_min, q_x_max = -9.15, +2.65
    q_y_half = W * 0.5 - 0.22
    grid = []
    for iy in range(qy + 1):
        vy = iy / qy  # 0 (North drape) .. 1 (South drape)
        row = []
        for ix in range(qx + 1):
            vx = ix / qx  # 0 (Foot) .. 1 (Head cuff)
            # Top region: vy in [0.16, 0.84], Side drapes: vy < 0.16 or vy > 0.84
            if vy < 0.16:
                t_drape = (0.16 - vy) / 0.16  # 0 at top edge .. 1 at bottom hem
                y = -q_y_half - 0.22 * math.sin(t_drape * math.pi * 0.5) - 0.08 * math.sin(vx * 11.0) * t_drape
                z = 4.44 - t_drape * 1.98 + 0.04 * math.sin(vx * 9.0) * t_drape
            elif vy > 0.84:
                t_drape = (vy - 0.84) / 0.16
                y = +q_y_half + 0.22 * math.sin(t_drape * math.pi * 0.5) + 0.10 * math.sin(vx * 10.0 + 1.2) * t_drape
                z = 4.44 - t_drape * 1.95 + 0.05 * math.cos(vx * 8.0) * t_drape
            else:
                v_top = (vy - 0.16) / 0.68
                y = (v_top - 0.5) * (q_y_half * 2.0)
                puff = 0.032 * math.sin(vx * math.pi * 6.0) * math.sin(v_top * math.pi * 5.0)
                rumple = 0.045 * math.sin(vx * 7.5 + v_top * 4.2) + 0.025 * math.cos(vx * 13.0 - v_top * 6.0)
                z = 4.44 + puff + rumple

            x = q_x_min + vx * (q_x_max - q_x_min)
            # Slight lived-in diagonal pull-back near top-South corner
            if vx > 0.80 and vy > 0.65:
                x -= 0.55 * ((vx - 0.80) / 0.20) * ((vy - 0.65) / 0.35)
            row.append(bm.verts.new(Vector((x, y, z))))
        grid.append(row)

    for iy in range(qy):
        for ix in range(qx):
            f = bm.faces.new((grid[iy][ix], grid[iy][ix + 1], grid[iy + 1][ix + 1], grid[iy + 1][ix]))
            uvs = [
                (ix / qx, iy / qy),
                ((ix + 1) / qx, iy / qy),
                ((ix + 1) / qx, (iy + 1) / qy),
                (ix / qx, (iy + 1) / qy),
            ]
            for lp, uv in zip(f.loops, uvs):
                lp[uv_layer].uv = uv

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    assign_material(q_obj, "MAT_V4_Quilt_StarCloud")
    bpy.context.view_layer.objects.active = q_obj
    q_obj.select_set(True)
    sol = q_obj.modifiers.new(name="Solidify", type="SOLIDIFY")
    sol.thickness = 0.14
    sol.offset = -1.0
    bpy.ops.object.modifier_apply(modifier=sol.name)
    q_obj.select_set(False)
    q_obj.data.polygons.foreach_set("use_smooth", [True] * len(q_obj.data.polygons))
    parts.append(q_obj)

    # Folded Cream Blanket Cuff + Battered Plump Bolster Pillow (touches mattress cleanly!)
    parts.append(make_sculpted_cushion("Bed_QuiltCuff", (1.65, W - 0.65, 0.44), (+2.55, -0.15, 4.45), "MAT_Fabric_PillowCream", seg_x=14, seg_y=12, puff=0.14, rot_euler=(0, 0, math.radians(-3))))
    # Plump battered cylindrical bolster (classic Southeast Asian / Indonesian guling!)
    parts.append(make_cylinder("Bed_Bolster", 0.72, 5.2, (+4.85, +2.2, 4.82), "MAT_Fabric_BeanbagSlate", verts=26, bevel=0.26, segments=4, rot_euler=(math.radians(90), 0, math.radians(14))))
    # Classic sleeping pillow beside where CC0_Pillow_Throw will rest
    parts.append(make_sculpted_cushion("Bed_SleepPillow", (3.2, 4.9, 1.15), (+5.95, +2.9, 4.80), "MAT_Fabric_PillowCream", seg_x=16, seg_y=12, puff=0.24, rot_euler=(0, math.radians(-10), math.radians(-8))))

    join_and_export(parts, "ENV_Bed_v4")


# ---------------------------------------------------------------------------
# 8. ENV_UnderBedFort_v4.fbx (Under-Bed Cardboard Fort: MARKAS RAHASIA!)
#    Leaves East (+X), South (-Z), AND North (+Z) center arches WIDE OPEN (2.00 UU)!
# ---------------------------------------------------------------------------
def build_underbed_fort():
    clear_scene()
    parts = []
    # Authored in Bed local coords (Bed center = (0,0,0); Blender -X = Unity +X East; Blender +Y = Unity -Z South).
    # Bed legs sit at (+/-8.67, +/-6.17). Stay strictly inside Z in [0.0, 2.02] and clear of legs!

    # 1. Corrugated Cardboard Floor Mats (flat 0.032 UU walkable base inside fort!)
    parts.append(make_box("Fort_FloorMat1", (6.8, 5.2, 0.032), (+1.4, -0.8, 0.016), "MAT_V4_Cardboard_Kraft", bevel=0.01, segments=1, rot_euler=(0, 0, math.radians(3))))
    parts.append(make_box("Fort_FloorMat2", (5.2, 4.2, 0.028), (-2.6, +1.2, 0.014), "MAT_V4_Cardboard_Kraft", bevel=0.01, segments=1, rot_euler=(0, 0, math.radians(-5))))

    # 2. East Cut-Out Cardboard Fort Facade (Blender X = -8.45, leaving center Y in [-2.6, +2.6] WIDE OPEN 5.2 UU arch!)
    # Left & Right cardboard flank flaps with masking tape strips holding them to bed apron
    parts.append(make_box("Fort_EastFlap_N", (0.14, 3.0, 1.98), (-8.40, -4.25, 0.99), "MAT_V4_Cardboard_Kraft", bevel=0.02, segments=1, rot_euler=(0, math.radians(3), math.radians(-6))))
    parts.append(make_box("Fort_EastFlap_S", (0.14, 2.8, 1.98), (-8.40, +4.15, 0.99), "MAT_V4_Cardboard_Kraft", bevel=0.02, segments=1, rot_euler=(0, math.radians(-2), math.radians(8))))
    # Slightly torn/bent side seam flap (StitchPoint_FortFlap target for Phase 4B-3 Seam-Stitching!)
    parts.append(make_box("Fort_TornSeamFlap", (0.12, 1.35, 1.45), (-8.15, +2.92, 0.74), "MAT_V4_Cardboard_Kraft", bevel=0.02, segments=1, rot_euler=(math.radians(5), math.radians(-8), math.radians(24))))
    # Masking tape pieces holding cardboard flaps up
    parts.append(make_box("Fort_Tape1", (0.20, 0.95, 0.24), (-8.46, -4.25, 1.90), "MAT_Wood_Trim", bevel=0.005, rot_euler=(math.radians(8), 0, math.radians(-6))))
    parts.append(make_box("Fort_Tape2", (0.20, 0.95, 0.24), (-8.46, +4.15, 1.90), "MAT_Wood_Trim", bevel=0.005, rot_euler=(math.radians(-6), 0, math.radians(8))))

    # 3. South-East Cardboard Wing & Crooked "MARKAS RAHASIA" Sign (Blender X in [-7.6, -4.4], Y = +6.15 -> leaves South center X in [-3.5, +4.5] 100% OPEN!)
    parts.append(make_box("Fort_SouthWing_E", (3.2, 0.14, 1.96), (-6.15, +6.15, 0.98), "MAT_V4_Cardboard_Kraft", bevel=0.02, segments=1, rot_euler=(math.radians(-3), 0, math.radians(4))))
    # Crooked "MARKAS RAHASIA" corrugated sign taped slightly askew (-4.2 deg) cleanly in front of Fort_SouthWing_E (zero Z-fighting!)
    parts.append(make_box(
        "Fort_Sign_MarkasRahasia",
        (2.58, 0.08, 1.32),
        (-5.90, +6.36, 1.08),
        "MAT_V4_Sign_SecretBase",
        bevel=0.012,
        segments=1,
        rot_euler=(math.radians(-3), math.radians(-4.2), math.radians(4)),
        planar_uv={"axis": "Y", "flip_u": True, "flip_v": False},
    ))
    # Masking tape bridges connecting the sign cleanly onto Fort_SouthWing_E (0.000 UU detached islands!)
    parts.append(make_box("Fort_SignTape_L", (0.48, 0.24, 0.18), (-6.85, +6.27, 1.66), "MAT_Wood_Trim", bevel=0.005, rot_euler=(math.radians(-3), math.radians(14), math.radians(4))))
    parts.append(make_box("Fort_SignTape_R", (0.48, 0.24, 0.18), (-4.95, +6.27, 1.54), "MAT_Wood_Trim", bevel=0.005, rot_euler=(math.radians(-3), math.radians(-16), math.radians(4))))

    # 4. Cozy Interior Fort Furnishing (tucked cleanly along West headboard interior X in [+4.8, +7.6] so center stays wide open!)
    # Foam Cushion & Mini Pillow (QuietMoment_FortCorner!)
    parts.append(make_sculpted_cushion("Fort_FoamCushion", (2.9, 3.4, 0.44), (+5.6, +2.4, 0.22), "MAT_Fabric_ThrowTerracotta", seg_x=14, seg_y=12, puff=0.20, rot_euler=(0, 0, math.radians(12))))
    parts.append(make_sculpted_cushion("Fort_MiniPillow", (1.3, 1.9, 0.34), (+6.3, +2.7, 0.52), "MAT_Fabric_PillowCream", seg_x=12, seg_y=10, puff=0.20, rot_euler=(0, math.radians(-8), math.radians(-16))))

    # Mini Wooden Scrap Crate (West-North interior pocket)
    cx, cy = +6.6, -2.5
    parts.append(make_box("Fort_Crate_Bot", (1.8, 2.5, 0.16), (cx, cy, 0.08), "MAT_Wood_LightOak", bevel=0.02))
    parts.append(make_box("Fort_Crate_Top", (1.8, 2.5, 0.16), (cx, cy, 1.48), "MAT_Wood_LightOak", bevel=0.02))
    parts.append(make_box("Fort_Crate_Mid", (1.7, 2.3, 0.14), (cx, cy, 0.78), "MAT_Wood_LightOak", bevel=0.02))
    parts.append(make_box("Fort_Crate_SideL", (1.8, 0.16, 1.52), (cx, cy - 1.18, 0.76), "MAT_Wood_Walnut", bevel=0.02))
    parts.append(make_box("Fort_Crate_SideR", (1.8, 0.16, 1.52), (cx, cy + 1.18, 0.76), "MAT_Wood_Walnut", bevel=0.02))
    parts.append(make_box("Fort_Crate_Back", (0.14, 2.5, 1.52), (cx + 0.82, cy, 0.76), "MAT_Wood_Walnut", bevel=0.02))
    for i, bmat in enumerate(("MAT_V4_Brass_Brushed", "MAT_Wood_PaintedTerracotta", "MAT_Wood_PaintedSage")):
        parts.append(make_cylinder(f"Fort_Button_{i}", 0.26, 0.09, (cx - 0.15, cy - 0.55 + i * 0.52, 0.89), bmat, verts=18, bevel=0.02))
    parts.append(make_cylinder("Fort_MiniSpool", 0.24, 0.44, (cx - 0.12, cy + 0.42, 1.78), "MAT_Wood_PaintedMustard", verts=18, bevel=0.02))

    # Stray Cozy Felt Slipper tucked inside South-West edge (clear of South center entry!)
    parts.append(make_sculpted_cushion("Fort_Slipper_Sole", (2.5, 1.22, 0.22), (+5.2, +4.9, 0.11), "MAT_Wood_Walnut", seg_x=10, seg_y=8, puff=0.08, rot_euler=(0, 0, math.radians(-26))))
    parts.append(make_sculpted_cushion("Fort_Slipper_Upper", (1.68, 1.14, 0.58), (+4.8, +5.1, 0.39), "MAT_Fabric_BeanbagSlate", seg_x=12, seg_y=8, puff=0.18, rot_euler=(0, 0, math.radians(-26))))

    # Warm Fairy String Lights draped neatly along inner underside rails (Z ~ 1.84..2.02)
    rail_loops = [
        [(-7.6 + i * (15.2 / 14), +5.95, 2.01 - 0.18 * abs(math.sin(i * math.pi / 3.5))) for i in range(15)],
        [(-8.35, -5.4 + i * (10.8 / 10), 2.01 - 0.17 * abs(math.sin(i * math.pi / 3.3))) for i in range(11)],
    ]
    for l_idx, pts in enumerate(rail_loops):
        parts.append(make_tube_along_points(f"Fort_FairyWire_{l_idx}", pts, 0.022, "MAT_V4_DarkIron", ring_verts=8))
        for b_idx in range(1, len(pts) - 1, 2):
            bp = Vector(pts[b_idx])
            parts.append(make_cylinder(f"Fort_FairySocket_{l_idx}_{b_idx}", 0.045, 0.08, bp + Vector((0, 0, -0.04)), "MAT_V4_Brass_Brushed", verts=10, bevel=0.005))
            parts.append(make_uv_sphere(f"Fort_FairyBulb_{l_idx}_{b_idx}", (0.095, 0.095, 0.115), bp + Vector((0, 0, -0.14)), "MAT_FairyBulb_Emissive", segments=12, ring_count=8))

    join_and_export(parts, "ENV_UnderBedFort_v4")


# ---------------------------------------------------------------------------
# 9. ENV_StudyDesk_v4.fbx (Compact Boy-Scale Study & Robot Desk, Top Exact Y = 4.65!)
# ---------------------------------------------------------------------------
def build_study_desk():
    clear_scene()
    parts = []
    # Local W (X) = 8.8, L (Y) = 16.0, H (Z) = 4.65 UU.
    # Placed at Unity (+24.2, 0, +7.2) -> East wall at Blender X = -4.4, room-facing front at Blender X = +4.4!
    W, L, H = 8.8, 16.0, 4.65
    top_t = 0.36
    leg_h = H - top_t

    # Desktop slab (top exact Z = 4.65 UU) + modest back lip rail
    parts.append(make_box("Desk_Top", (W, L, top_t), (0.0, 0.0, H - top_t * 0.5), "MAT_Wood_Walnut", bevel=0.06, segments=3))
    parts.append(make_box("Desk_ApronBack", (0.28, L - 1.2, 0.72), (-W * 0.5 + 0.45, 0.0, leg_h - 0.36), "MAT_Wood_Walnut", bevel=0.03))
    parts.append(make_box("Desk_ApronFront", (0.26, L - 5.4, 0.48), (+W * 0.5 - 0.52, -1.9, leg_h - 0.24), "MAT_Wood_Walnut", bevel=0.03))

    # Sturdy Connected Legs (North pair + South pedestal feet — 0.00 UU gap into top!)
    for lname, lx, ly in (
        ("Leg_NE", -W * 0.5 + 0.55, -L * 0.5 + 0.55),
        ("Leg_NW", +W * 0.5 - 0.55, -L * 0.5 + 0.55),
    ):
        parts.append(make_box(f"Desk_{lname}", (0.56, 0.56, leg_h), (lx, ly, leg_h * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("Desk_SideRailN", (W - 1.3, 0.34, 0.42), (0.0, -L * 0.5 + 0.55, 1.05), "MAT_Wood_Walnut", bevel=0.03))
    parts.append(make_box("Desk_BackStretcher", (0.34, L - 5.2, 0.40), (-W * 0.5 + 0.55, -1.8, 1.05), "MAT_Wood_Walnut", bevel=0.03))

    # South Drawer Bank (Blender Y in [+3.8, +7.6]) — bottom drawer slightly pulled out for human imperfection!
    ped_h = leg_h - 0.30
    ped_y = +5.75
    parts.append(make_box("Desk_Pedestal", (W - 0.85, 3.8, ped_h), (-0.15, ped_y, 0.30 + ped_h * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(make_box(f"Desk_PedFoot_{sx}_{sy}", (0.44, 0.44, 0.32), (-0.15 + sx * 3.4, ped_y + sy * 1.45, 0.16), "MAT_V4_DarkIron", bevel=0.03))
    for i, zc in enumerate((1.02, 2.18, 3.34)):
        pull_out = 0.42 if i == 0 else 0.0  # Bottom drawer left casually slightly open!
        parts.append(make_box(f"Desk_DrawerFront_{i}", (0.22, 3.24, 0.98), (+W * 0.5 - 0.52 + pull_out, ped_y, zc), "MAT_Wood_LightOak", bevel=0.04))
        if pull_out > 0.01:
            parts.append(make_box(f"Desk_DrawerTray_{i}", (0.65, 3.00, 0.72), (+W * 0.5 - 0.85 + pull_out * 0.5, ped_y, zc - 0.08), "MAT_Wood_LightOak", bevel=0.02))
        parts.append(make_box(f"Desk_DrawerPull_{i}", (0.22, 1.05, 0.16), (+W * 0.5 - 0.34 + pull_out, ped_y, zc), "MAT_V4_Brass_Brushed", bevel=0.03))

    join_and_export(parts, "ENV_StudyDesk_v4")


# ---------------------------------------------------------------------------
# 10. ENV_PowerStrip_v4.fbx (Braided Cable Hugging Baseboard -> Wall Outlet!)
# ---------------------------------------------------------------------------
def build_power_strip():
    clear_scene()
    parts = []
    # Placed at Unity (+28.85, 0.0, +1.5) -> local (0, 0, 2.65) is wall outlet; +X in Blender goes West into room!
    strip_c = Vector((1.65, -2.6, 0.0))
    rot = (0, 0, math.radians(10))
    parts.append(make_box("PowerStrip_Body", (0.76, 2.55, 0.26), strip_c + Vector((0, 0, 0.13)), "MAT_Plaster_Ceiling", bevel=0.05, segments=2, rot_euler=rot))
    for k in range(4):
        parts.append(make_box(f"PowerStrip_Socket_{k}", (0.38, 0.36, 0.08), strip_c + Vector((0.0, -0.78 + k * 0.48, 0.26)), "MAT_V4_DarkIron", bevel=0.015, rot_euler=rot))
    parts.append(make_box("PowerStrip_Switch", (0.24, 0.26, 0.09), strip_c + Vector((0.0, +0.96, 0.26)), "MAT_FairyBulb_Emissive", bevel=0.015, rot_euler=rot))

    # Braided cord from outlet down along baseboard to surge strip & up behind desk!
    cord1 = [
        (0.0, 0.0, 2.55),
        (0.24, 0.0, 2.15),
        (0.32, -0.15, 1.10),
        (0.36, -0.45, 0.10),
        (0.45, -1.25, 0.08),
        (0.95, -2.05, 0.08),
        (1.50, -2.35, 0.12),
    ]
    parts.append(make_tube_along_points("PowerCord_WallToStrip", cord1, 0.068, "MAT_PowerCord_Fabric", ring_verts=12))
    cord2 = [
        (1.65, -3.55, 0.14),
        (1.25, -4.45, 0.08),
        (0.55, -5.20, 0.08),
        (0.45, -5.80, 1.95),
        (0.55, -5.95, 4.45),
    ]
    parts.append(make_tube_along_points("PowerCord_StripToDesk", cord2, 0.056, "MAT_PowerCord_Fabric", ring_verts=12))

    join_and_export(parts, "ENV_PowerStrip_v4")


# ---------------------------------------------------------------------------
# 11. Custom Desk Kid-Story Props (Cutting Mat, Sketchbook, BARANG KEREN Tray, Dimmed Tablet, Kid Mug)
# ---------------------------------------------------------------------------
def build_cutting_mat():
    clear_scene()
    parts = [make_box("CuttingMat_Slab", (4.2, 5.8, 0.036), (0.0, 0.0, 0.018), "MAT_V4_CuttingMat", bevel=0.008, segments=1, planar_uv={"axis": "Z", "flip_u": True, "flip_v": False, "rot_90": True})]
    join_and_export(parts, "PROP_CuttingMat_v4")


def build_sketchbook_open():
    clear_scene()
    parts = []
    W, D = 3.55, 2.55
    parts.append(make_box("Sketchbook_Cover", (W + 0.16, D + 0.16, 0.08), (0.0, 0.0, 0.04), "MAT_Book_Indigo", bevel=0.02, segments=2))
    # Slightly arched open double-page spread mapped 0..1 to tex_sketchbook_open_v4.png!
    mesh = bpy.data.meshes.new("Sketchbook_Pages_Mesh")
    obj = bpy.data.objects.new("Sketchbook_Pages", mesh)
    bpy.context.collection.objects.link(obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    nx, ny = 24, 10
    grid = []
    for iy in range(ny + 1):
        vy = iy / ny
        y = (vy - 0.5) * D
        row = []
        for ix in range(nx + 1):
            vx = ix / nx
            x = (vx - 0.5) * W
            # Gentle open-book page arch with central spine crease!
            dist_c = abs(vx - 0.5) * 2.0
            arch = 0.14 * math.sin(dist_c * math.pi)
            z = 0.09 + 0.05 * dist_c + arch
            row.append(bm.verts.new(Vector((x, y, z))))
        grid.append(row)
    for iy in range(ny):
        for ix in range(nx):
            f = bm.faces.new((grid[iy][ix], grid[iy][ix + 1], grid[iy + 1][ix + 1], grid[iy + 1][ix]))
            for lp, uv in zip(f.loops, [(1.0 - ix / nx, iy / ny), (1.0 - (ix + 1) / nx, iy / ny), (1.0 - (ix + 1) / nx, (iy + 1) / ny), (1.0 - ix / nx, (iy + 1) / ny)]):
                lp[uv_layer].uv = uv
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    assign_material(obj, "MAT_V4_Sketchbook_Open")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    sol = obj.modifiers.new(name="Solidify", type="SOLIDIFY")
    sol.thickness = 0.09
    sol.offset = -1.0
    bpy.ops.object.modifier_apply(modifier=sol.name)
    obj.select_set(False)
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    parts.append(obj)
    # Resting pencil beside spine (touching page!)
    parts.append(make_cylinder("Sketchbook_Pencil", 0.048, 1.95, (+0.45, +0.25, 0.24), "MAT_Wood_PaintedMustard", verts=8, bevel=0.008, rot_euler=(math.radians(90), 0, math.radians(-16))))
    join_and_export(parts, "PROP_SketchbookOpen_v4")


def build_scrap_tray_barang_keren():
    clear_scene()
    parts = []
    # Wooden tray W=2.6 (X), D=3.4 (Y), H=0.52 (Z). All items rest FLUSH on tray bottom Z=0.12 -> 0.000 UU detached islands!
    W, D, H = 2.55, 3.35, 0.54
    wall_t = 0.14
    bot_h = 0.12
    parts.append(make_box("Tray_Bottom", (W, D, bot_h), (0.0, 0.0, bot_h * 0.5), "MAT_Wood_LightOak", bevel=0.02))
    parts.append(make_box("Tray_WallE", (wall_t, D, H), (-W * 0.5 + wall_t * 0.5, 0.0, H * 0.5), "MAT_Wood_Walnut", bevel=0.025))
    parts.append(make_box("Tray_WallW", (wall_t, D, H), (+W * 0.5 - wall_t * 0.5, 0.0, H * 0.5), "MAT_Wood_Walnut", bevel=0.025))
    parts.append(make_box("Tray_WallN", (W - wall_t, wall_t, H), (0.0, -D * 0.5 + wall_t * 0.5, H * 0.5), "MAT_Wood_Walnut", bevel=0.025))
    parts.append(make_box("Tray_WallS", (W - wall_t, wall_t, H), (0.0, +D * 0.5 - wall_t * 0.5, H * 0.5), "MAT_Wood_Walnut", bevel=0.025))
    # Interior divider
    parts.append(make_box("Tray_Divider", (W - 2 * wall_t, 0.10, H * 0.72), (0.0, 0.15, H * 0.36 + 0.06), "MAT_Wood_LightOak", bevel=0.015))
    # Crooked "BARANG KEREN" cardboard sign propped cleanly on the West/front lip facing room (+X in Blender = Unity -X)!
    parts.append(make_box(
        "Tray_Sign_BarangKeren",
        (0.08, 2.25, 0.84),
        (+W * 0.5 + 0.03, 0.0, 0.56),
        "MAT_V4_Sign_CoolJunk",
        bevel=0.01,
        segments=1,
        rot_euler=(math.radians(-4.0), math.radians(8.0), 0.0),
        planar_uv={"axis": "X", "flip_u": False, "flip_v": False},
    ))

    # Tangible Household Scraps resting FLUSH at Z = 0.10..0.12 (touching Tray_Bottom -> 100% connected!)
    # 1. Coiled Pen Springs (helical tube)
    for sp_i, (sx, sy) in enumerate(((-0.55, -0.85), (-0.15, -1.10))):
        spring_pts = []
        for k in range(36):
            ang = k * (math.pi * 2.0 / 6.0)
            spring_pts.append((sx + math.cos(ang) * 0.12, sy + k * 0.024, 0.18 + math.sin(ang) * 0.09))
        parts.append(make_tube_along_points(f"Scrap_Spring_{sp_i}", spring_pts, 0.022, "MAT_V4_Brass_Brushed", ring_verts=6))

    # 2. Crimped Bottle Caps
    parts.append(make_cone_frustum("Scrap_CapRed", 0.30, 0.25, 0.14, (+0.52, -0.95, 0.17), "MAT_Wood_PaintedTerracotta", verts=18))
    parts.append(make_cone_frustum("Scrap_CapBlue", 0.30, 0.25, 0.14, (+0.45, -0.35, 0.17), "MAT_Book_Indigo", verts=18))

    # 3. Brass Paperclip
    clip_pts = [
        (-0.75, +0.55, 0.13), (-0.10, +0.55, 0.13), (0.02, +0.68, 0.13), (0.02, +0.86, 0.13),
        (-0.10, +0.98, 0.13), (-0.82, +0.98, 0.13), (-0.94, +0.85, 0.13), (-0.94, +0.62, 0.13),
        (-0.82, +0.50, 0.13), (-0.25, +0.50, 0.13),
    ]
    parts.append(make_tube_along_points("Scrap_Paperclip", clip_pts, 0.028, "MAT_V4_Brass_Brushed", ring_verts=8))

    # 4. Oversized Buttons
    parts.append(make_cylinder("Scrap_Btn1", 0.28, 0.09, (+0.45, +0.75, 0.155), "MAT_Wood_PaintedMustard", verts=20, bevel=0.02))
    parts.append(make_cylinder("Scrap_Btn2", 0.24, 0.08, (+0.62, +1.15, 0.15), "MAT_Wood_PaintedSage", verts=20, bevel=0.02))

    # 5. Classic U-Shaped Horseshoe Magnet (Red body + silver tips)
    mag_pts = [
        (-0.62, +1.25, 0.18), (-0.18, +1.25, 0.18), (0.00, +1.15, 0.18), (0.06, +0.98, 0.18),
        (0.00, +0.80, 0.18), (-0.18, +0.72, 0.18), (-0.62, +0.72, 0.18),
    ]
    # Place magnet cleanly in North-Center compartment so no overlap with paperclip
    mag_pts = [(x + 0.35, y - 1.45, z) for (x, y, z) in mag_pts]
    parts.append(make_tube_along_points("Scrap_MagnetU", mag_pts, 0.095, "MAT_Wood_PaintedTerracotta", ring_verts=10))
    parts.append(make_box("Scrap_MagnetTip1", (0.20, 0.19, 0.19), (-0.27, -0.20, 0.18), "MAT_V4_DarkIron", bevel=0.02))
    parts.append(make_box("Scrap_MagnetTip2", (0.20, 0.19, 0.19), (-0.27, -0.73, 0.18), "MAT_V4_DarkIron", bevel=0.02))

    join_and_export(parts, "PROP_ScrapTray_BarangKeren_v4")


def build_dimmed_tablet():
    clear_scene()
    parts = []
    # Kid's resting tablet propped gently on a low fold-case stand at ~24 deg, muted dim grey-blue screen!
    W, D, T = 2.65, 1.85, 0.12
    tilt = math.radians(24.0)
    # Protective silicone kid-bumper case + stand touching Z = 0.0!
    parts.append(make_box("Tablet_StandFoot", (1.65, 1.35, 0.10), (0.0, -0.30, 0.05), "MAT_V4_DarkIron", bevel=0.02))
    parts.append(make_box("Tablet_StandBack", (1.50, 0.10, 0.72), (0.0, -0.62, 0.38), "MAT_V4_DarkIron", bevel=0.02, rot_euler=(math.radians(-22), 0, 0)))
    # Tablet chassis resting flush on stand & floor front edge
    parts.append(make_box("Tablet_Chassis", (W, D, T), (0.0, 0.05, 0.44), "MAT_V4_Tablet_Body", bevel=0.05, segments=3, rot_euler=(tilt, 0, 0)))
    # Dimmed muted grey-blue resting screen (subtle poetic story hook, ZERO horror!)
    rot_m = Euler((tilt, 0, 0), "XYZ").to_matrix()
    scr_pos = Vector((0.0, 0.05, 0.44)) + rot_m @ Vector((0.0, 0.0, T * 0.5 + 0.01))
    parts.append(make_box("Tablet_Screen", (W - 0.28, D - 0.26, 0.02), scr_pos, "MAT_V4_Tablet_Screen", bevel=0.0, segments=0, rot_euler=(tilt, 0, 0), planar_uv={"axis": "Z"}))

    join_and_export(parts, "PROP_DimmedTablet_v4")


def build_kid_ceramic_mug():
    clear_scene()
    parts = []
    # Smooth beveled kid ceramic mug (1.05 UU tall) with curved handle, accent stripe & cocoa inside!
    parts.append(make_cylinder("Mug_Base", 0.46, 0.12, (0.0, 0.0, 0.06), "MAT_V4_KidMug_Ceramic", verts=28, bevel=0.03))
    parts.append(make_cone_frustum("Mug_Body", 0.46, 0.50, 1.00, (0.0, 0.0, 0.54), "MAT_V4_KidMug_Ceramic", verts=28, hollow=True, thickness=0.075))
    parts.append(make_cylinder("Mug_StripeBand", 0.505, 0.18, (0.0, 0.0, 0.72), "MAT_Wood_PaintedTerracotta", verts=28, bevel=0.015))
    parts.append(make_cylinder("Mug_Cocoa", 0.43, 0.05, (0.0, 0.0, 0.84), "MAT_Wood_Walnut", verts=24, bevel=0.0))
    handle_pts = []
    for k in range(11):
        ang = math.radians(82.0 - k * 16.4)
        hx = 0.44 + math.cos(ang) * 0.36
        hz = 0.52 + math.sin(ang) * 0.31
        handle_pts.append((hx, 0.0, hz))
    parts.append(make_tube_along_points("Mug_Handle", handle_pts, 0.068, "MAT_V4_KidMug_Ceramic", ring_verts=14))
    join_and_export(parts, "PROP_KidCeramicMug_v4")


# ---------------------------------------------------------------------------
# 12. Wall Graphics (Crooked Taped Posters, Family Drawing, Height Chart, Glow Stickers!)
# ---------------------------------------------------------------------------
def build_taped_poster(asset_name, width_u, height_u, mat_name, tape_tilt=12.0):
    clear_scene()
    parts = []
    # Authored facing Blender +Y (= Unity -Z), centered at (0,0,0) so we can rotate cleanly onto any wall!
    # Subdivided slightly wavy paper sheet (no stiff sterile flatness!)
    mesh = bpy.data.meshes.new(asset_name + "_Sheet_Mesh")
    obj = bpy.data.objects.new(asset_name + "_Sheet", mesh)
    bpy.context.collection.objects.link(obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    nx, nz = 8, 10
    grid = []
    for iz in range(nz + 1):
        vz = iz / nz
        z = (vz - 0.5) * height_u
        row = []
        for ix in range(nx + 1):
            ux = ix / nx
            x = (ux - 0.5) * width_u
            # Gentle curl at bottom-right corner & tiny paper ripple
            corner_curl = 0.09 * (max(0.0, ux - 0.72) / 0.28) ** 2 * (max(0.0, 0.28 - vz) / 0.28) ** 2
            ripple = 0.015 * math.sin(ux * math.pi * 2.0) * math.sin(vz * math.pi * 2.0)
            y = 0.02 + ripple + corner_curl
            row.append(bm.verts.new(Vector((x, y, z))))
        grid.append(row)
    for iz in range(nz):
        for ix in range(nx):
            f = bm.faces.new((grid[iz][ix], grid[iz][ix + 1], grid[iz + 1][ix + 1], grid[iz + 1][ix]))
            for lp, uv in zip(f.loops, [(ix / nx, iz / nz), ((ix + 1) / nx, iz / nz), ((ix + 1) / nx, (iz + 1) / nz), (ix / nx, (iz + 1) / nz)]):
                lp[uv_layer].uv = uv
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    assign_material(obj, mat_name)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    sol = obj.modifiers.new(name="Solidify", type="SOLIDIFY")
    sol.thickness = 0.025
    sol.offset = -1.0
    bpy.ops.object.modifier_apply(modifier=sol.name)
    obj.select_set(False)
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    parts.append(obj)

    # 4 Crooked Masking Tape Corner Strips!
    for idx, (sx, sz, ang) in enumerate(((-1, 1, -38 + tape_tilt), (1, 1, 42 - tape_tilt), (-1, -1, 44), (1, -1, -34))):
        parts.append(make_box(
            f"Tape_{idx}",
            (0.95, 0.024, 0.26),
            (sx * (width_u * 0.46), 0.045, sz * (height_u * 0.47)),
            "MAT_Wood_Trim",
            bevel=0.004,
            segments=1,
            rot_euler=(0, math.radians(ang), 0),
        ))

    join_and_export(parts, asset_name, snap_floor_zero=False)


def build_height_chart_doorframe():
    clear_scene()
    # Vertical strip mapped 0..1 to tex_heightchart_doorframe_v4.png (256x1024 -> aspect 1:4 -> 1.10 x 11.2 UU)
    parts = [make_box(
        "HeightChart_Strip",
        (1.05, 0.04, 11.4),
        (0.0, 0.0, 5.7),
        "MAT_V4_HeightChart",
        bevel=0.008,
        segments=1,
        planar_uv={"axis": "Y", "flip_u": False, "flip_v": False},
    )]
    join_and_export(parts, "HeightChart_Doorframe_v4")


def build_glow_sticker_cluster():
    clear_scene()
    parts = []
    # Atlas quadrants of tex_stickers_glow_v4.png (512x512):
    # Top-left: big star (0.0..0.5, 0.5..1.0)
    # Top-right: crescent moon (0.5..1.0, 0.5..1.0)
    # Bottom-left: Saturn (0.0..0.5, 0.0..0.5)
    # Bottom-right: shooting star + tiny stars (0.5..1.0, 0.0..0.5)
    stickers = [
        ("Glow_Moon",     (-3.8, 0.0, +2.4), 2.1,  11.0, (0.50, 0.50, 1.00, 1.00)),
        ("Glow_BigStar1", (-0.8, 0.0, +3.1), 1.6, -16.0, (0.00, 0.50, 0.50, 1.00)),
        ("Glow_Saturn",   (+2.6, 0.0, +2.1), 2.3,   8.0, (0.00, 0.00, 0.50, 0.50)),
        ("Glow_Shoot",    (+0.4, 0.0, +0.3), 2.4,  -9.0, (0.50, 0.00, 1.00, 0.50)),
        ("Glow_BigStar2", (-4.8, 0.0, -0.4), 1.3,  22.0, (0.00, 0.50, 0.50, 1.00)),
        ("Glow_BigStar3", (+4.5, 0.0, +3.4), 1.4, -24.0, (0.00, 0.50, 0.50, 1.00)),
        ("Glow_BigStar4", (+4.9, 0.0, -0.1), 1.1,  15.0, (0.00, 0.50, 0.50, 1.00)),
    ]
    for name, pos, sz, roll_d, rect in stickers:
        mesh = bpy.data.meshes.new(name + "_Mesh")
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.verify()
        h = sz * 0.5
        v0 = bm.verts.new(Vector((-h, 0.0, -h)))
        v1 = bm.verts.new(Vector((+h, 0.0, -h)))
        v2 = bm.verts.new(Vector((+h, 0.0, +h)))
        v3 = bm.verts.new(Vector((-h, 0.0, +h)))
        f = bm.faces.new((v0, v1, v2, v3))
        u0, v0_uv, u1, v1_uv = rect
        for lp, uv in zip(f.loops, [(u0, v0_uv), (u1, v0_uv), (u1, v1_uv), (u0, v1_uv)]):
            lp[uv_layer].uv = uv
        bm.to_mesh(mesh)
        bm.free()
        obj.location = Vector(pos)
        obj.rotation_euler = (0.0, math.radians(roll_d), 0.0)
        assign_material(obj, "MAT_V4_Stickers_Glow")
        parts.append(obj)

    join_and_export(parts, "GlowSticker_Cluster_v4", snap_floor_zero=False)


# ---------------------------------------------------------------------------
# 13. Floor & Story Props (Comic Face-Down, Ruler Ramp, Xylophone, Biscuit Tin, Sneakers, Cap, Hoodie, Binoculars, Cushion, PushBlock)
# ---------------------------------------------------------------------------
def build_comic_open_facedown():
    clear_scene()
    parts = []
    # Open vintage kid comic left tent-style / face-down on the floor to save a page!
    # Left & right angled halves meeting cleanly at top spine ridge (Z = 0.44 UU), resting at Z = 0.0!
    half_w = 1.68
    depth_y = 2.35
    ridge_z = 0.42
    ang = math.atan2(ridge_z, half_w)
    slab_w = math.hypot(half_w, ridge_z)

    # Outer spread mapped cleanly with tex_comic_spread_v4.png (left half u=0..0.5, right half u=0.5..1.0)
    parts.append(make_box(
        "Comic_LeftWing",
        (slab_w, depth_y, 0.055),
        (-half_w * 0.5, 0.0, ridge_z * 0.5 + 0.025),
        "MAT_V4_Comic_Spread",
        bevel=0.012,
        segments=1,
        rot_euler=(0.0, -ang, 0.0),
        planar_uv={"axis": "Z", "uv_rect": (0.0, 0.0, 0.5, 1.0)},
    ))
    parts.append(make_box(
        "Comic_RightWing",
        (slab_w, depth_y, 0.055),
        (+half_w * 0.5, 0.0, ridge_z * 0.5 + 0.025),
        "MAT_V4_Comic_Spread",
        bevel=0.012,
        segments=1,
        rot_euler=(0.0, +ang, 0.0),
        planar_uv={"axis": "Z", "uv_rect": (0.5, 0.0, 1.0, 1.0)},
    ))
    # Spine bridge + inner white pages peeking slightly under edges
    parts.append(make_cylinder("Comic_Spine", 0.045, depth_y, (0.0, 0.0, ridge_z + 0.02), "MAT_Book_Indigo", verts=12, rot_euler=(math.radians(90), 0, 0)))
    parts.append(make_box("Comic_InnerPagesL", (slab_w * 0.94, depth_y - 0.14, 0.04), (-half_w * 0.48, 0.0, ridge_z * 0.46), "MAT_Book_Pages", bevel=0.008, segments=1, rot_euler=(0.0, -ang * 0.92, 0.0)))
    parts.append(make_box("Comic_InnerPagesR", (slab_w * 0.94, depth_y - 0.14, 0.04), (+half_w * 0.48, 0.0, ridge_z * 0.46), "MAT_Book_Pages", bevel=0.008, segments=1, rot_euler=(0.0, +ang * 0.92, 0.0)))

    join_and_export(parts, "PROP_ComicOpen_v4")


def build_wooden_ruler_ramp():
    clear_scene()
    parts = []
    # 30 cm real-world -> 7.2 UU long beveled wooden school ruler ramp climbing smoothly from Z=0.0 to Z=2.60 UU (slope ~21 deg!)
    ramp_h = 2.58
    run_y = 6.50
    length = math.hypot(run_y, ramp_h)
    ang = math.atan2(ramp_h, run_y)
    W, T = 1.45, 0.12
    parts.append(make_box("Ruler_Board", (W, length, T), (0.0, run_y * 0.5, ramp_h * 0.5), "MAT_Wood_PaintedMustard", bevel=0.025, segments=2, rot_euler=(ang, 0, 0)))
    # Subtle dark ruler tick strips baked into top face (touching board, 0.00 UU gap!)
    rot_m = Euler((ang, 0, 0), "XYZ").to_matrix()
    center = Vector((0.0, run_y * 0.5, ramp_h * 0.5))
    for i in range(13):
        ly = -length * 0.46 + i * (length * 0.92 / 12.0)
        tick_w = 0.48 if i % 2 == 0 else 0.28
        lp = center + rot_m @ Vector((-W * 0.5 + tick_w * 0.5 + 0.06, ly, T * 0.5 + 0.006))
        parts.append(make_box(f"Ruler_Tick_{i}", (tick_w, 0.055, 0.016), lp, "MAT_V4_DarkIron", bevel=0.003, segments=1, rot_euler=(ang, 0, 0)))

    join_and_export(parts, "PROP_WoodenRulerRamp_v4")


def build_toy_xylophone():
    clear_scene()
    parts = []
    # Cozy wooden kid xylophone (4.2 x 2.3 x 0.45 UU) with 8 colorful keys + wooden mallet resting flush on top!
    L = 4.2
    parts.append(make_box("Xylo_RailF", (L, 0.24, 0.26), (0.0, +0.62, 0.13), "MAT_Wood_LightOak", bevel=0.03, rot_euler=(0, 0, math.radians(-5.5))))
    parts.append(make_box("Xylo_RailB", (L, 0.24, 0.26), (0.0, -0.62, 0.13), "MAT_Wood_LightOak", bevel=0.03, rot_euler=(0, 0, math.radians(+5.5))))
    parts.append(make_box("Xylo_EndL", (0.24, 1.85, 0.28), (-L * 0.5 + 0.12, 0.0, 0.14), "MAT_Wood_Walnut", bevel=0.03))
    parts.append(make_box("Xylo_EndR", (0.24, 1.10, 0.28), (+L * 0.5 - 0.12, 0.0, 0.14), "MAT_Wood_Walnut", bevel=0.03))

    key_mats = [
        "MAT_Wood_PaintedTerracotta",
        "MAT_Wood_PaintedMustard",
        "MAT_Wood_PaintedSage",
        "MAT_Book_Indigo",
        "MAT_V4_Bunting_BrickRed",
        "MAT_Wood_PaintedMustard",
        "MAT_Wood_PaintedSage",
        "MAT_V4_Bunting_Denim",
    ]
    for i in range(8):
        t = i / 7.0
        kx = -L * 0.42 + t * (L * 0.84)
        ky_len = 2.15 - t * 0.72
        parts.append(make_box(f"Xylo_Key_{i}", (0.38, ky_len, 0.12), (kx, 0.0, 0.30), key_mats[i], bevel=0.025, segments=2))
        # Brass mounting pins on each key
        parts.append(make_cylinder(f"Xylo_PinA_{i}", 0.045, 0.15, (kx, +ky_len * 0.30, 0.30), "MAT_V4_Brass_Brushed", verts=10, bevel=0.008))
        parts.append(make_cylinder(f"Xylo_PinB_{i}", 0.045, 0.15, (kx, -ky_len * 0.30, 0.30), "MAT_V4_Brass_Brushed", verts=10, bevel=0.008))

    # Wooden mallet resting diagonally across keys (touching at Z = 0.41 -> 0.00 UU gap!)
    parts.append(make_cylinder("Xylo_MalletStick", 0.055, 2.35, (0.2, 0.05, 0.41), "MAT_Wood_LightOak", verts=12, bevel=0.01, rot_euler=(math.radians(90), 0, math.radians(62))))
    parts.append(make_uv_sphere("Xylo_MalletBall", (0.19, 0.19, 0.19), (-0.82, -0.50, 0.48), "MAT_Wood_PaintedTerracotta", segments=16, ring_count=12))

    join_and_export(parts, "PROP_ToyXylophone_v4")


def build_biscuit_tin():
    clear_scene()
    parts = []
    # Nostalgic round metal/painted blue & cream biscuit tin (2.15 dia x 1.25 tall) with slightly crooked lid!
    parts.append(make_cylinder("Tin_Body", 1.05, 1.08, (0.0, 0.0, 0.54), "MAT_Book_Indigo", verts=32, bevel=0.04))
    parts.append(make_cylinder("Tin_Band", 1.065, 0.38, (0.0, 0.0, 0.54), "MAT_Fabric_PillowCream", verts=32, bevel=0.01))
    parts.append(make_cylinder("Tin_Lid", 1.11, 0.24, (0.04, -0.03, 1.12), "MAT_Wood_PaintedMustard", verts=32, bevel=0.04, rot_euler=(math.radians(2.5), math.radians(-2.0), 0)))
    parts.append(make_cylinder("Tin_LidMedallion", 0.62, 0.04, (0.04, -0.03, 1.245), "MAT_Wood_PaintedTerracotta", verts=24, bevel=0.01, rot_euler=(math.radians(2.5), math.radians(-2.0), 0)))
    join_and_export(parts, "PROP_BiscuitTin_v4")


def make_single_sneaker(prefix, pos, rot_euler):
    parts = []
    # Smooth sculpted boy's canvas high-top sneaker (~2.55 x 1.05 x 1.20 UU, grounded cleanly!)
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    base = Vector(pos)

    def place(local_p):
        return base + rot_m @ Vector(local_p)

    # Rubber sole
    parts.append(make_box(f"{prefix}_Sole", (1.02, 2.52, 0.24), place((0.0, 0.0, 0.12)), "MAT_Plaster_Ceiling", bevel=0.09, segments=3, rot_euler=rot_euler))
    # Rubber toe cap
    parts.append(make_uv_sphere(f"{prefix}_ToeCap", (0.48, 0.54, 0.34), place((0.0, +0.96, 0.32)), "MAT_Plaster_Ceiling", segments=18, ring_count=12, rot_euler=rot_euler))
    # Canvas shoe upper & ankle collar
    parts.append(make_sculpted_cushion(f"{prefix}_Upper", (0.98, 2.05, 0.66), place((0.0, -0.08, 0.50)), "MAT_V4_Bunting_Denim", seg_x=12, seg_y=10, puff=0.14, rot_euler=rot_euler))
    parts.append(make_cylinder(f"{prefix}_Ankle", 0.45, 0.72, place((0.0, -0.62, 0.80)), "MAT_V4_Bunting_Denim", verts=20, bevel=0.05, rot_euler=rot_euler))
    parts.append(make_cylinder(f"{prefix}_AnkleInner", 0.34, 0.52, place((0.0, -0.62, 0.92)), "MAT_Fabric_PillowCream", verts=16, bevel=0.02, rot_euler=rot_euler))
    # Tongue & 3 crisp white laces
    parts.append(make_box(f"{prefix}_Tongue", (0.56, 0.20, 0.74), place((0.0, -0.10, 0.84)), "MAT_Wood_PaintedTerracotta", bevel=0.05, rot_euler=(rot_euler[0] + math.radians(-22), rot_euler[1], rot_euler[2])))
    for li in range(3):
        parts.append(make_cylinder(f"{prefix}_Lace_{li}", 0.045, 0.58, place((0.0, +0.16 + li * 0.22, 0.76 - li * 0.08)), "MAT_Fabric_PillowCream", verts=8, bevel=0.008, rot_euler=(rot_euler[0], rot_euler[1] + math.radians(90), rot_euler[2])))
    return parts


def build_sneakers_pair():
    clear_scene()
    parts = []
    # Left sneaker upright; right sneaker casually kicked onto its side (Unpacking human touch!)
    parts.extend(make_single_sneaker("Sneaker_L", (-0.85, 0.15, 0.0), (0.0, 0.0, math.radians(-12.0))))
    parts.extend(make_single_sneaker("Sneaker_R", (+0.92, -0.35, 0.48), (0.0, math.radians(82.0), math.radians(38.0))))
    join_and_export(parts, "PROP_Sneakers_v4")


def build_baseball_cap():
    clear_scene()
    parts = []
    # Sculpted domed crown (hemisphere) + curved front brim + top button!
    mesh = bpy.data.meshes.new("Cap_Crown_Mesh")
    obj = bpy.data.objects.new("Cap_Crown", mesh)
    bpy.context.collection.objects.link(obj)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=16, radius=1.0)
    for v in bm.verts:
        if v.co.z < 0.0:
            v.co.z = 0.0
        v.co = Vector((v.co.x * 1.05, v.co.y * 1.15, v.co.z * 0.96))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    assign_material(obj, "MAT_V4_Bunting_BrickRed")
    finalize_mesh(obj, bevel_width=0.0, bevel_segments=0, smooth=True, tile_size=3.0)
    parts.append(obj)

    # Curved Visor Brim
    parts.append(make_sculpted_cushion("Cap_Brim", (1.85, 1.35, 0.12), (0.0, +1.28, 0.08), "MAT_V4_Bunting_Denim", seg_x=14, seg_y=10, puff=0.08, pinch=0.04, rot_euler=(math.radians(-6), 0, 0)))
    # Top button & front star patch
    parts.append(make_uv_sphere("Cap_TopBtn", (0.12, 0.12, 0.08), (0.0, 0.0, 0.96), "MAT_Fabric_PillowCream", segments=12, ring_count=8))
    parts.append(make_cylinder("Cap_FrontPatch", 0.24, 0.06, (0.0, +1.05, 0.45), "MAT_Wood_PaintedMustard", verts=16, rot_euler=(math.radians(72), 0, 0)))

    join_and_export(parts, "PROP_BaseballCap_v4")


def build_hoodie_slumped():
    clear_scene()
    parts = []
    # Sculpted boy's pullover hoodie draped casually over CC0_Chair_Study backrest (chair top ~6.5 UU, backrest width ~2.7 UU).
    # Pivot at (0,0,0) = chair bottom center so placing it directly as a child of StudyChair aligns 1:1 with chair backrest!
    # Backrest sits near local Y ~ -1.45, Z in [3.2, 6.5] (verify & fine-tune local offset in Unity Builder if needed!).
    # Wait: let's author hoodie centered at (0, 0, 0) = top shoulder fold of backrest so Builder can seat it right onto the chair's actual measured backrest top!
    parts.append(make_sculpted_cushion("Hoodie_BackDrape", (2.65, 0.55, 2.55), (0.0, -0.26, -1.15), "MAT_V4_Bunting_Denim", seg_x=14, seg_y=12, puff=0.16, rot_euler=(math.radians(6), 0, 0)))
    parts.append(make_sculpted_cushion("Hoodie_FrontDrape", (2.55, 0.48, 1.95), (0.0, +0.24, -0.88), "MAT_V4_Bunting_Denim", seg_x=14, seg_y=12, puff=0.14, rot_euler=(math.radians(-8), 0, 0)))
    parts.append(make_sculpted_cushion("Hoodie_ShoulderFold", (2.72, 0.82, 0.52), (0.0, 0.0, +0.08), "MAT_V4_Bunting_Denim", seg_x=14, seg_y=10, puff=0.22))
    # Soft slumped hood hanging casually down the back of the chair
    parts.append(make_sculpted_cushion("Hoodie_Hood", (1.42, 0.78, 1.38), (0.12, -0.48, -0.45), "MAT_Wood_PaintedTerracotta", seg_x=12, seg_y=10, puff=0.26, rot_euler=(math.radians(18), 0, math.radians(-8))))
    # Two relaxed sleeves hanging over left & right edges of the chair back
    sleeve_l = [(-1.22, 0.0, -0.05), (-1.45, +0.18, -0.85), (-1.52, +0.42, -1.78), (-1.38, +0.58, -2.42)]
    sleeve_r = [(+1.22, 0.0, -0.05), (+1.48, -0.15, -0.95), (+1.58, -0.22, -1.85), (+1.48, -0.12, -2.52)]
    parts.append(make_tube_along_points("Hoodie_SleeveL", sleeve_l, 0.34, "MAT_V4_Bunting_Denim", ring_verts=12))
    parts.append(make_tube_along_points("Hoodie_SleeveR", sleeve_r, 0.34, "MAT_V4_Bunting_Denim", ring_verts=12))

    join_and_export(parts, "PROP_Hoodie_Slumped_v4", snap_floor_zero=False)


def build_window_cushion():
    clear_scene()
    parts = [
        make_sculpted_cushion("WinCushion_Main", (5.4, 2.35, 0.42), (0.0, 0.0, 0.21), "MAT_Fabric_Ochre", seg_x=18, seg_y=12, puff=0.18),
        make_cylinder("WinCushion_BtnL", 0.14, 0.08, (-1.4, 0.0, 0.43), "MAT_Wood_PaintedTerracotta", verts=14, bevel=0.02),
        make_cylinder("WinCushion_BtnR", 0.14, 0.08, (+1.4, 0.0, 0.43), "MAT_Wood_PaintedTerracotta", verts=14, bevel=0.02),
    ]
    join_and_export(parts, "PROP_WindowCushion_v4")


def build_toy_binoculars():
    clear_scene()
    parts = []
    # Chunky adventure toy binoculars (~1.55 x 1.35 x 0.62 UU) resting on the window sill!
    for sx in (-1, 1):
        parts.append(make_cone_frustum(f"Bino_Barrel_{sx}", 0.22, 0.31, 1.25, (sx * 0.44, 0.0, 0.31), "MAT_Wood_PaintedSage", verts=22, rot_euler=(math.radians(90), 0, 0)))
        parts.append(make_cylinder(f"Bino_EyeCup_{sx}", 0.24, 0.18, (sx * 0.44, -0.66, 0.31), "MAT_V4_DarkIron", verts=20, bevel=0.03, rot_euler=(math.radians(90), 0, 0)))
        parts.append(make_cylinder(f"Bino_LensRing_{sx}", 0.32, 0.14, (sx * 0.44, +0.62, 0.31), "MAT_Wood_PaintedMustard", verts=22, bevel=0.025, rot_euler=(math.radians(90), 0, 0)))
        parts.append(make_cylinder(f"Bino_LensGlass_{sx}", 0.26, 0.06, (sx * 0.44, +0.67, 0.31), "MAT_V4_Tablet_Screen", verts=20, rot_euler=(math.radians(90), 0, 0)))
    parts.append(make_box("Bino_Bridge", (0.72, 0.42, 0.22), (0.0, -0.10, 0.34), "MAT_V4_DarkIron", bevel=0.04))
    parts.append(make_cylinder("Bino_FocusWheel", 0.15, 0.38, (0.0, -0.10, 0.42), "MAT_V4_Brass_Brushed", verts=18, bevel=0.02, rot_euler=(math.radians(90), 0, 0)))
    strap_pts = [(-0.44, -0.50, 0.22), (-0.95, -0.78, 0.08), (-0.65, -1.25, 0.06), (+0.15, -1.32, 0.06), (+0.85, -1.05, 0.08), (+0.44, -0.50, 0.22)]
    parts.append(make_tube_along_points("Bino_Strap", strap_pts, 0.042, "MAT_Wood_PaintedTerracotta", ring_verts=8))
    join_and_export(parts, "PROP_ToyBinoculars_v4")


def build_push_block_v4():
    clear_scene()
    parts = []
    # Exact 1.50 x 1.50 x 1.50 UU handcrafted wooden boy-room craft block (zero BedroomV3 dependency!)
    s = 1.50
    parts.append(make_box("PushBlock_Core", (s, s, s), (0.0, 0.0, s * 0.5), "MAT_Wood_LightOak", bevel=0.075, segments=3, tile_size=2.5))
    # Flush colored wooden inlay panels on 5 visible sides (slightly proud 0.004 UU, clean bevel, zero z-fighting!)
    inlay_s = s * 0.72
    off = s * 0.501
    parts.append(make_box("PushBlock_InlayTop", (inlay_s, inlay_s, 0.018), (0.0, 0.0, s + 0.002), "MAT_Wood_PaintedMustard", bevel=0.006, segments=1, tile_size=2.5))
    parts.append(make_box("PushBlock_InlayF", (inlay_s, 0.018, inlay_s), (0.0, +off, s * 0.5), "MAT_Wood_PaintedTerracotta", bevel=0.006, segments=1, tile_size=2.5))
    parts.append(make_box("PushBlock_InlayB", (inlay_s, 0.018, inlay_s), (0.0, -off, s * 0.5), "MAT_Wood_PaintedTerracotta", bevel=0.006, segments=1, tile_size=2.5))
    parts.append(make_box("PushBlock_InlayL", (0.018, inlay_s, inlay_s), (-off, 0.0, s * 0.5), "MAT_Wood_PaintedSage", bevel=0.006, segments=1, tile_size=2.5))
    parts.append(make_box("PushBlock_InlayR", (0.018, inlay_s, inlay_s), (+off, 0.0, s * 0.5), "MAT_Wood_PaintedSage", bevel=0.006, segments=1, tile_size=2.5))
    # Tiny raised wooden star medallion on top
    parts.append(make_cylinder("PushBlock_CenterBadge", 0.28, 0.024, (0.0, 0.0, s + 0.010), "MAT_Book_Indigo", verts=16, bevel=0.006))
    join_and_export(parts, "PROP_PushBlock_v4")


# ---------------------------------------------------------------------------
# 14. Custom Furniture: Wardrobe (1 Door Ajar!), Bookshelf (Pulled Drawer!), Window Bench, BookStack Steps, Toy Chest
# ---------------------------------------------------------------------------
def build_wardrobe():
    clear_scene()
    parts = []
    W, D, H = 11.2, 6.0, 18.4
    thick = 0.42
    plinth = 1.10

    parts.append(make_box("WR_Back", (W - 0.2, 0.28, H - 0.4), (0.0, -D * 0.5 + 0.18, H * 0.5), "MAT_Wood_LightOak", bevel=0.02))
    parts.append(make_box("WR_SideL", (thick, D, H - 0.6), (-W * 0.5 + thick * 0.5, 0.0, (H - 0.6) * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("WR_SideR", (thick, D, H - 0.6), (+W * 0.5 - thick * 0.5, 0.0, (H - 0.6) * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("WR_Bottom", (W - 0.4, D - 0.3, plinth), (0.0, -0.05, plinth * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("WR_Top", (W + 0.45, D + 0.45, 0.62), (0.0, 0.08, H - 0.31), "MAT_Wood_Walnut", bevel=0.07, segments=3))
    parts.append(make_box("WR_CrownMolding", (W + 0.78, D + 0.70, 0.44), (0.0, 0.14, H - 0.80), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("WR_IntShelf", (W - 2 * thick + 0.12, D - 0.8, 0.32), (0.0, -0.15, 14.4), "MAT_Wood_LightOak", bevel=0.03))
    # Clothes rod spans solidly into both side walls (0.00 UU gap!)
    parts.append(make_cylinder("WR_ClothesRod", 0.14, W - 0.50, (0.0, 0.22, 13.1), "MAT_V4_Brass_Brushed", verts=18, rot_euler=(0, math.radians(90), 0)))

    # Hanging Boy's Clothes: Rod -> Hanger Hook -> Hanger Bar -> Shirt/Jacket (EVERY part solidly touching -> 0 floating islands!)
    garment_mats = ["MAT_V4_Bunting_Denim", "MAT_Wood_PaintedTerracotta", "MAT_Fabric_QuiltSage", "MAT_Fabric_Ochre", "MAT_Fabric_PillowCream"]
    for g_i, gmat in enumerate(garment_mats):
        gx = -0.3 + g_i * 1.10
        parts.append(make_cylinder(f"WR_Hook_{g_i}", 0.06, 0.48, (gx, 0.22, 12.92), "MAT_V4_DarkIron", verts=8))
        parts.append(make_box(f"WR_Hanger_{g_i}", (0.14, 2.65, 0.20), (gx, 0.22, 12.66), "MAT_Wood_LightOak", bevel=0.03))
        parts.append(make_sculpted_cushion(f"WR_Garment_{g_i}", (0.84, 2.75, 6.35), (gx, 0.22, 9.62), gmat, seg_x=10, seg_y=8, puff=0.14))

    dw = W * 0.5 - thick - 0.08
    dh = H - plinth - 1.12
    dz = plinth + dh * 0.5
    # Left Door (Closed)
    parts.append(make_box("WR_DoorL_Leaf", (dw, 0.34, dh), (-W * 0.5 + thick + dw * 0.5, D * 0.5 - 0.18, dz), "MAT_Wood_Walnut", bevel=0.04))
    parts.append(make_box("WR_DoorL_PanelTop", (dw - 1.2, 0.14, dh * 0.45), (-W * 0.5 + thick + dw * 0.5, D * 0.5 + 0.02, dz + dh * 0.22), "MAT_Wood_LightOak", bevel=0.04))
    parts.append(make_box("WR_DoorL_PanelBot", (dw - 1.2, 0.14, dh * 0.35), (-W * 0.5 + thick + dw * 0.5, D * 0.5 + 0.02, dz - dh * 0.24), "MAT_Wood_LightOak", bevel=0.04))
    parts.append(make_uv_sphere("WR_KnobL", (0.24, 0.24, 0.24), (-0.50, D * 0.5 + 0.12, 9.4), "MAT_V4_Brass_Brushed", segments=16, ring_count=12))

    # Right Door (Slightly Ajar 22 deg so hanging clothes peek out!)
    hinge = Vector((+W * 0.5 - thick, D * 0.5 - 0.18, 0.0))
    ajar = math.radians(-22.0)
    d_dir = Vector((-math.cos(ajar), -math.sin(ajar), 0.0))
    d_nrm = Vector((-math.sin(ajar), math.cos(ajar), 0.0))
    leaf_r_c = hinge + d_dir * (dw * 0.5) + Vector((0, 0, dz))
    parts.append(make_box("WR_DoorR_Leaf", (dw, 0.34, dh), leaf_r_c, "MAT_Wood_Walnut", bevel=0.04, rot_euler=(0, 0, ajar)))
    parts.append(make_box("WR_DoorR_PanelTop", (dw - 1.2, 0.14, dh * 0.45), hinge + d_dir * (dw * 0.5) + d_nrm * 0.18 + Vector((0, 0, dz + dh * 0.22)), "MAT_Wood_LightOak", bevel=0.04, rot_euler=(0, 0, ajar)))
    parts.append(make_box("WR_DoorR_PanelBot", (dw - 1.2, 0.14, dh * 0.35), hinge + d_dir * (dw * 0.5) + d_nrm * 0.18 + Vector((0, 0, dz - dh * 0.24)), "MAT_Wood_LightOak", bevel=0.04, rot_euler=(0, 0, ajar)))
    parts.append(make_uv_sphere("WR_KnobR", (0.24, 0.24, 0.24), hinge + d_dir * (dw - 0.46) + d_nrm * 0.26 + Vector((0, 0, 9.4)), "MAT_V4_Brass_Brushed", segments=16, ring_count=12))

    join_and_export(parts, "ENV_Wardrobe_v4")


def build_bookshelf():
    clear_scene()
    parts = []
    # Tall Boy's Bookshelf (9.4 x 3.2 x 16.2 UU), front faces Blender +Y (= Unity -Z South into room!)
    # Shelf top surfaces at exact Z:
    #   Drawer box top (pulled out slightly!) = 1.65 UU (organic parkour step!)
    #   Shelf 0 top = 2.65 UU  -> room for CC0_Books_Encyclopedia (5.12 x 1.52 x 2.20)!
    #   Shelf 1 top = 5.65 UU  -> room for CC0_Books_Encyclopedia!
    #   Shelf 2 top = 8.65 UU  -> room for CC0_Books_Encyclopedia + CC0_Toy_RubberDuck!
    #   Shelf 3 top = 11.65 UU -> assorted books + cardboard box!
    W, D, H = 9.4, 3.2, 16.2
    thick = 0.38

    parts.append(make_box("BS_SideL", (thick, D, H), (-W * 0.5 + thick * 0.5, 0.0, H * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("BS_SideR", (thick, D, H), (+W * 0.5 - thick * 0.5, 0.0, H * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("BS_Back", (W - 0.2, 0.24, H - 0.2), (0.0, -D * 0.5 + 0.14, H * 0.5), "MAT_Wood_LightOak", bevel=0.02))
    parts.append(make_box("BS_Top", (W + 0.36, D + 0.28, 0.46), (0.0, 0.06, H - 0.23), "MAT_Wood_Walnut", bevel=0.06, segments=3))
    parts.append(make_box("BS_BottomBase", (W - 0.2, D - 0.2, 0.42), (0.0, -0.05, 0.21), "MAT_Wood_Walnut", bevel=0.04))

    # Slightly Pulled-Out Lower Wooden Drawer (Z in [0.42, 1.65], protruding +1.65 UU forward into room as organic step-up!)
    parts.append(make_box("BS_PullDrawer_Box", (W - 1.10, D + 1.15, 1.22), (0.0, +0.92, 0.42 + 0.61), "MAT_Wood_LightOak", bevel=0.04))
    parts.append(make_box("BS_PullDrawer_Front", (W - 0.90, 0.24, 1.32), (0.0, +D * 0.5 + 1.52, 0.42 + 0.64), "MAT_Wood_Walnut", bevel=0.04))
    parts.append(make_box("BS_PullDrawer_HandleL", (1.05, 0.20, 0.18), (-2.1, +D * 0.5 + 1.70, 1.08), "MAT_V4_Brass_Brushed", bevel=0.03))
    parts.append(make_box("BS_PullDrawer_HandleR", (1.05, 0.20, 0.18), (+2.1, +D * 0.5 + 1.70, 1.08), "MAT_V4_Brass_Brushed", bevel=0.03))

    shelf_tops = [2.65, 5.65, 8.65, 11.65]
    shelf_t = 0.32
    book_mats = ["MAT_Book_Terracotta", "MAT_Book_Sage", "MAT_Book_Indigo", "MAT_Book_Ochre"]

    for s_idx, top_z in enumerate(shelf_tops):
        parts.append(make_box(f"BS_Shelf_{s_idx}", (W - 2 * thick + 0.10, D - 0.26, shelf_t), (0.0, 0.04, top_z - shelf_t * 0.5), "MAT_Wood_Walnut", bevel=0.035))

    # Varied custom books filling the remaining side slots beside the 3 CC0_Books_Encyclopedia sets!
    # Shelf 0 (top_z=2.65): CC0_Books_Encyclopedia sits at X in [-4.0, +1.2]; add horizontal book stack on right X in [+1.8, +4.0]!
    parts.extend(make_curved_book("BS_HorizBk1", (2.15, 1.85, 0.42), (+2.85, 0.22, 2.65 + 0.21), "MAT_Book_Indigo", rot_euler=(0, 0, math.radians(5))))
    parts.extend(make_curved_book("BS_HorizBk2", (1.95, 1.75, 0.38), (+2.80, 0.24, 2.65 + 0.61), "MAT_Book_Terracotta", rot_euler=(0, 0, math.radians(-4))))
    parts.extend(make_curved_book("BS_HorizBk3", (1.80, 1.65, 0.34), (+2.88, 0.20, 2.65 + 0.97), "MAT_Book_Ochre", rot_euler=(0, 0, math.radians(2))))

    # Shelf 1 (top_z=5.65): CC0_Books_Encyclopedia sits at X in [-1.2, +4.0]; add upright books on left X in [-4.1, -1.6]!
    for i in range(4):
        bh = 1.95 + (i % 3) * 0.22
        parts.extend(make_standing_book(f"BS_S1_Bk_{i}", (0.48, 1.85, bh), (-3.85 + i * 0.56, 0.18, 5.65 + bh * 0.5), book_mats[i % 4], spine_dir=(0, 1, 0)))

    # Shelf 2 (top_z=8.65): CC0_Books_Encyclopedia sits at X in [-4.0, +1.2]; leave right side (+1.8..+4.0) clear for CC0_Toy_RubberDuck!
    # Shelf 3 (top_z=11.65): Mix of standing books + kraft storage box + toy cube!
    for i in range(6):
        bh = 1.90 + (i % 3) * 0.24
        parts.extend(make_standing_book(f"BS_S3_Bk_{i}", (0.50, 1.85, bh), (-3.85 + i * 0.56, 0.18, 11.65 + bh * 0.5), book_mats[(i + 1) % 4], spine_dir=(0, 1, 0)))
    parts.append(make_box("BS_S3_Box", (2.6, 2.1, 1.55), (+2.5, 0.18, 11.65 + 0.775), "MAT_V4_Cardboard_Kraft", bevel=0.04))

    join_and_export(parts, "ENV_Bookshelf_v4")


def build_window_bench():
    clear_scene()
    parts = []
    W, D, H = 11.0, 4.0, 3.10
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(make_box(f"WB_Leg_{sx}_{sy}", (0.48, 0.48, H - 0.52), (sx * (W * 0.5 - 0.55), sy * (D * 0.5 - 0.48), (H - 0.52) * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("WB_LowerShelf", (W - 1.0, D - 0.9, 0.26), (0.0, 0.0, 0.95), "MAT_Wood_LightOak", bevel=0.03))
    parts.append(make_box("WB_TopFrame", (W, D, 0.34), (0.0, 0.0, H - 0.50), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_sculpted_cushion("WB_SeatCushion", (W - 0.25, D - 0.25, 0.42), (0.0, 0.0, H - 0.18), "MAT_Fabric_BeanbagSlate", seg_x=18, seg_y=12, puff=0.12))
    # Climb book stack on West end (+X in Blender = Unity -X) reaching exact Z = 4.65 UU -> effortless climb to Window Sill (6.20 UU)!
    parts.extend(make_curved_book("WB_ClimbBook1", (2.95, 2.45, 0.52), (+3.55, 0.08, 3.36), "MAT_Book_Indigo", rot_euler=(0, 0, math.radians(4))))
    parts.extend(make_curved_book("WB_ClimbBook2", (2.78, 2.32, 0.52), (+3.60, 0.04, 3.88), "MAT_Book_Terracotta", rot_euler=(0, 0, math.radians(-5))))
    parts.extend(make_curved_book("WB_ClimbBook3", (2.68, 2.25, 0.51), (+3.54, 0.00, 4.395), "MAT_Book_Sage", rot_euler=(0, 0, math.radians(2))))
    # Kraft toy bins resting solidly on WB_LowerShelf (Z=1.08)
    parts.append(make_box("WB_Bin1", (3.5, 2.7, 1.32), (-2.1, 0.0, 1.08 + 0.66), "MAT_V4_Cardboard_Kraft", bevel=0.08, segments=2))
    parts.append(make_box("WB_Bin2", (3.5, 2.7, 1.32), (+2.1, 0.0, 1.08 + 0.66), "MAT_V4_Cardboard_Kraft", bevel=0.08, segments=2))

    join_and_export(parts, "ENV_WindowBench_v4")


def build_bookstack_steps():
    clear_scene()
    parts = []
    # Exact 0.35 / 0.70 / 1.05 / 1.40 UU risers flush to Nightstand (top 2.85)!
    steps = [
        ("StepBook_1", 3.10, 2.40, 0.00, 0.35,  0.12, +2.50,  3.5, "MAT_Book_Indigo"),
        ("StepBook_2", 2.95, 2.35, 0.35, 0.70, -0.08, +1.50, -3.0, "MAT_Book_Terracotta"),
        ("StepBook_3", 2.85, 2.30, 0.70, 1.05,  0.08, +0.52,  2.0, "MAT_Book_Sage"),
        ("StepBook_4", 2.80, 2.40, 1.05, 1.40,  0.00, -0.46, -1.0, "MAT_Book_Ochre"),
    ]
    for name, wx, dy, zb, zt, cx, cy, yaw_deg, mat in steps:
        h = zt - zb
        cz = 0.5 * (zb + zt)
        rot = (0.0, 0.0, math.radians(yaw_deg))
        if zb > 0.01:
            parts.append(make_box(f"{name}_Support", (wx * 0.94, dy * 0.94, zb), (cx, cy, zb * 0.5), "MAT_Book_Pages", bevel=0.02, rot_euler=rot))
        parts.extend(make_curved_book(name, (wx, dy, h), (cx, cy, cz), mat, rot_euler=rot))

    join_and_export(parts, "ENV_BookStack_Steps_v4")


def build_toy_chest():
    clear_scene()
    parts = []
    W, D, H = 6.6, 3.6, 3.10
    parts.append(make_box("Chest_Base", (W, D, 0.32), (0.0, 0.0, 0.16), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("Chest_Front", (W, 0.28, H - 0.32), (0.0, D * 0.5 - 0.14, 0.32 + (H - 0.32) * 0.5), "MAT_Wood_LightOak", bevel=0.05))
    parts.append(make_box("Chest_Back", (W, 0.28, H - 0.32), (0.0, -D * 0.5 + 0.14, 0.32 + (H - 0.32) * 0.5), "MAT_Wood_LightOak", bevel=0.05))
    parts.append(make_box("Chest_SideL", (0.28, D - 0.46, H - 0.32), (-W * 0.5 + 0.14, 0.0, 0.32 + (H - 0.32) * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    parts.append(make_box("Chest_SideR", (0.28, D - 0.46, H - 0.32), (+W * 0.5 - 0.14, 0.0, 0.32 + (H - 0.32) * 0.5), "MAT_Wood_Walnut", bevel=0.05))
    # Inner floor shelf supporting peeking toys (connects toys solidly to chest -> 0 floating islands!)
    parts.append(make_box("Chest_InnerTray", (W - 0.5, D - 0.5, 0.22), (0.0, 0.0, 1.72), "MAT_Wood_LightOak", bevel=0.02))
    # Hinged wooden lid leaning open at 74 deg (connected solidly to Chest_Back top edge!)
    parts.append(make_box("Chest_Lid", (W + 0.16, D + 0.16, 0.28), (0.0, -D * 0.5 - 0.38, H + 1.62), "MAT_Wood_Walnut", bevel=0.06, rot_euler=(math.radians(-74), 0, 0)))
    # Toys peeking out (resting solidly on Chest_InnerTray Z=1.83!)
    parts.append(make_box("Chest_ToyBlk1", (1.20, 1.20, 1.20), (-1.6, 0.05, 1.83 + 0.56), "MAT_Wood_PaintedTerracotta", bevel=0.07, rot_euler=(0, 0, math.radians(18))))
    parts.append(make_box("Chest_ToyBlk2", (1.15, 1.15, 1.15), (+1.7, -0.10, 1.83 + 0.54), "MAT_Wood_PaintedSage", bevel=0.07, rot_euler=(0, 0, math.radians(-16))))
    parts.append(make_sculpted_cushion("Chest_BlanketRoll", (2.4, 2.2, 1.45), (0.05, 0.18, 1.83 + 0.62), "MAT_Fabric_Ochre", seg_x=12, seg_y=10, puff=0.22))

    join_and_export(parts, "ENV_ToyChest_v4")


def main():
    print(f"[BedroomV4] Generating Handcrafted 58x52x28 UU Syira's Bedroom Hub v4 Custom FBXs into: {OUT_DIR}")
    build_room_shell()
    build_window_glass()
    build_curtain_panel("ENV_Curtain_L_v4", tie_side=+1.0)
    build_curtain_panel("ENV_Curtain_R_v4", tie_side=-1.0)
    build_pennant_bunting()
    build_window_vista()
    build_window_tree_branch()
    build_city_road_rug()
    build_boys_bed()
    build_underbed_fort()
    build_study_desk()
    build_power_strip()
    build_cutting_mat()
    build_sketchbook_open()
    build_scrap_tray_barang_keren()
    build_dimmed_tablet()
    build_kid_ceramic_mug()
    build_taped_poster("Poster_Rocket_v4", 4.8, 7.2, "MAT_V4_Poster_Rocket", tape_tilt=10.0)
    build_taped_poster("Poster_Dino_v4", 4.8, 7.2, "MAT_V4_Poster_Dino", tape_tilt=-14.0)
    build_taped_poster("Poster_Mecha_v4", 4.8, 7.2, "MAT_V4_Poster_Mecha", tape_tilt=8.0)
    build_taped_poster("Drawing_FamilyCrayon_v4", 4.2, 4.2, "MAT_V4_Drawing_Family", tape_tilt=-18.0)
    build_height_chart_doorframe()
    build_glow_sticker_cluster()
    build_comic_open_facedown()
    build_wooden_ruler_ramp()
    build_toy_xylophone()
    build_biscuit_tin()
    build_sneakers_pair()
    build_baseball_cap()
    build_hoodie_slumped()
    build_window_cushion()
    build_toy_binoculars()
    build_push_block_v4()
    build_wardrobe()
    build_bookshelf()
    build_window_bench()
    build_bookstack_steps()
    build_toy_chest()

    total_tris = sum(TRI_SUMMARY.values())
    os.makedirs(os.path.dirname(AUDIT_JSON), exist_ok=True)
    with open(AUDIT_JSON, "w", encoding="utf-8") as f:
        json.dump({"total_custom_triangles": total_tris, "assets": TRI_SUMMARY}, f, indent=2)
    print(f"[BedroomV4] ALL {len(TRI_SUMMARY)} Custom FBX assets exported! Total custom triangles = {total_tris:,}")


if __name__ == "__main__":
    main()
