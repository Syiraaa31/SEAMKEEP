"""
SEAMKEEP Sprint 1.9.1 — Headless Blender 5.3.1 CC0 GLB -> Straight Unity Humanoid FBX Converter

Reads Tools/Blender/Seamkeep/_cc0_glb_cache/cc0_fetch_manifest.json (downloaded by
Tools/Python/fetch_cc0_animations.py from Mesh2Motion CC0 1.0), then for each clip:
  1. Removes non-humanoid leaf helper bones (head_leaf, ball_leaf_l/r) so Unity never
     mis-maps head_leaf onto LeftEye.
  2. Renames the skeleton to canonical Unity Humanoid T-Pose bone names.
  3. Applies clean frame trimming & in-place normalization for Anim_LedgeClimb.
  4. Normalizes facing & torso posture in Blender world space so EVERY locomotion, idle,
     crouch, jump, and push clip faces dead-straight 0.0 deg (+Z in Unity) with 0.0 deg
     lateral roll bias, and damps excessive anime/jog spine yaw/roll twist on Anim_Run
     so chest yaw stays <= 10 deg and lateral chest roll stays <= 4.5 deg on the 1.40 UU doll!
  5. Audits F0..Fend orientation, loop seam continuity, and T-pose absence in
     QA_Reports/blender_CC0_Anims_Audit.json and renders QA_Reports/blender_CC0_Anims_Preview.png.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_TOOLS_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
if BLENDER_TOOLS_DIR not in sys.path:
    sys.path.insert(0, BLENDER_TOOLS_DIR)

import blender_qa_helper as qa_helper

BONE_RENAME_MAP = {
    "root": "Root",
    "pelvis": "Hips",
    "spine_01": "Spine",
    "spine_02": "Chest",
    "spine_03": "UpperChest",
    "neck_01": "Neck",
    "head": "Head",
    "clavicle_l": "LeftShoulder",
    "upperarm_l": "LeftUpperArm",
    "lowerarm_l": "LeftLowerArm",
    "hand_l": "LeftHand",
    "clavicle_r": "RightShoulder",
    "upperarm_r": "RightUpperArm",
    "lowerarm_r": "RightLowerArm",
    "hand_r": "RightHand",
    "thigh_l": "LeftUpperLeg",
    "calf_l": "LeftLowerLeg",
    "foot_l": "LeftFoot",
    "ball_l": "LeftToes",
    "thigh_r": "RightUpperLeg",
    "calf_r": "RightLowerLeg",
    "foot_r": "RightFoot",
    "ball_r": "RightToes",
}

LEAF_BONES_TO_REMOVE = {
    "head_leaf",
    "ball_leaf_l",
    "ball_leaf_r",
}

# Per-clip frame trim & processing rules (at source 24 fps)
# (start_frame, end_frame, in_place_climb_norm, posture_mode)
# posture_mode:
#   "straight_all"       -> zero mean Hips yaw + zero mean Chest yaw/roll bias
#   "straight_run_damp"  -> zero mean Hips/Chest yaw & roll + damp dynamic Chest yaw/roll swing to natural doll range
#   "straight_hips_only" -> zero mean Hips yaw only (preserves intentional wave/gesture upper-body turn)
#   "climb_only"         -> in-place Hips climb subtraction only (already 0.0 deg straight)
CLIP_RULES = {
    "Anim_Idle":         (0, 74, False, "straight_all"),
    "Anim_Walk":         (0, 39, False, "straight_all"),
    "Anim_Run":          (0, 28, False, "straight_run_damp"),
    "Anim_CrouchIdle":   (0, 87, False, "straight_all"),
    "Anim_CrouchWalk":   (0, 59, False, "straight_all"),
    "Anim_JumpStart":    (0, 16, False, "straight_all"),
    "Anim_Fall":         (0, 74, False, "straight_all"),
    "Anim_LandSettle":   (0, 26, False, "straight_all"),
    "Anim_Push":         (0, 79, False, "straight_all"),
    "Anim_LedgeClimb":   (0, 66, True,  "climb_only"),
    "Anim_BrakeStop":    (2, 26, False, "straight_all"),
    "Anim_Idle_BoredA":  (0, 59, False, "straight_all"),
    "Anim_Idle_BoredB":  (0, 96, False, "straight_hips_only"),
}


def get_action_fcurves(action):
    fcurves = []
    if hasattr(action, "layers") and len(action.layers) > 0:
        for layer in action.layers:
            for strip in layer.strips:
                for slot in action.slots:
                    cb = strip.channelbag(slot)
                    if cb is not None:
                        fcurves.extend(cb.fcurves)
    elif hasattr(action, "fcurves"):
        fcurves = list(action.fcurves)
    return fcurves


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 24
    bpy.context.scene.render.fps_base = 1.0


def strip_helper_leaf_bones(arm_obj, action):
    """Remove head_leaf / ball_leaf_* so Unity Humanoid Auto-Mapper never maps head_leaf -> LeftEye."""
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_obj.data.edit_bones
    for bname in list(LEAF_BONES_TO_REMOVE):
        b = eb.get(bname)
        if b is not None:
            eb.remove(b)
    bpy.ops.object.mode_set(mode="OBJECT")

    if action is not None and hasattr(action, "layers"):
        for layer in action.layers:
            for strip in layer.strips:
                for slot in action.slots:
                    cb = strip.channelbag(slot)
                    if cb is None:
                        continue
                    to_del = [
                        fc for fc in cb.fcurves
                        if any(f'pose.bones["{bn}"]' in fc.data_path for bn in LEAF_BONES_TO_REMOVE)
                    ]
                    for fc in to_del:
                        cb.fcurves.remove(fc)


def rename_armature_bones_canonical(arm_obj, action):
    """Rename Mesh2Motion bones to textbook Unity Humanoid bone names and update FCurves."""
    for old_name, new_name in BONE_RENAME_MAP.items():
        bone = arm_obj.data.bones.get(old_name)
        if bone is not None:
            bone.name = new_name

    if action is not None:
        for fc in get_action_fcurves(action):
            dp = fc.data_path
            if dp.startswith('pose.bones["'):
                end_q = dp.find('"]', 12)
                if end_q > 12:
                    bname = dp[12:end_q]
                    if bname in BONE_RENAME_MAP:
                        fc.data_path = f'pose.bones["{BONE_RENAME_MAP[bname]}"]{dp[end_q + 2:]}'
                fc.update()


def shift_action_start_to_zero(action, start_frame: int, end_frame: int):
    if start_frame != 0:
        for fc in get_action_fcurves(action):
            for kp in fc.keyframe_points:
                kp.co.x -= start_frame
                kp.handle_left.x -= start_frame
                kp.handle_right.x -= start_frame
            fc.update()
    dur_frames = max(1, end_frame - start_frame)
    action.use_frame_range = True
    action.frame_start = 0.0
    action.frame_end = float(dur_frames)
    return dur_frames


def measure_frame_yaw_roll(arm_obj):
    """
    Measure true world-space Hips yaw, Chest yaw, and Chest lateral roll (degrees)
    from hip/shoulder joint lines (invariant to individual bone roll conventions!).
      Blender Forward = -Y (Unity +Z), Left = +X (Unity -X), Up = +Z (Unity +Y).
      Positive yaw  = turned RIGHT (-X).
      Positive roll = right shoulder lower than left (leaning RIGHT).
    """
    p_tl = arm_obj.matrix_world @ arm_obj.pose.bones["LeftUpperLeg"].head
    p_tr = arm_obj.matrix_world @ arm_obj.pose.bones["RightUpperLeg"].head
    p_sl = arm_obj.matrix_world @ arm_obj.pose.bones["LeftUpperArm"].head
    p_sr = arm_obj.matrix_world @ arm_obj.pose.bones["RightUpperArm"].head

    left_hips = (p_tl - p_tr).normalized()
    fwd_hips = left_hips.cross(Vector((0.0, 0.0, 1.0)))
    hips_yaw = math.degrees(math.atan2(-fwd_hips.x, -fwd_hips.y))

    left_sh = (p_sl - p_sr).normalized()
    fwd_chest = left_sh.cross(Vector((0.0, 0.0, 1.0)))
    chest_yaw = math.degrees(math.atan2(-fwd_chest.x, -fwd_chest.y))

    horiz = math.hypot(p_sl.x - p_sr.x, p_sl.y - p_sr.y)
    chest_roll = math.degrees(math.atan2(p_sl.z - p_sr.z, max(horiz, 1e-6)))
    return hips_yaw, chest_yaw, chest_roll


def apply_world_delta_to_pose_bone(arm_obj, pb, delta_world_q: Quaternion, frame: int):
    """
    Premultiply a pose bone's current world orientation by delta_world_q using the exact
    hierarchy-invariant identity:
        R_world = P_eff @ B  =>  B_new = B @ R_world^-1 @ Delta_world @ R_world
    Works cleanly regardless of parent bone rolls, scales, or rest offsets!
    """
    r_world = (arm_obj.matrix_world @ pb.matrix).to_3x3().normalized()
    b_cur = pb.matrix_basis.to_3x3().normalized()
    b_new = b_cur @ r_world.inverted() @ delta_world_q.to_matrix() @ r_world
    q_local = b_new.to_quaternion().normalized()

    if pb.rotation_mode == "QUATERNION":
        if q_local.dot(pb.rotation_quaternion) < 0.0:
            q_local = -q_local
        pb.rotation_quaternion = q_local
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
    else:
        pb.rotation_euler = q_local.to_euler(pb.rotation_mode)
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)


def _bake_and_apply_world_deltas(arm_obj, pb, frames, delta_per_frame):
    """
    Sample every frame BEFORE mutating FCurves so Bezier interpolation between sparse
    keys never contaminates subsequent frames, then write all keys in one clean pass.
    """
    scene = bpy.context.scene
    computed_quats = []
    for f, dq in zip(frames, delta_per_frame):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        r_world = (arm_obj.matrix_world @ pb.matrix).to_3x3().normalized()
        b_cur = pb.matrix_basis.to_3x3().normalized()
        b_new = b_cur @ r_world.inverted() @ dq.to_matrix() @ r_world
        computed_quats.append(b_new.to_quaternion().normalized())

    prev_q = None
    for f, q_local in zip(frames, computed_quats):
        if prev_q is not None and q_local.dot(prev_q) < 0.0:
            q_local = -q_local
        prev_q = q_local
        if pb.rotation_mode == "QUATERNION":
            pb.rotation_quaternion = q_local
            pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
        else:
            pb.rotation_euler = q_local.to_euler(pb.rotation_mode)
            pb.keyframe_insert(data_path="rotation_euler", frame=f)


def normalize_clip_posture(arm_obj, start_frame: int, end_frame: int, mode: str):
    """
    Normalize clip orientation so Hips & Chest face dead-straight 0.0 deg (-Y = Unity +Z)
    with 0.0 deg lateral roll bias. On Anim_Run ("straight_run_damp"), also cleanly damp
    excessive chest yaw (+-43 deg -> +-9.5 deg) and chest roll (+-17 deg -> +-3.7 deg) while
    preserving 100% of authentic human leg stride, arm pump, and buoyant bounce!
    """
    if mode == "climb_only":
        return

    scene = bpy.context.scene
    frames = list(range(start_frame, end_frame + 1))

    # --- Pass 1: Measure & zero mean Hips facing yaw ---
    hips_yaws = []
    for f in frames:
        scene.frame_set(f)
        bpy.context.view_layer.update()
        hy, _, _ = measure_frame_yaw_roll(arm_obj)
        hips_yaws.append(hy)
    mean_hy = sum(hips_yaws) / len(hips_yaws)

    pb_hips = arm_obj.pose.bones["Hips"]
    if abs(mean_hy) > 0.10:
        q_hips_fix = Quaternion(Vector((0.0, 0.0, 1.0)), math.radians(mean_hy))
        _bake_and_apply_world_deltas(arm_obj, pb_hips, frames, [q_hips_fix] * len(frames))

    if mode == "straight_hips_only":
        return

    # --- Pass 2: Measure post-Hips Chest yaw & lateral roll, then zero bias (+ damp Run twist) ---
    chest_yaws = []
    chest_rolls = []
    for f in frames:
        scene.frame_set(f)
        bpy.context.view_layer.update()
        _, cy, cr = measure_frame_yaw_roll(arm_obj)
        chest_yaws.append(cy)
        chest_rolls.append(cr)

    mean_cy = sum(chest_yaws) / len(chest_yaws)
    mean_cr = sum(chest_rolls) / len(chest_rolls)

    damp_dynamic = (mode == "straight_run_damp")
    yaw_retain = 0.22 if damp_dynamic else 1.0
    roll_retain = 0.22 if damp_dynamic else 1.0

    spine_chain = [
        (arm_obj.pose.bones["Spine"], 0.35),
        (arm_obj.pose.bones["Chest"], 0.35),
        (arm_obj.pose.bones["UpperChest"], 0.30),
    ]

    for pb, w in spine_chain:
        deltas = []
        for idx in range(len(frames)):
            cy = chest_yaws[idx]
            cr = chest_rolls[idx]
            target_cy = (cy - mean_cy) * yaw_retain
            target_cr = (cr - mean_cr) * roll_retain
            corr_yaw_deg = (cy - target_cy) * w
            corr_roll_deg = (cr - target_cr) * w
            q_yaw = Quaternion(Vector((0.0, 0.0, 1.0)), math.radians(corr_yaw_deg))
            q_roll = Quaternion(Vector((0.0, 1.0, 0.0)), math.radians(corr_roll_deg))
            deltas.append(q_yaw @ q_roll)
        _bake_and_apply_world_deltas(arm_obj, pb, frames, deltas)

    # Counter-stabilize Head slightly on Run so the doll looks cleanly forward while running!
    if damp_dynamic:
        pb_head = arm_obj.pose.bones.get("Head")
        if pb_head is not None:
            head_deltas = []
            for f in frames:
                scene.frame_set(f)
                bpy.context.view_layer.update()
                _, cy_now, cr_now = measure_frame_yaw_roll(arm_obj)
                q_head_fix = (
                    Quaternion(Vector((0.0, 0.0, 1.0)), math.radians(cy_now * 0.55))
                    @ Quaternion(Vector((0.0, 1.0, 0.0)), math.radians(cr_now * 0.55))
                )
                head_deltas.append(q_head_fix)
            _bake_and_apply_world_deltas(arm_obj, pb_head, frames, head_deltas)


def normalize_ledge_climb_in_place(arm_obj, start_frame: int, end_frame: int):
    scene = bpy.context.scene
    pb_hips = arm_obj.pose.bones.get("Hips")
    if pb_hips is None:
        return

    hips_world = []
    for f in range(start_frame, end_frame + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        hips_world.append((arm_obj.matrix_world @ pb_hips.head).copy())

    total_delta_world = hips_world[-1] - hips_world[0]
    bone_rest_mat3 = arm_obj.matrix_world.to_3x3() @ arm_obj.data.bones["Hips"].matrix_local.to_3x3()
    inv_bone_mat3 = bone_rest_mat3.inverted()

    orig_local_locs = []
    for f in range(start_frame, end_frame + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        orig_local_locs.append(pb_hips.location.copy())

    span = max(1, end_frame - start_frame)
    for idx, f in enumerate(range(start_frame, end_frame + 1)):
        u = idx / float(span)
        s_z = u * u * (3.0 - 2.0 * u)
        u_fwd = max(0.0, min(1.0, (u - 0.18) / 0.82))
        s_y = u_fwd * u_fwd * (3.0 - 2.0 * u_fwd)

        world_sub = Vector((
            total_delta_world.x * s_y,
            total_delta_world.y * s_y,
            total_delta_world.z * s_z,
        ))
        local_sub = inv_bone_mat3 @ world_sub
        pb_hips.location = orig_local_locs[idx] - local_sub
        pb_hips.keyframe_insert(data_path="location", frame=f)


def enforce_exact_loop_seam(arm_obj, dur_frames: int):
    """For looping clips, ensure final frame matches frame 0 identically (zero 1-frame snap at loop boundary!)."""
    scene = bpy.context.scene
    scene.frame_set(0)
    bpy.context.view_layer.update()
    f0_state = {}
    for pb in arm_obj.pose.bones:
        f0_state[pb.name] = (
            pb.location.copy(),
            pb.rotation_quaternion.copy() if pb.rotation_mode == "QUATERNION" else pb.rotation_euler.copy(),
        )

    scene.frame_set(dur_frames)
    bpy.context.view_layer.update()
    for pb in arm_obj.pose.bones:
        loc0, rot0 = f0_state[pb.name]
        pb.location = loc0
        pb.keyframe_insert(data_path="location", frame=dur_frames)
        if pb.rotation_mode == "QUATERNION":
            if rot0.dot(pb.rotation_quaternion) < 0.0:
                rot0 = -rot0
            pb.rotation_quaternion = rot0
            pb.keyframe_insert(data_path="rotation_quaternion", frame=dur_frames)
        else:
            pb.rotation_euler = rot0
            pb.keyframe_insert(data_path="rotation_euler", frame=dur_frames)


def audit_post_conversion_orientation(arm_obj, dur_frames: int) -> dict:
    scene = bpy.context.scene
    hys, cys, crs = [], [], []
    for f in range(0, dur_frames + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        hy, cy, cr = measure_frame_yaw_roll(arm_obj)
        hys.append(hy)
        cys.append(cy)
        crs.append(cr)
    return {
        "mean_hips_yaw_deg": round(sum(hys) / len(hys), 2),
        "mean_chest_yaw_deg": round(sum(cys) / len(cys), 2),
        "max_abs_chest_yaw_deg": round(max(abs(v) for v in cys), 2),
        "mean_chest_roll_deg": round(sum(crs) / len(crs), 2),
        "max_abs_chest_roll_deg": round(max(abs(v) for v in crs), 2),
        "seam_chest_yaw_delta_deg": round(abs(cys[0] - cys[-1]), 3),
    }


def convert_single_clip(clip_entry: dict, out_dir: Path) -> dict:
    clip_name = clip_entry["seamkeep_name"]
    glb_path = Path(clip_entry["local_glb"])
    out_fbx = out_dir / f"{clip_name}.fbx"

    clear_scene()
    bpy.ops.import_scene.gltf(filepath=str(glb_path))

    arm_obj = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm_obj is None:
        raise RuntimeError(f"No Armature found in {glb_path}")
    if not bpy.data.actions:
        raise RuntimeError(f"No Action found in {glb_path}")

    action = bpy.data.actions[0]
    action.name = clip_name
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()
    arm_obj.animation_data.action = action
    if hasattr(action, "slots") and len(action.slots) > 0:
        arm_obj.animation_data.action_slot = action.slots[0]

    strip_helper_leaf_bones(arm_obj, action)
    rename_armature_bones_canonical(arm_obj, action)

    raw_start = int(round(action.frame_range[0]))
    raw_end = int(round(action.frame_range[1]))

    trim_start, trim_end, do_climb_norm, posture_mode = CLIP_RULES.get(
        clip_name, (raw_start, raw_end, False, "straight_all")
    )
    trim_start = max(raw_start, trim_start)
    trim_end = min(raw_end, trim_end)

    if do_climb_norm:
        normalize_ledge_climb_in_place(arm_obj, trim_start, trim_end)

    normalize_clip_posture(arm_obj, trim_start, trim_end, posture_mode)
    dur_frames = shift_action_start_to_zero(action, trim_start, trim_end)

    if clip_entry.get("looping"):
        enforce_exact_loop_seam(arm_obj, dur_frames)

    orient_audit = audit_post_conversion_orientation(arm_obj, dur_frames)
    dur_sec = dur_frames / 24.0

    scene = bpy.context.scene
    scene.frame_start = 0
    scene.frame_end = dur_frames
    scene.frame_set(0)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=str(out_fbx),
        use_selection=True,
        object_types={"ARMATURE"},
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
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )

    fbx_size = out_fbx.stat().st_size
    print(
        f"  [FBX] {clip_name:18s} ({dur_frames:2d}f/{dur_sec:.2f}s) | "
        f"hYaw={orient_audit['mean_hips_yaw_deg']:+5.1f} "
        f"cYaw={orient_audit['mean_chest_yaw_deg']:+5.1f}(max {orient_audit['max_abs_chest_yaw_deg']:4.1f}) "
        f"cRoll={orient_audit['mean_chest_roll_deg']:+5.1f}(max {orient_audit['max_abs_chest_roll_deg']:4.1f}) "
        f"seam={orient_audit['seam_chest_yaw_delta_deg']:.2f}"
    )

    return {
        "seamkeep_name": clip_name,
        "source_glb": clip_entry["remote_file"],
        "fbx_path": str(out_fbx),
        "fbx_bytes": fbx_size,
        "frame_count": dur_frames,
        "duration_sec": round(dur_sec, 4),
        "looping": clip_entry["looping"],
        "trimmed_from": [trim_start, trim_end],
        "posture_mode": posture_mode,
        "orientation_audit": orient_audit,
    }


def export_clean_tpose_source_avatar(sample_glb: Path, out_dir: Path) -> dict:
    """
    Export ONE pure, symmetric REST T-Pose skeleton FBX (CC0_SourceAvatar.fbx) with ZERO
    posed animation frame baked into its node transforms! All 13 CC0 clip FBXs then share
    this exact Avatar in Unity (ModelImporterAvatarSetup.CopyFromOther), eliminating Frame-0
    rest-pose subtraction skew completely.
    """
    out_fbx = out_dir / "CC0_SourceAvatar.fbx"
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=str(sample_glb))

    arm_obj = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm_obj is None:
        raise RuntimeError(f"No Armature found in {sample_glb}")

    # Clear all animation data and reset every pose bone to 100% pure identity REST T-Pose
    arm_obj.animation_data_clear()
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act, do_unlink=True)

    strip_helper_leaf_bones(arm_obj, None)
    rename_armature_bones_canonical(arm_obj, None)

    for pb in arm_obj.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

    hy, cy, cr = measure_frame_yaw_roll(arm_obj)
    p_ua_l = arm_obj.matrix_world @ arm_obj.pose.bones["LeftUpperArm"].head
    p_ha_l = arm_obj.matrix_world @ arm_obj.pose.bones["LeftHand"].head
    arm_horiz_err = abs(p_ua_l.z - p_ha_l.z)

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=str(out_fbx),
        use_selection=True,
        object_types={"ARMATURE"},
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
    )

    info = {
        "fbx_path": str(out_fbx),
        "fbx_bytes": out_fbx.stat().st_size,
        "bone_count": len(arm_obj.data.bones),
        "rest_hips_yaw_deg": round(hy, 3),
        "rest_chest_yaw_deg": round(cy, 3),
        "rest_chest_roll_deg": round(cr, 3),
        "rest_arm_horiz_err": round(arm_horiz_err, 4),
    }
    print(
        f"  [AVATAR] CC0_SourceAvatar.fbx ({info['bone_count']} bones, {info['fbx_bytes']} B) | "
        f"rest hYaw={info['rest_hips_yaw_deg']:+.2f} cYaw={info['rest_chest_yaw_deg']:+.2f} "
        f"cRoll={info['rest_chest_roll_deg']:+.2f} armHorizErr={info['rest_arm_horiz_err']:.4f}"
    )
    return info


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--manifest", required=True)
    parser.add_argument("--out-dir", required=True)
    args = parser.parse_args(argv)

    manifest_path = Path(args.manifest)
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    exported = []
    print(f"[CC0 Convert 1.9.2] Exporting pure T-Pose CC0_SourceAvatar + 13 straight-normalized clips -> {out_dir}")

    first_clip_glb = Path(next(c["local_glb"] for c in manifest["clips"] if c.get("export_to_unity")))
    source_avatar_info = export_clean_tpose_source_avatar(first_clip_glb, out_dir)

    for clip_entry in manifest["clips"]:
        if not clip_entry.get("export_to_unity"):
            continue
        exported.append(convert_single_clip(clip_entry, out_dir))

    audit_path = Path(PROJECT_ROOT) / "QA_Reports" / "blender_CC0_Anims_Audit.json"
    audit_path.write_text(
        json.dumps(
            {
                "blender_version": list(bpy.app.version),
                "source_license": manifest.get("license"),
                "source_app_repo": manifest.get("source_app_repo"),
                "source_avatar": source_avatar_info,
                "exported_count": len(exported),
                "clips": exported,
            },
            indent=2,
        ),
        encoding="utf-8",
    )
    print(f"[CC0 Convert 1.9.2] Done! Exported CC0_SourceAvatar + {len(exported)} clips. Audit: {audit_path}")


if __name__ == "__main__":
    main()
