using System;
using System.Collections.Generic;
using System.IO;
using Seamkeep.Core;
using Seamkeep.Player;
using Seamkeep.World;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Seamkeep.Editor
{
    /// <summary>
    /// SEAMKEEP Phase 4R-1 — Socket Prefab Generator, Soft Semi-Realism LookDev Kit,
    /// Calibration Scene Builder (LookDev_SoftSemiRealism.unity), GI Baker, and PlayMode Render Capturer.
    /// </summary>
    [InitializeOnLoad]
    public static class SeamkeepLookDevSetup
    {
        public const string LookDevScenePath = "Assets/_Project/Seamkeep/Scenes/LookDev_SoftSemiRealism.unity";

        private const string SeamkeepRoot = "Assets/_Project/Seamkeep";
        private const string PrefabsSocketsFolder = SeamkeepRoot + "/Prefabs/Sockets";
        private const string DetailMapsFolder = SeamkeepRoot + "/Art/Textures/DetailMaps";
        private const string Cc0TexturesFolder = SeamkeepRoot + "/Art/Textures/CC0";
        private const string MasterMaterialsFolder = SeamkeepRoot + "/Art/Materials/Master";
        private const string DollMaterialsFolder = SeamkeepRoot + "/Art/Materials/SeamDoll";
        private const string AudioSfxFolder = SeamkeepRoot + "/Audio/SFX";
        private const string SettingsFolder = SeamkeepRoot + "/Settings";
        private const string ScenesFolder = SeamkeepRoot + "/Scenes";

        private const string DollFbxPath = SeamkeepSprint1QA.DollFbxPath;
        private const string AnimatorControllerPath = SeamkeepSprint1QA.AnimatorControllerPath;
        private const string MovementConfigPath = SettingsFolder + "/SeamMovementConfig_Default.asset";
        private const string LookDevProfilePath = SettingsFolder + "/LookDev_SoftSemiRealism_Profile.asset";
        private const string LookDevLightingPath = SettingsFolder + "/LookDev_SoftSemiRealism_Lighting.asset";
        private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        private const string DetailFabricPath = DetailMapsFolder + "/T_Detail_WovenFabric_N.png";
        private const string DetailWoodPath = DetailMapsFolder + "/T_Detail_WoodGrain_N.png";
        private const string DetailPlasterPath = DetailMapsFolder + "/T_Detail_PlasterMatte_N.png";

        private const string PrefCapturePending = "Seamkeep_4R1_CapturePending";
        private static bool _captureActive;
        private static float _captureTimer;
        private static int _captureStep;

        static SeamkeepLookDevSetup()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        // =====================================================================
        // Menu Entry Points
        // =====================================================================
        [MenuItem("Tools/Seamkeep/LookDev/1. Build 8 ERD Socket Prefabs", false, 10)]
        public static void BuildAllSocketPrefabs()
        {
            EnsureFolder(PrefabsSocketsFolder);

            CreateSocketPrefab<SeamStitchSocket>(
                "PF_Socket_StitchPoint",
                "bedroom.stitch.fort_flap",
                "zone.bedroom",
                SeamRoadmapPillar.CoreTraversal_4B3,
                "Attach to torn fabric bridges, cardboard flaps, or frayed toys.");

            CreateSocketPrefab<SeamThreadAnchorSocket>(
                "PF_Socket_ThreadAnchor",
                "bedroom.thread.curtain_rod",
                "zone.bedroom",
                SeamRoadmapPillar.CoreTraversal_4B3,
                "Attach to curtain rods, lamp arms, corkboard pins, or brass hooks.");

            CreateSocketPrefab<SeamQuietPerchSocket>(
                "PF_Socket_QuietPerch",
                "bedroom.perch.window_sill",
                "zone.bedroom",
                SeamRoadmapPillar.CoreTraversal_4B3,
                "Calm sit spot ('Duduk & Menikmati Suasana') with camera framing anchor.",
                (go, sock) =>
                {
                    GameObject seat = new GameObject("SeatAnchor");
                    seat.transform.SetParent(go.transform, false);
                    seat.transform.localPosition = Vector3.zero;

                    GameObject camFrame = new GameObject("CameraFramingAnchor");
                    camFrame.transform.SetParent(go.transform, false);
                    camFrame.transform.localPosition = new Vector3(1.1f, 0.95f, -2.6f);
                    camFrame.transform.LookAt(seat.transform.position + Vector3.up * 0.45f);

                    sock.SetChildAnchors(seat.transform, camFrame.transform, "audio.quiet.afternoon_breeze");
                });

            CreateSocketPrefab<SeamWorkshopSocket>(
                "PF_Socket_Workshop",
                "bedroom.workshop.desk_bench",
                "zone.bedroom",
                SeamRoadmapPillar.WorkshopBase_P6,
                "4-Slot Modular Toy Workshop assembly bench & scrap tray marker.",
                (go, sock) =>
                {
                    GameObject assembly = new GameObject("AssemblyAnchor");
                    assembly.transform.SetParent(go.transform, false);
                    assembly.transform.localPosition = Vector3.zero;

                    GameObject scrap = new GameObject("ScrapTrayMarker");
                    scrap.transform.SetParent(go.transform, false);
                    scrap.transform.localPosition = new Vector3(1.45f, 0f, 0.25f);

                    sock.SetChildAnchors(assembly.transform, scrap.transform);
                });

            CreateSocketPrefab<SeamLivingBaseSocket>(
                "PF_Socket_LivingBase",
                "bedroom.base.under_bed",
                "zone.bedroom",
                SeamRoadmapPillar.WorkshopBase_P6,
                "Under-Bed Living Base home radius & emergent toy community idle spots.",
                (go, sock) =>
                {
                    Transform[] spots = new Transform[3];
                    Vector3[] offsets =
                    {
                        new Vector3(-1.4f, 0f, 0.9f),
                        new Vector3(1.3f, 0f, 1.1f),
                        new Vector3(0.2f, 0f, -1.5f)
                    };
                    for (int i = 0; i < 3; i++)
                    {
                        GameObject s = new GameObject($"ToyIdleSpot_0{i + 1}");
                        s.transform.SetParent(go.transform, false);
                        s.transform.localPosition = offsets[i];
                        spots[i] = s.transform;
                    }
                    sock.SetIdleSpots(spots);
                });

            CreateSocketPrefab<SeamSidequestSocket>(
                "PF_Socket_Sidequest",
                "bedroom.sidequest.broken_toy",
                "zone.bedroom",
                SeamRoadmapPillar.CoopWorld_P7,
                "Broken-toy micro-story or heavy co-op interdependence prop trigger.");

            CreateSocketPrefab<SeamZoneExitSocket>(
                "PF_Socket_ZoneExit",
                "bedroom.exit.south_door",
                "zone.bedroom",
                SeamRoadmapPillar.CoopWorld_P7,
                "Additive streaming zone exit portal with clearance bounds.");

            CreateSocketPrefab<SeamPlayArenaSocket>(
                "PF_Socket_PlayArena",
                "bedroom.arena.center_floor",
                "zone.bedroom",
                SeamRoadmapPillar.FreePlay_P8,
                "Play arena bounds for Phase 8 wheeled races & Phase 9 Commander's Thread View.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Seamkeep LookDev] Created/updated all 8 ERD Socket Prefabs under Prefabs/Sockets/.");
        }

        [MenuItem("Tools/Seamkeep/LookDev/2. Upgrade Doll & Master Materials + LookDev Profile", false, 11)]
        public static void UpgradeMaterialsAndPostProfile()
        {
            EnsureFolder(DetailMapsFolder);
            EnsureFolder(MasterMaterialsFolder);
            EnsureFolder(SettingsFolder);

            ConfigureDetailNormalImporter(DetailFabricPath);
            ConfigureDetailNormalImporter(DetailWoodPath);
            ConfigureDetailNormalImporter(DetailPlasterPath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Texture2D detailFabric = AssetDatabase.LoadAssetAtPath<Texture2D>(DetailFabricPath);
            Texture2D detailWood = AssetDatabase.LoadAssetAtPath<Texture2D>(DetailWoodPath);
            Texture2D detailPlaster = AssetDatabase.LoadAssetAtPath<Texture2D>(DetailPlasterPath);

            if (detailFabric == null || detailWood == null || detailPlaster == null)
            {
                Debug.LogError("[Seamkeep LookDev] Missing 512px Detail Normal maps! Run Tools/Python/generate_detail_normal_maps.py first.");
                return;
            }

            UpgradeSeamDollTactileMaterials(detailFabric, detailWood);
            BuildMasterSoftSemiRealismMaterials(detailFabric, detailWood, detailPlaster);
            ConfigureUrpSsaoFor14CmScale();
            EnsureLookDevPostProcessProfile();
            EnsureLookDevLightingSettings();

            AssetDatabase.SaveAssets();
            Debug.Log("[Seamkeep LookDev] Upgraded SK_SeamDoll materials, 4 Master Materials, 14 cm SSAO, and LookDev Post-FX Profile.");
        }

        [MenuItem("Tools/Seamkeep/LookDev/3. Build & Bake LookDev_SoftSemiRealism Scene", false, 12)]
        public static void BuildAndBakeLookDevScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Seamkeep LookDev] Exit PlayMode before building LookDev scene.");
                return;
            }

            BuildAllSocketPrefabs();
            UpgradeMaterialsAndPostProfile();

            EnsureFolder(ScenesFolder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material matWarmOak = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_WarmOak.mat");
            Material matPlaster = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_MattePlaster.mat");
            Material matFabric = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_SoftFabric.mat");
            Material matToyWood = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_SatinToyWood.mat");
            VolumeProfile postProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(LookDevProfilePath);
            LightingSettings lightingSettings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LookDevLightingPath);

            InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            InputActionReference lookActionRef = FindInputActionReference(InputActionsPath, "Player", "Look");
            GameObject dollModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DollFbxPath);
            Avatar dollAvatar = SeamkeepHumanoidAnimBinder.LoadAvatarFromAsset(DollFbxPath);
            RuntimeAnimatorController dollControllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);
            SeamMovementConfig movementConfig = AssetDatabase.LoadAssetAtPath<SeamMovementConfig>(MovementConfigPath);

            if (matWarmOak == null || matPlaster == null || matFabric == null || matToyWood == null
                || dollModelAsset == null || dollAvatar == null || dollControllerAsset == null || movementConfig == null)
            {
                Debug.LogError("[Seamkeep LookDev] Missing required material, doll, or config asset!");
                return;
            }

            // 1. Film-Grade Golden-Bright Afternoon Master Lighting (Warm Sun Key vs Cool Sky Shadow)
            ConfigureMasterAfternoonLighting(lightingSettings);
            BuildGlobalPostVolume(postProfile);
            Camera mainCam = BuildMainCamera();

            // 2. Clean LookDev Studio Stage + Real Window Cutout & Mullions + 4 Calibration Plinths/Spheres + Far Depth Columns
            BuildLookDevStage(matWarmOak, matPlaster, matFabric, matToyWood);

            // 3. Light Probes & Box-Projected Reflection Probe (Luminous Cool Shadows + Crisp Oak Specular)
            BuildLightAndReflectionProbes();

            // 4. Single Authoritative Player_SeamDoll (1/1) + Cinemachine 3 Rig
            GameObject playerRoot = BuildPlayerSeamDoll(
                dollModelAsset,
                dollAvatar,
                dollControllerAsset,
                movementConfig,
                inputActions,
                mainCam.transform,
                out Transform cameraTarget,
                out SeamInputReader inputReader,
                out SeamDollController dollController);

            CinemachineInputAxisController axisCtrl = BuildCinemachineRig(
                cameraTarget,
                lookActionRef,
                movementConfig,
                inputReader,
                dollController,
                out SeamCameraRigController camRig);
            WireCameraController(inputReader, axisCtrl, dollController, camRig);

            // 5. Neat Side Display of All 8 ERD Socket Prefabs (unique lookdev.* socketIds)
            PlaceSampleSocketPrefabs();

            Physics.SyncTransforms();

            bool saved = EditorSceneManager.SaveScene(scene, LookDevScenePath);
            if (!saved)
            {
                Debug.LogError($"[Seamkeep LookDev] Failed to save '{LookDevScenePath}'.");
                return;
            }

            // 6. Bake Mixed GI + Reflection Probe synchronously
            Lightmapping.lightingSettings = lightingSettings;
            bool baked = Lightmapping.Bake();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, LookDevScenePath);

            Selection.activeGameObject = playerRoot;
            Debug.Log($"[Seamkeep LookDev] Built & baked '{LookDevScenePath}' (GI Bake={baked}, lightmaps={LightmapSettings.lightmaps.Length}).");
        }

        [MenuItem("Tools/Seamkeep/LookDev/4. Capture 4R-1 LookDev Renders (PlayMode)", false, 13)]
        public static void StartPlayModeLookDevCapture()
        {
            if (EditorSceneManager.GetActiveScene().path != LookDevScenePath)
            {
                if (!File.Exists(Path.Combine(GetProjectRoot(), LookDevScenePath)))
                {
                    Debug.LogError($"[Seamkeep LookDev] Scene '{LookDevScenePath}' not found. Run step 3 first.");
                    return;
                }
                EditorSceneManager.OpenScene(LookDevScenePath, OpenSceneMode.Single);
            }

            EditorPrefs.SetBool(PrefCapturePending, true);
            if (EditorApplication.isPlaying)
            {
                BeginCapture();
            }
            else
            {
                EditorApplication.isPlaying = true;
            }
        }

        // =====================================================================
        // Socket Prefab Helper
        // =====================================================================
        private static void CreateSocketPrefab<T>(
            string prefabName,
            string defaultSocketId,
            string zoneId,
            SeamRoadmapPillar pillar,
            string designerNote,
            Action<GameObject, T> configure = null) where T : SeamWorldSocketBase
        {
            GameObject root = new GameObject(prefabName);
            try
            {
                T comp = root.AddComponent<T>();
                comp.ConfigureMetadata(defaultSocketId, zoneId, pillar, designerNote);
                configure?.Invoke(root, comp);

                string prefabPath = $"{PrefabsSocketsFolder}/{prefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // =====================================================================
        // Detail Normal Import, SK_SeamDoll Tactile Upgrade & 4 Master Materials
        // =====================================================================
        private static void ConfigureDetailNormalImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                changed = true;
            }
            if (importer.maxTextureSize != 512)
            {
                importer.maxTextureSize = 512;
                changed = true;
            }
            if (importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                changed = true;
            }
            if (importer.filterMode != FilterMode.Trilinear)
            {
                importer.filterMode = FilterMode.Trilinear;
                changed = true;
            }
            if (importer.anisoLevel != 8)
            {
                importer.anisoLevel = 8;
                changed = true;
            }
            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static void UpgradeSeamDollTactileMaterials(Texture2D detailFabric, Texture2D detailWood)
        {
            // Strictly material-only upgrade — ZERO changes to SK_SeamDoll.fbx, rig, bones, or Avatar!
            ApplyDollMaterialDetail("Mat_SeamDoll_Linen",      new Color(0.93f, 0.86f, 0.75f), 0.10f, 0.00f, detailFabric, 0.58f, new Vector2(10f, 10f));
            ApplyDollMaterialDetail("Mat_SeamDoll_Denim",      new Color(0.20f, 0.35f, 0.57f), 0.12f, 0.00f, detailFabric, 0.68f, new Vector2(11f, 11f));
            ApplyDollMaterialDetail("Mat_SeamDoll_Terracotta", new Color(0.82f, 0.33f, 0.22f), 0.09f, 0.00f, detailFabric, 0.74f, new Vector2(8f, 8f));
            ApplyDollMaterialDetail("Mat_SeamDoll_Cream",      new Color(0.95f, 0.91f, 0.82f), 0.11f, 0.00f, detailFabric, 0.58f, new Vector2(9f, 9f));
            ApplyDollMaterialDetail("Mat_SeamDoll_Blush",      new Color(0.88f, 0.50f, 0.44f), 0.08f, 0.00f, detailFabric, 0.42f, new Vector2(9f, 9f));
            ApplyDollMaterialDetail("Mat_SeamDoll_Booties",    new Color(0.32f, 0.19f, 0.13f), 0.14f, 0.00f, detailFabric, 0.55f, new Vector2(10f, 10f));
            ApplyDollMaterialDetail("Mat_SeamDoll_Thread",     new Color(0.95f, 0.82f, 0.46f), 0.14f, 0.00f, detailFabric, 0.52f, new Vector2(12f, 12f));

            // Satin painted/turned wooden back spool + crisp glossy button eyes for unmistakable material contrast!
            ApplyDollMaterialDetail("Mat_SeamDoll_Wood",       new Color(0.58f, 0.37f, 0.20f), 0.42f, 0.00f, detailWood,   0.72f, new Vector2(4f, 4f));
            ApplyDollMaterialDetail("Mat_SeamDoll_ButtonEye",  new Color(0.06f, 0.05f, 0.05f), 0.78f, 0.04f, null,         0.00f, Vector2.one);
        }

        private static void ApplyDollMaterialDetail(
            string matName,
            Color baseColor,
            float smoothness,
            float metallic,
            Texture2D detailNormal,
            float detailNormalScale,
            Vector2 detailTiling)
        {
            string path = $"{DollMaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Debug.LogWarning($"[Seamkeep LookDev] Doll material not found: '{path}'.");
                return;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null && mat.shader != urpLit) mat.shader = urpLit;

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);

            if (detailNormal != null)
            {
                mat.SetTexture("_DetailAlbedoMap", null);
                mat.SetFloat("_DetailAlbedoMapScale", 1.0f);
                mat.SetTextureScale("_DetailAlbedoMap", detailTiling);
                mat.SetTextureOffset("_DetailAlbedoMap", Vector2.zero);
                mat.SetTexture("_DetailNormalMap", detailNormal);
                mat.SetFloat("_DetailNormalMapScale", detailNormalScale);
                mat.EnableKeyword("_DETAIL_MULX2");
                mat.DisableKeyword("_DETAIL_SCALED");
            }
            else
            {
                mat.SetTexture("_DetailNormalMap", null);
                mat.SetFloat("_DetailNormalMapScale", 0f);
                mat.DisableKeyword("_DETAIL_MULX2");
                mat.DisableKeyword("_DETAIL_SCALED");
            }

            EditorUtility.SetDirty(mat);
        }

        private static void BuildMasterSoftSemiRealismMaterials(
            Texture2D detailFabric,
            Texture2D detailWood,
            Texture2D detailPlaster)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Texture2D oakDiff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Floor_WarmOak/diffuse_2k.png");
            Texture2D oakNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Floor_WarmOak/nor_gl_2k.png");
            Texture2D plasterNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Wall_Plaster/nor_gl_2k.png");
            Texture2D fabricDiff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Fabric_Linen/diffuse_2k.png");
            Texture2D fabricNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Fabric_Linen/nor_gl_2k.png");
            Texture2D woodDiff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Wood_Furniture/diffuse_2k.png");
            Texture2D woodNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Wood_Furniture/nor_gl_2k.png");

            // 1. MAT_Master_WarmOak (rich warm oak + T_Detail_WoodGrain_N, Smoothness 0.54 so sunlight glides across!)
            CreateOrUpdateMasterMaterial(
                urpLit, "MAT_Master_WarmOak",
                baseColor: new Color(0.96f, 0.87f, 0.74f),
                baseMap: oakDiff, baseTiling: new Vector2(4f, 5f),
                bumpMap: oakNorm, bumpScale: 0.48f,
                detailNormal: detailWood, detailScale: 0.75f, detailTiling: new Vector2(18f, 22f),
                smoothness: 0.54f, metallic: 0f);

            // 2. MAT_Master_MattePlaster (soft warm off-white #EFE8DC + T_Detail_PlasterMatte_N, Smoothness 0.10)
            CreateOrUpdateMasterMaterial(
                urpLit, "MAT_Master_MattePlaster",
                baseColor: new Color(0.937f, 0.910f, 0.863f), // #EFE8DC
                baseMap: null, baseTiling: new Vector2(2f, 2f),
                bumpMap: plasterNorm, bumpScale: 0.22f,
                detailNormal: detailPlaster, detailScale: 0.82f, detailTiling: new Vector2(10f, 10f),
                smoothness: 0.10f, metallic: 0f);

            // 3. MAT_Master_SoftFabric (muted warm denim + T_Detail_WovenFabric_N, Smoothness 0.09)
            CreateOrUpdateMasterMaterial(
                urpLit, "MAT_Master_SoftFabric",
                baseColor: new Color(0.42f, 0.62f, 0.88f),
                baseMap: fabricDiff, baseTiling: new Vector2(2f, 2f),
                bumpMap: fabricNorm, bumpScale: 0.38f,
                detailNormal: detailFabric, detailScale: 0.78f, detailTiling: new Vector2(9f, 9f),
                smoothness: 0.09f, metallic: 0f);

            // 4. MAT_Master_SatinToyWood (warm painted toy wood + T_Detail_WoodGrain_N, Smoothness 0.38)
            CreateOrUpdateMasterMaterial(
                urpLit, "MAT_Master_SatinToyWood",
                baseColor: new Color(0.84f, 0.52f, 0.34f),
                baseMap: woodDiff, baseTiling: new Vector2(1.5f, 1.5f),
                bumpMap: woodNorm, bumpScale: 0.36f,
                detailNormal: detailWood, detailScale: 0.70f, detailTiling: new Vector2(6f, 6f),
                smoothness: 0.38f, metallic: 0f);
        }

        private static void CreateOrUpdateMasterMaterial(
            Shader urpLit,
            string matName,
            Color baseColor,
            Texture2D baseMap,
            Vector2 baseTiling,
            Texture2D bumpMap,
            float bumpScale,
            Texture2D detailNormal,
            float detailScale,
            Vector2 detailTiling,
            float smoothness,
            float metallic)
        {
            string path = $"{MasterMaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTextureScale("_BaseMap", baseTiling);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);

            mat.SetTexture("_MetallicGlossMap", null);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);

            if (bumpMap != null)
            {
                mat.SetTexture("_BumpMap", bumpMap);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (detailNormal != null)
            {
                mat.SetTexture("_DetailAlbedoMap", null);
                mat.SetFloat("_DetailAlbedoMapScale", 1.0f);
                mat.SetTextureScale("_DetailAlbedoMap", detailTiling);
                mat.SetTextureOffset("_DetailAlbedoMap", Vector2.zero);
                mat.SetTexture("_DetailNormalMap", detailNormal);
                mat.SetFloat("_DetailNormalMapScale", detailScale);
                mat.EnableKeyword("_DETAIL_MULX2");
                mat.DisableKeyword("_DETAIL_SCALED");
            }

            EditorUtility.SetDirty(mat);
        }

        // =====================================================================
        // URP 14 cm Scale SSAO & Soft Semi-Realism Post-Processing Profile
        // =====================================================================
        private static void ConfigureUrpSsaoFor14CmScale()
        {
            ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PcRendererPath);
            if (rendererData == null)
            {
                Debug.LogWarning($"[Seamkeep LookDev] Could not find URP Renderer at '{PcRendererPath}'.");
                return;
            }

            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                ScriptableRendererFeature feat = rendererData.rendererFeatures[i];
                if (feat == null) continue;
                if (feat.GetType().Name.IndexOf("ScreenSpaceAmbientOcclusion", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    feat.SetActive(true);
                    SerializedObject so = new SerializedObject(feat);
                    SerializedProperty settings = so.FindProperty("m_Settings");
                    if (settings != null)
                    {
                        SetPropBool(settings, "Downsample", true);
                        SetPropBool(settings, "AfterOpaque", true); // Crisp contact AO in Soft Semi-Realism
                        SetPropInt(settings, "Source", 1);          // DepthNormals
                        SetPropInt(settings, "NormalSamples", 1);   // Medium
                        SetPropFloat(settings, "Intensity", 0.48f);
                        SetPropFloat(settings, "DirectLightingStrength", 0.10f);
                        SetPropFloat(settings, "Radius", 0.35f);    // Tight 14 cm doll-scale radius!
                        SetPropInt(settings, "Samples", 1);         // Medium
                        SetPropInt(settings, "BlurQuality", 0);     // High bilateral
                        SetPropFloat(settings, "Falloff", 75f);
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feat);
                    EditorUtility.SetDirty(rendererData);
                    break;
                }
            }
        }

        private static VolumeProfile EnsureLookDevPostProcessProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(LookDevProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, LookDevProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tonemap)) tonemap = profile.Add<Tonemapping>(overrides: true);
            tonemap.active = true;
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(overrides: true);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.20f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.18f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(overrides: true);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.10f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 8.0f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 6.0f;

            if (!profile.TryGet(out Vignette vignette)) vignette = profile.Add<Vignette>(overrides: true);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.12f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.48f;

            if (!profile.TryGet(out DepthOfField dof)) dof = profile.Add<DepthOfField>(overrides: true);
            dof.active = true;
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Gaussian;
            dof.gaussianStart.overrideState = true;
            dof.gaussianStart.value = 14.0f;
            dof.gaussianEnd.overrideState = true;
            dof.gaussianEnd.value = 34.0f;
            dof.gaussianMaxRadius.overrideState = true;
            dof.gaussianMaxRadius.value = 0.95f;
            dof.highQualitySampling.overrideState = true;
            dof.highQualitySampling.value = true;

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static LightingSettings EnsureLookDevLightingSettings()
        {
            LightingSettings ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LookDevLightingPath);
            if (ls == null)
            {
                ls = new LightingSettings();
                AssetDatabase.CreateAsset(ls, LookDevLightingPath);
            }

            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
            ls.lightmapMaxSize = 512;
            ls.lightmapResolution = 8f;
            ls.lightmapPadding = 4;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 128;
            ls.environmentSampleCount = 64;
            ls.maxBounces = 2;
            ls.ao = true;
            ls.aoMaxDistance = 0.85f;
            ls.aoExponentDirect = 0.45f;
            ls.aoExponentIndirect = 0.85f;
            ls.lightmapCompression = LightmapCompression.NormalQuality;

            EditorUtility.SetDirty(ls);
            return ls;
        }

        // =====================================================================
        // Master Golden-Bright Afternoon Lighting & Studio Stage Geometry
        // =====================================================================
        private static void ConfigureMasterAfternoonLighting(LightingSettings lightingSettings)
        {
            Lightmapping.lightingSettings = lightingSettings;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Cool-Soft Sky Gradient scaled by 0.78 intensity: true Warm Key vs Cool Shadow depth!
            const float ambScale = 0.78f;
            RenderSettings.ambientSkyColor = new Color(0.608f, 0.722f, 0.847f) * ambScale;     // #9BB8D8
            RenderSettings.ambientEquatorColor = new Color(0.875f, 0.831f, 0.769f) * ambScale; // #DFD4C4
            RenderSettings.ambientGroundColor = new Color(0.494f, 0.416f, 0.345f) * ambScale;  // #7E6A58
            RenderSettings.ambientIntensity = ambScale;
            RenderSettings.fog = false;

            GameObject root = new GameObject("LookDev_Lighting");

            // Single Authoritative Warm Afternoon Key Sun (1 Directional Shadow Caster, 0 Local Shadow Casters)
            GameObject sunGo = new GameObject("Sun_GoldenAfternoon_Key");
            sunGo.transform.SetParent(root.transform, false);
            // Shines from West-South-Up (+X, +Z direction) right through our West Window Mullion Cutout!
            sunGo.transform.rotation = Quaternion.Euler(30f, 58f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.color = new Color(1.000f, 0.894f, 0.737f); // #FFE4BC warm golden afternoon sun
            sun.intensity = 2.80f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.62f;
            sun.shadowBias = 0.035f;
            sun.shadowNormalBias = 0.24f;
            RenderSettings.sun = sun;
        }

        private static void BuildGlobalPostVolume(VolumeProfile profile)
        {
            GameObject volGo = new GameObject("Global_PostProcessVolume");
            volGo.layer = 0;
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.weight = 1f;
            vol.sharedProfile = profile;
        }

        private static Camera BuildMainCamera()
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 1.88f, -3.85f);
            camGo.transform.LookAt(new Vector3(0f, 1.15f, 0f), Vector3.up);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.608f, 0.722f, 0.847f, 1f); // Soft cool sky #9BB8D8
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 200f;
            cam.allowHDR = true;
            cam.allowMSAA = false;

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();

            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
                camData.renderShadows = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            return cam;
        }

        private static void BuildLookDevStage(Material matWarmOak, Material matPlaster, Material matFabric, Material matToyWood)
        {
            GameObject stageRoot = new GameObject("LookDev_Stage");

            // 1. Warm Oak Floor Platform (top flush at Y = 0.000)
            GameObject floor = CreateStaticBox(
                "Stage_WarmOak_Floor", stageRoot.transform,
                new Vector3(0f, -0.25f, 10f), new Vector3(26f, 0.50f, 52f),
                matWarmOak, addCollider: true);
            SeamSurfaceTag floorSurface = floor.AddComponent<SeamSurfaceTag>();
            SerializedObject surfSo = new SerializedObject(floorSurface);
            surfSo.FindProperty("surfaceKind").enumValueIndex = (int)SeamSurfaceKind.Wood;
            surfSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. West Wall with Real Architectural Window Cutout & Mullions (casts sunlit golden window patches!)
            //    Wall plane at X = -6.8, spanning Z = -8..+14, Y = 0..10
            //    Window opening: Z = -4.2..+4.2, Y = 1.6..7.6 (sun at 30 deg pitch, 58 deg yaw streams directly onto doll & spheres!)
            GameObject windowWall = new GameObject("Stage_WindowWall_West");
            windowWall.transform.SetParent(stageRoot.transform, false);
            CreateStaticBox("Wall_West_SillLower", windowWall.transform, new Vector3(-6.8f, 0.80f, 3.0f), new Vector3(0.45f, 1.60f, 22f), matPlaster, true);
            CreateStaticBox("Wall_West_HeaderUpper", windowWall.transform, new Vector3(-6.8f, 8.80f, 3.0f), new Vector3(0.45f, 2.40f, 22f), matPlaster, true);
            CreateStaticBox("Wall_West_PillarSouth", windowWall.transform, new Vector3(-6.8f, 4.60f, -6.1f), new Vector3(0.45f, 6.00f, 3.8f), matPlaster, true);
            CreateStaticBox("Wall_West_PillarNorth", windowWall.transform, new Vector3(-6.8f, 4.60f, 9.1f), new Vector3(0.45f, 6.00f, 9.8f), matPlaster, true);

            // Architectural wooden window frame & mullions (crisp sunlit gobo pattern on floor!)
            CreateStaticBox("Window_SillLedge", windowWall.transform, new Vector3(-6.52f, 1.64f, 0.0f), new Vector3(0.68f, 0.14f, 8.6f), matToyWood, true);
            CreateStaticBox("Window_TopFrame", windowWall.transform, new Vector3(-6.68f, 7.56f, 0.0f), new Vector3(0.32f, 0.16f, 8.5f), matToyWood, false);
            CreateStaticBox("Window_Mullion_V1", windowWall.transform, new Vector3(-6.70f, 4.60f, -1.4f), new Vector3(0.18f, 5.95f, 0.18f), matToyWood, false);
            CreateStaticBox("Window_Mullion_V2", windowWall.transform, new Vector3(-6.70f, 4.60f, 1.4f), new Vector3(0.18f, 5.95f, 0.18f), matToyWood, false);
            CreateStaticBox("Window_Mullion_H1", windowWall.transform, new Vector3(-6.70f, 4.60f, 0.0f), new Vector3(0.18f, 0.18f, 8.4f), matToyWood, false);

            // Baseboard trim along West wall
            CreateStaticBox("Wall_West_Baseboard", windowWall.transform, new Vector3(-6.54f, 0.24f, 3.0f), new Vector3(0.08f, 0.48f, 22f), matToyWood, false);

            // 3. North Corner Backdrop Wall with Wide Open Gallery Archway (reveals distant DoF depth markers!)
            GameObject northWall = new GameObject("Stage_BackdropCorner_North");
            northWall.transform.SetParent(stageRoot.transform, false);
            // Left solid corner catching sunlit & shadowed plaster tones cleanly behind the doll
            CreateStaticBox("Wall_North_LeftCorner", northWall.transform, new Vector3(-3.0f, 5.0f, 9.6f), new Vector3(7.6f, 10.0f, 0.45f), matPlaster, true);
            CreateStaticBox("Wall_North_LeftBaseboard", northWall.transform, new Vector3(-3.0f, 0.24f, 9.34f), new Vector3(7.6f, 0.48f, 0.08f), matToyWood, false);
            // Right framing pier (opening X = +0.8 .. +6.4 looks straight down the gallery to Z = 22..36 UU!)
            CreateStaticBox("Wall_North_RightPier", northWall.transform, new Vector3(9.4f, 5.0f, 9.6f), new Vector3(6.0f, 10.0f, 0.45f), matPlaster, true);
            CreateStaticBox("Wall_North_ArchLintel", northWall.transform, new Vector3(3.6f, 8.4f, 9.6f), new Vector3(5.6f, 3.2f, 0.45f), matPlaster, false);

            // 4. Four Material Calibration Stations (Plinth + Smooth Sphere + Micro-Block resting flush on floor!)
            GameObject calRoot = new GameObject("Material_Calibration_Stations");
            calRoot.transform.SetParent(stageRoot.transform, false);

            CreateCalibrationStation("Cal_01_WarmOak",      calRoot.transform, new Vector3(-3.6f, 0f, 3.6f), matWarmOak, matPlaster);
            CreateCalibrationStation("Cal_02_MattePlaster", calRoot.transform, new Vector3(-1.5f, 0f, 4.4f), matPlaster, matToyWood);
            CreateCalibrationStation("Cal_03_SoftFabric",   calRoot.transform, new Vector3( 1.6f, 0f, 4.4f), matFabric,  matPlaster);
            CreateCalibrationStation("Cal_04_SatinToyWood", calRoot.transform, new Vector3( 3.7f, 0f, 3.6f), matToyWood, matPlaster);

            // 5. Distant Miniature Depth-of-Field Reference Columns & Blocks (Z = 22..34 UU)
            GameObject dofRoot = new GameObject("DepthOfField_FarBackdrop");
            dofRoot.transform.SetParent(stageRoot.transform, false);
            CreateStaticBox("Far_Pillar_Left",    dofRoot.transform, new Vector3(1.2f, 3.5f, 22.0f), new Vector3(1.1f, 7.0f, 1.1f), matPlaster, true);
            CreateStaticBox("Far_Pillar_Right",   dofRoot.transform, new Vector3(5.6f, 3.5f, 25.5f), new Vector3(1.1f, 7.0f, 1.1f), matPlaster, true);
            CreateStaticBox("Far_ToyBlock_A",     dofRoot.transform, new Vector3(3.2f, 0.9f, 24.0f), new Vector3(1.8f, 1.8f, 1.8f), matToyWood, true);
            CreateStaticBox("Far_FabricCube_B",   dofRoot.transform, new Vector3(4.2f, 0.7f, 28.0f), new Vector3(1.4f, 1.4f, 1.4f), matFabric, true);
            CreateStaticBox("Far_BackWall",       dofRoot.transform, new Vector3(4.0f, 5.0f, 34.0f), new Vector3(28f, 10.0f, 0.5f), matPlaster, true);
        }

        private static void CreateCalibrationStation(
            string name,
            Transform parent,
            Vector3 floorPos,
            Material sampleMat,
            Material plinthMat)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);
            group.transform.position = floorPos;

            // Low solid plinth flush at Y = 0..0.60
            CreateStaticBox("Plinth", group.transform, new Vector3(0f, 0.30f, 0f), new Vector3(1.05f, 0.60f, 1.05f), plinthMat, true);

            // Calibration sphere resting flush on top of plinth (Y = 0.60 + 0.42 = 1.02)
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "SampleSphere";
            sphere.transform.SetParent(group.transform, false);
            sphere.transform.localPosition = new Vector3(0f, 1.02f, 0f);
            sphere.transform.localScale = Vector3.one * 0.84f;
            sphere.GetComponent<Renderer>().sharedMaterial = sampleMat;
            GameObjectUtility.SetStaticEditorFlags(sphere, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);

            // Small angled sample block resting flush on oak floor right in front (tests contact SSAO & flat specular)
            GameObject block = CreateStaticBox(
                "SampleBlock", group.transform,
                new Vector3(0.42f, 0.18f, -0.72f), new Vector3(0.36f, 0.36f, 0.36f),
                sampleMat, addCollider: true);
            block.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);
        }

        private static GameObject CreateStaticBox(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 scale,
            Material mat,
            bool addCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            if (!addCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }

            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        private static void BuildLightAndReflectionProbes()
        {
            GameObject probesRoot = new GameObject("LookDev_Probes");

            // Dense 3D LightProbeGroup covering sunlit patches, shadow transitions, doll & calibration stations
            GameObject lpgGo = new GameObject("LookDev_LightProbeGroup");
            lpgGo.transform.SetParent(probesRoot.transform, false);
            LightProbeGroup lpg = lpgGo.AddComponent<LightProbeGroup>();
            List<Vector3> pts = new List<Vector3>();
            float[] xs = { -5.5f, -3.2f, -1.0f, 1.0f, 3.2f, 5.5f };
            float[] zs = { -3.5f, -1.0f, 1.2f, 3.6f, 6.2f, 8.5f };
            float[] ys = { 0.35f, 1.35f, 3.20f };
            for (int yi = 0; yi < ys.Length; yi++)
            {
                for (int zi = 0; zi < zs.Length; zi++)
                {
                    for (int xi = 0; xi < xs.Length; xi++)
                    {
                        pts.Add(new Vector3(xs[xi], ys[yi], zs[zi]));
                    }
                }
            }
            lpg.probePositions = pts.ToArray();

            // Box-projected baked ReflectionProbe for oak floor sheen & glossy button eyes
            GameObject rpGo = new GameObject("LookDev_ReflectionProbe");
            rpGo.transform.SetParent(probesRoot.transform, false);
            rpGo.transform.position = new Vector3(0.0f, 2.2f, 2.0f);
            ReflectionProbe rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.boxProjection = true;
            rp.size = new Vector3(16f, 8f, 18f);
            rp.resolution = 256;
            rp.hdr = true;
            rp.intensity = 1.0f;
            rp.clearFlags = ReflectionProbeClearFlags.SolidColor;
            rp.backgroundColor = new Color(0.608f, 0.722f, 0.847f, 1f);
        }

        private static void PlaceSampleSocketPrefabs()
        {
            GameObject root = new GameObject("ERD_Socket_Samples");
            (string prefabName, string id, Vector3 pos)[] samples =
            {
                ("PF_Socket_StitchPoint",  "lookdev.stitch.sample",    new Vector3(7.6f, 0.0f, -5.0f)),
                ("PF_Socket_ThreadAnchor", "lookdev.thread.sample",    new Vector3(7.6f, 3.2f, -2.5f)),
                ("PF_Socket_QuietPerch",   "lookdev.perch.sample",     new Vector3(7.6f, 0.0f,  0.0f)),
                ("PF_Socket_Workshop",     "lookdev.workshop.sample",  new Vector3(7.6f, 0.0f,  2.8f)),
                ("PF_Socket_LivingBase",   "lookdev.base.sample",      new Vector3(11.5f, 0.0f, -2.5f)),
                ("PF_Socket_Sidequest",    "lookdev.sidequest.sample", new Vector3(7.6f, 0.0f,  6.2f)),
                ("PF_Socket_ZoneExit",     "lookdev.exit.sample",      new Vector3(11.5f, 0.0f,  4.0f)),
                ("PF_Socket_PlayArena",    "lookdev.arena.sample",     new Vector3(0.0f, 0.0f, 16.0f)),
            };

            for (int i = 0; i < samples.Length; i++)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsSocketsFolder}/{samples[i].prefabName}.prefab");
                if (asset == null) continue;
                GameObject inst = PrefabUtility.InstantiatePrefab(asset) as GameObject;
                if (inst == null) continue;
                inst.transform.SetParent(root.transform, false);
                inst.transform.position = samples[i].pos;

                SeamWorldSocketBase sock = inst.GetComponent<SeamWorldSocketBase>();
                if (sock != null)
                {
                    SerializedObject so = new SerializedObject(sock);
                    so.FindProperty("socketId").stringValue = samples[i].id;
                    so.FindProperty("houseZoneId").stringValue = "zone.lookdev";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        // =====================================================================
        // Player_SeamDoll & Cinemachine 3 Rig Wiring (Identical to Gym Baseline)
        // =====================================================================
        private static GameObject BuildPlayerSeamDoll(
            GameObject dollModelAsset,
            Avatar dollAvatar,
            RuntimeAnimatorController animatorController,
            SeamMovementConfig movementConfig,
            InputActionAsset inputActions,
            Transform mainCameraTransform,
            out Transform cameraTarget,
            out SeamInputReader inputReader,
            out SeamDollController controller)
        {
            SeamkeepMCPDiagnostics.PurgeExistingDollsAndLeakedClones();

            GameObject playerRoot = new GameObject("Player_SeamDoll");
            playerRoot.tag = "Player";
            // Placed right in the golden sunlit window-mullion patch!
            playerRoot.transform.position = new Vector3(-0.35f, movementConfig.SkinWidth, 0.25f);
            playerRoot.transform.rotation = Quaternion.Euler(0f, 155f, 0f);

            CharacterController cc = playerRoot.AddComponent<CharacterController>();
            cc.height = movementConfig.ControllerHeight;
            cc.radius = movementConfig.ControllerRadius;
            cc.center = new Vector3(0f, movementConfig.ControllerHeight * 0.5f, 0f);
            cc.skinWidth = movementConfig.SkinWidth;
            cc.stepOffset = movementConfig.StepOffset;
            cc.slopeLimit = movementConfig.SlopeLimit;

            GameObject visualRoot = new GameObject("Visual");
            visualRoot.transform.SetParent(playerRoot.transform, false);
            visualRoot.transform.localPosition = new Vector3(0f, -movementConfig.SkinWidth, 0f);
            visualRoot.transform.localRotation = Quaternion.identity;
            visualRoot.transform.localScale = Vector3.one;

            GameObject dollInstance = PrefabUtility.InstantiatePrefab(dollModelAsset) as GameObject ?? UnityEngine.Object.Instantiate(dollModelAsset);
            dollInstance.name = "SK_SeamDoll";
            dollInstance.transform.SetParent(visualRoot.transform, false);
            dollInstance.transform.localPosition = Vector3.zero;
            dollInstance.transform.localRotation = Quaternion.identity;
            dollInstance.transform.localScale = Vector3.one;

            Animator animator = dollInstance.GetComponent<Animator>() ?? dollInstance.AddComponent<Animator>();
            animator.avatar = dollAvatar;
            animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            SkinnedMeshRenderer smr = dollInstance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) smr.updateWhenOffscreen = true;

            GameObject camTargetGo = new GameObject("CameraTarget");
            camTargetGo.transform.SetParent(playerRoot.transform, false);
            camTargetGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            cameraTarget = camTargetGo.transform;

            inputReader = playerRoot.AddComponent<SeamInputReader>();
            SerializedObject inputSo = new SerializedObject(inputReader);
            inputSo.FindProperty("inputActions").objectReferenceValue = inputActions;
            inputSo.FindProperty("lockCursorOnPlay").boolValue = true;
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            controller = playerRoot.AddComponent<SeamDollController>();
            SerializedObject ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("config").objectReferenceValue = movementConfig;
            ctrlSo.FindProperty("inputReader").objectReferenceValue = inputReader;
            ctrlSo.FindProperty("visualRoot").objectReferenceValue = visualRoot.transform;
            ctrlSo.FindProperty("cameraTarget").objectReferenceValue = cameraTarget;
            ctrlSo.FindProperty("cameraTransform").objectReferenceValue = mainCameraTransform;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            SeamDollAnimatorBridge bridge = playerRoot.AddComponent<SeamDollAnimatorBridge>();
            SerializedObject bridgeSo = new SerializedObject(bridge);
            bridgeSo.FindProperty("controller").objectReferenceValue = controller;
            bridgeSo.FindProperty("animator").objectReferenceValue = animator;
            bridgeSo.FindProperty("torsoBankBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Spine");
            bridgeSo.FindProperty("headLookBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Head");
            bridgeSo.ApplyModifiedPropertiesWithoutUndo();

            SeamDollAnimatorIKRelay ikRelay = dollInstance.GetComponent<SeamDollAnimatorIKRelay>() ?? dollInstance.AddComponent<SeamDollAnimatorIKRelay>();
            ikRelay.Bind(bridge);

            SeamStudioHud hud = playerRoot.AddComponent<SeamStudioHud>();
            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("inputReader").objectReferenceValue = inputReader;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            SeamDollSoulFX soulFx = playerRoot.AddComponent<SeamDollSoulFX>();
            SerializedObject soulSo = new SerializedObject(soulFx);
            soulSo.FindProperty("controller").objectReferenceValue = controller;
            soulSo.FindProperty("eyeLeftBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Eye_L");
            soulSo.FindProperty("eyeRightBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Eye_R");
            soulSo.FindProperty("scarfBone1").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Scarf_01");
            soulSo.FindProperty("scarfBone2").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Scarf_02");
            soulSo.FindProperty("pomPomBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "PomPom");
            soulSo.ApplyModifiedPropertiesWithoutUndo();

            WireFoleyAudio(playerRoot, controller, animator);
            return playerRoot;
        }

        private static void WireFoleyAudio(GameObject playerRoot, SeamDollController controller, Animator animator)
        {
            AudioSource oneShot = playerRoot.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            oneShot.spatialBlend = 0f;

            AudioSource scrape = playerRoot.AddComponent<AudioSource>();
            scrape.playOnAwake = false;
            scrape.loop = true;
            scrape.spatialBlend = 0f;

            SeamDollFoleyAudio foley = playerRoot.AddComponent<SeamDollFoleyAudio>();
            SerializedObject so = new SerializedObject(foley);
            so.FindProperty("controller").objectReferenceValue = controller;
            so.FindProperty("animator").objectReferenceValue = animator;
            so.FindProperty("oneShotSource").objectReferenceValue = oneShot;
            so.FindProperty("pushScrapeSource").objectReferenceValue = scrape;
            AssignAudioArray(so.FindProperty("woodSteps"), "SFX_Step_Wood_01", "SFX_Step_Wood_02", "SFX_Step_Wood_03");
            AssignAudioArray(so.FindProperty("rugSteps"), "SFX_Step_Rug_01", "SFX_Step_Rug_02", "SFX_Step_Rug_03");
            AssignAudioArray(so.FindProperty("cardboardSteps"), "SFX_Step_Cardboard_01", "SFX_Step_Cardboard_02", "SFX_Step_Cardboard_03");
            AssignAudioArray(so.FindProperty("clothSteps"), "SFX_Step_Cloth_01", "SFX_Step_Cloth_02", "SFX_Step_Cloth_03");
            AssignAudioArray(so.FindProperty("paperSteps"), "SFX_Step_Paper_01", "SFX_Step_Paper_02", "SFX_Step_Paper_03");
            so.FindProperty("jumpPuffClip").objectReferenceValue = LoadSfx("SFX_Jump_ClothPuff");
            so.FindProperty("landThumpClip").objectReferenceValue = LoadSfx("SFX_Land_SoftThump");
            so.FindProperty("ledgeRustleClip").objectReferenceValue = LoadSfx("SFX_Ledge_ClothRustle");
            so.FindProperty("pushWoodScrapeLoop").objectReferenceValue = LoadSfx("SFX_Push_WoodScrape_Loop");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AssignAudioArray(SerializedProperty prop, params string[] names)
        {
            if (prop == null) return;
            prop.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = LoadSfx(names[i]);
            }
        }

        private static AudioClip LoadSfx(string name)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioSfxFolder}/{name}.wav");
        }

        private static CinemachineInputAxisController BuildCinemachineRig(
            Transform cameraTarget,
            InputActionReference lookActionRef,
            SeamMovementConfig movementConfig,
            SeamInputReader inputReader,
            SeamDollController dollController,
            out SeamCameraRigController rigController)
        {
            GameObject rigGo = new GameObject("CM_SeamkeepCamera");
            rigGo.transform.position = new Vector3(0f, 1.88f, -3.85f);

            CinemachineCamera vcam = rigGo.AddComponent<CinemachineCamera>();
            vcam.Target = new CameraTarget { TrackingTarget = cameraTarget, LookAtTarget = cameraTarget, CustomLookAtTarget = false };
            vcam.Lens = LensSettings.Default;
            vcam.Lens.FieldOfView = 50f;
            vcam.Lens.NearClipPlane = 0.08f;
            vcam.Lens.FarClipPlane = 200f;

            CinemachineOrbitalFollow orbital = rigGo.AddComponent<CinemachineOrbitalFollow>();
            orbital.TargetOffset = Vector3.zero;
            orbital.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            orbital.Radius = movementConfig.CameraBaseRadius;
            orbital.TrackerSettings = new TrackerSettings
            {
                BindingMode = BindingMode.WorldSpace,
                PositionDamping = new Vector3(0.05f, 0.09f, 0.05f),
                AngularDampingMode = AngularDampingMode.Euler,
                RotationDamping = Vector3.zero,
                QuaternionDamping = 0f
            };
            orbital.HorizontalAxis = new InputAxis
            {
                Value = 0f, Center = 0f, Range = new Vector2(-180f, 180f), Wrap = true,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };
            orbital.VerticalAxis = new InputAxis
            {
                Value = 11f, Center = 11f, Range = new Vector2(-10f, 58f), Wrap = false,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };
            orbital.RadialAxis = new InputAxis
            {
                Value = 1f, Center = 1f, Range = new Vector2(1f, 1f), Wrap = false,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };

            CinemachineRotationComposer composer = rigGo.AddComponent<CinemachineRotationComposer>();
            composer.CenterOnActivate = true;
            composer.TargetOffset = Vector3.zero;
            composer.Damping = new Vector2(0.02f, 0.02f);
            ScreenComposerSettings comp = ScreenComposerSettings.Default;
            comp.ScreenPosition = new Vector2(0f, 0.04f);
            composer.Composition = comp;

            CinemachineDeoccluder deoccluder = rigGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = ~0;
            deoccluder.IgnoreTag = "Player";
            deoccluder.TransparentLayers = 0;
            deoccluder.MinimumDistanceFromTarget = 0.5f;
            deoccluder.AvoidObstacles = new CinemachineDeoccluder.ObstacleAvoidance
            {
                Enabled = true, DistanceLimit = 0f, MinimumOcclusionTime = 0f, CameraRadius = 0.25f,
                UseFollowTarget = new CinemachineDeoccluder.ObstacleAvoidance.FollowTargetSettings { Enabled = false, YOffset = 0f },
                Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward,
                MaximumEffort = 4, SmoothingTime = 0f, Damping = 0.25f, DampingWhenOccluded = 0.10f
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
                    ctrl.Enabled = true; ctrl.Input.InputAction = lookActionRef; ctrl.Input.Gain = 1.0f;
                    ctrl.Input.CancelDeltaTime = false; ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0f, DecelTime = 0f };
                }
                else if (ctrl.Name == "Look Orbit Y")
                {
                    ctrl.Enabled = true; ctrl.Input.InputAction = lookActionRef; ctrl.Input.Gain = -1.0f;
                    ctrl.Input.CancelDeltaTime = false; ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0f, DecelTime = 0f };
                }
                else
                {
                    ctrl.Enabled = false; ctrl.Input.InputAction = null;
                }
            }

            rigController = rigGo.AddComponent<SeamCameraRigController>();
            SerializedObject rigSo = new SerializedObject(rigController);
            rigSo.FindProperty("config").objectReferenceValue = movementConfig;
            rigSo.FindProperty("inputReader").objectReferenceValue = inputReader;
            rigSo.FindProperty("dollController").objectReferenceValue = dollController;
            rigSo.FindProperty("vcam").objectReferenceValue = vcam;
            rigSo.FindProperty("orbitalFollow").objectReferenceValue = orbital;
            rigSo.FindProperty("rotationComposer").objectReferenceValue = composer;
            rigSo.FindProperty("axisController").objectReferenceValue = axisController;
            rigSo.ApplyModifiedPropertiesWithoutUndo();
            return axisController;
        }

        private static void WireCameraController(
            SeamInputReader reader,
            CinemachineInputAxisController axisCtrl,
            SeamDollController dollController,
            SeamCameraRigController camRig)
        {
            SerializedObject so = new SerializedObject(reader);
            so.FindProperty("cameraInputController").objectReferenceValue = axisCtrl;
            so.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject ctrlSo = new SerializedObject(dollController);
            ctrlSo.FindProperty("cameraRig").objectReferenceValue = camRig;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // Live PlayMode LookDev Render Capture (2 Sharp Verification Renders)
        // =====================================================================
        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && EditorPrefs.GetBool(PrefCapturePending, false))
            {
                EditorPrefs.DeleteKey(PrefCapturePending);
                BeginCapture();
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                _captureActive = false;
                EditorApplication.update -= TickCapture;
            }
        }

        private static void BeginCapture()
        {
            _captureActive = true;
            _captureTimer = 0f;
            _captureStep = 0;
            EditorApplication.update += TickCapture;
        }

        private static void TickCapture()
        {
            if (!_captureActive || !EditorApplication.isPlaying) return;
            _captureTimer += Mathf.Min(Time.deltaTime, 0.05f);

            // Wait 0.45s so Idle animation settles naturally out of bind pose
            if (_captureStep == 0 && _captureTimer >= 0.45f)
            {
                _captureStep = 1;
                CapturePhase4R1Renders();
                _captureActive = false;
                EditorApplication.update -= TickCapture;
                EditorApplication.isPlaying = false;
            }
        }

        private static void CapturePhase4R1Renders()
        {
            SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
            if (doll == null)
            {
                Debug.LogError("[Seamkeep LookDev] Capture aborted: Player_SeamDoll not found.");
                return;
            }

            Vector3 dp = doll.transform.position;
            Vector3 fwd = doll.transform.forward;
            Vector3 right = doll.transform.right;

            GameObject camGo = new GameObject("__Seamkeep_LookDevCaptureCam");
            camGo.hideFlags = HideFlags.DontSave;
            Camera capCam = camGo.AddComponent<Camera>();
            capCam.enabled = false;
            capCam.cameraType = CameraType.Game;
            capCam.clearFlags = CameraClearFlags.SolidColor;
            capCam.backgroundColor = new Color(0.608f, 0.722f, 0.847f, 1f);
            capCam.cullingMask = ~0;
            capCam.nearClipPlane = 0.05f;
            capCam.farClipPlane = 180f;
            capCam.allowHDR = true;
            capCam.allowMSAA = false;

            UniversalAdditionalCameraData camData = capCam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            try
            {
                string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
                Directory.CreateDirectory(qaDir);

                // Render 1: High-res 2-panel Doll Fabric & Material Contrast Close-Up (Front-3/4 + Back-3/4 wooden spool)
                Vector3 chestFocus = new Vector3(dp.x, dp.y + 0.92f, dp.z);
                Vector3 frontCamPos = chestFocus + fwd * 1.66f - right * 0.44f + Vector3.up * 0.14f;
                Vector3 backFocus = new Vector3(dp.x, dp.y + 0.88f, dp.z);
                Vector3 backCamPos = backFocus - fwd * 1.56f + right * 0.52f + Vector3.up * 0.18f;

                Color32[] leftPanel = RenderPixels(capCam, frontCamPos, chestFocus, 34f, 800, 900);
                Color32[] rightPanel = RenderPixels(capCam, backCamPos, backFocus, 34f, 800, 900);
                string closeupPath = Path.Combine(qaDir, "phase4r1_doll_fabric_closeup.png");
                WriteSideBySidePng(leftPanel, rightPanel, 800, 900, closeupPath);

                // Render 2: Master Lighting Calibration Shot (Sunlit window mullions on WarmOak, cool shadows, 4 spheres, SSAO & miniature DoF)
                Vector3 wideCamPos = new Vector3(-0.15f, 2.05f, -4.65f);
                Vector3 wideTarget = new Vector3(0.45f, 1.05f, 3.80f);
                string calPath = Path.Combine(qaDir, "phase4r1_lighting_calibration.png");
                RenderSinglePng(capCam, wideCamPos, wideTarget, 44f, 1600, 900, calPath);

                Debug.Log($"[Seamkeep LookDev] Captured LookDev renders: '{closeupPath}' & '{calPath}'.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static Color32[] RenderPixels(Camera cam, Vector3 pos, Vector3 lookAt, float fov, int w, int h)
        {
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);
            RenderTexture prev = RenderTexture.active;
            try
            {
                rt.Create();
                cam.fieldOfView = fov;
                cam.transform.position = pos;
                cam.transform.LookAt(lookAt, Vector3.up);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false, false);
                cam.targetTexture = null;
                return tex.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void RenderSinglePng(Camera cam, Vector3 pos, Vector3 lookAt, float fov, int w, int h, string path)
        {
            Color32[] pixels = RenderPixels(cam, pos, lookAt, fov, w, h);
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void WriteSideBySidePng(Color32[] left, Color32[] right, int panelW, int panelH, string path)
        {
            Texture2D tex = new Texture2D(panelW * 2, panelH, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                tex.SetPixels32(0, 0, panelW, panelH, left);
                tex.SetPixels32(panelW, 0, panelW, panelH, right);
                Color32 div = new Color32(30, 28, 26, 255);
                for (int y = 0; y < panelH; y++)
                {
                    tex.SetPixel(panelW - 1, y, div);
                    tex.SetPixel(panelW, y, div);
                }
                tex.Apply(false, false);
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        // =====================================================================
        // Utilities
        // =====================================================================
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

        private static Transform FindChildRecursive(Transform root, string name)
        {
            if (root == null) return null;
            if (string.Equals(root.name, name, StringComparison.Ordinal)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindChildRecursive(root.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        private static InputActionReference FindInputActionReference(string assetPath, string mapName, string actionName)
        {
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is InputActionReference iar && iar.action != null
                    && string.Equals(iar.action.name, actionName, StringComparison.Ordinal)
                    && (iar.action.actionMap == null || string.Equals(iar.action.actionMap.name, mapName, StringComparison.Ordinal)))
                {
                    return iar;
                }
            }
            return null;
        }

        private static void SetPropFloat(SerializedProperty root, string name, float val)
        {
            SerializedProperty p = root.FindPropertyRelative(name);
            if (p != null) p.floatValue = val;
        }

        private static void SetPropInt(SerializedProperty root, string name, int val)
        {
            SerializedProperty p = root.FindPropertyRelative(name);
            if (p != null) p.intValue = val;
        }

        private static void SetPropBool(SerializedProperty root, string name, bool val)
        {
            SerializedProperty p = root.FindPropertyRelative(name);
            if (p != null) p.boolValue = val;
        }

        private static string GetProjectRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    }
}
