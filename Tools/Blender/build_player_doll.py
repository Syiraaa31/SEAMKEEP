"""
Phase 4A.5 — Stylized 2-Bone Articulated Handmade Cloth Doll Generator & Self-QA Runner (Blender 5.3.1)

Generates and exports the articulated hero character:
    Assets/_Project/Art/Models/Characters/CHAR_PlayerDoll.fbx

Specs:
- Exact standing height: 1.40 UU (10x real-world scale, matching CharacterController), feet flush at Z = 0.00.
- Facing: Blender -Y (= Unity +Z forward), Up = Blender +Z (= Unity +Y).
- Left/Right convention: Character Left = Blender +X (= Unity -X), Character Right = Blender -X (= Unity +X).
- Exact 2-bone leg constants (shared with DollProceduralAnimator.cs for zero-clipping analytic crouch IK):
    STANDING_HIP_HEIGHT (H0) = 0.440 UU
    UPPER_LEG_LENGTH    (L1) = 0.220 UU
    LOWER_LEG_LENGTH    (L2) = 0.220 UU
- Articulated true-joint hierarchy with rounded overlap caps (clean up to 95 deg bend, zero gaps/pinching),
  exact (0,0,0) FBX rotation, and (1,1,1) scale on EVERY node:
    CHAR_PlayerDoll (root at origin)
      └── Hips
            ├── UpperLeg_L
            │     └── LowerLeg_L
            ├── UpperLeg_R
            │     └── LowerLeg_R
            └── Torso
                  ├── Head
                  │     └── BeaniePomPom
                  ├── UpperArm_L
                  │     └── LowerArm_L
                  ├── UpperArm_R
                  │     └── LowerArm_R
                  ├── ScarfTail_01
                  │     └── ScarfTail_02
                  └── ThreadSpoolAnchor
- Renders both standard 2x2 QA contact sheet (from exported FBX) + dedicated shaded color Front/3-4/Back beauty sheet:
    QA_Reports/blender_CHAR_PlayerDoll_Closeup.png

Usage:
    blender.exe --background --factory-startup --python Tools/Blender/build_player_doll.py
"""

import json
import math
import os
import sys
import tempfile

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import blender_qa_helper as qa_helper

OUTPUT_FBX_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Art", "Models", "Characters")
OUTPUT_FBX_PATH = os.path.join(OUTPUT_FBX_DIR, "CHAR_PlayerDoll.fbx")
QA_REPORTS_DIR = os.path.join(PROJECT_ROOT, "QA_Reports")

# Exact 2-bone leg geometry constants (mirrored in DollProceduralAnimator.cs for analytic crouch IK)
STANDING_HIP_HEIGHT = 0.440  # H0: Hip/UpperLeg pivot Z above flat bootie sole (Z = 0.000)
UPPER_LEG_LENGTH = 0.220     # L1: UpperLeg pivot (0.440) -> LowerLeg knee pivot (0.220)
LOWER_LEG_LENGTH = 0.220     # L2: LowerLeg knee pivot (0.220) -> Bootie sole bottom (0.000)
LEG_LATERAL_X = 0.108        # Exact hip/knee X offset (symmetric +/-)

# Iconic high-contrast handcrafted cloth doll palette (pops cleanly against warm honey-oak & walnut bedroom).
MATERIAL_DEFS = {
    "Mat_Doll_ClothLinen": ((0.92, 0.85, 0.73, 1.0), 0.88, 0.0),      # Warm oatmeal / linen skin & shirt
    "Mat_Doll_OverallsDenim": ((0.16, 0.30, 0.50, 1.0), 0.86, 0.0),   # Deep cozy indigo denim overalls & beanie crown
    "Mat_Doll_ScarfTerracotta": ((0.82, 0.31, 0.20, 1.0), 0.90, 0.0), # Warm terracotta / burnt coral scarf & beanie cuff/pom
    "Mat_Doll_CheekBlush": ((0.90, 0.49, 0.43, 1.0), 0.92, 0.0),      # Soft rosy felt cheeks
    "Mat_Doll_ButtonEye": ((0.05, 0.04, 0.04, 1.0), 0.12, 0.04),      # Glossy dark espresso button eyes
    "Mat_Doll_StitchCream": ((0.96, 0.91, 0.78, 1.0), 0.82, 0.0),     # Warm cream X-stitches & seam trim
    "Mat_Doll_StitchDark": ((0.28, 0.16, 0.10, 1.0), 0.82, 0.0),      # Warm chestnut-cocoa yarn bangs, smile, booties & straps
    "Mat_Doll_WoodSpool": ((0.58, 0.36, 0.18, 1.0), 0.45, 0.0),       # Turned honey-walnut wood spool & overall buttons
    "Mat_Doll_ThreadGold": ((0.97, 0.86, 0.52, 1.0), 0.62, 0.0),      # Golden-ivory thread matching grapple line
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
    base_col, roughness, metallic = MATERIAL_DEFS.get(name, ((0.8, 0.8, 0.8, 1.0), 0.7, 0.0))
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
    return mat


def _rotation_aligning_z_to_normal(normal_vec, up_hint=Vector((0.0, 0.0, 1.0))):
    """Build a right-handed 4x4 rotation matrix whose local +Z points along `normal_vec`."""
    z_axis = Vector(normal_vec).normalized()
    x_axis = up_hint.cross(z_axis)
    if x_axis.length < 1e-5:
        x_axis = Vector((1.0, 0.0, 0.0))
    else:
        x_axis.normalize()
    y_axis = z_axis.cross(x_axis).normalized()
    return Matrix(
        (
            (x_axis.x, y_axis.x, z_axis.x, 0.0),
            (x_axis.y, y_axis.y, z_axis.y, 0.0),
            (x_axis.z, y_axis.z, z_axis.z, 0.0),
            (0.0, 0.0, 0.0, 1.0),
        )
    )


def _ellipsoid_surface_point_and_normal(center, radii, dir_vec, taper_z=0.0):
    """Evaluate exact surface position and outward normal of our tapered head ellipsoid along `dir_vec`."""
    d = Vector(dir_vec).normalized()
    rx, ry, rz = radii
    # Solve (t*dx/rx)^2 + (t*dy/ry)^2 + (t*dz/rz)^2 = 1 for unit sphere param (ux, uy, uz)
    inv_len = math.sqrt((d.x / rx) ** 2 + (d.y / ry) ** 2 + (d.z / rz) ** 2)
    ux = (d.x / rx) / inv_len
    uy = (d.y / ry) / inv_len
    uz = (d.z / rz) / inv_len
    t_scale = 1.0 - taper_z * uz
    pt = Vector(center) + Vector((ux * rx * t_scale, uy * ry * t_scale, uz * rz))
    norm = Vector((ux / (rx * t_scale), uy / (ry * t_scale), uz / rz)).normalized()
    return pt, norm


class DollPartBuilder:
    """
    Smooth-shaded, closed-manifold BMesh part builder authoring geometry in WORLD Z-up space,
    then recentering vertices around `pivot_world` so the Blender object sits cleanly at
    the exact articulated joint pivot with zero rotation and unit scale.
    """

    def __init__(self, pivot_world):
        self.pivot = Vector(pivot_world)
        self.bm = bmesh.new()
        self.materials = []
        self._mat_to_idx = {}

    def mat_index(self, mat_name):
        idx = self._mat_to_idx.get(mat_name)
        if idx is None:
            idx = len(self.materials)
            self.materials.append(mat_name)
            self._mat_to_idx[mat_name] = idx
        return idx

    def _merge(self, sub_bm, mat_name, smooth=True):
        bmesh.ops.recalc_face_normals(sub_bm, faces=sub_bm.faces[:])
        sub_bm.normal_update()
        m_idx = self.mat_index(mat_name)
        vmap = {v: self.bm.verts.new(v.co - self.pivot) for v in sub_bm.verts}
        for f in sub_bm.faces:
            try:
                nf = self.bm.faces.new([vmap[v] for v in f.verts])
            except ValueError:
                continue
            nf.material_index = m_idx
            nf.smooth = smooth
        sub_bm.free()

    def add_ellipsoid(
        self,
        center,
        radii,
        u_segs=18,
        v_segs=12,
        rot_euler=None,
        rot_matrix=None,
        mat="Mat_Doll_ClothLinen",
        taper_z=0.0,
        flatten_bottom_z=None,
    ):
        sub = bmesh.new()
        bmesh.ops.create_uvsphere(sub, u_segments=u_segs, v_segments=v_segs, radius=1.0)
        rx, ry, rz = radii
        for v in sub.verts:
            x, y, z = v.co.x, v.co.y, v.co.z
            t_scale = 1.0 - taper_z * z
            v.co = Vector((x * rx * t_scale, y * ry * t_scale, z * rz))

        xform = Matrix.Translation(Vector(center))
        if rot_matrix is not None:
            xform = xform @ rot_matrix
        elif rot_euler is not None:
            xform = xform @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)

        if flatten_bottom_z is not None:
            for v in sub.verts:
                if v.co.z < flatten_bottom_z:
                    v.co.z = flatten_bottom_z

        self._merge(sub, mat, smooth=True)

    def add_capsule(self, p0, p1, r0, r1=None, segs=14, rings=4, mat="Mat_Doll_ClothLinen", flatten_bottom_z=None, belly=0.05):
        if r1 is None:
            r1 = r0
        p0 = Vector(p0)
        p1 = Vector(p1)
        axis = p1 - p0
        if axis.length < 1e-5:
            return
        z_dir = axis.normalized()
        up_ref = Vector((1.0, 0.0, 0.0)) if abs(z_dir.z) > 0.92 else Vector((0.0, 0.0, 1.0))
        x_dir = up_ref.cross(z_dir).normalized()
        y_dir = z_dir.cross(x_dir).normalized()

        sub = bmesh.new()
        profile = []
        for k in range(1, rings):
            ang = -math.pi * 0.5 + (math.pi * 0.5) * (k / rings)
            profile.append((p0 + z_dir * (math.sin(ang) * r0), math.cos(ang) * r0))
        for s in range(3):
            t = s / 2.0
            rad = (r0 * (1.0 - t) + r1 * t) * (1.0 + belly * math.sin(t * math.pi))
            profile.append((p0.lerp(p1, t), rad))
        for k in range(1, rings):
            ang = (math.pi * 0.5) * (k / rings)
            profile.append((p1 + z_dir * (math.sin(ang) * r1), math.cos(ang) * r1))

        bottom_pole = sub.verts.new(p0 - z_dir * r0)
        top_pole = sub.verts.new(p1 + z_dir * r1)

        ring_verts = []
        for c_pos, rad in profile:
            ring = []
            for i in range(segs):
                a = (2.0 * math.pi * i) / segs
                ring.append(sub.verts.new(c_pos + (x_dir * math.cos(a) + y_dir * math.sin(a)) * rad))
            ring_verts.append(ring)

        for i in range(segs):
            ni = (i + 1) % segs
            sub.faces.new((bottom_pole, ring_verts[0][ni], ring_verts[0][i]))
        for r_idx in range(len(ring_verts) - 1):
            ra, rb = ring_verts[r_idx], ring_verts[r_idx + 1]
            for i in range(segs):
                ni = (i + 1) % segs
                sub.faces.new((ra[i], ra[ni], rb[ni], rb[i]))
        for i in range(segs):
            ni = (i + 1) % segs
            sub.faces.new((top_pole, ring_verts[-1][i], ring_verts[-1][ni]))

        if flatten_bottom_z is not None:
            for v in sub.verts:
                if v.co.z < flatten_bottom_z:
                    v.co.z = flatten_bottom_z

        self._merge(sub, mat, smooth=True)

    def add_cylinder(
        self,
        center,
        depth,
        r_bottom,
        r_top=None,
        segs=18,
        bevel=0.0,
        rot_euler=None,
        rot_matrix=None,
        mat="Mat_Doll_WoodSpool",
        smooth=True,
    ):
        if r_top is None:
            r_top = r_bottom
        sub = bmesh.new()
        bmesh.ops.create_cone(
            sub,
            cap_ends=True,
            cap_tris=False,
            segments=segs,
            radius1=r_bottom,
            radius2=r_top,
            depth=depth,
        )
        if bevel > 1e-5:
            rim_edges = [e for e in sub.edges if any(len(f.verts) > 4 for f in e.link_faces)]
            if rim_edges:
                safe_b = min(bevel, depth * 0.30, min(r_bottom, r_top) * 0.34)
                bmesh.ops.bevel(
                    sub,
                    geom=rim_edges,
                    offset=safe_b,
                    offset_type="OFFSET",
                    segments=1,
                    profile=0.5,
                    affect="EDGES",
                    clamp_overlap=True,
                )
        xform = Matrix.Translation(Vector(center))
        if rot_matrix is not None:
            xform = xform @ rot_matrix
        elif rot_euler is not None:
            xform = xform @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
        self._merge(sub, mat, smooth=smooth)

    def add_torus(
        self,
        center,
        major_rx,
        major_ry,
        minor_r,
        major_segs=20,
        minor_segs=8,
        rot_euler=None,
        mat="Mat_Doll_ScarfTerracotta",
        rib_count=0,
        rib_amp=0.0,
    ):
        sub = bmesh.new()
        rings = []
        for i in range(major_segs):
            u = (2.0 * math.pi * i) / major_segs
            cu, su = math.cos(u), math.sin(u)
            rib = 1.0 + (rib_amp * math.sin(u * rib_count) if rib_count > 0 else 0.0)
            cx = major_rx * cu
            cy = major_ry * su
            nx = major_ry * cu
            ny = major_rx * su
            nlen = math.hypot(nx, ny)
            nx /= nlen
            ny /= nlen
            ring = []
            for j in range(minor_segs):
                v = (2.0 * math.pi * j) / minor_segs
                cv, sv = math.cos(v), math.sin(v)
                r_local = minor_r * rib
                ring.append(sub.verts.new((cx + nx * (r_local * cv), cy + ny * (r_local * cv), r_local * sv)))
            rings.append(ring)

        for i in range(major_segs):
            ni = (i + 1) % major_segs
            for j in range(minor_segs):
                nj = (j + 1) % minor_segs
                sub.faces.new((rings[i][j], rings[ni][j], rings[ni][nj], rings[i][nj]))

        xform = Matrix.Translation(Vector(center))
        if rot_euler is not None:
            xform = xform @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
        self._merge(sub, mat, smooth=True)

    def add_curved_tube(self, points, radii, segs=8, mat="Mat_Doll_StitchDark"):
        """Smooth closed curved embroidery thread / curved yarn lock along a 3D spine."""
        n = len(points)
        if n < 2:
            return
        pts = [Vector(p) for p in points]
        sub = bmesh.new()
        rings = []
        for i in range(n):
            if i == 0:
                tangent = (pts[1] - pts[0]).normalized()
            elif i == n - 1:
                tangent = (pts[-1] - pts[-2]).normalized()
            else:
                tangent = (pts[i + 1] - pts[i - 1]).normalized()
            ref = Vector((0.0, 0.0, 1.0)) if abs(tangent.z) < 0.88 else Vector((1.0, 0.0, 0.0))
            side = tangent.cross(ref).normalized()
            up = side.cross(tangent).normalized()
            r = radii[i]
            ring = []
            for j in range(segs):
                a = (2.0 * math.pi * j) / segs
                ring.append(sub.verts.new(pts[i] + (side * math.cos(a) + up * math.sin(a)) * r))
            rings.append(ring)

        for i in range(n - 1):
            ra, rb = rings[i], rings[i + 1]
            for j in range(segs):
                nj = (j + 1) % segs
                sub.faces.new((ra[j], ra[nj], rb[nj], rb[j]))

        # Rounded end caps
        t0 = (pts[1] - pts[0]).normalized()
        t1 = (pts[-1] - pts[-2]).normalized()
        cap0 = sub.verts.new(pts[0] - t0 * (radii[0] * 0.75))
        cap1 = sub.verts.new(pts[-1] + t1 * (radii[-1] * 0.75))
        for j in range(segs):
            nj = (j + 1) % segs
            sub.faces.new((cap0, rings[0][nj], rings[0][j]))
            sub.faces.new((cap1, rings[-1][j], rings[-1][nj]))

        self._merge(sub, mat, smooth=True)

    def add_curved_ribbon(self, points, widths, thicknesses, mat="Mat_Doll_ScarfTerracotta"):
        n = len(points)
        if n < 2:
            return
        pts = [Vector(p) for p in points]
        sub = bmesh.new()
        sections = []

        for i in range(n):
            if i == 0:
                tangent = (pts[1] - pts[0]).normalized()
            elif i == n - 1:
                tangent = (pts[-1] - pts[-2]).normalized()
            else:
                tangent = (pts[i + 1] - pts[i - 1]).normalized()

            ref = Vector((1.0, 0.0, 0.0)) if abs(tangent.x) < 0.85 else Vector((0.0, 1.0, 0.0))
            side = tangent.cross(ref).normalized()
            normal = side.cross(tangent).normalized()

            hw = widths[i] * 0.5
            ht = thicknesses[i] * 0.5
            offsets = [
                (-hw, 0.0),
                (-hw * 0.65, ht),
                (hw * 0.65, ht),
                (hw, 0.0),
                (hw * 0.65, -ht),
                (-hw * 0.65, -ht),
            ]
            sections.append([sub.verts.new(pts[i] + side * ox + normal * oy) for ox, oy in offsets])

        m = len(sections[0])
        for i in range(n - 1):
            ra, rb = sections[i], sections[i + 1]
            for j in range(m):
                nj = (j + 1) % m
                sub.faces.new((ra[j], ra[nj], rb[nj], rb[j]))

        sub.faces.new(list(reversed(sections[0])))
        sub.faces.new(sections[-1])
        self._merge(sub, mat, smooth=True)

    def add_box_beveled(self, center, size_xyz, bevel=0.008, rot_euler=None, mat="Mat_Doll_OverallsDenim"):
        sub = bmesh.new()
        bmesh.ops.create_cube(sub, size=1.0, matrix=Matrix.Diagonal((size_xyz[0], size_xyz[1], size_xyz[2], 1.0)))
        if bevel > 1e-5:
            safe_b = min(bevel, min(size_xyz) * 0.36)
            bmesh.ops.bevel(
                sub,
                geom=list(sub.edges),
                offset=safe_b,
                offset_type="OFFSET",
                segments=1,
                profile=0.5,
                affect="EDGES",
                clamp_overlap=True,
            )
        xform = Matrix.Translation(Vector(center))
        if rot_euler is not None:
            xform = xform @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
        self._merge(sub, mat, smooth=True)

    def add_surface_button_eye(self, surface_pt, surface_normal, radius):
        """Glossy button eye seated flush onto the curved head surface with crisp warm cream X-stitches."""
        rot_mat = _rotation_aligning_z_to_normal(surface_normal)
        # Seat button center slightly tucked into the cloth cheek so it hugs the head warmly
        center = surface_pt + surface_normal * (radius * 0.06)
        xform = Matrix.Translation(center) @ rot_mat

        # Smooth beveled button body
        sub = bmesh.new()
        bmesh.ops.create_cone(
            sub,
            cap_ends=True,
            cap_tris=False,
            segments=18,
            radius1=radius * 0.96,
            radius2=radius,
            depth=radius * 0.34,
        )
        rim_edges = [e for e in sub.edges if any(len(f.verts) > 4 for f in e.link_faces)]
        bmesh.ops.bevel(
            sub,
            geom=rim_edges,
            offset=radius * 0.13,
            offset_type="OFFSET",
            segments=1,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
        self._merge(sub, "Mat_Doll_ButtonEye", smooth=True)

        # Raised contrasting cream X-stitch threads centered cleanly on the front (+Z local) face
        for diag_sign in (-1.0, 1.0):
            s_sub = bmesh.new()
            bmesh.ops.create_uvsphere(s_sub, u_segments=8, v_segments=6, radius=1.0)
            s_len = radius * 0.44
            s_thick = radius * 0.11
            scale_m = Matrix.Diagonal((s_len, s_thick, s_thick * 0.9, 1.0))
            rot_diag = Matrix.Rotation(math.radians(45.0 * diag_sign), 4, "Z")
            local_m = Matrix.Translation((0.0, 0.0, radius * 0.19)) @ rot_diag @ scale_m
            bmesh.ops.transform(s_sub, matrix=xform @ local_m, verts=s_sub.verts)
            self._merge(s_sub, "Mat_Doll_StitchCream", smooth=True)

    def build(self, scene, name, parent=None, uv_scale=2.2):
        """Verify closed manifold, assign clean box cloth UVs, and create object at exact joint pivot."""
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        self.bm.normal_update()

        non_manifold = [e for e in self.bm.edges if not e.is_manifold]
        if non_manifold:
            raise RuntimeError(f"Doll part '{name}' has {len(non_manifold)} non-manifold edges!")

        degen = [f for f in self.bm.faces if f.calc_area() < 1e-8]
        if degen:
            bmesh.ops.dissolve_degenerate(self.bm, dist=1e-5, edges=self.bm.edges[:])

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
            parent_world_loc = parent.matrix_world.translation
            obj.location = self.pivot - parent_world_loc
        else:
            obj.location = self.pivot.copy()

        obj.rotation_euler = (0.0, 0.0, 0.0)
        obj.scale = (1.0, 1.0, 1.0)
        bpy.context.view_layer.update()
        return obj


def add_empty(scene, name, world_pos, parent=None, display_size=0.14):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "PLAIN_AXES"
    empty.empty_display_size = display_size
    scene.collection.objects.link(empty)
    if parent is not None:
        empty.parent = parent
        empty.matrix_parent_inverse = Matrix.Identity(4)
        empty.location = Vector(world_pos) - parent.matrix_world.translation
    else:
        empty.location = Vector(world_pos)
    empty.rotation_euler = (0.0, 0.0, 0.0)
    empty.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()
    return empty


def build_player_doll():
    scene = reset_scene()

    # Exact standing height: 1.40 UU, feet bottom flush at Z = 0.00.
    # World Z-up authoring coordinates (converted losslessly to Unity Y-up on FBX export):
    #   Face looks toward Blender -Y (= Unity +Z forward)
    #   Character Left = Blender +X (= Unity -X), Character Right = Blender -X (= Unity +X)
    p_hips = Vector((0.0, 0.0, STANDING_HIP_HEIGHT))
    p_upper_leg_l = Vector((LEG_LATERAL_X, 0.0, STANDING_HIP_HEIGHT))
    p_lower_leg_l = Vector((LEG_LATERAL_X, 0.0, LOWER_LEG_LENGTH))
    p_upper_leg_r = Vector((-LEG_LATERAL_X, 0.0, STANDING_HIP_HEIGHT))
    p_lower_leg_r = Vector((-LEG_LATERAL_X, 0.0, LOWER_LEG_LENGTH))

    p_torso = Vector((0.0, 0.0, 0.510))
    p_head = Vector((0.0, -0.005, 0.800))
    p_beanie_pom = Vector((0.0, 0.068, 1.258))

    p_upper_arm_l = Vector((0.200, 0.0, 0.725))
    p_lower_arm_l = Vector((0.258, -0.012, 0.602))
    p_upper_arm_r = Vector((-0.200, 0.0, 0.725))
    p_lower_arm_r = Vector((-0.258, -0.012, 0.602))

    p_scarf_01 = Vector((0.082, 0.132, 0.775))
    p_scarf_02 = Vector((0.144, 0.220, 0.635))
    p_spool_anchor = Vector((0.0, 0.280, 0.665))

    root = add_empty(scene, "CHAR_PlayerDoll", (0.0, 0.0, 0.0), parent=None, display_size=0.24)

    # -------------------------------------------------------------------------
    # 1. Hips (Plump deep indigo denim overalls lower shorts/pelvis)
    # -------------------------------------------------------------------------
    mb_hips = DollPartBuilder(p_hips)
    mb_hips.add_ellipsoid(
        center=(0.0, 0.0, 0.468),
        radii=(0.200, 0.170, 0.142),
        u_segs=20,
        v_segs=12,
        taper_z=-0.08,
        mat="Mat_Doll_OverallsDenim",
    )
    hips_obj = mb_hips.build(scene, "Hips", parent=root, uv_scale=2.2)

    # -------------------------------------------------------------------------
    # 2. 2-Bone Articulated Legs (Hips -> UpperLeg_L/R -> LowerLeg_L/R)
    #    Concentric rounded spherical overlap caps at hip & knee pivots prevent any gap
    #    or pinching even at 95 deg deep-crouch knee flexion.
    # -------------------------------------------------------------------------
    leg_objs = []
    for side_suffix, sx in (("L", 1.0), ("R", -1.0)):
        upper_pivot = p_upper_leg_l if sx > 0 else p_upper_leg_r
        lower_pivot = p_lower_leg_l if sx > 0 else p_lower_leg_r

        # UpperLeg: hip pivot (Z=0.440) -> knee pivot (Z=0.220), rounded plush knee ball centered at lower_pivot
        mb_upper_leg = DollPartBuilder(upper_pivot)
        mb_upper_leg.add_capsule(
            p0=upper_pivot,
            p1=lower_pivot,
            r0=0.092,
            r1=0.077,
            segs=16,
            rings=5,
            belly=0.06,
            mat="Mat_Doll_OverallsDenim",
        )
        # Subtle concentric knee cap sphere so deep 95 deg bend shows a plush continuous denim knee
        mb_upper_leg.add_ellipsoid(
            center=lower_pivot,
            radii=(0.077, 0.077, 0.077),
            u_segs=16,
            v_segs=10,
            mat="Mat_Doll_OverallsDenim",
        )
        upper_leg_obj = mb_upper_leg.build(scene, f"UpperLeg_{side_suffix}", parent=hips_obj, uv_scale=2.4)
        leg_objs.append(upper_leg_obj)

        # LowerLeg: knee pivot (Z=0.220) -> calf -> rolled linen cuff -> sock -> flat-soled stitched bootie at Z=0.000
        mb_lower_leg = DollPartBuilder(lower_pivot)
        # Concentric upper-shin cap tucked 2mm inside UpperLeg knee sphere (zero z-fighting, zero gap at 95 deg!)
        mb_lower_leg.add_capsule(
            p0=lower_pivot,
            p1=(sx * LEG_LATERAL_X, -0.004, 0.158),
            r0=0.075,
            r1=0.073,
            segs=16,
            rings=5,
            belly=0.03,
            mat="Mat_Doll_OverallsDenim",
        )
        # Cozy oatmeal rolled pant-hem cuff
        mb_lower_leg.add_torus(
            center=(sx * LEG_LATERAL_X, -0.004, 0.148),
            major_rx=0.075,
            major_ry=0.075,
            minor_r=0.019,
            major_segs=16,
            minor_segs=8,
            mat="Mat_Doll_ClothLinen",
        )
        # Short linen sock ankle (bottom pole stays cleanly inside bootie above Z = 0.005)
        mb_lower_leg.add_capsule(
            p0=(sx * LEG_LATERAL_X, -0.004, 0.138),
            p1=(sx * LEG_LATERAL_X, -0.010, 0.072),
            r0=0.063,
            r1=0.062,
            segs=14,
            rings=3,
            mat="Mat_Doll_ClothLinen",
            flatten_bottom_z=0.008,
        )
        # Warm cocoa-brown stitched felt bootie pointing forward (-Y), flat sole at exact Z = 0.000
        mb_lower_leg.add_ellipsoid(
            center=(sx * LEG_LATERAL_X, -0.042, 0.052),
            radii=(0.077, 0.112, 0.063),
            u_segs=16,
            v_segs=10,
            mat="Mat_Doll_StitchDark",
            flatten_bottom_z=0.0,
        )
        # Warm cream toe-cap highlight
        mb_lower_leg.add_ellipsoid(
            center=(sx * LEG_LATERAL_X, -0.098, 0.042),
            radii=(0.053, 0.043, 0.036),
            u_segs=12,
            v_segs=8,
            mat="Mat_Doll_StitchCream",
            flatten_bottom_z=0.003,
        )
        lower_leg_obj = mb_lower_leg.build(scene, f"LowerLeg_{side_suffix}", parent=upper_leg_obj, uv_scale=2.4)
        leg_objs.append(lower_leg_obj)

    # -------------------------------------------------------------------------
    # 3. Torso (Cozy oatmeal shirt + cohesive indigo denim overalls bodice/bib/straps + wood buttons + neck scarf + back spool)
    # -------------------------------------------------------------------------
    mb_torso = DollPartBuilder(p_torso)

    # Warm oatmeal linen shirt upper torso (cleanly tucked slightly inward so overalls bib never clips!)
    mb_torso.add_ellipsoid(
        center=(0.0, 0.0, 0.678),
        radii=(0.184, 0.150, 0.158),
        u_segs=18,
        v_segs=12,
        taper_z=0.18,
        mat="Mat_Doll_ClothLinen",
    )

    # Cohesive indigo denim overalls waist & lower bodice seamlessly joining Hips
    mb_torso.add_ellipsoid(
        center=(0.0, 0.0, 0.562),
        radii=(0.200, 0.168, 0.125),
        u_segs=18,
        v_segs=12,
        taper_z=0.06,
        mat="Mat_Doll_OverallsDenim",
    )

    # Clean beveled denim overalls front bib sitting proudly over the linen shirt (crisp silhouette, zero jagged intersection!)
    mb_torso.add_box_beveled(
        center=(0.0, -0.126, 0.650),
        size_xyz=(0.228, 0.072, 0.148),
        bevel=0.024,
        rot_euler=(math.radians(-7.0), 0.0, 0.0),
        mat="Mat_Doll_OverallsDenim",
    )
    # Front chest patch pocket + playful terracotta stitched patch
    mb_torso.add_box_beveled(
        center=(0.0, -0.162, 0.635),
        size_xyz=(0.116, 0.024, 0.074),
        bevel=0.008,
        rot_euler=(math.radians(-7.0), 0.0, 0.0),
        mat="Mat_Doll_OverallsDenim",
    )
    mb_torso.add_box_beveled(
        center=(-0.034, -0.173, 0.632),
        size_xyz=(0.042, 0.012, 0.040),
        bevel=0.004,
        rot_euler=(math.radians(-7.0), math.radians(10.0), 0.0),
        mat="Mat_Doll_ScarfTerracotta",
    )
    # Clean beveled back overalls panel hugging rear torso
    mb_torso.add_box_beveled(
        center=(0.0, 0.122, 0.646),
        size_xyz=(0.220, 0.068, 0.142),
        bevel=0.022,
        rot_euler=(math.radians(7.0), 0.0, 0.0),
        mat="Mat_Doll_OverallsDenim",
    )

    # Twin denim shoulder straps + warm honey-wood buttons
    for sx in (-1.0, 1.0):
        strap_pts = [
            (sx * 0.088, -0.145, 0.705),
            (sx * 0.098, -0.110, 0.768),
            (sx * 0.102, -0.015, 0.802),
            (sx * 0.094, 0.082, 0.782),
            (sx * 0.082, 0.140, 0.705),
        ]
        mb_torso.add_curved_ribbon(
            strap_pts,
            widths=[0.044, 0.042, 0.042, 0.042, 0.044],
            thicknesses=[0.018] * 5,
            mat="Mat_Doll_OverallsDenim",
        )
        mb_torso.add_cylinder(
            center=(sx * 0.084, -0.165, 0.704),
            depth=0.018,
            r_bottom=0.025,
            r_top=0.023,
            segs=14,
            bevel=0.005,
            rot_euler=(math.radians(78.0), 0.0, 0.0),
            mat="Mat_Doll_WoodSpool",
        )
        mb_torso.add_ellipsoid(
            center=(sx * 0.084, -0.175, 0.705),
            radii=(0.008, 0.004, 0.004),
            u_segs=8,
            v_segs=6,
            mat="Mat_Doll_StitchCream",
        )

    # Plush cozy knitted terracotta neck scarf collar (wraps generously, hides neck joint cleanly!)
    mb_torso.add_torus(
        center=(0.0, -0.005, 0.798),
        major_rx=0.154,
        major_ry=0.142,
        minor_r=0.058,
        major_segs=22,
        minor_segs=10,
        mat="Mat_Doll_ScarfTerracotta",
        rib_count=16,
        rib_amp=0.07,
    )
    # Soft front scarf tuck overlap on left collarbone
    mb_torso.add_ellipsoid(
        center=(0.080, -0.124, 0.778),
        radii=(0.056, 0.044, 0.048),
        u_segs=12,
        v_segs=8,
        rot_euler=(0.0, 0.0, math.radians(-24.0)),
        mat="Mat_Doll_ScarfTerracotta",
    )

    # --- Iconic Back-Mounted Wooden Thread Spool + Golden-Ivory Wound Thread ---
    spool_center = Vector((0.0, 0.212, 0.655))
    spool_rot = (math.radians(8.0), math.radians(14.0), 0.0)
    spool_xform = Matrix.Translation(spool_center) @ Euler(spool_rot, "XYZ").to_matrix().to_4x4()

    for sx in (-1.0, 1.0):
        h_pts = [
            (sx * 0.135, 0.045, 0.742),
            (sx * 0.140, 0.135, 0.712),
            (sx * 0.064, 0.176, 0.672),
            (sx * 0.135, 0.135, 0.595),
            (sx * 0.145, 0.040, 0.565),
        ]
        mb_torso.add_curved_ribbon(
            h_pts,
            widths=[0.026] * 5,
            thicknesses=[0.012] * 5,
            mat="Mat_Doll_StitchDark",
        )

    flange_top_world = spool_xform @ Vector((0.0, 0.0, 0.105))
    flange_bot_world = spool_xform @ Vector((0.0, 0.0, -0.105))
    mb_torso.add_cylinder(
        center=flange_top_world,
        depth=0.026,
        r_bottom=0.082,
        r_top=0.090,
        segs=20,
        bevel=0.006,
        rot_euler=spool_rot,
        mat="Mat_Doll_WoodSpool",
    )
    mb_torso.add_cylinder(
        center=flange_bot_world,
        depth=0.026,
        r_bottom=0.090,
        r_top=0.082,
        segs=20,
        bevel=0.006,
        rot_euler=spool_rot,
        mat="Mat_Doll_WoodSpool",
    )
    mb_torso.add_cylinder(
        center=spool_center,
        depth=0.244,
        r_bottom=0.032,
        r_top=0.032,
        segs=14,
        bevel=0.004,
        rot_euler=spool_rot,
        mat="Mat_Doll_WoodSpool",
    )
    mb_torso.add_cylinder(
        center=spool_center,
        depth=0.184,
        r_bottom=0.072,
        r_top=0.072,
        segs=20,
        bevel=0.004,
        rot_euler=spool_rot,
        mat="Mat_Doll_ThreadGold",
    )
    for z_ring in (-0.062, -0.031, 0.0, 0.031, 0.062):
        ring_world = spool_xform @ Vector((0.0, 0.0, z_ring))
        mb_torso.add_torus(
            center=ring_world,
            major_rx=0.069,
            major_ry=0.069,
            minor_r=0.011,
            major_segs=18,
            minor_segs=6,
            rot_euler=spool_rot,
            mat="Mat_Doll_ThreadGold",
        )

    torso_obj = mb_torso.build(scene, "Torso", parent=hips_obj, uv_scale=2.2)

    # -------------------------------------------------------------------------
    # 4. Head (Charming plush oatmeal head, surface-fitted button eyes + X-stitch, flush felt cheeks, smooth smile, swept yarn bangs, cozy beanie + fluffy pom-pom exact Z=1.400!)
    # -------------------------------------------------------------------------
    mb_head = DollPartBuilder(p_head)

    head_center = Vector((0.0, -0.008, 1.032))
    head_radii = (0.244, 0.218, 0.222)
    head_taper = 0.09  # Softly fuller cheeks toward the chin!

    mb_head.add_ellipsoid(
        center=head_center,
        radii=head_radii,
        u_segs=24,
        v_segs=16,
        taper_z=head_taper,
        mat="Mat_Doll_ClothLinen",
    )

    # Cute soft plush cloth ears nestled cleanly on sides of head
    for sx in (-1.0, 1.0):
        mb_head.add_ellipsoid(
            center=(sx * 0.236, 0.006, 1.008),
            radii=(0.042, 0.034, 0.048),
            u_segs=12,
            v_segs=8,
            mat="Mat_Doll_ClothLinen",
        )

    # Glossy dark button eyes with warm cream X-stitches — computed EXACTLY on the head ellipsoid surface & outward normal!
    for sx in (-1.0, 1.0):
        eye_dir = Vector((sx * 0.40, -0.915, -0.04))
        eye_pt, eye_norm = _ellipsoid_surface_point_and_normal(head_center, head_radii, eye_dir, head_taper)
        mb_head.add_surface_button_eye(eye_pt, eye_norm, radius=0.052)

    # Flush rosy felt oval cheek patches seated smoothly along exact cheek surface normals (NEVER sticking out!)
    for sx in (-1.0, 1.0):
        cheek_dir = Vector((sx * 0.62, -0.735, -0.34))
        cheek_pt, cheek_norm = _ellipsoid_surface_point_and_normal(head_center, head_radii, cheek_dir, head_taper)
        cheek_rot = _rotation_aligning_z_to_normal(cheek_norm)
        mb_head.add_ellipsoid(
            center=cheek_pt + cheek_norm * 0.002,
            radii=(0.046, 0.028, 0.009),
            u_segs=12,
            v_segs=8,
            rot_matrix=cheek_rot,
            mat="Mat_Doll_CheekBlush",
        )

    # Soft tiny plush button nose seated flush at center face
    nose_pt, nose_norm = _ellipsoid_surface_point_and_normal(head_center, head_radii, Vector((0.0, -0.96, -0.26)), head_taper)
    nose_rot = _rotation_aligning_z_to_normal(nose_norm)
    mb_head.add_ellipsoid(
        center=nose_pt + nose_norm * 0.006,
        radii=(0.021, 0.015, 0.014),
        u_segs=12,
        v_segs=8,
        rot_matrix=nose_rot,
        mat="Mat_Doll_CheekBlush",
    )

    # Smooth, warm embroidered curved smile (single clean curved thread tube, zero creepy beads!)
    smile_pts = []
    smile_radii = []
    for k in range(7):
        t = (k / 6.0) * 2.0 - 1.0  # -1..+1
        s_dir = Vector((t * 0.25, -0.89, -0.49 + (t * t) * 0.08))
        s_pt, s_norm = _ellipsoid_surface_point_and_normal(head_center, head_radii, s_dir, head_taper)
        smile_pts.append(s_pt + s_norm * 0.005)
        smile_radii.append(0.0075 - 0.0018 * (t * t))
    mb_head.add_curved_tube(smile_pts, smile_radii, segs=6, mat="Mat_Doll_StitchDark")

    # Playful asymmetric swept chestnut yarn bangs seated cleanly proud of the forehead (zero clipping!)
    swept_bangs = [
        [(-0.125, -0.194, 1.138), (-0.152, -0.188, 1.102), (-0.172, -0.174, 1.066)],
        [(-0.072, -0.208, 1.150), (-0.052, -0.220, 1.116), (-0.016, -0.226, 1.090)],
        [(-0.012, -0.214, 1.155), (0.018, -0.224, 1.120), (0.056, -0.220, 1.092)],
        [(0.056, -0.208, 1.148), (0.094, -0.208, 1.114), (0.128, -0.196, 1.084)],
        [(0.122, -0.190, 1.136), (0.156, -0.180, 1.100), (0.176, -0.164, 1.066)],
    ]
    for strand in swept_bangs:
        mb_head.add_curved_tube(strand, [0.025, 0.021, 0.014], segs=8, mat="Mat_Doll_StitchDark")

    # Subtle cream hand-stitch band along left & right temples/crown behind the ears (handmade charm without forehead clutter!)
    for sx in (-1.0, 1.0):
        for k in range(3):
            s_dir = Vector((sx * 0.96, -0.15 + k * 0.14, 0.25 + k * 0.12))
            st_pt, st_norm = _ellipsoid_surface_point_and_normal(head_center, head_radii, s_dir, head_taper)
            st_rot = _rotation_aligning_z_to_normal(st_norm)
            mb_head.add_ellipsoid(
                center=st_pt + st_norm * 0.002,
                radii=(0.006, 0.014, 0.004),
                u_segs=6,
                v_segs=4,
                rot_matrix=st_rot,
                mat="Mat_Doll_StitchCream",
            )

    # --- Cozy Slouchy Hand-Knitted Beanie (swept back ~20 deg, lush ribbed cuff + cheerful pom-pom exact Z=1.400!) ---
    beanie_tilt = (math.radians(-20.0), 0.0, 0.0)
    beanie_xform = Matrix.Translation((0.0, 0.024, 1.116)) @ Euler(beanie_tilt, "XYZ").to_matrix().to_4x4()

    # Chunky ribbed terracotta knit cuff
    mb_head.add_torus(
        center=beanie_xform @ Vector((0.0, 0.0, 0.012)),
        major_rx=0.230,
        major_ry=0.212,
        minor_r=0.052,
        major_segs=24,
        minor_segs=10,
        rot_euler=beanie_tilt,
        mat="Mat_Doll_ScarfTerracotta",
        rib_count=20,
        rib_amp=0.09,
    )
    # Soft slouchy indigo-denim beanie crown
    mb_head.add_ellipsoid(
        center=beanie_xform @ Vector((0.0, 0.022, 0.096)),
        radii=(0.232, 0.222, 0.148),
        u_segs=22,
        v_segs=14,
        rot_euler=beanie_tilt,
        taper_z=0.14,
        mat="Mat_Doll_OverallsDenim",
    )
    # Warm cream & terracotta accent stripes around crown
    mb_head.add_torus(
        center=beanie_xform @ Vector((0.0, 0.018, 0.105)),
        major_rx=0.198,
        major_ry=0.188,
        minor_r=0.022,
        major_segs=22,
        minor_segs=8,
        rot_euler=beanie_tilt,
        mat="Mat_Doll_StitchCream",
    )
    mb_head.add_torus(
        center=beanie_xform @ Vector((0.0, 0.020, 0.135)),
        major_rx=0.172,
        major_ry=0.164,
        minor_r=0.022,
        major_segs=20,
        minor_segs=8,
        rot_euler=beanie_tilt,
        mat="Mat_Doll_ScarfTerracotta",
    )

    head_obj = mb_head.build(scene, "Head", parent=torso_obj, uv_scale=2.2)

    # -------------------------------------------------------------------------
    # 4b. BeaniePomPom (Dedicated child pivot on Head for playful secondary bounce, exact top Z = 1.400!)
    # -------------------------------------------------------------------------
    mb_pom = DollPartBuilder(p_beanie_pom)
    pom_r = 0.080
    pom_center = Vector((0.0, 0.072, 1.400 - pom_r))  # Z = 1.320 -> top = 1.4000!
    # Tiny overlap stem into beanie crown so bouncing up to +/-25 deg never reveals a seam
    mb_pom.add_ellipsoid(
        center=p_beanie_pom,
        radii=(0.036, 0.036, 0.032),
        u_segs=10,
        v_segs=6,
        mat="Mat_Doll_ScarfTerracotta",
    )
    mb_pom.add_ellipsoid(
        center=pom_center,
        radii=(pom_r, pom_r, pom_r),
        u_segs=14,
        v_segs=10,
        mat="Mat_Doll_ScarfTerracotta",
    )
    for idx in range(6):
        ang = (2.0 * math.pi * idx) / 6.0
        mb_pom.add_ellipsoid(
            center=(pom_center.x + math.cos(ang) * 0.060, pom_center.y + math.sin(ang) * 0.060, pom_center.z + 0.008),
            radii=(0.028, 0.028, 0.028),
            u_segs=8,
            v_segs=6,
            mat="Mat_Doll_ScarfTerracotta",
        )
    pom_obj = mb_pom.build(scene, "BeaniePomPom", parent=head_obj, uv_scale=2.6)

    # -------------------------------------------------------------------------
    # 5. 2-Bone Articulated Arms (Torso -> UpperArm_L/R -> LowerArm_L/R)
    #    Concentric rounded spherical overlap caps at shoulder & elbow pivots for clean 95 deg flexion.
    # -------------------------------------------------------------------------
    arm_objs = []
    for side_suffix, sx in (("L", 1.0), ("R", -1.0)):
        shoulder_pivot = p_upper_arm_l if sx > 0 else p_upper_arm_r
        elbow_pivot = p_lower_arm_l if sx > 0 else p_lower_arm_r
        wrist = Vector((sx * 0.278, -0.034, 0.498))
        hand = Vector((sx * 0.285, -0.045, 0.452))

        # UpperArm: shoulder -> elbow with concentric elbow cap
        mb_upper_arm = DollPartBuilder(shoulder_pivot)
        mb_upper_arm.add_capsule(
            shoulder_pivot,
            elbow_pivot,
            r0=0.068,
            r1=0.058,
            segs=14,
            rings=5,
            mat="Mat_Doll_ClothLinen",
        )
        mb_upper_arm.add_ellipsoid(
            center=elbow_pivot,
            radii=(0.058, 0.058, 0.058),
            u_segs=14,
            v_segs=8,
            mat="Mat_Doll_ClothLinen",
        )
        upper_arm_obj = mb_upper_arm.build(scene, f"UpperArm_{side_suffix}", parent=torso_obj, uv_scale=2.6)
        arm_objs.append(upper_arm_obj)

        # LowerArm: elbow (2mm inset concentric cap) -> wrist -> knitted terracotta cuff -> mitten + thumb
        mb_lower_arm = DollPartBuilder(elbow_pivot)
        mb_lower_arm.add_capsule(
            elbow_pivot,
            wrist,
            r0=0.056,
            r1=0.052,
            segs=14,
            rings=5,
            mat="Mat_Doll_ClothLinen",
        )
        mb_lower_arm.add_torus(
            center=wrist + Vector((0.0, 0.002, 0.014)),
            major_rx=0.050,
            major_ry=0.050,
            minor_r=0.016,
            major_segs=14,
            minor_segs=6,
            rot_euler=(math.radians(10.0), math.radians(sx * -12.0), 0.0),
            mat="Mat_Doll_ScarfTerracotta",
        )
        mb_lower_arm.add_ellipsoid(
            center=hand,
            radii=(0.052, 0.055, 0.058),
            u_segs=12,
            v_segs=8,
            rot_euler=(math.radians(12.0), math.radians(sx * -10.0), 0.0),
            mat="Mat_Doll_ClothLinen",
        )
        mb_lower_arm.add_ellipsoid(
            center=(hand.x - sx * 0.028, hand.y - 0.034, hand.z + 0.012),
            radii=(0.022, 0.025, 0.022),
            u_segs=8,
            v_segs=6,
            mat="Mat_Doll_ClothLinen",
        )
        lower_arm_obj = mb_lower_arm.build(scene, f"LowerArm_{side_suffix}", parent=upper_arm_obj, uv_scale=2.6)
        arm_objs.append(lower_arm_obj)

    # -------------------------------------------------------------------------
    # 6. 2-Segment Articulated Scarf Chain (Torso -> ScarfTail_01 -> ScarfTail_02)
    #    Rounded knit overlap knuckle at the mid-scarf pivot prevents any gap during flutter.
    # -------------------------------------------------------------------------
    mb_scarf_01 = DollPartBuilder(p_scarf_01)
    tail_01_pts = [
        (0.082, 0.132, 0.775),
        (0.118, 0.178, 0.720),
        (0.144, 0.220, 0.635),
    ]
    mb_scarf_01.add_curved_ribbon(
        tail_01_pts,
        widths=[0.074, 0.084, 0.094],
        thicknesses=[0.024, 0.022, 0.020],
        mat="Mat_Doll_ScarfTerracotta",
    )
    # Soft rounded overlap fold at the mid-scarf joint
    mb_scarf_01.add_ellipsoid(
        center=p_scarf_02,
        radii=(0.044, 0.013, 0.016),
        u_segs=12,
        v_segs=8,
        rot_euler=(math.radians(24.0), 0.0, math.radians(-14.0)),
        mat="Mat_Doll_ScarfTerracotta",
    )
    scarf_01_obj = mb_scarf_01.build(scene, "ScarfTail_01", parent=torso_obj, uv_scale=2.6)

    mb_scarf_02 = DollPartBuilder(p_scarf_02)
    tail_02_pts = [
        (0.140, 0.214, 0.648),  # Slight 1.3cm upper tuck inside ScarfTail_01 overlap fold
        (0.144, 0.220, 0.635),
        (0.156, 0.252, 0.545),
        (0.162, 0.282, 0.470),
    ]
    mb_scarf_02.add_curved_ribbon(
        tail_02_pts,
        widths=[0.090, 0.093, 0.102, 0.106],
        thicknesses=[0.018, 0.020, 0.018, 0.016],
        mat="Mat_Doll_ScarfTerracotta",
    )
    # Clean cream knit stripe hugging the lower scarf ribbon cross-section
    stripe_pts = [
        (0.157, 0.258, 0.528),
        (0.160, 0.270, 0.498),
    ]
    mb_scarf_02.add_curved_ribbon(
        stripe_pts,
        widths=[0.106, 0.108],
        thicknesses=[0.023, 0.022],
        mat="Mat_Doll_StitchCream",
    )
    # Soft woven fringe tabs tucked neatly along bottom edge
    for f_off in (-0.034, -0.011, 0.011, 0.034):
        mb_scarf_02.add_ellipsoid(
            center=(0.163 + f_off, 0.285, 0.456),
            radii=(0.009, 0.008, 0.019),
            u_segs=6,
            v_segs=5,
            rot_euler=(math.radians(-18.0), 0.0, 0.0),
            mat="Mat_Doll_StitchCream",
        )
    scarf_02_obj = mb_scarf_02.build(scene, "ScarfTail_02", parent=scarf_01_obj, uv_scale=2.6)

    # -------------------------------------------------------------------------
    # 7. ThreadSpoolAnchor (Empty child on Torso right at wound thread exit)
    # -------------------------------------------------------------------------
    spool_anchor_obj = add_empty(scene, "ThreadSpoolAnchor", p_spool_anchor, parent=torso_obj, display_size=0.10)

    all_objects = [
        root,
        hips_obj,
        torso_obj,
        head_obj,
        pom_obj,
        scarf_01_obj,
        scarf_02_obj,
        spool_anchor_obj,
    ] + leg_objs + arm_objs
    return scene, all_objects


def export_hierarchy_clean_yup_fbx(all_objects, active_root, filepath):
    """
    Convert the intact multi-level Blender Z-up hierarchy directly to right-handed Y-up
    (proper +90 deg X basis change: (xb, yb, zb) -> (xb, zb, -yb), det = +1)
    and export with use_space_transform=False, bake_space_transform=False, axis_forward='Z', axis_up='Y'.

    Result inside raw FBX & Unity:
    - EVERY SINGLE node (root, Hips, Torso, Head, Arms, Legs, ScarfTail, ThreadSpoolAnchor) has:
        Lcl Rotation == (0, 0, 0), PreRotation == (0, 0, 0), Lcl Scaling == (1, 1, 1)
    - Unity imports with +Z forward, +Y up, exact local joint pivots, ZERO exploded/rotated children!
    """
    z_to_y_rot = Matrix.Rotation(math.radians(-90.0), 4, "X")  # (x, y, z) -> (x, z, -y)

    # Save original Z-up state so scene stays intact if inspected later
    for obj in all_objects:
        loc = obj.location.copy()
        obj.location = Vector((loc.x, loc.z, -loc.y))
        obj.rotation_euler = (0.0, 0.0, 0.0)
        obj.scale = (1.0, 1.0, 1.0)
        if obj.type == "MESH" and obj.data is not None:
            obj.data.transform(z_to_y_rot)
            obj.data.update()

    bpy.context.view_layer.update()

    os.makedirs(os.path.dirname(os.path.abspath(filepath)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in all_objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = active_root

    res = bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        use_space_transform=False,
        bake_space_transform=False,
        bake_anim=False,
        mesh_smooth_type="FACE",
    )
    if res != {"FINISHED"}:
        raise RuntimeError(f"FBX export failed for '{filepath}': {res}")


def render_doll_beauty_closeup(scene, all_objects, output_png_path):
    """
    Render a crisp 2x2 COLORED studio beauty sheet (Front, 3/4 Face Closeup, 3/4 Hero Full, Back 3/4 Spool)
    using Blender Workbench MATERIAL colors + soft cavity on warm neutral backdrop.
    """
    os.makedirs(os.path.dirname(os.path.abspath(output_png_path)), exist_ok=True)
    quad = 512

    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = quad
    scene.render.resolution_y = quad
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
    shading.color_type = "MATERIAL"
    shading.show_cavity = True
    shading.cavity_type = "BOTH"
    shading.cavity_ridge_factor = 0.75
    shading.cavity_valley_factor = 1.05
    shading.show_shadows = True
    shading.shadow_intensity = 0.32
    shading.show_object_outline = False
    shading.show_specular_highlight = True
    if hasattr(shading, "background_type"):
        shading.background_type = "VIEWPORT"
    shading.background_color = (0.21, 0.19, 0.17)
    if scene.world is None:
        scene.world = bpy.data.worlds.new("__BeautyWorld")
    scene.world.color = (0.21, 0.19, 0.17)
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"

    ground_bm = bmesh.new()
    bmesh.ops.create_cone(
        ground_bm,
        cap_ends=True,
        segments=36,
        radius1=0.65,
        radius2=0.65,
        depth=0.02,
        matrix=Matrix.Translation((0.0, 0.0, -0.0105)),
    )
    ground_mesh = bpy.data.meshes.new("__BeautyPedestal")
    ground_bm.to_mesh(ground_mesh)
    ground_bm.free()
    ped_mat = bpy.data.materials.new("__PedestalWood")
    ped_mat.diffuse_color = (0.44, 0.29, 0.17, 1.0)
    ground_mesh.materials.append(ped_mat)
    ground_obj = bpy.data.objects.new("__BeautyPedestal", ground_mesh)
    scene.collection.objects.link(ground_obj)

    cam_data = bpy.data.cameras.new("__BeautyCam")
    cam_data.lens = 60.0
    cam_obj = bpy.data.objects.new("__BeautyCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    views = [
        ("FRONT FULL", Vector((0.0, -2.55, 0.78)), Vector((0.0, 0.0, 0.70))),
        ("3/4 FACE CLOSEUP", Vector((-1.05, -1.55, 1.06)), Vector((0.0, -0.02, 0.96))),
        ("3/4 HERO FULL", Vector((-1.75, -1.95, 0.88)), Vector((0.0, 0.0, 0.68))),
        ("BACK 3/4 SPOOL", Vector((1.55, 1.95, 0.90)), Vector((0.0, 0.08, 0.68))),
    ]

    panels = []
    with tempfile.TemporaryDirectory() as tmpdir:
        for idx, (label, eye, target) in enumerate(views):
            qa_helper._aim_camera_at(cam_obj, eye, target)
            tmp_png = os.path.join(tmpdir, f"panel_{idx}.png")
            scene.render.filepath = tmp_png
            bpy.ops.render.render(write_still=True)
            arr = qa_helper._load_png_as_rgba(tmp_png)
            qa_helper._draw_text_on_rgba(arr, label, 12, 12, scale=2)
            panels.append(arr)

    sheet = np.zeros((quad * 2, quad * 2, 4), dtype=np.float32)
    sheet[quad : quad * 2, 0:quad] = panels[0]
    sheet[quad : quad * 2, quad : quad * 2] = panels[1]
    sheet[0:quad, 0:quad] = panels[2]
    sheet[0:quad, quad : quad * 2] = panels[3]
    qa_helper._save_rgba_as_png(sheet, output_png_path)

    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data)
    bpy.data.objects.remove(ground_obj, do_unlink=True)
    bpy.data.meshes.remove(ground_mesh)
    bpy.data.materials.remove(ped_mat)


def main():
    scene, all_objects = build_player_doll()

    # 1. Render dedicated colored beauty close-up sheet in native Z-up scene
    closeup_path = os.path.join(QA_REPORTS_DIR, "blender_CHAR_PlayerDoll_Closeup.png")
    render_doll_beauty_closeup(scene, all_objects, closeup_path)

    # 2. Export intact multi-level articulated hierarchy cleanly in Unity-ready Y-up axes
    export_hierarchy_clean_yup_fbx(all_objects, all_objects[0], OUTPUT_FBX_PATH)

    # 3. Inspect raw FBX binary transforms to verify ZERO rotation & unit scale on ALL 16 nodes
    fbx_raw = qa_helper.inspect_raw_fbx(OUTPUT_FBX_PATH)
    print("\n=== RAW FBX MODEL TRANSFORMS (CHAR_PlayerDoll.fbx) ===")
    print(f"  Leg constants: H0={STANDING_HIP_HEIGHT:.3f}, L1={UPPER_LEG_LENGTH:.3f}, L2={LOWER_LEG_LENGTH:.3f}")
    bad_nodes = []
    for m in fbx_raw.get("models", []):
        rot = m["fbx_lcl_rotation_deg"]
        pre_rot = m["fbx_pre_rotation_deg"]
        scl = m["fbx_lcl_scaling"]
        rot_ok = all(abs(a) < 1e-3 for a in rot) and all(abs(a) < 1e-3 for a in pre_rot)
        scl_ok = all(abs(s - 1.0) < 1e-4 for s in scl)
        if not (rot_ok and scl_ok):
            bad_nodes.append(m["name"])
        print(
            f"  {m['name']:20s} | type={m['model_type']:6s} | "
            f"rot={rot} | preRot={pre_rot} | "
            f"scale={scl} | unityLocalPos={m['unity_predicted_local_pos']}"
        )
    if bad_nodes:
        raise RuntimeError(f"Non-zero rotation or non-unit scale on FBX nodes: {bad_nodes}")
    print(f"  Verified {len(fbx_raw.get('models', []))}/16 FBX nodes have exact (0,0,0) rotation and (1,1,1) scale!")

    # 4. Run full Blender Self-QA on the exported FBX (re-imports into fresh scene & verifies intact height=1.40, Z_min=0.00!)
    qa_report = qa_helper.run_qa_on_fbx(OUTPUT_FBX_PATH, QA_REPORTS_DIR)
    print("\n=== BLENDER QA SUMMARY ===")
    print(json.dumps(qa_report.get("summary", {}), indent=2))
    print(f"Beauty closeup saved to: {closeup_path}")


if __name__ == "__main__":
    main()
