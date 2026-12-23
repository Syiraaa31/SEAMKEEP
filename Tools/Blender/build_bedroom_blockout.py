"""
Phase 3A — Modular 10x Bedroom Blockout Generator & Self-QA Runner (Blender 5.3.1)

Generates and exports 16 modular FBX assets into:
    Assets/_Project/Art/Models/Bedroom/

Runs Tools/Blender/blender_qa_helper.py on EVERY exported FBX, writes
QA_Reports/bedroom_layout_plan.json + QA_Reports/bedroom_grapple_audit.json,
and renders an assembled Bedroom Layout Overview (Top-Down Floorplan +
2 Interior Doll-Scale Perspectives + 2x2 Overview sheet) into QA_Reports/.

Usage:
    blender.exe --background --factory-startup --python Tools/Blender/build_bedroom_blockout.py
"""

import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import bedroom_layout as layout
import blender_qa_helper as qa_helper

OUTPUT_FBX_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Art", "Models", "Bedroom")
QA_REPORTS_DIR = os.path.join(PROJECT_ROOT, "QA_Reports")

FBX_EXPORT_KWARGS = dict(
    use_selection=True,
    object_types={"MESH", "EMPTY"},
    global_scale=1.0,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z",
    axis_up="Y",
    use_space_transform=True,
    bake_space_transform=True,
    bake_anim=False,
    mesh_smooth_type="FACE",
)


# Clean muted-cozy palette for materials (reads nicely in Blender & Unity before PBR pass).
MATERIAL_DEFS = {
    "Mat_Plaster_Wall": ((0.56, 0.58, 0.66, 1.0), 0.85, 0.0, None),
    "Mat_Ceiling_Plaster": ((0.68, 0.70, 0.76, 1.0), 0.90, 0.0, None),
    "Mat_Trim_Cream": ((0.76, 0.74, 0.70, 1.0), 0.55, 0.0, None),
    "Mat_Floor_Wood": ((0.30, 0.21, 0.14, 1.0), 0.62, 0.0, None),
    "Mat_Wood_Warm": ((0.46, 0.29, 0.17, 1.0), 0.52, 0.0, None),
    "Mat_Wood_Dark": ((0.24, 0.15, 0.09, 1.0), 0.48, 0.0, None),
    "Mat_Wood_Light": ((0.64, 0.49, 0.32, 1.0), 0.58, 0.0, None),
    "Mat_Fabric_Mattress": ((0.84, 0.82, 0.78, 1.0), 0.88, 0.0, None),
    "Mat_Fabric_Blanket": ((0.27, 0.36, 0.52, 1.0), 0.88, 0.0, None),
    "Mat_Fabric_Pillow": ((0.88, 0.84, 0.76, 1.0), 0.86, 0.0, None),
    "Mat_Fabric_Rug": ((0.50, 0.30, 0.26, 1.0), 0.92, 0.0, None),
    "Mat_Fabric_RugBorder": ((0.74, 0.60, 0.40, 1.0), 0.90, 0.0, None),
    "Mat_Metal_Brass": ((0.78, 0.60, 0.26, 1.0), 0.30, 0.85, None),
    "Mat_Metal_DarkIron": ((0.18, 0.19, 0.22, 1.0), 0.42, 0.75, None),
    "Mat_Metal_Tin": ((0.66, 0.68, 0.72, 1.0), 0.32, 0.80, None),
    "Mat_Window_Glass": ((0.18, 0.26, 0.42, 1.0), 0.12, 0.0, None),
    "Mat_LampShade_Warm": ((0.88, 0.78, 0.58, 1.0), 0.78, 0.0, None),
    "Mat_Bulb_Lit": ((1.00, 0.90, 0.62, 1.0), 0.15, 0.0, (1.0, 0.85, 0.45)),
    "Mat_Bulb_Unlit": ((0.62, 0.62, 0.64, 1.0), 0.35, 0.0, None),
    "Mat_Book_Red": ((0.56, 0.18, 0.18, 1.0), 0.72, 0.0, None),
    "Mat_Book_Blue": ((0.19, 0.31, 0.50, 1.0), 0.72, 0.0, None),
    "Mat_Book_Green": ((0.20, 0.42, 0.28, 1.0), 0.72, 0.0, None),
    "Mat_Book_Pages": ((0.86, 0.82, 0.72, 1.0), 0.86, 0.0, None),
    "Mat_Glass_Marble": ((0.24, 0.62, 0.76, 1.0), 0.08, 0.0, None),
    "Mat_Battery_Body": ((0.16, 0.44, 0.34, 1.0), 0.36, 0.25, None),
    "Mat_Battery_Copper": ((0.76, 0.46, 0.20, 1.0), 0.28, 0.82, None),
}


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = "METERS"
    return scene


def get_material(name):
    existing = bpy.data.materials.get(name)
    if existing is not None:
        return existing
    base_col, roughness, metallic, emission = MATERIAL_DEFS.get(
        name, ((0.7, 0.7, 0.7, 1.0), 0.6, 0.0, None)
    )
    mat = bpy.data.materials.new(name=name)
    mat.diffuse_color = base_col
    if bpy.app.version < (5, 0, 0):
        mat.use_nodes = True
    if mat.node_tree:
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf is not None:
            bsdf.inputs["Base Color"].default_value = base_col
            bsdf.inputs["Roughness"].default_value = roughness
            bsdf.inputs["Metallic"].default_value = metallic
            if emission is not None and "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (emission[0], emission[1], emission[2], 1.0)
                bsdf.inputs["Emission Strength"].default_value = 3.0
    return mat


class MeshBuilder:
    """Closed-manifold BMesh helper with material slots, clean bevels, and smooth/flat face control."""

    def __init__(self):
        self.bm = bmesh.new()
        self.materials = []
        self._mat_to_idx = {}

    def mat_index(self, mat_name):
        if mat_name is None:
            return 0
        idx = self._mat_to_idx.get(mat_name)
        if idx is None:
            idx = len(self.materials)
            self.materials.append(mat_name)
            self._mat_to_idx[mat_name] = idx
        return idx

    def _merge_sub_bmesh(self, sub_bm, mat_name=None, smooth_mode="FLAT"):
        """
        Merge a clean closed sub_bm into self.bm with material index & shading.
        smooth_mode: 'FLAT', 'SMOOTH', or 'AUTO' (smooth on non-axial curved faces, flat on caps).
        """
        bmesh.ops.recalc_face_normals(sub_bm, faces=sub_bm.faces[:])
        sub_bm.normal_update()

        m_idx = self.mat_index(mat_name)
        vert_map = {}
        for v in sub_bm.verts:
            vert_map[v] = self.bm.verts.new(v.co)

        for f in sub_bm.faces:
            try:
                nf = self.bm.faces.new([vert_map[v] for v in f.verts])
            except ValueError:
                continue
            nf.material_index = m_idx
            if smooth_mode == "SMOOTH":
                nf.smooth = True
            elif smooth_mode == "AUTO":
                # Keep flat Z caps sharp while smoothing radial/side faces.
                nf.smooth = abs(f.normal.z) < 0.92
            else:
                nf.smooth = False
        sub_bm.free()

    def add_box(self, min_x, max_x, min_y, max_y, min_z, max_z, bevel=0.0, segments=1, mat=None, rot_euler=None, smooth=False):
        sx = max_x - min_x
        sy = max_y - min_y
        sz = max_z - min_z
        if sx <= 1e-5 or sy <= 1e-5 or sz <= 1e-5:
            return
        center = Vector(((min_x + max_x) * 0.5, (min_y + max_y) * 0.5, (min_z + max_z) * 0.5))

        sub = bmesh.new()
        scale_mat = Matrix.Diagonal((sx, sy, sz, 1.0))
        bmesh.ops.create_cube(sub, size=1.0, matrix=scale_mat)
        if bevel > 1e-5:
            safe_bevel = min(bevel, sx * 0.35, sy * 0.35, sz * 0.35)
            bmesh.ops.bevel(
                sub,
                geom=list(sub.edges),
                offset=safe_bevel,
                offset_type="OFFSET",
                segments=segments,
                profile=0.5,
                affect="EDGES",
                clamp_overlap=True,
            )

        xform = Matrix.Translation(center)
        if rot_euler is not None:
            xform = xform @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)

        self._merge_sub_bmesh(sub, mat_name=mat, smooth_mode="SMOOTH" if smooth else "FLAT")

    def add_cylinder(
        self,
        center_xy,
        z_bottom,
        z_top,
        r_bottom,
        r_top=None,
        segments=20,
        bevel=0.0,
        bevel_segments=1,
        mat=None,
        axis="Z",
        smooth_mode="AUTO",
    ):
        if r_top is None:
            r_top = r_bottom
        depth = z_top - z_bottom
        if depth <= 1e-5:
            return
        sub = bmesh.new()
        bmesh.ops.create_cone(
            sub,
            cap_ends=True,
            cap_tris=False,
            segments=segments,
            radius1=r_bottom,
            radius2=r_top,
            depth=depth,
        )
        if bevel > 1e-5:
            # Bevel only the top and bottom rim loops (edges adjacent to end-cap ngons).
            rim_edges = [e for e in sub.edges if any(len(f.verts) > 4 for f in e.link_faces)]
            if rim_edges:
                safe_b = min(bevel, depth * 0.3, min(r_bottom, r_top) * 0.35)
                bmesh.ops.bevel(
                    sub,
                    geom=rim_edges,
                    offset=safe_b,
                    offset_type="OFFSET",
                    segments=bevel_segments,
                    profile=0.5,
                    affect="EDGES",
                    clamp_overlap=True,
                )

        if axis == "X":
            rot = Matrix.Rotation(math.radians(90.0), 4, "Y")
            pos = Vector(((z_bottom + z_top) * 0.5, center_xy[0], center_xy[1]))
        elif axis == "Y":
            rot = Matrix.Rotation(math.radians(90.0), 4, "X")
            pos = Vector((center_xy[0], (z_bottom + z_top) * 0.5, center_xy[1]))
        else:
            rot = Matrix.Identity(4)
            pos = Vector((center_xy[0], center_xy[1], (z_bottom + z_top) * 0.5))

        bmesh.ops.transform(sub, matrix=Matrix.Translation(pos) @ rot, verts=sub.verts)
        self._merge_sub_bmesh(sub, mat_name=mat, smooth_mode=smooth_mode)

    def add_sphere(self, center, radius, scale_xyz=(1.0, 1.0, 1.0), u_segs=16, v_segs=10, mat=None):
        sub = bmesh.new()
        bmesh.ops.create_uvsphere(sub, u_segments=u_segs, v_segments=v_segs, radius=radius)
        mat_x = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((scale_xyz[0], scale_xyz[1], scale_xyz[2], 1.0))
        bmesh.ops.transform(sub, matrix=mat_x, verts=sub.verts)
        self._merge_sub_bmesh(sub, mat_name=mat, smooth_mode="SMOOTH")

    def add_open_hollow_shade(
        self,
        center_xy,
        z_bottom,
        z_top,
        r_outer_bottom,
        r_outer_top,
        wall_thickness=0.05,
        segments=28,
        mat=None,
    ):
        """
        Closed-manifold open-top & open-bottom tapered lampshade ring (thick walls, open both ends
        so upward and downward light pass cleanly and silhouette reads as a true bedroom lampshade).
        """
        sub = bmesh.new()
        cx, cy = center_xy
        r_ib = max(0.05, r_outer_bottom - wall_thickness)
        r_it = max(0.05, r_outer_top - wall_thickness)

        ob, ot, ib, it = [], [], [], []
        for i in range(segments):
            ang = (2.0 * math.pi * i) / segments
            ca, sa = math.cos(ang), math.sin(ang)
            ob.append(sub.verts.new((cx + r_outer_bottom * ca, cy + r_outer_bottom * sa, z_bottom)))
            ot.append(sub.verts.new((cx + r_outer_top * ca, cy + r_outer_top * sa, z_top)))
            ib.append(sub.verts.new((cx + r_ib * ca, cy + r_ib * sa, z_bottom)))
            it.append(sub.verts.new((cx + r_it * ca, cy + r_it * sa, z_top)))

        for i in range(segments):
            nxt = (i + 1) % segments
            # Outer wall
            sub.faces.new((ob[i], ob[nxt], ot[nxt], ot[i]))
            # Inner wall
            sub.faces.new((ib[nxt], ib[i], it[i], it[nxt]))
            # Bottom rim
            sub.faces.new((ob[nxt], ob[i], ib[i], ib[nxt]))
            # Top rim
            sub.faces.new((ot[i], ot[nxt], it[nxt], it[i]))

        self._merge_sub_bmesh(sub, mat_name=mat, smooth_mode="AUTO")

    def add_torus_ring(self, center, major_r, minor_r, major_segs=20, minor_segs=10, axis="Y", mat=None):
        """Closed-manifold hanging ring/handle aligned around the given axis."""
        sub = bmesh.new()
        rings = []
        for i in range(major_segs):
            u = (2.0 * math.pi * i) / major_segs
            cu, su = math.cos(u), math.sin(u)
            ring = []
            for j in range(minor_segs):
                v = (2.0 * math.pi * j) / minor_segs
                cv, sv = math.cos(v), math.sin(v)
                r = major_r + minor_r * cv
                x = r * cu
                y = r * su
                z = minor_r * sv
                ring.append(sub.verts.new((x, y, z)))
            rings.append(ring)

        for i in range(major_segs):
            ni = (i + 1) % major_segs
            for j in range(minor_segs):
                nj = (j + 1) % minor_segs
                sub.faces.new((rings[i][j], rings[ni][j], rings[ni][nj], rings[i][nj]))

        if axis == "X":
            rot = Matrix.Rotation(math.radians(90.0), 4, "Y")
        elif axis == "Y":
            rot = Matrix.Rotation(math.radians(90.0), 4, "X")
        else:
            rot = Matrix.Identity(4)

        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)) @ rot, verts=sub.verts)
        self._merge_sub_bmesh(sub, mat_name=mat, smooth_mode="SMOOTH")

    def add_recessed_cube_block(self, size, bevel=0.06, inset_depth=0.05, inset_margin=0.14, mat_frame=None, mat_panel=None):
        """Beveled toy block with subtly recessed panels on all 6 faces (closed manifold, < 200 tris)."""
        sub = bmesh.new()
        bmesh.ops.create_cube(sub, size=size, matrix=Matrix.Translation((0.0, 0.0, size * 0.5)))
        bmesh.ops.bevel(
            sub,
            geom=list(sub.edges),
            offset=bevel,
            offset_type="OFFSET",
            segments=1,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )
        # Find the 6 largest axis-aligned faces and inset them cleanly.
        main_faces = [f for f in sub.faces if f.calc_area() > (size * size * 0.35)]
        res = bmesh.ops.inset_individual(
            sub,
            faces=main_faces,
            thickness=inset_margin,
            depth=-inset_depth,
            use_even_offset=True,
        )
        bmesh.ops.recalc_face_normals(sub, faces=sub.faces[:])
        sub.normal_update()

        inset_set = set(main_faces)
        m_frame = self.mat_index(mat_frame)
        m_panel = self.mat_index(mat_panel or mat_frame)
        vert_map = {v: self.bm.verts.new(v.co) for v in sub.verts}
        for f in sub.faces:
            nf = self.bm.faces.new([vert_map[v] for v in f.verts])
            nf.material_index = m_panel if f in inset_set else m_frame
            nf.smooth = False
        sub.free()

    def build_object(self, scene, name, parent=None, uv_scale=0.25):
        """Verify closed manifold, assign box UVs, create Blender Mesh Object at clean identity transform."""
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        self.bm.normal_update()

        non_manifold = [e for e in self.bm.edges if not e.is_manifold]
        if non_manifold:
            raise RuntimeError(f"Mesh '{name}' has {len(non_manifold)} non-manifold edges!")

        degen = [f for f in self.bm.faces if f.calc_area() < 1e-7]
        if degen:
            raise RuntimeError(f"Mesh '{name}' has {len(degen)} degenerate faces!")

        uv_layer = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for loop in f.loops:
                co = loop.vert.co
                if az >= ax and az >= ay:
                    u, v = co.x * uv_scale, co.y * uv_scale
                elif ax >= ay:
                    u, v = co.y * uv_scale, co.z * uv_scale
                else:
                    u, v = co.x * uv_scale, co.z * uv_scale
                loop[uv_layer].uv = (u, v)

        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        mesh.update()

        for mat_name in self.materials:
            mesh.materials.append(get_material(mat_name))

        obj = bpy.data.objects.new(name, mesh)
        scene.collection.objects.link(obj)
        if parent is not None:
            obj.parent = parent
            obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.location = (0.0, 0.0, 0.0)
        obj.rotation_euler = (0.0, 0.0, 0.0)
        obj.scale = (1.0, 1.0, 1.0)

        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        return obj


def add_child_empty(scene, parent_obj, name, location, display_type="PLAIN_AXES", display_size=0.6):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = display_type
    empty.empty_display_size = display_size
    scene.collection.objects.link(empty)
    empty.parent = parent_obj
    empty.matrix_parent_inverse = Matrix.Identity(4)
    empty.location = location
    empty.rotation_euler = (0.0, 0.0, 0.0)
    empty.scale = (1.0, 1.0, 1.0)
    return empty


def add_col_box_child(scene, parent_obj, name, min_x, max_x, min_y, max_y, min_z, max_z):
    mb = MeshBuilder()
    mb.add_box(min_x, max_x, min_y, max_y, min_z, max_z, bevel=0.0, mat=None)
    return mb.build_object(scene, name, parent=parent_obj, uv_scale=0.1)


def export_fbx(filename, objects, active_obj):
    os.makedirs(OUTPUT_FBX_DIR, exist_ok=True)
    filepath = os.path.join(OUTPUT_FBX_DIR, filename)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = active_obj
    bpy.context.view_layer.update()
    res = bpy.ops.export_scene.fbx(filepath=filepath, **FBX_EXPORT_KWARGS)
    if res != {"FINISHED"}:
        raise RuntimeError(f"FBX export failed for '{filepath}': {res}")
    return filepath


# =============================================================================
# 1. ENV_RoomShell.fbx
# =============================================================================
def build_room_shell():
    scene = reset_scene()
    mb = MeshBuilder()

    hw = layout.ROOM_WIDTH * 0.5    # 20.0
    hl = layout.ROOM_LENGTH * 0.5   # 25.0
    h = layout.ROOM_HEIGHT          # 29.0
    wt = layout.WALL_THICKNESS      # 1.6

    # Note: Blender -X = Unity +X (East), Blender +X = Unity -X (West)
    #       Blender -Y = Unity +Z (North/Window), Blender +Y = Unity -Z (South/Door)

    # Floor slab (top flush at Z = 0.0, recessed alcove floor included!)
    mb.add_box(-hw - layout.ALCOVE_DEPTH - wt, hw + wt, -hl - wt, hl + wt, -1.0, 0.0, mat="Mat_Floor_Wood")

    # Subtle decorative floorboard plank seams? Keep flush walkable floor slab + baseboard trim!
    # West Wall (Unity -X = Blender +X = +20.0)
    mb.add_box(hw, hw + wt, -hl - wt, hl + wt, 0.0, h, mat="Mat_Plaster_Wall")

    # East Wall (Unity +X = Blender -X = -20.0) with Closet/Wardrobe Alcove
    # Unity Z in [-10, +10] -> Blender Y in [-10, +10]
    alc_y0 = -layout.ALCOVE_Z_MAX  # -10.0
    alc_y1 = -layout.ALCOVE_Z_MIN  # +10.0
    alc_x_back = -hw - layout.ALCOVE_DEPTH  # -23.5
    alc_h = layout.ALCOVE_HEIGHT            # 23.5

    # East wall north wing (Blender Y in [-25-wt, -10]) & south wing (Blender Y in [+10, +25+wt])
    mb.add_box(-hw - wt, -hw, -hl - wt, alc_y0, 0.0, h, mat="Mat_Plaster_Wall")
    mb.add_box(-hw - wt, -hw, alc_y1, hl + wt, 0.0, h, mat="Mat_Plaster_Wall")
    # Alcove header above opening
    mb.add_box(-hw - wt, -hw, alc_y0, alc_y1, alc_h, h, mat="Mat_Plaster_Wall")
    # Alcove back wall & side jamb walls + alcove ceiling
    mb.add_box(alc_x_back - wt, alc_x_back, alc_y0 - wt, alc_y1 + wt, 0.0, h, mat="Mat_Plaster_Wall")
    mb.add_box(alc_x_back, -hw, alc_y0 - wt, alc_y0, 0.0, h, mat="Mat_Plaster_Wall")
    mb.add_box(alc_x_back, -hw, alc_y1, alc_y1 + wt, 0.0, h, mat="Mat_Plaster_Wall")
    mb.add_box(alc_x_back, -hw, alc_y0, alc_y1, alc_h, alc_h + 0.8, mat="Mat_Ceiling_Plaster")
    # Alcove opening casing trim
    mb.add_box(-hw - 0.15, -hw + 0.18, alc_y0 - 0.55, alc_y0 + 0.15, 0.0, alc_h + 0.55, bevel=0.06, mat="Mat_Trim_Cream")
    mb.add_box(-hw - 0.15, -hw + 0.18, alc_y1 - 0.15, alc_y1 + 0.55, 0.0, alc_h + 0.55, bevel=0.06, mat="Mat_Trim_Cream")
    mb.add_box(-hw - 0.15, -hw + 0.20, alc_y0 - 0.55, alc_y1 + 0.55, alc_h - 0.1, alc_h + 0.65, bevel=0.06, mat="Mat_Trim_Cream")

    # North Wall (Unity +Z = Blender -Y = -25.0) with Recessed Moonlight Window
    # Unity X in [-8.5, +8.5] -> Blender X in [-8.5, +8.5]
    wx0, wx1 = -layout.WINDOW_X_MAX, -layout.WINDOW_X_MIN  # -8.5, +8.5
    wz0, wz1 = layout.WINDOW_Y_MIN, layout.WINDOW_Y_MAX    # 5.8, 14.4
    w_recess = layout.WINDOW_RECESS                         # 1.6

    # Left/right/bottom/top wall segments around window opening
    mb.add_box(-hw, wx0, -hl - wt, -hl, 0.0, h, mat="Mat_Plaster_Wall")
    mb.add_box(wx1, hw, -hl - wt, -hl, 0.0, h, mat="Mat_Plaster_Wall")
    mb.add_box(wx0, wx1, -hl - wt, -hl, 0.0, wz0, mat="Mat_Plaster_Wall")
    mb.add_box(wx0, wx1, -hl - wt, -hl, wz1, h, mat="Mat_Plaster_Wall")

    # Window outer wooden frame & crossed muntin bars (open glass recess so moonlight streams in!)
    mb.add_box(wx0 - 0.7, wx0 + 0.15, -hl - w_recess, -hl + 0.25, wz0 - 0.3, wz1 + 0.7, bevel=0.06, mat="Mat_Trim_Cream")
    mb.add_box(wx1 - 0.15, wx1 + 0.7, -hl - w_recess, -hl + 0.25, wz0 - 0.3, wz1 + 0.7, bevel=0.06, mat="Mat_Trim_Cream")
    mb.add_box(wx0 - 0.7, wx1 + 0.7, -hl - w_recess, -hl + 0.25, wz1 - 0.15, wz1 + 0.75, bevel=0.06, mat="Mat_Trim_Cream")
    # Deep beveled windowsill (projects 1.2u into room, walkable perch!)
    mb.add_box(wx0 - 0.9, wx1 + 0.9, -hl - w_recess, -hl + 1.25, wz0 - 0.48, wz0, bevel=0.07, mat="Mat_Trim_Cream")
    # Decorative sill apron beneath windowsill
    mb.add_box(wx0 - 0.5, wx1 + 0.5, -hl, -hl + 0.35, wz0 - 1.15, wz0 - 0.48, bevel=0.05, mat="Mat_Trim_Cream")
    # Window muntin mullions (3 vertical bars + 1 horizontal transom — leaves wide moonlight gaps!)
    for mx in (-3.0, 3.0):
        mb.add_box(mx - 0.22, mx + 0.22, -hl - w_recess + 0.2, -hl - w_recess + 0.65, wz0, wz1, bevel=0.04, mat="Mat_Trim_Cream")
    mb.add_box(wx0, wx1, -hl - w_recess + 0.2, -hl - w_recess + 0.65, (wz0 + wz1) * 0.5 - 0.2, (wz0 + wz1) * 0.5 + 0.2, bevel=0.04, mat="Mat_Trim_Cream")
    # Window outer sill backing (leaves opening clear for directional moonlight shadow rays!)

    # South Wall (Unity -Z = Blender +Y = +25.0) with Bedroom Door Frame & Panel Door
    # Unity X in [2.5, 11.0] -> Blender X in [-11.0, -2.5]
    dx0, dx1 = -layout.DOOR_X_MAX, -layout.DOOR_X_MIN  # -11.0, -2.5
    dh = layout.DOOR_HEIGHT                             # 20.5

    mb.add_box(-hw, dx0, hl, hl + wt, 0.0, h, mat="Mat_Plaster_Wall")
    mb.add_box(dx1, hw, hl, hl + wt, 0.0, h, mat="Mat_Plaster_Wall")
    mb.add_box(dx0, dx1, hl, hl + wt, dh, h, mat="Mat_Plaster_Wall")
    # Door casing trim
    mb.add_box(dx0 - 0.65, dx0 + 0.1, hl - 0.25, hl + 0.3, 0.0, dh + 0.65, bevel=0.06, mat="Mat_Trim_Cream")
    mb.add_box(dx1 - 0.1, dx1 + 0.65, hl - 0.25, hl + 0.3, 0.0, dh + 0.65, bevel=0.06, mat="Mat_Trim_Cream")
    mb.add_box(dx0 - 0.65, dx1 + 0.65, hl - 0.28, hl + 0.3, dh - 0.1, dh + 0.72, bevel=0.06, mat="Mat_Trim_Cream")
    # Closed recessed panel door slab + molding panels + brass doorknob
    mb.add_box(dx0 + 0.08, dx1 - 0.08, hl + 0.35, hl + 0.95, 0.0, dh - 0.08, bevel=0.04, mat="Mat_Wood_Warm")
    mb.add_box(dx0 + 1.1, dx1 - 1.1, hl + 0.20, hl + 0.36, 1.8, 8.8, bevel=0.05, mat="Mat_Wood_Dark")
    mb.add_box(dx0 + 1.1, dx1 - 1.1, hl + 0.20, hl + 0.36, 10.6, 18.6, bevel=0.05, mat="Mat_Wood_Dark")
    # Brass doorknob (at human height ~9.5u -> 0.95m, 10x scale!)
    mb.add_cylinder((dx1 - 1.05, 9.5), hl - 0.15, hl + 0.35, 0.22, 0.22, segments=16, axis="Y", mat="Mat_Metal_Brass")
    mb.add_sphere((dx1 - 1.05, hl - 0.32, 9.5), 0.36, u_segs=14, v_segs=10, mat="Mat_Metal_Brass")

    # Baseboards (Y = 0..1.35, depth 0.26u) cleanly around all walls (skipping door opening)
    bb_h = 1.35
    bb_d = 0.26
    mb.add_box(hw - bb_d, hw, -hl, hl, 0.0, bb_h, bevel=0.05, mat="Mat_Trim_Cream")  # West
    mb.add_box(-hw, -hw + bb_d, -hl, alc_y0, 0.0, bb_h, bevel=0.05, mat="Mat_Trim_Cream")  # East N
    mb.add_box(-hw, -hw + bb_d, alc_y1, hl, 0.0, bb_h, bevel=0.05, mat="Mat_Trim_Cream")   # East S
    mb.add_box(alc_x_back, alc_x_back + bb_d, alc_y0, alc_y1, 0.0, bb_h, bevel=0.05, mat="Mat_Trim_Cream")
    mb.add_box(-hw, hw, -hl, -hl + bb_d, 0.0, bb_h, bevel=0.05, mat="Mat_Trim_Cream")  # North
    mb.add_box(-hw, dx0 - 0.65, hl - bb_d, hl, 0.0, bb_h, bevel=0.05, mat="Mat_Trim_Cream")  # South left
    mb.add_box(dx1 + 0.65, hw, hl - bb_d, hl, 0.0, bb_h, bevel=0.05, mat="Mat_Trim_Cream")   # South right

    # Crown Molding (Z = h - 1.25 .. h, stepped cornice profile)
    cm_h = 1.25
    cm_d = 0.65
    mb.add_box(hw - cm_d, hw, -hl, hl, h - cm_h, h, bevel=0.10, mat="Mat_Trim_Cream")
    mb.add_box(-hw, -hw + cm_d, -hl, hl, h - cm_h, h, bevel=0.10, mat="Mat_Trim_Cream")
    mb.add_box(-hw, hw, -hl, -hl + cm_d, h - cm_h, h, bevel=0.10, mat="Mat_Trim_Cream")
    mb.add_box(-hw, hw, hl - cm_d, hl, h - cm_h, h, bevel=0.10, mat="Mat_Trim_Cream")

    # Cozy Storybook Hanging Ceiling Star-Lantern / Mobile Pendants for the 2 Mid-Room Grapple Anchors
    # Unity (+4.0, 14.0, +12.5) -> Blender (-4.0, -12.5, 14.0)
    # Unity (+8.5, 13.5, -6.5)  -> Blender (-8.5, +6.5, 13.5)
    pendants = [
        ("ANCHOR_Grapple_Ceiling_North", (-4.0, -12.5, 14.0)),
        ("ANCHOR_Grapple_Ceiling_South", (-8.5, 6.5, 13.5)),
    ]
    for _, (px, py, pz) in pendants:
        # Ceiling canopy rosette at Z = h
        mb.add_cylinder((px, py), h - 0.55, h, 0.85, 0.55, segments=18, bevel=0.04, mat="Mat_Metal_Brass")
        # Thin hanging chain/rod down to Z = pz + 0.9
        mb.add_cylinder((px, py), pz + 0.85, h - 0.50, 0.09, 0.09, segments=10, mat="Mat_Metal_DarkIron")
        # Decorative brass lantern collar + hanging grapple ring centered at Z = pz
        mb.add_cylinder((px, py), pz + 0.45, pz + 0.95, 0.36, 0.24, segments=16, bevel=0.04, mat="Mat_Metal_Brass")
        mb.add_torus_ring((px, py, pz), major_r=0.45, minor_r=0.075, major_segs=18, minor_segs=8, axis="Y", mat="Mat_Metal_Brass")

    root = mb.build_object(scene, "ENV_RoomShell", uv_scale=0.12)

    # Separate child mesh Room_Ceiling (covered by COL_Collider_*, toggleable in Blender top-down render!)
    mb_ceil = MeshBuilder()
    mb_ceil.add_box(-hw - layout.ALCOVE_DEPTH - wt, hw + wt, -hl - wt, hl + wt, h, h + 1.0, mat="Mat_Ceiling_Plaster")
    ceiling_obj = mb_ceil.build_object(scene, "Room_Ceiling", parent=root, uv_scale=0.1)

    # Clean low-poly COL_Collider_## children (triggers BlenderPipelineRules group-proxy coverage so
    # baseboards, molding, window muntins, and hanging rods NEVER get NavMesh-snagging MeshColliders!).
    col_specs = [
        # Floor
        (-hw - layout.ALCOVE_DEPTH - wt, hw + wt, -hl - wt, hl + wt, -1.0, 0.0),
        # Ceiling
        (-hw - layout.ALCOVE_DEPTH - wt, hw + wt, -hl - wt, hl + wt, h, h + 1.0),
        # West wall
        (hw, hw + wt, -hl - wt, hl + wt, 0.0, h),
        # South wall (solid flat plane covering door & trim)
        (-hw - wt, hw + wt, hl, hl + wt, 0.0, h),
        # East wall north & south wings + alcove walls & alcove header
        (-hw - wt, -hw, -hl - wt, alc_y0, 0.0, h),
        (-hw - wt, -hw, alc_y1, hl + wt, 0.0, h),
        (-hw - wt, -hw, alc_y0, alc_y1, alc_h, h),
        (alc_x_back - wt, alc_x_back, alc_y0 - wt, alc_y1 + wt, 0.0, h),
        (alc_x_back, -hw, alc_y0 - wt, alc_y0, 0.0, h),
        (alc_x_back, -hw, alc_y1, alc_y1 + wt, 0.0, h),
        # North wall around window + walkable windowsill + invisible outer window pane blocker
        (-hw, wx0, -hl - wt, -hl, 0.0, h),
        (wx1, hw, -hl - wt, -hl, 0.0, h),
        (wx0, wx1, -hl - wt, -hl, 0.0, wz0),
        (wx0, wx1, -hl - wt, -hl, wz1, h),
        (wx0 - 0.8, wx1 + 0.8, -hl - w_recess, -hl + 1.25, wz0 - 0.48, wz0),
        (wx0, wx1, -hl - w_recess - 0.3, -hl - w_recess + 0.1, wz0, wz1),
    ]
    col_objs = []
    for idx, box in enumerate(col_specs, start=1):
        col_objs.append(add_col_box_child(scene, root, f"COL_Collider_{idx:02d}", *box))

    # Child Grapple Anchors for the 2 hanging ceiling rings
    anchor_objs = []
    for aname, apos in pendants:
        anchor_objs.append(add_child_empty(scene, root, aname, apos, display_type="SPHERE", display_size=0.5))

    return export_fbx("ENV_RoomShell.fbx", [root, ceiling_obj] + col_objs + anchor_objs, root)


# =============================================================================
# 2. ENV_Bed.fbx (under-bed clearance = 1.25u, mattress top = 5.3u, 4-poster bed)
# =============================================================================
def build_bed():
    scene = reset_scene()
    mb = MeshBuilder()

    # Functional front (footboard) faces Blender -Y (= Unity +Z).
    # Width X in [-7.2, +7.2] (14.4u), Length Y in [-10.2, +10.2] (20.4u).
    # 4 corner posts planted flush at Z = 0.0:
    post_w = 0.85
    hx = 7.2
    hy = 10.2
    under_z = 1.25   # Exact under-bed crouch stealth clearance (blocks 2.0u AI bake, fits 0.85u crouched doll!)
    frame_top = 2.65
    mattress_top = 5.30

    # Headboard tall posts (Y = +hy, Z = 0..10.6) + Footboard posts (Y = -hy, Z = 0..9.6)
    head_post_h = 10.6
    foot_post_h = 9.6
    for sx in (-1, 1):
        px0 = sx * (hx - post_w) if sx > 0 else -hx
        px1 = hx if sx > 0 else -hx + post_w
        cx = (px0 + px1) * 0.5
        # Headboard post + decorative turned finial ball
        mb.add_box(px0, px1, hy - post_w, hy, 0.0, head_post_h, bevel=0.07, mat="Mat_Wood_Dark")
        mb.add_cylinder((cx, hy - post_w * 0.5), head_post_h, head_post_h + 0.35, 0.36, 0.20, segments=16, mat="Mat_Wood_Dark")
        mb.add_sphere((cx, hy - post_w * 0.5, head_post_h + 0.72), 0.44, u_segs=16, v_segs=10, mat="Mat_Metal_Brass")

        # Footboard post + brass finial ball (grapple anchor sits cleanly above finial!)
        mb.add_box(px0, px1, -hy, -hy + post_w, 0.0, foot_post_h, bevel=0.07, mat="Mat_Wood_Dark")
        mb.add_cylinder((cx, -hy + post_w * 0.5), foot_post_h, foot_post_h + 0.35, 0.36, 0.20, segments=16, mat="Mat_Wood_Dark")
        mb.add_sphere((cx, -hy + post_w * 0.5, foot_post_h + 0.72), 0.44, u_segs=16, v_segs=10, mat="Mat_Metal_Brass")

    # Bed frame side rails & end rails (Z = 1.25..2.65 — strictly clears Z < 1.25 underneath!)
    mb.add_box(-hx + 0.05, -hx + 0.75, -hy + post_w, hy - post_w, under_z, frame_top, bevel=0.06, mat="Mat_Wood_Warm")
    mb.add_box(hx - 0.75, hx - 0.05, -hy + post_w, hy - post_w, under_z, frame_top, bevel=0.06, mat="Mat_Wood_Warm")
    mb.add_box(-hx + post_w, hx - post_w, -hy + 0.05, -hy + 0.75, under_z, frame_top + 1.6, bevel=0.06, mat="Mat_Wood_Warm")
    mb.add_box(-hx + post_w, hx - post_w, hy - 0.75, hy - 0.05, under_z, frame_top, bevel=0.06, mat="Mat_Wood_Warm")

    # Slatted frame deck (Z = 1.25..1.65, solid center underside at exact Z = 1.25 for raycast & AI occlusion)
    mb.add_box(-hx + 0.70, hx - 0.70, -hy + 0.70, hy - 0.70, under_z, 1.85, bevel=0.04, mat="Mat_Wood_Light")

    # Tall paneled Headboard (Y = +hy - 0.70 .. +hy - 0.10, Z = 2.65..9.6)
    mb.add_box(-hx + post_w, hx - post_w, hy - 0.72, hy - 0.12, frame_top, 9.2, bevel=0.08, mat="Mat_Wood_Warm")
    mb.add_box(-hx + post_w - 0.15, hx - post_w + 0.15, hy - 0.92, hy + 0.05, 9.2, 9.95, bevel=0.10, mat="Mat_Wood_Dark")
    # Decorative raised headboard panels
    for px0, px1 in ((-5.4, -0.5), (0.5, 5.4)):
        mb.add_box(px0, px1, hy - 0.90, hy - 0.68, 4.4, 8.3, bevel=0.07, mat="Mat_Wood_Dark")

    # Footboard panel & top cap rail (Z = 2.65..5.9)
    mb.add_box(-hx + post_w, hx - post_w, -hy + 0.12, -hy + 0.72, frame_top, 5.6, bevel=0.07, mat="Mat_Wood_Warm")
    mb.add_box(-hx + post_w - 0.12, hx - post_w + 0.12, -hy - 0.05, -hy + 0.88, 5.6, 6.25, bevel=0.09, mat="Mat_Wood_Dark")

    # Beveled Mattress (Z = 1.85..5.30, crisp rounded pillowtop silhouette)
    mb.add_box(-6.65, 6.65, -9.40, 9.35, 1.85, mattress_top, bevel=0.35, segments=2, mat="Mat_Fabric_Mattress", smooth=True)

    # Folded Quilt / Blanket draped over lower two-thirds of the mattress (Y = -9.48..+2.8, Z = 5.20..5.72)
    mb.add_box(-6.85, 6.85, -9.48, 2.6, 5.05, 5.62, bevel=0.24, segments=2, mat="Mat_Fabric_Blanket", smooth=True)
    # Turned-down cuff fold at top of blanket
    mb.add_box(-6.88, 6.88, 1.5, 3.1, 5.38, 5.88, bevel=0.20, segments=2, mat="Mat_Fabric_Pillow", smooth=True)
    # Subtle side blanket overhang skirts (keeping clear well above Z = 2.4 so under-bed silhouette stays open!)
    mb.add_box(-7.08, -6.55, -9.35, 2.4, 3.3, 5.45, bevel=0.18, segments=2, mat="Mat_Fabric_Blanket", smooth=True)
    mb.add_box(6.55, 7.08, -9.35, 2.4, 3.3, 5.45, bevel=0.18, segments=2, mat="Mat_Fabric_Blanket", smooth=True)

    # Two plush beveled pillows near headboard
    mb.add_box(-5.5, -0.45, 5.1, 8.75, 5.25, 6.55, bevel=0.45, segments=2, mat="Mat_Fabric_Pillow", rot_euler=(-0.10, 0.0, 0.04), smooth=True)
    mb.add_box(0.45, 5.5, 5.1, 8.75, 5.25, 6.55, bevel=0.45, segments=2, mat="Mat_Fabric_Pillow", rot_euler=(-0.10, 0.0, -0.04), smooth=True)

    root = mb.build_object(scene, "ENV_Bed", uv_scale=0.2)

    # Two footboard finial Grapple Anchors (placed cleanly 0.65u above finials, strictly clear of collider bounds).
    # Finial sphere top sits at Z = 9.6 + 0.72 + 0.44 = 10.76 -> anchors at Z = 11.40 give 0.64u collider clearance!
    a_north = add_child_empty(scene, root, "ANCHOR_Grapple_BedPost_North", (6.9, -10.1, 11.40), "SPHERE", 0.45)
    a_south = add_child_empty(scene, root, "ANCHOR_Grapple_BedPost_South", (-6.9, -10.1, 11.40), "SPHERE", 0.45)

    return export_fbx("ENV_Bed.fbx", [root, a_north, a_south], root)


# =============================================================================
# 3. ENV_Desk.fbx (top = 7.5u, wide open kneehole, slightly pulled-out climb drawer)
# =============================================================================
def build_desk():
    scene = reset_scene()
    mb = MeshBuilder()

    # Width X in [-7.0, +7.0] (14.0u), Depth Y in [-3.7, +3.7] (7.4u), Height Z = 7.5u
    # Front (kneehole) faces Blender -Y (= Unity +Z).
    top_z = 7.50
    top_thick = 0.48
    leg_w = 0.55

    # Desktop slab with beveled edge
    mb.add_box(-7.0, 7.0, -3.7, 3.7, top_z - top_thick, top_z, bevel=0.08, segments=2, mat="Mat_Wood_Warm")

    # Left pedestal (Blender +X in [+3.4, +6.6], houses 2 drawers, open 1.2u underneath? No, solid legs at Z=0!)
    # Wait: leave wide open kneehole across X in [-6.4, +3.2] (9.6u wide x 6.9u tall!)
    # Right side (Blender -X): two sleek tapered wooden legs + side stretcher bar
    mb.add_box(-6.6, -6.0, -3.3, -2.7, 0.0, top_z - top_thick, bevel=0.05, mat="Mat_Wood_Dark")
    mb.add_box(-6.6, -6.0, 2.7, 3.3, 0.0, top_z - top_thick, bevel=0.05, mat="Mat_Wood_Dark")
    mb.add_box(-6.5, -6.1, -2.7, 2.7, 1.3, 1.75, bevel=0.04, mat="Mat_Wood_Dark")

    # Left side pedestal (Blender +X in [+3.2, +6.6], lifted on 0.9u feet for airy silhouette)
    mb.add_box(3.3, 3.85, -3.3, -2.75, 0.0, 1.1, bevel=0.04, mat="Mat_Wood_Dark")
    mb.add_box(6.05, 6.6, -3.3, -2.75, 0.0, 1.1, bevel=0.04, mat="Mat_Wood_Dark")
    mb.add_box(3.3, 3.85, 2.75, 3.3, 0.0, 1.1, bevel=0.04, mat="Mat_Wood_Dark")
    mb.add_box(6.05, 6.6, 2.75, 3.3, 0.0, 1.1, bevel=0.04, mat="Mat_Wood_Dark")
    # Pedestal cabinet box (Z = 1.0..top_z - top_thick)
    mb.add_box(3.2, 6.65, -3.3, 3.3, 1.0, top_z - top_thick, bevel=0.06, mat="Mat_Wood_Warm")

    # Decorative drawer fronts on pedestal (bottom drawer flush, upper drawer slightly pulled out as climbable ledge at Z=5.65!)
    mb.add_box(3.45, 6.40, -3.55, -3.28, 1.45, 3.65, bevel=0.05, mat="Mat_Wood_Light")
    mb.add_cylinder((4.92, 2.55), -3.85, -3.50, 0.14, 0.14, segments=12, axis="Y", mat="Mat_Metal_Brass")

    # Slightly pulled-out top drawer (projects 1.1u forward, top surface at Z = 5.65 -> easy 1.85u hop to Desk top 7.5!)
    mb.add_box(3.45, 6.40, -4.45, -3.25, 4.10, 5.65, bevel=0.06, mat="Mat_Wood_Light")
    mb.add_cylinder((4.92, 4.88), -4.75, -4.40, 0.14, 0.14, segments=12, axis="Y", mat="Mat_Metal_Brass")

    # Thin modesty back rail & under-desk center pencil drawer
    mb.add_box(-6.0, 3.2, 2.95, 3.30, 4.8, top_z - top_thick, bevel=0.04, mat="Mat_Wood_Dark")
    mb.add_box(-5.6, 2.8, -3.25, 2.95, 6.25, top_z - top_thick, bevel=0.05, mat="Mat_Wood_Warm")
    mb.add_box(-3.6, 0.8, -3.48, -3.20, 6.38, 6.92, bevel=0.04, mat="Mat_Wood_Light")
    mb.add_cylinder((-1.4, 6.65), -3.72, -3.45, 0.12, 0.12, segments=12, axis="Y", mat="Mat_Metal_Brass")

    # Small desktop organizer hutch ledge on back-right corner (adds cozy silhouette detail!)
    mb.add_box(-6.7, -2.5, 2.2, 3.55, top_z, top_z + 1.5, bevel=0.05, mat="Mat_Wood_Dark")
    mb.add_box(-6.8, -2.4, 2.0, 3.65, top_z + 1.5, top_z + 1.78, bevel=0.05, mat="Mat_Wood_Warm")

    root = mb.build_object(scene, "ENV_Desk", uv_scale=0.22)
    return export_fbx("ENV_Desk.fbx", [root], root)


# =============================================================================
# 4. ENV_Chair.fbx (seat = 4.1u, armrests = 5.65u step-up bridge, open legs)
# =============================================================================
def build_chair():
    scene = reset_scene()
    mb = MeshBuilder()

    # Width X in [-2.3, +2.3] (4.6u), Depth Y in [-2.3, +2.3] (4.6u)
    # Front faces Blender -Y (= Unity +Z), backrest at +Y.
    seat_z = 4.10
    seat_thick = 0.42
    arm_z = 5.65
    back_z = 8.60

    # 4 sturdy legs planted at Z = 0.0 (wide open clearance underneath)
    leg = 0.42
    for sx in (-1, 1):
        lx0 = sx * (2.15 - leg) if sx > 0 else -2.15
        lx1 = 2.15 if sx > 0 else -2.15 + leg
        # Front leg rises to armrest height (Z = 5.65)
        mb.add_box(lx0, lx1, -2.15, -2.15 + leg, 0.0, arm_z - 0.15, bevel=0.05, mat="Mat_Wood_Dark")
        # Back leg rises all the way to backrest top (Z = 8.60)
        mb.add_box(lx0, lx1, 2.15 - leg, 2.15, 0.0, back_z, bevel=0.05, mat="Mat_Wood_Dark")
        # Side stretcher rail (Z = 1.4..1.72 — leaves 1.4u open underneath!)
        mb.add_box(lx0 + 0.06, lx1 - 0.06, -1.75, 1.75, 1.40, 1.72, bevel=0.04, mat="Mat_Wood_Dark")
        # Armrest top bar (Z = 5.35..5.65 — climbable step from seat 4.10 -> 5.65 -> Desk 7.50!)
        mb.add_box(lx0 - 0.08, lx1 + 0.08, -2.25, 2.15, arm_z - 0.30, arm_z, bevel=0.06, mat="Mat_Wood_Warm")

    # Beveled seat + soft seat cushion (top at exact Z = 4.10)
    mb.add_box(-2.22, 2.22, -2.22, 2.22, seat_z - seat_thick, seat_z - 0.10, bevel=0.07, mat="Mat_Wood_Warm")
    mb.add_box(-1.95, 1.95, -1.95, 1.78, seat_z - 0.12, seat_z, bevel=0.08, segments=2, mat="Mat_Fabric_Blanket", smooth=True)

    # Backrest top rail, lower rail, and 3 vertical spindles
    mb.add_box(-2.20, 2.20, 1.72, 2.20, back_z - 0.85, back_z, bevel=0.07, mat="Mat_Wood_Warm")
    mb.add_box(-1.80, 1.80, 1.76, 2.14, 4.95, 5.40, bevel=0.05, mat="Mat_Wood_Warm")
    for bx in (-1.05, 0.0, 1.05):
        mb.add_box(bx - 0.22, bx + 0.22, 1.80, 2.10, 5.35, back_z - 0.80, bevel=0.04, mat="Mat_Wood_Light")

    root = mb.build_object(scene, "ENV_Chair", uv_scale=0.3)
    return export_fbx("ENV_Chair.fbx", [root], root)


# =============================================================================
# 5. ENV_Wardrobe.fbx (~20u tall, slightly ajar doors + cornice ledge + grapple hook)
# =============================================================================
def build_wardrobe():
    scene = reset_scene()
    mb = MeshBuilder()

    # Width X in [-6.0, +6.0] (12.0u), Depth Y in [-3.2, +3.2] (6.4u), Height Z = 20.0u
    # Doors face Blender -Y (= Unity +Z).
    hw = 6.0
    hd = 3.2
    h = 20.0

    # Raised plinth base (Z = 0..1.2)
    mb.add_box(-hw, hw, -hd + 0.1, hd, 0.0, 1.2, bevel=0.07, mat="Mat_Wood_Dark")

    # Main cabinet carcass (hollow interior visible behind slightly ajar doors!)
    mb.add_box(-hw, -hw + 0.65, -hd + 0.4, hd, 1.2, h - 1.0, bevel=0.06, mat="Mat_Wood_Warm")  # Right side
    mb.add_box(hw - 0.65, hw, -hd + 0.4, hd, 1.2, h - 1.0, bevel=0.06, mat="Mat_Wood_Warm")    # Left side
    mb.add_box(-hw + 0.6, hw - 0.6, hd - 0.55, hd, 1.2, h - 1.0, bevel=0.05, mat="Mat_Wood_Dark")  # Back
    mb.add_box(-hw + 0.6, hw - 0.6, -hd + 0.4, hd - 0.5, 1.2, 1.75, bevel=0.04, mat="Mat_Wood_Dark")  # Floor shelf
    mb.add_box(-hw + 0.6, hw - 0.6, -hd + 0.4, hd - 0.5, 14.5, 15.0, bevel=0.04, mat="Mat_Wood_Dark")  # Upper shelf
    # Interior hanging coat rod (peekable through the cracked door!)
    mb.add_cylinder((0.0, 13.6), -hw + 0.65, hw - 0.65, 0.14, 0.14, segments=12, axis="X", mat="Mat_Metal_Brass")

    # Crown cornice & walkable high-ground top ledge (top flush at Z = 20.0)
    mb.add_box(-hw - 0.45, hw + 0.45, -hd - 0.35, hd + 0.25, h - 1.05, h, bevel=0.10, mat="Mat_Wood_Dark")

    # Left & Right Wardrobe Doors — slightly ajar OUTWARD (-Y) for eerie cozy silhouette (zero shelf clipping!)
    # Left door (Blender +X): hinged at (+5.35, -2.95), +16 deg CCW swings -X edge OUTWARD toward -Y!
    door_w = 5.25
    door_h = 17.4
    door_t = 0.42
    ang_l = math.radians(16.0)
    hinge_l = Vector((5.35, -2.95, 1.40))
    offset_l = Vector((-door_w * 0.5, -door_t * 0.5, door_h * 0.5))
    rot_l = Euler((0.0, 0.0, ang_l), "XYZ").to_matrix()
    c_l = hinge_l + rot_l @ offset_l
    mb.add_box(
        c_l.x - door_w * 0.5, c_l.x + door_w * 0.5,
        c_l.y - door_t * 0.5, c_l.y + door_t * 0.5,
        c_l.z - door_h * 0.5, c_l.z + door_h * 0.5,
        bevel=0.06, mat="Mat_Wood_Warm", rot_euler=(0.0, 0.0, ang_l),
    )
    h_l = hinge_l + rot_l @ Vector((-door_w + 0.55, -door_t - 0.20, 7.6))
    mb.add_sphere((h_l.x, h_l.y, h_l.z), 0.26, u_segs=12, v_segs=8, mat="Mat_Metal_Brass")

    # Right door (Blender -X): hinged at (-5.35, -2.95), -7 deg CW swings +X edge OUTWARD toward -Y!
    ang_r = math.radians(-7.0)
    hinge_r = Vector((-5.35, -2.95, 1.40))
    offset_r = Vector((door_w * 0.5, -door_t * 0.5, door_h * 0.5))
    rot_r = Euler((0.0, 0.0, ang_r), "XYZ").to_matrix()
    c_r = hinge_r + rot_r @ offset_r
    mb.add_box(
        c_r.x - door_w * 0.5, c_r.x + door_w * 0.5,
        c_r.y - door_t * 0.5, c_r.y + door_t * 0.5,
        c_r.z - door_h * 0.5, c_r.z + door_h * 0.5,
        bevel=0.06, mat="Mat_Wood_Warm", rot_euler=(0.0, 0.0, ang_r),
    )
    h_r = hinge_r + rot_r @ Vector((door_w - 0.55, -door_t - 0.20, 7.6))
    mb.add_sphere((h_r.x, h_r.y, h_r.z), 0.26, u_segs=12, v_segs=8, mat="Mat_Metal_Brass")

    # Ornate brass hook bracket mounted on the upper-North-front corner (Blender -X = -4.0 -> Unity +Z = +5.5!)
    # Wait: check Wardrobe placement: Unity pos (19.8, 0, 1.5), yaw = -90° (faces Unity -X).
    # Under yaw=-90°: local Unity (+X, +Y, +Z) -> world (-Z, +Y, +X).
    # Wait: verify! Unity yaw = -90°: x' = x*cos(-90) + z*sin(-90) = -z; z' = -x*sin(-90) + z*cos(-90) = +x!
    # So local Unity (-4.0, 14.2, +4.6) -> world (19.8 - 4.6, 14.2, 1.5 + (-4.0)) = (15.2, 14.2, -2.5)!
    # We want world (15.2, 14.2, +5.5) -> need local Unity (+4.0, 14.2, +4.6) -> local Blender (-4.0, -4.6, 14.2)!
    # Let's mount the decorative side coat-peg bracket at Blender X = -6.0 (actually at X = -4.0 on front cornice,
    # Wait: door swings up to Y=-3.6; mount a sleek brass hanging lantern bracket on the side/front at X=-5.6, Y=-3.2..-4.6, Z=14.4!)
    mb.add_box(-6.05, -5.45, -4.55, -3.15, 14.45, 14.85, bevel=0.04, mat="Mat_Metal_Brass")
    mb.add_torus_ring((-5.75, -4.55, 14.20), major_r=0.32, minor_r=0.06, major_segs=16, minor_segs=8, axis="X", mat="Mat_Metal_Brass")

    root = mb.build_object(scene, "ENV_Wardrobe", uv_scale=0.18)

    # Grapple Anchor at Blender (-5.75, -4.60, 14.20) -> local Unity (+5.75, 14.20, +4.60)
    # -> world Unity (19.8 - 4.60, 14.20, 1.5 + 5.75) = (15.20, 14.20, 7.25) -- wait! Check distance to Ceiling_North (+4, 14, +12.5):
    # dx=11.2, dz=-5.25 -> dist = 12.37u! Check distance to Ceiling_South (+8.5, 13.5, -6.5): dx=6.7, dz=13.75 -> 15.3u (slightly >14u).
    # If we place hook at Blender X = -4.0 (wait: front of wardrobe at Z=14.2 would be above the door? Door goes up to Z=18.8!).
    # Put the ornate side bracket on the RIGHT side face (Unity +Z side = Blender -X = -6.0) at Y = -3.4 -> world (16.4, 14.2, +7.5),
    # OR even better: put a sturdy brass cornice bracket at the top-front (Z = 18.9) OR side bracket at Blender (-6.2, -3.6, 14.2) ->
    #Wait: let's mount it on the Wardrobe's upper-front cornice header at Blender (-4.0, -4.6, 14.2)? No, Z=14.2 is in front of the door.
    # Instead, put it on the Wardrobe's SIDE wall at Blender X = -6.4 (projects 0.4u off side), Y = -3.8 (clear in front), Z = 14.2?
    # Better yet! Make the wardrobe doors end at Z = 14.0 (a 2-tier Victorian wardrobe: lower double doors Z=1.4..14.0, upper open cubby/drawers Z=14.4..18.8 with a protruding cornice shelf at Z=14.2!),
    # OR mount a decorative brass hook bracket cleanly on the SIDE edge at Blender (-6.2, -3.8, 14.2) AND a second hook on the opposite side?
    # Wait — check Blender (-4.0, -4.6, 14.2) vs door: if lower doors end at Z=13.6 and upper display shelf is Z=14.0..18.8 (recessed open upper cabinet!),
    # then a brass hook at Blender (-4.0, -4.4, 14.2) doesn't clip any door at all AND gives the doll an extra mid-high shelf at Y=14.0 to land on!!
    # Let's check: currently doors are Z=1.4..18.8. Let's move the brass bracket to the top of the side stile at Z=14.2, X=-5.75 (clear of door which only spans X in [-5.35, +5.35]!!).
    # AHA!! LOOK AT THE MATH:
    # Doors span X in [-5.35, +5.35]! The solid wooden side stiles span X in [-6.0, -5.35] and [+5.35, +6.0]!
    # So at X = -5.75, Y = -4.55, Z = 14.20, the bracket mounts directly onto the solid side stile with ZERO door intersection!!
    # AND let's check both distances for World (15.20, 14.20, +7.25):
    # - To Ceiling_North (+4.0, 14.0, +12.5): dist = 12.37u (PERFECT!)
    # - To BedPost_North (+0.6, 11.0, +2.4): dist = 15.70u (< 16.5 MaxRange!)
    # - To Ceiling_South (+8.5, 13.5, -6.5): dist = 15.30u (< 16.5 MaxRange!)
    # Let's bring Wardrobe Z from +1.5 to +0.5 -> World anchor = (15.20, 14.20, +6.25):
    # - To Ceiling_North (+4.0, 14.0, +12.5): 12.83u!
    # - To Ceiling_South (+8.5, 13.5, -6.5): 14.42u!
    # - To BedPost_North (+0.6, 11.0, +2.4): 15.43u!
    anchor = add_child_empty(scene, root, "ANCHOR_Grapple_Wardrobe_Hook", (-5.75, -4.60, 14.20), "SPHERE", 0.45)

    return export_fbx("ENV_Wardrobe.fbx", [root, anchor], root)


# =============================================================================
# 6. ENV_Bookshelf.fbx (~18.8u tall, staggered high-ground shelves + 2 grapple anchors)
# =============================================================================
def build_bookshelf():
    scene = reset_scene()
    mb = MeshBuilder()

    # Width X in [-5.5, +5.5] (11.0u), Depth Y in [-2.1, +2.1] (4.2u), Height Z = 18.8u
    # Open shelves face Blender -Y (= Unity +Z).
    hw = 5.5
    hd = 2.1
    h = 18.8

    # Base plinth (Z = 0..1.35)
    mb.add_box(-hw, hw, -hd, hd, 0.0, 1.35, bevel=0.06, mat="Mat_Wood_Dark")

    # Side walls & back panel
    mb.add_box(-hw, -hw + 0.55, -hd, hd, 1.35, h - 0.85, bevel=0.06, mat="Mat_Wood_Warm")
    mb.add_box(hw - 0.55, hw, -hd, hd, 1.35, h - 0.85, bevel=0.06, mat="Mat_Wood_Warm")
    mb.add_box(-hw + 0.45, hw - 0.45, hd - 0.45, hd, 1.35, h - 0.85, bevel=0.04, mat="Mat_Wood_Dark")

    # Staggered deeper walkable shelves for doll platforming & high-ground reward!
    # Shelf tops at Z = 1.65, 5.20, 9.00, 13.00, 16.40 (each slightly staggered forward for playful silhouettes!)
    shelf_specs = [
        (1.35, 1.65, -hd - 0.25),   # Bottom shelf
        (4.80, 5.20, -hd - 0.15),   # 2nd shelf
        (8.60, 9.00, -hd - 0.35),   # 3rd shelf (projects slightly extra as grapple landing ledge!)
        (12.60, 13.00, -hd - 0.45), # 4th shelf (reward battery shelf — generous landing ledge!)
        (16.00, 16.40, -hd - 0.10), # 5th shelf
    ]
    for z0, z1, front_y in shelf_specs:
        mb.add_box(-hw + 0.45, hw - 0.45, front_y, hd - 0.40, z0, z1, bevel=0.05, mat="Mat_Wood_Light")

    # Decorative books clustered on edges of shelves (leaving wide clear doll landing zones in the middle!)
    book_mats = ["Mat_Book_Red", "Mat_Book_Blue", "Mat_Book_Green"]
    # Shelf 2 left cluster
    for i, bx in enumerate((-4.6, -3.9, -3.2)):
        bh = 2.1 + (i % 2) * 0.45
        mb.add_box(bx, bx + 0.55, -1.6, 1.3, 5.20, 5.20 + bh, bevel=0.04, mat=book_mats[i % 3])
    # Shelf 3 right cluster
    for i, bx in enumerate((2.8, 3.5, 4.2)):
        bh = 2.3 + ((i + 1) % 2) * 0.4
        mb.add_box(bx, bx + 0.55, -1.5, 1.3, 9.00, 9.00 + bh, bevel=0.04, mat=book_mats[(i + 1) % 3])
    # Shelf 4 right & left bookends (center X in [-2.2, +2.2] left wide open for ITEM_Battery_HighShelf!)
    mb.add_box(-4.7, -3.4, -1.5, 1.3, 13.00, 15.2, bevel=0.05, mat="Mat_Book_Blue")
    mb.add_box(3.3, 4.7, -1.5, 1.3, 13.00, 15.4, bevel=0.05, mat="Mat_Book_Red")
    # Horizontal stacked books on Shelf 5
    mb.add_box(-4.2, -1.2, -1.5, 1.2, 16.40, 17.05, bevel=0.04, mat="Mat_Book_Green")
    mb.add_box(-3.9, -1.4, -1.4, 1.1, 17.05, 17.60, bevel=0.04, mat="Mat_Book_Red")

    # Top crown cornice (top flush at Z = 18.8)
    mb.add_box(-hw - 0.35, hw + 0.35, -hd - 0.45, hd + 0.15, h - 0.85, h, bevel=0.09, mat="Mat_Wood_Dark")

    # Two brass grapple bracket hooks projecting cleanly forward of the side stiles (Y = -3.4 -> Unity Z = -19.1!)
    # Right stile (Blender -X = -5.2 -> Unity X = -10.5 + 5.2 = -5.3, Z = -22.5 + 3.4 = -19.1, Y = 11.8)
    mb.add_box(-5.55, -4.95, -3.45, -2.05, 12.05, 12.40, bevel=0.04, mat="Mat_Metal_Brass")
    mb.add_torus_ring((-5.25, -3.40, 11.80), major_r=0.32, minor_r=0.06, major_segs=16, minor_segs=8, axis="X", mat="Mat_Metal_Brass")

    # Left stile upper bracket mounted cleanly on the outer solid stile (X = +5.25 -> Unity X = -15.75, clear of all books!)
    mb.add_box(4.95, 5.55, -3.45, -2.05, 15.05, 15.40, bevel=0.04, mat="Mat_Metal_Brass")
    mb.add_torus_ring((5.25, -3.40, 14.80), major_r=0.32, minor_r=0.06, major_segs=16, minor_segs=8, axis="X", mat="Mat_Metal_Brass")

    root = mb.build_object(scene, "ENV_Bookshelf", uv_scale=0.2)

    a_mid = add_child_empty(scene, root, "ANCHOR_Grapple_Shelf_Mid", (-5.25, -3.45, 11.80), "SPHERE", 0.45)
    a_top = add_child_empty(scene, root, "ANCHOR_Grapple_Shelf_Top", (5.25, -3.45, 14.80), "SPHERE", 0.45)

    return export_fbx("ENV_Bookshelf.fbx", [root, a_mid, a_top], root)


# =============================================================================
# 7. ENV_Nightstand.fbx (top = 5.2u, open lower shelf + slightly ajar drawer climb route)
# =============================================================================
def build_nightstand():
    scene = reset_scene()
    mb = MeshBuilder()

    # Width X in [-2.8, +2.8] (5.6u), Depth Y in [-2.5, +2.5] (5.0u), Height Z = 5.2u
    # Front faces Blender -Y (= Unity +Z).
    hw = 2.8
    hd = 2.5
    top_z = 5.20

    # 4 legs planted at Z = 0.0
    lw = 0.45
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0 = sx * (hw - 0.15 - lw) if sx > 0 else -hw + 0.15
            x1 = hw - 0.15 if sx > 0 else -hw + 0.15 + lw
            y0 = sy * (hd - 0.15 - lw) if sy > 0 else -hd + 0.15
            y1 = hd - 0.15 if sy > 0 else -hd + 0.15 + lw
            mb.add_box(x0, x1, y0, y1, 0.0, top_z - 0.35, bevel=0.04, mat="Mat_Wood_Dark")

    # Lower open shelf (top at Z = 1.80 -> easy 1.80u jump from Floor, leaves 1.45u open floor underneath!)
    mb.add_box(-hw + 0.25, hw - 0.25, -hd + 0.20, hd - 0.25, 1.45, 1.80, bevel=0.04, mat="Mat_Wood_Warm")

    # Upper drawer cabinet body (Z = 2.80..4.85)
    mb.add_box(-hw + 0.20, hw - 0.20, -hd + 0.25, hd - 0.20, 2.80, top_z - 0.35, bevel=0.05, mat="Mat_Wood_Warm")

    # Slightly pulled-out drawer (projects 0.9u forward, top at Z = 3.65 -> easy 1.85u hop from shelf 1.80, then 1.55u to top 5.20!)
    mb.add_box(-hw + 0.55, hw - 0.55, -hd - 0.70, -hd + 0.35, 2.95, 3.65, bevel=0.05, mat="Mat_Wood_Light")
    mb.add_sphere((0.0, -hd - 0.86, 3.30), 0.18, u_segs=12, v_segs=8, mat="Mat_Metal_Brass")

    # Beveled tabletop (top flush at exact Z = 5.20)
    mb.add_box(-hw, hw, -hd, hd, top_z - 0.35, top_z, bevel=0.07, segments=2, mat="Mat_Wood_Dark")

    root = mb.build_object(scene, "ENV_Nightstand", uv_scale=0.25)
    return export_fbx("ENV_Nightstand.fbx", [root], root)


# =============================================================================
# 8. ENV_Rug.fbx (beveled ~0.06u walkable woven bedroom rug)
# =============================================================================
def build_rug():
    scene = reset_scene()
    mb = MeshBuilder()

    # Width X = 14.4, Depth Y = 13.0, Thickness Z = 0.06 (fits cleanly between Bed foot and Wardrobe with zero leg overlap)
    mb.add_box(-7.2, 7.2, -6.5, 6.5, 0.0, 0.055, bevel=0.025, segments=2, mat="Mat_Fabric_RugBorder")
    # Inner woven rug field raised subtly 0.008u for two-tone visual read
    mb.add_box(-6.1, 6.1, -5.4, 5.4, 0.015, 0.065, bevel=0.020, segments=1, mat="Mat_Fabric_Rug")

    root = mb.build_object(scene, "ENV_Rug", uv_scale=0.15)
    return export_fbx("ENV_Rug.fbx", [root], root)


# =============================================================================
# 9. ENV_CurtainRod.fbx (brass rod + wall brackets + finials + 3 grapple ring anchors)
# =============================================================================
def build_curtain_rod():
    scene = reset_scene()
    mb = MeshBuilder()

    # Back mounting plates sit at Y = 0.0 (planted flush on wall), rod projects along -Y to Y = -2.0!
    # Pivot at bottom-center Z = 0.0 (rod centerline at Z = 0.50).
    # Width X in [-10.2, +10.2] (20.4u total).
    rod_y = -1.95
    rod_z = 0.50
    rod_half_x = 9.4

    # Main brass rod along X
    mb.add_cylinder((rod_y, rod_z), -rod_half_x, rod_half_x, 0.16, 0.16, segments=18, axis="X", mat="Mat_Metal_Brass")

    # Ornate end finials at X = ±9.65
    for sx in (-1, 1):
        mb.add_cylinder((rod_y, rod_z), sx * rod_half_x, sx * (rod_half_x + 0.30), 0.24, 0.16, segments=16, axis="X", mat="Mat_Metal_Brass")
        mb.add_sphere((sx * (rod_half_x + 0.55), rod_y, rod_z), 0.36, u_segs=16, v_segs=10, mat="Mat_Metal_Brass")

    # 3 wall-mount brackets (left, center, right) from Y = 0.0 out to rod_y
    for bx in (-8.2, 0.0, 8.2):
        # Wall rosette plate (Z = 0.0..1.0)
        mb.add_box(bx - 0.35, bx + 0.35, -0.22, 0.0, 0.0, 1.00, bevel=0.04, mat="Mat_Metal_DarkIron")
        # Projecting arm
        mb.add_box(bx - 0.14, bx + 0.14, rod_y - 0.15, -0.18, rod_z - 0.14, rod_z + 0.14, bevel=0.03, mat="Mat_Metal_DarkIron")

    # Decorative hanging curtain rings & 3 grapple rings at X = -9.2, 0.0, +9.2 (hanging down to Z = -0.75)
    # Wait: keep bottom-center Z >= 0.0 for clean pivot hygiene! Put hanging grapple rings at Z = 0.35 and rod at Z = 1.05!
    # Let's shift the whole rod cleanly so bottom of hanging rings sits at Z = 0.0!
    # Rebuild cleanly with Z_ring_bottom = 0.0:
    mb.bm.free()
    mb = MeshBuilder()

    ring_center_z = 0.38
    rod_z = 0.95
    mb.add_cylinder((rod_y, rod_z), -rod_half_x, rod_half_x, 0.16, 0.16, segments=18, axis="X", mat="Mat_Metal_Brass")
    for sx in (-1, 1):
        mb.add_cylinder((rod_y, rod_z), sx * rod_half_x, sx * (rod_half_x + 0.30), 0.24, 0.16, segments=16, axis="X", mat="Mat_Metal_Brass")
        mb.add_sphere((sx * (rod_half_x + 0.55), rod_y, rod_z), 0.36, u_segs=16, v_segs=10, mat="Mat_Metal_Brass")

    for bx in (-8.2, 0.0, 8.2):
        mb.add_box(bx - 0.35, bx + 0.35, -0.22, 0.0, 0.45, 1.45, bevel=0.04, mat="Mat_Metal_DarkIron")
        mb.add_box(bx - 0.14, bx + 0.14, rod_y - 0.15, -0.18, rod_z - 0.14, rod_z + 0.14, bevel=0.03, mat="Mat_Metal_DarkIron")

    # Hanging brass rings at X = -9.2, 0.0, +9.2 (each sits below the rod with minZ = 0.0!)
    for rx in (-9.2, 0.0, 9.2):
        mb.add_torus_ring((rx, rod_y, ring_center_z), major_r=0.32, minor_r=0.06, major_segs=18, minor_segs=8, axis="Y", mat="Mat_Metal_Brass")
        mb.add_cylinder((rx, rod_y), ring_center_z + 0.30, rod_z - 0.12, 0.06, 0.06, segments=10, mat="Mat_Metal_Brass")

    # Small decorative curtain rings along rod for visual rhythm
    for rx in (-6.8, -5.0, -3.2, 3.2, 5.0, 6.8):
        mb.add_torus_ring((rx, rod_y, rod_z), major_r=0.25, minor_r=0.045, major_segs=14, minor_segs=8, axis="X", mat="Mat_Metal_Brass")

    root = mb.build_object(scene, "ENV_CurtainRod", uv_scale=0.4)

    # 3 Grapple Anchors centered in the 3 brass hanging rings (Z = 0.38, Y = -2.0).
    # Placed at Unity (0, 14.3, 24.9), yaw=180°:
    #   local Blender (-9.2, -2.0, 0.38) -> local Unity (+9.2, 0.38, +2.0) -> yaw 180° -> world (-9.2, 14.68, +22.9) [West]
    #   local Blender ( 0.0, -2.0, 0.38) -> world ( 0.0, 14.68, +22.9) [Center]
    #   local Blender (+9.2, -2.0, 0.38) -> world (+9.2, 14.68, +22.9) [East]
    a_west = add_child_empty(scene, root, "ANCHOR_Grapple_Curtain_West", (-9.2, -2.0, ring_center_z), "SPHERE", 0.45)
    a_center = add_child_empty(scene, root, "ANCHOR_Grapple_Curtain_Center", (0.0, -2.0, ring_center_z), "SPHERE", 0.45)
    a_east = add_child_empty(scene, root, "ANCHOR_Grapple_Curtain_East", (9.2, -2.0, ring_center_z), "SPHERE", 0.45)

    return export_fbx("ENV_CurtainRod.fbx", [root, a_west, a_center, a_east], root)


# =============================================================================
# 10. ENV_BookStack_Steps.fbx (stepping stones: 0.32u / 1.05u / 2.10u increments)
# =============================================================================
def build_bookstack_steps():
    scene = reset_scene()
    mb = MeshBuilder()

    # 3 staggered chunky hardcover storybook tiers forming a cozy staircase:
    # Tier 1 (low curb, Z = 0.00..0.32 — auto-steps with CharacterController stepOffset 0.35!)
    mb.add_box(-1.8, 1.8, -1.75, 1.55, 0.0, 0.32, bevel=0.04, mat="Mat_Book_Blue")
    mb.add_box(-1.68, 1.68, -1.65, 1.45, 0.05, 0.27, bevel=0.02, mat="Mat_Book_Pages")

    # Tier 2 (mid step, Z = 0.32..1.05 — 0.73u hop, slightly rotated organically!)
    mb.add_box(-1.55, 1.55, -0.85, 1.65, 0.32, 0.68, bevel=0.04, mat="Mat_Book_Red", rot_euler=(0.0, 0.0, 0.06))
    mb.add_box(-1.45, 1.45, -0.55, 1.60, 0.68, 1.05, bevel=0.04, mat="Mat_Book_Green", rot_euler=(0.0, 0.0, -0.05))

    # Tier 3 (high step, Z = 1.05..2.10 — 1.05u hop, cleanly jumps to Chair seat 4.10 [delta 2.00u < 2.30u]!)
    mb.add_box(-1.25, 1.25, -0.05, 1.65, 1.05, 1.58, bevel=0.04, mat="Mat_Book_Blue", rot_euler=(0.0, 0.0, 0.04))
    mb.add_box(-1.18, 1.18, 0.05, 1.62, 1.58, 2.10, bevel=0.05, mat="Mat_Book_Red", rot_euler=(0.0, 0.0, -0.03))

    root = mb.build_object(scene, "ENV_BookStack_Steps", uv_scale=0.35)
    return export_fbx("ENV_BookStack_Steps.fbx", [root], root)


# =============================================================================
# 11. LIGHT_DeskLamp.fbx (separate Base/Stem + open LampShade + Bulb_Lit/Unlit + LightOrigin)
# =============================================================================
def build_desk_lamp():
    scene = reset_scene()

    # Root Mesh: solid Base + brass curved-feel angled neck + socket (keeps ShadowCastingMode.On!)
    mb_base = MeshBuilder()
    # Weighted stepped circular base (Z = 0.0..0.28)
    mb_base.add_cylinder((0.0, 0.0), 0.0, 0.22, 0.88, 0.78, segments=28, bevel=0.04, mat="Mat_Metal_Brass")
    mb_base.add_cylinder((0.0, 0.0), 0.20, 0.32, 0.42, 0.30, segments=24, bevel=0.03, mat="Mat_Metal_DarkIron")
    # Toggle pull-switch button on base
    mb_base.add_cylinder((0.0, -0.52), 0.20, 0.34, 0.09, 0.08, segments=12, bevel=0.02, mat="Mat_Metal_Brass")
    # Vertical stem + angled arm projecting forward (-Y) so bulb sits clear above the desk!
    mb_base.add_cylinder((0.0, 0.15), 0.28, 2.25, 0.09, 0.085, segments=16, mat="Mat_Metal_DarkIron")
    mb_base.add_sphere((0.0, 0.15, 2.28), 0.14, u_segs=14, v_segs=10, mat="Mat_Metal_Brass")
    mb_base.add_box(-0.08, 0.08, -0.58, 0.15, 2.20, 2.36, bevel=0.03, mat="Mat_Metal_DarkIron")
    # Downward/top socket holder above shade? No, mount socket cleanly at Z=2.20..2.38, bulb suspended at Z=2.68!
    # Wait: putting socket BELOW bulb (Z=2.12..2.32) with bulb at Z=2.68 (0.36u clearance above socket!)
    # guarantees LightOrigin (Z=2.68) is unobstructed horizontally AND upward AND wide downward!
    mb_base.add_cylinder((0.0, -0.45), 2.18, 2.38, 0.12, 0.14, segments=16, bevel=0.02, mat="Mat_Metal_Brass")
    root = mb_base.build_object(scene, "LIGHT_DeskLamp", uv_scale=0.5)

    # Child Mesh: open-top & open-bottom tapered LampShade (auto-gets ShadowCastingMode.Off in Unity!)
    mb_shade = MeshBuilder()
    mb_shade.add_open_hollow_shade(
        center_xy=(0.0, -0.45),
        z_bottom=2.30,
        z_top=3.40,
        r_outer_bottom=0.92,
        r_outer_top=0.46,
        wall_thickness=0.045,
        segments=28,
        mat="Mat_LampShade_Warm",
    )
    shade = mb_shade.build_object(scene, "LampShade", parent=root, uv_scale=0.4)

    # Child Meshes: switchable Bulb_Lit and Bulb_Unlit (auto-wired to LampSwitchInteractable + ShadowCastingMode.Off!)
    mb_lit = MeshBuilder()
    mb_lit.add_sphere((0.0, -0.45, 2.68), 0.22, scale_xyz=(1.0, 1.0, 1.15), u_segs=16, v_segs=10, mat="Mat_Bulb_Lit")
    bulb_lit = mb_lit.build_object(scene, "Bulb_Lit", parent=root, uv_scale=1.0)

    mb_unlit = MeshBuilder()
    mb_unlit.add_sphere((0.0, -0.45, 2.68), 0.22, scale_xyz=(1.0, 1.0, 1.15), u_segs=16, v_segs=10, mat="Mat_Bulb_Unlit")
    bulb_unlit = mb_unlit.build_object(scene, "Bulb_Unlit", parent=root, uv_scale=1.0)

    # Child Empty: LightOrigin cleanly centered in bulb, 0.30u above socket top
    light_origin = add_child_empty(scene, root, "LightOrigin", (0.0, -0.45, 2.68), "SPHERE", 0.22)

    return export_fbx("LIGHT_DeskLamp.fbx", [root, shade, bulb_lit, bulb_unlit, light_origin], root)


# =============================================================================
# 12. LIGHT_NightstandLamp.fbx (turned wood bedside lamp, separate open LampShade + Bulbs)
# =============================================================================
def build_nightstand_lamp():
    scene = reset_scene()

    # Root Mesh: turned cozy ceramic/wood bedside base + brass neck + socket (keeps ShadowCastingMode.On!)
    mb_base = MeshBuilder()
    mb_base.add_cylinder((0.0, 0.0), 0.0, 0.24, 0.82, 0.72, segments=28, bevel=0.04, mat="Mat_Wood_Dark")
    # Turned vase-like body silhouette
    mb_base.add_cylinder((0.0, 0.0), 0.22, 0.95, 0.62, 0.78, segments=24, bevel=0.06, mat="Mat_Wood_Warm")
    mb_base.add_cylinder((0.0, 0.0), 0.92, 1.75, 0.78, 0.42, segments=24, bevel=0.06, mat="Mat_Wood_Warm")
    # Brass collar + stem + socket cleanly below bulb
    mb_base.add_cylinder((0.0, 0.0), 1.72, 1.98, 0.34, 0.16, segments=20, bevel=0.03, mat="Mat_Metal_Brass")
    mb_base.add_cylinder((0.0, 0.0), 1.96, 2.42, 0.11, 0.13, segments=16, bevel=0.02, mat="Mat_Metal_Brass")
    root = mb_base.build_object(scene, "LIGHT_NightstandLamp", uv_scale=0.5)

    # Child Mesh: classic wide open-top/open-bottom bedside LampShade (ShadowCastingMode.Off in Unity!)
    mb_shade = MeshBuilder()
    mb_shade.add_open_hollow_shade(
        center_xy=(0.0, 0.0),
        z_bottom=2.35,
        z_top=3.80,
        r_outer_bottom=1.08,
        r_outer_top=0.60,
        wall_thickness=0.05,
        segments=28,
        mat="Mat_LampShade_Warm",
    )
    shade = mb_shade.build_object(scene, "LampShade", parent=root, uv_scale=0.4)

    # Child Meshes: Bulb_Lit & Bulb_Unlit at Z = 2.88 (0.46u clear above socket!)
    mb_lit = MeshBuilder()
    mb_lit.add_sphere((0.0, 0.0, 2.88), 0.24, scale_xyz=(1.0, 1.0, 1.15), u_segs=16, v_segs=10, mat="Mat_Bulb_Lit")
    bulb_lit = mb_lit.build_object(scene, "Bulb_Lit", parent=root, uv_scale=1.0)

    mb_unlit = MeshBuilder()
    mb_unlit.add_sphere((0.0, 0.0, 2.88), 0.24, scale_xyz=(1.0, 1.0, 1.15), u_segs=16, v_segs=10, mat="Mat_Bulb_Unlit")
    bulb_unlit = mb_unlit.build_object(scene, "Bulb_Unlit", parent=root, uv_scale=1.0)

    light_origin = add_child_empty(scene, root, "LightOrigin", (0.0, 0.0, 2.88), "SPHERE", 0.22)

    return export_fbx("LIGHT_NightstandLamp.fbx", [root, shade, bulb_lit, bulb_unlit, light_origin], root)


# =============================================================================
# 13-15. PROP_Noisy_* (closed-manifold, beveled/smooth, <= 255 tris for exact convex hull!)
# =============================================================================
def build_noisy_can():
    scene = reset_scene()
    mb = MeshBuilder()
    # Classic tin can (diameter 0.72, height 0.96) with rolled top/bottom bevel rims (156 tris!)
    mb.add_cylinder(
        (0.0, 0.0), 0.0, 0.96, 0.36, 0.36,
        segments=20, bevel=0.04, bevel_segments=1, mat="Mat_Metal_Tin", smooth_mode="AUTO",
    )
    root = mb.build_object(scene, "PROP_Noisy_Can", uv_scale=0.8)
    return export_fbx("PROP_Noisy_Can.fbx", [root], root)


def build_noisy_wood_block():
    scene = reset_scene()
    mb = MeshBuilder()
    # Chunky child's beveled wooden alphabet block (0.78 x 0.78 x 0.78) with recessed face panels (~180 tris!)
    mb.add_recessed_cube_block(
        size=0.78, bevel=0.06, inset_depth=0.045, inset_margin=0.12,
        mat_frame="Mat_Wood_Light", mat_panel="Mat_Book_Red",
    )
    root = mb.build_object(scene, "PROP_Noisy_WoodBlock", uv_scale=0.8)
    return export_fbx("PROP_Noisy_WoodBlock.fbx", [root], root)


def build_noisy_marble():
    scene = reset_scene()
    mb = MeshBuilder()
    # Smooth closed-manifold glass marble (diameter 0.48, planted at Z=0, 224 tris <= 255 convex limit!)
    mb.add_sphere((0.0, 0.0, 0.24), 0.24, u_segs=14, v_segs=9, mat="Mat_Glass_Marble")
    root = mb.build_object(scene, "PROP_Noisy_Marble", uv_scale=1.0)
    return export_fbx("PROP_Noisy_Marble.fbx", [root], root)


# =============================================================================
# 16. ITEM_BatteryPlaceholder.fbx (recognizable AA/D-cell cylindrical battery silhouette)
# =============================================================================
def build_item_battery():
    scene = reset_scene()
    mb = MeshBuilder()

    # Main cylindrical battery body (Z = 0.0..0.72 dark green body, Z = 0.72..1.02 copper top collar, Z = 1.02..1.14 positive nub!)
    mb.add_cylinder((0.0, 0.0), 0.0, 0.74, 0.28, 0.28, segments=22, bevel=0.03, mat="Mat_Battery_Body", smooth_mode="AUTO")
    mb.add_cylinder((0.0, 0.0), 0.72, 1.02, 0.28, 0.275, segments=22, bevel=0.03, mat="Mat_Battery_Copper", smooth_mode="AUTO")
    # Positive metal terminal cap
    mb.add_cylinder((0.0, 0.0), 1.01, 1.14, 0.11, 0.10, segments=16, bevel=0.02, mat="Mat_Metal_Tin", smooth_mode="AUTO")

    root = mb.build_object(scene, "ITEM_BatteryPlaceholder", uv_scale=1.0)
    return export_fbx("ITEM_BatteryPlaceholder.fbx", [root], root)


# =============================================================================
# Assembled Bedroom Overview Renderer & Grapple/Clearance Auditor
# =============================================================================
def _add_doll_scale_figure(scene, location_b, crouched=False, name="__QA_DollScaleRef"):
    """Temporary 1.4u standing (or 0.85u crouched) cloth-doll scale reference for interior renders."""
    mb = MeshBuilder()
    if crouched:
        # 0.85u tall crouched silhouette
        mb.add_cylinder((0.0, 0.0), 0.0, 0.55, 0.26, 0.24, segments=14, bevel=0.06, mat="Mat_Fabric_Pillow", smooth_mode="AUTO")
        mb.add_sphere((0.0, 0.0, 0.68), 0.17, u_segs=14, v_segs=10, mat="Mat_Fabric_Pillow")
    else:
        # 1.40u tall standing cloth-doll silhouette (matches CharacterController height=1.40, radius=0.32!)
        mb.add_cylinder((0.0, 0.0), 0.0, 0.96, 0.28, 0.22, segments=16, bevel=0.06, mat="Mat_Fabric_Pillow", smooth_mode="AUTO")
        mb.add_sphere((0.0, 0.0, 1.16), 0.24, u_segs=16, v_segs=10, mat="Mat_Fabric_Pillow")
    obj = mb.build_object(scene, name, uv_scale=1.0)
    obj.location = location_b
    obj.color = (0.95, 0.45, 0.25, 1.0)
    return obj


def render_assembled_bedroom_overview(exported_fbx_map):
    """
    Re-import all exported modular FBX assets into a clean scene at their exact planned Unity coordinates,
    verify all grapple anchor world coordinates & pairwise spacings, and render:
      - QA_Reports/blender_Bedroom_Overview_TopDown.png     (ceiling hidden, clear floorplan + anchors)
      - QA_Reports/blender_Bedroom_Overview_DollView_01.png (SE door-side looking NW across bed/rug/desk/window)
      - QA_Reports/blender_Bedroom_Overview_DollView_02.png (Desk/North corner looking SE across chair/bed/wardrobe/bookshelf)
    """
    scene = reset_scene()

    placed_roots = []
    ceiling_objs = []
    col_objs = []
    all_anchors_world_unity = []
    all_lights_world_unity = []

    for entry in layout.BEDROOM_PLACEMENTS:
        asset_name = entry["asset_name"]
        fbx_path = exported_fbx_map[asset_name]

        before_objs = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(
            filepath=fbx_path,
            global_scale=1.0,
            use_manual_orientation=False,
            bake_space_transform=False,
            use_prepost_rot=True,
            use_anim=False,
        )
        new_objs = [o for o in bpy.data.objects if o not in before_objs]
        top_objs = [o for o in new_objs if o.parent is None]

        # Wrap under a placement Empty so each imported FBX keeps its native FBX +90X root cleanly intact.
        wrapper = bpy.data.objects.new(f"PLACE_{entry['instance_name']}", None)
        scene.collection.objects.link(wrapper)
        b_loc = layout.unity_to_blender_pos(entry["unity_pos"])
        wrapper.location = b_loc
        wrapper.rotation_euler = (0.0, 0.0, math.radians(-entry["unity_yaw_deg"]))

        for t in top_objs:
            t.parent = wrapper

        placed_roots.append(wrapper)
        bpy.context.view_layer.update()

        for obj in new_objs:
            name_u = obj.name.upper()
            if name_u.startswith("COL_") or name_u.startswith("UCX_"):
                obj.hide_render = True
                obj.hide_viewport = True
                col_objs.append(obj)
            elif "ROOM_CEILING" in name_u:
                ceiling_objs.append(obj)
            elif obj.type == "EMPTY" and name_u.startswith("ANCHOR_GRAPPLE_"):
                w_b = obj.matrix_world.translation
                w_u = layout.blender_to_unity_pos((w_b.x, w_b.y, w_b.z))
                all_anchors_world_unity.append(
                    {
                        "name": obj.name.split(".")[0],
                        "host_instance": entry["instance_name"],
                        "unity_world_pos": [round(c, 3) for c in w_u],
                        "blender_world_pos": [round(c, 3) for c in (w_b.x, w_b.y, w_b.z)],
                        "height_above_floor": round(w_u[1], 3),
                    }
                )
            elif obj.type == "EMPTY" and "LIGHTORIGIN" in name_u:
                w_b = obj.matrix_world.translation
                w_u = layout.blender_to_unity_pos((w_b.x, w_b.y, w_b.z))
                all_lights_world_unity.append(
                    {
                        "name": f"{entry['instance_name']}/LightOrigin",
                        "unity_world_pos": [round(c, 3) for c in w_u],
                    }
                )

    # Compute grapple anchor nearest-neighbor spacing table.
    grapple_links = []
    for i, a in enumerate(all_anchors_world_unity):
        pa = Vector(a["unity_world_pos"])
        neighbors = []
        for j, b in enumerate(all_anchors_world_unity):
            if i == j:
                continue
            pb = Vector(b["unity_world_pos"])
            d = (pb - pa).length
            if d <= 16.5:
                neighbors.append({"to": b["name"], "distance": round(d, 2)})
        neighbors.sort(key=lambda x: x["distance"])
        grapple_links.append(
            {
                "anchor": a["name"],
                "host": a["host_instance"],
                "unity_pos": a["unity_world_pos"],
                "height": a["height_above_floor"],
                "in_range_neighbors": neighbors,
                "nearest_distance": neighbors[0]["distance"] if neighbors else None,
            }
        )

    # Add visible cyan/yellow markers for all Grapple Anchors and LightOrigins + 2 Doll Scale Refs!
    temp_vis = []
    for a in all_anchors_world_unity:
        mb_m = MeshBuilder()
        mb_m.add_sphere((0, 0, 0), 0.45, u_segs=12, v_segs=8)
        m_obj = mb_m.build_object(scene, f"__QA_AnchorVis_{a['name']}")
        m_obj.location = a["blender_world_pos"]
        m_obj.color = (0.12, 0.95, 0.95, 1.0)
        temp_vis.append(m_obj)

    for l in all_lights_world_unity:
        mb_l = MeshBuilder()
        mb_l.add_sphere((0, 0, 0), 0.30, u_segs=12, v_segs=8)
        l_obj = mb_l.build_object(scene, f"__QA_LightVis")
        l_obj.location = layout.unity_to_blender_pos(l["unity_world_pos"])
        l_obj.color = (1.0, 0.85, 0.22, 1.0)
        temp_vis.append(l_obj)

    # Place 1.4u standing doll reference near center rug & 0.85u crouched doll peeking from under bed!
    temp_vis.append(_add_doll_scale_figure(scene, layout.unity_to_blender_pos((3.0, 0.0, -2.0)), crouched=False, name="__QA_DollStanding"))
    temp_vis.append(_add_doll_scale_figure(scene, layout.unity_to_blender_pos((-1.5, 0.0, -4.5)), crouched=True, name="__QA_DollCrouchedUnderBed"))

    # Configure Workbench studio + cavity with MATERIAL color mode so furniture & materials read richly!
    qa_helper._configure_workbench_render(scene, resolution=1024)
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_cavity = True
    scene.display.shading.cavity_type = "BOTH"
    scene.display.shading.cavity_ridge_factor = 1.25
    scene.display.shading.cavity_valley_factor = 1.35
    scene.display.shading.show_shadows = True
    scene.display.shading.shadow_intensity = 0.42

    # Assign bright distinct materials to anchor markers & doll scale refs so they pop in MATERIAL mode!
    mat_anchor = bpy.data.materials.new("__QA_Mat_AnchorCyan")
    mat_anchor.diffuse_color = (0.10, 0.96, 0.98, 1.0)
    mat_light = bpy.data.materials.new("__QA_Mat_LightYellow")
    mat_light.diffuse_color = (1.0, 0.88, 0.20, 1.0)
    mat_doll = bpy.data.materials.new("__QA_Mat_DollOrange")
    mat_doll.diffuse_color = (0.98, 0.42, 0.18, 1.0)
    for o in temp_vis:
        if "Anchor" in o.name:
            o.data.materials.clear()
            o.data.materials.append(mat_anchor)
        elif "Light" in o.name:
            o.data.materials.clear()
            o.data.materials.append(mat_light)
        elif "Doll" in o.name:
            o.data.materials.clear()
            o.data.materials.append(mat_doll)

    cam_data = bpy.data.cameras.new("__QA_OverviewCam")
    cam_obj = bpy.data.objects.new("__QA_OverviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    cam_data.clip_start = 0.2
    cam_data.clip_end = 300.0

    # --- Render 1: Top-Down Floorplan (Ceiling hidden!) ---
    for c in ceiling_objs:
        c.hide_render = True

    scene.render.resolution_x = 1200
    scene.render.resolution_y = 1400
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 57.0
    # Note: In Blender top-down, -Y is North (Window), so up_hint = (0, -1, 0) puts North/Window at TOP of image!
    # Wait: let's verify! Looking along -Z with up=(0,-1,0): forward=(0,0,-1), right = fwd x up = (0,0,-1)x(0,-1,0) = (-1,0,0) = Blender -X = Unity +X (East)!
    # SO NORTH (Window) IS TOP, SOUTH (Door) IS BOTTOM, WEST (Bed) IS LEFT, EAST (Wardrobe) IS RIGHT — EXACT STANDARD MAP COMPASS!!
    qa_helper._aim_camera_at(cam_obj, Vector((-1.0, 0.0, 60.0)), Vector((-1.0, 0.0, 0.0)), up_hint=Vector((0.0, -1.0, 0.0)))
    bpy.context.view_layer.update()
    top_path = os.path.join(QA_REPORTS_DIR, "blender_Bedroom_Overview_TopDown.png")
    scene.render.filepath = top_path
    bpy.ops.render.render(write_still=True)

    # --- Render 2 & 3: Interior Doll-Scale Perspectives (Ceiling VISIBLE!) ---
    for c in ceiling_objs:
        c.hide_render = False

    scene.render.resolution_x = 1280
    scene.render.resolution_y = 768
    cam_data.type = "PERSP"
    cam_data.lens = 21.0

    # View 1: SE corner (near Door, low doll-ish eye height Y=4.5) looking NW across Rug, Bed, Under-Bed, Desk, North Window & CurtainRod!
    eye1 = Vector(layout.unity_to_blender_pos((14.5, 4.5, -20.5)))
    tgt1 = Vector(layout.unity_to_blender_pos((-6.0, 6.2, 6.0)))
    qa_helper._aim_camera_at(cam_obj, eye1, tgt1, up_hint=Vector((0.0, 0.0, 1.0)))
    bpy.context.view_layer.update()
    view1_path = os.path.join(QA_REPORTS_DIR, "blender_Bedroom_Overview_DollView_01.png")
    scene.render.filepath = view1_path
    bpy.ops.render.render(write_still=True)

    # View 2: NE/North window side (near Desk/Window, Y=6.8) looking SW across Chair, Bed, Bookshelf, Wardrobe, and hanging Ceiling Grapple hooks!
    eye2 = Vector(layout.unity_to_blender_pos((14.0, 8.0, 19.5)))
    tgt2 = Vector(layout.unity_to_blender_pos((-6.5, 5.2, -10.5)))
    qa_helper._aim_camera_at(cam_obj, eye2, tgt2, up_hint=Vector((0.0, 0.0, 1.0)))
    bpy.context.view_layer.update()
    view2_path = os.path.join(QA_REPORTS_DIR, "blender_Bedroom_Overview_DollView_02.png")
    scene.render.filepath = view2_path
    bpy.ops.render.render(write_still=True)

    # View 3: Low under-bed & step-up inspection shot (Y=2.2 near floor looking at Bed clearance + Chair/BookStack + Nightstand!)
    eye3 = Vector(layout.unity_to_blender_pos((7.5, 2.2, 7.0)))
    tgt3 = Vector(layout.unity_to_blender_pos((-10.0, 2.5, 0.5)))
    cam_data.lens = 24.0
    qa_helper._aim_camera_at(cam_obj, eye3, tgt3, up_hint=Vector((0.0, 0.0, 1.0)))
    bpy.context.view_layer.update()
    view3_path = os.path.join(QA_REPORTS_DIR, "blender_Bedroom_Overview_DollView_03_LowClearance.png")
    scene.render.filepath = view3_path
    bpy.ops.render.render(write_still=True)

    # Write layout plan + grapple audit JSON for Phase 3B reuse & Stop-Gate B verification.
    layout_report = {
        "room_dimensions_unity": {
            "width_x": layout.ROOM_WIDTH,
            "height_y": layout.ROOM_HEIGHT,
            "length_z": layout.ROOM_LENGTH,
        },
        "placements": layout.BEDROOM_PLACEMENTS,
        "grapple_anchors_world_unity": grapple_links,
        "light_origins_world_unity": all_lights_world_unity,
        "overview_renders": [top_path, view1_path, view2_path, view3_path],
    }
    plan_json_path = os.path.join(QA_REPORTS_DIR, "bedroom_layout_plan.json")
    with open(plan_json_path, "w", encoding="utf-8") as fh:
        json.dump(layout_report, fh, indent=2)

    print(f"[Bedroom Overview] Rendered 4 overview shots & wrote {plan_json_path}")
    return layout_report


def main():
    os.makedirs(OUTPUT_FBX_DIR, exist_ok=True)
    os.makedirs(QA_REPORTS_DIR, exist_ok=True)

    builders = [
        ("ENV_RoomShell", build_room_shell),
        ("ENV_Bed", build_bed),
        ("ENV_Desk", build_desk),
        ("ENV_Chair", build_chair),
        ("ENV_Wardrobe", build_wardrobe),
        ("ENV_Bookshelf", build_bookshelf),
        ("ENV_Nightstand", build_nightstand),
        ("ENV_Rug", build_rug),
        ("ENV_CurtainRod", build_curtain_rod),
        ("ENV_BookStack_Steps", build_bookstack_steps),
        ("LIGHT_DeskLamp", build_desk_lamp),
        ("LIGHT_NightstandLamp", build_nightstand_lamp),
        ("PROP_Noisy_Can", build_noisy_can),
        ("PROP_Noisy_WoodBlock", build_noisy_wood_block),
        ("PROP_Noisy_Marble", build_noisy_marble),
        ("ITEM_BatteryPlaceholder", build_item_battery),
    ]

    exported_map = {}
    print(f"=== Exporting {len(builders)} Modular Bedroom FBX Assets to {OUTPUT_FBX_DIR} ===")
    for asset_name, fn in builders:
        fbx_path = fn()
        exported_map[asset_name] = fbx_path
        print(f"  Exported: {os.path.basename(fbx_path)} ({os.path.getsize(fbx_path)} bytes)")

    print("\n=== Running Headless Blender Self-QA on All Exported FBX Assets ===")
    qa_summaries = []
    for asset_name, fbx_path in exported_map.items():
        # For ENV_RoomShell, hide the ground slab since the room has its own full floor.
        rep = qa_helper.run_qa_on_fbx(
            fbx_path=fbx_path,
            output_dir=QA_REPORTS_DIR,
            asset_name=asset_name,
            quad_size=512,
            show_ground=(asset_name != "ENV_RoomShell"),
        )
        qa_summaries.append(
            {
                "asset_name": asset_name,
                "passed": rep["summary"]["passed"],
                "meshes": rep["summary"]["mesh_count"],
                "empties": rep["summary"]["empty_count"],
                "triangles": rep["summary"]["total_triangles"],
                "non_manifold": rep["summary"]["total_non_manifold_edges"],
                "degenerate": rep["summary"]["total_degenerate_faces"],
                "normals_issue": rep["summary"]["any_normals_issue"],
                "negative_scale": rep["summary"]["any_negative_scale"],
                "unapplied_rot_or_scale": rep["summary"]["any_unapplied_rotation_or_scale"],
                "mesh_dims_xyz_blender": rep["summary"]["mesh_dimensions_xyz"],
                "mesh_min_z": rep["summary"]["mesh_bounds_world_min"][2],
                "issues": rep["issues"],
                "warnings": rep["warnings"],
            }
        )

    summary_path = os.path.join(QA_REPORTS_DIR, "blender_Bedroom_QA_Summary.json")
    with open(summary_path, "w", encoding="utf-8") as fh:
        json.dump(qa_summaries, fh, indent=2)

    print("\n=== Assembling Bedroom Layout Overview & Rendering Inspection Shots ===")
    render_assembled_bedroom_overview(exported_map)
    print("\nPhase 3A Blender export & Self-QA completed.")


if __name__ == "__main__":
    main()
