using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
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
    /// SEAMKEEP Phase 4B-2.5b — Syira's Bedroom Hub v4 Builder (58 x 52 x 28 UU, 7-10yo Boy Canon).
    /// - Fuses all 18 curated Poly Haven CC0 models + 38 handcrafted custom beveled kid-story FBXs
    /// - Maps all 13 handcrafted 1024px kid graphic textures with zero BedroomV3 texture dependencies
    /// - Calibrates all CC0 & custom materials to Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md (<= 1024px cap)
    /// - Enables & tunes URP SSAO (0.54 intensity, DepthNormals, downsampled), Mixed GI LightingSettings,
    ///   3D LightProbeGroup & interior box-projected ReflectionProbe
    /// - Wires zero-GC SeamkeepAtmosphereController (F5-F8), SeamkeepRoomLife (swaying curtains/bunting/tree,
    ///   window sunbeams, vista sky sync, MotionBlur toggle), SeamDollFoleyAudio & SeamSurfaceTag colliders
    /// - Strictly idempotent via PurgeExistingDollsAndLeakedClones() (always 1/1 doll)
    /// </summary>
    public static class SeamkeepBedroomV4Builder
    {
        public const string MenuBuildPath = "Tools/Seamkeep/Phase 4B-2.5b - Build Bedroom Hub v4";
        public const string MenuBakePath = "Tools/Seamkeep/Phase 4B-2.5b - Bake Bedroom v4 GI & Probes";
        public const string ScenePath = "Assets/_Project/Seamkeep/Scenes/Seamkeep_Bedroom_v4.unity";

        private const string SeamkeepRoot = "Assets/_Project/Seamkeep";
        private const string Cc0ModelsFolder = SeamkeepRoot + "/Art/Models/BedroomV4/CC0";
        private const string CustomModelsFolder = SeamkeepRoot + "/Art/Models/BedroomV4/Custom";
        private const string Cc0CatalogJsonPath = Cc0ModelsFolder + "/cc0_catalog_metadata.json";
        private const string Cc0BaseTexturesFolder = SeamkeepRoot + "/Art/Textures/CC0";
        private const string V4TexturesFolder = SeamkeepRoot + "/Art/Textures/BedroomV4";
        private const string V4GraphicsFolder = V4TexturesFolder + "/Graphics";
        private const string V4Cc0TexturesFolder = V4TexturesFolder + "/CC0";
        private const string SharedMaterialsFolder = SeamkeepRoot + "/Art/Materials/Shared";
        private const string V4MaterialsFolder = SeamkeepRoot + "/Art/Materials/BedroomV4";
        private const string V4Cc0MaterialsFolder = V4MaterialsFolder + "/CC0";
        private const string V4CustomMaterialsFolder = V4MaterialsFolder + "/Custom";
        private const string DollMaterialsFolder = SeamkeepRoot + "/Art/Materials/SeamDoll";
        private const string AudioSfxFolder = SeamkeepRoot + "/Audio/SFX";
        private const string SettingsFolder = SeamkeepRoot + "/Settings";
        private const string MoodsFolder = SettingsFolder + "/Moods";
        private const string ScenesFolder = SeamkeepRoot + "/Scenes";
        private const string ResourcesFolder = SeamkeepRoot + "/Resources";

        private const string DollFbxPath = SeamkeepSprint1QA.DollFbxPath;
        private const string AnimatorControllerPath = SeamkeepSprint1QA.AnimatorControllerPath;
        private const string MovementConfigPath = SettingsFolder + "/SeamMovementConfig_Default.asset";
        private const string PostProfilePath = SettingsFolder + "/BedroomV4_PostProcessProfile.asset";
        private const string LightingSettingsPath = SettingsFolder + "/BedroomV4_LightingSettings.asset";
        private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        private readonly struct MatSpec
        {
            public readonly string Name;
            public readonly string DiffusePath;
            public readonly string NormalPath;
            public readonly string MaskPath;
            public readonly Color BaseColor;
            public readonly float Smoothness;
            public readonly float Metallic;
            public readonly float NormalScale;
            public readonly Vector2 Tiling;
            public readonly Color Emission;
            public readonly bool Transparent;
            public readonly bool Unlit;
            public readonly bool AlphaClip;

            public MatSpec(
                string name,
                string diffusePath,
                string normalPath,
                string maskPath,
                Color baseColor,
                float smoothness,
                float metallic = 0f,
                float normalScale = 0.60f,
                float tileX = 1f,
                float tileY = 1f,
                Color? emission = null,
                bool transparent = false,
                bool unlit = false,
                bool alphaClip = false)
            {
                Name = name;
                DiffusePath = diffusePath;
                NormalPath = normalPath;
                MaskPath = maskPath;
                BaseColor = baseColor;
                Smoothness = smoothness;
                Metallic = metallic;
                NormalScale = normalScale;
                Tiling = new Vector2(tileX, tileY);
                Emission = emission ?? Color.black;
                Transparent = transparent;
                Unlit = unlit;
                AlphaClip = alphaClip;
            }
        }

        private static string Cc0Diff(string slot) => $"{Cc0BaseTexturesFolder}/{slot}/diffuse_2k.png";
        private static string Cc0Norm(string slot) => $"{Cc0BaseTexturesFolder}/{slot}/nor_gl_2k.png";
        private static string Cc0Mask(string slot) => $"{Cc0BaseTexturesFolder}/{slot}/mask_urp.png";
        private static string V4Gfx(string file) => $"{V4GraphicsFolder}/{file}";
        private static string V4CardTex(string suffix) => $"{V4Cc0TexturesFolder}/CC0_Box_Cardboard/MAT_CC0_Box_Cardboard_{suffix}.png";

        private static readonly string[] CustomV4FbxNames =
        {
            "ENV_RoomShell_v4",
            "ENV_WindowGlass_v4",
            "ENV_Curtain_L_v4",
            "ENV_Curtain_R_v4",
            "ENV_PennantBunting_v4",
            "ENV_WindowVista_v4",
            "ENV_WindowTreeBranch_v4",
            "ENV_Rug_CityRoad_v4",
            "ENV_Bed_v4",
            "ENV_UnderBedFort_v4",
            "ENV_StudyDesk_v4",
            "ENV_PowerStrip_v4",
            "PROP_CuttingMat_v4",
            "PROP_SketchbookOpen_v4",
            "PROP_ScrapTray_BarangKeren_v4",
            "PROP_DimmedTablet_v4",
            "PROP_KidCeramicMug_v4",
            "Poster_Rocket_v4",
            "Poster_Dino_v4",
            "Poster_Mecha_v4",
            "Drawing_FamilyCrayon_v4",
            "HeightChart_Doorframe_v4",
            "GlowSticker_Cluster_v4",
            "PROP_ComicOpen_v4",
            "PROP_WoodenRulerRamp_v4",
            "PROP_ToyXylophone_v4",
            "PROP_BiscuitTin_v4",
            "PROP_Sneakers_v4",
            "PROP_BaseballCap_v4",
            "PROP_Hoodie_Slumped_v4",
            "PROP_WindowCushion_v4",
            "PROP_ToyBinoculars_v4",
            "PROP_PushBlock_v4",
            "ENV_Wardrobe_v4",
            "ENV_Bookshelf_v4",
            "ENV_WindowBench_v4",
            "ENV_BookStack_Steps_v4",
            "ENV_ToyChest_v4",
        };

        private static MatSpec[] BuildCustomV4MaterialSpecs()
        {
            return new[]
            {
                // --- Handcrafted Kid-Room Graphics (All 13 textures <= 1024px, ZERO BedroomV3 deps!) ---
                new MatSpec("MAT_V4_Rug_CityRoad", V4Gfx("tex_rug_cityroad_v4.png"), Cc0Norm("Fabric_Linen"), null,
                    Color.white, 0.11f, 0.00f, 0.68f),
                new MatSpec("MAT_V4_Quilt_StarCloud", V4Gfx("tex_quilt_starcloud_v4.png"), Cc0Norm("Fabric_Linen"), null,
                    Color.white, 0.10f, 0.00f, 0.76f),
                new MatSpec("MAT_V4_CuttingMat", V4Gfx("tex_cuttingmat_v4.png"), Cc0Norm("Wall_Plaster"), null,
                    Color.white, 0.18f, 0.00f, 0.28f),
                new MatSpec("MAT_V4_Sketchbook_Open", V4Gfx("tex_sketchbook_open_v4.png"), Cc0Norm("Wall_Plaster"), null,
                    Color.white, 0.09f, 0.00f, 0.25f),
                new MatSpec("MAT_V4_Comic_Spread", V4Gfx("tex_comic_spread_v4.png"), Cc0Norm("Wall_Plaster"), null,
                    Color.white, 0.14f, 0.00f, 0.20f),
                new MatSpec("MAT_V4_Poster_Rocket", V4Gfx("tex_poster_rocket_v4.png"), Cc0Norm("Wall_Plaster"), null,
                    Color.white, 0.12f, 0.00f, 0.22f),
                new MatSpec("MAT_V4_Poster_Dino", V4Gfx("tex_poster_dino_v4.png"), Cc0Norm("Wall_Plaster"), null,
                    Color.white, 0.12f, 0.00f, 0.22f),
                new MatSpec("MAT_V4_Poster_Mecha", V4Gfx("tex_poster_mecha_v4.png"), Cc0Norm("Wall_Plaster"), null,
                    Color.white, 0.12f, 0.00f, 0.22f),
                new MatSpec("MAT_V4_Drawing_Family", V4Gfx("tex_drawing_family_v4.png"), Cc0Norm("Wall_Plaster"), null,
                    Color.white, 0.09f, 0.00f, 0.30f),
                new MatSpec("MAT_V4_HeightChart", V4Gfx("tex_heightchart_doorframe_v4.png"), Cc0Norm("Wood_Furniture"), null,
                    Color.white, 0.24f, 0.00f, 0.38f),
                new MatSpec("MAT_V4_Sign_SecretBase", V4Gfx("tex_sign_secretbase_v4.png"), V4CardTex("Normal"), null,
                    Color.white, 0.12f, 0.00f, 0.55f),
                new MatSpec("MAT_V4_Sign_CoolJunk", V4Gfx("tex_sign_cooljunk_v4.png"), V4CardTex("Normal"), null,
                    Color.white, 0.12f, 0.00f, 0.50f),
                new MatSpec("MAT_V4_Stickers_Glow", V4Gfx("tex_stickers_glow_v4.png"), null, null,
                    new Color(0.95f, 0.99f, 0.92f, 1.0f), 0.14f, 0.00f, 0.00f, 1f, 1f,
                    new Color(0.18f, 0.28f, 0.22f), transparent: false, unlit: false, alphaClip: true),

                // --- Clean CC0 Cardboard & Metals (Zero BedroomV3 dependency!) ---
                new MatSpec("MAT_V4_Cardboard_Kraft", V4CardTex("BaseColor"), V4CardTex("Normal"), V4CardTex("MaskURP"),
                    new Color(0.98f, 0.95f, 0.90f), 0.15f, 0.00f, 0.65f, 1.0f, 1.0f),
                new MatSpec("MAT_V4_Brass_Brushed", null, Cc0Norm("Wood_Furniture"), null,
                    new Color(0.84f, 0.69f, 0.40f), 0.54f, 0.90f, 0.22f, 2.0f, 2.0f),
                new MatSpec("MAT_V4_DarkIron", null, Cc0Norm("Wall_Plaster"), null,
                    new Color(0.20f, 0.21f, 0.24f), 0.38f, 0.76f, 0.20f, 2.0f, 2.0f),

                // --- Custom Boy-Room Props (Ceramics, Tablet, Pennant Bunting Cloths) ---
                new MatSpec("MAT_V4_KidMug_Ceramic", null, Cc0Norm("Wall_Plaster"), null,
                    new Color(0.93f, 0.91f, 0.85f), 0.74f, 0.00f, 0.12f, 2.5f, 2.5f),
                new MatSpec("MAT_V4_Tablet_Body", null, Cc0Norm("Wall_Plaster"), null,
                    new Color(0.24f, 0.27f, 0.32f), 0.34f, 0.00f, 0.14f, 2.5f, 2.5f),
                new MatSpec("MAT_V4_Tablet_Screen", null, Cc0Norm("Wall_Plaster"), null,
                    new Color(0.24f, 0.30f, 0.38f), 0.58f, 0.00f, 0.05f, 1.0f, 1.0f,
                    new Color(0.11f, 0.16f, 0.23f)),

                new MatSpec("MAT_V4_Bunting_BrickRed", Cc0Diff("Fabric_Linen"), Cc0Norm("Fabric_Linen"), Cc0Mask("Fabric_Linen"),
                    new Color(0.75f, 0.34f, 0.28f), 0.10f, 0.00f, 0.74f, 1.8f, 1.8f),
                new MatSpec("MAT_V4_Bunting_Denim", Cc0Diff("Fabric_Linen"), Cc0Norm("Fabric_Linen"), Cc0Mask("Fabric_Linen"),
                    new Color(0.27f, 0.41f, 0.59f), 0.10f, 0.00f, 0.74f, 1.8f, 1.8f),
                new MatSpec("MAT_V4_Bunting_Mustard", Cc0Diff("Fabric_Linen"), Cc0Norm("Fabric_Linen"), Cc0Mask("Fabric_Linen"),
                    new Color(0.84f, 0.65f, 0.30f), 0.10f, 0.00f, 0.74f, 1.8f, 1.8f),
                new MatSpec("MAT_V4_Bunting_Sage", Cc0Diff("Fabric_Linen"), Cc0Norm("Fabric_Linen"), Cc0Mask("Fabric_Linen"),
                    new Color(0.42f, 0.56f, 0.46f), 0.10f, 0.00f, 0.74f, 1.8f, 1.8f),
                new MatSpec("MAT_V4_Bunting_Cream", Cc0Diff("Fabric_Linen"), Cc0Norm("Fabric_Linen"), Cc0Mask("Fabric_Linen"),
                    new Color(0.95f, 0.91f, 0.82f), 0.10f, 0.00f, 0.70f, 1.8f, 1.8f),

                // --- Ghibli Outside-Window Vista & Glass / Sunbeams ---
                new MatSpec("MAT_V4_Vista_Sky", V4Gfx("tex_vista_sky_v4.png"), null, null,
                    new Color(0.96f, 0.74f, 0.52f), 0.00f, 0.00f, 0.00f, 1f, 1f,
                    new Color(1.88f, 1.24f, 0.72f)),
                new MatSpec("MAT_V4_Vista_Hills", Cc0Diff("Wall_Plaster"), Cc0Norm("Wall_Plaster"), null,
                    new Color(0.42f, 0.52f, 0.46f), 0.06f, 0.00f, 0.35f, 3.0f, 3.0f),
                new MatSpec("MAT_V4_Vista_HouseWall", Cc0Diff("Wall_Plaster"), Cc0Norm("Wall_Plaster"), null,
                    new Color(0.88f, 0.82f, 0.72f), 0.10f, 0.00f, 0.42f, 2.0f, 2.0f),
                new MatSpec("MAT_V4_Vista_RoofTerracotta", Cc0Diff("Wall_Plaster"), Cc0Norm("Wall_Plaster"), null,
                    new Color(0.68f, 0.36f, 0.27f), 0.12f, 0.00f, 0.55f, 3.0f, 3.0f),
                new MatSpec("MAT_V4_Vista_RoofSlate", Cc0Diff("Wall_Plaster"), Cc0Norm("Wall_Plaster"), null,
                    new Color(0.32f, 0.38f, 0.46f), 0.12f, 0.00f, 0.50f, 3.0f, 3.0f),
                new MatSpec("MAT_V4_Vista_Leaves", Cc0Diff("Fabric_Linen"), Cc0Norm("Fabric_Linen"), null,
                    new Color(0.28f, 0.46f, 0.28f), 0.06f, 0.00f, 0.60f, 2.5f, 2.5f),
                new MatSpec("MAT_V4_Vista_LeavesLight", Cc0Diff("Fabric_Linen"), Cc0Norm("Fabric_Linen"), null,
                    new Color(0.42f, 0.58f, 0.33f), 0.06f, 0.00f, 0.55f, 2.5f, 2.5f),
                new MatSpec("MAT_V4_WindowGlass", null, null, null,
                    new Color(0.88f, 0.94f, 0.98f, 0.045f), 0.00f, 0.00f, 0.00f, 1f, 1f, null, transparent: true, unlit: true),
                new MatSpec("MAT_V4_RainGlass", null, Cc0Norm("Wall_Plaster"), null,
                    new Color(0.76f, 0.84f, 0.90f, 0.14f), 0.78f, 0.00f, 0.20f, 4.0f, 3.0f, null, transparent: true),
                new MatSpec("MAT_V4_Sunbeam", V4Gfx("tex_sunbeam_soft_v4.png"), null, null,
                    new Color(1.00f, 0.84f, 0.56f, 0.14f), 0.00f, 0.00f, 0.00f, 1f, 1f, null, transparent: true, unlit: true),
                new MatSpec("MAT_V4_DustMote", V4Gfx("tex_dust_mote_v4.png"), null, null,
                    new Color(1.00f, 0.92f, 0.72f, 0.55f), 0.00f, 0.00f, 0.00f, 1f, 1f, null, transparent: true, unlit: true),
            };
        }

        [MenuItem(MenuBuildPath, false, 24)]
        public static void BuildBedroomHubV4()
        {
            List<string> errors = new List<string>();
            List<string> warnings = new List<string>();

            void HandleLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    errors.Add($"[{type}] {condition}");
                else if (type == LogType.Warning)
                    warnings.Add($"[Warning] {condition}");
            }

            Application.logMessageReceived += HandleLog;
            try
            {
                EnsureFolder(SharedMaterialsFolder);
                EnsureFolder(V4MaterialsFolder);
                EnsureFolder(V4Cc0MaterialsFolder);
                EnsureFolder(V4CustomMaterialsFolder);
                EnsureFolder(SettingsFolder);
                EnsureFolder(MoodsFolder);
                EnsureFolder(ScenesFolder);
                EnsureFolder(ResourcesFolder);

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                // Phase 1: Assets, Textures (<= 1024px), Materials (CC0 + Custom + Shared), SSAO & PostFX
                SeamkeepBedroomV4AssetImporter.ConfigureBedroomV4Assets();
                ConfigureUrpRendererSsao();

                Dictionary<string, Material> allMats = new Dictionary<string, Material>(StringComparer.Ordinal);
                LoadCleanSharedMaterialsInto(allMats);
                BuildCustomV4MaterialsInto(allMats);
                Dictionary<string, Dictionary<string, Material>> cc0MatsBySlot = BuildAndCalibrateCc0MaterialsInto(allMats);

                ConfigureCustomV4FbxImporters(allMats);
                ConfigureCc0FbxMaterialRemaps(cc0MatsBySlot);

                VolumeProfile postProfile = EnsureBedroomV4PostProcessProfile();
                LightingSettings lightingSettings = EnsureBedroomV4LightingSettings();
                EnsureTunedMoodPresets(
                    out SeamkeepMoodPreset mMorning,
                    out SeamkeepMoodPreset mEvening,
                    out SeamkeepMoodPreset mNight,
                    out SeamkeepMoodPreset mRain);
                AssetDatabase.SaveAssets();

                // Phase 2: Fresh Scene + Purged Dolls (Strictly 1/1!)
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                SeamkeepMCPDiagnostics.PurgeExistingDollsAndLeakedClones();
                Lightmapping.lightingSettings = lightingSettings;

                // CRITICAL: Re-load assets AFTER NewScene so Unity never leaves SerializedObject refs null!
                postProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
                mMorning = AssetDatabase.LoadAssetAtPath<SeamkeepMoodPreset>($"{MoodsFolder}/Mood_Morning.asset");
                mEvening = AssetDatabase.LoadAssetAtPath<SeamkeepMoodPreset>($"{MoodsFolder}/Mood_Evening.asset");
                mNight = AssetDatabase.LoadAssetAtPath<SeamkeepMoodPreset>($"{MoodsFolder}/Mood_Night.asset");
                mRain = AssetDatabase.LoadAssetAtPath<SeamkeepMoodPreset>($"{MoodsFolder}/Mood_Rain.asset");
                InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
                InputActionReference lookActionRef = FindInputActionReference(InputActionsPath, "Player", "Look");
                GameObject dollModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DollFbxPath);
                Avatar dollAvatar = SeamkeepHumanoidAnimBinder.LoadAvatarFromAsset(DollFbxPath);
                RuntimeAnimatorController dollControllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);
                SeamMovementConfig movementConfig = AssetDatabase.LoadAssetAtPath<SeamMovementConfig>(MovementConfigPath);

                if (inputActions == null || dollModelAsset == null || dollAvatar == null || !dollAvatar.isValid || !dollAvatar.isHuman || dollControllerAsset == null || movementConfig == null)
                {
                    Debug.LogError("[BedroomV4 Builder] Missing Sprint 1 Player/Config assets!");
                    return;
                }

                // Build Global Post-Process Volume, Main Camera, Atmosphere/Lighting, and Complete Boy-Canon Environment!
                Volume globalVol = BuildGlobalPostProcessVolume(postProfile);
                Camera mainCam = BuildMainCamera();

                BedroomV4RuntimeHandles handles = BuildBedroomV4Environment(allMats);
                SeamkeepAtmosphereController atmo = BuildLightingAndAtmosphere(
                    allMats,
                    globalVol,
                    handles,
                    mMorning,
                    mEvening,
                    mNight,
                    mRain,
                    out SeamkeepRoomLife roomLife);

                BuildLightProbesAndReflectionProbe(handles.EnvRoot.transform);

                // Spawn single authoritative Player_SeamDoll facing the City Road-Map Rug, Desk & Window!
                SeamkeepMCPDiagnostics.PurgeExistingDollsAndLeakedClones();
                Vector3 spawnPos = new Vector3(-2.4f, movementConfig.SkinWidth, -10.8f);
                Quaternion spawnRot = Quaternion.Euler(0f, 14f, 0f);

                GameObject playerRoot = BuildPlayerSeamDollWithFoley(
                    dollModelAsset,
                    dollAvatar,
                    dollControllerAsset,
                    movementConfig,
                    inputActions,
                    mainCam.transform,
                    spawnPos,
                    spawnRot,
                    out Transform cameraTarget,
                    out SeamInputReader inputReader,
                    out SeamDollController dollController);

                CinemachineInputAxisController axisCtrl = BuildCinemachineRig(
                    cameraTarget,
                    lookActionRef,
                    movementConfig,
                    inputReader,
                    dollController,
                    spawnPos,
                    initialYawDeg: 14f,
                    out SeamCameraRigController camRig);
                WireCameraController(inputReader, axisCtrl, dollController, camRig);

                // Snap Edit-Mode lighting & micro-motion visuals cleanly to Default Evening (Sore) mood!
                atmo.SetMood(SeamkeepMoodKind.Evening, immediate: true);
                roomLife.ApplyMoodVisualsImmediate(SeamkeepMoodKind.Evening);

                Physics.SyncTransforms();

                bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
                if (!saved)
                {
                    Debug.LogError($"[BedroomV4 Builder] Failed to save scene at '{ScenePath}'.");
                }

                Selection.activeGameObject = playerRoot;
            }
            finally
            {
                Application.logMessageReceived -= HandleLog;
            }

            Debug.Log($"[BedroomV4 Builder] Complete! Scene='{ScenePath}' | Errors={errors.Count} | Warnings={warnings.Count}");
        }

        [MenuItem(MenuBakePath, false, 25)]
        public static void BakeBedroomV4LightingAndProbes()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[BedroomV4 Bake] Cannot bake lighting while in PlayMode.");
                return;
            }

            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            LightingSettings ls = EnsureBedroomV4LightingSettings();
            Lightmapping.lightingSettings = ls;

            // Bake Mixed GI under calm Morning neutral bounce so Night & Rain never inherit baked orange tint!
            SeamkeepAtmosphereController atmo = UnityEngine.Object.FindFirstObjectByType<SeamkeepAtmosphereController>();
            SeamkeepRoomLife life = UnityEngine.Object.FindFirstObjectByType<SeamkeepRoomLife>();
            if (atmo != null) atmo.SetMood(SeamkeepMoodKind.Morning, immediate: true);
            if (life != null) life.ApplyMoodVisualsImmediate(SeamkeepMoodKind.Morning);
            Light sun = RenderSettings.sun;
            float savedSunInt = sun != null ? sun.intensity : 2.35f;
            if (sun != null) sun.intensity = 1.15f;

            Debug.Log("[BedroomV4 Bake] Starting synchronous Mixed GI lightmap + LightProbes + ReflectionProbe bake...");
            bool ok = Lightmapping.Bake();

            // Restore Default Evening (Sore) mood for live PlayMode & EditMode!
            if (sun != null) sun.intensity = savedSunInt;
            if (atmo != null) atmo.SetMood(SeamkeepMoodKind.Evening, immediate: true);
            if (life != null) life.ApplyMoodVisualsImmediate(SeamkeepMoodKind.Evening);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[BedroomV4 Bake] Finished (success={ok}). Lightmaps count={LightmapSettings.lightmaps.Length}, LightProbes={(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)}.");
        }

        // =====================================================================
        // 1. URP SSAO, Materials (Shared + Custom V4 + 18 CC0), Post-FX & LightingSettings
        // =====================================================================
        private static void ConfigureUrpRendererSsao()
        {
            ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PcRendererPath);
            if (rendererData == null)
            {
                Debug.LogWarning($"[BedroomV4 Builder] Could not find URP Renderer at '{PcRendererPath}'.");
                return;
            }

            bool foundSsao = false;
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                ScriptableRendererFeature feat = rendererData.rendererFeatures[i];
                if (feat == null) continue;
                if (feat.GetType().Name.IndexOf("ScreenSpaceAmbientOcclusion", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    foundSsao = true;
                    feat.SetActive(true);
                    SerializedObject so = new SerializedObject(feat);
                    SerializedProperty settings = so.FindProperty("m_Settings");
                    if (settings != null)
                    {
                        SetPropBool(settings, "Downsample", true);
                        SetPropBool(settings, "AfterOpaque", false);
                        SetPropInt(settings, "Source", 1);          // DepthNormals
                        SetPropInt(settings, "NormalSamples", 1);   // Medium
                        SetPropFloat(settings, "Intensity", 0.54f); // Soft contact grounding (0.48-0.62, zero blotches!)
                        SetPropFloat(settings, "DirectLightingStrength", 0.16f);
                        SetPropFloat(settings, "Radius", 0.72f);
                        SetPropInt(settings, "Samples", 1);         // Medium
                        SetPropInt(settings, "BlurQuality", 0);     // High bilateral
                        SetPropFloat(settings, "Falloff", 90f);
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feat);
                    EditorUtility.SetDirty(rendererData);
                    break;
                }
            }

            if (!foundSsao)
            {
                Debug.LogWarning("[BedroomV4 Builder] ScreenSpaceAmbientOcclusion feature not present on PC_Renderer.");
            }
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

        private static void LoadCleanSharedMaterialsInto(Dictionary<string, Material> map)
        {
            // Only reuse shared materials backed by permanent Textures/CC0/ (ZERO BedroomV3 textures!)
            string[] sharedNames =
            {
                "MAT_Wood_FloorOak",
                "MAT_Wood_Walnut",
                "MAT_Wood_LightOak",
                "MAT_Wood_Trim",
                "MAT_Wood_PaintedSage",
                "MAT_Wood_PaintedTerracotta",
                "MAT_Wood_PaintedMustard",
                "MAT_Plaster_Wall",
                "MAT_Plaster_Wainscot",
                "MAT_Plaster_Ceiling",
                "MAT_Hallway_WarmBackdrop",
                "MAT_Fabric_Mattress",
                "MAT_Fabric_QuiltSage",
                "MAT_Fabric_ThrowTerracotta",
                "MAT_Fabric_PillowCream",
                "MAT_Fabric_CurtainLinen",
                "MAT_Fabric_ChairSeat",
                "MAT_Fabric_BeanbagSlate",
                "MAT_Fabric_Ochre",
                "MAT_PowerCord_Fabric",
                "MAT_Ceramic_Terracotta",
                "MAT_Soil_Dark",
                "MAT_Book_Terracotta",
                "MAT_Book_Sage",
                "MAT_Book_Indigo",
                "MAT_Book_Ochre",
                "MAT_Book_Pages",
                "MAT_Lamp_ShadeWarm",
                "MAT_Lamp_BulbEmissive",
                "MAT_FairyBulb_Emissive",
                "MAT_VFX_DustMote",
                "MAT_VFX_RainStreak",
            };

            for (int i = 0; i < sharedNames.Length; i++)
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>($"{SharedMaterialsFolder}/{sharedNames[i]}.mat");
                if (m != null)
                {
                    map[sharedNames[i]] = m;
                }
            }
        }

        private static void BuildCustomV4MaterialsInto(Dictionary<string, Material> map)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpLit == null)
            {
                Debug.LogError("[BedroomV4 Builder] Missing URP/Lit shader.");
                return;
            }

            MatSpec[] specs = BuildCustomV4MaterialSpecs();
            for (int i = 0; i < specs.Length; i++)
            {
                MatSpec s = specs[i];
                Shader targetShader = (s.Unlit && urpUnlit != null) ? urpUnlit : urpLit;
                string matPath = $"{V4CustomMaterialsFolder}/{s.Name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(targetShader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else if (mat.shader != targetShader)
                {
                    mat.shader = targetShader;
                }

                mat.SetColor("_BaseColor", s.BaseColor);
                if (!s.Unlit)
                {
                    mat.SetFloat("_Smoothness", s.Smoothness);
                    mat.SetFloat("_Metallic", s.Metallic);
                    mat.SetFloat("_WorkflowMode", 1f);
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    mat.SetFloat("_SpecularHighlights", s.Smoothness <= 0.08f ? 0.0f : (s.Smoothness <= 0.14f ? 0.35f : 1.0f));
                }

                if (s.AlphaClip)
                {
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", 0.35f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                }
                else
                {
                    mat.SetFloat("_AlphaClip", 0f);
                    mat.DisableKeyword("_ALPHATEST_ON");
                }

                if (s.Transparent)
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                }
                else
                {
                    mat.SetFloat("_Surface", 0f);
                    mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                    mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                    mat.SetFloat("_ZWrite", 1f);
                    mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = -1;
                }

                Texture2D diff = !string.IsNullOrEmpty(s.DiffusePath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(s.DiffusePath) : null;
                Texture2D norm = !string.IsNullOrEmpty(s.NormalPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(s.NormalPath) : null;
                Texture2D mask = !string.IsNullOrEmpty(s.MaskPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(s.MaskPath) : null;

                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", s.Tiling);

                if (!s.Unlit)
                {
                    if (norm != null)
                    {
                        mat.SetTexture("_BumpMap", norm);
                        mat.SetTextureScale("_BumpMap", s.Tiling);
                        mat.SetFloat("_BumpScale", s.NormalScale);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    else
                    {
                        mat.SetTexture("_BumpMap", null);
                        mat.DisableKeyword("_NORMALMAP");
                    }

                    if (mask != null)
                    {
                        mat.SetTexture("_MetallicGlossMap", mask);
                        mat.SetTextureScale("_MetallicGlossMap", s.Tiling);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                    else
                    {
                        mat.SetTexture("_MetallicGlossMap", null);
                        mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                    }

                    if (s.Emission.maxColorComponent > 0.001f)
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", s.Emission);
                        mat.SetTexture("_EmissionMap", diff);
                        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                    else
                    {
                        mat.DisableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.black);
                        mat.SetTexture("_EmissionMap", null);
                    }
                }

                EditorUtility.SetDirty(mat);
                map[s.Name] = mat;
            }
        }

        private static Dictionary<string, List<Material>> _cc0OrderedMatsBySlot = new Dictionary<string, List<Material>>(StringComparer.Ordinal);

        private static Dictionary<string, Dictionary<string, Material>> BuildAndCalibrateCc0MaterialsInto(Dictionary<string, Material> allMats)
        {
            Dictionary<string, Dictionary<string, Material>> bySlot = new Dictionary<string, Dictionary<string, Material>>(StringComparer.Ordinal);
            _cc0OrderedMatsBySlot.Clear();
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return bySlot;

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string jsonFull = Path.Combine(projectRoot, Cc0CatalogJsonPath);
            if (!File.Exists(jsonFull))
            {
                Debug.LogError($"[BedroomV4 Builder] Missing CC0 catalog metadata at '{jsonFull}'.");
                return bySlot;
            }

            JObject root = JObject.Parse(File.ReadAllText(jsonFull));
            JArray models = root["models"] as JArray;
            if (models == null) return bySlot;

            for (int i = 0; i < models.Count; i++)
            {
                JObject mObj = models[i] as JObject;
                if (mObj == null) continue;
                string slot = mObj["slot"]?.ToString();
                if (string.IsNullOrEmpty(slot)) continue;

                Dictionary<string, Material> slotMap = new Dictionary<string, Material>(StringComparer.Ordinal);
                List<Material> orderedMats = new List<Material>();
                bySlot[slot] = slotMap;
                _cc0OrderedMatsBySlot[slot] = orderedMats;

                JArray matArr = mObj["materials"] as JArray;
                if (matArr == null) continue;

                for (int m = 0; m < matArr.Count; m++)
                {
                    JObject matJ = matArr[m] as JObject;
                    if (matJ == null) continue;

                    string matName = matJ["material_name"]?.ToString();
                    string srcName = (matJ["source_material_name"]?.ToString() ?? string.Empty).ToLowerInvariant();
                    bool isGlass = matJ["is_glass"]?.ToObject<bool>() ?? false;
                    string basePath = matJ["base_map"]?.ToString();
                    string normPath = matJ["normal_map"]?.ToString();
                    string maskPath = matJ["mask_urp_map"]?.ToString();
                    float rawMetallic = matJ["metallic"]?.ToObject<float>() ?? 0f;

                    string matAssetPath = $"{V4Cc0MaterialsFolder}/{matName}.mat";
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
                    if (mat == null)
                    {
                        mat = new Material(urpLit);
                        AssetDatabase.CreateAsset(mat, matAssetPath);
                    }
                    else if (mat.shader != urpLit)
                    {
                        mat.shader = urpLit;
                    }

                    // Calibrate to SEAMKEEP Cozy Tactile Semi-Realism ranges (zero plastic glare!)
                    float calSmooth = ResolveCc0CalibratedSmoothness(slot, srcName, isGlass);
                    float calMetal = isGlass ? 0f : rawMetallic;

                    mat.SetFloat("_WorkflowMode", 1f);
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    mat.SetFloat("_Metallic", calMetal);
                    mat.SetFloat("_Smoothness", calSmooth);
                    mat.SetFloat("_SpecularHighlights", calSmooth <= 0.16f ? 0.35f : 1.0f);

                    if (isGlass)
                    {
                        mat.SetColor("_BaseColor", new Color(0.88f, 0.93f, 0.96f, 0.16f));
                        mat.SetFloat("_Surface", 1f);
                        mat.SetFloat("_Blend", 0f);
                        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        mat.SetFloat("_ZWrite", 0f);
                        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        mat.renderQueue = (int)RenderQueue.Transparent;
                        mat.SetTexture("_BaseMap", null);
                        mat.SetTexture("_BumpMap", null);
                        mat.SetTexture("_MetallicGlossMap", null);
                        mat.DisableKeyword("_NORMALMAP");
                        mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                        mat.DisableKeyword("_EMISSION");
                    }
                    else
                    {
                        mat.SetColor("_BaseColor", Color.white);
                        mat.SetFloat("_Surface", 0f);
                        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                        mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                        mat.SetFloat("_ZWrite", 1f);
                        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        mat.renderQueue = -1;

                        Texture2D diff = !string.IsNullOrEmpty(basePath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(basePath) : null;
                        Texture2D norm = !string.IsNullOrEmpty(normPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(normPath) : null;
                        Texture2D mask = !string.IsNullOrEmpty(maskPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath) : null;

                        mat.SetTexture("_BaseMap", diff);
                        if (norm != null)
                        {
                            mat.SetTexture("_BumpMap", norm);
                            mat.SetFloat("_BumpScale", 0.65f);
                            mat.EnableKeyword("_NORMALMAP");
                        }
                        else
                        {
                            mat.SetTexture("_BumpMap", null);
                            mat.DisableKeyword("_NORMALMAP");
                        }

                        if (mask != null)
                        {
                            mat.SetTexture("_MetallicGlossMap", mask);
                            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                        }
                        else
                        {
                            mat.SetTexture("_MetallicGlossMap", null);
                            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                        }

                        // Warm cozy bulb emission on CC0 lamp light elements!
                        if (srcName.Contains("_light") || srcName.Contains("globe"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            Color bulbEm = srcName.Contains("globe")
                                ? new Color(1.90f, 1.42f, 0.86f)
                                : new Color(2.85f, 1.95f, 1.05f);
                            mat.SetColor("_EmissionColor", bulbEm);
                            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        }
                        else
                        {
                            mat.DisableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", Color.black);
                        }
                    }

                    EditorUtility.SetDirty(mat);
                    slotMap[matName] = mat;
                    orderedMats.Add(mat);
                    allMats[matName] = mat;
                }
            }

            return bySlot;
        }

        private static float ResolveCc0CalibratedSmoothness(string slot, string srcName, bool isGlass)
        {
            if (isGlass) return 0.84f;
            if (slot.Contains("Pillow") || slot.Contains("Basket")) return 0.15f;
            if (slot.Contains("Cardboard") || slot.Contains("Books")) return 0.18f;
            if (slot.Contains("Plant")) return srcName.Contains("leaves") ? 0.22f : 0.24f;
            if (slot.Contains("Chair") || slot.Contains("Stool") || slot.Contains("Nightstand") || slot.Contains("Crate") || slot.Contains("Frame")) return 0.34f;
            if (slot.Contains("Lamp") || slot.Contains("Clock")) return 0.52f;
            if (slot.Contains("Toy") || slot.Contains("Stationery")) return 0.42f;
            return 0.32f;
        }

        private static void ConfigureCustomV4FbxImporters(Dictionary<string, Material> mats)
        {
            for (int i = 0; i < CustomV4FbxNames.Length; i++)
            {
                string fbxPath = $"{CustomModelsFolder}/{CustomV4FbxNames[i]}.fbx";
                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null)
                {
                    Debug.LogError($"[BedroomV4 Builder] Missing Custom FBX at '{fbxPath}'.");
                    continue;
                }

                importer.globalScale = 1.0f;
                importer.useFileScale = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
                importer.materialLocation = ModelImporterMaterialLocation.External;
                importer.materialSearch = ModelImporterMaterialSearch.Everywhere;
                importer.generateSecondaryUV = true;
                importer.addCollider = false;

                foreach (KeyValuePair<string, Material> kv in mats)
                {
                    if (kv.Value != null)
                    {
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                    }
                }

                importer.SaveAndReimport();
            }
        }

        private static void ConfigureCc0FbxMaterialRemaps(Dictionary<string, Dictionary<string, Material>> cc0MatsBySlot)
        {
            foreach (KeyValuePair<string, Dictionary<string, Material>> kv in cc0MatsBySlot)
            {
                string fbxPath = $"{Cc0ModelsFolder}/{kv.Key}.fbx";
                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null) continue;

                importer.globalScale = 1.0f;
                importer.useFileScale = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
                importer.materialLocation = ModelImporterMaterialLocation.External;
                importer.materialSearch = ModelImporterMaterialSearch.Everywhere;
                importer.generateSecondaryUV = true;
                importer.addCollider = false;

                foreach (KeyValuePair<string, Material> mKv in kv.Value)
                {
                    if (mKv.Value != null)
                    {
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), mKv.Key), mKv.Value);
                    }
                }

                importer.SaveAndReimport();
            }
        }

        private static VolumeProfile EnsureBedroomV4PostProcessProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tonemap)) tonemap = profile.Add<Tonemapping>(overrides: true);
            tonemap.active = true;
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(overrides: true);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.15f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.24f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(overrides: true);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.14f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 6f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 6f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = Color.white;

            if (!profile.TryGet(out Vignette vignette)) vignette = profile.Add<Vignette>(overrides: true);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.14f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.52f;

            if (!profile.TryGet(out MotionBlur mb)) mb = profile.Add<MotionBlur>(overrides: true);
            SeamkeepFrameRateConfig fpsCfg = Resources.Load<SeamkeepFrameRateConfig>(SeamkeepFrameRateConfig.ResourcesAssetPath);
            mb.active = fpsCfg != null && fpsCfg.EnableSubtleMotionBlur;
            mb.quality.overrideState = true;
            mb.quality.value = MotionBlurQuality.Low;
            mb.intensity.overrideState = true;
            mb.intensity.value = 0.09f;

            if (profile.Has<ChromaticAberration>()) profile.Remove<ChromaticAberration>();
            if (profile.Has<FilmGrain>()) profile.Remove<FilmGrain>();

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static LightingSettings EnsureBedroomV4LightingSettings()
        {
            LightingSettings ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            if (ls == null)
            {
                ls = new LightingSettings();
                AssetDatabase.CreateAsset(ls, LightingSettingsPath);
            }

            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = 8f;
            ls.lightmapMaxSize = 1024; // Strictly obeys <= 1024px texture cap!
            ls.lightmapPadding = 4;
            ls.indirectResolution = 1.5f;
            ls.directSampleCount = 16;
            ls.indirectSampleCount = 64;
            ls.environmentSampleCount = 32;
            ls.maxBounces = 2;
            ls.ao = true;
            ls.aoMaxDistance = 1.4f;
            ls.aoExponentDirect = 0.4f;
            ls.aoExponentIndirect = 0.85f;

            EditorUtility.SetDirty(ls);
            return ls;
        }

        private static void EnsureTunedMoodPresets(
            out SeamkeepMoodPreset morning,
            out SeamkeepMoodPreset evening,
            out SeamkeepMoodPreset night,
            out SeamkeepMoodPreset rain)
        {
            morning = AssetDatabase.LoadAssetAtPath<SeamkeepMoodPreset>($"{MoodsFolder}/Mood_Morning.asset");
            evening = AssetDatabase.LoadAssetAtPath<SeamkeepMoodPreset>($"{MoodsFolder}/Mood_Evening.asset");
            night = AssetDatabase.LoadAssetAtPath<SeamkeepMoodPreset>($"{MoodsFolder}/Mood_Night.asset");
            rain = AssetDatabase.LoadAssetAtPath<SeamkeepMoodPreset>($"{MoodsFolder}/Mood_Rain.asset");

            // Keep bloom, warm wall fill & shadow strengths calibrated to eye-comfort ranges across all 4 moods!
            if (morning != null)
            {
                morning.sunShadowStrength = 0.56f;
                morning.bloomIntensity = 0.22f;
                morning.bloomThreshold = 1.18f;
                morning.ceilingFillIntensity = 44f;
                EditorUtility.SetDirty(morning);
            }
            if (evening != null)
            {
                evening.sunShadowStrength = 0.60f;
                evening.bloomIntensity = 0.24f;
                evening.bloomThreshold = 1.15f;
                evening.postExposure = 0.16f;
                evening.ceilingFillIntensity = 46f;
                EditorUtility.SetDirty(evening);
            }
            if (night != null)
            {
                night.sunShadowStrength = 0.54f;
                night.bloomIntensity = 0.26f;
                night.bloomThreshold = 1.14f;
                night.ceilingFillIntensity = 36f;
                EditorUtility.SetDirty(night);
            }
            if (rain != null)
            {
                rain.sunShadowStrength = 0.52f;
                rain.bloomIntensity = 0.24f;
                rain.bloomThreshold = 1.15f;
                rain.ceilingFillIntensity = 40f;
                EditorUtility.SetDirty(rain);
            }
        }

        // =====================================================================
        // 2. Bedroom Hub v4 Environment Assembly (All 18 CC0 + 38 Custom FBXs)
        // =====================================================================
        private sealed class BedroomV4RuntimeHandles
        {
            public GameObject EnvRoot;
            public Transform CurtainLeft;
            public Transform CurtainRight;
            public Transform PennantBunting;
            public Transform OutsideTreeBranch;
            public Renderer WindowVistaRenderer;
            public Renderer GlowStickersRenderer;
        }

        private static BedroomV4RuntimeHandles BuildBedroomV4Environment(Dictionary<string, Material> mats)
        {
            BedroomV4RuntimeHandles h = new BedroomV4RuntimeHandles();
            GameObject envRoot = new GameObject("BedroomV4_Environment");
            h.EnvRoot = envRoot;

            // --- 1. Room Shell (58 x 52 x 28 UU, Static ContributeGI) ---
            GameObject shell = InstantiateCustom("ENV_RoomShell_v4", envRoot.transform, Vector3.zero, 0f, mats, markGiStatic: true);
            AddBoxColliderChild(shell.transform, "Col_Floor", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1.0f, 54f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Ceiling", new Vector3(0f, 28.5f, 0f), new Vector3(60f, 1.0f, 54f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_West", new Vector3(-29.6f, 14f, 0f), new Vector3(1.2f, 28f, 54f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_East", new Vector3(+29.6f, 14f, 0f), new Vector3(1.2f, 28f, 54f), SeamSurfaceKind.Wood);
            // South wall split around ajar door (Unity X in [-13.5, -4.5]) + hallway backstop
            AddBoxColliderChild(shell.transform, "Col_Wall_South_East", new Vector3(12.25f, 14f, -26.6f), new Vector3(33.5f, 28f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_South_West", new Vector3(-21.25f, 14f, -26.6f), new Vector3(15.5f, 28f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_South_DoorStop", new Vector3(-9.0f, 14f, -27.2f), new Vector3(9.5f, 28f, 1.0f), SeamSurfaceKind.Wood);
            // North wall split around twin-bay window (Unity X in [-13.0, +7.0], Y in [6.2, 20.4])
            AddBoxColliderChild(shell.transform, "Col_Wall_North_BelowWin", new Vector3(-3.0f, 3.1f, 26.6f), new Vector3(20.0f, 6.2f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_North_AboveWin", new Vector3(-3.0f, 24.2f, 26.6f), new Vector3(20.0f, 7.6f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_North_West", new Vector3(-21.0f, 14f, 26.6f), new Vector3(16.0f, 28f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_North_East", new Vector3(18.0f, 14f, 26.6f), new Vector3(22.0f, 28f, 1.2f), SeamSurfaceKind.Wood);
            // Deep Playable Window Sill (top exact Y = 6.20 UU!) + Glass blocker + High Wall Shelves
            AddBoxColliderChild(shell.transform, "Col_Window_Sill", new Vector3(-3.0f, 5.97f, 26.45f), new Vector3(21.6f, 0.46f, 3.05f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Window_Glass", new Vector3(-3.0f, 13.3f, 27.95f), new Vector3(20.5f, 14.5f, 0.40f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Shelf_EastHigh", new Vector3(28.0f, 17.4f, 8.25f), new Vector3(2.0f, 0.36f, 13.5f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Shelf_WestNW", new Vector3(-28.0f, 14.6f, 18.5f), new Vector3(1.85f, 0.34f, 8.2f), SeamSurfaceKind.Wood);

            // Subtle transparent window glass pane (non-solid visual)
            GameObject winGlass = InstantiateCustom("ENV_WindowGlass_v4", envRoot.transform, new Vector3(-3.0f, 13.3f, 27.60f), 0f, mats, markGiStatic: false);
            winGlass.name = "WindowGlass_Pane";
            SetShadowCasting(winGlass, ShadowCastingMode.Off);

            // Ceiling Pendant Fixture (CC0 #7: 1.81 x 1.81 x 4.00 UU, bottom at Y=24.0 -> top touches ceiling Y=28.00!)
            GameObject ceilLamp = InstantiateCc0("CC0_Lamp_CeilingPendant", envRoot.transform, new Vector3(0.0f, 24.0f, -1.0f), 0f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(ceilLamp, "Col_CeilingPendant", SeamSurfaceKind.Wood, inset: 0.04f);

            // Wind-Swaying Draped Linen Curtains (non-solid cloth, pivoted cleanly at curtain rod Y = 21.80!)
            GameObject curtL = InstantiateCustom("ENV_Curtain_L_v4", envRoot.transform, new Vector3(-13.85f, 21.80f, 25.10f), 0f, mats, markGiStatic: false);
            curtL.name = "CurtainCloth_Left";
            h.CurtainLeft = curtL.transform;

            GameObject curtR = InstantiateCustom("ENV_Curtain_R_v4", envRoot.transform, new Vector3(+7.85f, 21.80f, 25.10f), 0f, mats, markGiStatic: false);
            curtR.name = "CurtainCloth_Right";
            h.CurtainRight = curtR.transform;

            // Wind-Swaying Overhead Fabric Pennant Bunting (non-solid overhead cloth garland!)
            GameObject bunting = InstantiateCustom("ENV_PennantBunting_v4", envRoot.transform, new Vector3(0.0f, 21.0f, 16.0f), 0f, mats, markGiStatic: false);
            bunting.name = "NonSolid_PennantBunting";
            h.PennantBunting = bunting.transform;

            // --- 2. Ghibli Outside-Window Vista + Swaying Tree Branch Casting Dappled Shadows! ---
            GameObject vista = InstantiateCustom("ENV_WindowVista_v4", envRoot.transform, Vector3.zero, 0f, mats, markGiStatic: false);
            vista.name = "Vista_OutsideWindow_v4";
            SetShadowCasting(vista, ShadowCastingMode.Off); // Never blocks directional sun coming from North-West!
            h.WindowVistaRenderer = vista.GetComponentInChildren<Renderer>();

            GameObject treeBranch = InstantiateCustom("ENV_WindowTreeBranch_v4", envRoot.transform, new Vector3(-14.5f, 16.5f, 31.5f), 0f, mats, markGiStatic: false);
            treeBranch.name = "Vista_TreeBranch_v4";
            SetShadowCasting(treeBranch, ShadowCastingMode.On); // Casts real gentle moving dappled leaf shadows onto bedroom floor!
            h.OutsideTreeBranch = treeBranch.transform;

            // --- 3. Wall Graphics (Crooked Taped Boy Posters, Family Drawing, Doorframe Height Chart, Glow Stickers) ---
            // West wall (X = -28.92, facing East +X -> yaw = +90 deg so Blender +Y faces Unity +X!)
            GameObject pRocket = InstantiateCustom("Poster_Rocket_v4", envRoot.transform, new Vector3(-28.92f, 15.8f, 6.2f), 90f, mats, markGiStatic: false);
            pRocket.transform.Rotate(0f, 0f, +2.8f, Space.Self);

            GameObject pDino = InstantiateCustom("Poster_Dino_v4", envRoot.transform, new Vector3(-28.92f, 14.8f, -5.2f), 90f, mats, markGiStatic: false);
            pDino.transform.Rotate(0f, 0f, -3.4f, Space.Self);

            // East wall above study desk (X = +28.92, facing West -X -> yaw = -90 deg!)
            GameObject pMecha = InstantiateCustom("Poster_Mecha_v4", envRoot.transform, new Vector3(+28.92f, 12.2f, 9.2f), -90f, mats, markGiStatic: false);
            pMecha.transform.Rotate(0f, 0f, +2.2f, Space.Self);

            GameObject dFamily = InstantiateCustom("Drawing_FamilyCrayon_v4", envRoot.transform, new Vector3(+28.92f, 11.4f, 1.8f), -90f, mats, markGiStatic: false);
            dFamily.transform.Rotate(0f, 0f, -4.0f, Space.Self);

            // Doorframe Crayon Height Chart on East casing of South door (facing North +Z into room -> yaw = 180 deg!)
            GameObject hChart = InstantiateCustom("HeightChart_Doorframe_v4", envRoot.transform, new Vector3(-3.88f, 1.15f, -25.56f), 180f, mats, markGiStatic: false);
            hChart.transform.Rotate(0f, 0f, 0.8f, Space.Self);

            // Scattered Glow-in-the-Dark Star/Moon/Saturn Stickers on West wall above bed headboard!
            GameObject glowStickers = InstantiateCustom("GlowSticker_Cluster_v4", envRoot.transform, new Vector3(-28.90f, 18.2f, 7.2f), 90f, mats, markGiStatic: false);
            SetShadowCasting(glowStickers, ShadowCastingMode.Off);
            h.GlowStickersRenderer = glowStickers.GetComponentInChildren<Renderer>();

            // --- 4. Zone 1 — Center: City Road-Map Play Rug Arena, PushBlock, Gamepad, Comic, Sneakers, Cap ---
            // Slightly off-axis (-4.5 deg), well clear of South ajar door sweep (Z < -18.0)!
            GameObject rug = InstantiateCustom("ENV_Rug_CityRoad_v4", envRoot.transform, new Vector3(1.5f, 0.0f, -5.8f), -4.5f, mats, markGiStatic: true);
            AddBoxColliderChild(rug.transform, "Col_Rug_Center", new Vector3(0f, 0.0225f, 0f), new Vector3(17.5f, 0.045f, 13.5f), SeamSurfaceKind.Rug);
            AddAngledBoxCollider(rug.transform, "Col_Rug_RampN", new Vector3(0f, 0.005f, +6.95f), new Vector3(18.0f, 0.045f, 0.65f), new Vector3(+5.5f, 0f, 0f), SeamSurfaceKind.Rug);
            AddAngledBoxCollider(rug.transform, "Col_Rug_RampS", new Vector3(0f, 0.005f, -6.95f), new Vector3(18.0f, 0.045f, 0.65f), new Vector3(-5.5f, 0f, 0f), SeamSurfaceKind.Rug);
            AddAngledBoxCollider(rug.transform, "Col_Rug_RampE", new Vector3(+8.95f, 0.005f, 0f), new Vector3(0.65f, 0.045f, 14.0f), new Vector3(0f, 0f, -5.5f), SeamSurfaceKind.Rug);
            AddAngledBoxCollider(rug.transform, "Col_Rug_RampW", new Vector3(-8.95f, 0.005f, 0f), new Vector3(0.65f, 0.045f, 14.0f), new Vector3(0f, 0f, +5.5f), SeamSurfaceKind.Rug);

            // Interactive Calibrated PushBlock (1.50 UU cube) placed just South of City Rug ramp lip!
            GameObject pushBlock = InstantiateCustom("PROP_PushBlock_v4", envRoot.transform, new Vector3(1.5f, 0.0f, -14.1f), 0f, mats, markGiStatic: false);
            pushBlock.name = "PROP_PushBlock_v2";
            BoxCollider pushCol = pushBlock.AddComponent<BoxCollider>();
            pushCol.center = new Vector3(0f, 0.75f, 0f);
            pushCol.size = new Vector3(1.50f, 1.50f, 1.50f);
            SeamSurfaceTag pushSurf = pushBlock.AddComponent<SeamSurfaceTag>();
            pushSurf.SurfaceKind = SeamSurfaceKind.Wood;

            Rigidbody pushRb = pushBlock.AddComponent<Rigidbody>();
            pushRb.mass = 20f;
            pushRb.linearDamping = 2.0f;
            pushRb.angularDamping = 4.0f;
            pushRb.constraints = RigidbodyConstraints.FreezeRotation;
            pushRb.interpolation = RigidbodyInterpolation.Interpolate;
            pushRb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            PushableProp pushable = pushBlock.AddComponent<PushableProp>();
            SerializedObject pushSo = new SerializedObject(pushable);
            pushSo.FindProperty("resistance").floatValue = 1.0f;
            pushSo.FindProperty("maxHorizontalSpeed").floatValue = 2.2f;
            pushSo.FindProperty("stopDamping").floatValue = 16.0f;
            pushSo.FindProperty("allowLedgeClimb").boolValue = true;
            pushSo.ApplyModifiedPropertiesWithoutUndo();

            // CC0 #9: Retro Gamepad (4.04 x 4.35 x 0.19 UU) placed NATURALLY on floor near rug/bedside (NOT crowding desk!)
            GameObject gamepad = InstantiateCc0("CC0_Toy_Gamepad", envRoot.transform, new Vector3(-4.8f, 0.0f, +3.8f), -26f, Vector3.one, mats, markGiStatic: false);
            // Tight stepped colliders on controller & cord (0.19 UU tall <= 0.45 StepOffset so doll steps onto it cleanly!)
            AddTightBoxColliderFromMesh(gamepad, "Col_Gamepad_Deck", SeamSurfaceKind.Wood, inset: 0.03f);

            // Vintage Kid Comic left open face-down beside City Rug edge!
            GameObject comic = InstantiateCustom("PROP_ComicOpen_v4", envRoot.transform, new Vector3(9.4f, 0.0f, -14.2f), -24f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(comic, "Col_ComicOpen", SeamSurfaceKind.Paper, inset: 0.03f);

            // Boy's Kicked Sneakers (one straight, one kicked sideways!) + Baseball Cap
            GameObject sneakers = InstantiateCustom("PROP_Sneakers_v4", envRoot.transform, new Vector3(-15.6f, 0.0f, -14.2f), 16f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(sneakers, "Col_Sneakers", SeamSurfaceKind.Cloth, inset: 0.04f);

            GameObject cap = InstantiateCustom("PROP_BaseballCap_v4", envRoot.transform, new Vector3(-8.2f, 0.0f, -15.4f), -38f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(cap, "Col_BaseballCap", SeamSurfaceKind.Cloth, inset: 0.04f);

            // --- 5. Zone 2 — West: Boy's Bed, Under-Bed Cardboard Fort (MARKAS RAHASIA), Nightstand & BookStack Climb ---
            GameObject bed = InstantiateCustom("ENV_Bed_v4", envRoot.transform, new Vector3(-18.5f, 0.0f, 7.0f), 0f, mats, markGiStatic: true);
            float bLegX = 8.67f;
            float bLegZ = 6.17f;
            AddBoxColliderChild(bed.transform, "Col_Bed_Leg_FL", new Vector3(+bLegX, 2.075f, -bLegZ), new Vector3(0.90f, 4.15f, 0.90f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bed.transform, "Col_Bed_Leg_FR", new Vector3(+bLegX, 2.075f, +bLegZ), new Vector3(0.90f, 4.15f, 0.90f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bed.transform, "Col_Bed_Leg_HL", new Vector3(-bLegX, 5.20f, -bLegZ), new Vector3(0.90f, 10.40f, 0.90f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bed.transform, "Col_Bed_Leg_HR", new Vector3(-bLegX, 5.20f, +bLegZ), new Vector3(0.90f, 10.40f, 0.90f), SeamSurfaceKind.Wood);
            // Mattress slab strictly Y in [2.05, 4.35] -> 2.05 UU clear Under-Bed cavern!
            AddBoxColliderChild(bed.transform, "Col_Bed_MattressSlab", new Vector3(0.25f, 3.20f, 0f), new Vector3(17.9f, 2.30f, 13.4f), SeamSurfaceKind.Cloth);
            AddBoxColliderChild(bed.transform, "Col_Bed_Headboard", new Vector3(-8.40f, 7.35f, 0f), new Vector3(1.68f, 6.10f, 13.5f), SeamSurfaceKind.Wood);

            // CC0 #16: Throw Pillows resting cleanly on bed mattress top (Y = 4.35 UU!)
            GameObject bedPillows = InstantiateCc0("CC0_Pillow_Throw", envRoot.transform, new Vector3(-23.4f, 4.35f, 9.6f), 68f, new Vector3(0.95f, 0.95f, 0.95f), mats, markGiStatic: false);
            bedPillows.name = "CC0_Pillow_Throw_Cluster";
            AddTightBoxColliderFromMesh(bedPillows, "Col_ThrowPillows", SeamSurfaceKind.Cloth, inset: 0.06f);

            // Under-Bed Cardboard Fort ("MARKAS RAHASIA") — East, South & North arches WIDE OPEN for 1.40 UU standing & 0.88 UU crouch!
            GameObject fort = InstantiateCustom("ENV_UnderBedFort_v4", envRoot.transform, new Vector3(-18.5f, 0.0f, 7.0f), 0f, mats, markGiStatic: false);
            fort.name = "LivingBase_UnderBedBase_Fort";
            AddBoxColliderChild(fort.transform, "Col_Fort_Mat1", new Vector3(-1.4f, 0.016f, +0.8f), new Vector3(6.8f, 0.032f, 5.2f), SeamSurfaceKind.Cardboard);
            AddBoxColliderChild(fort.transform, "Col_Fort_EastFlapN", new Vector3(+8.40f, 0.99f, +4.25f), new Vector3(0.18f, 1.98f, 3.0f), SeamSurfaceKind.Cardboard);
            AddBoxColliderChild(fort.transform, "Col_Fort_EastFlapS", new Vector3(+8.40f, 0.99f, -4.15f), new Vector3(0.18f, 1.98f, 2.8f), SeamSurfaceKind.Cardboard);
            AddBoxColliderChild(fort.transform, "Col_Fort_SouthWingE", new Vector3(+6.15f, 0.98f, -6.15f), new Vector3(3.2f, 1.96f, 0.24f), SeamSurfaceKind.Cardboard);
            AddBoxColliderChild(fort.transform, "Col_Fort_FoamCushion", new Vector3(-5.6f, 0.22f, -2.4f), new Vector3(2.9f, 0.44f, 3.4f), SeamSurfaceKind.Cloth);
            AddBoxColliderChild(fort.transform, "Col_Fort_MiniCrate", new Vector3(-6.6f, 0.76f, +2.5f), new Vector3(1.85f, 1.52f, 2.55f), SeamSurfaceKind.Wood);

            // CC0 #3: Painted Wooden Nightstand beside Bed (scaled gently to 3.98 x 3.89 x 2.85 UU exact top Y = 2.85!)
            GameObject nightstand = InstantiateCc0("CC0_Nightstand_Painted", envRoot.transform, new Vector3(-11.2f, 0.0f, -2.10f), 0f, new Vector3(1.70f, 1.00f, 1.65f), mats, markGiStatic: true);
            AddBoxColliderChild(nightstand.transform, "Col_Nightstand", new Vector3(0f, 1.425f, 0f), new Vector3(2.32f, 2.85f, 2.34f), SeamSurfaceKind.Wood);

            // CC0 #14 & #15: Retro Alarm Clock & Standing Photo Frame perched on West half of Nightstand (Y = 2.85 exact, leaves East climb lane clear!)
            GameObject alarmClock = InstantiateCc0("CC0_Clock_Alarm", envRoot.transform, new Vector3(-12.35f, 2.85f, -2.85f), 22f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(alarmClock, "Col_AlarmClock", SeamSurfaceKind.Wood, inset: 0.02f);

            GameObject standingFrame = InstantiateCc0("CC0_Frame_Standing", envRoot.transform, new Vector3(-12.35f, 2.85f, -1.25f), 52f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(standingFrame, "Col_StandingFrame", SeamSurfaceKind.Wood, inset: 0.02f);

            // Stair-Calibrated Hardcover BookStack Steps (0.35 / 0.70 / 1.05 / 1.40 UU -> Nightstand 2.85 -> Bed 4.35!)
            GameObject bookSteps = InstantiateCustom("ENV_BookStack_Steps_v4", envRoot.transform, new Vector3(-10.5f, 0.0f, -5.65f), 0f, mats, markGiStatic: false);
            AddBoxColliderChild(bookSteps.transform, "Col_Step1", new Vector3(-0.12f, 0.175f, -2.50f), new Vector3(3.10f, 0.35f, 2.40f), SeamSurfaceKind.Paper);
            AddBoxColliderChild(bookSteps.transform, "Col_Step2", new Vector3(+0.08f, 0.350f, -1.50f), new Vector3(2.95f, 0.70f, 2.35f), SeamSurfaceKind.Paper);
            AddBoxColliderChild(bookSteps.transform, "Col_Step3", new Vector3(-0.08f, 0.525f, -0.52f), new Vector3(2.85f, 1.05f, 2.30f), SeamSurfaceKind.Paper);
            AddBoxColliderChild(bookSteps.transform, "Col_Step4", new Vector3(0.00f, 0.700f, +0.46f), new Vector3(2.80f, 1.40f, 2.40f), SeamSurfaceKind.Paper);

            // --- 6. Zone 3 — North-East: Boy-Scale Study & Robot Desk (Y = 4.65 UU) + Skewed Chair + Workshop Breathing Room ---
            GameObject desk = InstantiateCustom("ENV_StudyDesk_v4", envRoot.transform, new Vector3(24.2f, 0.0f, 7.2f), 0f, mats, markGiStatic: true);
            AddBoxColliderChild(desk.transform, "Col_Desk_Top", new Vector3(0f, 4.47f, 0f), new Vector3(8.8f, 0.36f, 16.0f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(desk.transform, "Col_Desk_Pedestal", new Vector3(+0.15f, 2.15f, -5.75f), new Vector3(7.95f, 4.30f, 3.80f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(desk.transform, "Col_Desk_LegNE", new Vector3(+3.85f, 2.15f, +7.45f), new Vector3(0.58f, 4.30f, 0.58f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(desk.transform, "Col_Desk_LegNW", new Vector3(-3.85f, 2.15f, +7.45f), new Vector3(0.58f, 4.30f, 0.58f), SeamSurfaceKind.Wood);

            // Braided Power Strip + Cable hugging East baseboard from outlet (X=+28.85, Z=+2.8 — surge box clear in open desk knee bay!)
            GameObject powerStrip = InstantiateCustom("ENV_PowerStrip_v4", envRoot.transform, new Vector3(28.85f, 0.0f, 2.8f), 0f, mats, markGiStatic: false);
            AddBoxColliderChild(powerStrip.transform, "Col_PowerStrip", new Vector3(-1.65f, 0.13f, +2.60f), new Vector3(0.86f, 0.26f, 2.65f), SeamSurfaceKind.Wood);

            // Desk Surface Story Props (All grounded strictly at Y = 4.650 UU, natural lived-in spacing!)
            GameObject cutMat = InstantiateCustom("PROP_CuttingMat_v4", envRoot.transform, new Vector3(22.5f, 4.65f, 6.7f), 2.5f, mats, markGiStatic: false);
            AddBoxColliderChild(cutMat.transform, "Col_CuttingMat", new Vector3(0f, 0.018f, 0f), new Vector3(4.2f, 0.036f, 5.8f), SeamSurfaceKind.Cardboard);

            GameObject sketchbook = InstantiateCustom("PROP_SketchbookOpen_v4", envRoot.transform, new Vector3(22.3f, 4.686f, 6.2f), -98f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(sketchbook, "Col_SketchbookOpen", SeamSurfaceKind.Paper, inset: 0.02f);

            GameObject scrapTray = InstantiateCustom("PROP_ScrapTray_BarangKeren_v4", envRoot.transform, new Vector3(26.5f, 4.65f, 9.8f), 6f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(scrapTray, "Col_ScrapTray", SeamSurfaceKind.Wood, inset: 0.02f);

            GameObject tablet = InstantiateCustom("PROP_DimmedTablet_v4", envRoot.transform, new Vector3(24.8f, 4.65f, 1.35f), 104f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(tablet, "Col_DimmedTablet", SeamSurfaceKind.Wood, inset: 0.02f);

            GameObject kidMug = InstantiateCustom("PROP_KidCeramicMug_v4", envRoot.transform, new Vector3(21.4f, 4.65f, 10.8f), 28f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(kidMug, "Col_KidMug", SeamSurfaceKind.Wood, inset: 0.02f);

            // CC0 #6: Retro Articulated Swing-Arm Desk Lamp at North-East desk corner
            GameObject deskLamp = InstantiateCc0("CC0_Lamp_DeskArm", envRoot.transform, new Vector3(26.9f, 4.65f, 13.4f), -44f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(deskLamp, "Col_DeskLampArm", SeamSurfaceKind.Wood, inset: 0.05f);

            // CC0 #10: Stationery Supplies Cluster beside cutting mat
            GameObject stationery = InstantiateCc0("CC0_Desk_Stationery", envRoot.transform, new Vector3(26.2f, 4.65f, 5.4f), 166f, Vector3.one, mats, markGiStatic: false);
            stationery.name = "CC0_Desk_Stationery_Cluster";
            AddTightBoxColliderFromMesh(stationery, "Col_DeskStationery", SeamSurfaceKind.Wood, inset: 0.03f);

            // CC0 #5: Small Potted Succulent at North-West desk corner
            GameObject succulent = InstantiateCc0("CC0_Plant_Succulent", envRoot.transform, new Vector3(21.4f, 4.65f, 13.6f), 18f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(succulent, "Col_Succulent", SeamSurfaceKind.Wood, inset: 0.04f);

            // CC0 #1: Pulled-Out Skewed Wooden Study Chair + Slumped Hoodie Draped Over Backrest!
            GameObject chairAsm = new GameObject("StudyChair_Assembly");
            chairAsm.transform.SetParent(envRoot.transform, false);
            chairAsm.transform.position = new Vector3(16.4f, 0.0f, 6.2f);
            chairAsm.transform.rotation = Quaternion.Euler(0f, 114f, 0f);

            GameObject chair = InstantiateCc0("CC0_Chair_Study", chairAsm.transform, Vector3.zero, 0f, Vector3.one, mats, markGiStatic: false);
            chair.transform.localPosition = Vector3.zero;
            chair.transform.localRotation = Quaternion.identity;
            // Seat top ~3.15 UU + legs & back colliders
            AddBoxColliderChild(chair.transform, "Col_Chair_Seat", new Vector3(0f, 2.98f, 0f), new Vector3(2.90f, 0.34f, 3.00f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(chair.transform, "Col_Chair_Back", new Vector3(0f, 4.82f, -1.55f), new Vector3(2.90f, 3.35f, 0.45f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(chair.transform, "Col_Chair_Base", new Vector3(0f, 1.45f, 0f), new Vector3(2.65f, 2.90f, 2.85f), SeamSurfaceKind.Wood);

            // Slumped pullover hoodie draped naturally over the chair backrest (child of StudyChair_Assembly, 0.00 UU gap!)
            GameObject hoodie = InstantiateCustom("PROP_Hoodie_Slumped_v4", chairAsm.transform, Vector3.zero, 0f, mats, markGiStatic: false);
            hoodie.transform.localPosition = new Vector3(0.0f, 6.25f, -1.55f);
            hoodie.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            AddTightBoxColliderFromMesh(hoodie, "Col_HoodieSlumped", SeamSurfaceKind.Cloth, inset: 0.06f);

            // CC0 #2: Wooden Step Stool bridging Floor -> Study Chair -> Desk!
            GameObject stool = InstantiateCc0("CC0_Stool_Wooden", envRoot.transform, new Vector3(12.2f, 0.0f, 5.4f), 26f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(stool, "Col_WoodenStool", SeamSurfaceKind.Wood, inset: 0.04f);

            // --- 7. Zone 4 — North: Twin-Bay Window Alcove (QuietMoment_WindowSill), Window Bench & Sunlit Houseplant ---
            GameObject winBench = InstantiateCustom("ENV_WindowBench_v4", envRoot.transform, new Vector3(-3.0f, 0.0f, 23.2f), 0f, mats, markGiStatic: true);
            AddBoxColliderChild(winBench.transform, "Col_WinBench_Seat", new Vector3(0f, 1.55f, 0f), new Vector3(11.0f, 3.10f, 4.0f), SeamSurfaceKind.Cloth);
            AddBoxColliderChild(winBench.transform, "Col_WinBench_Books", new Vector3(-3.55f, 3.88f, 0f), new Vector3(2.95f, 1.55f, 2.45f), SeamSurfaceKind.Paper);

            // QuietMoment_WindowSill Cushion + Adventure Toy Binoculars centered cleanly on deep sill (Z in [24.93, 27.97], Y = 6.20 UU!)
            GameObject winCushion = InstantiateCustom("PROP_WindowCushion_v4", envRoot.transform, new Vector3(-3.6f, 6.20f, 26.25f), 2f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(winCushion, "Col_WindowCushion", SeamSurfaceKind.Cloth, inset: 0.03f);

            GameObject bino = InstantiateCustom("PROP_ToyBinoculars_v4", envRoot.transform, new Vector3(+1.4f, 6.20f, 26.15f), -24f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(bino, "Col_ToyBinoculars", SeamSurfaceKind.Wood, inset: 0.02f);

            // CC0 #4: Terracotta Potted Houseplant basking in bright North-West window corner!
            GameObject plantBig = InstantiateCc0("CC0_Plant_Terracotta", envRoot.transform, new Vector3(-22.8f, 0.0f, 21.8f), 34f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(plantBig, "Col_PlantTerracotta", SeamSurfaceKind.Wood, inset: 0.08f);

            // --- 8. Zone 5 — East & South-West: Bookshelf, Wardrobe, SidequestPocket_BrokenToy & Cozy Corner ---
            // Tall Bookshelf with slightly pulled-out lower drawer & horizontal book stack!
            GameObject bookshelf = InstantiateCustom("ENV_Bookshelf_v4", envRoot.transform, new Vector3(13.2f, 0.0f, 23.8f), 0f, mats, markGiStatic: true);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Back", new Vector3(0f, 8.10f, +1.46f), new Vector3(9.4f, 16.2f, 0.28f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_SideL", new Vector3(-4.51f, 8.10f, 0f), new Vector3(0.38f, 16.2f, 3.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_SideR", new Vector3(+4.51f, 8.10f, 0f), new Vector3(0.38f, 16.2f, 3.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Top", new Vector3(0f, 15.97f, 0f), new Vector3(9.7f, 0.46f, 3.4f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_PulledDrawer", new Vector3(0f, 0.825f, -1.05f), new Vector3(8.5f, 1.65f, 4.4f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Shelf0", new Vector3(0f, 2.49f, 0f), new Vector3(8.64f, 0.32f, 2.94f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Shelf1", new Vector3(0f, 5.49f, 0f), new Vector3(8.64f, 0.32f, 2.94f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Shelf2", new Vector3(0f, 8.49f, 0f), new Vector3(8.64f, 0.32f, 2.94f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Shelf3", new Vector3(0f, 11.49f, 0f), new Vector3(8.64f, 0.32f, 2.94f), SeamSurfaceKind.Wood);

            // CC0 #8: Encyclopedia Book Sets filling Bookshelf shelves 0, 1, 2 (grounded strictly on shelf tops 2.65 / 5.65 / 8.65!)
            GameObject enc0 = InstantiateCc0("CC0_Books_Encyclopedia", envRoot.transform, new Vector3(14.6f, 2.65f, 23.75f), 0f, Vector3.one, mats, markGiStatic: false);
            enc0.name = "CC0_Books_Encyclopedia_S0_Cluster";
            AddTightBoxColliderFromMesh(enc0, "Col_Enc0", SeamSurfaceKind.Paper, inset: 0.03f);

            GameObject enc1 = InstantiateCc0("CC0_Books_Encyclopedia", envRoot.transform, new Vector3(11.8f, 5.65f, 23.75f), 0f, Vector3.one, mats, markGiStatic: false);
            enc1.name = "CC0_Books_Encyclopedia_S1_Cluster";
            AddTightBoxColliderFromMesh(enc1, "Col_Enc1", SeamSurfaceKind.Paper, inset: 0.03f);

            GameObject enc2 = InstantiateCc0("CC0_Books_Encyclopedia", envRoot.transform, new Vector3(14.6f, 8.65f, 23.75f), 0f, Vector3.one, mats, markGiStatic: false);
            enc2.name = "CC0_Books_Encyclopedia_S2_Cluster";
            AddTightBoxColliderFromMesh(enc2, "Col_Enc2", SeamSurfaceKind.Paper, inset: 0.03f);

            // CC0 #17: Cute Rubber Duck perched humorously on Bookshelf Shelf 2 (Y = 8.65 UU) beside space/mecha theme!
            GameObject duck = InstantiateCc0("CC0_Toy_RubberDuck", envRoot.transform, new Vector3(10.35f, 8.65f, 23.45f), -148f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(duck, "Col_RubberDuck", SeamSurfaceKind.Wood, inset: 0.02f);

            // Double-Door Wardrobe (1 door slightly ajar showing hanging boy clothes!)
            GameObject wardrobe = InstantiateCustom("ENV_Wardrobe_v4", envRoot.transform, new Vector3(25.8f, 0.0f, -14.8f), +90f, mats, markGiStatic: true);
            AddBoxColliderChild(wardrobe.transform, "Col_Wardrobe_Body", new Vector3(0f, 9.20f, 0f), new Vector3(11.3f, 18.4f, 6.2f), SeamSurfaceKind.Wood);

            // Heavy Toy Chest along South wall — leaving intentional open SidequestPocket_BrokenToy between Chest & Wardrobe!
            GameObject toyChest = InstantiateCustom("ENV_ToyChest_v4", envRoot.transform, new Vector3(9.2f, 0.0f, -23.0f), -174f, mats, markGiStatic: true);
            AddBoxColliderChild(toyChest.transform, "Col_ToyChest", new Vector3(0f, 1.55f, 0f), new Vector3(6.6f, 3.10f, 3.6f), SeamSurfaceKind.Wood);

            // CC0 #18: Soccer Ball tucked casually near Wardrobe/South-East corner (keeps SidequestPocket_BrokenToy center open!)
            GameObject football = InstantiateCc0("CC0_Toy_Football", envRoot.transform, new Vector3(20.6f, 0.0f, -22.8f), 18f, Vector3.one, mats, markGiStatic: false);
            SphereCollider ballCol = football.AddComponent<SphereCollider>();
            ballCol.center = new Vector3(0f, 1.07f, 0f);
            ballCol.radius = 1.07f;
            football.AddComponent<SeamSurfaceTag>().SurfaceKind = SeamSurfaceKind.Cloth;

            // CC0 #11: Corrugated Cardboard Boxes as organic climb connectors (near Wardrobe/Desk & near Window Bench)
            GameObject cardBox1 = InstantiateCc0("CC0_Box_Cardboard", envRoot.transform, new Vector3(25.4f, 0.0f, -6.2f), -9f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(cardBox1, "Col_CardBox1", SeamSurfaceKind.Cardboard, inset: 0.04f);

            GameObject cardBox2 = InstantiateCc0("CC0_Box_Cardboard", envRoot.transform, new Vector3(-13.8f, 0.0f, 22.4f), 11f, Vector3.one, mats, markGiStatic: false);
            cardBox2.name = "CC0_Box_Cardboard_NW";
            AddTightBoxColliderFromMesh(cardBox2, "Col_CardBox2", SeamSurfaceKind.Cardboard, inset: 0.04f);

            // CC0 #12: Wooden Storage Crate in South-West corner + Leaning Wooden Ruler Ramp kissing its East lip cleanly!
            GameObject crate = InstantiateCc0("CC0_Crate_Wooden", envRoot.transform, new Vector3(-23.2f, 0.0f, -9.8f), 84f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(crate, "Col_WoodenCrate", SeamSurfaceKind.Wood, inset: 0.04f);

            GameObject rulerRamp = InstantiateCustom("PROP_WoodenRulerRamp_v4", envRoot.transform, new Vector3(-13.25f, 0.0f, -8.8f), 84f, mats, markGiStatic: false);
            AddAngledBoxCollider(rulerRamp.transform, "Col_RulerRamp", new Vector3(0f, 1.32f, -3.25f), new Vector3(1.45f, 0.14f, 6.95f), new Vector3(-21.6f, 0f, 0f), SeamSurfaceKind.Wood);

            // CC0 #13: Wicker Laundry Hamper + Cozy Corner (Toy Xylophone & Vintage Biscuit Tin!)
            GameObject hamper = InstantiateCc0("CC0_Basket_Wicker", envRoot.transform, new Vector3(-24.4f, 0.0f, -20.6f), 26f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(hamper, "Col_WickerHamper", SeamSurfaceKind.Cardboard, inset: 0.06f);

            GameObject xylophone = InstantiateCustom("PROP_ToyXylophone_v4", envRoot.transform, new Vector3(-18.2f, 0.0f, -21.2f), 16f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(xylophone, "Col_ToyXylophone", SeamSurfaceKind.Wood, inset: 0.03f);

            GameObject biscuitTin = InstantiateCustom("PROP_BiscuitTin_v4", envRoot.transform, new Vector3(-13.6f, 0.0f, -22.8f), -18f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(biscuitTin, "Col_BiscuitTin", SeamSurfaceKind.Wood, inset: 0.02f);

            // --- 9. Semantic Future Roadmap Anchors & Pockets (Phase 4B-3, Phase 6, Phase 7, Phase 8) ---
            GameObject anchors = new GameObject("BedroomV4_FutureAnchors");
            anchors.transform.SetParent(envRoot.transform, false);
            CreateAnchorMarker(anchors.transform, "LivingBase_UnderBed", new Vector3(-18.5f, 0.05f, 7.0f));
            CreateAnchorMarker(anchors.transform, "QuietMoment_FortCorner", new Vector3(-23.2f, 0.44f, 4.6f));
            CreateAnchorMarker(anchors.transform, "QuietMoment_WindowSill", new Vector3(-3.0f, 6.20f, 25.45f));
            CreateAnchorMarker(anchors.transform, "SidequestPocket_BrokenToy", new Vector3(16.2f, 0.05f, -18.5f));
            CreateAnchorMarker(anchors.transform, "ExitHook_SouthDoor_Hallway", new Vector3(-9.0f, 0.30f, -26.2f));
            CreateAnchorMarker(anchors.transform, "ExitHook_AirVent_HighRoad", new Vector3(+18.0f, 20.2f, 25.6f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_CurtainL", new Vector3(-15.3f, 21.8f, 25.05f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_CurtainC", new Vector3(-3.0f, 21.8f, 25.05f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_CurtainR", new Vector3(+9.3f, 21.8f, 25.05f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_Bunting_01", new Vector3(+15.5f, 18.8f, 15.2f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_Bunting_02", new Vector3(+21.8f, 18.2f, 5.2f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_Bunting_03", new Vector3(-21.8f, 19.6f, 18.0f));
            CreateAnchorMarker(anchors.transform, "StitchPoint_CurtainHem", new Vector3(-13.85f, 4.40f, 25.10f));
            CreateAnchorMarker(anchors.transform, "StitchPoint_FortFlap", new Vector3(-10.35f, 0.74f, 4.08f));

            return h;
        }

        // =====================================================================
        // 3. Lighting, 4-Mood Atmosphere Controller, Sunbeams, Dust/Rain & RoomLife
        // =====================================================================
        private static Volume BuildGlobalPostProcessVolume(VolumeProfile profile)
        {
            GameObject volGo = new GameObject("Global_PostProcessVolume");
            volGo.layer = 0;
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.weight = 1f;
            vol.sharedProfile = profile;
            return vol;
        }

        private static SeamkeepAtmosphereController BuildLightingAndAtmosphere(
            Dictionary<string, Material> mats,
            Volume globalVol,
            BedroomV4RuntimeHandles handles,
            SeamkeepMoodPreset mMorning,
            SeamkeepMoodPreset mEvening,
            SeamkeepMoodPreset mNight,
            SeamkeepMoodPreset mRain,
            out SeamkeepRoomLife roomLife)
        {
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            GameObject root = new GameObject("BedroomV4_Atmosphere");

            // 1. Directional Window Light (1 of 1 Directional Shadow Casters, Mixed GI)
            GameObject sunGo = new GameObject("Sun_BedroomWindowLight");
            sunGo.transform.SetParent(root.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(20f, 154f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.color = new Color(1.00f, 0.78f, 0.54f);
            sun.intensity = 2.45f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.60f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.26f;
            RenderSettings.sun = sun;

            // 2. Window Sky Bounce Fill (Non-shadow, Mixed GI so soft daylight bounces up onto the cream ceiling too!)
            Light winBounce = CreatePointLight(root.transform, "PointLight_WindowSkyBounce", new Vector3(-3.0f, 13.5f, 21.5f),
                new Color(1.00f, 0.82f, 0.58f), 46f, 48f);
            winBounce.lightmapBakeType = LightmapBakeType.Mixed;

            // 3. Desk Lamp SpotLight (Local Shadow Caster #1, Mixed GI) + Warm Bounce Fill
            GameObject deskSpotGo = new GameObject("SpotLight_DeskLamp");
            deskSpotGo.transform.SetParent(root.transform, false);
            deskSpotGo.transform.position = new Vector3(26.1f, 8.20f, 12.6f);
            deskSpotGo.transform.LookAt(new Vector3(23.2f, 4.65f, 7.2f), Vector3.up);
            Light deskSpot = deskSpotGo.AddComponent<Light>();
            deskSpot.type = LightType.Spot;
            deskSpot.lightmapBakeType = LightmapBakeType.Mixed;
            deskSpot.color = new Color(1.00f, 0.79f, 0.48f);
            deskSpot.intensity = 42f;
            deskSpot.range = 28f;
            deskSpot.spotAngle = 114f;
            deskSpot.innerSpotAngle = 48f;
            deskSpot.shadows = LightShadows.Soft;
            deskSpot.shadowStrength = 0.58f;
            deskSpot.shadowBias = 0.03f;
            deskSpot.shadowNormalBias = 0.22f;

            Light deskBounce = CreatePointLight(root.transform, "PointLight_DeskWarmBounce", new Vector3(22.0f, 8.2f, 7.4f),
                new Color(1.00f, 0.82f, 0.56f), 22f, 28f);

            // 4. Bedside Warm Pool SpotLight (Local Shadow Caster #2, Mixed GI) + Warm Bounce Fill
            GameObject nsSpotGo = new GameObject("SpotLight_NightstandLamp");
            nsSpotGo.transform.SetParent(root.transform, false);
            nsSpotGo.transform.position = new Vector3(-13.8f, 9.20f, -1.6f);
            nsSpotGo.transform.LookAt(new Vector3(-11.2f, 2.85f, -2.1f), Vector3.up);
            Light nsSpot = nsSpotGo.AddComponent<Light>();
            nsSpot.type = LightType.Spot;
            nsSpot.lightmapBakeType = LightmapBakeType.Mixed;
            nsSpot.color = new Color(1.00f, 0.78f, 0.48f);
            nsSpot.intensity = 32f;
            nsSpot.range = 24f;
            nsSpot.spotAngle = 118f;
            nsSpot.innerSpotAngle = 52f;
            nsSpot.shadows = LightShadows.Soft;
            nsSpot.shadowStrength = 0.56f;
            nsSpot.shadowBias = 0.03f;
            nsSpot.shadowNormalBias = 0.22f;

            Light nsBounce = CreatePointLight(root.transform, "PointLight_NightstandWarmBounce", new Vector3(-12.2f, 5.8f, -1.2f),
                new Color(1.00f, 0.80f, 0.52f), 18f, 26f);

            // 5. Ceiling Pendant Warm Fill (Non-shadow)
            Light ceilFill = CreatePointLight(root.transform, "PointLight_CeilingPendantFill", new Vector3(0.0f, 22.8f, -1.0f),
                new Color(1.00f, 0.88f, 0.72f), 26f, 56f);

            // 6. Under-Bed Fort Fairy Glow Fill (Non-shadow — keeps MARKAS RAHASIA warm & readable!)
            Light underBedFill = CreatePointLight(root.transform, "PointLight_UnderBedBaseFairyGlow", new Vector3(-18.5f, 1.48f, 7.0f),
                new Color(1.00f, 0.80f, 0.50f), 20f, 22f);

            // 7. Rain Condensation Glass Sheen Quad inside recessed North window
            GameObject rainGlass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rainGlass.name = "VFX_RainGlassSheen";
            rainGlass.transform.SetParent(root.transform, false);
            rainGlass.transform.position = new Vector3(-3.0f, 13.3f, 27.32f);
            rainGlass.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            rainGlass.transform.localScale = new Vector3(19.6f, 13.9f, 1f);
            UnityEngine.Object.DestroyImmediate(rainGlass.GetComponent<Collider>());
            Renderer rainGlassRend = rainGlass.GetComponent<Renderer>();
            if (rainGlassRend != null && mats.TryGetValue("MAT_V4_RainGlass", out Material rgMat))
            {
                rainGlassRend.sharedMaterial = rgMat;
                rainGlassRend.shadowCastingMode = ShadowCastingMode.Off;
                rainGlassRend.enabled = false;
            }

            // 8. Soft Low-Alpha Angled Window Sunbeam Cones (Morning & Evening via SeamkeepRoomLife!)
            Renderer[] sunbeams = BuildWindowSunbeamCones(root.transform, mats);

            // 9. Drifting Sunlit Dust Motes & Diagonal Window Rain Streaks
            ParticleSystem dustPs = BuildSunlitDustMotes(root.transform);
            ParticleSystem rainPs = BuildWindowRainStreaks(root.transform);

            // 10. Ambient Room Tone & Rain Murmur Audio Beds
            AudioClip roomToneClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioSfxFolder}/AMB_Bedroom_RoomTone_Loop.wav");
            AudioClip rainMurmurClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioSfxFolder}/AMB_Window_RainMurmur_Loop.wav");

            GameObject roomToneGo = new GameObject("Audio_BedroomRoomTone");
            roomToneGo.transform.SetParent(root.transform, false);
            AudioSource roomToneSrc = roomToneGo.AddComponent<AudioSource>();
            roomToneSrc.clip = roomToneClip;
            roomToneSrc.loop = true;
            roomToneSrc.playOnAwake = true;
            roomToneSrc.spatialBlend = 0f;
            roomToneSrc.volume = 0.24f;

            GameObject rainAudioGo = new GameObject("Audio_WindowRainMurmur");
            rainAudioGo.transform.SetParent(root.transform, false);
            rainAudioGo.transform.position = new Vector3(-3.0f, 12.0f, 26.0f);
            AudioSource rainSrc = rainAudioGo.AddComponent<AudioSource>();
            rainSrc.clip = rainMurmurClip;
            rainSrc.loop = true;
            rainSrc.playOnAwake = true;
            rainSrc.spatialBlend = 0.25f;
            rainSrc.volume = 0f;

            // Wire SeamkeepAtmosphereController (F5-F8)
            SeamkeepAtmosphereController atmo = root.AddComponent<SeamkeepAtmosphereController>();
            SerializedObject so = new SerializedObject(atmo);
            so.FindProperty("morningPreset").objectReferenceValue = mMorning;
            so.FindProperty("eveningPreset").objectReferenceValue = mEvening;
            so.FindProperty("nightPreset").objectReferenceValue = mNight;
            so.FindProperty("rainPreset").objectReferenceValue = mRain;
            so.FindProperty("initialMood").enumValueIndex = (int)SeamkeepMoodKind.Evening;
            so.FindProperty("sunDirectionalLight").objectReferenceValue = sun;
            so.FindProperty("windowBounceLight").objectReferenceValue = winBounce;
            so.FindProperty("deskSpotLight").objectReferenceValue = deskSpot;
            so.FindProperty("deskBounceLight").objectReferenceValue = deskBounce;
            so.FindProperty("nightstandSpotLight").objectReferenceValue = nsSpot;
            so.FindProperty("nightstandBounceLight").objectReferenceValue = nsBounce;
            so.FindProperty("ceilingWarmFillLight").objectReferenceValue = ceilFill;
            so.FindProperty("underBedBaseFillLight").objectReferenceValue = underBedFill;
            so.FindProperty("globalVolume").objectReferenceValue = globalVol;
            so.FindProperty("windowSkyBackdropRenderer").objectReferenceValue = null; // Driven per-submesh by SeamkeepRoomLife!
            so.FindProperty("rainCondensationRenderer").objectReferenceValue = rainGlassRend;
            so.FindProperty("dustMotesParticles").objectReferenceValue = dustPs;
            so.FindProperty("windowRainParticles").objectReferenceValue = rainPs;
            so.FindProperty("roomToneSource").objectReferenceValue = roomToneSrc;
            so.FindProperty("rainMurmurSource").objectReferenceValue = rainSrc;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Wire SeamkeepRoomLife (0 B/frame GC micro-motion, sunbeams, vista sky sync, glow stickers & MotionBlur!)
            roomLife = root.AddComponent<SeamkeepRoomLife>();
            SerializedObject lifeSo = new SerializedObject(roomLife);
            lifeSo.FindProperty("atmosphereController").objectReferenceValue = atmo;
            lifeSo.FindProperty("globalVolume").objectReferenceValue = globalVol;
            lifeSo.FindProperty("curtainLeft").objectReferenceValue = handles.CurtainLeft;
            lifeSo.FindProperty("curtainRight").objectReferenceValue = handles.CurtainRight;
            lifeSo.FindProperty("pennantBunting").objectReferenceValue = handles.PennantBunting;
            lifeSo.FindProperty("outsideTreeBranch").objectReferenceValue = handles.OutsideTreeBranch;
            lifeSo.FindProperty("windowVistaRenderer").objectReferenceValue = handles.WindowVistaRenderer;
            lifeSo.FindProperty("glowStickersRenderer").objectReferenceValue = handles.GlowStickersRenderer;
            SerializedProperty beamProp = lifeSo.FindProperty("sunbeamRenderers");
            beamProp.arraySize = sunbeams.Length;
            for (int i = 0; i < sunbeams.Length; i++)
            {
                beamProp.GetArrayElementAtIndex(i).objectReferenceValue = sunbeams[i];
            }
            lifeSo.ApplyModifiedPropertiesWithoutUndo();

            return atmo;
        }

        private static Renderer[] BuildWindowSunbeamCones(Transform parent, Dictionary<string, Material> mats)
        {
            mats.TryGetValue("MAT_V4_Sunbeam", out Material beamMat);
            List<Renderer> list = new List<Renderer>(2);

            // Two delicate feathered-alpha angled window light shafts streaming through North twin-bay window!
            (string name, Vector3 pos, Vector3 scale)[] specs =
            {
                ("VFX_WindowLightShaft_West", new Vector3(-5.2f, 9.4f, 15.6f), new Vector3(8.2f, 19.5f, 1f)),
                ("VFX_WindowLightShaft_East", new Vector3(+3.6f, 9.4f, 15.6f), new Vector3(8.2f, 19.5f, 1f)),
            };

            for (int i = 0; i < specs.Length; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = specs[i].name;
                go.transform.SetParent(parent, false);
                go.transform.position = specs[i].pos;
                go.transform.rotation = Quaternion.Euler(28f, -24f, 0f);
                go.transform.localScale = specs[i].scale;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                Renderer r = go.GetComponent<Renderer>();
                if (r != null)
                {
                    if (beamMat != null) r.sharedMaterial = beamMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    list.Add(r);
                }
            }

            return list.ToArray();
        }

        private static void BuildLightProbesAndReflectionProbe(Transform parent)
        {
            // 1. 3D Light Probe Group covering Floor, Rug, Under-Bed Fort, Bed, Desk, Window Sill & Skyway!
            GameObject lpgGo = new GameObject("BedroomV4_LightProbeGroup");
            lpgGo.transform.SetParent(parent, false);
            LightProbeGroup lpg = lpgGo.AddComponent<LightProbeGroup>();

            List<Vector3> probes = new List<Vector3>(140);
            // Main 3D room lattice (3 vertical tiers)
            float[] xs = { -24f, -15f, -6f, +4f, +14f, +23f };
            float[] zs = { -20f, -11f, -2f, +8f, +18f };
            float[] ys = { 1.2f, 5.8f, 14.5f };
            for (int iy = 0; iy < ys.Length; iy++)
            {
                for (int ix = 0; ix < xs.Length; ix++)
                {
                    for (int iz = 0; iz < zs.Length; iz++)
                    {
                        probes.Add(new Vector3(xs[ix], ys[iy], zs[iz]));
                    }
                }
            }

            // Dense Under-Bed Fort ("MARKAS RAHASIA") cluster for rich warm fairy-glow GI on SK_SeamDoll!
            float[] ubXs = { -24f, -19.5f, -15f, -11f };
            float[] ubZs = { 2.5f, 7.0f, 11.5f };
            for (int ix = 0; ix < ubXs.Length; ix++)
            {
                for (int iz = 0; iz < ubZs.Length; iz++)
                {
                    probes.Add(new Vector3(ubXs[ix], 0.65f, ubZs[iz]));
                    probes.Add(new Vector3(ubXs[ix], 1.55f, ubZs[iz]));
                }
            }

            // Desk Surface, Bed Top & Window Sill Hero Perches
            probes.Add(new Vector3(23.0f, 5.4f, 6.5f));
            probes.Add(new Vector3(24.5f, 5.4f, 10.5f));
            probes.Add(new Vector3(23.5f, 5.4f, 2.5f));
            probes.Add(new Vector3(-18.5f, 5.2f, 7.0f));
            probes.Add(new Vector3(-11.0f, 3.6f, -2.0f));
            probes.Add(new Vector3(-6.0f, 7.0f, 25.0f));
            probes.Add(new Vector3(-2.5f, 7.0f, 25.0f));
            probes.Add(new Vector3(+2.0f, 7.0f, 25.0f));

            lpg.probePositions = probes.ToArray();

            // 2. Single Interior Box-Projected Reflection Probe (256px baked, covers whole 58x28x52 UU room!)
            GameObject rpGo = new GameObject("BedroomV4_ReflectionProbe");
            rpGo.transform.SetParent(parent, false);
            rpGo.transform.position = new Vector3(0.0f, 11.5f, 0.0f);
            ReflectionProbe rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.resolution = 256;
            rp.boxProjection = true;
            rp.size = new Vector3(58f, 28f, 52f);
            rp.center = new Vector3(0f, 2.5f, 0f);
            rp.intensity = 0.85f;
            rp.nearClipPlane = 0.3f;
            rp.farClipPlane = 90f;
            rp.clearFlags = ReflectionProbeClearFlags.SolidColor;
            rp.backgroundColor = new Color(0.54f, 0.44f, 0.38f, 1f);
        }

        private static Light CreatePointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static ParticleSystem BuildSunlitDustMotes(Transform parent)
        {
            GameObject go = new GameObject("VFX_SunlitDustMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-2.0f, 8.5f, 11.0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.prewarm = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.11f);
            main.startColor = new Color(1.00f, 0.90f, 0.68f, 0.45f);
            main.gravityModifier = -0.008f;
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 24f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 11f, 22f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.18f;

            ParticleSystem.ColorOverLifetimeModule colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colLife.color = g;

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Material moteMat = AssetDatabase.LoadAssetAtPath<Material>($"{V4CustomMaterialsFolder}/MAT_V4_DustMote.mat")
                    ?? AssetDatabase.LoadAssetAtPath<Material>($"{SharedMaterialsFolder}/MAT_VFX_DustMote.mat");
                if (moteMat != null) psr.sharedMaterial = moteMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            return ps;
        }

        private static ParticleSystem BuildWindowRainStreaks(Transform parent)
        {
            GameObject go = new GameObject("VFX_WindowRainStreaks");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-3.0f, 21.5f, 28.4f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, -10f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.prewarm = true;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(18f, 24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.10f);
            main.startColor = new Color(0.80f, 0.89f, 0.96f, 0.42f);
            main.gravityModifier = 0.2f;
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 0.5f, 2.2f);
            shape.rotation = new Vector3(90f, 0f, 0f);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Material rainMat = AssetDatabase.LoadAssetAtPath<Material>($"{SharedMaterialsFolder}/MAT_VFX_RainStreak.mat");
                if (rainMat != null) psr.sharedMaterial = rainMat;
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.velocityScale = 0.055f;
                psr.lengthScale = 2.8f;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            return ps;
        }

        private static Camera BuildMainCamera()
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(-3.3f, 2.0f, -14.5f);
            camGo.transform.LookAt(new Vector3(-2.4f, 1.15f, -10.8f), Vector3.up);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.56f, 0.46f, 0.44f, 1f);
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 240f;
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

        // =====================================================================
        // 4. Instantiation, Static GI Flags & Tight Collider Helpers
        // =====================================================================
        private static GameObject InstantiateCustom(
            string fbxName,
            Transform parent,
            Vector3 worldPos,
            float yawDeg,
            Dictionary<string, Material> mats,
            bool markGiStatic)
        {
            return InstantiateFbxAtPath($"{CustomModelsFolder}/{fbxName}.fbx", fbxName, parent, worldPos, yawDeg, Vector3.one, mats, markGiStatic);
        }

        private static GameObject InstantiateCc0(
            string slotName,
            Transform parent,
            Vector3 worldPos,
            float yawDeg,
            Vector3 scale,
            Dictionary<string, Material> mats,
            bool markGiStatic)
        {
            GameObject inst = InstantiateFbxAtPath($"{Cc0ModelsFolder}/{slotName}.fbx", slotName, parent, worldPos, yawDeg, scale, mats, markGiStatic);
            // Guarantee calibrated MAT_CC0_* materials are directly bound by submesh slot index!
            if (_cc0OrderedMatsBySlot.TryGetValue(slotName, out List<Material> ordered) && ordered != null && ordered.Count > 0)
            {
                MeshRenderer[] renderers = inst.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Material[] shared = renderers[r].sharedMaterials;
                    if (shared == null || shared.Length == 0) continue;
                    bool changed = false;
                    for (int m = 0; m < shared.Length; m++)
                    {
                        Material targetMat = m < ordered.Count ? ordered[m] : ordered[0];
                        if (targetMat != null && shared[m] != targetMat)
                        {
                            shared[m] = targetMat;
                            changed = true;
                        }
                    }
                    if (changed) renderers[r].sharedMaterials = shared;
                }
            }
            return inst;
        }

        private static GameObject InstantiateFbxAtPath(
            string path,
            string instanceName,
            Transform parent,
            Vector3 worldPos,
            float yawDeg,
            Vector3 scale,
            Dictionary<string, Material> mats,
            bool markGiStatic)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogError($"[BedroomV4 Builder] Missing FBX '{path}'.");
                return new GameObject(instanceName + "_MISSING");
            }

            GameObject inst = PrefabUtility.InstantiatePrefab(asset) as GameObject ?? UnityEngine.Object.Instantiate(asset);
            inst.name = instanceName;
            inst.transform.SetParent(parent, false);
            inst.transform.position = worldPos;
            inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.transform.localScale = scale;

            MeshRenderer[] renderers = inst.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Material[] shared = renderers[r].sharedMaterials;
                bool modified = false;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (shared[m] != null && mats.TryGetValue(shared[m].name, out Material mapped) && mapped != null && shared[m] != mapped)
                    {
                        shared[m] = mapped;
                        modified = true;
                    }
                }
                if (modified) renderers[r].sharedMaterials = shared;
            }

            if (markGiStatic)
            {
                MarkHierarchyGiStatic(inst);
            }

            return inst;
        }

        private static void MarkHierarchyGiStatic(GameObject root)
        {
            StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;
            Transform[] all = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                GameObjectUtility.SetStaticEditorFlags(all[i].gameObject, flags);
            }
        }

        private static void SetShadowCasting(GameObject root, ShadowCastingMode mode)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int i = 0; i < rends.Length; i++)
            {
                rends[i].shadowCastingMode = mode;
            }
        }

        private static void AddTightBoxColliderFromMesh(GameObject target, string colName, SeamSurfaceKind surface, float inset = 0.02f)
        {
            MeshFilter[] mfs = target.GetComponentsInChildren<MeshFilter>(includeInactive: false);
            if (mfs == null || mfs.Length == 0)
            {
                AddBoxColliderChild(target.transform, colName, new Vector3(0f, 0.5f, 0f), Vector3.one, surface);
                return;
            }

            bool hasBounds = false;
            Bounds localB = default;
            Matrix4x4 invRoot = target.transform.worldToLocalMatrix;

            for (int i = 0; i < mfs.Length; i++)
            {
                Mesh mesh = mfs[i].sharedMesh;
                if (mesh == null) continue;
                Bounds mb = mesh.bounds;
                Matrix4x4 toRoot = invRoot * mfs[i].transform.localToWorldMatrix;

                Vector3 min = mb.min;
                Vector3 max = mb.max;
                for (int cx = 0; cx < 2; cx++)
                for (int cy = 0; cy < 2; cy++)
                for (int cz = 0; cz < 2; cz++)
                {
                    Vector3 corner = new Vector3(cx == 0 ? min.x : max.x, cy == 0 ? min.y : max.y, cz == 0 ? min.z : max.z);
                    Vector3 lp = toRoot.MultiplyPoint3x4(corner);
                    if (!hasBounds) { localB = new Bounds(lp, Vector3.zero); hasBounds = true; }
                    else localB.Encapsulate(lp);
                }
            }

            if (!hasBounds) return;

            // Keep exact bottom min.y >= 0 flush with support while gently inset horizontally so neighbor props never false-overlap!
            Vector3 sz = localB.size;
            Vector3 c = localB.center;
            float sx = Mathf.Max(0.12f, sz.x - inset * 2f);
            float szD = Mathf.Max(0.12f, sz.z - inset * 2f);
            float minY = localB.min.y < 0f && localB.min.y > -0.20f ? 0f : localB.min.y;
            float sy = Mathf.Max(0.06f, localB.max.y - minY);

            AddBoxColliderChild(target.transform, colName, new Vector3(c.x, minY + sy * 0.5f, c.z), new Vector3(sx, sy, szD), surface);
        }

        private static void AddBoxColliderChild(Transform parent, string name, Vector3 localCenter, Vector3 size, SeamSurfaceKind surface)
        {
            GameObject colGo = new GameObject(name);
            colGo.transform.SetParent(parent, false);
            colGo.transform.localPosition = localCenter;
            colGo.transform.localRotation = Quaternion.identity;
            colGo.transform.localScale = Vector3.one;
            BoxCollider bc = colGo.AddComponent<BoxCollider>();
            bc.size = size;
            bc.center = Vector3.zero;
            SeamSurfaceTag st = colGo.AddComponent<SeamSurfaceTag>();
            st.SurfaceKind = surface;
        }

        private static void AddAngledBoxCollider(Transform parent, string name, Vector3 localCenter, Vector3 size, Vector3 localEuler, SeamSurfaceKind surface)
        {
            GameObject colGo = new GameObject(name);
            colGo.transform.SetParent(parent, false);
            colGo.transform.localPosition = localCenter;
            colGo.transform.localRotation = Quaternion.Euler(localEuler);
            colGo.transform.localScale = Vector3.one;
            BoxCollider bc = colGo.AddComponent<BoxCollider>();
            bc.size = size;
            bc.center = Vector3.zero;
            SeamSurfaceTag st = colGo.AddComponent<SeamSurfaceTag>();
            st.SurfaceKind = surface;
        }

        private static void CreateAnchorMarker(Transform parent, string name, Vector3 worldPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
        }

        // =====================================================================
        // 5. Authoritative Single Player_SeamDoll + Foley Audio + Cinemachine 3
        // =====================================================================
        private static GameObject BuildPlayerSeamDollWithFoley(
            GameObject dollModelAsset,
            Avatar dollAvatar,
            RuntimeAnimatorController animatorController,
            SeamMovementConfig movementConfig,
            InputActionAsset inputActions,
            Transform mainCamTransform,
            Vector3 spawnPos,
            Quaternion spawnRot,
            out Transform cameraTarget,
            out SeamInputReader inputReader,
            out SeamDollController controller)
        {
            GameObject playerRoot = new GameObject("Player_SeamDoll");
            playerRoot.tag = "Player";
            playerRoot.transform.SetPositionAndRotation(spawnPos, spawnRot);

            CharacterController cc = playerRoot.AddComponent<CharacterController>();
            cc.radius = movementConfig.ControllerRadius;
            cc.height = movementConfig.ControllerHeight;
            cc.center = new Vector3(0f, movementConfig.ControllerHeight * 0.5f, 0f);
            cc.slopeLimit = movementConfig.SlopeLimit;
            cc.stepOffset = movementConfig.StepOffset;
            cc.skinWidth = movementConfig.SkinWidth;
            cc.minMoveDistance = 0.001f;

            GameObject visualRoot = new GameObject("Visual");
            visualRoot.tag = "Player";
            visualRoot.transform.SetParent(playerRoot.transform, false);
            visualRoot.transform.localPosition = new Vector3(0f, -movementConfig.SkinWidth, 0f);

            GameObject dollInstance = PrefabUtility.InstantiatePrefab(dollModelAsset) as GameObject ?? UnityEngine.Object.Instantiate(dollModelAsset);
            dollInstance.name = "SK_SeamDoll";
            dollInstance.tag = "Player";
            dollInstance.transform.SetParent(visualRoot.transform, false);
            dollInstance.transform.localPosition = Vector3.zero;
            dollInstance.transform.localRotation = Quaternion.identity;
            dollInstance.transform.localScale = Vector3.one;

            Animator animator = dollInstance.GetComponent<Animator>();
            if (animator == null) animator = dollInstance.AddComponent<Animator>();
            animator.avatar = dollAvatar;
            animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            SkinnedMeshRenderer smr = dollInstance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) smr.updateWhenOffscreen = true;

            GameObject camTargetGo = new GameObject("CameraTarget");
            camTargetGo.transform.SetParent(playerRoot.transform, false);
            camTargetGo.transform.localPosition = new Vector3(0f, movementConfig.StandingCameraTargetHeight, 0f);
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
            ctrlSo.FindProperty("cameraTransform").objectReferenceValue = mainCamTransform;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            SeamDollAnimatorBridge bridge = playerRoot.AddComponent<SeamDollAnimatorBridge>();
            SerializedObject bridgeSo = new SerializedObject(bridge);
            bridgeSo.FindProperty("animator").objectReferenceValue = animator;
            bridgeSo.FindProperty("controller").objectReferenceValue = controller;
            bridgeSo.FindProperty("torsoBankBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Spine");
            bridgeSo.FindProperty("headLookBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Head");
            bridgeSo.ApplyModifiedPropertiesWithoutUndo();

            SeamDollAnimatorIKRelay ikRelay = dollInstance.GetComponent<SeamDollAnimatorIKRelay>() ?? dollInstance.AddComponent<SeamDollAnimatorIKRelay>();
            ikRelay.Bind(bridge);

            SeamStudioHud hud = playerRoot.AddComponent<SeamStudioHud>();
            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("inputReader").objectReferenceValue = inputReader;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            ParticleSystem dustPs = BuildFeetDustParticleSystem(playerRoot.transform);
            SeamDollSoulFX soulFx = playerRoot.AddComponent<SeamDollSoulFX>();
            SerializedObject soulSo = new SerializedObject(soulFx);
            soulSo.FindProperty("controller").objectReferenceValue = controller;
            soulSo.FindProperty("eyeLeftBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Eye_L");
            soulSo.FindProperty("eyeRightBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Eye_R");
            soulSo.FindProperty("scarfBone1").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Scarf_01");
            soulSo.FindProperty("scarfBone2").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Scarf_02");
            soulSo.FindProperty("pomPomBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "PomPom");
            soulSo.FindProperty("dustPuffs").objectReferenceValue = dustPs;
            soulSo.ApplyModifiedPropertiesWithoutUndo();

            AudioSource oneShotSrc = playerRoot.AddComponent<AudioSource>();
            oneShotSrc.playOnAwake = false;
            oneShotSrc.spatialBlend = 0.35f;

            GameObject pushAudioGo = new GameObject("Audio_PushScrape");
            pushAudioGo.transform.SetParent(playerRoot.transform, false);
            AudioSource pushSrc = pushAudioGo.AddComponent<AudioSource>();
            pushSrc.playOnAwake = false;
            pushSrc.loop = true;
            pushSrc.spatialBlend = 0.45f;
            pushSrc.volume = 0f;

            SeamDollFoleyAudio foley = playerRoot.AddComponent<SeamDollFoleyAudio>();
            SerializedObject foleySo = new SerializedObject(foley);
            foleySo.FindProperty("controller").objectReferenceValue = controller;
            foleySo.FindProperty("animator").objectReferenceValue = animator;
            foleySo.FindProperty("oneShotSource").objectReferenceValue = oneShotSrc;
            foleySo.FindProperty("pushScrapeSource").objectReferenceValue = pushSrc;
            AssignClipArray(foleySo.FindProperty("woodSteps"), "SFX_Step_Wood_01", "SFX_Step_Wood_02", "SFX_Step_Wood_03");
            AssignClipArray(foleySo.FindProperty("rugSteps"), "SFX_Step_Rug_01", "SFX_Step_Rug_02", "SFX_Step_Rug_03");
            AssignClipArray(foleySo.FindProperty("cardboardSteps"), "SFX_Step_Cardboard_01", "SFX_Step_Cardboard_02", "SFX_Step_Cardboard_03");
            AssignClipArray(foleySo.FindProperty("clothSteps"), "SFX_Step_Cloth_01", "SFX_Step_Cloth_02", "SFX_Step_Cloth_03");
            AssignClipArray(foleySo.FindProperty("paperSteps"), "SFX_Step_Paper_01", "SFX_Step_Paper_02", "SFX_Step_Paper_03");
            foleySo.FindProperty("jumpPuffClip").objectReferenceValue = LoadSfx("SFX_Doll_JumpPuff");
            foleySo.FindProperty("landThumpClip").objectReferenceValue = LoadSfx("SFX_Doll_LandThump");
            foleySo.FindProperty("ledgeRustleClip").objectReferenceValue = LoadSfx("SFX_Doll_LedgeRustle");
            foleySo.FindProperty("pushWoodScrapeLoop").objectReferenceValue = LoadSfx("SFX_Push_WoodScrape_Loop");
            foleySo.ApplyModifiedPropertiesWithoutUndo();

            return playerRoot;
        }

        private static AudioClip LoadSfx(string clipBaseName) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioSfxFolder}/{clipBaseName}.wav");

        private static void AssignClipArray(SerializedProperty prop, params string[] names)
        {
            prop.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = LoadSfx(names[i]);
            }
        }

        private static ParticleSystem BuildFeetDustParticleSystem(Transform playerParent)
        {
            GameObject psGo = new GameObject("FeetDustPuffs");
            psGo.transform.SetParent(playerParent, false);
            psGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);

            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.46f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new Color(0.92f, 0.87f, 0.78f, 0.65f);
            main.gravityModifier = -0.08f;
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.16f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.SizeOverLifetimeModule sizeMod = ps.sizeOverLifetime;
            sizeMod.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 0.0f));
            sizeMod.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Material dustMat = AssetDatabase.LoadAssetAtPath<Material>($"{SharedMaterialsFolder}/MAT_Plaster_Ceiling.mat");
                if (dustMat != null) psr.sharedMaterial = dustMat;
                GameObject tempSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Mesh sphereMesh = tempSphere.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.DestroyImmediate(tempSphere);
                psr.renderMode = ParticleSystemRenderMode.Mesh;
                psr.mesh = sphereMesh;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            return ps;
        }

        private static CinemachineInputAxisController BuildCinemachineRig(
            Transform cameraTarget,
            InputActionReference lookActionRef,
            SeamMovementConfig movementConfig,
            SeamInputReader inputReader,
            SeamDollController dollController,
            Vector3 spawnPos,
            float initialYawDeg,
            out SeamCameraRigController rigController)
        {
            GameObject rigGo = new GameObject("CM_SeamkeepCamera");
            rigGo.transform.position = spawnPos + new Vector3(-0.9f, 1.9f, -3.7f);

            CinemachineCamera vcam = rigGo.AddComponent<CinemachineCamera>();
            vcam.Target = new CameraTarget
            {
                TrackingTarget = cameraTarget,
                LookAtTarget = cameraTarget,
                CustomLookAtTarget = false
            };
            vcam.Lens = LensSettings.Default;
            vcam.Lens.FieldOfView = movementConfig.CameraBaseFov;
            vcam.Lens.NearClipPlane = 0.08f;
            vcam.Lens.FarClipPlane = 240f;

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
                Value = initialYawDeg,
                Center = initialYawDeg,
                Range = new Vector2(-180f, 180f),
                Wrap = true,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };
            orbital.VerticalAxis = new InputAxis
            {
                Value = 11f,
                Center = 11f,
                Range = new Vector2(-10f, 58f),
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
            composer.Damping = new Vector2(0.02f, 0.02f);
            ScreenComposerSettings cozyComp = ScreenComposerSettings.Default;
            cozyComp.ScreenPosition = new Vector2(0.0f, 0.04f);
            composer.Composition = cozyComp;

            CinemachineDeoccluder deoccluder = rigGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = ~0;
            deoccluder.IgnoreTag = "Player";
            deoccluder.TransparentLayers = 0;
            deoccluder.MinimumDistanceFromTarget = 0.45f;
            deoccluder.AvoidObstacles = new CinemachineDeoccluder.ObstacleAvoidance
            {
                Enabled = true,
                DistanceLimit = 0f,
                MinimumOcclusionTime = 0f,
                CameraRadius = 0.22f,
                UseFollowTarget = new CinemachineDeoccluder.ObstacleAvoidance.FollowTargetSettings { Enabled = false, YOffset = 0f },
                Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward,
                MaximumEffort = 6,
                SmoothingTime = 0f,
                Damping = 0.16f,
                DampingWhenOccluded = 0.06f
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
                    ctrl.Input.Gain = 1.0f;
                    ctrl.Input.CancelDeltaTime = false;
                    ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0.0f, DecelTime = 0.0f };
                }
                else if (ctrl.Name == "Look Orbit Y")
                {
                    ctrl.Enabled = true;
                    ctrl.Input.InputAction = lookActionRef;
                    ctrl.Input.Gain = -1.0f;
                    ctrl.Input.CancelDeltaTime = false;
                    ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0.0f, DecelTime = 0.0f };
                }
                else
                {
                    ctrl.Enabled = false;
                    ctrl.Input.InputAction = null;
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

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, targetName, StringComparison.Ordinal)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static InputActionReference FindInputActionReference(string assetPath, string mapName, string actionName)
        {
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is InputActionReference ar && ar.action != null
                    && string.Equals(ar.action.name, actionName, StringComparison.Ordinal)
                    && (ar.action.actionMap == null || string.Equals(ar.action.actionMap.name, mapName, StringComparison.Ordinal)))
                {
                    return ar;
                }
            }
            return null;
        }
    }
}
