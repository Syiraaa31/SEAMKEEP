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
            "PROP_ToyXylophone_v4",
            "PROP_Sneakers_v4",
            "PROP_Hoodie_Slumped_v4",
            "PROP_WindowCushion_v4",
            "PROP_ToyBinoculars_v4",
            "PROP_PushBlock_v4",
            "ENV_Wardrobe_v4",
            "ENV_Bookshelf_v4",
            "ENV_ToyChest_v4",
        };

        private static MatSpec[] BuildCustomV4MaterialSpecs()
        {
            return new[]
            {
                // --- Bright Readable Toy-Story / Pikmin-4 Interior Shell Materials (Zero Dark Brown Soup!) ---
                new MatSpec("MAT_V4_Plaster_Wall", V4Gfx("tex_wall_plaster_cream_v4.png"), Cc0Norm("Wall_Plaster"), Cc0Mask("Wall_Plaster"),
                    Color.white, 0.12f, 0.00f, 0.45f, 1.0f, 1.0f),
                new MatSpec("MAT_V4_Plaster_Wainscot", V4Gfx("tex_wall_plaster_cream_v4.png"), Cc0Norm("Wall_Plaster"), Cc0Mask("Wall_Plaster"),
                    new Color(0.96f, 0.94f, 0.90f), 0.16f, 0.00f, 0.40f, 1.0f, 1.0f),
                new MatSpec("MAT_V4_Plaster_Ceiling", V4Gfx("tex_ceiling_plaster_v4.png"), Cc0Norm("Wall_Plaster"), Cc0Mask("Wall_Plaster"),
                    Color.white, 0.09f, 0.00f, 0.32f, 1.0f, 1.0f),
                new MatSpec("MAT_V4_Floor_HoneyOak", V4Gfx("tex_floor_honeyoak_v4.png"), Cc0Norm("Floor_WarmOak"), Cc0Mask("Floor_WarmOak"),
                    Color.white, 0.28f, 0.00f, 0.72f, 1.0f, 1.0f),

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

                // Spawn single authoritative Player_SeamDoll on the bright City Road-Map Rug facing Desk & Window!
                SeamkeepMCPDiagnostics.PurgeExistingDollsAndLeakedClones();
                Vector3 spawnPos = new Vector3(1.2f, movementConfig.SkinWidth, -6.2f);
                Quaternion spawnRot = Quaternion.Euler(0f, 8f, 0f);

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
                    initialYawDeg: 8f,
                    out SeamCameraRigController camRig);
                WireCameraController(inputReader, axisCtrl, dollController, camRig);

                // Snap Edit-Mode lighting & micro-motion visuals cleanly to Default Bright Sunny Morning (F5) mood!
                atmo.SetMood(SeamkeepMoodKind.Morning, immediate: true);
                roomLife.ApplyMoodVisualsImmediate(SeamkeepMoodKind.Morning);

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

            // Bake Mixed GI + Baked Window Portal Area Light in Bright Sunny Morning!
            SeamkeepAtmosphereController atmo = UnityEngine.Object.FindFirstObjectByType<SeamkeepAtmosphereController>();
            SeamkeepRoomLife life = UnityEngine.Object.FindFirstObjectByType<SeamkeepRoomLife>();
            if (atmo != null) atmo.SetMood(SeamkeepMoodKind.Morning, immediate: true);
            if (life != null) life.ApplyMoodVisualsImmediate(SeamkeepMoodKind.Morning);

            Debug.Log("[BedroomV4 Bake] Starting synchronous Mixed GI + Window Portal Area Light + LightProbes + ReflectionProbe bake...");
            bool ok = Lightmapping.Bake();

            // Leave scene in Default Bright Sunny Morning (F5) mood!
            if (atmo != null) atmo.SetMood(SeamkeepMoodKind.Morning, immediate: true);
            if (life != null) life.ApplyMoodVisualsImmediate(SeamkeepMoodKind.Morning);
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
                        SetPropFloat(settings, "Intensity", 0.42f); // Crisp contact grounding without darkening corners into mud!
                        SetPropFloat(settings, "DirectLightingStrength", 0.12f);
                        SetPropFloat(settings, "Radius", 0.68f);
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
            bloom.intensity.value = 0.20f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.60f;

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(overrides: true);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.20f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 5f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 5f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = Color.white;

            if (!profile.TryGet(out Vignette vignette)) vignette = profile.Add<Vignette>(overrides: true);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.08f;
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

            // Bright, Toy-Story / Pikmin-4 readable interior lighting across all 4 moods (zero dark brown soup!)
            if (morning != null)
            {
                morning.sunEulerAngles = new Vector3(32f, 152f, 0f);
                morning.sunColor = new Color(1.00f, 0.949f, 0.863f); // #FFF2DC crisp warm daylight
                morning.sunIntensity = 2.20f;
                morning.sunShadowStrength = 0.45f;
                morning.ambientSkyColor = new Color(0.839f, 0.894f, 0.941f);     // #D6E4F0
                morning.ambientEquatorColor = new Color(0.937f, 0.890f, 0.824f); // #EFE3D2
                morning.ambientGroundColor = new Color(0.749f, 0.663f, 0.573f);  // #BFA992
                morning.windowBounceColor = new Color(0.922f, 0.957f, 1.00f);    // #EBF4FF
                morning.windowBounceIntensity = 62f;
                morning.ceilingFillColor = new Color(1.00f, 0.98f, 0.93f);
                morning.ceilingFillIntensity = 58f;
                morning.deskSpotIntensity = 12f;
                morning.deskBounceIntensity = 12f;
                morning.nightstandSpotIntensity = 10f;
                morning.nightstandBounceIntensity = 10f;
                morning.underBedBaseFillIntensity = 26f;
                morning.underBedBaseFillColor = new Color(1.00f, 0.90f, 0.72f);
                morning.postExposure = 0.22f;
                morning.contrast = 5f;
                morning.saturation = 5f;
                morning.bloomThreshold = 1.15f;
                morning.bloomIntensity = 0.20f;
                morning.vignetteIntensity = 0.08f;
                EditorUtility.SetDirty(morning);
            }
            if (evening != null)
            {
                evening.sunEulerAngles = new Vector3(22f, 156f, 0f);
                evening.sunColor = new Color(1.00f, 0.84f, 0.62f);
                evening.sunIntensity = 2.30f;
                evening.sunShadowStrength = 0.50f;
                evening.ambientSkyColor = new Color(0.66f, 0.70f, 0.82f);
                evening.ambientEquatorColor = new Color(0.84f, 0.74f, 0.62f);
                evening.ambientGroundColor = new Color(0.62f, 0.53f, 0.44f);
                evening.windowBounceColor = new Color(1.00f, 0.88f, 0.70f);
                evening.windowBounceIntensity = 58f;
                evening.ceilingFillColor = new Color(1.00f, 0.92f, 0.78f);
                evening.ceilingFillIntensity = 52f;
                evening.deskSpotIntensity = 38f;
                evening.deskBounceIntensity = 22f;
                evening.nightstandSpotIntensity = 32f;
                evening.nightstandBounceIntensity = 20f;
                evening.underBedBaseFillIntensity = 24f;
                evening.underBedBaseFillColor = new Color(1.00f, 0.84f, 0.58f);
                evening.postExposure = 0.20f;
                evening.contrast = 5f;
                evening.saturation = 5f;
                evening.bloomThreshold = 1.15f;
                evening.bloomIntensity = 0.20f;
                evening.vignetteIntensity = 0.08f;
                EditorUtility.SetDirty(evening);
            }
            if (night != null)
            {
                night.sunEulerAngles = new Vector3(26f, 160f, 0f);
                night.sunColor = new Color(0.56f, 0.72f, 1.00f);
                night.sunIntensity = 0.85f;
                night.sunShadowStrength = 0.52f;
                night.ambientSkyColor = new Color(0.28f, 0.38f, 0.60f);
                night.ambientEquatorColor = new Color(0.38f, 0.34f, 0.34f);
                night.ambientGroundColor = new Color(0.26f, 0.23f, 0.22f);
                night.windowBounceColor = new Color(0.48f, 0.68f, 1.00f);
                night.windowBounceIntensity = 30f;
                night.ceilingFillColor = new Color(1.00f, 0.80f, 0.52f);
                night.ceilingFillIntensity = 24f;
                night.deskSpotIntensity = 72f;
                night.deskBounceIntensity = 38f;
                night.nightstandSpotIntensity = 60f;
                night.nightstandBounceIntensity = 34f;
                night.underBedBaseFillIntensity = 34f;
                night.underBedBaseFillColor = new Color(1.00f, 0.76f, 0.42f);
                night.postExposure = 0.08f;
                night.contrast = 6f;
                night.saturation = 6f;
                night.bloomThreshold = 1.12f;
                night.bloomIntensity = 0.24f;
                night.vignetteIntensity = 0.12f;
                EditorUtility.SetDirty(night);
            }
            if (rain != null)
            {
                rain.sunEulerAngles = new Vector3(32f, 158f, 0f);
                rain.sunColor = new Color(0.82f, 0.90f, 0.96f);
                rain.sunIntensity = 1.45f;
                rain.sunShadowStrength = 0.46f;
                rain.ambientSkyColor = new Color(0.62f, 0.70f, 0.78f);
                rain.ambientEquatorColor = new Color(0.72f, 0.69f, 0.64f);
                rain.ambientGroundColor = new Color(0.52f, 0.49f, 0.45f);
                rain.windowBounceColor = new Color(0.80f, 0.89f, 0.96f);
                rain.windowBounceIntensity = 48f;
                rain.ceilingFillColor = new Color(1.00f, 0.90f, 0.74f);
                rain.ceilingFillIntensity = 46f;
                rain.deskSpotIntensity = 48f;
                rain.deskBounceIntensity = 26f;
                rain.nightstandSpotIntensity = 40f;
                rain.nightstandBounceIntensity = 22f;
                rain.underBedBaseFillIntensity = 26f;
                rain.underBedBaseFillColor = new Color(1.00f, 0.82f, 0.54f);
                rain.postExposure = 0.20f;
                rain.contrast = 5f;
                rain.saturation = 4f;
                rain.bloomThreshold = 1.15f;
                rain.bloomIntensity = 0.20f;
                rain.vignetteIntensity = 0.09f;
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

            // --- 1. Authentic Cozy Boy's Bedroom Shell (38 x 42 x 26 UU, X:-19..+19, Z:-21..+21, Y:0..26) ---
            GameObject shell = InstantiateCustom("ENV_RoomShell_v4", envRoot.transform, Vector3.zero, 0f, mats, markGiStatic: true);
            AddBoxColliderChild(shell.transform, "Col_Floor", new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1.0f, 44f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Ceiling", new Vector3(0f, 26.5f, 0f), new Vector3(40f, 1.0f, 44f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_West", new Vector3(-19.6f, 13f, 0f), new Vector3(1.2f, 26f, 44f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_East", new Vector3(+19.6f, 13f, 0f), new Vector3(1.2f, 26f, 44f), SeamSurfaceKind.Wood);
            // South wall split around ajar paneled door (Unity X in [+6.0, +14.0]) + hallway backstop
            AddBoxColliderChild(shell.transform, "Col_Wall_South_West", new Vector3(-6.5f, 13f, -21.6f), new Vector3(25.0f, 26f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_South_East", new Vector3(+16.5f, 13f, -21.6f), new Vector3(5.0f, 26f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_South_DoorStop", new Vector3(+10.0f, 13f, -22.2f), new Vector3(8.5f, 26f, 1.0f), SeamSurfaceKind.Wood);
            // North wall split around twin-bay window (Unity X in [-12.0, +6.0], Y in [5.8, 19.2])
            AddBoxColliderChild(shell.transform, "Col_Wall_North_BelowWin", new Vector3(-3.0f, 2.9f, 21.6f), new Vector3(18.0f, 5.8f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_North_AboveWin", new Vector3(-3.0f, 22.6f, 21.6f), new Vector3(18.0f, 6.8f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_North_West", new Vector3(-15.5f, 13f, 21.6f), new Vector3(7.0f, 26f, 1.2f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Wall_North_East", new Vector3(+12.5f, 13f, 21.6f), new Vector3(13.0f, 26f, 1.2f), SeamSurfaceKind.Wood);
            // Deep Playable Window Sill (Unity Z: +19.45..+22.45, top exact Y = 5.80 UU!) + Glass blocker
            AddBoxColliderChild(shell.transform, "Col_Window_Sill", new Vector3(-3.0f, 5.58f, 20.95f), new Vector3(19.4f, 0.44f, 3.00f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(shell.transform, "Col_Window_Glass", new Vector3(-3.0f, 12.5f, 22.45f), new Vector3(18.5f, 13.6f, 0.40f), SeamSurfaceKind.Wood);

            // Subtle transparent window glass pane (non-solid visual)
            GameObject winGlass = InstantiateCustom("ENV_WindowGlass_v4", envRoot.transform, new Vector3(-3.0f, 12.5f, 22.15f), 0f, mats, markGiStatic: false);
            winGlass.name = "WindowGlass_Pane";
            SetShadowCasting(winGlass, ShadowCastingMode.Off);

            // Ceiling Pendant Fixture (CC0 #7: 1.81 x 1.81 x 4.00 UU, bottom Y=22.0 -> top touches ceiling Y=26.00!)
            GameObject ceilLamp = InstantiateCc0("CC0_Lamp_CeilingPendant", envRoot.transform, new Vector3(0.0f, 22.0f, 0.0f), 0f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(ceilLamp, "Col_CeilingPendant", SeamSurfaceKind.Wood, inset: 0.08f);

            // Wind-Swaying Draped Linen Curtains (non-solid cloth, pivoted cleanly at curtain rod Y = 20.40, Z = +19.55!)
            GameObject curtL = InstantiateCustom("ENV_Curtain_L_v4", envRoot.transform, new Vector3(-12.0f, 20.40f, 19.55f), 0f, mats, markGiStatic: false);
            curtL.name = "CurtainCloth_Left";
            h.CurtainLeft = curtL.transform;

            GameObject curtR = InstantiateCustom("ENV_Curtain_R_v4", envRoot.transform, new Vector3(+6.0f, 20.40f, 19.55f), 0f, mats, markGiStatic: false);
            curtR.name = "CurtainCloth_Right";
            h.CurtainRight = curtR.transform;

            // Overhead Pennant Bunting strung gracefully at Y = 11.5..12.8 toward Bookshelf/Wardrobe top!
            GameObject bunting = InstantiateCustom("ENV_PennantBunting_v4", envRoot.transform, new Vector3(0.0f, 14.2f, 10.0f), 0f, mats, markGiStatic: false);
            bunting.name = "NonSolid_PennantBunting";
            h.PennantBunting = bunting.transform;

            // --- 2. Ghibli Outside-Window Vista + Swaying Tree Branch Casting Sunlit Dappled Shadows! ---
            GameObject vista = InstantiateCustom("ENV_WindowVista_v4", envRoot.transform, Vector3.zero, 0f, mats, markGiStatic: false);
            vista.name = "Vista_OutsideWindow_v4";
            SetShadowCasting(vista, ShadowCastingMode.Off);
            h.WindowVistaRenderer = vista.GetComponentInChildren<Renderer>();

            GameObject treeBranch = InstantiateCustom("ENV_WindowTreeBranch_v4", envRoot.transform, new Vector3(-12.5f, 15.2f, 25.0f), 0f, mats, markGiStatic: false);
            treeBranch.name = "Vista_TreeBranch_v4";
            SetShadowCasting(treeBranch, ShadowCastingMode.On);
            h.OutsideTreeBranch = treeBranch.transform;

            // --- 3. Wall Graphics (Crooked Posters on West Wall, Crayon Family Drawing above Desk, Height Chart, Glow Stickers) ---
            // West Wall (X = -18.92, front face local -Z faces East +X -> yaw = -90 deg!)
            GameObject pRocket = InstantiateCustom("Poster_Rocket_v4", envRoot.transform, new Vector3(-18.92f, 14.2f, -6.5f), -90f, mats, markGiStatic: false);
            pRocket.transform.Rotate(0f, 0f, +2.6f, Space.Self);

            GameObject pDino = InstantiateCustom("Poster_Dino_v4", envRoot.transform, new Vector3(-18.92f, 13.8f, +1.2f), -90f, mats, markGiStatic: false);
            pDino.transform.Rotate(0f, 0f, -3.2f, Space.Self);

            GameObject pMecha = InstantiateCustom("Poster_Mecha_v4", envRoot.transform, new Vector3(-18.92f, 14.0f, +9.4f), -90f, mats, markGiStatic: false);
            pMecha.transform.Rotate(0f, 0f, +2.0f, Space.Self);

            // Glow-in-the-dark star/moon/planet stickers near upper West wall/ceiling above bed!
            GameObject glowStickers = InstantiateCustom("GlowSticker_Cluster_v4", envRoot.transform, new Vector3(-18.90f, 19.6f, -1.5f), 90f, mats, markGiStatic: false);
            SetShadowCasting(glowStickers, ShadowCastingMode.Off);
            h.GlowStickersRenderer = glowStickers.GetComponentInChildren<Renderer>();

            // Kid's Crayon Family Drawing taped on North wall directly above Study Desk (X=+10.2, Z=+20.92, facing South -Z -> yaw=0!)
            GameObject dFamily = InstantiateCustom("Drawing_FamilyCrayon_v4", envRoot.transform, new Vector3(+10.2f, 10.6f, +20.92f), 0f, mats, markGiStatic: false);
            dFamily.transform.Rotate(0f, 0f, -3.5f, Space.Self);

            // Crayon Height Chart on left (West) doorframe of South Door (X = +5.35, Z = -20.84, facing North +Z -> yaw=180!)
            GameObject hChart = InstantiateCustom("HeightChart_Doorframe_v4", envRoot.transform, new Vector3(+5.35f, 1.00f, -20.84f), 180f, mats, markGiStatic: false);
            hChart.transform.Rotate(0f, 0f, 0.6f, Space.Self);

            // --- 4. South Wall SW Corner (X:-18.5..-12.0, Z:-20.5..-16.5; Door lane X:+5..+15, Z:-21..-12 100% CLEAR!) ---
            GameObject hamper = InstantiateCc0("CC0_Basket_Wicker", envRoot.transform, new Vector3(-16.9f, 0.0f, -18.8f), 14f, new Vector3(0.74f, 0.84f, 0.74f), mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(hamper, "Col_WickerHamper", SeamSurfaceKind.Cardboard, inset: 0.14f);

            GameObject sneakers = InstantiateCustom("PROP_Sneakers_v4", envRoot.transform, new Vector3(-12.2f, 0.0f, -18.8f), 14f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(sneakers, "Col_Sneakers", SeamSurfaceKind.Cloth, inset: 0.06f);

            GameObject football = InstantiateCc0("CC0_Toy_Football", envRoot.transform, new Vector3(-9.2f, 0.0f, -19.2f), 18f, new Vector3(0.92f, 0.92f, 0.92f), mats, markGiStatic: false);
            SphereCollider ballCol = football.AddComponent<SphereCollider>();
            ballCol.center = new Vector3(0f, 1.075f, 0f);
            ballCol.radius = 1.075f;
            football.AddComponent<SeamSurfaceTag>().SurfaceKind = SeamSurfaceKind.Cloth;

            // --- 5. West Wall (X = -19.0) — Sleep, Under-Bed Living Base & Organic Climb (ZERO fake ramps/stairs!) ---
            // Boy's Bed lengthwise along West wall (X:-18.8..-8.2, Z:-12.0..+7.5), mattress top Y=4.30, open 2.10 UU underside!
            GameObject bed = InstantiateCustom("ENV_Bed_v4", envRoot.transform, new Vector3(-13.5f, 0.0f, -2.25f), 0f, mats, markGiStatic: true);
            float bLegX = 4.78f;
            float bLegZ = 9.23f;
            AddBoxColliderChild(bed.transform, "Col_Bed_Leg_FW", new Vector3(-bLegX, 2.05f, +bLegZ), new Vector3(0.80f, 4.10f, 0.80f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bed.transform, "Col_Bed_Leg_FE", new Vector3(+bLegX, 2.05f, +bLegZ), new Vector3(0.80f, 4.10f, 0.80f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bed.transform, "Col_Bed_Leg_HW", new Vector3(-bLegX, 2.15f, -bLegZ), new Vector3(0.80f, 4.30f, 0.80f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bed.transform, "Col_Bed_Leg_HE", new Vector3(+bLegX, 2.15f, -bLegZ), new Vector3(0.80f, 4.30f, 0.80f), SeamSurfaceKind.Wood);
            // Mattress slab strictly Y in [2.10, 4.30] -> exact 2.10 UU clear Under-Bed cavern!
            AddBoxColliderChild(bed.transform, "Col_Bed_MattressSlab", new Vector3(0f, 3.20f, 0f), new Vector3(10.45f, 2.20f, 19.35f), SeamSurfaceKind.Cloth);

            // CC0 #16: Throw Pillows resting cleanly at South headboard end of mattress (Y = 4.30 UU!)
            GameObject bedPillows = InstantiateCc0("CC0_Pillow_Throw", envRoot.transform, new Vector3(-16.0f, 4.30f, -9.2f), 14f, new Vector3(0.82f, 0.82f, 0.82f), mats, markGiStatic: false);
            bedPillows.name = "CC0_Pillow_Throw_Cluster";
            AddTightBoxColliderFromMesh(bedPillows, "Col_ThrowPillows", SeamSurfaceKind.Cloth, inset: 0.12f);

            // Under-Bed Cardboard Fort ("MARKAS RAHASIA") — wide-open 2.10 UU East entrance facing center rug!
            GameObject fort = InstantiateCustom("ENV_UnderBedFort_v4", envRoot.transform, new Vector3(-13.5f, 0.0f, -2.25f), 0f, mats, markGiStatic: false);
            fort.name = "LivingBase_UnderBedBase_Fort";
            AddBoxColliderChild(fort.transform, "Col_Fort_Mat1", new Vector3(-0.6f, 0.015f, +0.4f), new Vector3(6.2f, 0.030f, 7.4f), SeamSurfaceKind.Cardboard);
            AddBoxColliderChild(fort.transform, "Col_Fort_EastFlapN", new Vector3(+4.92f, 1.01f, +6.40f), new Vector3(0.16f, 2.02f, 3.7f), SeamSurfaceKind.Cardboard);
            AddBoxColliderChild(fort.transform, "Col_Fort_EastFlapS", new Vector3(+4.92f, 1.01f, -6.40f), new Vector3(0.16f, 2.02f, 3.7f), SeamSurfaceKind.Cardboard);
            AddBoxColliderChild(fort.transform, "Col_Fort_FoamCushion", new Vector3(-3.0f, 0.21f, +3.6f), new Vector3(2.7f, 0.42f, 3.4f), SeamSurfaceKind.Cloth);
            AddBoxColliderChild(fort.transform, "Col_Fort_MiniCrate", new Vector3(-3.4f, 0.76f, -4.4f), new Vector3(1.80f, 1.52f, 2.48f), SeamSurfaceKind.Wood);

            // Nightstand (CC0 #3, top exact Y = 2.85) tucked tightly beside South headboard at X = -17.0, Z = -13.75!
            GameObject nightstand = InstantiateCc0("CC0_Nightstand_Painted", envRoot.transform, new Vector3(-17.0f, 0.0f, -13.75f), 0f, new Vector3(1.38f, 1.00f, 1.38f), mats, markGiStatic: true);
            AddBoxColliderChild(nightstand.transform, "Col_Nightstand", new Vector3(0f, 1.425f, 0f), new Vector3(2.30f, 2.85f, 2.32f), SeamSurfaceKind.Wood);

            // CC0 #14 & #15: Alarm Clock & Standing Photo Frame on West half of Nightstand (facing East/SE into room!)
            GameObject alarmClock = InstantiateCc0("CC0_Clock_Alarm", envRoot.transform, new Vector3(-17.85f, 2.85f, -14.30f), -145f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(alarmClock, "Col_AlarmClock", SeamSurfaceKind.Wood, inset: 0.04f);

            GameObject standingFrame = InstantiateCc0("CC0_Frame_Standing", envRoot.transform, new Vector3(-17.85f, 2.85f, -13.00f), -130f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(standingFrame, "Col_StandingFrame", SeamSurfaceKind.Wood, inset: 0.05f);

            // Organic Bed Climb Step: CC0_Stool_Wooden scaled cleanly to EXACT H = 1.90 UU at X = -11.5, Z = -14.0!
            // Natural human route: Floor (0) -> Stool (1.90) -> Nightstand (2.85) -> Bed (4.30)!
            float stoolScaleY = 1.90f / 2.20f;
            GameObject stool = InstantiateCc0("CC0_Stool_Wooden", envRoot.transform, new Vector3(-11.5f, 0.0f, -14.0f), 0f, new Vector3(1.0f, stoolScaleY, 1.0f), mats, markGiStatic: false);
            AddBoxColliderChild(stool.transform, "Col_WoodenStool", new Vector3(0f, 1.10f, 0f), new Vector3(3.12f, 2.20f, 2.14f), SeamSurfaceKind.Wood);

            // Toy Xylophone tucked neatly along bed's SE corner near X = -6.8, Z = -10.8 (Phase 8 music corner, zero walkway block!)
            GameObject xylophone = InstantiateCustom("PROP_ToyXylophone_v4", envRoot.transform, new Vector3(-6.8f, 0.0f, -10.8f), 88f, mats, markGiStatic: false);
            xylophone.transform.localScale = new Vector3(0.76f, 0.76f, 0.76f);
            AddTightBoxColliderFromMesh(xylophone, "Col_ToyXylophone", SeamSurfaceKind.Wood, inset: 0.06f);

            // --- 6. North Wall (Z = +21.0) — Daylight Window, Desk Workshop & High-Road Start ---
            // QuietMoment_WindowSill Cushion + Toy Binoculars on deep sill (Y = 5.80 exact, Z = +20.2)!
            GameObject winCushion = InstantiateCustom("PROP_WindowCushion_v4", envRoot.transform, new Vector3(-7.0f, 5.80f, +20.2f), 2f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(winCushion, "Col_WindowCushion", SeamSurfaceKind.Cloth, inset: 0.06f);

            GameObject bino = InstantiateCustom("PROP_ToyBinoculars_v4", envRoot.transform, new Vector3(-3.0f, 5.80f, +20.1f), -22f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(bino, "Col_ToyBinoculars", SeamSurfaceKind.Wood, inset: 0.05f);

            // NW Sunny Corner: CC0_Plant_Terracotta at X = -16.5, Z = +17.5 soaking up real window light!
            GameObject plantBig = InstantiateCc0("CC0_Plant_Terracotta", envRoot.transform, new Vector3(-16.5f, 0.0f, +17.5f), 24f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(plantBig, "Col_PlantTerracotta", SeamSurfaceKind.Wood, inset: 0.14f);

            // Study & Tinker Desk (13.5 x 6.5 x 4.65 UU) along NE window/wall (X:+1.0..+14.5, Z:+14.0..+20.5)!
            GameObject desk = InstantiateCustom("ENV_StudyDesk_v4", envRoot.transform, new Vector3(+7.75f, 0.0f, +17.25f), 0f, mats, markGiStatic: true);
            desk.name = "ENV_Desk_v4";
            AddBoxColliderChild(desk.transform, "Col_Desk_Top", new Vector3(0f, 4.47f, 0f), new Vector3(13.45f, 0.36f, 6.45f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(desk.transform, "Col_Desk_Pedestal", new Vector3(+4.80f, 2.15f, +0.10f), new Vector3(3.30f, 4.30f, 5.70f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(desk.transform, "Col_Desk_LegNW", new Vector3(-6.23f, 2.15f, +2.73f), new Vector3(0.52f, 4.30f, 0.52f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(desk.transform, "Col_Desk_LegSW", new Vector3(-6.23f, 2.15f, -2.73f), new Vector3(0.52f, 4.30f, 0.52f), SeamSurfaceKind.Wood);

            // Desk Surface Story Props (All grounded strictly at Y = 4.650 UU, natural lived-in spacing!)
            GameObject cutMat = InstantiateCustom("PROP_CuttingMat_v4", envRoot.transform, new Vector3(+7.2f, 4.65f, +16.7f), 90f, mats, markGiStatic: false);
            AddBoxColliderChild(cutMat.transform, "Col_CuttingMat", new Vector3(0f, 0.018f, 0f), new Vector3(4.18f, 0.036f, 5.78f), SeamSurfaceKind.Cardboard);

            // Open doodle sketchbook resting on cutting mat facing South (-Z) toward Study Chair!
            GameObject sketchbook = InstantiateCustom("PROP_SketchbookOpen_v4", envRoot.transform, new Vector3(+7.1f, 4.686f, +16.4f), 4f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(sketchbook, "Col_SketchbookOpen", SeamSurfaceKind.Paper, inset: 0.04f);

            // "BARANG KEREN" scrap tray (Phase 5/6 Workshop hook) on East-Front desk wing (clear of Lamp & Stationery!)
            GameObject scrapTray = InstantiateCustom("PROP_ScrapTray_BarangKeren_v4", envRoot.transform, new Vector3(+12.3f, 4.65f, +15.8f), -84f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(scrapTray, "Col_ScrapTray", SeamSurfaceKind.Wood, inset: 0.04f);

            // Dimmed grey-blue resting tablet (subtle story hook) on West desk wing!
            GameObject tablet = InstantiateCustom("PROP_DimmedTablet_v4", envRoot.transform, new Vector3(+3.0f, 4.65f, +16.2f), 14f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(tablet, "Col_DimmedTablet", SeamSurfaceKind.Wood, inset: 0.04f);

            // Kid ceramic mug (cozy NW-center desk spot clear of Sketchbook, Tablet & Succulent!)
            GameObject kidMug = InstantiateCustom("PROP_KidCeramicMug_v4", envRoot.transform, new Vector3(+4.6f, 4.65f, +19.0f), 26f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(kidMug, "Col_KidMug", SeamSurfaceKind.Wood, inset: 0.04f);

            // CC0 #6: Articulated Swing-Arm Desk Lamp at NE corner of desk
            GameObject deskLamp = InstantiateCc0("CC0_Lamp_DeskArm", envRoot.transform, new Vector3(+13.2f, 4.65f, +19.3f), -132f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(deskLamp, "Col_DeskLampArm", SeamSurfaceKind.Wood, inset: 0.08f);

            // CC0 #10: Stationery Supplies Cluster beside sketchbook (clean gap from Lamp & ScrapTray!)
            GameObject stationery = InstantiateCc0("CC0_Desk_Stationery", envRoot.transform, new Vector3(+9.2f, 4.65f, +19.2f), 12f, Vector3.one, mats, markGiStatic: false);
            stationery.name = "CC0_Desk_Stationery_Cluster";
            AddTightBoxColliderFromMesh(stationery, "Col_DeskStationery", SeamSurfaceKind.Wood, inset: 0.06f);

            // CC0 #5: Small Potted Succulent at NW desk corner soaking up window light
            GameObject succulent = InstantiateCc0("CC0_Plant_Succulent", envRoot.transform, new Vector3(+2.2f, 4.65f, +19.2f), 18f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(succulent, "Col_Succulent", SeamSurfaceKind.Wood, inset: 0.08f);

            // CC0 #1: Study Chair (seat Y = 3.15) pulled out naturally at X = +7.5, Z = +11.5 facing desk (+Z, lived-in yaw -15 deg) + Hoodie!
            GameObject chairAsm = new GameObject("StudyChair_Assembly");
            chairAsm.transform.SetParent(envRoot.transform, false);
            chairAsm.transform.position = new Vector3(+7.5f, 0.0f, +11.5f);
            chairAsm.transform.rotation = Quaternion.Euler(0f, -15f, 0f);

            GameObject chair = InstantiateCc0("CC0_Chair_Study", chairAsm.transform, Vector3.zero, 0f, Vector3.one, mats, markGiStatic: false);
            chair.transform.localPosition = Vector3.zero;
            chair.transform.localRotation = Quaternion.identity;
            AddBoxColliderChild(chair.transform, "Col_Chair_Seat", new Vector3(0f, 2.98f, 0f), new Vector3(2.85f, 0.34f, 2.95f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(chair.transform, "Col_Chair_Back", new Vector3(0f, 4.82f, -1.55f), new Vector3(2.85f, 3.30f, 0.42f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(chair.transform, "Col_Chair_Base", new Vector3(0f, 1.45f, 0f), new Vector3(2.60f, 2.90f, 2.80f), SeamSurfaceKind.Wood);

            GameObject hoodie = InstantiateCustom("PROP_Hoodie_Slumped_v4", chairAsm.transform, Vector3.zero, 0f, mats, markGiStatic: false);
            hoodie.transform.localPosition = new Vector3(0.0f, 6.25f, -1.55f);
            hoodie.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            AddTightBoxColliderFromMesh(hoodie, "Col_HoodieSlumped", SeamSurfaceKind.Cloth, inset: 0.10f);

            // Organic Desk Climb Step: CC0_Box_Cardboard scaled cleanly to EXACT H = 1.85 UU at X = -0.8, Z = +16.5!
            // Natural route: Floor (0) -> Storage Box (1.85) -> Chair Seat (3.15) -> Desk (4.65) -> Window Sill (5.80)!
            float boxScaleY = 1.85f / 2.60f;
            GameObject cardBox = InstantiateCc0("CC0_Box_Cardboard", envRoot.transform, new Vector3(-0.8f, 0.0f, +16.5f), 0f, new Vector3(0.84f, boxScaleY, 0.84f), mats, markGiStatic: false);
            AddBoxColliderChild(cardBox.transform, "Col_StorageBox", new Vector3(0f, 1.30f, 0f), new Vector3(2.86f, 2.60f, 3.84f), SeamSurfaceKind.Cardboard);

            // --- 7. East Wall (X = +19.0) — Bookshelf, Air-Vent, Toy Chest, SidequestPocket & Double Wardrobe ---
            // Bookshelf flush East wall (X:+15.4..+18.8, Z:+1.5..+11.5), front facing West (-X) via yaw = +90 deg!
            GameObject bookshelf = InstantiateCustom("ENV_Bookshelf_v4", envRoot.transform, new Vector3(+17.1f, 0.0f, +6.5f), 90f, mats, markGiStatic: true);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Back", new Vector3(0f, 7.60f, +1.56f), new Vector3(9.9f, 15.2f, 0.28f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_SideL", new Vector3(-4.81f, 7.60f, 0f), new Vector3(0.38f, 15.2f, 3.35f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_SideR", new Vector3(+4.81f, 7.60f, 0f), new Vector3(0.38f, 15.2f, 3.35f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Top", new Vector3(0f, 14.98f, 0f), new Vector3(10.0f, 0.44f, 3.4f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_PulledDrawer", new Vector3(0f, 0.80f, -0.70f), new Vector3(8.9f, 1.60f, 4.1f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Shelf0", new Vector3(0f, 2.39f, 0f), new Vector3(9.2f, 0.32f, 3.1f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Shelf1", new Vector3(0f, 5.39f, 0f), new Vector3(9.2f, 0.32f, 3.1f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Shelf2", new Vector3(0f, 8.39f, 0f), new Vector3(9.2f, 0.32f, 3.1f), SeamSurfaceKind.Wood);
            AddBoxColliderChild(bookshelf.transform, "Col_Bookshelf_Shelf3", new Vector3(0f, 11.39f, 0f), new Vector3(9.2f, 0.32f, 3.1f), SeamSurfaceKind.Wood);

            // CC0 #8: Encyclopedia Book Sets filling Bookshelf shelves 0, 1, 2 (grounded strictly on 2.55 / 5.55 / 8.55!)
            GameObject enc0 = InstantiateCc0("CC0_Books_Encyclopedia", envRoot.transform, new Vector3(+17.0f, 2.55f, +7.9f), 90f, Vector3.one, mats, markGiStatic: false);
            enc0.name = "CC0_Books_Encyclopedia_S0_Cluster";
            AddTightBoxColliderFromMesh(enc0, "Col_Enc0", SeamSurfaceKind.Paper, inset: 0.04f);

            GameObject enc1 = InstantiateCc0("CC0_Books_Encyclopedia", envRoot.transform, new Vector3(+17.0f, 5.55f, +5.1f), 90f, Vector3.one, mats, markGiStatic: false);
            enc1.name = "CC0_Books_Encyclopedia_S1_Cluster";
            AddTightBoxColliderFromMesh(enc1, "Col_Enc1", SeamSurfaceKind.Paper, inset: 0.04f);

            GameObject enc2 = InstantiateCc0("CC0_Books_Encyclopedia", envRoot.transform, new Vector3(+17.0f, 8.55f, +7.9f), 90f, Vector3.one, mats, markGiStatic: false);
            enc2.name = "CC0_Books_Encyclopedia_S2_Cluster";
            AddTightBoxColliderFromMesh(enc2, "Col_Enc2", SeamSurfaceKind.Paper, inset: 0.04f);

            // CC0 #17: Playful Rubber Duck perched on Bookshelf Shelf 2 (Y = 8.55 UU!)
            GameObject duck = InstantiateCc0("CC0_Toy_RubberDuck", envRoot.transform, new Vector3(+16.8f, 8.55f, +3.6f), -65f, Vector3.one, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(duck, "Col_RubberDuck", SeamSurfaceKind.Wood, inset: 0.04f);

            // Heavy Toy Chest nestled neatly in the 5.5 UU East alcove (X:+15.2..+18.6, Z:-3.2..+0.4), facing West!
            GameObject toyChest = InstantiateCustom("ENV_ToyChest_v4", envRoot.transform, new Vector3(+16.9f, 0.0f, -1.4f), 90f, mats, markGiStatic: true);
            AddBoxColliderChild(toyChest.transform, "Col_ToyChest", new Vector3(0f, 1.50f, 0f), new Vector3(3.55f, 3.00f, 3.15f), SeamSurfaceKind.Wood);

            // Double Wardrobe flush East wall (X:+13.6..+18.8, Z:-14.5..-4.0), one door slightly ajar, leaves 6.5 UU lane to South wall!
            GameObject wardrobe = InstantiateCustom("ENV_Wardrobe_v4", envRoot.transform, new Vector3(+16.2f, 0.0f, -9.25f), 90f, mats, markGiStatic: true);
            AddBoxColliderChild(wardrobe.transform, "Col_Wardrobe_Body", new Vector3(0f, 8.80f, 0f), new Vector3(10.45f, 17.6f, 5.15f), SeamSurfaceKind.Wood);

            // --- 8. Center Floor (X:-5.5..+9.5, Z:-8.0..+5.0) — Clean Play Arena (ZERO Clutter, Tight Low Colliders!) ---
            // City Road-Map Play Rug (15.0 x 13.0 x 0.025 UU) centered X=+2.0, Z=-1.5 — wide oak walkways on ALL 4 sides!
            GameObject rug = InstantiateCustom("ENV_Rug_CityRoad_v4", envRoot.transform, new Vector3(+2.0f, 0.0f, -1.5f), 0f, mats, markGiStatic: true);
            AddBoxColliderChild(rug.transform, "Col_Rug_Center", new Vector3(0f, 0.0125f, 0f), new Vector3(15.0f, 0.025f, 13.0f), SeamSurfaceKind.Rug);

            // PROP_PushBlock_v2 cleanly placed near SE corner of rug (X=+7.0, Z=-5.5) resting flush on top of 0.025 UU rug!
            GameObject pushBlock = InstantiateCustom("PROP_PushBlock_v4", envRoot.transform, new Vector3(+7.0f, 0.025f, -5.5f), 0f, mats, markGiStatic: false);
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

            // CC0 #9: Retro Gamepad resting near SW rug corner (X=-3.8, Z=-5.8, tight collider strictly <= 0.22 UU tall!)
            GameObject gamepad = InstantiateCc0("CC0_Toy_Gamepad", envRoot.transform, new Vector3(-3.8f, 0.025f, -5.8f), -18f, new Vector3(0.78f, 0.78f, 0.78f), mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(gamepad, "Col_Gamepad_Deck", SeamSurfaceKind.Wood, inset: 0.14f, maxHeightCap: 0.18f);

            // Open Face-Down Comic resting near NW rug edge (X=-4.2, Z=+2.5, tight collider strictly <= 0.08 UU tall!)
            GameObject comic = InstantiateCustom("PROP_ComicOpen_v4", envRoot.transform, new Vector3(-4.2f, 0.025f, +2.5f), -16f, mats, markGiStatic: false);
            AddTightBoxColliderFromMesh(comic, "Col_ComicOpen", SeamSurfaceKind.Paper, inset: 0.08f, maxHeightCap: 0.075f);

            // --- 9. Semantic Future Roadmap Anchors & Pockets (Phase 4B-3, Phase 6, Phase 7, Phase 8) ---
            GameObject anchors = new GameObject("BedroomV4_FutureAnchors");
            anchors.transform.SetParent(envRoot.transform, false);
            CreateAnchorMarker(anchors.transform, "LivingBase_UnderBed", new Vector3(-13.5f, 0.05f, -2.25f));
            CreateAnchorMarker(anchors.transform, "QuietMoment_FortCorner", new Vector3(-16.5f, 0.42f, +1.35f));
            CreateAnchorMarker(anchors.transform, "QuietMoment_WindowSill", new Vector3(-7.0f, 5.80f, +20.2f));
            CreateAnchorMarker(anchors.transform, "SidequestPocket_BrokenToy", new Vector3(+12.6f, 0.05f, -0.75f));
            CreateAnchorMarker(anchors.transform, "ExitHook_SouthDoor_Hallway", new Vector3(+10.0f, 0.30f, -21.0f));
            CreateAnchorMarker(anchors.transform, "ExitHook_AirVent_HighRoad", new Vector3(+18.8f, 17.5f, +6.5f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_CurtainL", new Vector3(-13.5f, 20.4f, +19.55f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_CurtainC", new Vector3(-3.0f, 20.4f, +19.55f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_CurtainR", new Vector3(+7.5f, 20.4f, +19.55f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_Bunting_01", new Vector3(+10.5f, 12.2f, +11.5f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_Bunting_02", new Vector3(+14.8f, 12.0f, +3.0f));
            CreateAnchorMarker(anchors.transform, "ThreadAnchor_Bunting_03", new Vector3(-15.5f, 12.4f, +12.5f));
            CreateAnchorMarker(anchors.transform, "StitchPoint_CurtainHem", new Vector3(-12.0f, 4.80f, +19.5f));
            CreateAnchorMarker(anchors.transform, "StitchPoint_FortFlap", new Vector3(-8.75f, 0.74f, -6.40f));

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
            sunGo.transform.rotation = Quaternion.Euler(32f, 152f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.color = new Color(1.00f, 0.949f, 0.863f); // #FFF2DC
            sun.intensity = 2.20f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.45f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.24f;
            RenderSettings.sun = sun;

            // 1B. Baked Window Portal Area Light (Mixed/Baked sky-cream #EBF4FF pouring real daylight deep inside without washing out Night!)
            GameObject portalGo = new GameObject("AreaLight_WindowPortalBaked");
            portalGo.transform.SetParent(root.transform, false);
            portalGo.transform.position = new Vector3(-3.0f, 12.6f, +20.6f);
            portalGo.transform.rotation = Quaternion.Euler(14f, 180f, 0f); // Faces South (-Z) deep into the 38x42 room!
            Light portal = portalGo.AddComponent<Light>();
            portal.type = LightType.Rectangle;
            portal.lightmapBakeType = LightmapBakeType.Baked;
            portal.color = new Color(0.922f, 0.957f, 1.00f); // #EBF4FF
            portal.intensity = 2.2f;
            portal.range = 42f;
            portal.areaSize = new Vector2(17.4f, 12.6f);
            portal.shadows = LightShadows.None;

            // 2. Window Sky Bounce Fill (Non-shadow, Realtime/Mixed so F5-F8 moods shift cleanly!)
            Light winBounce = CreatePointLight(root.transform, "PointLight_WindowSkyBounce", new Vector3(-3.0f, 12.0f, +16.5f),
                new Color(0.922f, 0.957f, 1.00f), 62f, 44f);
            winBounce.lightmapBakeType = LightmapBakeType.Realtime;

            // 3. Desk Lamp SpotLight (Local Shadow Caster #1, Mixed GI) + Warm Bounce Fill
            GameObject deskSpotGo = new GameObject("SpotLight_DeskLamp");
            deskSpotGo.transform.SetParent(root.transform, false);
            deskSpotGo.transform.position = new Vector3(+12.2f, 8.20f, +18.2f);
            deskSpotGo.transform.LookAt(new Vector3(+7.8f, 4.65f, +16.8f), Vector3.up);
            Light deskSpot = deskSpotGo.AddComponent<Light>();
            deskSpot.type = LightType.Spot;
            deskSpot.lightmapBakeType = LightmapBakeType.Mixed;
            deskSpot.color = new Color(1.00f, 0.82f, 0.54f);
            deskSpot.intensity = 12f;
            deskSpot.range = 24f;
            deskSpot.spotAngle = 114f;
            deskSpot.innerSpotAngle = 48f;
            deskSpot.shadows = LightShadows.Soft;
            deskSpot.shadowStrength = 0.52f;
            deskSpot.shadowBias = 0.03f;
            deskSpot.shadowNormalBias = 0.22f;

            Light deskBounce = CreatePointLight(root.transform, "PointLight_DeskWarmBounce", new Vector3(+7.8f, 8.2f, +15.8f),
                new Color(1.00f, 0.86f, 0.64f), 12f, 24f);

            // 4. Bedside Warm Pool SpotLight (Local Shadow Caster #2, Mixed GI) + Warm Bounce Fill
            GameObject nsSpotGo = new GameObject("SpotLight_NightstandLamp");
            nsSpotGo.transform.SetParent(root.transform, false);
            nsSpotGo.transform.position = new Vector3(-16.2f, 7.60f, -13.6f);
            nsSpotGo.transform.LookAt(new Vector3(-16.8f, 2.85f, -13.9f), Vector3.up);
            Light nsSpot = nsSpotGo.AddComponent<Light>();
            nsSpot.type = LightType.Spot;
            nsSpot.lightmapBakeType = LightmapBakeType.Mixed;
            nsSpot.color = new Color(1.00f, 0.82f, 0.54f);
            nsSpot.intensity = 10f;
            nsSpot.range = 20f;
            nsSpot.spotAngle = 118f;
            nsSpot.innerSpotAngle = 52f;
            nsSpot.shadows = LightShadows.Soft;
            nsSpot.shadowStrength = 0.50f;
            nsSpot.shadowBias = 0.03f;
            nsSpot.shadowNormalBias = 0.22f;

            Light nsBounce = CreatePointLight(root.transform, "PointLight_NightstandWarmBounce", new Vector3(-15.2f, 5.2f, -13.2f),
                new Color(1.00f, 0.84f, 0.58f), 10f, 22f);

            // 5. Ceiling Pendant Warm Fill (Non-shadow — bright even interior bounce illuminating South side & doll back!)
            Light ceilFill = CreatePointLight(root.transform, "PointLight_CeilingPendantFill", new Vector3(0.0f, 18.5f, -3.5f),
                new Color(1.00f, 0.98f, 0.93f), 58f, 48f);

            // 6. Under-Bed Fort Fairy Glow Fill (Non-shadow — keeps MARKAS RAHASIA warm & readable!)
            Light underBedFill = CreatePointLight(root.transform, "PointLight_UnderBedBaseFairyGlow", new Vector3(-13.5f, 1.52f, -2.25f),
                new Color(1.00f, 0.90f, 0.72f), 26f, 18f);

            // 7. Rain Condensation Glass Sheen Quad inside recessed North window
            GameObject rainGlass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rainGlass.name = "VFX_RainGlassSheen";
            rainGlass.transform.SetParent(root.transform, false);
            rainGlass.transform.position = new Vector3(-3.0f, 12.5f, +21.95f);
            rainGlass.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            rainGlass.transform.localScale = new Vector3(17.6f, 13.0f, 1f);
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
            roomToneSrc.volume = 0.22f;

            GameObject rainAudioGo = new GameObject("Audio_WindowRainMurmur");
            rainAudioGo.transform.SetParent(root.transform, false);
            rainAudioGo.transform.position = new Vector3(-3.0f, 12.0f, +20.5f);
            AudioSource rainSrc = rainAudioGo.AddComponent<AudioSource>();
            rainSrc.clip = rainMurmurClip;
            rainSrc.loop = true;
            rainSrc.playOnAwake = true;
            rainSrc.spatialBlend = 0.25f;
            rainSrc.volume = 0f;

            // Wire SeamkeepAtmosphereController (F5-F8 — DEFAULT Bright Sunny Morning!)
            SeamkeepAtmosphereController atmo = root.AddComponent<SeamkeepAtmosphereController>();
            SerializedObject so = new SerializedObject(atmo);
            so.FindProperty("morningPreset").objectReferenceValue = mMorning;
            so.FindProperty("eveningPreset").objectReferenceValue = mEvening;
            so.FindProperty("nightPreset").objectReferenceValue = mNight;
            so.FindProperty("rainPreset").objectReferenceValue = mRain;
            so.FindProperty("initialMood").enumValueIndex = (int)SeamkeepMoodKind.Morning;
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
                ("VFX_WindowLightShaft_West", new Vector3(-5.0f, 8.8f, +11.8f), new Vector3(7.2f, 17.5f, 1f)),
                ("VFX_WindowLightShaft_East", new Vector3(+2.2f, 8.8f, +11.8f), new Vector3(7.2f, 17.5f, 1f)),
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
            // 1. Dense 3D Light Probe Group at exact Y = 0.7, 2.2, 4.8, 8.0 covering EVERY walkable spot!
            GameObject lpgGo = new GameObject("BedroomV4_LightProbeGroup");
            lpgGo.transform.SetParent(parent, false);
            LightProbeGroup lpg = lpgGo.AddComponent<LightProbeGroup>();

            List<Vector3> probes = new List<Vector3>(180);
            float[] xs = { -16.0f, -9.5f, -3.0f, +3.5f, +10.0f, +15.5f };
            float[] zs = { -18.0f, -11.0f, -4.0f, +3.0f, +10.5f, +17.5f };
            float[] ys = { 0.7f, 2.2f, 4.8f, 8.0f };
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

            // Extra dense Under-Bed Fort, Stool, Nightstand, Bed, Desk & Window Sill hero probes!
            probes.Add(new Vector3(-13.5f, 0.7f, -2.2f));
            probes.Add(new Vector3(-15.5f, 0.7f, +1.5f));
            probes.Add(new Vector3(-11.5f, 2.4f, -14.0f));
            probes.Add(new Vector3(-17.0f, 3.4f, -13.9f));
            probes.Add(new Vector3(-13.5f, 5.0f, -2.2f));
            probes.Add(new Vector3(+7.5f, 3.8f, +11.5f));
            probes.Add(new Vector3(+7.5f, 5.4f, +17.0f));
            probes.Add(new Vector3(-7.0f, 6.6f, +20.2f));
            probes.Add(new Vector3(-2.5f, 6.6f, +20.2f));

            lpg.probePositions = probes.ToArray();

            // 2. Single Interior Box-Projected Reflection Probe (256px baked, covers whole 38x26x42 UU room!)
            GameObject rpGo = new GameObject("BedroomV4_ReflectionProbe");
            rpGo.transform.SetParent(parent, false);
            rpGo.transform.position = new Vector3(0.0f, 10.5f, 0.0f);
            ReflectionProbe rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.resolution = 256;
            rp.boxProjection = true;
            rp.size = new Vector3(38f, 26f, 42f);
            rp.center = new Vector3(0f, 2.5f, 0f);
            rp.intensity = 0.88f;
            rp.nearClipPlane = 0.3f;
            rp.farClipPlane = 80f;
            rp.clearFlags = ReflectionProbeClearFlags.SolidColor;
            rp.backgroundColor = new Color(0.86f, 0.82f, 0.76f, 1f);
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
            go.transform.position = new Vector3(-3.0f, 20.0f, +23.0f);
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

        private static void AddTightBoxColliderFromMesh(GameObject target, string colName, SeamSurfaceKind surface, float inset = 0.02f, float maxHeightCap = -1f)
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

            Vector3 sz = localB.size;
            Vector3 c = localB.center;
            float sx = Mathf.Max(0.08f, sz.x - inset * 2f);
            float szD = Mathf.Max(0.08f, sz.z - inset * 2f);
            float minY = localB.min.y < 0f && localB.min.y > -0.20f ? 0f : localB.min.y;
            float sy = Mathf.Max(0.03f, localB.max.y - minY);
            if (maxHeightCap > 0f)
            {
                float scaleY = Mathf.Max(0.01f, Mathf.Abs(target.transform.lossyScale.y));
                sy = Mathf.Min(sy, maxHeightCap / scaleY);
            }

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
