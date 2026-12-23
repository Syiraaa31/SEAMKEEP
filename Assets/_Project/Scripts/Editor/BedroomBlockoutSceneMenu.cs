using System;
using System.Collections.Generic;
using System.IO;
using BedroomDoll.AI;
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
    /// Phase 3B one-click & standalone Editor workflow:
    /// 1. Safely deletes legacy SmokeTest assets via AssetDatabase.DeleteAsset (idempotent).
    /// 2. Builds/syncs all 16 Bedroom modular Prefab Variants via BlenderFbxPrefabMenu and applies cozy night URP materials.
    /// 3. Assembles and saves Assets/_Project/Scenes/Bedroom_Blockout.unity (keeping Dev_Greybox.unity untouched)
    ///    with moonlit night URP lighting, height-adjusted practical lamps, baked NavMeshSurface, Player_Doll,
    ///    Cinemachine 3.1.8 rig, GameSystems, and ShadowEntityAI + perimeter patrol waypoints.
    /// 4. Runs PipelineSelfCheck Bedroom Self-QA & captures night interior + lamp shadow-test PNGs.
    /// </summary>
    public static class BedroomBlockoutSceneMenu
    {
        private const string CombinedMenuPath = "Tools/Bedroom Doll/Phase 3B - Clean SmokeTest, Build Bedroom & Run QA";
        private const string BuildSceneMenuPath = "Tools/Bedroom Doll/Build Bedroom Blockout Scene";

        private const string BedroomModelsFolder = "Assets/_Project/Art/Models/Bedroom";
        private const string BedroomMaterialsFolder = "Assets/_Project/Art/Materials/Bedroom";
        private const string SharedGreyboxMaterialsFolder = "Assets/_Project/Art/Materials";
        private const string ScenesFolderPath = "Assets/_Project/Scenes";
        private const string BedroomScenePath = ScenesFolderPath + "/Bedroom_Blockout.unity";
        private const string BedroomNavMeshAssetPath = ScenesFolderPath + "/Bedroom_Blockout_NavMesh.asset";

        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string ConfigFolderPath = "Assets/_Project/ScriptableObjects";
        private const string MovementConfigPath = ConfigFolderPath + "/DefaultDollMovementConfig.asset";
        private const string SwingConfigPath = ConfigFolderPath + "/DefaultDollSwingConfig.asset";
        private const string EntityConfigPath = ConfigFolderPath + "/DefaultEntityAIConfig.asset";

        private const string EnvironmentRootName = "Bedroom_Environment";
        private const string PropsRootName = "Bedroom_Props";
        private const string ItemsRootName = "Bedroom_Items";
        private const string LightingRootName = "Bedroom_Lighting";
        private const string PlayerRootName = "Player_Doll";
        private const string CameraRigName = "CM_ThirdPersonCamera";
        private const string GameSystemsRootName = "GameSystems";
        private const string PatrolRootName = "AI_Patrol_Points";
        private const string EntityRootName = "ENTITY_Shadow_Test";

        // Player spawns safely atop ENV_Desk inside LIGHT_DeskLamp's safe ILightZone, facing South-East into the room.
        private static readonly Vector3 PlayerSpawnPosition = new Vector3(-9.5f, 7.52f, 20.0f);
        private const float PlayerSpawnYawDegrees = 145f;

        // 6 open-floor perimeter waypoints sweeping the shadowy bedroom (Patrol_Point_06 intersects LIGHT_NightstandLamp when flipped ON).
        private static readonly Vector3[] PatrolWaypointPositions =
        {
            new Vector3(14.0f, 0.0f, -18.5f),  // Patrol_Point_01 (SE shadow; entity spawn)
            new Vector3(2.5f, 0.0f, -16.5f),   // Patrol_Point_02 (South corridor between Bed & Bookshelf)
            new Vector3(9.5f, 0.0f, -5.0f),    // Patrol_Point_03 (Central-East rug lane in front of Wardrobe)
            new Vector3(11.5f, 0.0f, 14.5f),   // Patrol_Point_04 (North-East moonlight floor)
            new Vector3(3.5f, 0.0f, 7.5f),     // Patrol_Point_05 (Central-North crossroads)
            new Vector3(-7.5f, 0.0f, 6.8f)     // Patrol_Point_06 (West Bed/Nightstand lane — inside NightstandLamp recoil reach when ON)
        };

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

        // Grounded in QA_Reports/bedroom_layout_plan.json with approved Phase 3B adjustment:
        // ENV_Rug slid 1.0u West to (8.0, 0.0, -5.0) for zero top-down overlap with the ajar Wardrobe door.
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

            // Practical Realtime Lamps (parented under Bedroom_Environment so PlayerInteractor & NavMesh colliders stay grouped)
            new PrefabPlacement("LIGHT_DeskLamp", "LIGHT_DeskLamp", EnvironmentRootName, new Vector3(-15.2f, 7.5f, 19.6f), 135.0f),
            new PrefabPlacement("LIGHT_NightstandLamp", "LIGHT_NightstandLamp", EnvironmentRootName, new Vector3(-17.1f, 5.2f, 6.2f), 90.0f),

            // Noisy Physics Props (dynamic Rigidbodies with NavMeshModifier ignoreFromBuild = true)
            new PrefabPlacement("PROP_Noisy_Can_01", "PROP_Noisy_Can", PropsRootName, new Vector3(3.5f, 0.0f, 5.2f), 0.0f),
            new PrefabPlacement("PROP_Noisy_Can_02", "PROP_Noisy_Can", PropsRootName, new Vector3(-2.2f, 0.0f, -13.8f), 35.0f),
            new PrefabPlacement("PROP_Noisy_WoodBlock_01", "PROP_Noisy_WoodBlock", PropsRootName, new Vector3(3.6f, 0.0f, -13.2f), 28.0f),
            new PrefabPlacement("PROP_Noisy_WoodBlock_02", "PROP_Noisy_WoodBlock", PropsRootName, new Vector3(0.8f, 0.0f, 10.6f), -16.0f),
            new PrefabPlacement("PROP_Noisy_Marble_01", "PROP_Noisy_Marble", PropsRootName, new Vector3(8.4f, 0.0f, 3.8f), 0.0f),
            new PrefabPlacement("PROP_Noisy_Marble_02", "PROP_Noisy_Marble", PropsRootName, new Vector3(2.8f, 0.065f, -4.5f), 0.0f),

            // Placeholder Collectible Pickups
            new PrefabPlacement("ITEM_Battery_LowRisk", "ITEM_BatteryPlaceholder", ItemsRootName, new Vector3(12.5f, 0.0f, -15.5f), 0.0f),
            new PrefabPlacement("ITEM_Battery_HighShelf", "ITEM_BatteryPlaceholder", ItemsRootName, new Vector3(-10.5f, 13.0f, -21.8f), 18.0f),
            new PrefabPlacement("ITEM_Battery_DeskCorner", "ITEM_BatteryPlaceholder", ItemsRootName, new Vector3(-5.5f, 7.5f, 20.2f), -30.0f)
        };

        private readonly struct MaterialSpec
        {
            public readonly string Name;
            public readonly Color BaseColor;
            public readonly float Smoothness;
            public readonly float Metallic;
            public readonly bool Emissive;
            public readonly Color EmissionColor;

            public MaterialSpec(string name, Color baseColor, float smoothness, float metallic = 0f, bool emissive = false, Color emissionColor = default)
            {
                Name = name;
                BaseColor = baseColor;
                Smoothness = smoothness;
                Metallic = metallic;
                Emissive = emissive;
                EmissionColor = emissionColor;
            }
        }

        // Cozy-magical night bedroom URP Lit material palette matching Blender FBX material slot names.
        private static readonly MaterialSpec[] BedroomMaterialSpecs =
        {
            new MaterialSpec("Mat_Plaster_Wall", new Color(0.36f, 0.40f, 0.50f), 0.10f),
            new MaterialSpec("Mat_Ceiling_Plaster", new Color(0.46f, 0.49f, 0.58f), 0.08f),
            new MaterialSpec("Mat_Trim_Cream", new Color(0.76f, 0.74f, 0.69f), 0.25f),
            new MaterialSpec("Mat_Floor_Wood", new Color(0.24f, 0.16f, 0.11f), 0.28f),
            new MaterialSpec("Mat_Wood_Warm", new Color(0.42f, 0.26f, 0.15f), 0.34f),
            new MaterialSpec("Mat_Wood_Dark", new Color(0.21f, 0.13f, 0.08f), 0.36f),
            new MaterialSpec("Mat_Wood_Light", new Color(0.58f, 0.43f, 0.27f), 0.30f),
            new MaterialSpec("Mat_Fabric_Mattress", new Color(0.84f, 0.81f, 0.75f), 0.08f),
            new MaterialSpec("Mat_Fabric_Blanket", new Color(0.20f, 0.29f, 0.46f), 0.08f),
            new MaterialSpec("Mat_Fabric_Pillow", new Color(0.88f, 0.84f, 0.77f), 0.08f),
            new MaterialSpec("Mat_Fabric_Rug", new Color(0.48f, 0.26f, 0.23f), 0.06f),
            new MaterialSpec("Mat_Fabric_RugBorder", new Color(0.72f, 0.58f, 0.38f), 0.08f),
            new MaterialSpec("Mat_Metal_Brass", new Color(0.80f, 0.63f, 0.28f), 0.68f, metallic: 0.85f),
            new MaterialSpec("Mat_Metal_DarkIron", new Color(0.16f, 0.17f, 0.20f), 0.52f, metallic: 0.78f),
            new MaterialSpec("Mat_Metal_Tin", new Color(0.68f, 0.70f, 0.74f), 0.62f, metallic: 0.82f),
            new MaterialSpec("Mat_Window_Glass", new Color(0.18f, 0.26f, 0.42f), 0.85f),
            new MaterialSpec("Mat_LampShade_Warm", new Color(0.88f, 0.80f, 0.65f), 0.08f),
            new MaterialSpec("Mat_LampShade_Unlit", new Color(0.88f, 0.80f, 0.65f), 0.08f),
            new MaterialSpec("Mat_LampShade_Lit", new Color(0.96f, 0.88f, 0.72f), 0.08f, emissive: true, emissionColor: new Color(0.68f, 0.48f, 0.24f)),
            new MaterialSpec("Mat_Bulb_Lit", new Color(1.00f, 0.94f, 0.74f), 0.20f, emissive: true, emissionColor: new Color(2.6f, 1.95f, 0.95f)),
            new MaterialSpec("Mat_Bulb_Unlit", new Color(0.56f, 0.56f, 0.58f), 0.35f),
            new MaterialSpec("Mat_Book_Red", new Color(0.54f, 0.17f, 0.17f), 0.18f),
            new MaterialSpec("Mat_Book_Blue", new Color(0.18f, 0.29f, 0.48f), 0.18f),
            new MaterialSpec("Mat_Book_Green", new Color(0.19f, 0.40f, 0.26f), 0.18f),
            new MaterialSpec("Mat_Book_Pages", new Color(0.86f, 0.81f, 0.70f), 0.10f),
            new MaterialSpec("Mat_Glass_Marble", new Color(0.24f, 0.66f, 0.80f), 0.90f, metallic: 0.10f),
            new MaterialSpec("Mat_Battery_Body", new Color(0.15f, 0.44f, 0.34f), 0.48f, metallic: 0.25f),
            new MaterialSpec("Mat_Battery_Copper", new Color(0.78f, 0.46f, 0.19f), 0.66f, metallic: 0.82f)
        };

        [MenuItem(CombinedMenuPath, false, 50)]
        public static void RunFullPhase3BWorkflow()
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
                    buildErrors.Add($"[Phase3B:{type}] {condition}");
                }
                else if (type == LogType.Warning)
                {
                    buildWarnings.Add($"[Phase3B:Warning] {condition}");
                }
            }

            Application.logMessageReceived += HandleBuildLog;
            try
            {
                // Step 1: Safe idempotent Unity-API cleanup of legacy SmokeTest paths.
                CleanSmokeTestAssets();

                // Step 2: Build/sync all 16 Bedroom Prefab Variants + apply cozy night URP materials.
                Dictionary<string, Material> bedroomMaterials = EnsureBedroomUrpMaterials();
                BuildOrSyncBedroomPrefabs(bedroomMaterials);

                // Step 3: Build & save Bedroom_Blockout.unity (keeping Dev_Greybox.unity untouched).
                BuildAndSaveBedroomBlockoutSceneInternal();
            }
            finally
            {
                Application.logMessageReceived -= HandleBuildLog;
            }

            // Step 4: Run Bedroom Self-QA & captures (merging any build errors/warnings).
            PipelineSelfCheck.RunBedroomBlockoutSelfCheckAndCapture(
                priorConsoleErrors: buildErrors,
                priorConsoleWarnings: buildWarnings,
                buildOrSyncPrefabsFirst: false);
        }

        [MenuItem(BuildSceneMenuPath, false, 51)]
        public static void BuildBedroomBlockoutSceneMenu()
        {
            if (!ConfirmCanSwitchActiveScene())
            {
                return;
            }

            Dictionary<string, Material> bedroomMaterials = EnsureBedroomUrpMaterials();
            BuildOrSyncBedroomPrefabs(bedroomMaterials);
            BuildAndSaveBedroomBlockoutSceneInternal();
        }

        /// <summary>
        /// Step 1: Idempotent safe cleanup of dummy SmokeTest assets strictly through AssetDatabase.DeleteAsset.
        /// Never uses raw filesystem deletions inside Assets/.
        /// </summary>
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
                    Debug.Log($"[Phase 3B] Safely deleted legacy SmokeTest asset via AssetDatabase: '{path}'.");
                }
                else
                {
                    Debug.LogWarning($"[Phase 3B] AssetDatabase.DeleteAsset returned false for '{path}'.");
                }
            }

            if (deletedCount > 0)
            {
                AssetDatabase.Refresh();
            }

            return deletedCount;
        }

        /// <summary>
        /// Step 2: Invokes BlenderFbxPrefabMenu on all 16 Bedroom FBX files, then applies cozy URP materials
        /// and verifies Shade/Bulb/Glow ShadowCastingMode.Off (Base/Stem ON) on LIGHT_ Prefab Variants.
        /// </summary>
        public static void BuildOrSyncBedroomPrefabs(Dictionary<string, Material> bedroomMaterials)
        {
            List<string> fbxPaths = PipelineSelfCheck.FindFbxAssetsInFolder(BedroomModelsFolder);
            if (fbxPaths.Count == 0)
            {
                Debug.LogError($"[Phase 3B] No .fbx files found under '{BedroomModelsFolder}'.");
                return;
            }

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
                    Debug.LogError("[Phase 3B] BlenderFbxPrefabMenu failed to validate Bedroom FBX selection.");
                }
            }
            finally
            {
                Selection.objects = previousSelection;
            }

            // Apply cozy night URP materials and enforce clean diffuser shadow casting across all 16 Prefab Variants.
            for (int i = 0; i < fbxPaths.Count; i++)
            {
                string prefabPath = BlenderPipelineRules.GetTargetPrefabPath(fbxPaths[i]);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
                {
                    continue;
                }

                using (var editScope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
                {
                    GameObject root = editScope.prefabContentsRoot;
                    ApplyBedroomMaterialsToHierarchy(root, bedroomMaterials);
                }
            }

            AssetDatabase.SaveAssets();
        }

        private static void ApplyBedroomMaterialsToHierarchy(
            GameObject root,
            Dictionary<string, Material> materials)
        {
            bool isLightPrefab = BlenderPipelineRules.DetectPrefix(root.name) == BlenderAssetPrefix.Light;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(includeInactive: true);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || BlenderPipelineRules.IsColliderProxyName(r.name))
                {
                    continue;
                }

                // Enforce Shade/Bulb/Glow ShadowCastingMode.Off while keeping Base/Stem root ON.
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

                // Direct name overrides for switchable lamp visuals.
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

                // Match each FBX sub-material slot by Blender material name.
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

            // Wire backlit LampShade renderer + lit/unlit materials non-destructively onto LIGHT_ prefabs.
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

        // =========================================================================
        // Step 3: Assemble & Save Bedroom_Blockout.unity
        // =========================================================================

        private static void BuildAndSaveBedroomBlockoutSceneInternal()
        {
            // Verify required assets exist BEFORE opening a new empty scene (do not keep references across NewScene,
            // because EditorSceneManager.NewScene(NewSceneMode.Single) runs Resources.UnloadUnusedAssets()).
            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(InputActionsPath)))
            {
                Debug.LogError($"[Phase 3B] Could not find InputActionAsset at '{InputActionsPath}'.");
                return;
            }

            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(MovementConfigPath))
                || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(SwingConfigPath))
                || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(EntityConfigPath)))
            {
                Debug.LogError(
                    "[Phase 3B] Missing required ScriptableObject config(s) under Assets/_Project/ScriptableObjects/. " +
                    "Ensure DefaultDollMovementConfig, DefaultDollSwingConfig, and DefaultEntityAIConfig exist.");
                return;
            }

            // Create a fresh scene cleanly (never mutating Dev_Greybox.unity).
            Scene bedroomScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Configure moonlit night URP ambient & lighting.
            ConfigureNightAtmosphereAndMoonlight();

            // Create clean root groups.
            GameObject envRoot = new GameObject(EnvironmentRootName);
            GameObject propsRoot = new GameObject(PropsRootName);
            GameObject itemsRoot = new GameObject(ItemsRootName);

            Dictionary<string, Transform> groupMap = new Dictionary<string, Transform>(StringComparer.Ordinal)
            {
                { EnvironmentRootName, envRoot.transform },
                { PropsRootName, propsRoot.transform },
                { ItemsRootName, itemsRoot.transform }
            };

            // Instantiate all 16 modular Prefab Variants at their planned Unity coordinates.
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
                    Debug.LogError($"[Phase 3B] Missing Bedroom prefab '{prefabPath}' for placement '{p.InstanceName}'.");
                    continue;
                }

                GameObject instance = PrefabUtility.InstantiatePrefab(prefabAsset, bedroomScene) as GameObject;
                if (instance == null)
                {
                    Debug.LogError($"[Phase 3B] Failed to instantiate '{prefabPath}'.");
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

            // Apply 3D height-adjusted lamp ranges & starting lit/unlit states.
            ConfigureSceneLamp(
                deskLamp,
                startLit: true,
                range: 11.0f,
                intensity: 24.0f,
                color: new Color(1.00f, 0.84f, 0.56f));

            ConfigureSceneLamp(
                nightstandLamp,
                startLit: false,
                range: 13.0f,
                intensity: 28.0f,
                color: new Color(1.00f, 0.82f, 0.52f));

            // Ensure all PROP_Noisy_* keep NavMeshModifier(ignoreFromBuild = true).
            EnsureNoisyPropsExcludedFromNavMesh(propsRoot);

            // Bake deterministic NavMeshSurface persisted to Bedroom_Blockout_NavMesh.asset.
            BakeBedroomNavMesh(envRoot);

            // Load InputActions and ScriptableObject configs AFTER NewScene & AssetDatabase.SaveAssets()
            // so native asset pointers stay live when assigned via SerializedObject.
            InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            InputActionReference lookActionRef = FindInputActionReference(InputActionsPath, "Player", "Look");
            DollMovementConfig movementConfig = AssetDatabase.LoadAssetAtPath<DollMovementConfig>(MovementConfigPath);
            DollSwingConfig swingConfig = AssetDatabase.LoadAssetAtPath<DollSwingConfig>(SwingConfigPath);
            EntityAIConfig entityConfig = AssetDatabase.LoadAssetAtPath<EntityAIConfig>(EntityConfigPath);

            if (inputActions == null || lookActionRef == null || movementConfig == null || swingConfig == null || entityConfig == null)
            {
                Debug.LogError(
                    $"[Phase 3B] Failed to load required runtime assets after NewScene: " +
                    $"inputActions={inputActions != null}, lookActionRef={lookActionRef != null}, " +
                    $"movementConfig={movementConfig != null}, swingConfig={swingConfig != null}, entityConfig={entityConfig != null}.");
                return;
            }

            // Build Main Camera + CinemachineBrain, Player_Doll atop ENV_Desk, GameSystems, Patrol Waypoints, and ShadowEntityAI.
            Camera mainCamera = CreateMainCameraWithBrain();
            GameObject playerRoot = BuildPlayerDoll(
                movementConfig,
                swingConfig,
                inputActions,
                mainCamera.transform,
                out Transform cameraTarget,
                out DollInputReader inputReader,
                out PlayerInteractor playerInteractor);

            GameObject systemsRoot = BuildGameSystems(
                playerInteractor,
                playerRoot.transform,
                out ChildSleepSystem sleepSystem,
                out DebugHudOverlay debugHud);

            Transform[] patrolPoints = BuildPatrolWaypoints();
            ShadowEntityAI shadowEntity = BuildShadowEntity(
                entityConfig,
                playerRoot.transform,
                playerRoot.GetComponent<DollMotor>(),
                sleepSystem,
                patrolPoints);

            WireEntityIntoDebugHud(debugHud, shadowEntity);

            CinemachineInputAxisController axisController = BuildCinemachineRig(cameraTarget, lookActionRef);
            WireCameraInputController(inputReader, axisController);

            // Save Assets/_Project/Scenes/Bedroom_Blockout.unity.
            BlenderPipelineRules.EnsureAssetFolder(ScenesFolderPath);
            EditorSceneManager.MarkSceneDirty(bedroomScene);
            bool saved = EditorSceneManager.SaveScene(bedroomScene, BedroomScenePath);
            if (!saved)
            {
                Debug.LogError($"[Phase 3B] Failed to save scene at '{BedroomScenePath}'.");
                return;
            }

            AssetDatabase.SaveAssets();
            Selection.activeGameObject = playerRoot;

            Debug.Log(
                $"[Phase 3B] Built and saved '{BedroomScenePath}' (NavMesh: '{BedroomNavMeshAssetPath}', " +
                $"Player_Doll on ENV_Desk inside LIGHT_DeskLamp safe zone, ShadowEntityAI with {patrolPoints.Length} patrol points).",
                systemsRoot);
        }

        private static void ConfigureNightAtmosphereAndMoonlight()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Lifted cool blue-gray night bounce (+~28%) so North wall & East alcove silhouettes read clearly
            // while keeping warm amber practical lamps dominant.
            RenderSettings.ambientSkyColor = new Color(0.145f, 0.185f, 0.295f);
            RenderSettings.ambientEquatorColor = new Color(0.095f, 0.120f, 0.195f);
            RenderSettings.ambientGroundColor = new Color(0.055f, 0.068f, 0.105f);
            RenderSettings.fog = false;

            GameObject lightingRoot = new GameObject(LightingRootName);

            // Cool silvery-blue moonlight angled 40 deg downward through the North (+Z) recessed window
            // toward the open central oak floor & rug (yaw 170 deg clears the NW desk cleanly).
            GameObject moonGo = new GameObject("DirectionalLight_Moonlight");
            moonGo.transform.SetParent(lightingRoot.transform, false);
            moonGo.transform.position = new Vector3(0f, 22f, 32f);
            moonGo.transform.rotation = Quaternion.Euler(40f, 170f, 0f);

            Light moonLight = moonGo.AddComponent<Light>();
            moonLight.type = LightType.Directional;
            moonLight.color = new Color(0.530f, 0.700f, 0.920f);
            moonLight.intensity = 1.15f;
            moonLight.shadows = LightShadows.Soft;
            moonLight.shadowStrength = 0.85f;
            moonLight.shadowBias = 0.02f;
            moonLight.shadowNormalBias = 0.15f;
            moonLight.lightmapBakeType = LightmapBakeType.Realtime;

            RenderSettings.sun = moonLight;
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
            if (bulbLit != null)
            {
                bulbLit.gameObject.SetActive(startLit);
            }

            if (bulbUnlit != null)
            {
                bulbUnlit.gameObject.SetActive(!startLit);
            }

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
            surface.agentTypeID = 0; // Built-in Humanoid (height 2.0u, radius 0.5u, climb 0.75u)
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
                Debug.LogError("[Phase 3B] NavMeshSurface.BuildNavMesh() failed to produce NavMeshData.", surface);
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
            cam.backgroundColor = new Color(0.03f, 0.05f, 0.10f, 1f);
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;

            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
            }

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();
            return cam;
        }

        private static GameObject BuildPlayerDoll(
            DollMovementConfig config,
            DollSwingConfig swingConfig,
            InputActionAsset inputActions,
            Transform mainCameraTransform,
            out Transform cameraTarget,
            out DollInputReader inputReader,
            out PlayerInteractor playerInteractor)
        {
            Material dollMat = GetSharedOrCreateUrpMaterial("Mat_Greybox_Doll", new Color(0.86f, 0.78f, 0.68f));
            Material visorMat = GetSharedOrCreateUrpMaterial("Mat_Greybox_Visor", new Color(0.18f, 0.22f, 0.28f));
            Material threadMat = GetSharedOrCreateUrpUnlitMaterial("Mat_Greybox_Thread", new Color(0.95f, 0.92f, 0.84f));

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
            visualPivot.transform.localScale = Vector3.one;

            GameObject bodyCapsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bodyCapsule.name = "BodyCapsule";
            UnityEngine.Object.DestroyImmediate(bodyCapsule.GetComponent<Collider>());
            bodyCapsule.transform.SetParent(visualPivot.transform, false);
            bodyCapsule.transform.localPosition = new Vector3(0f, config.StandingHeight * 0.5f, 0f);
            float diameter = config.ControllerRadius * 2f;
            bodyCapsule.transform.localScale = new Vector3(diameter, config.StandingHeight * 0.5f, diameter);
            ApplyMaterial(bodyCapsule, dollMat);

            GameObject facingIndicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
            facingIndicator.name = "FacingIndicator";
            UnityEngine.Object.DestroyImmediate(facingIndicator.GetComponent<Collider>());
            facingIndicator.transform.SetParent(visualPivot.transform, false);
            facingIndicator.transform.localPosition = new Vector3(0f, config.StandingHeight * 0.76f, config.ControllerRadius * 0.85f);
            facingIndicator.transform.localScale = new Vector3(0.26f, 0.14f, 0.18f);
            ApplyMaterial(facingIndicator, visorMat);

            GameObject camTargetGo = new GameObject("CameraTarget");
            camTargetGo.transform.SetParent(playerRoot.transform, false);
            camTargetGo.transform.localPosition = new Vector3(0f, config.StandingCameraTargetHeight, 0f);
            cameraTarget = camTargetGo.transform;

            GameObject threadOriginGo = new GameObject("ThreadOrigin");
            threadOriginGo.transform.SetParent(playerRoot.transform, false);
            threadOriginGo.transform.localPosition = new Vector3(0.18f, 0.95f, 0.24f);

            LineRenderer threadLine = threadOriginGo.AddComponent<LineRenderer>();
            threadLine.useWorldSpace = true;
            threadLine.positionCount = 12;
            threadLine.startWidth = 0.045f;
            threadLine.endWidth = 0.03f;
            threadLine.numCapVertices = 4;
            threadLine.numCornerVertices = 4;
            threadLine.shadowCastingMode = ShadowCastingMode.Off;
            threadLine.receiveShadows = false;
            if (threadMat != null)
            {
                threadLine.sharedMaterial = threadMat;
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
            DollSwingController swingController = playerRoot.AddComponent<DollSwingController>();
            DollThreadVisual threadVisual = playerRoot.AddComponent<DollThreadVisual>();
            playerInteractor = playerRoot.AddComponent<PlayerInteractor>();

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
            SetRequiredObjectReference(motorSo, "cameraTarget", cameraTarget, "Player_Doll/DollMotor");
            SetRequiredObjectReference(motorSo, "cameraTransform", mainCameraTransform, "Player_Doll/DollMotor");
            motorSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(motor);

            SerializedObject threadVisualSo = new SerializedObject(threadVisual);
            SetRequiredObjectReference(threadVisualSo, "swingController", swingController, "Player_Doll/DollThreadVisual");
            SetRequiredObjectReference(threadVisualSo, "threadOrigin", threadOriginGo.transform, "Player_Doll/DollThreadVisual");
            SetRequiredObjectReference(threadVisualSo, "lineRenderer", threadLine, "Player_Doll/DollThreadVisual");
            threadVisualSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(threadVisual);

            SerializedObject interactorSo = new SerializedObject(playerInteractor);
            SetRequiredObjectReference(interactorSo, "inputReader", inputReader, "Player_Doll/PlayerInteractor");
            interactorSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(playerInteractor);

            return playerRoot;
        }

        private static GameObject BuildGameSystems(
            PlayerInteractor playerInteractor,
            Transform playerTransform,
            out ChildSleepSystem sleepSystem,
            out DebugHudOverlay debugHud)
        {
            GameObject systemsRoot = new GameObject(GameSystemsRootName);
            sleepSystem = systemsRoot.AddComponent<ChildSleepSystem>();
            debugHud = systemsRoot.AddComponent<DebugHudOverlay>();

            SerializedObject hudSo = new SerializedObject(debugHud);
            SetRequiredObjectReference(hudSo, "sleepSystem", sleepSystem, "GameSystems/DebugHudOverlay");
            SetRequiredObjectReference(hudSo, "playerInteractor", playerInteractor, "GameSystems/DebugHudOverlay");
            SetRequiredObjectReference(hudSo, "playerTransform", playerTransform, "GameSystems/DebugHudOverlay");
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(debugHud);

            return systemsRoot;
        }

        private static void WireEntityIntoDebugHud(DebugHudOverlay debugHud, ShadowEntityAI shadowEntity)
        {
            if (debugHud == null)
            {
                return;
            }

            SerializedObject hudSo = new SerializedObject(debugHud);
            SetRequiredObjectReference(hudSo, "shadowEntity", shadowEntity, "GameSystems/DebugHudOverlay");
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(debugHud);
        }

        private static Transform[] BuildPatrolWaypoints()
        {
            GameObject patrolRoot = new GameObject(PatrolRootName);
            Transform[] waypoints = new Transform[PatrolWaypointPositions.Length];

            for (int i = 0; i < PatrolWaypointPositions.Length; i++)
            {
                GameObject wp = new GameObject($"Patrol_Point_{i + 1:00}");
                wp.transform.SetParent(patrolRoot.transform, false);
                wp.transform.position = PatrolWaypointPositions[i];
                wp.transform.rotation = Quaternion.identity;
                waypoints[i] = wp.transform;
            }

            return waypoints;
        }

        private static ShadowEntityAI BuildShadowEntity(
            EntityAIConfig entityConfig,
            Transform playerTransform,
            DollMotor playerMotor,
            ChildSleepSystem sleepSystem,
            Transform[] patrolPoints)
        {
            Material patrolMat = GetSharedOrCreateUrpMaterial("Mat_Greybox_Entity_Patrol", new Color(0.12f, 0.13f, 0.19f));
            Material investigateMat = GetSharedOrCreateUrpMaterial("Mat_Greybox_Entity_Investigate", new Color(0.64f, 0.44f, 0.10f));
            Material chaseMat = GetSharedOrCreateUrpMaterial("Mat_Greybox_Entity_Chase", new Color(0.78f, 0.12f, 0.14f));
            Material recoilMat = GetSharedOrCreateUrpMaterial("Mat_Greybox_Entity_LightRecoil", new Color(0.55f, 0.86f, 0.96f));
            Material caughtMat = GetSharedOrCreateUrpMaterial("Mat_Greybox_Entity_Caught", new Color(0.96f, 0.16f, 0.16f));
            Material eyesMat = GetSharedOrCreateUrpUnlitMaterial("Mat_Greybox_Entity_Eyes", new Color(1.0f, 0.92f, 0.65f));

            Vector3 spawnPos = PatrolWaypointPositions[0];
            Vector3 initialFacing = PatrolWaypointPositions[1] - PatrolWaypointPositions[0];
            initialFacing.y = 0f;
            Quaternion spawnRot = initialFacing.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(initialFacing.normalized, Vector3.up)
                : Quaternion.identity;

            GameObject entityRoot = new GameObject(EntityRootName);
            entityRoot.transform.position = spawnPos;
            entityRoot.transform.rotation = spawnRot;

            NavMeshAgent agent = entityRoot.AddComponent<NavMeshAgent>();
            agent.agentTypeID = 0;
            agent.baseOffset = 0f;
            agent.height = entityConfig.AgentHeight;
            agent.radius = entityConfig.AgentRadius;
            agent.speed = entityConfig.PatrolSpeed;
            agent.angularSpeed = entityConfig.AngularSpeed;
            agent.acceleration = entityConfig.Acceleration;
            agent.stoppingDistance = entityConfig.StoppingDistance;
            agent.autoBraking = entityConfig.PatrolWaitTime > 0.01f;
            agent.autoRepath = true;

            GameObject visualRoot = new GameObject("Visual");
            visualRoot.transform.SetParent(entityRoot.transform, false);

            GameObject bodyCapsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bodyCapsule.name = "BodySilhouette";
            UnityEngine.Object.DestroyImmediate(bodyCapsule.GetComponent<Collider>());
            bodyCapsule.transform.SetParent(visualRoot.transform, false);
            bodyCapsule.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            bodyCapsule.transform.localScale = new Vector3(0.84f, 1.35f, 0.84f);
            ApplyMaterial(bodyCapsule, patrolMat);

            GameObject shoulders = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shoulders.name = "Shoulders";
            UnityEngine.Object.DestroyImmediate(shoulders.GetComponent<Collider>());
            shoulders.transform.SetParent(visualRoot.transform, false);
            shoulders.transform.localPosition = new Vector3(0f, 2.06f, 0f);
            shoulders.transform.localScale = new Vector3(1.04f, 0.34f, 0.48f);
            ApplyMaterial(shoulders, patrolMat);

            GameObject headPrism = GameObject.CreatePrimitive(PrimitiveType.Cube);
            headPrism.name = "HeadPrism";
            UnityEngine.Object.DestroyImmediate(headPrism.GetComponent<Collider>());
            headPrism.transform.SetParent(visualRoot.transform, false);
            headPrism.transform.localPosition = new Vector3(0f, 2.52f, 0.04f);
            headPrism.transform.localScale = new Vector3(0.42f, 0.56f, 0.42f);
            ApplyMaterial(headPrism, patrolMat);

            GameObject eyesStrip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            eyesStrip.name = "FacingEyes";
            UnityEngine.Object.DestroyImmediate(eyesStrip.GetComponent<Collider>());
            eyesStrip.transform.SetParent(visualRoot.transform, false);
            eyesStrip.transform.localPosition = new Vector3(0f, 2.55f, 0.24f);
            eyesStrip.transform.localScale = new Vector3(0.32f, 0.09f, 0.08f);
            ApplyMaterial(eyesStrip, eyesMat);

            ShadowEntityAI entityAI = entityRoot.AddComponent<ShadowEntityAI>();
            SerializedObject entitySo = new SerializedObject(entityAI);
            SetRequiredObjectReference(entitySo, "config", entityConfig, "ENTITY_Shadow_Test/ShadowEntityAI");
            SetRequiredObjectReference(entitySo, "playerTransform", playerTransform, "ENTITY_Shadow_Test/ShadowEntityAI");
            SetRequiredObjectReference(entitySo, "playerMotor", playerMotor, "ENTITY_Shadow_Test/ShadowEntityAI");
            SetRequiredObjectReference(entitySo, "sleepSystem", sleepSystem, "ENTITY_Shadow_Test/ShadowEntityAI");

            SerializedProperty patrolProp = RequireProperty(entitySo, "patrolPoints", "ENTITY_Shadow_Test/ShadowEntityAI");
            if (patrolProp != null)
            {
                patrolProp.arraySize = patrolPoints.Length;
                for (int i = 0; i < patrolPoints.Length; i++)
                {
                    patrolProp.GetArrayElementAtIndex(i).objectReferenceValue = patrolPoints[i];
                }
            }

            Renderer[] tintRenderers =
            {
                bodyCapsule.GetComponent<Renderer>(),
                shoulders.GetComponent<Renderer>(),
                headPrism.GetComponent<Renderer>()
            };
            SerializedProperty tintProp = RequireProperty(entitySo, "stateTintRenderers", "ENTITY_Shadow_Test/ShadowEntityAI");
            if (tintProp != null)
            {
                tintProp.arraySize = tintRenderers.Length;
                for (int i = 0; i < tintRenderers.Length; i++)
                {
                    tintProp.GetArrayElementAtIndex(i).objectReferenceValue = tintRenderers[i];
                }
            }

            SetRequiredObjectReference(entitySo, "patrolMaterial", patrolMat, "ENTITY_Shadow_Test/ShadowEntityAI");
            SetRequiredObjectReference(entitySo, "investigateMaterial", investigateMat, "ENTITY_Shadow_Test/ShadowEntityAI");
            SetRequiredObjectReference(entitySo, "chaseMaterial", chaseMat, "ENTITY_Shadow_Test/ShadowEntityAI");
            SetRequiredObjectReference(entitySo, "lightRecoilMaterial", recoilMat, "ENTITY_Shadow_Test/ShadowEntityAI");
            SetRequiredObjectReference(entitySo, "caughtMaterial", caughtMat, "ENTITY_Shadow_Test/ShadowEntityAI");
            entitySo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(entityAI);
            return entityAI;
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
            vcam.Lens.FieldOfView = 58f;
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
                Debug.LogError($"[Phase 3B] Missing SerializedProperty '{propertyName}' on {context}.");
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
                Debug.LogError($"[Phase 3B] Refusing to assign null/unloaded Object to '{propertyName}' on {context}.");
                return;
            }

            prop.objectReferenceValue = value;
            if (prop.objectReferenceValue == null)
            {
                Debug.LogError(
                    $"[Phase 3B] SerializedProperty '{propertyName}' on {context} rejected value '{value.name}' ({value.GetType().Name}).");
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

        // =========================================================================
        // Material & Utility Helpers
        // =========================================================================

        private static Dictionary<string, Material> EnsureBedroomUrpMaterials()
        {
            BlenderPipelineRules.EnsureAssetFolder(BedroomMaterialsFolder);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Dictionary<string, Material> map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            bool anyCreatedOrUpdated = false;

            for (int i = 0; i < BedroomMaterialSpecs.Length; i++)
            {
                MaterialSpec spec = BedroomMaterialSpecs[i];
                string matPath = $"{BedroomMaterialsFolder}/{spec.Name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

                if (mat == null)
                {
                    mat = new Material(urpLit);
                    ConfigureUrpLitMaterial(mat, spec);
                    AssetDatabase.CreateAsset(mat, matPath);
                    anyCreatedOrUpdated = true;
                }
                else
                {
                    ConfigureUrpLitMaterial(mat, spec);
                    EditorUtility.SetDirty(mat);
                    anyCreatedOrUpdated = true;
                }

                map[spec.Name] = mat;
            }

            if (anyCreatedOrUpdated)
            {
                AssetDatabase.SaveAssets();
            }

            return map;
        }

        private static void ConfigureUrpLitMaterial(Material mat, MaterialSpec spec)
        {
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", spec.BaseColor);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", spec.BaseColor);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", spec.Smoothness);
            }

            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", spec.Metallic);
            }

            if (spec.Emissive)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", spec.EmissionColor);
                }

                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", Color.black);
                }
            }
        }

        private static Material GetSharedOrCreateUrpMaterial(string assetName, Color baseColor)
        {
            string matPath = $"{SharedGreyboxMaterialsFolder}/{assetName}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null)
            {
                return existing;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            BlenderPipelineRules.EnsureAssetFolder(SharedGreyboxMaterialsFolder);
            Material mat = new Material(urpLit);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }

            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material GetSharedOrCreateUrpUnlitMaterial(string assetName, Color baseColor)
        {
            string matPath = $"{SharedGreyboxMaterialsFolder}/{assetName}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null)
            {
                return existing;
            }

            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            BlenderPipelineRules.EnsureAssetFolder(SharedGreyboxMaterialsFolder);
            Material mat = new Material(urpUnlit);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }

            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
            return mat;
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

        private static void ApplyMaterial(GameObject target, Material material)
        {
            if (material != null && target.TryGetComponent(out Renderer renderer))
            {
                renderer.sharedMaterial = material;
            }
        }

        private static bool ConfirmCanSwitchActiveScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isDirty)
            {
                return true;
            }

            // If Bedroom_Blockout itself is open and dirty, we are about to rebuild & overwrite it.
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
