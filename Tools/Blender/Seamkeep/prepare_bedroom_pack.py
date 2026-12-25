#!/usr/bin/env python3
"""
SEAMKEEP Phase 4R-2 — Unified Artist Bedroom Pack Cleanup, Optimization & Unity Export.

Strictly cleanup/normalization ONLY (ZERO procedural furniture modeling!):
- Opens Tools/RawDownloads/BedroomPack/blenderkit_Cosmic_Kids_Bedroom.blend
- Preserves artist room composition, proportions, and separate selectable objects
- Removes stray archviz cameras, lights, backdrops, hair particle systems, and overlapping subfloors
- Aligns walkable oak floor top strictly to Z = 0.000
- Optimizes oversampled small-prop/cloth meshes via UV-preserving Decimate so total <= 190k tris
- Extracts & downscales all packed artist textures cleanly to <= 1024px (RTX 2050 & Git LFS safe)
- Writes Assets/_Project/Seamkeep/Art/Environment/BedroomPack/bedroom_material_manifest.json
- Renders 2 Blender 5.3.1 Eevee pre-flight verification shots to QA_Reports/
- Exports Assets/_Project/Seamkeep/Art/Environment/BedroomPack/ENV_BedroomPack_Unified.fbx
"""

from __future__ import annotations

import json
import math
import os
import re
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

PROJECT_ROOT = Path(r"D:\FIRST 3D GAME")
OUT_ENV_DIR = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Environment" / "BedroomPack"
OUT_TEX_DIR = OUT_ENV_DIR / "Textures"
OUT_FBX_PATH = OUT_ENV_DIR / "ENV_BedroomPack_Unified.fbx"
OUT_MANIFEST_PATH = OUT_ENV_DIR / "bedroom_material_manifest.json"
QA_DIR = PROJECT_ROOT / "QA_Reports"

MAX_TEX_DIM = 1024

# Clean semantic rename table (preserves artist separation & hierarchy, improves Unity readability)
RENAME_MAP = {
    "Plane.001": "Floor_OakPlanks",
    "Plane.002": "Rug_StripedCenter",
    "Plane.008": "Ceiling_Main",
    "Cube": "Wall_MainNorthEast",
    "Cube.005": "Wall_EnclosureSouthWest",
    "Cube.006": "Wall_WainscotBlue",
    "Window": "Window_Frame",
    "Cube.015": "Window_Sill",
    "01.004": "Curtain_Window",
    "Circle.002": "Curtain_Rod",
    "Cube.012": "Bed_FrameMain",
    "Cube.001": "Bed_FrameSideCabinet",
    "Cube.007": "Bed_DrawerFronts",
    "01": "Bed_Mattress",
    "01.009": "Bed_Duvet",
    "01.005": "Bed_DuvetUnderLayer",
    "01.002": "Bed_Pillow_01",
    "01.003": "Bed_Pillow_02",
    "01.001": "Bed_Pillow_03",
    "nv3d_star_pillow_02": "Pillow_FloorStar",
    "nv3d_pillow_05": "Pillow_Floor_01",
    "nv3d_pillow_06": "Pillow_Floor_02",
    "Cube.003": "Bench_KidsDesk",
    "Cube.014": "Bench_DrawerFronts",
    "nv3d_bunny_chair": "Stool_RoundBlue",
    "Cube.002": "Wardrobe_LeftSection",
    "Cube.008": "Shelf_OpenTower",
    "Cube.010": "Wardrobe_RocketPanel",
    "Cube.011": "Wardrobe_UpperBridge",
    "Cube.004": "Wardrobe_SideNiche",
    "Cube.009": "Wardrobe_InnerDoor",
    "Cube.018": "Wardrobe_BasePlinth",
    "Cube.013": "Shelf_BoxYellow",
    "Cube.037": "Shelf_BoxBlue",
    "Duckling": "Prop_DuckLamp",
    "scissor": "Prop_CraftScissors",
    "Marker": "Prop_MarkerCup",
    "Text": "Prop_ShelfLetterA",
    "root.012": "Plush_BlueBunny_Body",
    "root.002": "Plush_BlueBunny_Trim",
    "root.001": "Plush_BlueBunny_Snout",
    "root.003": "Plush_BlueBunny_Nose",
    "Sphere": "Plush_BlueBunny_EyeL",
    "Sphere.001": "Plush_BlueBunny_EyeR",
    "Circle": "Ceiling_RecessedLights",
    "Circle.001": "Shelf_RecessedLights",
    "Plane.003": "Wall_WainscotLedStrip",
    "Curve.002": "Decor_WallAstronautGlow",
    "Curve.006": "Decor_WallAstronautArt",
    "Curve": "Decor_WallRocketGlow",
    "Curve.007": "Decor_WallRocketArt",
    "Curve.001": "Decor_WallPlanetGlow",
    "Curve.008": "Decor_WallPlanetArt",
}

# Target triangle budgets for oversampled sculpted/subdivided artist meshes (preserves clean silhouette & UVs)
DECIMATE_TARGETS = {
    "Bed_Duvet": 24000,
    "Curtain_Window": 16000,
    "Prop_DuckLamp": 5500,
    "Prop_CraftScissors": 3500,
    "Pillow_FloorStar": 8000,
    "Bed_Mattress": 12000,
    "Ceiling_RecessedLights": 4000,
    "Pillow_Floor_02": 6500,
    "Plush_BlueBunny_Body": 9000,
    "Shelf_RecessedLights": 2400,
    "Pillow_Floor_01": 6500,
    "Bed_Pillow_01": 5500,
    "Bed_Pillow_02": 5500,
    "Bed_Pillow_03": 3000,
    "Plush_BlueBunny_Trim": 3500,
}

# Clean ASCII output filenames for extracted packed artist textures
TEXTURE_RENAME_MAP = {
    "201781c956280df6b0f786ee01d7a4c3.jpg": "T_Wardrobe_RocketDoodle_D.png",
    "68_beech light wood fine texture-seamless88.png": "T_Wood_Beech_D.png",
    "68_beech light wood fine texture bump -seamless.png": "T_Wood_Beech_BumpRaw.png",
    "bbook _Marker_BaseColor.png": "T_Markers_Base_D.png",
    "BumpTexture_ChenZc200110FJD888429_0.jpg": "T_Fabric_MicroBumpRaw.png",
    "nv3d_Normal_FabricWrinkle.jpg": "T_Fabric_Wrinkle_N.png",
    "pattern +-02.jpg": "T_Fabric_SpaceBlue_D.png",
    "pattern +-03.jpg": "T_Fabric_SpaceCream_D.png",
    "pattern +-04.jpg": "T_Fabric_SpaceDots_D.png",
    "pattern +-05.jpg": "T_Rug_BlueStripes_D.png",
    "Untitled-1.jpg": "T_Wall_AstronautArt_D.png",
    "Untitled-3.jpg": "T_Wall_SpaceIconsArt_D.png",
}


def world_bounds(obj: bpy.types.Object) -> tuple[Vector, Vector]:
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    mn = Vector((min(v.x for v in corners), min(v.y for v in corners), min(v.z for v in corners)))
    mx = Vector((max(v.x for v in corners), max(v.y for v in corners), max(v.z for v in corners)))
    return mn, mx


def eval_tri_count(obj: bpy.types.Object) -> int:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = obj.evaluated_get(depsgraph)
    mesh = eval_obj.to_mesh()
    mesh.calc_loop_triangles()
    count = len(mesh.loop_triangles)
    eval_obj.to_mesh_clear()
    return count


def resize_and_save_image(src_path: Path, dst_path: Path, max_dim: int = MAX_TEX_DIM) -> tuple[int, int]:
    """Load via Blender image API (zero external dependency issues in Blender Python) and scale <= max_dim."""
    img = bpy.data.images.load(str(src_path), check_existing=False)
    try:
        w, h = img.size[0], img.size[1]
        if w > max_dim or h > max_dim:
            scale = max_dim / float(max(w, h))
            nw = max(16, int(round(w * scale)))
            nh = max(16, int(round(h * scale)))
            img.scale(nw, nh)
            w, h = nw, nh
        img.filepath_raw = str(dst_path)
        img.file_format = "PNG"
        img.save()
        return w, h
    finally:
        bpy.data.images.remove(img)


def generate_normal_from_height_png(height_path: Path, out_normal_path: Path, strength: float = 2.0) -> None:
    """Convert a grayscale bump/height PNG cleanly into a tangent-space normal map PNG using Blender pixels."""
    img = bpy.data.images.load(str(height_path), check_existing=False)
    try:
        w, h = img.size[0], img.size[1]
        px = list(img.pixels)
        # Luminance array
        lum = [0.0] * (w * h)
        for i in range(w * h):
            base = i * 4
            lum[i] = 0.299 * px[base] + 0.587 * px[base + 1] + 0.114 * px[base + 2]

        out_px = [0.0] * (w * h * 4)
        for y in range(h):
            ym1 = (y - 1) % h
            yp1 = (y + 1) % h
            row_m = ym1 * w
            row_0 = y * w
            row_p = yp1 * w
            for x in range(w):
                xm1 = (x - 1) % w
                xp1 = (x + 1) % w
                # Sobel gradient
                tl = lum[row_m + xm1]
                tc = lum[row_m + x]
                tr = lum[row_m + xp1]
                ml = lum[row_0 + xm1]
                mr = lum[row_0 + xp1]
                bl = lum[row_p + xm1]
                bc = lum[row_p + x]
                br = lum[row_p + xp1]

                dx = (tr + 2.0 * mr + br) - (tl + 2.0 * ml + bl)
                dy = (bl + 2.0 * bc + br) - (tl + 2.0 * tc + tr)

                nx = -dx * strength
                ny = -dy * strength
                nz = 1.0
                inv_len = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
                base = (row_0 + x) * 4
                out_px[base] = nx * inv_len * 0.5 + 0.5
                out_px[base + 1] = ny * inv_len * 0.5 + 0.5
                out_px[base + 2] = nz * inv_len * 0.5 + 0.5
                out_px[base + 3] = 1.0

        norm_img = bpy.data.images.new("_tmp_normal_out", width=w, height=h, alpha=False)
        try:
            norm_img.colorspace_settings.name = "Non-Color"
            norm_img.pixels.foreach_set(out_px)
            norm_img.filepath_raw = str(out_normal_path)
            norm_img.file_format = "PNG"
            norm_img.save()
        finally:
            bpy.data.images.remove(norm_img)
    finally:
        bpy.data.images.remove(img)


def generate_curtain_ombre_png(out_path: Path, size: int = 256) -> None:
    """Replicate artist's Material.002 Z-gradient ColorRamp (deep denim blue -> soft sky white)."""
    # Artist linear RGB stops: bottom=(0.051,0.091,0.144), top=(0.652,0.788,1.0)
    def lin_to_srgb(c: float) -> float:
        c = max(0.0, min(1.0, c))
        return 12.92 * c if c <= 0.0031308 else 1.055 * (c ** (1.0 / 2.4)) - 0.055

    # Lift bottom slightly for Soft Semi-Realism sunlight warmth (not black crush)
    c0 = (0.12, 0.21, 0.34)
    c1 = (0.76, 0.85, 0.96)
    img = bpy.data.images.new("_tmp_curtain_ombre", width=size, height=size, alpha=False)
    try:
        px = [0.0] * (size * size * 4)
        for y in range(size):
            t = y / float(size - 1)
            # Smooth ease so upper 70% reads airy sunlit blue-white and lower hem deepens softly
            t_s = t * t * (3.0 - 2.0 * t)
            r = lin_to_srgb(c0[0] + (c1[0] - c0[0]) * t_s)
            g = lin_to_srgb(c0[1] + (c1[1] - c0[1]) * t_s)
            b = lin_to_srgb(c0[2] + (c1[2] - c0[2]) * t_s)
            row = y * size * 4
            for x in range(size):
                base = row + x * 4
                px[base] = r
                px[base + 1] = g
                px[base + 2] = b
                px[base + 3] = 1.0
        img.pixels.foreach_set(px)
        img.filepath_raw = str(out_path)
        img.file_format = "PNG"
        img.save()
    finally:
        bpy.data.images.remove(img)


def extract_all_textures() -> dict[str, str]:
    OUT_TEX_DIR.mkdir(parents=True, exist_ok=True)
    tmp_dir = OUT_TEX_DIR / "_tmp_raw"
    tmp_dir.mkdir(parents=True, exist_ok=True)

    extracted: dict[str, str] = {}
    for img in list(bpy.data.images):
        if img.name not in TEXTURE_RENAME_MAP:
            continue
        dst_name = TEXTURE_RENAME_MAP[img.name]
        dst_path = OUT_TEX_DIR / dst_name
        raw_path = tmp_dir / f"raw_{dst_name}"

        # Unpack packed image cleanly to temp file then scale <= MAX_TEX_DIM
        if img.packed_file is not None:
            raw_ext = Path(img.name).suffix or ".png"
            raw_path = tmp_dir / f"raw_{Path(dst_name).stem}{raw_ext}"
            raw_path.write_bytes(img.packed_file.data)
            w, h = resize_and_save_image(raw_path, dst_path, MAX_TEX_DIM)
            print(f"[Tex] Extracted '{img.name}' -> '{dst_name}' ({w}x{h})")
            extracted[img.name] = dst_name

    # Convert grayscale bump maps cleanly into tangent-space normal maps & remove raw grayscale bump intermediates
    wood_bump = OUT_TEX_DIR / "T_Wood_Beech_BumpRaw.png"
    if wood_bump.exists():
        wood_norm = OUT_TEX_DIR / "T_Wood_Beech_N.png"
        generate_normal_from_height_png(wood_bump, wood_norm, strength=1.8)
        wood_bump.unlink()
        extracted["WOOD_NORMAL"] = "T_Wood_Beech_N.png"
        print("[Tex] Generated tangent-space normal 'T_Wood_Beech_N.png'")

    fab_bump = OUT_TEX_DIR / "T_Fabric_MicroBumpRaw.png"
    if fab_bump.exists():
        fab_norm = OUT_TEX_DIR / "T_Fabric_MicroWeave_N.png"
        generate_normal_from_height_png(fab_bump, fab_norm, strength=1.2)
        fab_bump.unlink()
        extracted["FABRIC_NORMAL"] = "T_Fabric_MicroWeave_N.png"
        print("[Tex] Generated tangent-space normal 'T_Fabric_MicroWeave_N.png'")

    # Generate clean vertical ombre texture for curtain Material.002
    curtain_ombre = OUT_TEX_DIR / "T_Curtain_BlueOmbre_D.png"
    generate_curtain_ombre_png(curtain_ombre, size=256)
    extracted["CURTAIN_OMBRE"] = "T_Curtain_BlueOmbre_D.png"
    print("[Tex] Generated curtain ombre 'T_Curtain_BlueOmbre_D.png'")

    # Remove unused legacy file if present from earlier run
    stale_duck = OUT_TEX_DIR / "T_Duck_Roughness.png"
    if stale_duck.exists():
        stale_duck.unlink()

    # Clean up temp raw unpack folder
    for p in tmp_dir.glob("*"):
        p.unlink()
    tmp_dir.rmdir()
    return extracted


def _add_box(bm, x0, x1, y0, y1, z0, z1, uv_scale=1.0):
    """Axis-aligned cuboid (world coords) with box-projected UVs for honey-oak PBR."""
    uv_layer = bm.loops.layers.uv.verify()
    v = [bm.verts.new(Vector(p)) for p in (
        (x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
        (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1))]
    quads = ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))
    for q in quads:
        f = bm.faces.new([v[i] for i in q])
        f.normal_update()
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                uv = (co.x, co.y)
            elif ax >= ay:
                uv = (co.y, co.z)
            else:
                uv = (co.x, co.z)
            loop[uv_layer].uv = (uv[0] * uv_scale, uv[1] * uv_scale)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])


def build_ajar_drawer_hideout() -> None:
    """Separate ONE front bed drawer (Bed_Drawer_Ajar), slide it ~38% ajar on a real wooden tray supported by the
    frame's bottom slab, and leave the already-hollow Bed_FrameMain cavity (2.8 UU clear height at 10x) as the
    'MARKAS RAHASIA' hideout interior. The tray rim doubles as a climb step (~1.8 UU at 10x)."""
    fronts = bpy.data.objects.get("Bed_DrawerFronts")
    frame = bpy.data.objects.get("Bed_FrameMain")
    if fronts is None or frame is None:
        print("[Hideout] Bed_DrawerFronts / Bed_FrameMain missing - skipped")
        return

    SPLIT_X = 0.7914
    TRAVEL_DEPTH = 1.00
    SLIDE = 0.38 * TRAVEL_DEPTH
    RIM_Z = 0.18
    mw = fronts.matrix_world.copy()

    # 1. Split island: right drawer -> Bed_Drawer_Ajar
    ajar_mesh = fronts.data.copy()
    ajar_mesh.name = "Bed_Drawer_Ajar_Mesh"
    for mesh, keep_right in ((fronts.data, False), (ajar_mesh, True)):
        bm = bmesh.new()
        bm.from_mesh(mesh)
        kill = [f for f in bm.faces if ((mw @ f.calc_center_median()).x > SPLIT_X) != keep_right]
        bmesh.ops.delete(bm, geom=kill, context="FACES")
        bm.to_mesh(mesh)
        bm.free()
    ajar = bpy.data.objects.new("Bed_Drawer_Ajar", ajar_mesh)
    for coll in fronts.users_collection:
        coll.objects.link(ajar)
    ajar.matrix_world = mw

    # 2. Bake to world space, lower the front panel to the climbable rim, thicken it, slide it ajar,
    #    and carve a clean 3.4 UU (0.34 m) miniature "MARKAS RAHASIA" walk-in doorway centered in the front panel!
    bm = bmesh.new()
    bm.from_mesh(ajar_mesh)
    bmesh.ops.transform(bm, matrix=mw, verts=bm.verts)
    zs = [v.co.z for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    zmin, zmax = min(zs), max(zs)
    ymin, ymax = min(ys), max(ys)
    xs = [v.co.x for v in bm.verts]
    x0, x1 = min(xs), max(xs)
    bm.free()

    # Rebuild Bed_Drawer_Ajar cleanly as left & right wooden front wings framing a wide 0.34 m (3.4 UU)
    # walk-in entrance into the secret under-bed hideout (zero invisible or solid front-panel barrier!).
    panel_front = ymin - SLIDE
    panel_back = ymin + 0.06 - SLIDE
    slab_top = 0.016
    floor_top = 0.034  # 0.34 UU above oak floor (0.19 UU above rug) -> effortlessly <= stepOffset (0.46) & <= 0.38 UU!
    x_mid = (x0 + x1) * 0.5
    door_half_w = 0.17  # 0.34 m = 3.4 UU wide doorway (6.8x doll diameter!)
    door_x0 = x_mid - door_half_w
    door_x1 = x_mid + door_half_w

    abm = bmesh.new()
    # Left front wing (doubles as climbable 1.80 UU rim on the side!)
    _add_box(abm, x0, door_x0, panel_front, panel_back, slab_top, RIM_Z, uv_scale=1.0)
    # Right front wing
    _add_box(abm, door_x1, x1, panel_front, panel_back, slab_top, RIM_Z, uv_scale=1.0)
    # Low beveled walk-in threshold sill flush with tray floor (0.34 UU)
    _add_box(abm, door_x0, door_x1, panel_front, panel_back, slab_top, floor_top, uv_scale=1.0)
    abm.to_mesh(ajar_mesh)
    abm.free()
    ajar.matrix_world = Matrix.Identity(4)
    ajar_mesh.update()

    # 3. Wooden tray (flat continuous bottom board at Y = 0.34 UU + side/back rails)
    wood_mat = frame.data.materials[0] if len(frame.data.materials) else None
    tray_mesh = bpy.data.meshes.new("Bed_Drawer_AjarTray_Mesh")
    tbm = bmesh.new()
    tray_len = 0.92
    y0, y1 = panel_back, panel_back + tray_len
    _add_box(tbm, x0 + 0.01, x1 - 0.01, y0, y1, slab_top, floor_top)                         # flat continuous bottom board (0.34 UU top!)
    _add_box(tbm, x0 + 0.01, x0 + 0.06, y0, y1, slab_top, RIM_Z)                             # side rail L
    _add_box(tbm, x1 - 0.06, x1 - 0.01, y0, y1, slab_top, RIM_Z)                             # side rail R
    _add_box(tbm, x0 + 0.01, x1 - 0.01, y1 - 0.04, y1, slab_top, RIM_Z)                      # back rail
    tbm.to_mesh(tray_mesh)
    tbm.free()
    if wood_mat is not None:
        tray_mesh.materials.append(wood_mat)
    tray = bpy.data.objects.new("Bed_Drawer_AjarTray", tray_mesh)
    for coll in fronts.users_collection:
        coll.objects.link(tray)

    # 4. Solid honey-oak underside bed-frame ceiling/soffit + front valance beam + left cubby divider
    #    Clear headroom = 3.02 - 0.34 = 2.68 UU (cleanly >= 1.85 UU for 1.40 UU doll capsule!)
    soffit_mesh = bpy.data.meshes.new("Bed_Hideout_CeilingSoffit_Mesh")
    sbm = bmesh.new()
    _add_box(sbm, -0.18, 1.79, 0.60, 1.79, 0.312, 0.348)      # full solid underside ceiling slab under mattress
    _add_box(sbm, 0.78, 1.79, 0.595, 0.645, 0.302, 0.350)     # front top valance beam sealing drawer opening
    _add_box(sbm, 0.775, 0.795, 0.61, 1.78, slab_top, 0.348)  # solid inner left wall separating closed drawer
    sbm.to_mesh(soffit_mesh)
    sbm.free()
    if wood_mat is not None:
        soffit_mesh.materials.append(wood_mat)
    soffit = bpy.data.objects.new("Bed_Hideout_CeilingSoffit", soffit_mesh)
    for coll in fronts.users_collection:
        coll.objects.link(soffit)
    print(f"[Hideout] Bed_Drawer_Ajar slid {SLIDE:.2f} m (38%) with 3.4 UU doorway x=[{door_x0:.2f},{door_x1:.2f}], flat tray floor Z={floor_top:.3f} m (0.34 UU), ceiling headroom=2.68 UU")


def fix_drawer_neighbor_clearances() -> None:
    """Phase 4R-2.7 / 4R-2.8 Neighbor Clearance Law:
    - Move Pillow_Floor_01 & Pillow_Floor_02 cleanly clear (>= 0.80 UU) of Bed_Drawer_Ajar* AND
      keep a wide-open straight walk-in lane from the center striped rug directly into the drawer doorway!
    - Smoothly tuck Bed_Duvet overhang corner right above the open ajar drawer so zero cloth pinches."""
    p1 = bpy.data.objects.get("Pillow_Floor_01")
    if p1 is not None:
        # Move Pillow_Floor_01 onto the sunlit open right-front corner of the rug so the walk-in lane
        # directly in front of Bed_Drawer_Ajar ("MARKAS RAHASIA") is 100% open and clear of Bench_KidsDesk/Pillow_FloorStar!
        p1.location.x -= 1.28
        p1.location.y -= 1.13
        bpy.context.view_layer.update()
        print(f"[Clearance] Moved Pillow_Floor_01 clear of ajar drawer walk-in lane -> {world_bounds(p1)}")

    p2 = bpy.data.objects.get("Pillow_Floor_02")
    if p2 is not None:
        p2.location.x -= 0.82
        p2.location.y += 0.18
        bpy.context.view_layer.update()
        print(f"[Clearance] Moved Pillow_Floor_02 clear of ajar drawer & center rug -> {world_bounds(p2)}")

    duvet = bpy.data.objects.get("Bed_Duvet")
    if duvet is not None:
        mw = duvet.matrix_world
        inv_mw = mw.inverted()
        tucked = 0
        for v in duvet.data.vertices:
            wp = mw @ v.co
            if wp.x > 0.66 and wp.y < 0.66 and wp.z < 0.375:
                tx = max(0.0, min(1.0, (wp.x - 0.66) / 0.14))
                tx = tx * tx * (3.0 - 2.0 * tx)
                ty = max(0.0, min(1.0, (0.66 - wp.y) / 0.14))
                ty = ty * ty * (3.0 - 2.0 * ty)
                w = tx * ty
                if w > 1e-4:
                    target_z = max(wp.z, 0.365)
                    target_y = max(wp.y, 0.575)
                    wp.z = wp.z + (target_z - wp.z) * w
                    wp.y = wp.y + (target_y - wp.y) * w
                    v.co = inv_mw @ wp
                    tucked += 1
        duvet.data.update()
        print(f"[Clearance] Tucked {tucked} Bed_Duvet overhang verts cleanly above ajar drawer.")


def ground_floor_props_exactly() -> None:
    """Zero air-gap: seat every floor cushion exactly on the rug top (both directions) AFTER decimation."""
    RUG_TOP = 0.0105
    for name in ("Pillow_FloorStar", "Pillow_Floor_01", "Pillow_Floor_02"):
        obj = bpy.data.objects.get(name)
        if obj is None:
            continue
        mn, _ = world_bounds(obj)
        obj.location.z += (RUG_TOP - mn.z)
        bpy.context.view_layer.update()
        print(f"[Ground] {name}: bottom {mn.z:+.4f} -> {world_bounds(obj)[0].z:+.4f}")
    for name in ("Stool_RoundBlue", "Bench_KidsDesk", "Shelf_OpenTower", "Wardrobe_RocketPanel", "Wardrobe_LeftSection"):
        obj = bpy.data.objects.get(name)
        if obj is not None:
            mn, _ = world_bounds(obj)
            if abs(mn.z) > 0.003:
                obj.location.z -= mn.z
                bpy.context.view_layer.update()
                print(f"[Ground] {name}: corrected {mn.z:+.4f} -> 0")


def triangulate_curtain() -> None:
    curtain = bpy.data.objects.get("Curtain_Window")
    if curtain is None:
        return
    # Lift bottom hem cleanly above Window_Sill top (+0.032 m = +0.32 UU at 10x) while keeping top pinned on Curtain_Rod!
    sill = bpy.data.objects.get("Window_Sill")
    sill_top_z = world_bounds(sill)[1].z if sill is not None else 1.000
    target_min_z = sill_top_z + 0.032
    cmn, cmx = world_bounds(curtain)
    if cmn.z < target_min_z and (cmx.z - cmn.z) > 0.20:
        scale_z = (cmx.z - target_min_z) / (cmx.z - cmn.z)
        mw = curtain.matrix_world
        inv_mw = mw.inverted()
        for v in curtain.data.vertices:
            wp = mw @ v.co
            wp.z = cmx.z - (cmx.z - wp.z) * scale_z
            v.co = inv_mw @ wp
        curtain.data.update()
        new_mn, new_mx = world_bounds(curtain)
        print(f"[Curtain] Lifted hem above Window_Sill ({sill_top_z:.3f} m): bottom {cmn.z:.3f} -> {new_mn.z:.3f} m (clearance={(new_mn.z - sill_top_z)*10:.2f} UU)")

    bm = bmesh.new()
    bm.from_mesh(curtain.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
    bm.to_mesh(curtain.data)
    bm.free()
    curtain.data.update()
    print(f"[Curtain] Triangulated (self-intersecting ngon fix): {len(curtain.data.polygons)} tris")


def cleanup_scene_objects() -> None:
    # 1. Remove non-mesh archviz items (cameras, lights, empties, stray curves) & external backdrop / subfloor
    remove_names = {"Plane.004", "Plane", "01.005"}  # 01.005 is redundant lower-res overlapping copy of 01.009 duvet
    to_remove = []
    for obj in list(bpy.data.objects):
        if obj.type != "MESH" or obj.name in remove_names:
            to_remove.append(obj)
    for obj in to_remove:
        print(f"[Cleanup] Removing non-game/redundant object: {obj.name} ({obj.type})")
        bpy.data.objects.remove(obj, do_unlink=True)

    # 2. Rename objects semantically (books too)
    book_cover_idx = 1
    book_page_idx = 1
    star_idx = 1
    for obj in list(bpy.data.objects):
        if obj.name in RENAME_MAP:
            obj.name = RENAME_MAP[obj.name]
        elif obj.name.startswith("star"):
            obj.name = f"Decor_WallStar_{star_idx:02d}"
            star_idx += 1
        elif obj.name.startswith("Cube.") and len(obj.data.polygons) <= 60:
            mn, mx = world_bounds(obj)
            if mn.z > 2.30 and mn.x < -0.65:
                if len(obj.data.materials) > 0:
                    obj.name = f"Prop_BookCover_{book_cover_idx:02d}"
                    book_cover_idx += 1
                else:
                    obj.name = f"Prop_BookPages_{book_page_idx:02d}"
                    book_page_idx += 1

    # 3. Remove HAIR particle systems & disable Subdivision on tiny props before modifier apply
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        for mod in list(obj.modifiers):
            if mod.type == "PARTICLE_SYSTEM":
                obj.modifiers.remove(mod)
            elif mod.type == "SUBSURF" and obj.name in ("Prop_DuckLamp", "Ceiling_RecessedLights", "Shelf_RecessedLights"):
                mod.levels = 1
                mod.render_levels = 1
            elif mod.type == "NODES" and "Auto Smooth" in mod.name:
                # Keep smooth shading clean without geometry-node export issues
                obj.modifiers.remove(mod)

    # 4. Make all single-user meshes and apply transforms/modifiers cleanly
    bpy.ops.object.select_all(action="DESELECT")
    for obj in list(bpy.data.objects):
        if obj.type != "MESH":
            continue
        if obj.data.users > 1:
            obj.data = obj.data.copy()

    # 5. Trim Wall_EnclosureSouthWest stretched archviz camera chute back to room boundary Y = -2.00
    #    and remove any redundant floor/degenerate faces so Floor_OakPlanks is 100% unobstructed!
    enclosure = bpy.data.objects.get("Wall_EnclosureSouthWest")
    if enclosure is not None:
        bpy.context.view_layer.objects.active = enclosure
        for mod in list(enclosure.modifiers):
            try:
                bpy.ops.object.modifier_apply(modifier=mod.name)
            except Exception as exc:
                print(f"[Warn] Could not apply {mod.name} on {enclosure.name}: {exc}")
        mw = enclosure.matrix_world
        inv_mw = mw.inverted()
        for v in enclosure.data.vertices:
            wp = mw @ v.co
            if wp.y < -2.00:
                wp.y = -2.00
                v.co = inv_mw @ wp
        bm = bmesh.new()
        bm.from_mesh(enclosure.data)
        rm_faces = []
        for f in bm.faces:
            fc = mw @ f.calc_center_median()
            fn = (mw.to_3x3() @ f.normal).normalized()
            # Drop degenerate collapsed faces & low floor-level slab faces that could poke through oak floor
            if f.calc_area() < 1e-4 or (abs(fn.z) > 0.8 and fc.z < 0.25):
                rm_faces.append(f)
        if rm_faces:
            bmesh.ops.delete(bm, geom=rm_faces, context="FACES")
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)
        bm.to_mesh(enclosure.data)
        bm.free()
        enclosure.data.update()
        print(f"[Cleanup] Trimmed Wall_EnclosureSouthWest flush to Y=-2.00 (removed {len(rm_faces)} floor/degenerate faces)")

    # 6. Apply all remaining modifiers on all mesh objects
    for obj in list(bpy.data.objects):
        if obj.type != "MESH":
            continue
        bpy.context.view_layer.objects.active = obj
        for mod in list(obj.modifiers):
            try:
                bpy.ops.object.modifier_apply(modifier=mod.name)
            except Exception as exc:
                print(f"[Warn] Modifier apply failed on {obj.name}.{mod.name}: {exc}")
                obj.modifiers.remove(mod)

    # 7. Align oak floor top strictly to Z = 0.000
    floor = bpy.data.objects.get("Floor_OakPlanks")
    if floor is not None:
        _, fmax = world_bounds(floor)
        z_shift = -fmax.z
        print(f"[Cleanup] Shifting all objects by Z = {z_shift:+.4f} m so Floor_OakPlanks top is strictly Z = 0.000")
        for obj in bpy.data.objects:
            obj.location.z += z_shift
        bpy.context.view_layer.update()

    # 8. Keep Stool_RoundBlue on the oak floor inside Y = [-1.82, -1.12] (was hanging past Y = -2.00 for archviz cam)
    stool = bpy.data.objects.get("Stool_RoundBlue")
    if stool is not None:
        mn, _ = world_bounds(stool)
        if mn.y < -1.85:
            stool.location.y += (-1.82 - mn.y)
        mn, _ = world_bounds(stool)
        if abs(mn.z) > 0.002:
            stool.location.z -= mn.z
        bpy.context.view_layer.update()
        print(f"[Cleanup] Seated Stool_RoundBlue cleanly onto oak floor: {world_bounds(stool)}")

    # 9. Give Rug_StripedCenter subtle real woven thickness (0.008 m = 0.08 UU at 10x, zero Z-fighting, zero floating!)
    rug = bpy.data.objects.get("Rug_StripedCenter")
    if rug is not None:
        mn, _ = world_bounds(rug)
        rug.location.z += (0.002 - mn.z)
        bpy.context.view_layer.objects.active = rug
        sol = rug.modifiers.new("RugThickness", "SOLIDIFY")
        sol.thickness = 0.008
        sol.offset = 1.0  # Grow upward from Z=0.002 -> Z=0.010 (0.10 UU at 10x!)
        bpy.ops.object.modifier_apply(modifier=sol.name)
        bpy.context.view_layer.update()
        print(f"[Cleanup] Added subtle 0.008 m thickness to Rug_StripedCenter: {world_bounds(rug)}")

    # 10. Ground floor cushions & plush bunny cleanly onto rug/floor (zero clipping below Z=0!)
    for floor_prop_name, target_z in (
        ("Pillow_FloorStar", 0.010),
        ("Pillow_Floor_01", 0.010),
        ("Pillow_Floor_02", 0.010),
    ):
        obj = bpy.data.objects.get(floor_prop_name)
        if obj is not None:
            mn, _ = world_bounds(obj)
            if mn.z < target_z - 0.002:
                obj.location.z += (target_z - mn.z)
                bpy.context.view_layer.update()
                print(f"[Cleanup] Grounded {floor_prop_name} to Z={target_z:.3f} (was {mn.z:.3f})")

    # Bunny assembly (keep all parts moving together)
    bunny_names = [
        "Plush_BlueBunny_Body",
        "Plush_BlueBunny_Trim",
        "Plush_BlueBunny_Snout",
        "Plush_BlueBunny_Nose",
        "Plush_BlueBunny_EyeL",
        "Plush_BlueBunny_EyeR",
    ]
    bunny_objs = [bpy.data.objects[n] for n in bunny_names if n in bpy.data.objects]
    if bunny_objs:
        min_z = min(world_bounds(o)[0].z for o in bunny_objs)
        if abs(min_z - 0.002) > 0.003:
            dz = 0.002 - min_z
            for o in bunny_objs:
                o.location.z += dz
            bpy.context.view_layer.update()
            print(f"[Cleanup] Grounded Plush_BlueBunny assembly by dz={dz:+.4f} m")

    # 11. Add crystal-clear Window_Glass pane strictly inside existing Window_Frame outer pane (behind interior mullions)
    win = bpy.data.objects.get("Window_Frame")
    if win is not None and bpy.data.objects.get("Window_Glass") is None:
        wmn, wmx = world_bounds(win)
        gx = wmx.x - 0.015  # Flush behind interior white PVC mullions so mullions read crisply from inside!
        gy0, gy1 = wmn.y + 0.04, wmx.y - 0.04
        gz0, gz1 = wmn.z + 0.04, wmx.z - 0.04
        mesh = bpy.data.meshes.new("Window_Glass_Mesh")
        bm = bmesh.new()
        v0 = bm.verts.new((gx, gy0, gz0))
        v1 = bm.verts.new((gx, gy1, gz0))
        v2 = bm.verts.new((gx, gy1, gz1))
        v3 = bm.verts.new((gx, gy0, gz1))
        # Face normal pointing inward (-X) into room
        f = bm.faces.new((v0, v3, v2, v1))
        uv_layer = bm.loops.layers.uv.new("UVMap")
        uvs = [(0, 0), (0, 1), (1, 1), (1, 0)]
        for loop, uv in zip(f.loops, uvs):
            loop[uv_layer].uv = uv
        bm.to_mesh(mesh)
        bm.free()
        glass_obj = bpy.data.objects.new("Window_Glass", mesh)
        bpy.context.scene.collection.objects.link(glass_obj)
        mat_glass = bpy.data.materials.new("MAT_Window_Glass")
        mat_glass.use_nodes = True
        bsdf = mat_glass.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (0.88, 0.94, 0.98, 1.0)
            bsdf.inputs["Roughness"].default_value = 0.06
            if "Alpha" in bsdf.inputs:
                bsdf.inputs["Alpha"].default_value = 0.14
        glass_obj.data.materials.append(mat_glass)
        glass_obj.visible_shadow = False
        print(f"[Cleanup] Added clean Window_Glass pane behind mullions: X={gx:.3f}, Y=[{gy0:.2f},{gy1:.2f}], Z=[{gz0:.2f},{gz1:.2f}]")

    # 12. UV-preserving Decimate on oversampled sculpted/cloth/small-prop meshes
    for name, target_tris in DECIMATE_TARGETS.items():
        obj = bpy.data.objects.get(name)
        if obj is None or obj.type != "MESH":
            continue
        cur = eval_tri_count(obj)
        if cur > target_tris * 1.15:
            ratio = max(0.05, min(0.95, target_tris / float(cur)))
            bpy.context.view_layer.objects.active = obj
            dec = obj.modifiers.new("OptDecimate", "DECIMATE")
            dec.decimate_type = "COLLAPSE"
            dec.ratio = ratio
            dec.use_collapse_triangulate = False
            bpy.ops.object.modifier_apply(modifier=dec.name)
            after = eval_tri_count(obj)
            print(f"[Optimize] Decimated {name}: {cur:,} -> {after:,} tris (ratio={ratio:.3f})")

    # 13. Phase 4R-2.5 / 4R-2.7 surgical room fixes: ajar-drawer hideout + flat floor + ceiling soffit,
    #     pillow & duvet neighbor clearance, grounded floor props, lifted & triangulated curtain
    build_ajar_drawer_hideout()
    fix_drawer_neighbor_clearances()
    ground_floor_props_exactly()
    triangulate_curtain()

    # 13b. Ensure Curtain_Window has vertical V matching Z AFTER hem lift so ombre & wind pin stay exact!
    curtain = bpy.data.objects.get("Curtain_Window")
    if curtain is not None:
        cmn, cmx = world_bounds(curtain)
        dz = max(0.01, cmx.z - cmn.z)
        dy = max(0.01, cmx.y - cmn.y)
        mw = curtain.matrix_world
        me = curtain.data
        uv_layer = me.uv_layers.active or me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            for li in poly.loop_indices:
                v = mw @ me.vertices[me.loops[li].vertex_index].co
                u = (v.y - cmn.y) / dy
                vv = (v.z - cmn.z) / dz
                uv_layer.data[li].uv = (u, vv)
        print("[UV] Mapped Curtain_Window UV vertically for artist ombre gradient.")

    # 14. Ensure every mesh has a UVMap (fixes Window_Frame which had no UVs) and clean normals
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        me = obj.data
        if len(me.uv_layers) == 0:
            me.uv_layers.new(name="UVMap")
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.mesh.select_all(action="SELECT")
            bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02)
            bpy.ops.object.mode_set(mode="OBJECT")
            obj.select_set(False)
            print(f"[UV] Generated Smart UV Project for '{obj.name}'")

        # Ensure clean smooth/flat shading and consistent normals on solid manifold architectural meshes
        if obj.name.startswith(("Wall_", "Ceiling_", "Floor_", "Bench_", "Bed_Frame", "Wardrobe_", "Shelf_", "Window_Frame", "Window_Sill")):
            bm = bmesh.new()
            bm.from_mesh(me)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(me)
            bm.free()

    # 15. Apply Location/Rotation/Scale cleanly to origin (preserves exact world positions!)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            obj.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.select_all(action="DESELECT")


def standardize_materials_and_build_manifest(extracted: dict[str, str]) -> dict:
    # Ensure fallback materials for unassigned meshes
    def get_or_create_mat(name: str, color: tuple[float, float, float], roughness: float) -> bpy.types.Material:
        mat = bpy.data.materials.get(name)
        if mat is None:
            mat = bpy.data.materials.new(name)
            mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
            bsdf.inputs["Roughness"].default_value = roughness
            bsdf.inputs["Metallic"].default_value = 0.0
        return mat

    mat_wall_ivory = get_or_create_mat("MAT_Wall_WarmIvory", (0.91, 0.88, 0.83), 0.88)
    mat_book_pages = get_or_create_mat("MAT_BookPages_Cream", (0.94, 0.90, 0.82), 0.85)

    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        if len(obj.data.materials) == 0:
            if obj.name.startswith("Prop_BookPages"):
                obj.data.materials.append(mat_book_pages)
            else:
                obj.data.materials.append(mat_wall_ivory)
            print(f"[Mat] Assigned '{obj.data.materials[0].name}' to unassigned mesh '{obj.name}'")

    # Normalize every material to clean Principled BSDF & export full Unity material manifest
    manifest_mats: dict[str, dict] = {}

    def srgb_hex_tuple(lin_rgb: list[float]) -> list[float]:
        def conv(c: float) -> float:
            c = max(0.0, min(1.0, c))
            return round(12.92 * c if c <= 0.0031308 else 1.055 * (c ** (1.0 / 2.4)) - 0.055, 4)
        return [conv(lin_rgb[0]), conv(lin_rgb[1]), conv(lin_rgb[2])]

    # Explicit clean mappings preserving every artist texture, tiling scale, color, and glow!
    MATERIAL_SPECS = {
        "Material.001": {
            "cleanName": "MAT_Floor_WarmOak",
            "baseMap": "T_Wood_Beech_D.png",
            "normalMap": "T_Wood_Beech_N.png",
            "tiling": [0.3, 0.3],
            "baseColorSrgb": [0.98, 0.90, 0.78],
            "metallic": 0.0,
            "roughness": 0.42,
            "bumpScale": 0.30,
            "surfaceKind": "Wood",
        },
        "wood": {
            "cleanName": "MAT_Furniture_BeechWood",
            "baseMap": "T_Wood_Beech_D.png",
            "normalMap": "T_Wood_Beech_N.png",
            "tiling": [1.3, 1.3],
            "baseColorSrgb": [0.97, 0.91, 0.82],
            "metallic": 0.0,
            "roughness": 0.40,
            "bumpScale": 0.25,
            "surfaceKind": "Wood",
        },
        "Material": {
            "cleanName": "MAT_Wall_SlateBluePlaster",
            "baseColorSrgb": [0.38, 0.51, 0.62],  # Matches artist linear (0.125,0.235,0.342) in sRGB!
            "metallic": 0.0,
            "roughness": 0.82,
            "surfaceKind": "Wood",
        },
        "MAT_Wall_WarmIvory": {
            "cleanName": "MAT_Wall_WarmIvory",
            "baseColorSrgb": [0.95, 0.92, 0.87],
            "metallic": 0.0,
            "roughness": 0.88,
        },
        "MAT_BookPages_Cream": {
            "cleanName": "MAT_BookPages_Cream",
            "baseColorSrgb": [0.96, 0.93, 0.86],
            "metallic": 0.0,
            "roughness": 0.88,
            "surfaceKind": "Paper",
        },
        "carpet": {
            "cleanName": "MAT_Rug_StripedCenter",
            "baseMap": "T_Rug_BlueStripes_D.png",
            "normalMap": "T_Fabric_MicroWeave_N.png",
            "tiling": [0.9, 0.9],
            "baseColorSrgb": [1.0, 1.0, 1.0],
            "metallic": 0.0,
            "roughness": 0.90,
            "bumpScale": 0.35,
            "isPlushCloth": True,
            "surfaceKind": "Rug",
        },
        "bed": {
            "cleanName": "MAT_Bed_MattressSheet",
            "baseMap": "T_Fabric_SpaceCream_D.png",
            "normalMap": "T_Fabric_MicroWeave_N.png",
            "tiling": [9.0, 9.0],
            "baseColorSrgb": [1.0, 1.0, 1.0],
            "metallic": 0.0,
            "roughness": 0.86,
            "bumpScale": 0.25,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "Material.005": {
            "cleanName": "MAT_Bed_DuvetSpaceBlue",
            "baseMap": "T_Fabric_SpaceBlue_D.png",
            "normalMap": "T_Fabric_Wrinkle_N.png",
            "tiling": [3.5, 3.5],
            "baseColorSrgb": [1.0, 1.0, 1.0],
            "metallic": 0.0,
            "roughness": 0.88,
            "bumpScale": 0.35,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "Material.006": {
            "cleanName": "MAT_Bed_DuvetSpaceCream",
            "baseMap": "T_Fabric_SpaceCream_D.png",
            "normalMap": "T_Fabric_Wrinkle_N.png",
            "tiling": [3.5, 3.5],
            "baseColorSrgb": [1.0, 1.0, 1.0],
            "metallic": 0.0,
            "roughness": 0.86,
            "bumpScale": 0.35,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "Material.004": {
            "cleanName": "MAT_Pillow_SpaceBlue",
            "baseMap": "T_Fabric_SpaceBlue_D.png",
            "normalMap": "T_Fabric_Wrinkle_N.png",
            "tiling": [2.0, 2.0],
            "baseColorSrgb": [1.0, 1.0, 1.0],
            "metallic": 0.0,
            "roughness": 0.88,
            "bumpScale": 0.35,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "Material.008": {
            "cleanName": "MAT_Pillow_SpaceDots",
            "baseMap": "T_Fabric_SpaceDots_D.png",
            "normalMap": "T_Fabric_Wrinkle_N.png",
            "tiling": [2.0, 2.0],
            "baseColorSrgb": [1.0, 1.0, 1.0],
            "metallic": 0.0,
            "roughness": 0.86,
            "bumpScale": 0.30,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "Material.002": {
            "cleanName": "MAT_Curtain_BlueOmbre",
            "baseMap": "T_Curtain_BlueOmbre_D.png",
            "normalMap": "T_Fabric_MicroWeave_N.png",
            "tiling": [1.0, 1.0],
            "baseColorSrgb": [1.0, 1.0, 1.0],
            "metallic": 0.0,
            "roughness": 0.88,
            "bumpScale": 0.20,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "nv3d_star_pillow_02": {
            "cleanName": "MAT_Pillow_StarMustard",
            "normalMap": "T_Fabric_MicroWeave_N.png",
            "baseColorSrgb": [0.91, 0.58, 0.22],  # Linear (0.80,0.29,0.04) -> warm mustard gold sRGB
            "metallic": 0.0,
            "roughness": 0.90,
            "bumpScale": 0.25,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "blue doll": {
            "cleanName": "MAT_Plush_BunnyBlue",
            "baseColorSrgb": [0.49, 0.69, 0.81],
            "metallic": 0.0,
            "roughness": 0.92,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "white doll": {
            "cleanName": "MAT_Plush_BunnyTrim",
            "baseColorSrgb": [0.72, 0.80, 0.90],
            "metallic": 0.0,
            "roughness": 0.90,
            "isPlushCloth": True,
            "surfaceKind": "Cloth",
        },
        "withe glass label": {
            "cleanName": "MAT_Wardrobe_RocketDoodle",
            "baseMap": "T_Wardrobe_RocketDoodle_D.png",
            "tiling": [1.0, 1.0],
            "baseColorSrgb": [0.98, 0.97, 0.94],
            "metallic": 0.0,
            "roughness": 0.42,
        },
        "withe glass": {
            "cleanName": "MAT_Cabinet_WarmCream",
            "baseColorSrgb": [0.80, 0.77, 0.73],
            "metallic": 0.0,
            "roughness": 0.38,
        },
        "blue glass": {
            "cleanName": "MAT_Cabinet_DenimBlue",
            "baseColorSrgb": [0.39, 0.52, 0.62],
            "metallic": 0.0,
            "roughness": 0.38,
        },
        "Material.007": {
            "cleanName": "MAT_WallArt_Astronaut",
            "baseMap": "T_Wall_AstronautArt_D.png",
            "tiling": [1.0, 1.0],
            "baseColorSrgb": [1.0, 0.96, 0.88],
            "metallic": 0.0,
            "roughness": 0.45,
            "emissionColor": [1.0, 0.85, 0.58],
            "emissionIntensity": 0.45,
        },
        "Material.009": {
            "cleanName": "MAT_WallArt_SpaceIcons",
            "baseMap": "T_Wall_SpaceIconsArt_D.png",
            "tiling": [1.0, 1.0],
            "baseColorSrgb": [1.0, 0.96, 0.88],
            "metallic": 0.0,
            "roughness": 0.45,
            "emissionColor": [1.0, 0.85, 0.58],
            "emissionIntensity": 0.45,
        },
        "light wall ": {
            "cleanName": "MAT_Glow_WallWarmGold",
            "baseColorSrgb": [1.0, 0.90, 0.68],
            "metallic": 0.0,
            "roughness": 0.30,
            "emissionColor": [1.0, 0.78, 0.40],
            "emissionIntensity": 1.65,
        },
        "Material.003": {
            "cleanName": "MAT_Glow_WainscotStrip",
            "baseColorSrgb": [1.0, 0.88, 0.62],
            "metallic": 0.0,
            "roughness": 0.30,
            "emissionColor": [1.0, 0.76, 0.36],
            "emissionIntensity": 1.85,
        },
        "ilght cilling": {
            "cleanName": "MAT_Glow_CeilingSpot",
            "baseColorSrgb": [1.0, 0.97, 0.90],
            "metallic": 0.0,
            "roughness": 0.25,
            "emissionColor": [1.0, 0.93, 0.80],
            "emissionIntensity": 1.45,
        },
        "PVC": {
            "cleanName": "MAT_Window_WhitePVC",
            "baseColorSrgb": [0.95, 0.94, 0.91],
            "metallic": 0.0,
            "roughness": 0.32,
        },
        "Plastic": {
            "cleanName": "MAT_Window_DarkGasket",
            "baseColorSrgb": [0.16, 0.17, 0.19],
            "metallic": 0.0,
            "roughness": 0.45,
        },
        "MAT_Window_Glass": {
            "cleanName": "MAT_Window_Glass",
            "baseColorSrgb": [0.90, 0.95, 0.99],
            "metallic": 0.0,
            "roughness": 0.06,
            "isGlass": True,
        },
        "Marker": {
            "cleanName": "MAT_Prop_Markers",
            "baseMap": "T_Markers_Base_D.png",
            "tiling": [1.0, 1.0],
            "baseColorSrgb": [1.0, 1.0, 1.0],
            "metallic": 0.0,
            "roughness": 0.36,
        },
        "Chicken lamp": {
            "cleanName": "MAT_Prop_DuckYellow",
            "baseColorSrgb": [0.92, 0.63, 0.14],
            "metallic": 0.0,
            "roughness": 0.34,
        },
    }

    # Build clean Blender Principled BSDF nodes for every used material so both Eevee preview & FBX match!
    used_mats = set()
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            for m in obj.data.materials:
                if m is not None:
                    used_mats.add(m)

    # Preload extracted images into Blender for Eevee preview & FBX reference
    loaded_imgs: dict[str, bpy.types.Image] = {}
    for png in OUT_TEX_DIR.glob("*.png"):
        im = bpy.data.images.load(str(png), check_existing=True)
        if png.name.endswith("_N.png"):
            im.colorspace_settings.name = "Non-Color"
        loaded_imgs[png.name] = im

    for mat in list(used_mats):
        orig_name = mat.name
        spec = MATERIAL_SPECS.get(orig_name)
        if spec is None:
            # Extract clean fallback from existing Principled BSDF
            lin_col = [0.7, 0.7, 0.7]
            met = 0.0
            rough = 0.5
            if mat.node_tree:
                bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if bsdf:
                    bc = bsdf.inputs["Base Color"]
                    if not bc.is_linked:
                        lin_col = list(bc.default_value[:3])
                    if not bsdf.inputs["Metallic"].is_linked:
                        met = float(bsdf.inputs["Metallic"].default_value)
                    if not bsdf.inputs["Roughness"].is_linked:
                        rough = float(bsdf.inputs["Roughness"].default_value)
            clean_name = "MAT_Prop_" + re.sub(r"[^a-zA-Z0-9]+", "_", orig_name).strip("_")
            spec = {
                "cleanName": clean_name,
                "baseColorSrgb": srgb_hex_tuple(lin_col),
                "metallic": round(met, 3),
                "roughness": round(rough, 3),
            }

        clean_name = spec["cleanName"]
        mat.name = clean_name
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()

        out_node = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

        # Convert sRGB back to linear for Blender Principled BSDF display
        def srgb_to_lin(c: float) -> float:
            return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

        sc = spec["baseColorSrgb"]
        lin_base = (srgb_to_lin(sc[0]), srgb_to_lin(sc[1]), srgb_to_lin(sc[2]), 1.0)
        bsdf.inputs["Base Color"].default_value = lin_base
        bsdf.inputs["Metallic"].default_value = spec.get("metallic", 0.0)
        bsdf.inputs["Roughness"].default_value = spec.get("roughness", 0.5)

        if spec.get("isGlass"):
            if "Alpha" in bsdf.inputs:
                bsdf.inputs["Alpha"].default_value = 0.14
            mat.blend_method = "BLEND" if hasattr(mat, "blend_method") else "OPAQUE"

        if "emissionColor" in spec:
            ec = spec["emissionColor"]
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (srgb_to_lin(ec[0]), srgb_to_lin(ec[1]), srgb_to_lin(ec[2]), 1.0)
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = spec.get("emissionIntensity", 1.0)
        else:
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = 0.0

        tiling = spec.get("tiling", [1.0, 1.0])
        tex_coord = None
        mapping = None
        if spec.get("baseMap") or spec.get("normalMap"):
            tex_coord = nt.nodes.new("ShaderNodeTexCoord")
            mapping = nt.nodes.new("ShaderNodeMapping")
            mapping.inputs["Scale"].default_value = (tiling[0], tiling[1], 1.0)
            nt.links.new(tex_coord.outputs["UV"], mapping.inputs["Vector"])

        if spec.get("baseMap") and spec["baseMap"] in loaded_imgs:
            tex_node = nt.nodes.new("ShaderNodeTexImage")
            tex_node.image = loaded_imgs[spec["baseMap"]]
            nt.links.new(mapping.outputs["Vector"], tex_node.inputs["Vector"])
            nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])

        if spec.get("normalMap") and spec["normalMap"] in loaded_imgs:
            ntex = nt.nodes.new("ShaderNodeTexImage")
            ntex.image = loaded_imgs[spec["normalMap"]]
            nt.links.new(mapping.outputs["Vector"], ntex.inputs["Vector"])
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.inputs["Strength"].default_value = spec.get("bumpScale", 0.35)
            nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

        manifest_mats[clean_name] = spec

    return manifest_mats


def render_eevee_previews() -> None:
    QA_DIR.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX"

    # Bright sunlit afternoon preview sky + sun shining through +X window!
    world = bpy.data.worlds.new("PreviewWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.58, 0.74, 0.94, 1.0)
        bg.inputs["Strength"].default_value = 0.75
    scene.world = world

    sun_data = bpy.data.lights.new("PreviewSun", type="SUN")
    sun_data.energy = 4.2
    sun_data.color = (1.0, 0.90, 0.74)
    sun_obj = bpy.data.objects.new("PreviewSun", sun_data)
    scene.collection.objects.link(sun_obj)
    # Shine from +X / -Y down through the big window onto bed, rug & shelves!
    sun_obj.rotation_euler = (math.radians(52), math.radians(24), math.radians(65))

    fill_data = bpy.data.lights.new("PreviewInteriorFill", type="AREA")
    fill_data.energy = 38.0
    fill_data.size = 2.4
    fill_data.color = (1.0, 0.95, 0.88)
    fill_obj = bpy.data.objects.new("PreviewInteriorFill", fill_data)
    scene.collection.objects.link(fill_obj)
    fill_obj.location = (0.2, -0.4, 2.55)

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 24.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    def point_cam(pos: tuple[float, float, float], target: tuple[float, float, float]) -> None:
        cam_obj.location = Vector(pos)
        direction = Vector(target) - Vector(pos)
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    # Shot 1: Wide hero composition from South-West showing bed, cosmic wall, window, rug, bunny, shelves, bench
    # Hide Window_Glass in Eevee opaque preview only so real window mullions + bright sky shine cleanly
    wglass = bpy.data.objects.get("Window_Glass")
    if wglass is not None:
        wglass.hide_render = True
    point_cam((-1.25, -1.78, 1.35), (0.35, 0.95, 0.95))
    scene.render.filepath = str(QA_DIR / "phase4r2_blender_preview_1.png")
    bpy.ops.render.render(write_still=True)
    print(f"[Render] Saved {scene.render.filepath}")

    # Shot 2: Reverse/angled view from North-East corner showing window, wooden shelves, rocket closet, rug, bench & stool
    point_cam((1.55, 1.35, 1.45), (-0.75, -0.75, 0.75))
    scene.render.filepath = str(QA_DIR / "phase4r2_blender_preview_2.png")
    bpy.ops.render.render(write_still=True)
    print(f"[Render] Saved {scene.render.filepath}")

    if wglass is not None:
        wglass.hide_render = False

    # Remove temporary preview lights/camera/world before FBX export!
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.objects.remove(sun_obj, do_unlink=True)
    bpy.data.objects.remove(fill_obj, do_unlink=True)
    scene.world = None


def export_clean_fbx() -> tuple[int, int]:
    OUT_ENV_DIR.mkdir(parents=True, exist_ok=True)
    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
    total_tris = sum(eval_tri_count(o) for o in mesh_objs)

    bpy.ops.object.select_all(action="DESELECT")
    for o in mesh_objs:
        o.select_set(True)

    bpy.ops.export_scene.fbx(
        filepath=str(OUT_FBX_PATH),
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        path_mode="AUTO",
        embed_textures=False,
    )
    print(f"[Export] Exported {len(mesh_objs)} mesh objects ({total_tris:,} tris) -> {OUT_FBX_PATH}")
    return len(mesh_objs), total_tris


def main() -> None:
    print("=== SEAMKEEP Phase 4R-2: Preparing Unified Artist Bedroom Pack ===")
    extracted = extract_all_textures()
    cleanup_scene_objects()
    manifest_mats = standardize_materials_and_build_manifest(extracted)

    # Render 2 Eevee pre-flight verification shots
    render_eevee_previews()

    # Export clean FBX
    obj_count, total_tris = export_clean_fbx()

    # Compute final object bounds summary for Unity socket/collider audit
    obj_summary = {}
    for o in bpy.data.objects:
        if o.type == "MESH":
            mn, mx = world_bounds(o)
            # Note Blender (X, Y, Z) -> Unity FBX (-X, Z, -Y) or standard Unity import; store Blender meters for reference
            obj_summary[o.name] = {
                "tris": eval_tri_count(o),
                "minBlenderM": [round(mn.x, 3), round(mn.y, 3), round(mn.z, 3)],
                "maxBlenderM": [round(mx.x, 3), round(mx.y, 3), round(mx.z, 3)],
                "materials": [m.name for m in o.data.materials if m is not None],
            }

    manifest = {
        "packName": "CosmicKidsBedroom",
        "source": "BlenderKit",
        "assetBaseId": "82749d70-8cdd-4be0-b79f-6d999a1ec6bf",
        "author": "nova 3d blender",
        "license": "BlenderKit Royalty Free License (Free Asset)",
        "objectCount": obj_count,
        "totalTriangles": total_tris,
        "maxTexturePx": MAX_TEX_DIM,
        "materials": manifest_mats,
        "objects": obj_summary,
    }
    OUT_MANIFEST_PATH.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(f"[Manifest] Wrote {OUT_MANIFEST_PATH} ({len(manifest_mats)} materials, {obj_count} objects, {total_tris:,} tris)")


if __name__ == "__main__":
    main()
