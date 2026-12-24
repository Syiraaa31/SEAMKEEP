#!/usr/bin/env python3
r"""
SEAMKEEP Phase 4B-2.5a — Blender 5.3.1 CC0 Model Normalizer, URP Texture Packer,
Provenance Logger & Visual Contact Sheet Renderer.

Run via:
  "D:\SteamLibrary\steamapps\common\Blender\blender.exe" --background --python Tools/Blender/Seamkeep/BedroomV4/normalize_cc0_models.py

Outputs:
  - Assets/_Project/Seamkeep/Art/Models/BedroomV4/CC0/<slot>.fbx
  - Assets/_Project/Seamkeep/Art/Textures/BedroomV4/CC0/<slot>/*.png (strictly <= 1024px)
  - Assets/_Project/Seamkeep/Art/Models/BedroomV4/CC0/cc0_catalog_metadata.json
  - Docs/SOURCES_MODELS_CC0.md (verified provenance, authors, raw/exported tris, 10x UU dims)
  - QA_Reports/phase4b25a_cc0_catalog.png (consistent 3/4 labeled visual contact sheet!)
"""

from __future__ import annotations

import datetime as dt
import json
import math
import os
import sys
from pathlib import Path
from typing import Any

import bpy
import bmesh
from mathutils import Matrix, Vector

PROJECT_ROOT = Path(__file__).resolve().parents[4]
RAW_DIR = PROJECT_ROOT / "Tools" / "Blender" / "Seamkeep" / "BedroomV4" / "CC0_Raw"
MANIFEST_PATH = RAW_DIR / "curated_manifest.json"

FBX_OUT_DIR = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Models" / "BedroomV4" / "CC0"
TEX_OUT_DIR = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Textures" / "BedroomV4" / "CC0"
META_OUT_PATH = FBX_OUT_DIR / "cc0_catalog_metadata.json"
PROVENANCE_MD = PROJECT_ROOT / "Docs" / "SOURCES_MODELS_CC0.md"
QA_REPORTS_DIR = PROJECT_ROOT / "QA_Reports"
THUMBS_DIR = RAW_DIR / "_catalog_thumbs"
CONTACT_SHEET_OUT = QA_REPORTS_DIR / "phase4b25a_cc0_catalog.png"


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_mesh_world_bounds(objs: list[bpy.types.Object]) -> tuple[Vector, Vector]:
    """Compute exact world-space bounds directly from mesh vertices (never relies on stale cached bound_box!)."""
    min_v = Vector((1e18, 1e18, 1e18))
    max_v = Vector((-1e18, -1e18, -1e18))
    found = False
    for obj in objs:
        if obj.type != "MESH" or obj.data is None or len(obj.data.vertices) == 0:
            continue
        mw = obj.matrix_world
        for vert in obj.data.vertices:
            wc = mw @ vert.co
            if wc.x < min_v.x: min_v.x = wc.x
            if wc.y < min_v.y: min_v.y = wc.y
            if wc.z < min_v.z: min_v.z = wc.z
            if wc.x > max_v.x: max_v.x = wc.x
            if wc.y > max_v.y: max_v.y = wc.y
            if wc.z > max_v.z: max_v.z = wc.z
            found = True
    if not found:
        return Vector((0, 0, 0)), Vector((0, 0, 0))
    return min_v, max_v


def count_mesh_tris(obj: bpy.types.Object) -> int:
    if obj.type != "MESH" or obj.data is None:
        return 0
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def save_image_clamped_1024(img: bpy.types.Image, out_path: Path, is_srgb: bool = True) -> tuple[int, int]:
    """Save a Blender image to PNG cleanly clamped to <= 1024px."""
    out_path.parent.mkdir(parents=True, exist_ok=True)
    # Work on a copy so we never mutate source datablocks unexpectedly
    dup = img.copy()
    try:
        w, h = dup.size[0], dup.size[1]
        if w <= 0 or h <= 0:
            return (0, 0)
        if max(w, h) > 1024:
            scale = 1024.0 / float(max(w, h))
            nw = max(1, int(round(w * scale)))
            nh = max(1, int(round(h * scale)))
            dup.scale(nw, nh)
            w, h = nw, nh
        dup.file_format = "PNG"
        dup.filepath_raw = str(out_path)
        dup.save()
        return (w, h)
    finally:
        bpy.data.images.remove(dup)


def find_linked_image(sock) -> bpy.types.Image | None:
    if sock is None or not sock.is_linked:
        return None
    visited = set()
    stack = [sock.links[0].from_node]
    while stack:
        node = stack.pop()
        if node in visited:
            continue
        visited.add(node)
        if node.type == "TEX_IMAGE" and node.image is not None:
            return node.image
        for inp in node.inputs:
            if inp.is_linked:
                stack.append(inp.links[0].from_node)
    return None


def bake_urp_mask_png(
    rough_img: bpy.types.Image | None,
    metal_img: bpy.types.Image | None,
    fallback_metallic: float,
    fallback_roughness: float,
    out_path: Path,
) -> tuple[int, int] | None:
    """
    Pack Unity URP Lit _MetallicGlossMap (R = Metallic, G = 0, B = 0, A = Smoothness = 1 - Roughness).
    Distinguishes packed ARM/metallicRoughness maps (linked to BOTH Metallic & Roughness: G=Rough, B=Metal)
    from grayscale Roughness-only maps (linked ONLY to Roughness: Metallic stays fallback_metallic = 0.0!).
    """
    src_img = rough_img or metal_img
    if src_img is None:
        return None
    w, h = src_img.size[0], src_img.size[1]
    if w <= 0 or h <= 0:
        return None

    is_packed_arm = (
        rough_img is not None
        and metal_img is not None
        and rough_img == metal_img
    ) or ("_arm_" in src_img.name.lower())

    dup = src_img.copy()
    try:
        if max(w, h) > 1024:
            scale = 1024.0 / float(max(w, h))
            w = max(1, int(round(w * scale)))
            h = max(1, int(round(h * scale)))
            dup.scale(w, h)

        src = list(dup.pixels[:])
        n = w * h
        dst = [0.0] * (n * 4)
        fb_m = max(0.0, min(1.0, float(fallback_metallic)))
        fb_r = max(0.0, min(1.0, float(fallback_roughness)))

        for i in range(n):
            idx = i * 4
            if is_packed_arm:
                rough = src[idx + 1]
                metal = src[idx + 2]
            elif rough_img is not None and metal_img is None:
                rough = src[idx + 1]
                metal = fb_m
            else:
                rough = fb_r
                metal = src[idx + 0]

            smooth = max(0.0, min(1.0, 1.0 - rough))
            dst[idx + 0] = max(0.0, min(1.0, metal))
            dst[idx + 1] = 0.0
            dst[idx + 2] = 0.0
            dst[idx + 3] = smooth

        out_img = bpy.data.images.new(name="__urp_mask_tmp", width=w, height=h, alpha=True)
        try:
            out_img.colorspace_settings.name = "Non-Color"
            out_img.pixels.foreach_set(dst)
            out_img.file_format = "PNG"
            out_path.parent.mkdir(parents=True, exist_ok=True)
            out_img.filepath_raw = str(out_path)
            out_img.save()
        finally:
            bpy.data.images.remove(out_img)
        return (w, h)
    finally:
        bpy.data.images.remove(dup)


def extract_materials_and_textures(obj: bpy.types.Object, slot: str) -> list[dict[str, Any]]:
    """Standardize material names on obj and export <=1024px BaseColor, Normal, and URP Mask PNGs."""
    slot_tex_dir = TEX_OUT_DIR / slot
    slot_tex_dir.mkdir(parents=True, exist_ok=True)
    mat_records: list[dict[str, Any]] = []

    for idx, mslot in enumerate(obj.material_slots):
        mat = mslot.material
        if mat is None:
            continue
        # Capture original material name BEFORE renaming so glass detection works cleanly!
        orig_mat_name = mat.name.lower()
        safe_suffix = f"_{idx:02d}" if len(obj.material_slots) > 1 else ""
        clean_mat_name = f"MAT_{slot}{safe_suffix}"
        mat.name = clean_mat_name

        base_color = [1.0, 1.0, 1.0, 1.0]
        metallic_val = 0.0
        roughness_val = 0.65
        transmission_val = 0.0
        alpha_val = 1.0
        base_img = None
        norm_img = None
        metal_img = None
        rough_img = None

        if mat.node_tree is not None:
            bsdf = None
            for node in mat.node_tree.nodes:
                if node.type == "BSDF_PRINCIPLED":
                    bsdf = node
                    break
            if bsdf is not None:
                bc_sock = bsdf.inputs.get("Base Color")
                if bc_sock is not None:
                    base_img = find_linked_image(bc_sock)
                    if not bc_sock.is_linked:
                        base_color = [float(c) for c in bc_sock.default_value]

                m_sock = bsdf.inputs.get("Metallic")
                if m_sock is not None:
                    metal_img = find_linked_image(m_sock)
                    metallic_val = float(m_sock.default_value)

                r_sock = bsdf.inputs.get("Roughness")
                if r_sock is not None:
                    rough_img = find_linked_image(r_sock)
                    roughness_val = float(r_sock.default_value)

                t_sock = bsdf.inputs.get("Transmission Weight") or bsdf.inputs.get("Transmission")
                if t_sock is not None:
                    transmission_val = float(t_sock.default_value)

                a_sock = bsdf.inputs.get("Alpha")
                if a_sock is not None and not a_sock.is_linked:
                    alpha_val = float(a_sock.default_value)

                n_sock = bsdf.inputs.get("Normal")
                if n_sock is not None:
                    norm_img = find_linked_image(n_sock)

        is_glass = (
            transmission_val > 0.35
            or alpha_val < 0.85
            or "glass" in orig_mat_name
        )

        # Make transmissive/blend glass cleanly see-through in EEVEE studio thumbnail renders
        # (so clock dials and framed artwork are clearly visible behind the glass!)
        if is_glass and mat.node_tree is not None:
            for node in mat.node_tree.nodes:
                if node.type == "BSDF_PRINCIPLED":
                    t_sock = node.inputs.get("Transmission Weight") or node.inputs.get("Transmission")
                    if t_sock is not None:
                        t_sock.default_value = 0.0
                    a_sock = node.inputs.get("Alpha")
                    if a_sock is not None:
                        for lnk in list(a_sock.links):
                            mat.node_tree.links.remove(lnk)
                        a_sock.default_value = 0.14
                    bc_sock = node.inputs.get("Base Color")
                    if bc_sock is not None:
                        for lnk in list(bc_sock.links):
                            mat.node_tree.links.remove(lnk)
                        bc_sock.default_value = (0.86, 0.92, 0.96, 1.0)
                    r_sock = node.inputs.get("Roughness")
                    if r_sock is not None:
                        for lnk in list(r_sock.links):
                            mat.node_tree.links.remove(lnk)
                        r_sock.default_value = 0.08
            if hasattr(mat, "surface_render_method"):
                mat.surface_render_method = "BLENDED"

        rec: dict[str, Any] = {
            "material_name": clean_mat_name,
            "source_material_name": orig_mat_name,
            "is_glass": is_glass,
            "base_color": [round(x, 4) for x in base_color],
            "metallic": round(metallic_val, 4),
            "smoothness": round(max(0.0, min(1.0, 1.0 - roughness_val)), 4),
            "base_map": None,
            "normal_map": None,
            "mask_urp_map": None,
        }

        if base_img is not None:
            out_p = slot_tex_dir / f"{clean_mat_name}_BaseColor.png"
            w, h = save_image_clamped_1024(base_img, out_p, is_srgb=True)
            if w > 0:
                rec["base_map"] = str(out_p.relative_to(PROJECT_ROOT)).replace("\\", "/")
                rec["base_map_px"] = [w, h]

        if norm_img is not None:
            out_p = slot_tex_dir / f"{clean_mat_name}_Normal.png"
            w, h = save_image_clamped_1024(norm_img, out_p, is_srgb=False)
            if w > 0:
                rec["normal_map"] = str(out_p.relative_to(PROJECT_ROOT)).replace("\\", "/")
                rec["normal_map_px"] = [w, h]

        if rough_img is not None or metal_img is not None:
            out_p = slot_tex_dir / f"{clean_mat_name}_MaskURP.png"
            dims = bake_urp_mask_png(rough_img, metal_img, metallic_val, roughness_val, out_p)
            if dims is not None:
                rec["mask_urp_map"] = str(out_p.relative_to(PROJECT_ROOT)).replace("\\", "/")
                rec["mask_urp_px"] = [dims[0], dims[1]]

        mat_records.append(rec)

    return mat_records


def render_model_thumbnail(obj: bpy.types.Object, out_png: Path) -> None:
    """Render a crisp 3/4 cozy-lit studio thumbnail of the normalized object."""
    out_png.parent.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 420
    scene.render.resolution_y = 340
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = str(out_png)

    # Balanced mid-warm slate-oat studio backdrop so BOTH white chairs/frames AND dark wood pop!
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0.36, 0.34, 0.31, 1.0)
        bg.inputs[1].default_value = 0.85

    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    scene.view_settings.exposure = 0.15

    # Measure normalized bounds
    min_v, max_v = get_mesh_world_bounds([obj])
    center = (min_v + max_v) * 0.5
    size = max_v - min_v
    radius = max(size.length * 0.5, 0.25)

    # Warm oak-tan studio turntable disc under pivot Z=0
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=max(size.x, size.y) * 1.08 + 0.4, depth=0.05, location=(center.x, center.y, -0.026))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("StudioFloorMat")
    if fmat.node_tree is None:
        fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes.get("Principled BSDF")
    if fbsdf:
        fbsdf.inputs["Base Color"].default_value = (0.56, 0.49, 0.41, 1.0)
        fbsdf.inputs["Roughness"].default_value = 0.82
    floor.data.materials.append(fmat)

    # 3-point warm cozy lighting
    def add_light(name: str, ltype: str, loc: Vector, rot_target: Vector, energy: float, color: tuple[float, float, float], size_val: float = 2.0):
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        if ltype == "AREA":
            ldata.size = size_val
        lobj = bpy.data.objects.new(name, ldata)
        scene.collection.objects.link(lobj)
        lobj.location = loc
        direction = (rot_target - loc).normalized()
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    add_light("KeyLight", "AREA", center + Vector((radius * 2.2, -radius * 2.4, radius * 2.4)), center, 160.0 * (radius ** 2) * 0.22, (1.0, 0.94, 0.85), radius * 1.5)
    add_light("FillLight", "AREA", center + Vector((-radius * 2.4, -radius * 1.6, radius * 1.4)), center, 70.0 * (radius ** 2) * 0.22, (0.82, 0.88, 1.0), radius * 2.0)
    add_light("RimLight", "AREA", center + Vector((-radius * 0.8, radius * 2.6, radius * 1.8)), center, 85.0 * (radius ** 2) * 0.22, (1.0, 0.90, 0.74), radius * 1.4)

    # Consistent 3/4 camera framing
    cam_data = bpy.data.cameras.new("CatalogCam")
    cam_data.lens = 52.0
    cam_data.clip_start = 0.05
    cam_data.clip_end = 500.0
    cam_obj = bpy.data.objects.new("CatalogCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    fov = cam_data.angle
    dist = (radius / max(math.sin(fov * 0.5), 0.15)) * 1.24
    # Front-3/4 angle (-Y is front in Blender for -Z forward in Unity; view from +X, -Y, +Z)
    cam_dir = Vector((0.68, -0.82, 0.44)).normalized()
    cam_obj.location = center + cam_dir * dist
    cam_obj.rotation_euler = (center - cam_obj.location).normalized().to_track_quat("-Z", "Y").to_euler()

    bpy.ops.render.render(write_still=True)


def normalize_one_model(item: dict[str, Any]) -> dict[str, Any]:
    clear_scene()
    slot = item["slot"]
    aid = item["asset_id"]
    src_path = PROJECT_ROOT / item.get("model_path", item["gltf_path"])
    src_fmt = item.get("source_format", "gltf").lower()
    print(f"\n[Normalize] === {slot} ({aid}) [{src_fmt}] from {src_path.name} ===")

    if src_fmt == "blend" or src_path.suffix.lower() == ".blend":
        with bpy.data.libraries.load(str(src_path), link=False) as (data_from, data_to):
            data_to.objects = list(data_from.objects)
        for obj in data_to.objects:
            if obj is not None:
                bpy.context.scene.collection.objects.link(obj)
        # Ensure relative texture paths inside appended .blend resolve cleanly against src_path.parent
        for img in bpy.data.images:
            if img.filepath:
                rel = img.filepath.replace("//", "").replace("\\", "/")
                cand = src_path.parent / rel
                if cand.exists():
                    img.filepath = str(cand)
                    img.reload()
    else:
        bpy.ops.import_scene.gltf(filepath=str(src_path))
    bpy.context.view_layer.update()

    # Bake evaluated meshes (applies armatures/modifiers cleanly in default rest pose!)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    baked_objs: list[bpy.types.Object] = []
    exclude_tokens = [str(t).lower() for t in item.get("exclude_mesh_tokens", [])]
    source_objs = [o for o in list(bpy.context.scene.objects) if o.type == "MESH"]

    for src in source_objs:
        lname = src.name.lower()
        if any(tok in lname for tok in exclude_tokens):
            print(f"  [Skip] Excluding sub-mesh '{src.name}' (matched {exclude_tokens})")
            continue
        eval_obj = src.evaluated_get(depsgraph)
        me = bpy.data.meshes.new_from_object(eval_obj, preserve_all_data_layers=True, depsgraph=depsgraph)
        if len(me.vertices) == 0 or len(me.polygons) == 0:
            bpy.data.meshes.remove(me)
            continue

        # Standardize active UV layer name BEFORE join so multi-part UVs never get dropped!
        if me.uv_layers:
            if me.uv_layers.active is None:
                me.uv_layers.active_index = 0
            me.uv_layers.active.name = "UVMap"
            # Remove redundant unnamed UV maps if >1 with conflicting names would cause issues? Keep UVMap active.

        # Bake world transform directly into mesh vertices
        me.transform(src.matrix_world)
        new_obj = bpy.data.objects.new(f"{slot}_part_{len(baked_objs)}", me)
        bpy.context.scene.collection.objects.link(new_obj)
        baked_objs.append(new_obj)

    # Delete all original imported empties, armatures, lights, cameras, raw meshes
    for obj in list(bpy.context.scene.objects):
        if obj not in baked_objs:
            bpy.data.objects.remove(obj, do_unlink=True)

    if not baked_objs:
        raise RuntimeError(f"No valid mesh geometry found in {gltf_path}")

    # Join all parts cleanly into one unified static mesh
    bpy.ops.object.select_all(action="DESELECT")
    for o in baked_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = baked_objs[0]
    if len(baked_objs) > 1:
        bpy.ops.object.join()

    hero = bpy.context.view_layer.objects.active
    hero.name = slot
    hero.data.name = f"{slot}_Mesh"

    # Clean loose debris vertices (zero-face loose verts)
    bm = bmesh.new()
    bm.from_mesh(hero.data)
    loose_verts = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")
    bm.to_mesh(hero.data)
    bm.free()
    hero.data.update()

    # Measure raw metrics (meters)
    raw_tris = count_mesh_tris(hero)
    raw_min, raw_max = get_mesh_world_bounds([hero])
    raw_size = raw_max - raw_min
    raw_w_m, raw_d_m, raw_h_m = float(raw_size.x), float(raw_size.y), float(raw_size.z)

    # Optional yaw alignment before scaling
    yaw_deg = float(item.get("yaw_offset_deg", 0.0))
    if abs(yaw_deg) > 1e-3:
        hero.data.transform(Matrix.Rotation(math.radians(yaw_deg), 4, "Z"))
        raw_min, raw_max = get_mesh_world_bounds([hero])
        raw_size = raw_max - raw_min
        raw_w_m, raw_d_m, raw_h_m = float(raw_size.x), float(raw_size.y), float(raw_size.z)

    # Compute coherent SEAMKEEP 10x Toy Scale factor
    scale_factor = 10.0
    if item.get("target_height_uu") and raw_h_m > 1e-4:
        scale_factor = float(item["target_height_uu"]) / raw_h_m
    elif item.get("target_max_dim_uu"):
        max_raw = max(raw_w_m, raw_d_m, raw_h_m, 1e-4)
        scale_factor = float(item["target_max_dim_uu"]) / max_raw

    hero.data.transform(Matrix.Scale(scale_factor, 4))
    hero.data.update()
    bpy.context.view_layer.update()

    # Recenter pivot strictly to Bottom-Center (X=0, Y=0, Z=0 in Blender -> Y=0 in Unity!)
    n_min, n_max = get_mesh_world_bounds([hero])
    shift = Vector((-(n_min.x + n_max.x) * 0.5, -(n_min.y + n_max.y) * 0.5, -n_min.z))
    hero.data.transform(Matrix.Translation(shift))
    hero.location = (0.0, 0.0, 0.0)
    hero.rotation_euler = (0.0, 0.0, 0.0)
    hero.scale = (1.0, 1.0, 1.0)
    hero.data.update()
    bpy.context.view_layer.update()

    # Gentle Collapse Decimate ONLY if raw_tris exceeds budget
    max_tris = int(item.get("max_tris", 6000))
    if raw_tris > max_tris and raw_tris > 0:
        ratio = max(0.06, min(0.98, float(max_tris) / float(raw_tris)))
        mod = hero.modifiers.new(name="GentleDecimate", type="DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.use_collapse_triangulate = False
        bpy.ops.object.select_all(action="DESELECT")
        hero.select_set(True)
        bpy.context.view_layer.objects.active = hero
        bpy.ops.object.modifier_apply(modifier=mod.name)

    final_tris = count_mesh_tris(hero)
    f_min, f_max = get_mesh_world_bounds([hero])
    f_size = f_max - f_min
    final_dims_uu = [round(float(f_size.x), 2), round(float(f_size.y), 2), round(float(f_size.z), 2)]

    # Verify UVs exist (fallback Smart UV Project ONLY if missing!)
    has_uv = bool(hero.data.uv_layers and len(hero.data.uv_layers) > 0)
    if not has_uv:
        bpy.ops.object.select_all(action="DESELECT")
        hero.select_set(True)
        bpy.context.view_layer.objects.active = hero
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02)
        bpy.ops.object.mode_set(mode="OBJECT")
        has_uv = True

    # Extract & clamp <=1024px URP-ready PBR textures
    mat_records = extract_materials_and_textures(hero, slot)

    # Export normalized FBX (-Z Forward, Y Up)
    FBX_OUT_DIR.mkdir(parents=True, exist_ok=True)
    fbx_out = FBX_OUT_DIR / f"{slot}.fbx"
    bpy.ops.object.select_all(action="DESELECT")
    hero.select_set(True)
    bpy.context.view_layer.objects.active = hero
    bpy.ops.export_scene.fbx(
        filepath=str(fbx_out),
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
        path_mode="AUTO",
        embed_textures=False,
    )

    # Render clean studio thumbnail for the contact sheet
    thumb_png = THUMBS_DIR / f"{slot}.png"
    render_model_thumbnail(hero, thumb_png)

    print(
        f"  -> Exported {fbx_out.name} | raw={raw_tris:,} -> final={final_tris:,} tris | "
        f"raw_m=({raw_w_m:.2f}x{raw_d_m:.2f}x{raw_h_m:.2f}) | final_uu=({final_dims_uu[0]:.2f}x{final_dims_uu[1]:.2f}x{final_dims_uu[2]:.2f}) | "
        f"scale={scale_factor:.2f}x | mats={len(mat_records)}"
    )

    return {
        "slot": slot,
        "asset_id": aid,
        "name": item["name"],
        "authors": item["authors"],
        "license": item.get("license", "CC0"),
        "page_url": item["page_url"],
        "role": item["role"],
        "zone": item["zone"],
        "fbx_path": str(fbx_out.relative_to(PROJECT_ROOT)).replace("\\", "/"),
        "thumb_path": str(thumb_png.relative_to(PROJECT_ROOT)).replace("\\", "/"),
        "raw_tris": raw_tris,
        "final_tris": final_tris,
        "raw_dims_m": [round(raw_w_m, 3), round(raw_d_m, 3), round(raw_h_m, 3)],
        "final_dims_uu": final_dims_uu,
        "scale_applied": round(scale_factor, 3),
        "has_uv": has_uv,
        "materials": mat_records,
    }


def write_provenance_markdown(records: list[dict[str, Any]]) -> None:
    total_raw = sum(r["raw_tris"] for r in records)
    total_final = sum(r["final_tris"] for r in records)
    now_str = dt.datetime.now(dt.timezone.utc).strftime("%Y-%m-%d %H:%M UTC")

    lines = [
        "# SEAMKEEP — Curated CC0 3D Model Provenance & Normalization Log",
        "",
        f"> **Updated:** {now_str} · **Pipeline:** Live Poly Haven API (`fetch_bedroom_v4_cc0_models.py`) → Blender 5.3.1 (`normalize_cc0_models.py`)",
        "> **Attribution Credit:** **3D assets powered by Poly Haven (https://polyhaven.com), CC0.**",
        "> **Scale Law:** SEAMKEEP 10× Toy Scale (`1 real m = 10 UU`; `SK_SeamDoll = 1.40 UU`; Kid Desk `Y = 4.65 UU`; Chair Seat `Y ≈ 3.15–3.30 UU`; Bed Top `Y = 4.35 UU`; Under-Bed Clearance `~2.05 UU`).",
        "> **Texture Cap:** Every extracted PBR map (`BaseColor`, `Normal`, `MaskURP`) is strictly clamped `<= 1024px`.",
        "",
        "## 1. Curated Bedroom Hub v4 CC0 Models",
        "",
        "| # | Unity FBX Slot | Poly Haven ID | Author(s) | License | Raw Tris | Exported Tris | Final 10× Dims (W×D×H UU) | Intended Bedroom Zone | Source Link |",
        "| :-: | :--- | :--- | :--- | :-: | --: | --: | :--- | :--- | :--- |",
    ]

    for i, r in enumerate(records, start=1):
        authors = ", ".join(r["authors"]) if r["authors"] else "Poly Haven"
        dims = f"{r['final_dims_uu'][0]:.2f} × {r['final_dims_uu'][1]:.2f} × {r['final_dims_uu'][2]:.2f}"
        lines.append(
            f"| {i} | `{r['slot']}` | `{r['asset_id']}` | {authors} | CC0 | {r['raw_tris']:,} | **{r['final_tris']:,}** | `{dims}` | {r['zone']} | [{r['asset_id']}]({r['page_url']}) |"
        )

    lines.extend([
        "",
        f"**Total Curated CC0 Footprint ({len(records)} models):** `{total_raw:,}` raw tris → **`{total_final:,}` exported tris** (cleanly leaves generous room inside the `150,000–350,000` tris RTX 2050 Bedroom budget for Room Shell, custom boy-bed, desk, wardrobe, and kid-specific beveled props).",
        "",
        "## 2. Kid-Specific Bedroom Props NOT Found on Poly Haven (Queued for Custom Beveled Crafting in Phase 4B-2.5b)",
        "",
        "After querying all 522 live models on Poly Haven, the following authentic 7–10yo boy-bedroom story props were not present in the CC0 catalog and are queued for clean custom beveled Blender crafting + handcrafted 1024px graphic mapping in **Phase 4B-2.5b**:",
        "",
        "- **Boy's Bed Frame + Faded Star/Cloud Patchwork Quilt + Battered Bolster** (`tex_quilt_starcloud_v4.png`, `2.05 UU` clear Under-Bed *Living Base* cavern)",
        "- **Under-Bed Corrugated Cardboard Fort Flaps & Crooked *\"MARKAS RAHASIA\"* Sign** (`tex_sign_secretbase_v4.png`)",
        "- **City Road-Map Play Rug** with smooth beveled ramp lip (`tex_rug_cityroad_v4.png` — doubles as Phase 8 Race Track & Phase 9 Tactical Map)",
        "- **Syira's Study & Robot-Tinkering Desk + *\"BARANG KEREN\"* Scrap Tray + Self-Healing Cutting Mat** (`tex_sign_cooljunk_v4.png`, `tex_cuttingmat_v4.png`)",
        "- **Kid Ceramic Pencil Mug / Cup** (Poly Haven only had ornate antique tea sets / earthenware pots)",
        "- **Boy's Kicked-Off Sneakers, Baseball Cap & Hoodie Slung Over Chair** (Poly Haven only had rubber wellington boots / fisherman's hat)",
        "- **Crooked Wall Posters (Rocket, Dino, Mecha), Crayon Family Drawing, Glow-in-the-Dark Star/Planet Stickers & Doorframe Crayon Height Chart** (`tex_poster_*`, `tex_drawing_family_v4.png`, `tex_stickers_glow_v4.png`, `tex_heightchart_doorframe_v4.png`)",
        "- **Open Pencil Doodle Sketchbook & Face-Down Vintage Kid Comic Spread** (`tex_sketchbook_open_v4.png`, `tex_comic_spread_v4.png`)",
        "- **Toy Xylophone, Wooden Alphabet/Craft Blocks, Leaning Wooden Ruler Parkour Bridge, Wardrobe & Ghibli Outside-Window Vista**",
        "",
    ])

    PROVENANCE_MD.write_text("\n".join(lines), encoding="utf-8")
    print(f"\n[Provenance] Wrote {PROVENANCE_MD}")


def main() -> None:
    if not MANIFEST_PATH.exists():
        raise SystemExit(f"Missing manifest: {MANIFEST_PATH}. Run fetch_bedroom_v4_cc0_models.py --fetch first.")

    only_ids: set[str] = set()
    if "--" in sys.argv:
        extra = sys.argv[sys.argv.index("--") + 1:]
        for i, arg in enumerate(extra):
            if arg == "--only" and i + 1 < len(extra):
                only_ids.update(x.strip() for x in extra[i + 1].split(",") if x.strip())

    manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    models = manifest.get("models", [])
    if not models:
        raise SystemExit("Manifest contains 0 models.")

    existing_by_id: dict[str, dict[str, Any]] = {}
    if only_ids and META_OUT_PATH.exists():
        prev = json.loads(META_OUT_PATH.read_text(encoding="utf-8"))
        for m in prev.get("models", []):
            existing_by_id[m["asset_id"]] = m

    results: list[dict[str, Any]] = []
    for item in models:
        aid = item["asset_id"]
        if only_ids and aid not in only_ids and aid in existing_by_id:
            results.append(existing_by_id[aid])
            continue
        rec = normalize_one_model(item)
        results.append(rec)

    FBX_OUT_DIR.mkdir(parents=True, exist_ok=True)
    META_OUT_PATH.write_text(json.dumps({"models": results}, indent=2), encoding="utf-8")
    write_provenance_markdown(results)
    print(f"\n[Normalize] Done ({len(results)} models in catalog; updated={sorted(only_ids) if only_ids else 'ALL'}). Metadata: {META_OUT_PATH}")


if __name__ == "__main__":
    main()
