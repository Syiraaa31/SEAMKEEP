using System;
using System.Collections.Generic;
using System.IO;
using BedroomDoll.Interactions;
using BedroomDoll.Player;
using BedroomDoll.Systems;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BedroomDoll.Editor
{
    /// <summary>
    /// Phase 4A one-click & standalone Editor workflow:
    /// 1. Safely cleans legacy SmokeTest assets via AssetDatabase (idempotent).
    /// 2. Configures URP HDR/SSAO/SRP Batcher, builds Bedroom_PostProcessProfile.asset, and generates
    ///    seamless procedural PBR textures + tactile URP materials via BedroomLookDevAssetGenerator.
    /// 3. Builds/syncs all 16 Bedroom modular Prefab Variants + CHAR_PlayerDoll Prefab Variant with PBR materials.
    /// 4. Assembles and saves Assets/_Project/Scenes/Bedroom_Blockout.unity (keeping Dev_Greybox.unity untouched)
    ///    as a cozy handcrafted miniature diorama with 3-Mood RoomMoodController (default Morning Sunbeam),
    ///    Global Post-Processing Volume, window sunbeam shafts, floating dust motes, wide exterior sky backdrop,
    ///    Syira's wall drawings, CHAR_PlayerDoll + DollProceduralAnimator + ThreadSpoolAnchor, all 10 GrappleAnchors,
    ///    baked NavMeshSurface, practical lamps, props, and items (without horror ShadowEntityAI).
    /// 5. Runs PipelineSelfCheck Phase 4A audit & captures all 5 high-res HDR look-dev PNGs.
    /// </summary>
    public static class BedroomBlockoutSceneMenu
    {
        private const string CombinedMenuPath = "Tools/Bedroom Doll/Phase 4A - Rebuild Cozy Bedroom & Run QA";
        private const string BuildSceneMenuPath = "Tools/Bedroom Doll/Build Cozy Bedroom Scene";

        private const string BedroomModelsFolder = "Assets/_Project/Art/Models/Bedroom";
        private const string PlayerDollFbxPath = "Assets/_Project/Art/Models/Characters/CHAR_PlayerDoll.fbx";
        private const string ScenesFolderPath = "Assets/_Project/Scenes";
        private const string BedroomScenePath = ScenesFolderPath + "/Bedroom_Blockout.unity";
        private const string BedroomNavMeshAssetPath = ScenesFolderPath + "/Bedroom_Blockout_NavMesh.asset";

        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string ConfigFolderPath = "Assets/_Project/ScriptableObjects";
        private const string MovementConfigPath = ConfigFolderPath + "/DefaultDollMovementConfig.asset";
        private const string SwingConfigPath = ConfigFolderPath + "/DefaultDollSwingConfig.asset";

        private const string EnvironmentRootName = "Bedroom_Environment";
        private const string PropsRootName = "Bedroom_Props";
        private const string ItemsRootName = "Bedroom_Items";
        private const string LightingRootName = "Bedroom_Lighting";
        private const string AtmosphereRootName = "Bedroom_Atmosphere";
        private const string WallDrawingsRootName = "Bedroom_WallDrawings";
        private const string PostProcessVolumeName = "Bedroom_PostProcessVolume";
        private const string PlayerRootName = "Player_Doll";
        private const string CameraRigName = "CM_ThirdPersonCamera";
        private const string GameSystemsRootName = "GameSystems";

        // Player spawns safely atop ENV_Desk beside LIGHT_DeskLamp, facing South-East into the sunlit room.
        public static readonly Vector3 PlayerSpawnPosition = new Vector3(-9.5f, 7.52f, 20.0f);
        public const float PlayerSpawnYawDegrees = 145f;

        private readonly struct PrefabPlacement
        {
            public readonly string InstanceName;
            public readonly string AssetName;
            public readonly string TargetGroup;
            public readonly Vector3 Position;
            public readonly float YawDegrees;

            public PrefabPlacement(string instanceName, string assetName, string targetGroup, Vector3 position, float yawDegrees)
            {
                InstanceName = instanceName;
                AssetName = assetName;
                TargetGroup = targetGroup;
                Position = position;
                YawDegrees = yawDegrees;
            }
        }

        private static readonly PrefabPlacement[] BedroomPlacements =
        {
            // Environment & Architecture
            new PrefabPlacement("ENV_RoomShell", "ENV_RoomShell", EnvironmentRootName, new Vector3(0.0f, 0.0f, 0.0f), 0.0f),
            new PrefabPlacement("ENV_Bed", "ENV_Bed", EnvironmentRootName, new Vector3(-9.5f, 0.0f, -4.5f), 90.0f),
            new PrefabPlacement("ENV_Nightstand", "ENV_Nightstand", EnvironmentRootName, new Vector3(-17.2f, 0.0f, 6.2f), 90.0f),
            new PrefabPlacement("ENV_Rug", "ENV_Rug", EnvironmentRootName, new Vector3(8.0f, 0.0f, -5.0f), 0.0f),
            new PrefabPlacement("ENV_Desk", "ENV_Desk", EnvironmentRootName, new Vector3(-10.4f, 0.0f, 20.8f), 180.0f),
            new PrefabPlacement("ENV_Chair", "ENV_Chair", EnvironmentRootName, new Vector3(-8.8f, 0.0f, 13.5f), 18.0f),
            new PrefabPlacement("ENV_Wardrobe", "ENV_Wardrobe", EnvironmentRootName, new Vector3(19.8f, 0.0f, 0.5f), -90.0f),
            new PrefabPlacement("ENV_Bookshelf", "ENV_Bookshelf", EnvironmentRootName, new Vector3(-10.5f, 0.0f, -22.5f), 0.0f),
            new PrefabPlacement("ENV_CurtainRod", "ENV_CurtainRod", EnvironmentRootName, new Vector3(0.0f, 14.65f, 24.9f), 180.0f),
            new PrefabPlacement("ENV_BookStack_Steps_Desk", "ENV_BookStack_Steps", EnvironmentRootName, new Vector3(-4.2f, 0.0f, 11.4f), -28.0f),
            new PrefabPlacement("ENV_BookStack_Steps_Shelf", "ENV_BookStack_Steps", EnvironmentRootName, new Vector3(-2.8f, 0.0f, -17.2f), 15.0f),

            // Practical Realtime Lamps
            new PrefabPlacement("LIGHT_DeskLamp", "LIGHT_DeskLamp", EnvironmentRootName, new Vector3(-15.2f, 7.5f, 19.6f), 135.0f),
            new PrefabPlacement("LIGHT_NightstandLamp", "LIGHT_NightstandLamp", EnvironmentRootName, new Vector3(-17.1f, 5.2f, 6.2f), 90.0f),

            // Noisy Physics Props (dynamic Rigidbodies with NavMeshModifier ignoreFromBuild = true)
            new PrefabPlacement("PROP_Noisy_Can_01", "PROP_Noisy_Can", PropsRootName, new Vector3(3.5f, 0.0f, 5.2f), 0.0f),
            new PrefabPlacement("PROP_Noisy_Can_02", "PROP_Noisy_Can", PropsRootName, new Vector3(-2.2f, 0.0f, -13.8f), 35.0f),
            new PrefabPlacement("PROP_Noisy_WoodBlock_01", "PROP_Noisy_WoodBlock", PropsRootName, new Vector3(3.6f, 0.0f, -13.2f), 28.0f),
            new PrefabPlacement("PROP_Noisy_WoodBlock_02", "PROP_Noisy_WoodBlock", PropsRootName, new Vector3(0.8f, 0.0f, 10.6f), -16.0f),
            new PrefabPlacement("PROP_Noisy_Marble_01", "PROP_Noisy_Marble", PropsRootName, new Vector3(8.4f, 0.0f, 3.8f), 0.0f),
            new PrefabPlacement("PROP_Noisy_Marble_02", "PROP_Noisy_Marble", PropsRootName, new Vector3(2.8f, 0.065f, -4.5f), 0.0f),

            // Collectible Pickups
            new PrefabPlacement("ITEM_Battery_LowRisk", "ITEM_BatteryPlaceholder", ItemsRootName, new Vector3(12.5f, 0.0f, -15.5f), 0.0f),
            new PrefabPlacement("ITEM_Battery_HighShelf", "ITEM_BatteryPlaceholder", ItemsRootName, new Vector3(-10.5f, 13.0f, -21.8f), 18.0f),
            new PrefabPlacement("ITEM_Battery_DeskCorner", "ITEM_BatteryPlaceholder", ItemsRootName, new Vector3(-5.5f, 7.5f, 20.2f), -30.0f)
        };

        [MenuItem(CombinedMenuPath, false, 40)]
        public static void RunFullPhase4AWorkflow()
        {
            if (!ConfirmCanSwitchActiveScene())
            {
                return;
            }

            List<string> buildErrors = new List<string>();
            List<string> buildWarnings = new List<string>();

            void HandleBuildLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    buildErrors.Add($"[Phase4A:{type}] {condition}");
                }
                else if (type == LogType.Warning)
                {
                    buildWarnings.Add($"[Phase4A:Warning] {condition}");
                }
            }

            Application.logMessageReceived += HandleBuildLog;
            try
            {
                // Step 1: Safe idempotent Unity-API cleanup of legacy SmokeTest paths.
                CleanSmokeTestAssets();

                // Step 2: Configure URP HDR/SSAO/SRP Batcher, PostProcessProfile, 1024x1024 PBR textures, detail normals & materials.
                BedroomLookDevAssetGenerator.LookDevAssets lookDev =
                    BedroomLookDevAssetGenerator.EnsureAllLookDevAssets(forceRegenerateTextures: true);

                // Step 3: Build/sync all 16 Bedroom Prefab Variants + CHAR_PlayerDoll Prefab Variant with PBR materials.
                BuildOrSyncBedroomPrefabs(lookDev.BedroomMaterials);
                BuildOrSyncPlayerDollPrefab(lookDev.DollMaterials);

                // Step 4: Build & save cozy Bedroom_Blockout.unity (keeping Dev_Greybox.unity untouched).
                BuildAndSaveCozyBedroomSceneInternal();
            }
            finally
            {
                Application.logMessageReceived -= HandleBuildLog;
            }

            // Step 5: Run Phase 4A Self-QA & capture all 5 high-res look-dev snapshots.
            PipelineSelfCheck.RunBedroomBlockoutSelfCheckAndCapture(
                priorConsoleErrors: buildErrors,
                priorConsoleWarnings: buildWarnings,
                buildOrSyncPrefabsFirst: false);
        }

        [MenuItem(BuildSceneMenuPath, false, 41)]
        public static void BuildCozyBedroomSceneMenu()
        {
            if (!ConfirmCanSwitchActiveScene())
            {
                return;
            }

            BedroomLookDevAssetGenerator.LookDevAssets lookDev =
                BedroomLookDevAssetGenerator.EnsureAllLookDevAssets(forceRegenerateTextures: true);
            BuildOrSyncBedroomPrefabs(lookDev.BedroomMaterials);
            BuildOrSyncPlayerDollPrefab(lookDev.DollMaterials);
            BuildAndSaveCozyBedroomSceneInternal();
        }

        public static int CleanSmokeTestAssets()
        {
            int deletedCount = 0;
            for (int i = 0; i < PipelineSelfCheck.LegacySmokeTestPaths.Length; i++)
            {
                string path = PipelineSelfCheck.LegacySmokeTestPaths[i];
                bool exists = AssetDatabase.IsValidFolder(path)
                    || AssetDatabase.LoadMainAssetAtPath(path) != null;

                if (!exists)
                {
                    continue;
                }

                if (AssetDatabase.DeleteAsset(path))
                {
                    deletedCount++;
                    Debug.Log($"[Phase 4A] Safely deleted legacy SmokeTest asset via AssetDatabase: '{path}'.");
                }
                else
                {
                    Debug.LogWarning($"[Phase 4A] AssetDatabase.DeleteAsset returned false for '{path}'.");
                }
            }

            if (deletedCount > 0)
            {
                AssetDatabase.Refresh();
            }

            return deletedCount;
        }

        public static void BuildOrSyncBedroomPrefabs(Dictionary<string, Material> bedroomMaterials)
        {
            List<string> fbxPaths = PipelineSelfCheck.FindFbxAssetsInFolder(BedroomModelsFolder);
            if (fbxPaths.Count == 0)
            {
                Debug.LogError($"[Phase 4A] No .fbx files found under '{BedroomModelsFolder}'.");
                return;
            }

            InvokeBlenderPrefabSyncForPaths(fbxPaths);

            for (int i = 0; i < fbxPaths.Count; i++)
            {
                string prefabPath = BlenderPipelineRules.GetTargetPrefabPath(fbxPaths[i]);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
                {
                    continue;
                }

                using (var editScope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
                {
                    ApplyMaterialsToHierarchy(editScope.prefabContentsRoot, bedroomMaterials, enforceLightDiffuserRules: true);
                }
            }

            AssetDatabase.SaveAssets();
        }

        public static void BuildOrSyncPlayerDollPrefab(Dictionary<string, Material> dollMaterials)
        {
            if (AssetDatabase.LoadMainAssetAtPath(PlayerDollFbxPath) == null)
            {
                AssetDatabase.ImportAsset(PlayerDollFbxPath, ImportAssetOptions.ForceSynchronousImport);
            }

            if (AssetDatabase.LoadMainAssetAtPath(PlayerDollFbxPath) == null)
            {
                Debug.LogError($"[Phase 4A] Missing hero doll FBX at '{PlayerDollFbxPath}'. Run Tools/Blender/build_player_doll.py first.");
                return;
            }

            if (AssetImporter.GetAtPath(PlayerDollFbxPath) is ModelImporter importer)
            {
                BlenderPipelineRules.ApplyModelImportDefaults(importer, PlayerDollFbxPath);
                importer.SaveAndReimport();
            }

            string dollPrefabPath = BlenderPipelineRules.GetTargetPrefabPath(PlayerDollFbxPath);
            // Refresh CHAR_PlayerDoll Prefab Variant cleanly from CHAR_PlayerDoll.fbx so hierarchy changes
            // (e.g., 1-bone -> 2-bone joints) leave zero orphaned property overrides while preserving GUID.
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerDollFbxPath);
            BlenderPipelineRules.EnsureAssetFolder(
                BlenderPipelineRules.NormalizeAssetPath(Path.GetDirectoryName(dollPrefabPath)));

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            GameObject staged = null;
            try
            {
                staged = PrefabUtility.InstantiatePrefab(fbxAsset, previewScene) as GameObject;
                if (staged != null)
                {
                    staged.name = Path.GetFileNameWithoutExtension(dollPrefabPath);
                    BlenderPipelineRules.ApplyRulesToHierarchy(staged, isNewPrefab: true);
                    PrefabUtility.SaveAsPrefabAsset(staged, dollPrefabPath, out bool savedOk);
                    if (!savedOk)
                    {
                        Debug.LogError($"[Phase 4A] Failed to rebuild CHAR_PlayerDoll Prefab Variant at '{dollPrefabPath}'.");
                    }
                }
            }
            finally
            {
                if (staged != null)
                {
                    UnityEngine.Object.DestroyImmediate(staged);
                }

                EditorSceneManager.ClosePreviewScene(previewScene);
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(dollPrefabPath) == null)
            {
                Debug.LogError($"[Phase 4A] Failed to create CHAR_PlayerDoll Prefab Variant at '{dollPrefabPath}'.");
                return;
            }

            using (var editScope = new PrefabUtility.EditPrefabContentsScope(dollPrefabPath))
            {
                GameObject root = editScope.prefabContentsRoot;
                // Double-guarantee zero static flags & zero colliders on character prefab hierarchy.
                Transform[] nodes = root.GetComponentsInChildren<Transform>(includeInactive: true);
                for (int i = 0; i < nodes.Length; i++)
                {
                    GameObjectUtility.SetStaticEditorFlags(nodes[i].gameObject, 0);
                    Collider[] cols = nodes[i].GetComponents<Collider>();
                    for (int c = 0; c < cols.Length; c++)
                    {
                        UnityEngine.Object.DestroyImmediate(cols[c]);
                    }
                }

                ApplyMaterialsToHierarchy(root, dollMaterials, enforceLightDiffuserRules: false);
            }

            AssetDatabase.SaveAssets();
        }

        private static void InvokeBlenderPrefabSyncForPaths(IReadOnlyList<string> fbxPaths)
        {
            UnityEngine.Object[] previousSelection = Selection.objects;
            try
            {
                List<UnityEngine.Object> fbxObjects = new List<UnityEngine.Object>(fbxPaths.Count);
                for (int i = 0; i < fbxPaths.Count; i++)
                {
                    UnityEngine.Object mainAsset = AssetDatabase.LoadMainAssetAtPath(fbxPaths[i]);
                    if (mainAsset != null)
                    {
                        fbxObjects.Add(mainAsset);
                    }
                }

                Selection.objects = fbxObjects.ToArray();
                if (BlenderFbxPrefabMenu.ValidateBuildOrSyncSelectedFromTools())
                {
                    BlenderFbxPrefabMenu.BuildOrSyncSelectedFromTools();
                }
                else
                {
                    Debug.LogError("[Phase 4A] BlenderFbxPrefabMenu failed to validate FBX selection.");
                }
            }
            finally
            {
                Selection.objects = previousSelection;
            }
        }

        private static void ApplyMaterialsToHierarchy(
            GameObject root,
            Dictionary<string, Material> materials,
            bool enforceLightDiffuserRules)
        {
            bool isLightPrefab = enforceLightDiffuserRules
                && BlenderPipelineRules.DetectPrefix(root.name) == BlenderAssetPrefix.Light;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(includeInactive: true);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || BlenderPipelineRules.IsColliderProxyName(r.name))
                {
                    continue;
                }

                if (isLightPrefab)
                {
                    if (r.transform == root.transform)
                    {
                        r.shadowCastingMode = ShadowCastingMode.On;
                    }
                    else if (IsDiffuserName(r.name))
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }

                if (string.Equals(r.name, "Bulb_Lit", StringComparison.OrdinalIgnoreCase)
                    && materials.TryGetValue("Mat_Bulb_Lit", out Material bulbLitMat))
                {
                    r.sharedMaterial = bulbLitMat;
                    continue;
                }

                if (string.Equals(r.name, "Bulb_Unlit", StringComparison.OrdinalIgnoreCase)
                    && materials.TryGetValue("Mat_Bulb_Unlit", out Material bulbUnlitMat))
                {
                    r.sharedMaterial = bulbUnlitMat;
                    continue;
                }

                if (string.Equals(r.name, "LampShade", StringComparison.OrdinalIgnoreCase))
                {
                    if (materials.TryGetValue("Mat_LampShade_Lit", out Material shadeLitMat))
                    {
                        r.sharedMaterial = shadeLitMat;
                    }

                    continue;
                }

                Material[] currentMats = r.sharedMaterials;
                if (currentMats == null || currentMats.Length == 0)
                {
                    continue;
                }

                bool anyChanged = false;
                Material[] updatedMats = new Material[currentMats.Length];
                for (int m = 0; m < currentMats.Length; m++)
                {
                    Material src = currentMats[m];
                    updatedMats[m] = src;

                    if (src == null)
                    {
                        continue;
                    }

                    string key = NormalizeMaterialLookupKey(src.name);
                    if (materials.TryGetValue(key, out Material replacement) && replacement != null && replacement != src)
                    {
                        updatedMats[m] = replacement;
                        anyChanged = true;
                    }
                }

                if (anyChanged)
                {
                    r.sharedMaterials = updatedMats;
                }
            }

            if (isLightPrefab && root.TryGetComponent(out LampSwitchInteractable lampSwitch))
            {
                WireLampShadeMaterials(lampSwitch, root.transform, materials);
            }
        }

        private static void WireLampShadeMaterials(
            LampSwitchInteractable lampSwitch,
            Transform lampRoot,
            Dictionary<string, Material> materials)
        {
            Transform shadeTransform = FindChildRecursive(lampRoot, "LampShade");
            Renderer shadeRenderer = shadeTransform != null ? shadeTransform.GetComponent<Renderer>() : null;
            materials.TryGetValue("Mat_LampShade_Lit", out Material shadeLitMat);
            materials.TryGetValue("Mat_LampShade_Unlit", out Material shadeUnlitMat);

            SerializedObject lampSo = new SerializedObject(lampSwitch);
            bool modified = false;

            SerializedProperty shadeRendererProp = lampSo.FindProperty("shadeRenderer");
            if (shadeRendererProp != null && shadeRenderer != null && shadeRendererProp.objectReferenceValue != shadeRenderer)
            {
                shadeRendererProp.objectReferenceValue = shadeRenderer;
                modified = true;
            }

            SerializedProperty shadeLitProp = lampSo.FindProperty("shadeLitMaterial");
            if (shadeLitProp != null && shadeLitMat != null && shadeLitProp.objectReferenceValue != shadeLitMat)
            {
                shadeLitProp.objectReferenceValue = shadeLitMat;
                modified = true;
            }

            SerializedProperty shadeUnlitProp = lampSo.FindProperty("shadeUnlitMaterial");
            if (shadeUnlitProp != null && shadeUnlitMat != null && shadeUnlitProp.objectReferenceValue != shadeUnlitMat)
            {
                shadeUnlitProp.objectReferenceValue = shadeUnlitMat;
                modified = true;
            }

            SerializedProperty startLitProp = lampSo.FindProperty("startLit");
            bool isStartLit = startLitProp == null || startLitProp.boolValue;

            if (modified)
            {
                lampSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (shadeRenderer != null)
            {
                Material initialMat = isStartLit ? shadeLitMat : shadeUnlitMat;
                if (initialMat != null)
                {
                    shadeRenderer.sharedMaterial = initialMat;
                }
            }
        }

        // =========================================================================
        // Step 4: Assemble & Save Cozy Bedroom_Blockout.unity
        // =========================================================================

        private static void BuildAndSaveCozyBedroomSceneInternal()
        {
            string dollPrefabPath = BlenderPipelineRules.GetTargetPrefabPath(PlayerDollFbxPath);
            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(InputActionsPath))
                || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(MovementConfigPath))
                || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(SwingConfigPath))
                || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(dollPrefabPath)))
            {
                Debug.LogError(
                    "[Phase 4A] Missing required assets (InputSystem_Actions, DefaultDollMovementConfig, " +
                    $"DefaultDollSwingConfig, or '{dollPrefabPath}').");
                return;
            }

            Scene bedroomScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Root scene groups
            GameObject envRoot = new GameObject(EnvironmentRootName);
            GameObject propsRoot = new GameObject(PropsRootName);
            GameObject itemsRoot = new GameObject(ItemsRootName);

            Dictionary<string, Transform> groupMap = new Dictionary<string, Transform>(StringComparer.Ordinal)
            {
                { EnvironmentRootName, envRoot.transform },
                { PropsRootName, propsRoot.transform },
                { ItemsRootName, itemsRoot.transform }
            };

            LampSwitchInteractable deskLamp = null;
            LampSwitchInteractable nightstandLamp = null;

            for (int i = 0; i < BedroomPlacements.Length; i++)
            {
                PrefabPlacement p = BedroomPlacements[i];
                string fbxPath = $"{BedroomModelsFolder}/{p.AssetName}.fbx";
                string prefabPath = BlenderPipelineRules.GetTargetPrefabPath(fbxPath);
                GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

                if (prefabAsset == null)
                {
                    Debug.LogError($"[Phase 4A] Missing Bedroom prefab '{prefabPath}' for placement '{p.InstanceName}'.");
                    continue;
                }

                GameObject instance = PrefabUtility.InstantiatePrefab(prefabAsset, bedroomScene) as GameObject;
                if (instance == null)
                {
                    Debug.LogError($"[Phase 4A] Failed to instantiate '{prefabPath}'.");
                    continue;
                }

                instance.name = p.InstanceName;
                if (groupMap.TryGetValue(p.TargetGroup, out Transform parentGroup))
                {
                    instance.transform.SetParent(parentGroup, false);
                }

                instance.transform.position = p.Position;
                instance.transform.rotation = Quaternion.Euler(0f, p.YawDegrees, 0f);
                instance.transform.localScale = Vector3.one;

                if (string.Equals(p.InstanceName, "LIGHT_DeskLamp", StringComparison.Ordinal))
                {
                    deskLamp = instance.GetComponent<LampSwitchInteractable>();
                }
                else if (string.Equals(p.InstanceName, "LIGHT_NightstandLamp", StringComparison.Ordinal))
                {
                    nightstandLamp = instance.GetComponent<LampSwitchInteractable>();
                }
            }

            // Practical lamps: cozy warm amber Point Lights (total shadow-casting lights <= 3 across all moods!).
            ConfigureSceneLamp(
                deskLamp,
                startLit: true,
                range: 11.5f,
                intensity: 10.0f,
                color: new Color(1.00f, 0.85f, 0.58f));

            ConfigureSceneLamp(
                nightstandLamp,
                startLit: false,
                range: 13.0f,
                intensity: 24.0f,
                color: new Color(1.00f, 0.82f, 0.54f));

            EnsureNoisyPropsExcludedFromNavMesh(propsRoot);
            BakeBedroomNavMesh(envRoot);

            // Reload asset references cleanly AFTER NewScene & NavMesh SaveAssets().
            InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            InputActionReference lookActionRef = FindInputActionReference(InputActionsPath, "Player", "Look");
            DollMovementConfig movementConfig = AssetDatabase.LoadAssetAtPath<DollMovementConfig>(MovementConfigPath);
            DollSwingConfig swingConfig = AssetDatabase.LoadAssetAtPath<DollSwingConfig>(SwingConfigPath);
            GameObject dollPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(dollPrefabPath);
            BedroomLookDevAssetGenerator.LookDevAssets lookDev =
                BedroomLookDevAssetGenerator.EnsureAllLookDevAssets(forceRegenerateTextures: true);

            if (inputActions == null || lookActionRef == null || movementConfig == null || swingConfig == null || dollPrefab == null)
            {
                Debug.LogError("[Phase 4A] Failed to load required runtime assets after NewScene.");
                return;
            }

            // Lighting + Global Volume + Atmosphere (Sky Backdrop, Sunbeams, Dust Motes) + Syira's Wall Drawings.
            Light mainDirLight = BuildMainDirectionalLight();
            BuildGlobalPostProcessVolume(lookDev.PostProcessProfile);
            BuildAtmosphereAndWindowView(
                lookDev,
                out Renderer skyBackdropRenderer,
                out Transform sunbeamPivot,
                out Renderer[] sunbeamRenderers,
                out ParticleSystem dustMotes,
                out Renderer dustMotesRenderer);
            BuildSyiraWallDrawings(lookDev);

            // Main Camera (HDR + Post-Processing + SMAA High) + Player_Doll (CHAR_PlayerDoll + DollProceduralAnimator + ThreadSpoolAnchor).
            Camera mainCamera = CreateMainCameraWithBrain();
            GameObject playerRoot = BuildPlayerDollWithStylizedCharacter(
                bedroomScene,
                dollPrefab,
                lookDev.GrappleThreadMaterial,
                movementConfig,
                swingConfig,
                inputActions,
                mainCamera.transform,
                out Transform cameraTarget,
                out DollInputReader inputReader,
                out DollSwingController swingController,
                out PlayerInteractor playerInteractor);

            // GameSystems: 3-Mood RoomMoodController (default Morning Sunbeam!) + Cozy DebugHudOverlay (no horror AI/SleepMeter).
            GameObject systemsRoot = BuildCozyGameSystems(
                mainDirLight,
                deskLamp,
                nightstandLamp,
                skyBackdropRenderer,
                lookDev.SkyMorningTexture,
                lookDev.SkyGoldenTexture,
                lookDev.SkyNightTexture,
                sunbeamPivot,
                sunbeamRenderers,
                dustMotes,
                dustMotesRenderer,
                swingController,
                playerInteractor,
                playerRoot.transform,
                out RoomMoodController moodController);

            // Apply Morning Sunbeam immediately so the saved scene opens crisp & sunlit.
            moodController.ApplyMoodImmediate(RoomMood.MorningSunbeam);

            // Cinemachine 3.1.8 Orbital Camera Rig
            CinemachineInputAxisController axisController = BuildCinemachineRig(cameraTarget, lookActionRef);
            WireCameraInputController(inputReader, axisController);

            BlenderPipelineRules.EnsureAssetFolder(ScenesFolderPath);
            EditorSceneManager.MarkSceneDirty(bedroomScene);
            bool saved = EditorSceneManager.SaveScene(bedroomScene, BedroomScenePath);
            if (!saved)
            {
                Debug.LogError($"[Phase 4A] Failed to save scene at '{BedroomScenePath}'.");
                return;
            }

            AssetDatabase.SaveAssets();
            Selection.activeGameObject = playerRoot;

            Debug.Log(
                $"[Phase 4A] Rebuilt Cozy Showcase '{BedroomScenePath}' (Morning Sunbeam default, CHAR_PlayerDoll mounted, " +
                "3-Mood RoomMoodController, Global PostProcess Volume, PBR textures, sunbeams, dust motes, exterior sky & wall drawings).",
                systemsRoot);
        }

        private static Light BuildMainDirectionalLight()
        {
            GameObject lightingRoot = new GameObject(LightingRootName);
            GameObject sunGo = new GameObject("DirectionalLight_SunMoon");
            sunGo.transform.SetParent(lightingRoot.transform, false);
            sunGo.transform.position = new Vector3(0f, 22f, 32f);
            sunGo.transform.rotation = Quaternion.Euler(34f, 162f, 0f);

            Light dirLight = sunGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1.00f, 0.95f, 0.82f);
            dirLight.intensity = 2.25f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.72f;
            dirLight.shadowBias = 0.025f;
            dirLight.shadowNormalBias = 0.18f;
            dirLight.lightmapBakeType = LightmapBakeType.Realtime;

            RenderSettings.sun = dirLight;
            return dirLight;
        }

        private static void BuildGlobalPostProcessVolume(VolumeProfile profile)
        {
            GameObject volGo = new GameObject(PostProcessVolumeName);
            volGo.layer = 0; // Default layer (included in MainCamera volumeLayerMask)

            Volume volume = volGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);
        }

        private static void BuildAtmosphereAndWindowView(
            BedroomLookDevAssetGenerator.LookDevAssets lookDev,
            out Renderer skyBackdropRenderer,
            out Transform sunbeamPivot,
            out Renderer[] sunbeamRenderers,
            out ParticleSystem dustMotes,
            out Renderer dustMotesRenderer)
        {
            GameObject atmoRoot = new GameObject(AtmosphereRootName);

            // 1. Wide Exterior Window Sky Backdrop outside North Window (Z > 27, 68x44 UU so edges are NEVER visible from any corner!).
            // Unity PrimitiveType.Quad faces -Z by default -> looks cleanly inward through the North window!
            GameObject skyQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            skyQuad.name = "ENV_ExteriorSkyBackdrop";
            UnityEngine.Object.DestroyImmediate(skyQuad.GetComponent<Collider>());
            skyQuad.transform.SetParent(atmoRoot.transform, false);
            skyQuad.transform.position = new Vector3(0f, 13.0f, 34.0f);
            skyQuad.transform.rotation = Quaternion.identity;
            skyQuad.transform.localScale = new Vector3(68f, 44f, 1f);

            skyBackdropRenderer = skyQuad.GetComponent<Renderer>();
            skyBackdropRenderer.sharedMaterial = lookDev.SkyBackdropMaterial;
            skyBackdropRenderer.shadowCastingMode = ShadowCastingMode.Off;
            skyBackdropRenderer.receiveShadows = false;

            // 2. Soft Stylized Volumetric Window Sunbeam Shafts (soft 4-edge alpha fade, double-sided additive, zero shadows).
            GameObject pivotGo = new GameObject("VFX_WindowSunbeams");
            pivotGo.transform.SetParent(atmoRoot.transform, false);
            pivotGo.transform.position = new Vector3(0f, 11.4f, 24.4f);
            pivotGo.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
            sunbeamPivot = pivotGo.transform;

            // 3 softly staggered shafts aligned with the 3 North window muntin bays (X = -5.4, 0, +5.4)
            Vector3[] shaftLocalPos =
            {
                new Vector3(-5.0f, -5.0f, -8.5f),
                new Vector3(0.0f, -5.2f, -9.2f),
                new Vector3(5.0f, -5.0f, -8.5f)
            };
            Vector3[] shaftScales =
            {
                new Vector3(6.2f, 21.5f, 1f),
                new Vector3(7.4f, 23.0f, 1f),
                new Vector3(6.2f, 21.5f, 1f)
            };
            float[] shaftYaws = { 16f, -4f, -18f };

            sunbeamRenderers = new Renderer[shaftLocalPos.Length];
            for (int i = 0; i < shaftLocalPos.Length; i++)
            {
                GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Quad);
                shaft.name = $"Sunbeam_Shaft_{i + 1:00}";
                UnityEngine.Object.DestroyImmediate(shaft.GetComponent<Collider>());
                shaft.transform.SetParent(sunbeamPivot, false);
                shaft.transform.localPosition = shaftLocalPos[i];
                shaft.transform.localRotation = Quaternion.Euler(56f, shaftYaws[i], 0f);
                shaft.transform.localScale = shaftScales[i];

                Renderer r = shaft.GetComponent<Renderer>();
                r.sharedMaterial = lookDev.SunbeamMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                sunbeamRenderers[i] = r;
            }

            // 3. Floating Golden Dust Motes ParticleSystem drifting gently through the North window sunbeam volume.
            GameObject motesGo = new GameObject("VFX_DustMotes");
            motesGo.transform.SetParent(atmoRoot.transform, false);
            motesGo.transform.position = new Vector3(-0.5f, 7.6f, 13.5f);

            dustMotes = motesGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = dustMotes.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.19f);
            main.startColor = new Color(1.00f, 0.94f, 0.72f, 0.76f);
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = dustMotes.emission;
            emission.enabled = true;
            emission.rateOverTime = 18f;

            ParticleSystem.ShapeModule shape = dustMotes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(19f, 11.5f, 20f);

            ParticleSystem.VelocityOverLifetimeModule vel = dustMotes.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.12f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.04f, 0.09f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.14f, 0.04f);

            ParticleSystem.NoiseModule noise = dustMotes.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;

            ParticleSystem.ColorOverLifetimeModule colOverLife = dustMotes.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient fadeGrad = new Gradient();
            fadeGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.18f),
                    new GradientAlphaKey(1f, 0.80f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(fadeGrad);

            ParticleSystemRenderer psRenderer = motesGo.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.sharedMaterial = lookDev.DustMoteMaterial;
            psRenderer.shadowCastingMode = ShadowCastingMode.Off;
            psRenderer.receiveShadows = false;
            dustMotesRenderer = psRenderer;
        }

        private static void BuildSyiraWallDrawings(BedroomLookDevAssetGenerator.LookDevAssets lookDev)
        {
            if (lookDev.WallDrawingMaterials == null || lookDev.WallDrawingMaterials.Length == 0)
            {
                return;
            }

            GameObject drawingsRoot = new GameObject(WallDrawingsRootName);

            // Unity Quad front normal points -Z.
            // - North wall (Z = +25) facing inward (-Z): yaw = 0 deg
            // - West wall (X = -20) facing inward (+X): yaw = -90 deg
            var specs = new[]
            {
                (
                    name: "PROP_Drawing_RainbowDoll",
                    matIdx: 2,
                    pos: new Vector3(-13.6f, 12.2f, 24.94f),
                    euler: new Vector3(0f, 0f, 3.2f),
                    scale: new Vector3(3.4f, 4.25f, 1f)
                ),
                (
                    name: "PROP_Drawing_SunnyHouse",
                    matIdx: 0,
                    pos: new Vector3(13.2f, 12.4f, 24.94f),
                    euler: new Vector3(0f, 0f, -3.8f),
                    scale: new Vector3(3.6f, 4.5f, 1f)
                ),
                (
                    name: "PROP_Drawing_StarryMoon",
                    matIdx: 1,
                    pos: new Vector3(-19.94f, 11.6f, 6.4f),
                    euler: new Vector3(0f, -90f, 2.4f),
                    scale: new Vector3(3.3f, 4.1f, 1f)
                )
            };

            for (int i = 0; i < specs.Length; i++)
            {
                var spec = specs[i];
                Material mat = lookDev.WallDrawingMaterials[spec.matIdx % lookDev.WallDrawingMaterials.Length];

                GameObject paper = GameObject.CreatePrimitive(PrimitiveType.Quad);
                paper.name = spec.name;
                UnityEngine.Object.DestroyImmediate(paper.GetComponent<Collider>());
                paper.transform.SetParent(drawingsRoot.transform, false);
                paper.transform.position = spec.pos;
                paper.transform.rotation = Quaternion.Euler(spec.euler);
                paper.transform.localScale = spec.scale;

                Renderer r = paper.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;

                // Tiny cute pushpin holding the sketchbook page to the wall
                GameObject pin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pin.name = "PushPin";
                UnityEngine.Object.DestroyImmediate(pin.GetComponent<Collider>());
                pin.transform.SetParent(paper.transform, false);
                pin.transform.localPosition = new Vector3(0f, 0.44f, -0.025f);
                pin.transform.localScale = new Vector3(0.055f, 0.044f, 0.055f);
                Renderer pinR = pin.GetComponent<Renderer>();
                pinR.sharedMaterial = lookDev.PaperPinMaterial;
                pinR.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void ConfigureSceneLamp(
            LampSwitchInteractable lamp,
            bool startLit,
            float range,
            float intensity,
            Color color)
        {
            if (lamp == null)
            {
                return;
            }

            Light childLight = lamp.GetComponentInChildren<Light>(includeInactive: true);
            if (childLight != null)
            {
                childLight.type = LightType.Point;
                childLight.range = range;
                childLight.intensity = intensity;
                childLight.color = color;
                childLight.shadows = LightShadows.Soft;
                childLight.shadowBias = 0.04f;
                childLight.shadowNormalBias = 0.25f;
                childLight.lightmapBakeType = LightmapBakeType.Realtime;
                childLight.enabled = startLit;
                EditorUtility.SetDirty(childLight);
            }

            SerializedObject lampSo = new SerializedObject(lamp);
            SerializedProperty startLitProp = lampSo.FindProperty("startLit");
            if (startLitProp != null)
            {
                startLitProp.boolValue = startLit;
            }

            SerializedProperty targetLightProp = lampSo.FindProperty("targetLight");
            if (targetLightProp != null && childLight != null)
            {
                targetLightProp.objectReferenceValue = childLight;
            }

            lampSo.ApplyModifiedPropertiesWithoutUndo();

            Transform bulbLit = FindChildRecursive(lamp.transform, "Bulb_Lit");
            Transform bulbUnlit = FindChildRecursive(lamp.transform, "Bulb_Unlit");
            if (bulbLit != null) bulbLit.gameObject.SetActive(startLit);
            if (bulbUnlit != null) bulbUnlit.gameObject.SetActive(!startLit);

            lamp.SetLit(startLit);
            EditorUtility.SetDirty(lamp);
        }

        private static void EnsureNoisyPropsExcludedFromNavMesh(GameObject propsRoot)
        {
            NoisyProp[] noisyProps = propsRoot.GetComponentsInChildren<NoisyProp>(includeInactive: true);
            for (int i = 0; i < noisyProps.Length; i++)
            {
                GameObject propGo = noisyProps[i].gameObject;
                NavMeshModifier modifier = propGo.GetComponent<NavMeshModifier>();
                if (modifier == null)
                {
                    modifier = propGo.AddComponent<NavMeshModifier>();
                }

                modifier.ignoreFromBuild = true;
                modifier.applyToChildren = true;
                EditorUtility.SetDirty(modifier);
            }
        }

        private static void BakeBedroomNavMesh(GameObject envRoot)
        {
            NavMeshSurface surface = envRoot.GetComponent<NavMeshSurface>();
            if (surface == null)
            {
                surface = envRoot.AddComponent<NavMeshSurface>();
            }

            surface.RemoveData();
            surface.agentTypeID = 0;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            surface.defaultArea = 0;
            surface.ignoreNavMeshAgent = true;
            surface.ignoreNavMeshObstacle = true;

            SerializedObject preBakeSo = new SerializedObject(surface);
            SerializedProperty generateLinksProp = preBakeSo.FindProperty("m_GenerateLinks");
            if (generateLinksProp != null)
            {
                generateLinksProp.boolValue = false;
            }

            preBakeSo.ApplyModifiedPropertiesWithoutUndo();

            Physics.SyncTransforms();

            BlenderPipelineRules.EnsureAssetFolder(ScenesFolderPath);
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(BedroomNavMeshAssetPath) != null)
            {
                AssetDatabase.DeleteAsset(BedroomNavMeshAssetPath);
            }

            surface.BuildNavMesh();

            NavMeshData builtData = surface.navMeshData;
            if (builtData == null)
            {
                Debug.LogError("[Phase 4A] NavMeshSurface.BuildNavMesh() failed to produce NavMeshData.", surface);
                return;
            }

            builtData.name = Path.GetFileNameWithoutExtension(BedroomNavMeshAssetPath);
            surface.RemoveData();

            AssetDatabase.CreateAsset(builtData, BedroomNavMeshAssetPath);
            AssetDatabase.SaveAssets();

            NavMeshData persistedData = AssetDatabase.LoadAssetAtPath<NavMeshData>(BedroomNavMeshAssetPath);
            surface.navMeshData = persistedData;

            SerializedObject postBakeSo = new SerializedObject(surface);
            postBakeSo.FindProperty("m_NavMeshData").objectReferenceValue = persistedData;
            postBakeSo.ApplyModifiedPropertiesWithoutUndo();

            surface.AddData();
            EditorUtility.SetDirty(surface);
        }

        private static Camera CreateMainCameraWithBrain()
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.20f, 0.28f, 1f);
            cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            cam.allowHDR = true;
            cam.allowMSAA = false;

            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();
            return cam;
        }

        private static GameObject BuildPlayerDollWithStylizedCharacter(
            Scene bedroomScene,
            GameObject dollPrefab,
            Material grappleThreadMat,
            DollMovementConfig config,
            DollSwingConfig swingConfig,
            InputActionAsset inputActions,
            Transform mainCameraTransform,
            out Transform cameraTarget,
            out DollInputReader inputReader,
            out DollSwingController swingController,
            out PlayerInteractor playerInteractor)
        {
            GameObject playerRoot = new GameObject(PlayerRootName);
            playerRoot.tag = "Player";
            playerRoot.transform.position = PlayerSpawnPosition;
            playerRoot.transform.rotation = Quaternion.Euler(0f, PlayerSpawnYawDegrees, 0f);

            CharacterController cc = playerRoot.AddComponent<CharacterController>();
            cc.height = config.StandingHeight;
            cc.radius = config.ControllerRadius;
            cc.center = new Vector3(0f, config.StandingHeight * 0.5f, 0f);
            cc.skinWidth = config.SkinWidth;
            cc.stepOffset = config.StepOffset;
            cc.slopeLimit = config.SlopeLimit;

            GameObject visualPivot = new GameObject("Visual");
            visualPivot.transform.SetParent(playerRoot.transform, false);
            visualPivot.transform.localPosition = Vector3.zero;
            visualPivot.transform.localRotation = Quaternion.identity;
            visualPivot.transform.localScale = Vector3.one;

            // Mount stylized handcrafted CHAR_PlayerDoll Prefab Variant cleanly at Visual origin (feet flush at Y = 0).
            GameObject dollInstance = PrefabUtility.InstantiatePrefab(dollPrefab, bedroomScene) as GameObject;
            if (dollInstance == null)
            {
                Debug.LogError("[Phase 4A] Failed to instantiate CHAR_PlayerDoll prefab under Player_Doll.");
                dollInstance = new GameObject("CHAR_PlayerDoll");
            }

            dollInstance.name = "CHAR_PlayerDoll";
            dollInstance.transform.SetParent(visualPivot.transform, false);
            dollInstance.transform.localPosition = Vector3.zero;
            dollInstance.transform.localRotation = Quaternion.identity;
            dollInstance.transform.localScale = Vector3.one;

            // Locate 2-bone articulated joints + BeaniePomPom + 2-segment scarf + ThreadSpoolAnchor on CHAR_PlayerDoll.
            Transform hips = FindChildRecursive(dollInstance.transform, "Hips");
            Transform torso = FindChildRecursive(dollInstance.transform, "Torso");
            Transform head = FindChildRecursive(dollInstance.transform, "Head");
            Transform beaniePomPom = FindChildRecursive(dollInstance.transform, "BeaniePomPom");
            Transform upperArmL = FindChildRecursive(dollInstance.transform, "UpperArm_L");
            Transform lowerArmL = FindChildRecursive(dollInstance.transform, "LowerArm_L");
            Transform upperArmR = FindChildRecursive(dollInstance.transform, "UpperArm_R");
            Transform lowerArmR = FindChildRecursive(dollInstance.transform, "LowerArm_R");
            Transform upperLegL = FindChildRecursive(dollInstance.transform, "UpperLeg_L");
            Transform lowerLegL = FindChildRecursive(dollInstance.transform, "LowerLeg_L");
            Transform upperLegR = FindChildRecursive(dollInstance.transform, "UpperLeg_R");
            Transform lowerLegR = FindChildRecursive(dollInstance.transform, "LowerLeg_R");
            Transform scarfTail01 = FindChildRecursive(dollInstance.transform, "ScarfTail_01");
            Transform scarfTail02 = FindChildRecursive(dollInstance.transform, "ScarfTail_02");
            Transform spoolAnchor = FindChildRecursive(dollInstance.transform, "ThreadSpoolAnchor");

            GameObject camTargetGo = new GameObject("CameraTarget");
            camTargetGo.transform.SetParent(playerRoot.transform, false);
            camTargetGo.transform.localPosition = new Vector3(0f, config.StandingCameraTargetHeight, 0f);
            cameraTarget = camTargetGo.transform;

            // Dedicated LineRenderer host wired directly to CHAR_PlayerDoll's back ThreadSpoolAnchor!
            GameObject threadLineGo = new GameObject("ThreadLineRenderer");
            threadLineGo.transform.SetParent(playerRoot.transform, false);
            threadLineGo.transform.localPosition = Vector3.zero;

            LineRenderer threadLine = threadLineGo.AddComponent<LineRenderer>();
            threadLine.useWorldSpace = true;
            threadLine.positionCount = 12;
            threadLine.startWidth = 0.042f;
            threadLine.endWidth = 0.028f;
            threadLine.numCapVertices = 4;
            threadLine.numCornerVertices = 4;
            threadLine.shadowCastingMode = ShadowCastingMode.Off;
            threadLine.receiveShadows = false;
            if (grappleThreadMat != null)
            {
                threadLine.sharedMaterial = grappleThreadMat;
            }

            threadLine.enabled = false;

            inputReader = playerRoot.AddComponent<DollInputReader>();
            SerializedObject inputSo = new SerializedObject(inputReader);
            SetRequiredObjectReference(inputSo, "inputActions", inputActions, "Player_Doll/DollInputReader");
            SetRequiredBool(inputSo, "crouchToggle", true, "Player_Doll/DollInputReader");
            SetRequiredBool(inputSo, "lockCursorOnPlay", true, "Player_Doll/DollInputReader");
            inputSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(inputReader);

            DollMotor motor = playerRoot.AddComponent<DollMotor>();
            swingController = playerRoot.AddComponent<DollSwingController>();
            DollThreadVisual threadVisual = playerRoot.AddComponent<DollThreadVisual>();
            playerInteractor = playerRoot.AddComponent<PlayerInteractor>();
            DollProceduralAnimator proceduralAnimator = playerRoot.AddComponent<DollProceduralAnimator>();

            SerializedObject swingSo = new SerializedObject(swingController);
            SetRequiredObjectReference(swingSo, "config", swingConfig, "Player_Doll/DollSwingController");
            SetRequiredObjectReference(swingSo, "inputReader", inputReader, "Player_Doll/DollSwingController");
            SetRequiredObjectReference(swingSo, "motor", motor, "Player_Doll/DollSwingController");
            SetRequiredObjectReference(swingSo, "cameraTransform", mainCameraTransform, "Player_Doll/DollSwingController");
            swingSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(swingController);

            SerializedObject motorSo = new SerializedObject(motor);
            SetRequiredObjectReference(motorSo, "config", config, "Player_Doll/DollMotor");
            SetRequiredObjectReference(motorSo, "inputReader", inputReader, "Player_Doll/DollMotor");
            SetRequiredObjectReference(motorSo, "swingController", swingController, "Player_Doll/DollMotor");
            SetRequiredObjectReference(motorSo, "visualRoot", visualPivot.transform, "Player_Doll/DollMotor");
            SetRequiredBool(motorSo, "scaleVisualRootOnCrouch", false, "Player_Doll/DollMotor");
            SetRequiredObjectReference(motorSo, "cameraTarget", cameraTarget, "Player_Doll/DollMotor");
            SetRequiredObjectReference(motorSo, "cameraTransform", mainCameraTransform, "Player_Doll/DollMotor");
            motorSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(motor);

            SerializedObject threadVisualSo = new SerializedObject(threadVisual);
            SetRequiredObjectReference(threadVisualSo, "swingController", swingController, "Player_Doll/DollThreadVisual");
            SetRequiredObjectReference(threadVisualSo, "threadOrigin", spoolAnchor, "Player_Doll/DollThreadVisual");
            SetRequiredObjectReference(threadVisualSo, "lineRenderer", threadLine, "Player_Doll/DollThreadVisual");
            threadVisualSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(threadVisual);

            SerializedObject interactorSo = new SerializedObject(playerInteractor);
            SetRequiredObjectReference(interactorSo, "inputReader", inputReader, "Player_Doll/PlayerInteractor");
            interactorSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(playerInteractor);

            SerializedObject animSo = new SerializedObject(proceduralAnimator);
            SetRequiredObjectReference(animSo, "motor", motor, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "swingController", swingController, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "playerInteractor", playerInteractor, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "visualRoot", visualPivot.transform, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "hips", hips, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "torso", torso, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "head", head, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "beaniePomPom", beaniePomPom, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "upperArmL", upperArmL, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "lowerArmL", lowerArmL, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "upperArmR", upperArmR, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "lowerArmR", lowerArmR, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "upperLegL", upperLegL, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "lowerLegL", lowerLegL, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "upperLegR", upperLegR, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "lowerLegR", lowerLegR, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "scarfTail01", scarfTail01, "Player_Doll/DollProceduralAnimator");
            SetRequiredObjectReference(animSo, "scarfTail02", scarfTail02, "Player_Doll/DollProceduralAnimator");
            animSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(proceduralAnimator);

            return playerRoot;
        }

        private static GameObject BuildCozyGameSystems(
            Light mainDirLight,
            LampSwitchInteractable deskLamp,
            LampSwitchInteractable nightstandLamp,
            Renderer skyBackdropRenderer,
            Texture2D skyMorningTex,
            Texture2D skyGoldenTex,
            Texture2D skyNightTex,
            Transform sunbeamPivot,
            Renderer[] sunbeamRenderers,
            ParticleSystem dustMotes,
            Renderer dustMotesRenderer,
            DollSwingController swingController,
            PlayerInteractor playerInteractor,
            Transform playerTransform,
            out RoomMoodController moodController)
        {
            GameObject systemsRoot = new GameObject(GameSystemsRootName);

            moodController = systemsRoot.AddComponent<RoomMoodController>();
            SerializedObject moodSo = new SerializedObject(moodController);
            SerializedProperty defaultMoodProp = moodSo.FindProperty("defaultMood");
            if (defaultMoodProp != null)
            {
                defaultMoodProp.enumValueIndex = (int)RoomMood.MorningSunbeam;
            }

            SetRequiredObjectReference(moodSo, "mainDirectionalLight", mainDirLight, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "deskLamp", deskLamp, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "nightstandLamp", nightstandLamp, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "skyBackdropRenderer", skyBackdropRenderer, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "skyMorningTexture", skyMorningTex, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "skyGoldenTexture", skyGoldenTex, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "skyNightTexture", skyNightTex, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "sunbeamPivot", sunbeamPivot, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "dustMotes", dustMotes, "GameSystems/RoomMoodController");
            SetRequiredObjectReference(moodSo, "dustMotesRenderer", dustMotesRenderer, "GameSystems/RoomMoodController");

            SerializedProperty beamsProp = RequireProperty(moodSo, "sunbeamRenderers", "GameSystems/RoomMoodController");
            if (beamsProp != null && sunbeamRenderers != null)
            {
                beamsProp.arraySize = sunbeamRenderers.Length;
                for (int i = 0; i < sunbeamRenderers.Length; i++)
                {
                    beamsProp.GetArrayElementAtIndex(i).objectReferenceValue = sunbeamRenderers[i];
                }
            }

            moodSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(moodController);

            DebugHudOverlay debugHud = systemsRoot.AddComponent<DebugHudOverlay>();
            SerializedObject hudSo = new SerializedObject(debugHud);
            SetRequiredObjectReference(hudSo, "roomMoodController", moodController, "GameSystems/DebugHudOverlay");
            SetRequiredObjectReference(hudSo, "swingController", swingController, "GameSystems/DebugHudOverlay");
            SetRequiredObjectReference(hudSo, "playerInteractor", playerInteractor, "GameSystems/DebugHudOverlay");
            SetRequiredObjectReference(hudSo, "playerTransform", playerTransform, "GameSystems/DebugHudOverlay");
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(debugHud);

            return systemsRoot;
        }

        private static CinemachineInputAxisController BuildCinemachineRig(
            Transform cameraTarget,
            InputActionReference lookActionRef)
        {
            GameObject rigGo = new GameObject(CameraRigName);
            rigGo.transform.position = PlayerSpawnPosition + new Vector3(-2.5f, 2.2f, 3.4f);

            CinemachineCamera vcam = rigGo.AddComponent<CinemachineCamera>();
            vcam.Target = new CameraTarget
            {
                TrackingTarget = cameraTarget,
                LookAtTarget = cameraTarget,
                CustomLookAtTarget = false
            };
            vcam.Lens = LensSettings.Default;
            vcam.Lens.FieldOfView = 56f;
            vcam.Lens.NearClipPlane = 0.1f;
            vcam.Lens.FarClipPlane = 500f;

            CinemachineOrbitalFollow orbital = rigGo.AddComponent<CinemachineOrbitalFollow>();
            orbital.TargetOffset = Vector3.zero;
            orbital.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            orbital.Radius = 4.2f;
            orbital.TrackerSettings = new TrackerSettings
            {
                BindingMode = BindingMode.WorldSpace,
                PositionDamping = new Vector3(0.08f, 0.12f, 0.08f),
                AngularDampingMode = AngularDampingMode.Euler,
                RotationDamping = Vector3.zero,
                QuaternionDamping = 0f
            };
            orbital.HorizontalAxis = new InputAxis
            {
                Value = PlayerSpawnYawDegrees,
                Center = PlayerSpawnYawDegrees,
                Range = new Vector2(-180f, 180f),
                Wrap = true,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };
            orbital.VerticalAxis = new InputAxis
            {
                Value = 18f,
                Center = 18f,
                Range = new Vector2(-20f, 65f),
                Wrap = false,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };
            orbital.RadialAxis = new InputAxis
            {
                Value = 1f,
                Center = 1f,
                Range = new Vector2(1f, 1f),
                Wrap = false,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };

            CinemachineRotationComposer composer = rigGo.AddComponent<CinemachineRotationComposer>();
            composer.CenterOnActivate = true;
            composer.TargetOffset = Vector3.zero;
            composer.Damping = new Vector2(0.08f, 0.08f);
            composer.Composition = ScreenComposerSettings.Default;

            CinemachineDeoccluder deoccluder = rigGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = ~0;
            deoccluder.IgnoreTag = "Player";
            deoccluder.TransparentLayers = 0;
            deoccluder.MinimumDistanceFromTarget = 0.4f;
            deoccluder.AvoidObstacles = new CinemachineDeoccluder.ObstacleAvoidance
            {
                Enabled = true,
                DistanceLimit = 0f,
                MinimumOcclusionTime = 0f,
                CameraRadius = 0.25f,
                UseFollowTarget = new CinemachineDeoccluder.ObstacleAvoidance.FollowTargetSettings
                {
                    Enabled = false,
                    YOffset = 0f
                },
                Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward,
                MaximumEffort = 4,
                SmoothingTime = 0f,
                Damping = 0.35f,
                DampingWhenOccluded = 0.15f
            };
            deoccluder.ShotQualityEvaluation.Enabled = false;

            CinemachineInputAxisController axisController = rigGo.AddComponent<CinemachineInputAxisController>();
            axisController.PlayerIndex = -1;
            axisController.AutoEnableInputs = true;
            axisController.ScanRecursively = false;
            axisController.SynchronizeControllers();

            for (int i = 0; i < axisController.Controllers.Count; i++)
            {
                CinemachineInputAxisController.Controller ctrl = axisController.Controllers[i];
                if (ctrl.Name == "Look Orbit X")
                {
                    ctrl.Enabled = true;
                    ctrl.Input.InputAction = lookActionRef;
                    ctrl.Input.Gain = 1f;
                    ctrl.Input.CancelDeltaTime = false;
                    ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0.02f, DecelTime = 0.04f };
                }
                else if (ctrl.Name == "Look Orbit Y")
                {
                    ctrl.Enabled = true;
                    ctrl.Input.InputAction = lookActionRef;
                    ctrl.Input.Gain = -1f;
                    ctrl.Input.CancelDeltaTime = false;
                    ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0.02f, DecelTime = 0.04f };
                }
                else
                {
                    ctrl.Enabled = false;
                    ctrl.Input.InputAction = null;
                }
            }

            EditorUtility.SetDirty(axisController);
            EditorUtility.SetDirty(rigGo);
            return axisController;
        }

        private static void WireCameraInputController(
            DollInputReader inputReader,
            CinemachineInputAxisController axisController)
        {
            SerializedObject inputSo = new SerializedObject(inputReader);
            SetRequiredObjectReference(inputSo, "cameraInputController", axisController, "Player_Doll/DollInputReader");
            inputSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(inputReader);
        }

        private static SerializedProperty RequireProperty(SerializedObject so, string propertyName, string context)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogError($"[Phase 4A] Missing SerializedProperty '{propertyName}' on {context}.");
            }

            return prop;
        }

        private static void SetRequiredObjectReference(
            SerializedObject so,
            string propertyName,
            UnityEngine.Object value,
            string context)
        {
            SerializedProperty prop = RequireProperty(so, propertyName, context);
            if (prop == null)
            {
                return;
            }

            if (value == null)
            {
                Debug.LogError($"[Phase 4A] Refusing to assign null/unloaded Object to '{propertyName}' on {context}.");
                return;
            }

            prop.objectReferenceValue = value;
            if (prop.objectReferenceValue == null)
            {
                Debug.LogError(
                    $"[Phase 4A] SerializedProperty '{propertyName}' on {context} rejected value '{value.name}' ({value.GetType().Name}).");
            }
        }

        private static void SetRequiredBool(SerializedObject so, string propertyName, bool value, string context)
        {
            SerializedProperty prop = RequireProperty(so, propertyName, context);
            if (prop != null)
            {
                prop.boolValue = value;
            }
        }

        private static string NormalizeMaterialLookupKey(string materialName)
        {
            if (string.IsNullOrEmpty(materialName))
            {
                return string.Empty;
            }

            string trimmed = materialName.Replace(" (Instance)", string.Empty).Trim();
            int dotIndex = trimmed.LastIndexOf('.');
            if (dotIndex > 0)
            {
                bool allDigits = true;
                for (int i = dotIndex + 1; i < trimmed.Length; i++)
                {
                    if (!char.IsDigit(trimmed[i]))
                    {
                        allDigits = false;
                        break;
                    }
                }

                if (allDigits)
                {
                    trimmed = trimmed.Substring(0, dotIndex);
                }
            }

            return trimmed;
        }

        private static bool IsDiffuserName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return name.IndexOf("Shade", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Bulb", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static InputActionReference FindInputActionReference(
            string assetPath,
            string mapName,
            string actionName)
        {
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is InputActionReference actionRef
                    && actionRef.action != null
                    && actionRef.action.actionMap != null
                    && actionRef.action.actionMap.name == mapName
                    && actionRef.action.name == actionName)
                {
                    return actionRef;
                }
            }

            return null;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }

            return null;
        }

        private static bool ConfirmCanSwitchActiveScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isDirty)
            {
                return true;
            }

            if (string.Equals(
                    BlenderPipelineRules.NormalizeAssetPath(active.path),
                    BedroomScenePath,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }
    }
}
