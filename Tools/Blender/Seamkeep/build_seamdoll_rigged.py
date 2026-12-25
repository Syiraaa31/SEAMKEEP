"""
SEAMKEEP Sprint 1.9 — Unity Humanoid T-Pose Hero Cloth Doll Generator (Blender 5.3.1)

Generates and exports the rigged, textbook Unity Humanoid T-Pose cloth doll (NO procedural
Python locomotion clips — animations come from CC0 Humanoid retargeting + Unity Foot IK):
    Assets/_Project/Seamkeep/Art/Characters/SK_SeamDoll.fbx

Also outputs:
    QA_Reports/blender_SK_SeamDoll_TPose.png   (4-panel studio T-Pose turnaround + rig check)
    QA_Reports/blender_SK_SeamDoll_Audit.json  (mesh, grounding, T-Pose symmetry & bone audit)

Specs:
- World scale: 10x real-world scale (1 BU = 1 UU).
- Standing height: 1.400 UU (flat bootie soles flush at Z = 0.000, beanie pom-pom top at Z = 1.400).
- Facing: Blender -Y (= Unity +Z), Up: Blender +Z (= Unity +Y), Char Left: Blender +X (= Unity -X).
- Textbook Unity Humanoid Armature Hierarchy (28 Bones):
    Root
      └── Hips
            ├── Spine -> Chest
            │     ├── Neck -> Head
            │     │     ├── PomPom
            │     │     ├── Eye_L
            │     │     └── Eye_R
            │     ├── Scarf_01 -> Scarf_02
            │     ├── SpoolSocket
            │     ├── LeftShoulder -> LeftUpperArm -> LeftLowerArm -> LeftHand
            │     └── RightShoulder -> RightUpperArm -> RightLowerArm -> RightHand
            ├── LeftUpperLeg -> LeftLowerLeg -> LeftFoot -> LeftToes
            └── RightUpperLeg -> RightLowerLeg -> RightFoot -> RightToes

Usage:
    blender.exe --background --factory-startup --python Tools/Blender/Seamkeep/build_seamdoll_rigged.py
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
BLENDER_TOOLS_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
if BLENDER_TOOLS_DIR not in sys.path:
    sys.path.insert(0, BLENDER_TOOLS_DIR)

import blender_qa_helper as qa_helper

OUTPUT_FBX_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Seamkeep", "Art", "Characters")
OUTPUT_FBX_PATH = os.path.join(OUTPUT_FBX_DIR, "SK_SeamDoll.fbx")
QA_REPORTS_DIR = os.path.join(PROJECT_ROOT, "QA_Reports")
TPOSE_SHEET_PATH = os.path.join(QA_REPORTS_DIR, "blender_SK_SeamDoll_TPose.png")
AUDIT_JSON_PATH = os.path.join(QA_REPORTS_DIR, "blender_SK_SeamDoll_Audit.json")

# ==============================================================================
# Proportion & Textbook Humanoid T-Pose Constants (Exact 1.400 UU Height)
# ==============================================================================
HIP_Z = 0.480
HIP_X = 0.106
KNEE_Z = 0.255
KNEE_Y = -0.004   # Subtle forward knee hinge bias for clean Unity Humanoid IK
ANKLE_Z = 0.055
ANKLE_Y = 0.004
TOES_Z = 0.020
TOES_Y = -0.072
TOES_TIP_Y = -0.118

SPINE_Z = 0.590
CHEST_Z = 0.715
NECK_Z = 0.855
HEAD_Z = 0.925
HEAD_CENTER = Vector((0.0, -0.006, 1.078))
HEAD_RADII = (0.205, 0.194, 0.196)
HEAD_TAPER_Z = 0.09
POMPOM_BASE = Vector((0.0, 0.048, 1.312))
POMPOM_TOP_Z = 1.400

# Textbook Horizontal T-Pose Arm Chain (Left = +X, Right mirrored to -X)
# Horizontal at Z = 0.805 with palms facing down (-Z) and thumbs pointing forward (-Y = Unity +Z)
ARM_Z = 0.805
SHOULDER_HEAD_L = Vector((0.058, 0.000, ARM_Z))
UPPERARM_HEAD_L = Vector((0.166, 0.000, ARM_Z))
LOWERARM_HEAD_L = Vector((0.344, 0.004, ARM_Z))   # Tiny backward elbow bias (+Y) for crisp IK hinge
HAND_HEAD_L = Vector((0.500, 0.000, ARM_Z))
HAND_TIP_L = Vector((0.588, 0.000, ARM_Z))

# Scarf trailing tail (draped neatly over back-left shoulder, clear of center back spool!)
SCARF_01_HEAD = Vector((0.105, 0.112, 0.848))
SCARF_02_HEAD = Vector((0.142, 0.172, 0.728))
SCARF_02_TAIL = Vector((0.165, 0.218, 0.595))

# Back wooden thread spool socket (mounted cleanly on upper center back)
SPOOL_HEAD = Vector((0.0, 0.146, 0.722))
SPOOL_TAIL = Vector((0.0, 0.264, 0.722))

# Cozy, high-contrast handcrafted matte studio palette
MATERIAL_DEFS = {
    "Mat_SeamDoll_Linen":       ((0.91, 0.84, 0.72, 1.0), 0.88, 0.00),
    "Mat_SeamDoll_Denim":       ((0.17, 0.30, 0.50, 1.0), 0.85, 0.00),
    "Mat_SeamDoll_Terracotta":  ((0.80, 0.31, 0.20, 1.0), 0.88, 0.00),
    "Mat_SeamDoll_Cream":       ((0.96, 0.92, 0.82, 1.0), 0.84, 0.00),
    "Mat_SeamDoll_Blush":       ((0.89, 0.49, 0.43, 1.0), 0.92, 0.00),
    "Mat_SeamDoll_ButtonEye":   ((0.05, 0.04, 0.04, 1.0), 0.14, 0.04),
    "Mat_SeamDoll_Booties":     ((0.28, 0.16, 0.11, 1.0), 0.80, 0.00),
    "Mat_SeamDoll_Wood":        ((0.58, 0.36, 0.18, 1.0), 0.46, 0.00),
    "Mat_SeamDoll_Thread":      ((0.96, 0.85, 0.50, 1.0), 0.62, 0.00),
}


# ==============================================================================
# Scene & Math Utilities
# ==============================================================================
def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = "METERS"
    scene.render.fps = 30
    scene.render.fps_base = 1.0
    return scene


def get_material(name):
    existing = bpy.data.materials.get(name)
    if existing is not None:
        return existing
    base_col, roughness, metallic = MATERIAL_DEFS.get(name, ((0.8, 0.8, 0.8, 1.0), 0.75, 0.0))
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


def clamp(v, lo, hi):
    return max(lo, min(hi, v))


def smoothstep(edge0, edge1, x):
    if abs(edge1 - edge0) < 1e-7:
        return 1.0 if x >= edge1 else 0.0
    t = clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _rotation_aligning_z_to_normal(normal_vec, up_hint=Vector((0.0, 0.0, 1.0))):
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


def _head_surface_point_and_normal(dir_vec):
    d = Vector(dir_vec).normalized()
    rx, ry, rz = HEAD_RADII
    inv_len = math.sqrt((d.x / rx) ** 2 + (d.y / ry) ** 2 + (d.z / rz) ** 2)
    ux = (d.x / rx) / inv_len
    uy = (d.y / ry) / inv_len
    uz = (d.z / rz) / inv_len
    t_scale = 1.0 - HEAD_TAPER_Z * uz
    pt = HEAD_CENTER + Vector((ux * rx * t_scale, uy * ry * t_scale, uz * rz))
    norm = Vector((ux / (rx * t_scale), uy / (ry * t_scale), uz / rz)).normalized()
    return pt, norm


# ==============================================================================
# Skinned Mesh Builder (Deterministic Smooth Vertex Weights per Part)
# ==============================================================================
class SkinnedDollBuilder:
    def __init__(self):
        self.bm = bmesh.new()
        self.materials = []
        self._mat_to_idx = {}
        self._vert_weights = []

    def mat_index(self, mat_name):
        idx = self._mat_to_idx.get(mat_name)
        if idx is None:
            idx = len(self.materials)
            self.materials.append(mat_name)
            self._mat_to_idx[mat_name] = idx
        return idx

    def _normalize_weights(self, wdict):
        cleaned = [(k, float(v)) for k, v in wdict.items() if v > 1e-4]
        if not cleaned:
            return {"Hips": 1.0}
        cleaned.sort(key=lambda kv: kv[1], reverse=True)
        cleaned = cleaned[:4]
        total = sum(v for _, v in cleaned)
        return {k: v / total for k, v in cleaned}

    def _merge(self, sub_bm, mat_name, weight_fn, smooth=True):
        bmesh.ops.recalc_face_normals(sub_bm, faces=sub_bm.faces[:])
        sub_bm.normal_update()
        m_idx = self.mat_index(mat_name)
        vmap = {}
        for v in sub_bm.verts:
            nv = self.bm.verts.new(v.co)
            vmap[v] = nv
            self._vert_weights.append(self._normalize_weights(weight_fn(v.co)))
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
        mat,
        weight_fn,
        u_segs=20,
        v_segs=14,
        rot_euler=None,
        rot_matrix=None,
        taper_z=0.0,
        flatten_bottom_z=None,
        clamp_top_z=None,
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
        if clamp_top_z is not None:
            for v in sub.verts:
                if v.co.z > clamp_top_z:
                    v.co.z = clamp_top_z

        self._merge(sub, mat, weight_fn, smooth=True)

    def add_loft_tube(
        self,
        rings_spec,
        mat,
        weight_fn,
        segs=16,
        cap_start=True,
        cap_end=True,
        flatten_bottom_z=None,
    ):
        sub = bmesh.new()
        n_rings = len(rings_spec)
        centers = [Vector(r[0]) for r in rings_spec]

        ring_verts = []
        prev_x = None
        for idx, (c_raw, rx, ry, t_hint) in enumerate(rings_spec):
            c = Vector(c_raw)
            if t_hint is not None:
                z_dir = Vector(t_hint).normalized()
            elif idx == 0:
                z_dir = (centers[1] - centers[0]).normalized()
            elif idx == n_rings - 1:
                z_dir = (centers[-1] - centers[-2]).normalized()
            else:
                z_dir = (centers[idx + 1] - centers[idx - 1]).normalized()

            if prev_x is None:
                ref = Vector((1.0, 0.0, 0.0)) if abs(z_dir.x) < 0.85 else Vector((0.0, 0.0, 1.0))
                y_dir = z_dir.cross(ref).normalized()
                x_dir = y_dir.cross(z_dir).normalized()
            else:
                x_proj = prev_x - z_dir * prev_x.dot(z_dir)
                if x_proj.length < 1e-5:
                    ref = Vector((1.0, 0.0, 0.0)) if abs(z_dir.x) < 0.85 else Vector((0.0, 0.0, 1.0))
                    x_proj = ref - z_dir * ref.dot(z_dir)
                x_dir = x_proj.normalized()
                y_dir = z_dir.cross(x_dir).normalized()
            prev_x = x_dir

            ring = []
            for s in range(segs):
                a = (2.0 * math.pi * s) / segs
                pt = c + x_dir * (math.cos(a) * rx) + y_dir * (math.sin(a) * ry)
                ring.append(sub.verts.new(pt))
            ring_verts.append(ring)

        for r_i in range(n_rings - 1):
            ra, rb = ring_verts[r_i], ring_verts[r_i + 1]
            for s in range(segs):
                ns = (s + 1) % segs
                sub.faces.new((ra[s], ra[ns], rb[ns], rb[s]))

        if cap_start:
            c0 = centers[0]
            t0 = (centers[1] - centers[0]).normalized()
            pole0 = sub.verts.new(c0 - t0 * min(rings_spec[0][1], rings_spec[0][2]) * 0.45)
            for s in range(segs):
                ns = (s + 1) % segs
                sub.faces.new((pole0, ring_verts[0][ns], ring_verts[0][s]))

        if cap_end:
            c1 = centers[-1]
            t1 = (centers[-1] - centers[-2]).normalized()
            pole1 = sub.verts.new(c1 + t1 * min(rings_spec[-1][1], rings_spec[-1][2]) * 0.45)
            for s in range(segs):
                ns = (s + 1) % segs
                sub.faces.new((pole1, ring_verts[-1][s], ring_verts[-1][ns]))

        if flatten_bottom_z is not None:
            for v in sub.verts:
                if v.co.z < flatten_bottom_z:
                    v.co.z = flatten_bottom_z

        self._merge(sub, mat, weight_fn, smooth=True)

    def add_beveled_box(self, center, size, mat, weight_fn, bevel=0.012, rot_euler=None, rot_matrix=None):
        sub = bmesh.new()
        bmesh.ops.create_cube(sub, size=1.0)
        sx, sy, sz = size
        for v in sub.verts:
            v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
        if bevel > 1e-5:
            safe_b = min(bevel, min(sx, sy, sz) * 0.34)
            bmesh.ops.bevel(sub, geom=sub.edges[:], offset=safe_b, segments=2, affect="EDGES", clamp_overlap=True)
        xform = Matrix.Translation(Vector(center))
        if rot_matrix is not None:
            xform = xform @ rot_matrix
        elif rot_euler is not None:
            xform = xform @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
        self._merge(sub, mat, weight_fn, smooth=True)

    def add_cylinder(
        self,
        center,
        depth,
        r_bottom,
        r_top,
        mat,
        weight_fn,
        segs=18,
        bevel=0.005,
        rot_euler=None,
        rot_matrix=None,
    ):
        sub = bmesh.new()
        bmesh.ops.create_cone(
            sub, cap_ends=True, cap_tris=False, segments=segs, radius1=r_bottom, radius2=r_top, depth=depth
        )
        if bevel > 1e-5:
            rim_edges = [e for e in sub.edges if any(len(f.verts) > 4 for f in e.link_faces)]
            if rim_edges:
                safe_b = min(bevel, depth * 0.30, min(r_bottom, r_top) * 0.34)
                bmesh.ops.bevel(sub, geom=rim_edges, offset=safe_b, segments=2, affect="EDGES", clamp_overlap=True)
        xform = Matrix.Translation(Vector(center))
        if rot_matrix is not None:
            xform = xform @ rot_matrix
        elif rot_euler is not None:
            xform = xform @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
        self._merge(sub, mat, weight_fn, smooth=True)

    def add_torus(
        self,
        center,
        major_r,
        minor_r,
        mat,
        weight_fn,
        major_segs=26,
        minor_segs=12,
        scale_xyz=(1.0, 1.0, 1.0),
        rot_euler=None,
    ):
        sub = bmesh.new()
        rings = []
        for i in range(major_segs):
            th = (2.0 * math.pi * i) / major_segs
            ct, st = math.cos(th), math.sin(th)
            ring = []
            for j in range(minor_segs):
                ph = (2.0 * math.pi * j) / minor_segs
                r = major_r + minor_r * math.cos(ph)
                x = r * ct * scale_xyz[0]
                y = r * st * scale_xyz[1]
                z = (minor_r * math.sin(ph)) * scale_xyz[2]
                ring.append(sub.verts.new(Vector((x, y, z))))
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
        self._merge(sub, mat, weight_fn, smooth=True)

    def add_capsule(self, p0, p1, r0, r1, mat, weight_fn, segs=14, rings=4, belly=0.04, flatten_bottom_z=None):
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
        for s in range(4):
            t = s / 3.0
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

        self._merge(sub, mat, weight_fn, smooth=True)

    def add_beanie_dome(
        self,
        center,
        radii,
        mat,
        weight_fn,
        u_segs=36,
        v_segs=18,
        rot_matrix=None,
        taper_z=0.14,
        bottom_tuck_angle_deg=-6.0,
    ):
        """Build a clean upper knit beanie dome whose lower rim tucks snugly inside the rolled cuff
        (never protruding underneath the cuff onto the forehead or back of the head)."""
        sub = bmesh.new()
        rx, ry, rz = radii
        min_lat = math.radians(bottom_tuck_angle_deg)
        max_lat = math.pi * 0.5

        ring_verts = []
        # Latitude rings from tucked bottom rim up to just below crown pole
        for j in range(v_segs):
            t = j / float(v_segs)
            lat = min_lat + (max_lat - min_lat) * t
            cos_l = math.cos(lat)
            sin_l = math.sin(lat)
            # Gently curve the very bottom tucked lip inward so it buries cleanly inside the cuff torus
            rim_tuck = 0.935 if j == 0 else (0.978 if j == 1 else 1.0)
            t_scale = (1.0 - taper_z * max(0.0, sin_l)) * rim_tuck
            ring = []
            for i in range(u_segs):
                lon = (2.0 * math.pi * i) / float(u_segs)
                x = math.cos(lon) * cos_l * rx * t_scale
                y = math.sin(lon) * cos_l * ry * t_scale
                z = sin_l * rz
                ring.append(sub.verts.new(Vector((x, y, z))))
            ring_verts.append(ring)

        top_pole = sub.verts.new(Vector((0.0, 0.0, rz)))
        # Close bottom underside well inside the head/cuff so the dome is manifold with outward normals
        bottom_cap_center = sub.verts.new(Vector((0.0, 0.0, math.sin(min_lat) * rz + 0.015)))

        for j in range(v_segs - 1):
            ra, rb = ring_verts[j], ring_verts[j + 1]
            for i in range(u_segs):
                ni = (i + 1) % u_segs
                sub.faces.new((ra[i], ra[ni], rb[ni], rb[i]))

        top_ring = ring_verts[-1]
        for i in range(u_segs):
            ni = (i + 1) % u_segs
            sub.faces.new((top_ring[i], top_ring[ni], top_pole))

        bot_ring = ring_verts[0]
        for i in range(u_segs):
            ni = (i + 1) % u_segs
            sub.faces.new((bot_ring[ni], bot_ring[i], bottom_cap_center))

        xform = Matrix.Translation(Vector(center))
        if rot_matrix is not None:
            xform = xform @ rot_matrix
        bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
        self._merge(sub, mat, weight_fn, smooth=True)

    def add_box_uvs(self, scale=2.0):
        uv_layer = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for loop in f.loops:
                co = loop.vert.co
                if az >= ax and az >= ay:
                    u, v = co.x, co.y
                elif ax >= ay and ax >= az:
                    u, v = co.y, co.z
                else:
                    u, v = co.x, co.z
                loop[uv_layer].uv = (u * scale, v * scale)

    def build_object(self, mesh_name, obj_name, scene):
        self.add_box_uvs(scale=2.0)
        mesh = bpy.data.meshes.new(mesh_name)
        self.bm.verts.ensure_lookup_table()
        self.bm.to_mesh(mesh)
        self.bm.free()

        for mat_name in self.materials:
            mesh.materials.append(get_material(mat_name))

        obj = bpy.data.objects.new(obj_name, mesh)
        scene.collection.objects.link(obj)
        obj.location = (0.0, 0.0, 0.0)
        obj.rotation_euler = (0.0, 0.0, 0.0)
        obj.scale = (1.0, 1.0, 1.0)

        vg_cache = {}
        for v_idx, wdict in enumerate(self._vert_weights):
            for bname, w in wdict.items():
                vg = vg_cache.get(bname)
                if vg is None:
                    vg = obj.vertex_groups.new(name=bname)
                    vg_cache[bname] = vg
                vg.add([v_idx], w, "REPLACE")

        return obj


# ==============================================================================
# Smooth Humanoid Vertex Weighting Functions
# ==============================================================================
def w_rigid(bone_name):
    return lambda _co: {bone_name: 1.0}


def w_torso_height(co):
    z = co.z
    w_hips = 1.0 - smoothstep(0.50, 0.64, z)
    w_spine = smoothstep(0.49, 0.61, z) * (1.0 - smoothstep(0.66, 0.78, z))
    w_chest = smoothstep(0.64, 0.75, z) * (1.0 - smoothstep(0.83, 0.91, z))
    w_neck = smoothstep(0.82, 0.88, z) * (1.0 - smoothstep(0.91, 0.97, z))
    w_head = smoothstep(0.90, 0.97, z)
    return {"Hips": w_hips, "Spine": w_spine, "Chest": w_chest, "Neck": w_neck, "Head": w_head}


def w_neck_scarf(co):
    z = co.z
    w_chest = 1.0 - smoothstep(0.83, 0.90, z)
    w_neck = smoothstep(0.83, 0.90, z)
    return {"Chest": w_chest, "Neck": w_neck}


def _w_scarf_tail_for(bone_name):
    def _fn(co):
        t = clamp((0.860 - co.z) / (0.860 - 0.580), 0.0, 1.0)
        w_chest = 1.0 - smoothstep(0.0, 0.22, t)
        return {"Chest": w_chest, bone_name: 1.0 - w_chest}
    return _fn


w_scarf_tail = _w_scarf_tail_for("ScarfTail_L")
w_scarf_tail_r = _w_scarf_tail_for("ScarfTail_R")


def w_pompom(co):
    t = smoothstep(1.300, 1.335, co.z)
    return {"Head": 1.0 - t, "Beanie_Pom": t}


def make_arm_weight_fn(side_sign):
    prefix = "Left" if side_sign > 0 else "Right"
    sh = Vector((side_sign * SHOULDER_HEAD_L.x, SHOULDER_HEAD_L.y, SHOULDER_HEAD_L.z))
    ua = Vector((side_sign * UPPERARM_HEAD_L.x, UPPERARM_HEAD_L.y, UPPERARM_HEAD_L.z))
    la = Vector((side_sign * LOWERARM_HEAD_L.x, LOWERARM_HEAD_L.y, LOWERARM_HEAD_L.z))
    ha = Vector((side_sign * HAND_HEAD_L.x, HAND_HEAD_L.y, HAND_HEAD_L.z))
    ht = Vector((side_sign * HAND_TIP_L.x, HAND_TIP_L.y, HAND_TIP_L.z))

    seg_pts = [sh, ua, la, ha, ht]
    seg_lens = [(seg_pts[i + 1] - seg_pts[i]).length for i in range(4)]
    cum = [0.0]
    for sl in seg_lens:
        cum.append(cum[-1] + sl)

    def _fn(co):
        best_d2 = 1e9
        best_s = 0.0
        for i in range(4):
            a = seg_pts[i]
            ab = seg_pts[i + 1] - a
            ab2 = max(ab.length_squared, 1e-8)
            u = clamp((co - a).dot(ab) / ab2, 0.0, 1.0)
            proj = a + ab * u
            d2 = (co - proj).length_squared
            if d2 < best_d2:
                best_d2 = d2
                best_s = cum[i] + u * seg_lens[i]

        s_ua = cum[1]  # Shoulder -> UpperArm joint
        s_la = cum[2]  # Elbow joint
        s_ha = cum[3]  # Wrist joint

        # Generous soft cloth transition around deltoid so arms drop ~75 deg from T-Pose smoothly
        w_chest = 1.0 - smoothstep(0.0, s_ua * 0.78, best_s)
        w_sh = smoothstep(0.0, s_ua * 0.78, best_s) * (1.0 - smoothstep(s_ua - 0.028, s_ua + 0.042, best_s))
        w_ua = smoothstep(s_ua - 0.028, s_ua + 0.042, best_s) * (1.0 - smoothstep(s_la - 0.036, s_la + 0.036, best_s))
        w_la = smoothstep(s_la - 0.036, s_la + 0.036, best_s) * (1.0 - smoothstep(s_ha - 0.024, s_ha + 0.022, best_s))
        w_ha = smoothstep(s_ha - 0.024, s_ha + 0.022, best_s)
        return {
            "Chest": w_chest,
            f"{prefix}Shoulder": w_sh,
            f"{prefix}UpperArm": w_ua,
            f"{prefix}LowerArm": w_la,
            f"{prefix}Hand": w_ha,
        }

    return _fn


def make_leg_weight_fn(side_sign, is_bootie=False):
    prefix = "Left" if side_sign > 0 else "Right"
    b_up = f"{prefix}UpperLeg"
    b_lo = f"{prefix}LowerLeg"
    b_ft = f"{prefix}Foot"
    b_toe = f"{prefix}Toes"

    def _fn(co):
        z = co.z
        if is_bootie:
            # Heel & midfoot stay rigid on Foot; front toe box bends softly with Toes for crisp Humanoid roll!
            if z <= 0.068:
                w_toe = smoothstep(-0.048, -0.088, co.y)
                return {b_ft: 1.0 - w_toe, b_toe: w_toe}
            w_lo = smoothstep(0.068, 0.125, z)
            return {b_ft: 1.0 - w_lo, b_lo: w_lo}

        w_hips = smoothstep(HIP_Z - 0.018, HIP_Z + 0.048, z)
        w_up = (1.0 - w_hips) * smoothstep(KNEE_Z - 0.045, KNEE_Z + 0.045, z)
        w_lo = (1.0 - w_hips) * (1.0 - smoothstep(KNEE_Z - 0.045, KNEE_Z + 0.045, z))
        w_ft = 1.0 - smoothstep(0.075, 0.115, z)
        w_lo *= 1.0 - w_ft
        return {"Hips": w_hips, b_up: w_up, b_lo: w_lo, b_ft: w_ft}

    return _fn


# ==============================================================================
# Build Doll Mesh Geometry in Textbook Humanoid T-Pose
# ==============================================================================
def build_seamdoll_mesh(scene):
    b = SkinnedDollBuilder()

    # 1. TORSO & DENIM OVERALLS
    torso_rings = [
        ((0.0, 0.004, 0.455), 0.158, 0.125, (0, 0, 1)),
        ((0.0, 0.002, 0.515), 0.172, 0.136, (0, 0, 1)),
        ((0.0, -0.002, 0.585), 0.168, 0.136, (0, 0, 1)),
        ((0.0, -0.003, 0.655), 0.158, 0.130, (0, 0, 1)),
        ((0.0, -0.001, 0.725), 0.152, 0.122, (0, 0, 1)),
        ((0.0, 0.000, 0.790), 0.146, 0.112, (0, 0, 1)),
        ((0.0, 0.000, 0.842), 0.105, 0.088, (0, 0, 1)),
        ((0.0, 0.000, 0.895), 0.070, 0.068, (0, 0, 1)),
        ((0.0, 0.000, 0.945), 0.066, 0.065, (0, 0, 1)),
    ]
    b.add_loft_tube(torso_rings, "Mat_SeamDoll_Linen", w_torso_height, segs=22)

    denim_pelvis_rings = [
        ((0.0, 0.005, 0.432), 0.148, 0.118, (0, 0, 1)),
        ((0.0, 0.004, 0.480), 0.175, 0.139, (0, 0, 1)),
        ((0.0, 0.000, 0.545), 0.181, 0.144, (0, 0, 1)),
        ((0.0, -0.002, 0.610), 0.176, 0.142, (0, 0, 1)),
        ((0.0, -0.002, 0.654), 0.170, 0.137, (0, 0, 1)),
    ]
    b.add_loft_tube(denim_pelvis_rings, "Mat_SeamDoll_Denim", w_torso_height, segs=22)

    b.add_torus(
        center=(0.0, -0.002, 0.646),
        major_r=0.168,
        minor_r=0.007,
        mat="Mat_SeamDoll_Cream",
        weight_fn=w_torso_height,
        major_segs=26,
        minor_segs=8,
        scale_xyz=(1.03, 0.83, 0.85),
    )

    b.add_beveled_box(
        center=(0.0, -0.120, 0.706),
        size=(0.174, 0.056, 0.172),
        mat="Mat_SeamDoll_Denim",
        weight_fn=w_torso_height,
        bevel=0.016,
        rot_euler=(-0.05, 0.0, 0.0),
    )
    b.add_beveled_box(
        center=(0.0, -0.147, 0.706),
        size=(0.102, 0.018, 0.076),
        mat="Mat_SeamDoll_Denim",
        weight_fn=w_torso_height,
        bevel=0.006,
        rot_euler=(-0.05, 0.0, 0.0),
    )
    b.add_beveled_box(
        center=(0.0, -0.156, 0.735),
        size=(0.088, 0.006, 0.009),
        mat="Mat_SeamDoll_Cream",
        weight_fn=w_torso_height,
        bevel=0.002,
    )
    b.add_beveled_box(
        center=(0.0, 0.118, 0.705),
        size=(0.168, 0.040, 0.132),
        mat="Mat_SeamDoll_Denim",
        weight_fn=w_torso_height,
        bevel=0.014,
        rot_euler=(0.05, 0.0, 0.0),
    )

    for side in (-1.0, 1.0):
        sx = side * 0.072
        strap_rings = [
            ((sx, -0.128, 0.768), 0.024, 0.010, (0.0, 0.12, 1.0)),
            ((sx * 1.05, -0.090, 0.818), 0.024, 0.010, (0.0, 0.65, 0.75)),
            ((sx * 1.08, -0.010, 0.842), 0.024, 0.010, (0.0, 1.0, 0.0)),
            ((sx * 1.05, 0.082, 0.818), 0.024, 0.010, (0.0, 0.65, -0.75)),
            ((sx, 0.122, 0.752), 0.024, 0.010, (0.0, 0.12, -1.0)),
        ]
        b.add_loft_tube(strap_rings, "Mat_SeamDoll_Denim", w_torso_height, segs=10)
        b.add_cylinder(
            center=(sx, -0.149, 0.768),
            depth=0.014,
            r_bottom=0.018,
            r_top=0.017,
            mat="Mat_SeamDoll_Wood",
            weight_fn=w_torso_height,
            segs=14,
            bevel=0.003,
            rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )

    # 2. COZY TERRACOTTA NECK SCARF + DRAPED TRAILING TAIL
    b.add_torus(
        center=(0.0, 0.000, 0.862),
        major_r=0.114,
        minor_r=0.036,
        mat="Mat_SeamDoll_Terracotta",
        weight_fn=w_neck_scarf,
        major_segs=38,
        minor_segs=18,
        scale_xyz=(1.04, 1.02, 0.92),
    )
    b.add_torus(
        center=(0.0, -0.004, 0.892),
        major_r=0.104,
        minor_r=0.026,
        mat="Mat_SeamDoll_Terracotta",
        weight_fn=w_neck_scarf,
        major_segs=36,
        minor_segs=16,
        scale_xyz=(1.02, 1.02, 0.85),
    )
    tail_rings = []
    n_tail = 10
    for i in range(n_tail):
        t = i / (n_tail - 1)
        p = ((1 - t) ** 2) * SCARF_01_HEAD + (2 * (1 - t) * t) * SCARF_02_HEAD + (t ** 2) * SCARF_02_TAIL
        w_half = 0.036 + 0.014 * t
        thick = 0.020 - 0.003 * t
        tail_rings.append((p, w_half, thick, None))
    b.add_loft_tube(tail_rings, "Mat_SeamDoll_Terracotta", w_scarf_tail, segs=12)

    # Mirrored right-hand scarf tail (skin-weighted to ScarfTail_R)
    tail_rings_r = []
    for (p, w_half, thick, hint) in tail_rings:
        tail_rings_r.append((Vector((-p.x, p.y, p.z)), w_half, thick, hint))
    b.add_loft_tube(tail_rings_r, "Mat_SeamDoll_Terracotta", w_scarf_tail_r, segs=12)

    stripe_p = SCARF_02_HEAD.lerp(SCARF_02_TAIL, 0.74)
    b.add_beveled_box(
        center=stripe_p,
        size=(0.088, 0.042, 0.022),
        mat="Mat_SeamDoll_Cream",
        weight_fn=w_scarf_tail,
        bevel=0.006,
        rot_euler=(0.35, -0.22, -0.18),
    )

    # 3. BACK WOODEN THREAD SPOOL (mounted cleanly to SpoolSocket on upper center back)
    spool_center = Vector((0.0, 0.194, 0.722))
    spool_rot = (
        Euler((0.0, math.radians(12.0), 0.0), "XYZ").to_matrix().to_4x4()
        @ Euler((0.0, math.pi * 0.5, 0.0), "XYZ").to_matrix().to_4x4()
    )
    b.add_cylinder(
        center=spool_center,
        depth=0.145,
        r_bottom=0.052,
        r_top=0.052,
        mat="Mat_SeamDoll_Thread",
        weight_fn=w_rigid("SpoolSocket"),
        segs=20,
        bevel=0.006,
        rot_matrix=spool_rot,
    )
    spool_axis = (spool_rot @ Vector((0.0, 0.0, 1.0))).normalized()
    for end_s in (-1.0, 1.0):
        flange_pos = spool_center + spool_axis * (end_s * 0.078)
        b.add_cylinder(
            center=flange_pos,
            depth=0.022,
            r_bottom=0.076,
            r_top=0.074,
            mat="Mat_SeamDoll_Wood",
            weight_fn=w_rigid("SpoolSocket"),
            segs=22,
            bevel=0.005,
            rot_matrix=spool_rot,
        )
    b.add_cylinder(
        center=spool_center,
        depth=0.190,
        r_bottom=0.020,
        r_top=0.020,
        mat="Mat_SeamDoll_Wood",
        weight_fn=w_rigid("SpoolSocket"),
        segs=12,
        bevel=0.003,
        rot_matrix=spool_rot,
    )

    # 4. HEAD, BUTTON EYES (DEDICATED Eye_L / Eye_R BONES), CHEEKS, BEANIE & POM-POM
    w_head = w_rigid("Head")
    b.add_ellipsoid(
        center=HEAD_CENTER,
        radii=HEAD_RADII,
        mat="Mat_SeamDoll_Linen",
        weight_fn=w_head,
        u_segs=38,
        v_segs=26,
        taper_z=HEAD_TAPER_Z,
    )

    for side in (-1.0, 1.0):
        ear_pt, ear_n = _head_surface_point_and_normal((side * 0.98, 0.08, -0.04))
        b.add_ellipsoid(
            center=ear_pt - ear_n * 0.008,
            radii=(0.028, 0.036, 0.040),
            mat="Mat_SeamDoll_Linen",
            weight_fn=w_head,
            u_segs=16,
            v_segs=12,
        )

    for side in (-1.0, 1.0):
        eye_bone = "Eye_L" if side > 0 else "Eye_R"
        w_eye = w_rigid(eye_bone)
        eye_dir = Vector((side * 0.36, -0.92, 0.06)).normalized()
        eye_pt, eye_n = _head_surface_point_and_normal(eye_dir)
        eye_mat = _rotation_aligning_z_to_normal(eye_n)

        b.add_cylinder(
            center=eye_pt + eye_n * 0.005,
            depth=0.018,
            r_bottom=0.034,
            r_top=0.032,
            mat="Mat_SeamDoll_ButtonEye",
            weight_fn=w_eye,
            segs=28,
            bevel=0.005,
            rot_matrix=eye_mat,
        )
        for diag in (-1.0, 1.0):
            x_rot = eye_mat @ Euler((0.0, 0.0, diag * math.pi * 0.25), "XYZ").to_matrix().to_4x4()
            b.add_beveled_box(
                center=eye_pt + eye_n * 0.015,
                size=(0.034, 0.0075, 0.006),
                mat="Mat_SeamDoll_Cream",
                weight_fn=w_eye,
                bevel=0.0022,
                rot_matrix=x_rot,
            )

        cheek_dir = Vector((side * 0.56, -0.80, -0.22)).normalized()
        cheek_pt, cheek_n = _head_surface_point_and_normal(cheek_dir)
        cheek_mat = _rotation_aligning_z_to_normal(cheek_n)
        b.add_ellipsoid(
            center=cheek_pt + cheek_n * 0.002,
            radii=(0.034, 0.026, 0.0095),
            mat="Mat_SeamDoll_Blush",
            weight_fn=w_head,
            u_segs=22,
            v_segs=12,
            rot_matrix=cheek_mat,
        )

    for k in range(-2, 3):
        u = k / 2.0
        smile_dir = Vector((u * 0.24, -0.94, -0.27 + 0.055 * (u * u))).normalized()
        sp, sn = _head_surface_point_and_normal(smile_dir)
        smat = _rotation_aligning_z_to_normal(sn)
        b.add_ellipsoid(
            center=sp + sn * 0.0028,
            radii=(0.0155, 0.0072, 0.0068),
            mat="Mat_SeamDoll_Booties",
            weight_fn=w_head,
            u_segs=16,
            v_segs=10,
            rot_matrix=smat,
        )

    for bx, bz_off, tilt in [(-0.075, 0.0, 0.24), (-0.022, 0.008, 0.11), (0.035, 0.005, -0.14), (0.082, -0.004, -0.26)]:
        bang_dir = Vector((bx * 2.6, -0.92, 0.34 + bz_off)).normalized()
        bp, _ = _head_surface_point_and_normal(bang_dir)
        b.add_capsule(
            bp + Vector((0.0, 0.016, 0.026)),
            bp + Vector((tilt * 0.028, -0.012, -0.044)),
            0.021,
            0.0105,
            "Mat_SeamDoll_Booties",
            w_head,
            segs=16,
            rings=5,
        )

    # Surgical Beanie & Cuff Fix: upper knit dome tucks completely inside the rolled terracotta cuff
    # so ZERO blue triangles ever emerge or jaggedly intersect the cream head below the cuff!
    beanie_rot = Euler((math.radians(-14.0), 0.0, 0.0), "XYZ").to_matrix().to_4x4()
    cuff_center = HEAD_CENTER + Vector((0.0, 0.016, 0.068))
    b.add_beanie_dome(
        center=cuff_center + Vector((0.0, 0.004, 0.008)),
        radii=(0.204, 0.200, 0.194),
        mat="Mat_SeamDoll_Denim",
        weight_fn=w_head,
        u_segs=38,
        v_segs=20,
        rot_matrix=beanie_rot,
        taper_z=0.14,
        bottom_tuck_angle_deg=-5.0,
    )
    b.add_torus(
        center=cuff_center,
        major_r=0.192,
        minor_r=0.038,
        mat="Mat_SeamDoll_Terracotta",
        weight_fn=w_head,
        major_segs=42,
        minor_segs=20,
        scale_xyz=(1.028, 1.018, 0.96),
        rot_euler=(math.radians(-14.0), 0.0, 0.0),
    )

    # Fluffy warm cream pom-pom reaching exact Z = 1.400 UU!
    pom_center = Vector((0.0, 0.052, 1.351))
    b.add_ellipsoid(
        center=pom_center,
        radii=(0.055, 0.055, 0.049),
        mat="Mat_SeamDoll_Cream",
        weight_fn=w_pompom,
        u_segs=22,
        v_segs=16,
        clamp_top_z=POMPOM_TOP_Z,
    )
    for ang_deg in range(0, 360, 60):
        ang = math.radians(ang_deg)
        off = Vector((math.cos(ang) * 0.028, math.sin(ang) * 0.028, 0.004 * math.sin(ang * 2)))
        b.add_ellipsoid(
            center=pom_center + off,
            radii=(0.026, 0.026, 0.024),
            mat="Mat_SeamDoll_Cream",
            weight_fn=w_pompom,
            u_segs=14,
            v_segs=10,
            clamp_top_z=POMPOM_TOP_Z,
        )

    # 5. TEXTBOOK HORIZONTAL T-POSE ARMS & CLOTH MITTEN HANDS (Along +-X at Z = 0.805)
    for side in (-1.0, 1.0):
        w_arm = make_arm_weight_fn(side)
        p_sh = Vector((side * SHOULDER_HEAD_L.x, SHOULDER_HEAD_L.y, SHOULDER_HEAD_L.z))
        p_ua = Vector((side * UPPERARM_HEAD_L.x, UPPERARM_HEAD_L.y, UPPERARM_HEAD_L.z))
        p_la = Vector((side * LOWERARM_HEAD_L.x, LOWERARM_HEAD_L.y, LOWERARM_HEAD_L.z))
        p_ha = Vector((side * HAND_HEAD_L.x, HAND_HEAD_L.y, HAND_HEAD_L.z))
        p_ht = Vector((side * HAND_TIP_L.x, HAND_TIP_L.y, HAND_TIP_L.z))

        # Plush rounded shoulder cap blending sleeve smoothly into upper chest
        b.add_ellipsoid(
            center=p_sh.lerp(p_ua, 0.82),
            radii=(0.062, 0.058, 0.058),
            mat="Mat_SeamDoll_Linen",
            weight_fn=w_arm,
            u_segs=16,
            v_segs=12,
        )

        # Horizontal sleeve rings with dense shoulder & elbow loops for clean T-Pose -> relaxed bending
        arm_rings = [
            (p_sh.lerp(p_ua, 0.45), 0.054, 0.052, (side, 0.0, 0.0)),
            (p_ua, 0.054, 0.052, (side, 0.0, 0.0)),
            (p_ua.lerp(p_la, 0.28), 0.050, 0.048, None),
            (p_ua.lerp(p_la, 0.62), 0.047, 0.045, None),
            (p_ua.lerp(p_la, 0.86), 0.045, 0.044, None),
            (p_la, 0.044, 0.043, None),
            (p_la.lerp(p_ha, 0.14), 0.043, 0.042, None),
            (p_la.lerp(p_ha, 0.48), 0.041, 0.040, None),
            (p_la.lerp(p_ha, 0.84), 0.036, 0.035, None),
            (p_ha, 0.034, 0.032, (side, 0.0, 0.0)),
        ]
        b.add_loft_tube(arm_rings, "Mat_SeamDoll_Linen", w_arm, segs=14)

        # Terracotta knit cuff ring at wrist
        wrist_rot = _rotation_aligning_z_to_normal((p_ha - p_la).normalized())
        b.add_cylinder(
            center=p_la.lerp(p_ha, 0.90),
            depth=0.024,
            r_bottom=0.043,
            r_top=0.041,
            mat="Mat_SeamDoll_Terracotta",
            weight_fn=w_arm,
            segs=14,
            bevel=0.005,
            rot_matrix=wrist_rot,
        )

        # Cute plush mitten hand in textbook T-Pose (palm down -Z, thumb pointing forward -Y)
        hand_mid = p_ha.lerp(p_ht, 0.52)
        b.add_ellipsoid(
            center=hand_mid,
            radii=(0.052, 0.041, 0.032),
            mat="Mat_SeamDoll_Linen",
            weight_fn=w_arm,
            u_segs=14,
            v_segs=10,
        )
        # Thumb extending forward (-Y = Unity +Z) & slightly outward along +-X
        thumb_base = hand_mid + Vector((-side * 0.014, -0.026, -0.004))
        thumb_tip = thumb_base + Vector((side * 0.024, -0.028, -0.006))
        b.add_capsule(thumb_base, thumb_tip, 0.016, 0.013, "Mat_SeamDoll_Linen", w_arm, segs=10, rings=3)

    # 6. STRAIGHT VERTICAL LEGS & STITCHED BOOTIES (FLAT SOLES STRICTLY AT Z = 0.000)
    for side in (-1.0, 1.0):
        lx = side * HIP_X
        w_pant = make_leg_weight_fn(side, is_bootie=False)
        w_boot = make_leg_weight_fn(side, is_bootie=True)

        p_hip = Vector((lx, 0.000, HIP_Z))
        p_knee = Vector((lx, KNEE_Y, KNEE_Z))
        p_ank = Vector((lx, ANKLE_Y, ANKLE_Z))

        leg_rings = [
            (Vector((lx * 0.96, 0.002, HIP_Z + 0.028)), 0.076, 0.078, (0, 0, -1)),
            (p_hip, 0.075, 0.076, (0, 0, -1)),
            (p_hip.lerp(p_knee, 0.35), 0.070, 0.071, None),
            (p_hip.lerp(p_knee, 0.72), 0.065, 0.066, None),
            (p_hip.lerp(p_knee, 0.88), 0.063, 0.064, None),
            (p_knee, 0.062, 0.063, None),
            (p_knee.lerp(p_ank, 0.14), 0.061, 0.062, None),
            (p_knee.lerp(p_ank, 0.42), 0.059, 0.060, None),
            (p_knee.lerp(p_ank, 0.68), 0.058, 0.058, None),
            (Vector((lx, ANKLE_Y, 0.112)), 0.057, 0.057, (0, 0, -1)),
        ]
        b.add_loft_tube(leg_rings, "Mat_SeamDoll_Denim", w_pant, segs=16)

        b.add_torus(
            center=(lx, ANKLE_Y, 0.118),
            major_r=0.056,
            minor_r=0.012,
            mat="Mat_SeamDoll_Cream",
            weight_fn=w_pant,
            major_segs=18,
            minor_segs=8,
        )

        b.add_cylinder(
            center=(lx, ANKLE_Y, 0.080),
            depth=0.068,
            r_bottom=0.052,
            r_top=0.050,
            mat="Mat_SeamDoll_Booties",
            weight_fn=w_boot,
            segs=16,
            bevel=0.008,
        )
        b.add_ellipsoid(
            center=(lx, -0.028, 0.044),
            radii=(0.060, 0.088, 0.052),
            mat="Mat_SeamDoll_Booties",
            weight_fn=w_boot,
            u_segs=18,
            v_segs=12,
            flatten_bottom_z=0.000,
        )
        b.add_ellipsoid(
            center=(lx, -0.028, 0.010),
            radii=(0.063, 0.091, 0.014),
            mat="Mat_SeamDoll_Cream",
            weight_fn=w_boot,
            u_segs=18,
            v_segs=8,
            flatten_bottom_z=0.000,
        )

    mesh_obj = b.build_object("SK_SeamDoll_Mesh", "SK_SeamDoll_Mesh", scene)
    return mesh_obj


# ==============================================================================
# Build Textbook Unity Humanoid Armature (28 Bones, Clean T-Pose & Soul Bones)
# ==============================================================================
def build_seamdoll_armature(scene):
    arm_data = bpy.data.armatures.new("SK_SeamDoll_Armature")
    arm_obj = bpy.data.objects.new("SK_SeamDoll_Rig", arm_data)
    scene.collection.objects.link(arm_obj)
    arm_obj.location = (0.0, 0.0, 0.0)
    arm_obj.rotation_euler = (0.0, 0.0, 0.0)
    arm_obj.scale = (1.0, 1.0, 1.0)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent_name=None, use_connect=False, align_z_vec=Vector((0.0, -1.0, 0.0))):
        bone = eb.new(name)
        bone.head = Vector(head)
        bone.tail = Vector(tail)
        if parent_name is not None:
            bone.parent = eb[parent_name]
            bone.use_connect = use_connect
        bone.align_roll(align_z_vec)
        return bone

    # Core Unity Humanoid spine chain
    add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.16), None, False, Vector((0.0, -1.0, 0.0)))
    add_bone("Hips", (0.0, 0.0, HIP_Z), (0.0, 0.0, SPINE_Z), "Root", False, Vector((0.0, -1.0, 0.0)))
    add_bone("Spine", (0.0, 0.0, SPINE_Z), (0.0, 0.0, CHEST_Z), "Hips", True, Vector((0.0, -1.0, 0.0)))
    add_bone("Chest", (0.0, 0.0, CHEST_Z), (0.0, 0.0, NECK_Z), "Spine", True, Vector((0.0, -1.0, 0.0)))
    add_bone("Neck", (0.0, 0.0, NECK_Z), (0.0, 0.0, HEAD_Z), "Chest", True, Vector((0.0, -1.0, 0.0)))
    add_bone("Head", (0.0, 0.0, HEAD_Z), (0.0, 0.0, 1.29), "Neck", True, Vector((0.0, -1.0, 0.0)))

    # Preserved Doll Soul & Prop bones cleanly parented to Head / Chest
    add_bone("PomPom", POMPOM_BASE, (0.0, 0.056, POMPOM_TOP_Z), "Head", False, Vector((0.0, -1.0, 0.0)))
    for side in (1.0, -1.0):
        eye_name = "Eye_L" if side > 0 else "Eye_R"
        eye_dir = Vector((side * 0.36, -0.92, 0.06)).normalized()
        eye_pt, eye_n = _head_surface_point_and_normal(eye_dir)
        eye_center = eye_pt + eye_n * 0.005
        add_bone(eye_name, eye_center, eye_center + Vector((0.0, 0.0, 0.045)), "Head", False, eye_n)

    # Phase 4R-2.5 secondary-motion bones (non-humanoid, parented under Neck/Head; 28 core bones untouched)
    add_bone("ScarfTail_L", SCARF_01_HEAD, SCARF_02_TAIL, "Neck", False, Vector((0.0, 1.0, 0.0)))
    add_bone("ScarfTail_R", Vector((-SCARF_01_HEAD.x, SCARF_01_HEAD.y, SCARF_01_HEAD.z)),
             Vector((-SCARF_02_TAIL.x, SCARF_02_TAIL.y, SCARF_02_TAIL.z)), "Neck", False, Vector((0.0, 1.0, 0.0)))
    add_bone("Beanie_Pom", POMPOM_BASE, (0.0, 0.056, POMPOM_TOP_Z), "Head", False, Vector((0.0, -1.0, 0.0)))
    add_bone("Scarf_01", SCARF_01_HEAD, SCARF_02_HEAD, "Chest", False, Vector((0.0, 1.0, 0.0)))
    add_bone("Scarf_02", SCARF_02_HEAD, SCARF_02_TAIL, "Scarf_01", True, Vector((0.0, 1.0, 0.0)))
    add_bone("SpoolSocket", SPOOL_HEAD, SPOOL_TAIL, "Chest", False, Vector((0.0, 0.0, 1.0)))

    # Textbook Horizontal T-Pose Arms (LeftShoulder..LeftHand, RightShoulder..RightHand)
    for side in (1.0, -1.0):
        prefix = "Left" if side > 0 else "Right"
        p_sh = Vector((side * SHOULDER_HEAD_L.x, SHOULDER_HEAD_L.y, SHOULDER_HEAD_L.z))
        p_ua = Vector((side * UPPERARM_HEAD_L.x, UPPERARM_HEAD_L.y, UPPERARM_HEAD_L.z))
        p_la = Vector((side * LOWERARM_HEAD_L.x, LOWERARM_HEAD_L.y, LOWERARM_HEAD_L.z))
        p_ha = Vector((side * HAND_HEAD_L.x, HAND_HEAD_L.y, HAND_HEAD_L.z))
        p_ht = Vector((side * HAND_TIP_L.x, HAND_TIP_L.y, HAND_TIP_L.z))

        add_bone(f"{prefix}Shoulder", p_sh, p_ua, "Chest", False, Vector((0.0, 0.0, 1.0)))
        add_bone(f"{prefix}UpperArm", p_ua, p_la, f"{prefix}Shoulder", True, Vector((0.0, 0.0, 1.0)))
        add_bone(f"{prefix}LowerArm", p_la, p_ha, f"{prefix}UpperArm", True, Vector((0.0, 0.0, 1.0)))
        add_bone(f"{prefix}Hand", p_ha, p_ht, f"{prefix}LowerArm", True, Vector((0.0, 0.0, 1.0)))

    # Textbook Straight Vertical Legs + Forward Toes (LeftUpperLeg..LeftToes, RightUpperLeg..RightToes)
    for side in (1.0, -1.0):
        prefix = "Left" if side > 0 else "Right"
        lx = side * HIP_X
        p_hip = Vector((lx, 0.0, HIP_Z))
        p_knee = Vector((lx, KNEE_Y, KNEE_Z))
        p_ank = Vector((lx, ANKLE_Y, ANKLE_Z))
        p_toe = Vector((lx, TOES_Y, TOES_Z))
        p_toe_tip = Vector((lx, TOES_TIP_Y, 0.016))

        add_bone(f"{prefix}UpperLeg", p_hip, p_knee, "Hips", False, Vector((0.0, -1.0, 0.0)))
        add_bone(f"{prefix}LowerLeg", p_knee, p_ank, f"{prefix}UpperLeg", True, Vector((0.0, -1.0, 0.0)))
        add_bone(f"{prefix}Foot", p_ank, p_toe, f"{prefix}LowerLeg", True, Vector((0.0, 0.0, 1.0)))
        add_bone(f"{prefix}Toes", p_toe, p_toe_tip, f"{prefix}Foot", True, Vector((0.0, 0.0, 1.0)))

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def bind_mesh_to_armature(mesh_obj, arm_obj):
    mesh_obj.parent = arm_obj
    mesh_obj.matrix_parent_inverse = Matrix.Identity(4)
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True


def evaluate_mesh_bounds(mesh_obj):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = mesh_obj.evaluated_get(depsgraph)
    eval_mesh = eval_obj.to_mesh()
    try:
        mat = eval_obj.matrix_world
        xs, ys, zs = [], [], []
        for v in eval_mesh.vertices:
            p = mat @ v.co
            xs.append(p.x)
            ys.append(p.y)
            zs.append(p.z)
        return {
            "min": [round(min(xs), 4), round(min(ys), 4), round(min(zs), 4)],
            "max": [round(max(xs), 4), round(max(ys), 4), round(max(zs), 4)],
            "size": [round(max(xs) - min(xs), 4), round(max(ys) - min(ys), 4), round(max(zs) - min(zs), 4)],
        }
    finally:
        eval_obj.to_mesh_clear()


# ==============================================================================
# Studio 4-Panel T-Pose Turnaround Sheet
# ==============================================================================
def render_tpose_sheet(scene, arm_obj, mesh_obj, out_path, panel_size=512):
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    prev_cam = scene.camera
    prev_engine = scene.render.engine
    temp_objs = []
    temp_meshes = []

    try:
        scene.render.engine = "BLENDER_WORKBENCH"
        scene.display.shading.light = "STUDIO"
        scene.display.shading.studio_light = "studio.sl"
        scene.display.shading.color_type = "MATERIAL"
        scene.display.shading.show_shadows = True
        scene.display.shading.shadow_intensity = 0.42
        scene.render.resolution_x = panel_size
        scene.render.resolution_y = panel_size
        scene.render.resolution_percentage = 100
        scene.render.image_settings.file_format = "PNG"

        if scene.world is None:
            scene.world = bpy.data.worlds.new("StudioWorld")
        scene.world.color = (0.87, 0.85, 0.80)

        floor_bm = bmesh.new()
        bmesh.ops.create_grid(floor_bm, x_segments=1, y_segments=1, size=4.0)
        floor_mesh = bpy.data.meshes.new("_QA_Floor")
        floor_bm.to_mesh(floor_mesh)
        floor_bm.free()
        temp_meshes.append(floor_mesh)
        fmat = bpy.data.materials.new("_QA_FloorMat")
        fmat.diffuse_color = (0.92, 0.89, 0.83, 1.0)
        floor_mesh.materials.append(fmat)
        floor_obj = bpy.data.objects.new("_QA_FloorObj", floor_mesh)
        scene.collection.objects.link(floor_obj)
        temp_objs.append(floor_obj)

        cam_data = bpy.data.cameras.new("_QA_TPoseCam")
        cam_data.lens = 50.0
        cam_obj = bpy.data.objects.new("_QA_TPoseCamObj", cam_data)
        scene.collection.objects.link(cam_obj)
        scene.camera = cam_obj
        temp_objs.append(cam_obj)

        arm_obj.hide_render = True

        panels_spec = [
            ("T-POSE FRONT (1.40U, Z=0.00)",  Vector((0.00, -2.65, 0.78)), Vector((0.0, 0.0, 0.70))),
            ("T-POSE SIDE (+Z FACE / ARMS)",  Vector((-2.55, -0.10, 0.76)), Vector((0.0, 0.0, 0.70))),
            ("T-POSE BACK (SCARF & SPOOL)",   Vector((0.00,  2.65, 0.78)), Vector((0.0, 0.0, 0.70))),
            ("T-POSE 3/4 HERO SILHOUETTE",    Vector((-1.75, -2.05, 0.92)), Vector((0.0, 0.0, 0.74))),
        ]

        rendered_tiles = []
        with tempfile.TemporaryDirectory(prefix="seamkeep_tpose_") as tmpdir:
            for idx, (label, eye, target) in enumerate(panels_spec):
                qa_helper._aim_camera_at(cam_obj, eye, target)
                tile_path = os.path.join(tmpdir, f"tile_{idx}.png")
                scene.render.filepath = tile_path
                bpy.ops.render.render(write_still=True)
                tile = qa_helper._load_png_as_rgba(tile_path)
                qa_helper._draw_text_on_rgba(tile, label, 12, 12, scale=2)
                rendered_tiles.append(tile)

        cols, rows, border = 2, 2, 4
        total_w = cols * panel_size + (cols - 1) * border
        total_h = rows * panel_size + (rows - 1) * border
        canvas = np.zeros((total_h, total_w, 4), dtype=np.float32)
        canvas[:, :, :3] = 0.08
        canvas[:, :, 3] = 1.0

        for idx, tile in enumerate(rendered_tiles):
            r = idx // cols
            c = idx % cols
            x0 = c * (panel_size + border)
            y0 = (rows - 1 - r) * (panel_size + border)
            canvas[y0:y0 + panel_size, x0:x0 + panel_size] = tile

        qa_helper._save_rgba_as_png(canvas, out_path)
    finally:
        scene.camera = prev_cam
        scene.render.engine = prev_engine
        arm_obj.hide_render = False
        for o in temp_objs:
            bpy.data.objects.remove(o, do_unlink=True)
        for m in temp_meshes:
            bpy.data.meshes.remove(m, do_unlink=True)


# ==============================================================================
# Export Clean Unity Humanoid T-Pose FBX (Zero Python Actions!)
# ==============================================================================
def export_seamdoll_fbx(arm_obj, mesh_obj, fbx_path):
    os.makedirs(os.path.dirname(os.path.abspath(fbx_path)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=False,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        use_space_transform=True,
        bake_space_transform=False,
        axis_forward="-Z",
        axis_up="Y",
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        armature_nodetype="NULL",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
    )


def main():
    scene = reset_scene()
    mesh_obj = build_seamdoll_mesh(scene)
    arm_obj = build_seamdoll_armature(scene)
    bind_mesh_to_armature(mesh_obj, arm_obj)

    bounds = evaluate_mesh_bounds(mesh_obj)
    tri_count = sum(max(0, len(p.vertices) - 2) for p in mesh_obj.data.polygons)
    max_vg = max((len(v.groups) for v in mesh_obj.data.vertices), default=0)
    zero_vg = sum(1 for v in mesh_obj.data.vertices if len(v.groups) == 0)

    # Verify textbook T-Pose symmetry & horizontal arms
    b_ua_l = arm_obj.data.bones["LeftUpperArm"]
    b_la_l = arm_obj.data.bones["LeftLowerArm"]
    arm_horiz_err = abs(b_ua_l.head_local.z - b_la_l.tail_local.z)

    render_tpose_sheet(scene, arm_obj, mesh_obj, TPOSE_SHEET_PATH, panel_size=512)
    export_seamdoll_fbx(arm_obj, mesh_obj, OUTPUT_FBX_PATH)

    required_humanoid = [
        "Hips", "Spine", "Chest", "Neck", "Head",
        "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
        "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes",
        "RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes",
    ]
    required_soul = ["Eye_L", "Eye_R", "PomPom", "Scarf_01", "Scarf_02", "SpoolSocket",
                     "ScarfTail_L", "ScarfTail_R", "Beanie_Pom"]
    present_bones = set(bn.name for bn in arm_obj.data.bones)
    missing_bones = [bn for bn in (required_humanoid + required_soul) if bn not in present_bones]

    min_z = bounds["min"][2]
    height_uu = bounds["size"][2]
    grounding_ok = (-0.005 <= min_z <= 0.005) and (1.390 <= height_uu <= 1.410)

    report = {
        "asset": "SK_SeamDoll.fbx",
        "rig_mode": "Unity_Humanoid_TPose",
        "blender_version": list(bpy.app.version),
        "bone_count": len(arm_obj.data.bones),
        "bone_names": [bn.name for bn in arm_obj.data.bones],
        "missing_required_bones": missing_bones,
        "tpose_arm_horizontal_error_uu": round(arm_horiz_err, 5),
        "vertex_count": len(mesh_obj.data.vertices),
        "triangle_count": tri_count,
        "material_slots": [m.name for m in mesh_obj.data.materials],
        "max_bone_influences_per_vertex": max_vg,
        "unweighted_vertices": zero_vg,
        "rest_bounds": bounds,
        "tpose_height_uu": height_uu,
        "tpose_min_z": min_z,
        "grounding_ok": grounding_ok,
        "embedded_actions_count": 0,
        "fbx_bytes": os.path.getsize(OUTPUT_FBX_PATH),
        "tpose_sheet": os.path.abspath(TPOSE_SHEET_PATH),
    }

    os.makedirs(QA_REPORTS_DIR, exist_ok=True)
    with open(AUDIT_JSON_PATH, "w", encoding="utf-8") as fp:
        json.dump(report, fp, indent=2)

    print(f"[SK_SeamDoll Humanoid T-Pose] Exported: {OUTPUT_FBX_PATH} ({report['fbx_bytes']} B)")
    print(f"[SK_SeamDoll Humanoid T-Pose] Bones: {report['bone_count']} | Missing: {missing_bones} | ArmHorizErr: {arm_horiz_err:.5f}")
    print(f"[SK_SeamDoll Humanoid T-Pose] Height: {height_uu:.4f} UU | minZ: {min_z:.4f} | Unweighted: {zero_vg}")
    print(f"[SK_SeamDoll Humanoid T-Pose] Contact Sheet: {TPOSE_SHEET_PATH}")

    if missing_bones or zero_vg > 0 or not grounding_ok or arm_horiz_err > 0.005:
        sys.exit(1)


if __name__ == "__main__":
    main()
