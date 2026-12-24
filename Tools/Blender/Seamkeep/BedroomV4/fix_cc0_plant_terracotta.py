#!/usr/bin/env python3
"""
Re-normalize CC0_Plant_Terracotta directly from its Poly Haven source GLTF with:
  1) Exact 10x scale (height = 5.80 UU)
  2) Gentle decimate to 11,999 tris
  3) Proximity-graph BFS from the grounded pot (edge if bbox_gap <= 0.022 UU):
     drops ONLY tiny disconnected micro-leaf fragments left over from decimation!
  4) Delete loose 0-face vertices and snap exact face-vertex min_z = 0.00000!
"""
from collections import deque
import math
from pathlib import Path
import bpy
import bmesh
from mathutils import Matrix, Vector

PROJECT_ROOT = Path(__file__).resolve().parents[4]
RAW_GLTF = PROJECT_ROOT / "Tools" / "Blender" / "Seamkeep" / "BedroomV4" / "CC0_Raw" / "potted_plant_01" / "potted_plant_01_1k.gltf"
FBX_PATH = PROJECT_ROOT / "Assets" / "_Project" / "Seamkeep" / "Art" / "Models" / "BedroomV4" / "CC0" / "CC0_Plant_Terracotta.fbx"

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(RAW_GLTF))
bpy.context.view_layer.update()

depsgraph = bpy.context.evaluated_depsgraph_get()
baked = []
for src in [o for o in list(bpy.context.scene.objects) if o.type == "MESH"]:
    ev = src.evaluated_get(depsgraph)
    me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=depsgraph)
    if len(me.vertices) == 0 or len(me.polygons) == 0:
        bpy.data.meshes.remove(me)
        continue
    if me.uv_layers:
        if me.uv_layers.active is None:
            me.uv_layers.active_index = 0
        me.uv_layers.active.name = "UVMap"
    me.transform(src.matrix_world)
    no = bpy.data.objects.new(f"part_{len(baked)}", me)
    bpy.context.collection.objects.link(no)
    baked.append(no)

for o in list(bpy.context.scene.objects):
    if o not in baked:
        bpy.data.objects.remove(o, do_unlink=True)

bpy.ops.object.select_all(action="DESELECT")
for o in baked:
    o.select_set(True)
bpy.context.view_layer.objects.active = baked[0]
if len(baked) > 1:
    bpy.ops.object.join()

hero = bpy.context.view_layer.objects.active
hero.name = "CC0_Plant_Terracotta"
hero.data.name = "CC0_Plant_Terracotta_Mesh"

for idx, ms in enumerate(hero.material_slots):
    if ms.material is not None:
        ms.material.name = f"MAT_CC0_Plant_Terracotta_{idx:02d}"

# Scale to height = 5.80 UU
zs = [v.co.z for v in hero.data.vertices]
scale = 5.80 / max(max(zs) - min(zs), 1e-4)
hero.data.transform(Matrix.Scale(scale, 4))
hero.data.update()

# Decimate to 11,999 tris
hero.data.calc_loop_triangles()
raw_tris = len(hero.data.loop_triangles)
if raw_tris > 11999:
    mod = hero.modifiers.new(name="GentleDecimate", type="DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = 11999.0 / float(raw_tris)
    bpy.ops.object.modifier_apply(modifier=mod.name)

# Clean loose vertices and compute face-bearing islands
bm = bmesh.new()
bm.from_mesh(hero.data)
loose = [v for v in bm.verts if len(v.link_faces) == 0]
if loose:
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
bm.verts.ensure_lookup_table()

# Center XY & snap bottom to Z = 0
xs = [v.co.x for v in bm.verts]
ys = [v.co.y for v in bm.verts]
zs = [v.co.z for v in bm.verts]
shift = Vector((-(min(xs) + max(xs)) * 0.5, -(min(ys) + max(ys)) * 0.5, -min(zs)))
for v in bm.verts:
    v.co += shift

# Union-find matching Probe #7's exact 2mm vertex weld + triangle connectivity
n = len(bm.verts)
parent = list(range(n))

def find(x):
    while parent[x] != x:
        parent[x] = parent[parent[x]]
        x = parent[x]
    return x

def union(a, b):
    ra, rb = find(a), find(b)
    if ra != rb:
        parent[ra] = rb

quant = {}
for i, v in enumerate(bm.verts):
    k = (round(v.co.x * 500.0), round(v.co.y * 500.0), round(v.co.z * 500.0))
    if k in quant:
        union(i, quant[k])
    else:
        quant[k] = i

for f in bm.faces:
    vs = [v.index for v in f.verts]
    for j in range(1, len(vs)):
        union(vs[0], vs[j])

islands = {}
for i in range(n):
    islands.setdefault(find(i), []).append(i)

boxes = {}
sizes = {}
for r, idxs in islands.items():
    ixs = [bm.verts[i].co.x for i in idxs]
    iys = [bm.verts[i].co.y for i in idxs]
    izs = [bm.verts[i].co.z for i in idxs]
    boxes[r] = (min(ixs), min(iys), min(izs), max(ixs), max(iys), max(izs))
    sizes[r] = math.sqrt((max(ixs) - min(ixs)) ** 2 + (max(iys) - min(iys)) ** 2 + (max(izs) - min(izs)) ** 2)

def gap(a, b):
    dx = max(0.0, max(a[0] - b[3], b[0] - a[3]))
    dy = max(0.0, max(a[1] - b[4], b[1] - a[4]))
    dz = max(0.0, max(a[2] - b[5], b[2] - a[5]))
    return math.sqrt(dx * dx + dy * dy + dz * dz)

# Also verify rotated-space AABB (yaw=34 deg in Unity) so axis-aligned gaps never exceed 0.020 UU at placement angle!
rot34 = Matrix.Rotation(math.radians(-34.0), 4, "Z")
rboxes = {}
for r, idxs in islands.items():
    pts = [rot34 @ bm.verts[i].co for i in idxs]
    rboxes[r] = (min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts),
                 max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))

# Keep ONLY islands reachable from grounded pot via <= 0.005 UU gaps in BOTH unrotated and rotated AABB!
sig_keys = [k for k in boxes if sizes[k] >= 0.055]
seeds = [k for k in sig_keys if boxes[k][2] <= 0.08]
keep_sig = set(seeds)
q = deque(seeds)
while q:
    cur = q.popleft()
    for other in sig_keys:
        if other in keep_sig:
            continue
        if gap(boxes[cur], boxes[other]) <= 0.004 and gap(rboxes[cur], rboxes[other]) <= 0.004:
            keep_sig.add(other)
            q.append(other)

# Also drop tiny < 0.055 specks completely unless intersecting a kept island
keep_all = set(keep_sig)
for k in boxes:
    if k in keep_all:
        continue
    if sizes[k] < 0.055 and any(gap(boxes[k], boxes[ks]) <= 0.0 and gap(rboxes[k], rboxes[ks]) <= 0.0 for ks in keep_sig):
        keep_all.add(k)

del_verts = []
removed_islands = 0
for k, idxs in islands.items():
    if k not in keep_all:
        removed_islands += 1
        del_verts.extend(bm.verts[i] for i in idxs)

if del_verts:
    bmesh.ops.delete(bm, geom=del_verts, context="VERTS")

loose2 = [v for v in bm.verts if len(v.link_faces) == 0]
if loose2:
    bmesh.ops.delete(bm, geom=loose2, context="VERTS")

# Final strict snap so lowest triangle vertex is EXACTLY Z = 0.00000!
bm.verts.ensure_lookup_table()
min_z_final = min(v.co.z for v in bm.verts)
for v in bm.verts:
    v.co.z -= min_z_final

bm.to_mesh(hero.data)
bm.free()
hero.data.update()

zs2 = [v.co.z for v in hero.data.vertices]
hero.data.calc_loop_triangles()
print(f"[FixPlant] Kept {len(keep_all)}/{len(islands)} islands (removed {removed_islands}) | tris={len(hero.data.loop_triangles):,} | Z=[{min(zs2):.5f}, {max(zs2):.5f}]")

bpy.ops.object.select_all(action="DESELECT")
hero.select_set(True)
bpy.context.view_layer.objects.active = hero
bpy.ops.export_scene.fbx(
    filepath=str(FBX_PATH),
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
