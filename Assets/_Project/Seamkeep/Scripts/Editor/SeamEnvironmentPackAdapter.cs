using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Seamkeep.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Seamkeep.Editor
{
    /// <summary>
    /// SEAMKEEP Phase 4R-1.5B — 1-Click Artist Asset Pack Adapter (Non-Destructive 10x Toy-Scale Pipeline).
    /// Prepares any unified 1:1 human-scale Unity Asset Store / Fab environment pack for 14 cm doll scale:
    /// 1. Wraps selected room root in a configurable 10x Toy-Scale container without mutating original FBX/prefabs.
    /// 2. Generates non-destructive Seamkeep/TactileEnvironment material variants under
    ///    Assets/_Project/Seamkeep/Art/Materials/AdaptedPacks/<PackName>/ preserving artist PBR maps.
    /// 3. Audits colliders (missing colliders, overly tall floor prop colliders > 0.25 UU, non-convex dynamic meshes).
    /// 4. Optionally spawns neatly grouped SEAMKEEP_ERD_Sockets with all 8 canonical bedroom.* PF_Socket_* prefabs.
    /// </summary>
    public sealed class SeamEnvironmentPackAdapter : EditorWindow
    {
        private const string MenuPath = "Tools/Seamkeep/Environment/Adapt Selected Room Pack to 10x";
        private const string AdaptedPacksBaseFolder = "Assets/_Project/Seamkeep/Art/Materials/AdaptedPacks";
        private const string PrefabsSocketsFolder = "Assets/_Project/Seamkeep/Prefabs/Sockets";
        private const string TactileEnvShaderName = "Seamkeep/TactileEnvironment";

        private GameObject _selectedRoot;
        private string _packName = "BedroomPack_Adapted";
        private float _scaleMultiplier = 10.0f;
        private bool _spawnCanonicalSockets = true;
        private bool _auditColliders = true;
        private string _lastSummary = string.Empty;
        private Vector2 _scrollPos;

        [Serializable]
        public sealed class PackAdaptationResult
        {
            public GameObject wrapperRoot;
            public int renderersProcessed;
            public int materialsAdapted;
            public int missingColliderCount;
            public int tallFloorPropColliderCount;
            public int nonConvexDynamicMeshCount;
            public int socketsSpawned;
            public List<string> colliderAuditFindings = new List<string>();
        }

        [MenuItem(MenuPath, false, 20)]
        public static void OpenAdapterWindow()
        {
            SeamEnvironmentPackAdapter win = GetWindow<SeamEnvironmentPackAdapter>("SEAMKEEP 10x Pack Adapter");
            win.minSize = new Vector2(460f, 380f);
            win.SyncSelection();
            win.Show();
        }

        private void OnSelectionChange()
        {
            SyncSelection();
            Repaint();
        }

        private void SyncSelection()
        {
            if (Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid())
            {
                _selectedRoot = Selection.activeGameObject;
                if (string.IsNullOrWhiteSpace(_packName) || _packName == "BedroomPack_Adapted")
                {
                    _packName = SanitizeFolderName(_selectedRoot.name);
                }
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("SEAMKEEP — Non-Destructive 10x Room Pack Adapter", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Select a 1:1 human-scale room pack root in the Hierarchy. This tool wraps it at 10x Toy Scale, " +
                "generates non-destructive Seamkeep/TactileEnvironment material variants, audits 14 cm doll colliders, " +
                "and optionally spawns all 8 canonical bedroom.* ERD sockets.",
                MessageType.Info);

            EditorGUILayout.Space(6f);
            _selectedRoot = (GameObject)EditorGUILayout.ObjectField("Room Pack Root (Scene)", _selectedRoot, typeof(GameObject), allowSceneObjects: true);
            _packName = EditorGUILayout.TextField("Adapted Pack Folder Name", _packName);
            _scaleMultiplier = EditorGUILayout.FloatField("Toy-Scale Multiplier", _scaleMultiplier);
            _scaleMultiplier = Mathf.Clamp(_scaleMultiplier, 0.1f, 50f);
            _auditColliders = EditorGUILayout.Toggle("Run 14 cm Collider Audit", _auditColliders);
            _spawnCanonicalSockets = EditorGUILayout.Toggle("Spawn Canonical SEAMKEEP_ERD_Sockets", _spawnCanonicalSockets);

            EditorGUILayout.Space(10f);
            using (new EditorGUI.DisabledScope(_selectedRoot == null || !_selectedRoot.scene.IsValid()))
            {
                if (GUILayout.Button("Adapt Selected Room Pack to 10x", GUILayout.Height(34f)))
                {
                    PackAdaptationResult res = AdaptRoomPack(
                        _selectedRoot,
                        _packName,
                        _scaleMultiplier,
                        _spawnCanonicalSockets,
                        _auditColliders);
                    _lastSummary = FormatSummary(res);
                    Repaint();
                }
            }

            if (!string.IsNullOrEmpty(_lastSummary))
            {
                EditorGUILayout.Space(10f);
                EditorGUILayout.LabelField("Last Adaptation & Collider Audit Report", EditorStyles.boldLabel);
                _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));
                EditorGUILayout.TextArea(_lastSummary, GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();
            }
        }

        /// <summary>
        /// Public non-destructive adaptation entry point (usable from menu window or automated tests).
        /// </summary>
        public static PackAdaptationResult AdaptRoomPack(
            GameObject selectedRoot,
            string packName,
            float scaleMultiplier = 10.0f,
            bool spawnCanonicalSockets = true,
            bool auditColliders = true)
        {
            PackAdaptationResult result = new PackAdaptationResult();

            if (selectedRoot == null || !selectedRoot.scene.IsValid())
            {
                Debug.LogError("[Seamkeep PackAdapter] Select a valid scene GameObject root before adapting.");
                return result;
            }

            Shader tactileShader = Shader.Find(TactileEnvShaderName);
            if (tactileShader == null)
            {
                Debug.LogError($"[Seamkeep PackAdapter] Shader '{TactileEnvShaderName}' not found.");
                return result;
            }

            string cleanPackName = SanitizeFolderName(string.IsNullOrWhiteSpace(packName) ? selectedRoot.name : packName);
            string matFolder = $"{AdaptedPacksBaseFolder}/{cleanPackName}";
            EnsureFolder(matFolder);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Adapt Room Pack '{cleanPackName}' to {scaleMultiplier}x");

            // 1. Non-destructive 10x Toy-Scale container wrapper
            GameObject wrapper;
            string expectedSuffix = $"_{Mathf.RoundToInt(scaleMultiplier)}x_ToyScale";
            if (selectedRoot.transform.parent != null && selectedRoot.transform.parent.name.EndsWith(expectedSuffix, StringComparison.Ordinal))
            {
                wrapper = selectedRoot.transform.parent.gameObject;
                Undo.RecordObject(wrapper.transform, "Update ToyScale Container");
                wrapper.transform.localScale = Vector3.one * scaleMultiplier;
            }
            else
            {
                wrapper = new GameObject($"{selectedRoot.name}{expectedSuffix}");
                Undo.RegisterCreatedObjectUndo(wrapper, "Create ToyScale Container");
                wrapper.transform.SetParent(selectedRoot.transform.parent, worldPositionStays: false);
                wrapper.transform.position = selectedRoot.transform.position;
                wrapper.transform.rotation = selectedRoot.transform.rotation;
                wrapper.transform.localScale = Vector3.one * scaleMultiplier;
                Undo.SetTransformParent(selectedRoot.transform, wrapper.transform, "Wrap Room Pack Root");
                selectedRoot.transform.localPosition = Vector3.zero;
                selectedRoot.transform.localRotation = Quaternion.identity;
            }

            result.wrapperRoot = wrapper;

            // 2. Non-destructive material variants mapped onto Seamkeep/TactileEnvironment
            Dictionary<Material, Material> adaptedCache = new Dictionary<Material, Material>();
            Renderer[] renderers = selectedRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null || rend is ParticleSystemRenderer) continue;

                Material[] origMats = rend.sharedMaterials;
                if (origMats == null || origMats.Length == 0) continue;

                bool anyChanged = false;
                Material[] newMats = new Material[origMats.Length];
                for (int m = 0; m < origMats.Length; m++)
                {
                    Material src = origMats[m];
                    if (src == null)
                    {
                        newMats[m] = null;
                        continue;
                    }

                    if (!adaptedCache.TryGetValue(src, out Material variant))
                    {
                        variant = CreateOrUpdateAdaptedMaterial(src, tactileShader, matFolder);
                        adaptedCache[src] = variant;
                        result.materialsAdapted++;
                    }

                    newMats[m] = variant;
                    if (variant != src) anyChanged = true;
                }

                if (anyChanged)
                {
                    Undo.RecordObject(rend, "Assign Adapted TactileEnvironment Materials");
                    rend.sharedMaterials = newMats;
                }

                result.renderersProcessed++;
            }

            AssetDatabase.SaveAssets();
            Physics.SyncTransforms();

            // 3. Collider audit across adapted 10x pack
            if (auditColliders)
            {
                AuditPackColliders(selectedRoot, result);
            }

            // 4. Optional canonical SEAMKEEP_ERD_Sockets hierarchy
            if (spawnCanonicalSockets)
            {
                result.socketsSpawned = SpawnCanonicalBedroomSockets(wrapper.transform);
            }

            EditorSceneManager.MarkSceneDirty(selectedRoot.scene);
            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = wrapper;

            Debug.Log($"[Seamkeep PackAdapter] {FormatSummary(result)}");
            return result;
        }

        private static Material CreateOrUpdateAdaptedMaterial(Material src, Shader tactileShader, string matFolder)
        {
            string safeMatName = SanitizeFolderName(src.name);
            string variantPath = $"{matFolder}/MAT_Adapted_{safeMatName}.mat";

            Material dst = AssetDatabase.LoadAssetAtPath<Material>(variantPath);
            if (dst == null)
            {
                dst = new Material(tactileShader);
                AssetDatabase.CreateAsset(dst, variantPath);
            }
            else if (dst.shader != tactileShader)
            {
                dst.shader = tactileShader;
            }

            // Base Albedo Map + Tiling + Color
            Texture baseMap = TryGetTex(src, "_BaseMap") ?? TryGetTex(src, "_MainTex");
            Vector2 tiling = src.HasProperty("_BaseMap") ? src.GetTextureScale("_BaseMap")
                : (src.HasProperty("_MainTex") ? src.GetTextureScale("_MainTex") : Vector2.one);
            Vector2 offset = src.HasProperty("_BaseMap") ? src.GetTextureOffset("_BaseMap")
                : (src.HasProperty("_MainTex") ? src.GetTextureOffset("_MainTex") : Vector2.zero);
            Color baseColor = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);

            dst.SetTexture("_BaseMap", baseMap);
            dst.SetTextureScale("_BaseMap", tiling);
            dst.SetTextureOffset("_BaseMap", offset);
            dst.SetColor("_BaseColor", baseColor);

            // Normal Map
            Texture bumpMap = TryGetTex(src, "_BumpMap");
            float bumpScale = src.HasProperty("_BumpScale") ? Mathf.Clamp(src.GetFloat("_BumpScale"), 0f, 1.5f) : 0.45f;
            if (bumpMap != null)
            {
                dst.SetTexture("_BumpMap", bumpMap);
                dst.SetFloat("_BumpScale", bumpScale);
                dst.SetFloat("_UseNormalMap", 1f);
                dst.EnableKeyword("_NORMALMAP");
            }
            else
            {
                dst.SetTexture("_BumpMap", null);
                dst.SetFloat("_BumpScale", 0f);
                dst.SetFloat("_UseNormalMap", 0f);
                dst.DisableKeyword("_NORMALMAP");
            }

            // Metallic / Smoothness Map & Scalars
            Texture mgMap = TryGetTex(src, "_MetallicGlossMap");
            float metallic = src.HasProperty("_Metallic") ? Mathf.Clamp01(src.GetFloat("_Metallic")) : 0f;
            float smoothness = src.HasProperty("_Smoothness") ? Mathf.Clamp01(src.GetFloat("_Smoothness"))
                : (src.HasProperty("_Glossiness") ? Mathf.Clamp01(src.GetFloat("_Glossiness")) : 0.38f);

            if (mgMap != null)
            {
                dst.SetTexture("_MetallicGlossMap", mgMap);
                dst.SetFloat("_UseMetallicGlossMap", 1f);
                dst.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                dst.SetTexture("_MetallicGlossMap", null);
                dst.SetFloat("_UseMetallicGlossMap", 0f);
                dst.DisableKeyword("_METALLICSPECGLOSSMAP");
            }
            dst.SetFloat("_Metallic", metallic);
            dst.SetFloat("_Smoothness", smoothness);

            // Occlusion Map
            Texture occMap = TryGetTex(src, "_OcclusionMap");
            float occStrength = src.HasProperty("_OcclusionStrength") ? Mathf.Clamp01(src.GetFloat("_OcclusionStrength")) : 1f;
            if (occMap != null)
            {
                dst.SetTexture("_OcclusionMap", occMap);
                dst.SetFloat("_OcclusionStrength", occStrength);
                dst.SetFloat("_UseOcclusionMap", 1f);
                dst.EnableKeyword("_OCCLUSIONMAP");
            }
            else
            {
                dst.SetTexture("_OcclusionMap", null);
                dst.SetFloat("_OcclusionStrength", 1f);
                dst.SetFloat("_UseOcclusionMap", 0f);
                dst.DisableKeyword("_OCCLUSIONMAP");
            }

            // Emission
            Color emission = src.HasProperty("_EmissionColor") ? src.GetColor("_EmissionColor") : Color.black;
            dst.SetColor("_EmissionColor", emission);

            // Inject subtle 14 cm doll-scale tactile macro/micro breakup (preserves artist UVs!)
            dst.SetFloat("_UseWorldSpaceUV", 0f);
            dst.DisableKeyword("_WORLD_SPACE_UV");
            dst.SetFloat("_MacroScale", 0.35f);
            dst.SetFloat("_MacroRoughnessVar", 0.07f);
            dst.SetFloat("_MacroAlbedoVar", 0.025f);
            dst.SetFloat("_MicroGrainScale", 22.0f);
            dst.SetFloat("_MicroNormalStrength", 0.05f);
            dst.SetColor("_AmbientBounceTint", new Color(0.84f, 0.90f, 1.00f, 1f));
            dst.SetFloat("_AmbientBounceStrength", 0.22f);
            dst.SetFloat("_WarmHighlightBoost", 0.10f);

            EditorUtility.SetDirty(dst);
            return dst;
        }

        private static void AuditPackColliders(GameObject root, PackAdaptationResult res)
        {
            MeshFilter[] meshFilters = root.GetComponentsInChildren<MeshFilter>(includeInactive: false);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Renderer rend = mf.GetComponent<Renderer>();
                if (rend == null || !rend.enabled) continue;

                Collider col = mf.GetComponent<Collider>() ?? mf.GetComponentInParent<Collider>();
                if (col == null)
                {
                    res.missingColliderCount++;
                    if (res.colliderAuditFindings.Count < 40)
                    {
                        res.colliderAuditFindings.Add($"[Missing Collider] '{mf.name}' (bounds={rend.bounds.size:F2})");
                    }
                    continue;
                }

                // Flag floor-level thin/prop colliders taller than 0.25 UU that could unexpectedly block a 14 cm doll
                Bounds cb = col.bounds.size.sqrMagnitude > 1e-5f ? col.bounds : rend.bounds;
                bool nearFloor = cb.min.y <= 0.12f && cb.max.y > 0.25f && cb.size.y > 0.25f && cb.size.y <= 0.85f;
                bool looksLikeFloorProp = mf.name.IndexOf("rug", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.name.IndexOf("carpet", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.name.IndexOf("mat", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.name.IndexOf("cable", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.name.IndexOf("paper", StringComparison.OrdinalIgnoreCase) >= 0;
                if (nearFloor && looksLikeFloorProp)
                {
                    res.tallFloorPropColliderCount++;
                    if (res.colliderAuditFindings.Count < 40)
                    {
                        res.colliderAuditFindings.Add($"[Tall Floor Prop > 0.25 UU] '{mf.name}' height={cb.size.y:F2} UU (recommend <= 0.25 UU or smooth ramp)");
                    }
                }
            }

            // Check non-convex MeshColliders paired with non-kinematic Rigidbodies
            MeshCollider[] meshColliders = root.GetComponentsInChildren<MeshCollider>(includeInactive: true);
            for (int i = 0; i < meshColliders.Length; i++)
            {
                MeshCollider mc = meshColliders[i];
                if (mc == null || mc.convex) continue;
                Rigidbody rb = mc.GetComponentInParent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    res.nonConvexDynamicMeshCount++;
                    if (res.colliderAuditFindings.Count < 40)
                    {
                        res.colliderAuditFindings.Add($"[Non-Convex Dynamic MeshCollider] '{mc.name}' has dynamic Rigidbody '{rb.name}' (must be convex or kinematic)");
                    }
                }
            }
        }

        private static int SpawnCanonicalBedroomSockets(Transform parent)
        {
            Transform existingGroup = parent.Find("SEAMKEEP_ERD_Sockets");
            GameObject socketsRoot = existingGroup != null ? existingGroup.gameObject : new GameObject("SEAMKEEP_ERD_Sockets");
            if (existingGroup == null)
            {
                Undo.RegisterCreatedObjectUndo(socketsRoot, "Create SEAMKEEP_ERD_Sockets");
                socketsRoot.transform.SetParent(parent, worldPositionStays: false);
                // Counter-scale so sockets sit in clean 1:1 Unity Units (1 UU = 10 cm) regardless of wrapper scale!
                Vector3 parentScale = parent.lossyScale;
                socketsRoot.transform.localScale = new Vector3(
                    Mathf.Abs(parentScale.x) > 1e-4f ? 1f / parentScale.x : 1f,
                    Mathf.Abs(parentScale.y) > 1e-4f ? 1f / parentScale.y : 1f,
                    Mathf.Abs(parentScale.z) > 1e-4f ? 1f / parentScale.z : 1f);
            }

            (string prefabName, string socketId, Vector3 worldOffset)[] canonicalSpecs =
            {
                ("PF_Socket_StitchPoint",  "bedroom.stitch.fort_flap",    new Vector3(-4.0f, 0.0f,  0.0f)),
                ("PF_Socket_ThreadAnchor", "bedroom.thread.curtain_rod",  new Vector3(-4.0f, 3.5f,  2.5f)),
                ("PF_Socket_QuietPerch",   "bedroom.perch.window_sill",   new Vector3(-4.0f, 1.8f,  5.0f)),
                ("PF_Socket_Workshop",     "bedroom.workshop.desk_bench", new Vector3( 0.0f, 0.0f,  5.0f)),
                ("PF_Socket_LivingBase",   "bedroom.base.under_bed",      new Vector3( 4.0f, 0.0f,  0.0f)),
                ("PF_Socket_Sidequest",    "bedroom.sidequest.broken_toy",new Vector3( 4.0f, 0.0f,  4.0f)),
                ("PF_Socket_ZoneExit",     "bedroom.exit.south_door",     new Vector3( 0.0f, 0.0f, -5.0f)),
                ("PF_Socket_PlayArena",    "bedroom.arena.center_floor",  new Vector3( 0.0f, 0.0f,  0.0f)),
            };

            int spawned = 0;
            for (int i = 0; i < canonicalSpecs.Length; i++)
            {
                if (socketsRoot.transform.Find(canonicalSpecs[i].prefabName) != null) continue;

                string prefabPath = $"{PrefabsSocketsFolder}/{canonicalSpecs[i].prefabName}.prefab";
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (asset == null) continue;

                GameObject inst = PrefabUtility.InstantiatePrefab(asset) as GameObject;
                if (inst == null) continue;
                Undo.RegisterCreatedObjectUndo(inst, "Spawn Canonical ERD Socket");
                inst.transform.SetParent(socketsRoot.transform, worldPositionStays: false);
                inst.transform.position = parent.position + canonicalSpecs[i].worldOffset;

                SeamWorldSocketBase sock = inst.GetComponent<SeamWorldSocketBase>();
                if (sock != null)
                {
                    SerializedObject so = new SerializedObject(sock);
                    so.FindProperty("socketId").stringValue = canonicalSpecs[i].socketId;
                    so.FindProperty("houseZoneId").stringValue = "zone.bedroom";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                spawned++;
            }

            return spawned;
        }

        private static Texture TryGetTex(Material mat, string propName)
        {
            return mat != null && mat.HasProperty(propName) ? mat.GetTexture(propName) : null;
        }

        private static string SanitizeFolderName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "AdaptedPack";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == ' ' || Array.IndexOf(invalid, c) >= 0) sb.Append('_');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static void EnsureFolder(string unityFolderPath)
        {
            if (AssetDatabase.IsValidFolder(unityFolderPath)) return;
            string[] parts = unityFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static string FormatSummary(PackAdaptationResult res)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Wrapper: {(res.wrapperRoot != null ? res.wrapperRoot.name : "<none>")}");
            sb.AppendLine($"Renderers Updated: {res.renderersProcessed} | TactileEnvironment Variants Created: {res.materialsAdapted}");
            sb.AppendLine($"Canonical ERD Sockets Spawned: {res.socketsSpawned}");
            sb.AppendLine($"Collider Audit: Missing={res.missingColliderCount}, TallFloorProps(>0.25 UU)={res.tallFloorPropColliderCount}, NonConvexDynamic={res.nonConvexDynamicMeshCount}");
            for (int i = 0; i < res.colliderAuditFindings.Count; i++)
            {
                sb.AppendLine("  - " + res.colliderAuditFindings[i]);
            }
            return sb.ToString();
        }
    }
}
