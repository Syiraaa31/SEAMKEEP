using System;
using System.Collections.Generic;
using System.IO;
using Seamkeep.CameraFX;
using Seamkeep.Core;
using Seamkeep.Gameplay;
using Seamkeep.Player;
using Seamkeep.UI;
using Seamkeep.World;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Seamkeep.Editor
{
    /// <summary>
    /// SEAMKEEP Phase 4R-1.5A — Film-Grade Soft Semi-Realism LookDev Setup:
    /// Poly Haven CC0 HDRI IBL, custom URP 17 PlushCloth & TactileEnvironment shaders,
    /// clean URP Depth SSAO, Dynamic Bokeh/Gaussian DoF, sunlit dust motes,
    /// clean Scene View socket gizmos, GI baking, and 3-shot verification render capture.
    /// </summary>
    [InitializeOnLoad]
    public static class SeamkeepLookDevSetup
    {
        public const string LookDevScenePath = "Assets/_Project/Seamkeep/Scenes/LookDev_SoftSemiRealism.unity";

        private const string SeamkeepRoot = "Assets/_Project/Seamkeep";
        private const string PrefabsSocketsFolder = SeamkeepRoot + "/Prefabs/Sockets";
        private const string HdriFolder = SeamkeepRoot + "/Art/Lighting/HDRI";
        private const string VfxTexturesFolder = SeamkeepRoot + "/Art/Textures/VFX";
        private const string Cc0TexturesFolder = SeamkeepRoot + "/Art/Textures/CC0";
        private const string MasterMaterialsFolder = SeamkeepRoot + "/Art/Materials/Master";
        private const string DollMaterialsFolder = SeamkeepRoot + "/Art/Materials/SeamDoll";
        private const string SharedMaterialsFolder = SeamkeepRoot + "/Art/Materials/Shared";
        private const string AudioSfxFolder = SeamkeepRoot + "/Audio/SFX";
        private const string SettingsFolder = SeamkeepRoot + "/Settings";
        private const string ScenesFolder = SeamkeepRoot + "/Scenes";

        private const string HdriAssetPath = HdriFolder + "/HDRI_SunlitAfternoon_2k.hdr";
        private const string SkyboxMaterialPath = HdriFolder + "/MAT_Skybox_SunlitSoft.mat";
        private const string DustMoteTexturePath = VfxTexturesFolder + "/T_VFX_DustMoteSoft.png";
        private const string DustMoteMaterialPath = SharedMaterialsFolder + "/MAT_VFX_DustMote.mat";

        private const string PlushShaderName = "Seamkeep/PlushCloth";
        private const string EnvShaderName = "Seamkeep/TactileEnvironment";

        private const string DollFbxPath = SeamkeepSprint1QA.DollFbxPath;
        private const string AnimatorControllerPath = SeamkeepSprint1QA.AnimatorControllerPath;
        private const string MovementConfigPath = SettingsFolder + "/SeamMovementConfig_Default.asset";
        private const string LookDevProfilePath = SettingsFolder + "/LookDev_SoftSemiRealism_Profile.asset";
        private const string LookDevLightingPath = SettingsFolder + "/LookDev_SoftSemiRealism_Lighting.asset";
        private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        private const string PrefCapturePending = "Seamkeep_4R15A_CapturePending";
        private const string PrefCaptureUiPending = "Seamkeep_4R15B_CaptureUiPending";
        private static bool _captureActive;
        private static bool _captureUiMode;
        private static float _captureTimer;
        private static int _captureStep;
        private static int _captureWaitFrames;
        private static string _captureUiOutPath;

        static SeamkeepLookDevSetup()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        // =====================================================================
        // Socket Label Visibility Toggle (Defaults false — Zero Scene Clutter!)
        // =====================================================================
        [MenuItem("Tools/Seamkeep/Sockets/Show All Socket Labels", false, 50)]
        public static void ToggleShowAllSocketLabels()
        {
            bool next = !EditorPrefs.GetBool(SeamWorldSocketBase.ShowAllLabelsPrefKey, false);
            EditorPrefs.SetBool(SeamWorldSocketBase.ShowAllLabelsPrefKey, next);
            Menu.SetChecked("Tools/Seamkeep/Sockets/Show All Socket Labels", next);
            SceneView.RepaintAll();
            Debug.Log($"[Seamkeep Sockets] Show All Socket Labels = {next}");
        }

        [MenuItem("Tools/Seamkeep/Sockets/Show All Socket Labels", true, 50)]
        private static bool ValidateToggleShowAllSocketLabels()
        {
            Menu.SetChecked(
                "Tools/Seamkeep/Sockets/Show All Socket Labels",
                EditorPrefs.GetBool(SeamWorldSocketBase.ShowAllLabelsPrefKey, false));
            return true;
        }

        // =====================================================================
        // Menu Entry Points
        // =====================================================================
        [MenuItem("Tools/Seamkeep/LookDev/1. Build 7 ERD Socket Prefabs", false, 10)]
        public static void BuildAllSocketPrefabs()
        {
            EnsureFolder(PrefabsSocketsFolder);

            CreateSocketPrefab<SeamStitchSocket>(
                "PF_Socket_StitchPoint",
                "bedroom.stitch.fort_flap",
                "zone.bedroom",
                SeamRoadmapPillar.CoreTraversal_4B3,
                "Attach to torn fabric seams, frayed plush toys (Bulu), or persistent stitched repairs.",
                (go, sock) =>
                {
                    SphereCollider trig = go.AddComponent<SphereCollider>();
                    trig.isTrigger = true;
                    trig.radius = 1.25f;
                    trig.center = new Vector3(0f, 0.55f, 0f);
                });

            CreateSocketPrefab<SeamQuietPerchSocket>(
                "PF_Socket_QuietPerch",
                "bedroom.perch.window_sill",
                "zone.bedroom",
                SeamRoadmapPillar.CoreTraversal_4B3,
                "Calm sit spot ('Duduk & Menikmati Suasana') with camera framing anchor.",
                (go, sock) =>
                {
                    SphereCollider trig = go.AddComponent<SphereCollider>();
                    trig.isTrigger = true;
                    trig.radius = 1.35f;
                    trig.center = new Vector3(0f, 0.55f, 0f);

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
                "bedroom.rally.center_rug",
                "zone.bedroom",
                SeamRoadmapPillar.WorkshopBase_P6,
                "Open floor/rug bounds for Freeform Base Expansion & 14 cm POV Field Squad Rally.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Seamkeep LookDev] Created/updated all 7 ERD Socket Prefabs under Prefabs/Sockets/.");
        }

        [MenuItem("Tools/Seamkeep/LookDev/2. Upgrade Doll & Master Materials + LookDev Profile", false, 11)]
        public static void UpgradeMaterialsAndPostProfile()
        {
            EnsureFolder(HdriFolder);
            EnsureFolder(VfxTexturesFolder);
            EnsureFolder(MasterMaterialsFolder);
            EnsureFolder(SettingsFolder);

            Shader plushShader = Shader.Find(PlushShaderName);
            Shader envShader = Shader.Find(EnvShaderName);
            if (plushShader == null || envShader == null)
            {
                Debug.LogError($"[Seamkeep LookDev] Custom shaders missing! Plush={plushShader != null}, Env={envShader != null}.");
                return;
            }
            if (ShaderUtil.ShaderHasError(plushShader) || ShaderUtil.ShaderHasError(envShader))
            {
                Debug.LogError($"[Seamkeep LookDev] Custom shader compile error detected! PlushErr={ShaderUtil.ShaderHasError(plushShader)}, EnvErr={ShaderUtil.ShaderHasError(envShader)}.");
                return;
            }

            Material skyboxMat = EnsureSunlitHdriSkybox();
            if (skyboxMat == null)
            {
                Debug.LogError("[Seamkeep LookDev] Failed to configure HDRI Skybox material.");
                return;
            }

            EnsureSoftDustMoteMaterial();
            UpgradeSeamDollPlushMaterials(plushShader, envShader);
            BuildMasterSoftSemiRealismMaterials(plushShader, envShader);
            ConfigureCleanUrpSsao();
            EnsureLookDevPostProcessProfile();
            EnsureLookDevLightingSettings();

            AssetDatabase.SaveAssets();
            Debug.Log("[Seamkeep LookDev] Configured Poly Haven HDRI Skybox, PlushCloth doll materials, 6 TactileEnvironment/PlushCloth Master Materials, clean Depth SSAO, and filmic ACES + SplitToning + Bokeh DoF profile.");
        }

        [MenuItem("Tools/Seamkeep/LookDev/3. Build & Bake LookDev_SoftSemiRealism Scene", false, 12)]
        public static void BuildAndBakeLookDevScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Seamkeep LookDev] Exit PlayMode before building LookDev scene.");
                return;
            }

            // Ensure socket label spam stays OFF by default
            EditorPrefs.SetBool(SeamWorldSocketBase.ShowAllLabelsPrefKey, false);

            BuildAllSocketPrefabs();
            UpgradeMaterialsAndPostProfile();

            EnsureFolder(ScenesFolder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material skyboxMat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            Material matWarmOak = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_WarmOak.mat");
            Material matPlaster = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_MattePlaster.mat");
            Material matFabric = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_SoftFabric.mat");
            Material matToyWood = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_SatinToyWood.mat");
            Material matCeramic = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_GlossyCeramic.mat");
            Material matBrass = AssetDatabase.LoadAssetAtPath<Material>($"{MasterMaterialsFolder}/MAT_Master_BrushedBrass.mat");
            Material matDustMote = AssetDatabase.LoadAssetAtPath<Material>(DustMoteMaterialPath);
            VolumeProfile postProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(LookDevProfilePath);
            LightingSettings lightingSettings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LookDevLightingPath);

            InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            InputActionReference lookActionRef = FindInputActionReference(InputActionsPath, "Player", "Look");
            GameObject dollModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DollFbxPath);
            Avatar dollAvatar = SeamkeepHumanoidAnimBinder.LoadAvatarFromAsset(DollFbxPath);
            RuntimeAnimatorController dollControllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);
            SeamMovementConfig movementConfig = AssetDatabase.LoadAssetAtPath<SeamMovementConfig>(MovementConfigPath);

            if (skyboxMat == null || matWarmOak == null || matPlaster == null || matFabric == null
                || matToyWood == null || matCeramic == null || matBrass == null
                || dollModelAsset == null || dollAvatar == null || dollControllerAsset == null || movementConfig == null)
            {
                Debug.LogError("[Seamkeep LookDev] Missing required HDRI, material, doll, or config asset!");
                return;
            }

            // 1. Film-Grade Golden-Bright Afternoon HDRI IBL + Warm Sun Key
            ConfigureMasterAfternoonLighting(lightingSettings, skyboxMat);
            Volume globalVolume = BuildGlobalPostVolume(postProfile);
            UnityEngine.Camera mainCam = BuildMainCamera();

            // 2. Upgraded LookDev Studio Stage (Oak Floor, Spotless Plaster, Window Mullions, 4 Calibration Stations + Far DoF Backdrop)
            BuildLookDevStage(matWarmOak, matPlaster, matFabric, matToyWood, matCeramic, matBrass);

            // 3. Subtle Living Air — Feathered Sunlit Dust Motes (0 B/frame GC ParticleSystem)
            BuildSunlitDustMotes(matDustMote);

            // 4. Dense Light Probes (Warm Floor Bounce under Doll Chin!) & Box-Projected Skybox Reflection Probe
            BuildLightAndReflectionProbes();

            // 5. Single Authoritative Player_SeamDoll (1/1) + Cinemachine 3 Rig + Dynamic DoF Focus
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

            SeamDynamicDofFocus dynamicDof = mainCam.gameObject.AddComponent<SeamDynamicDofFocus>();
            dynamicDof.ConfigureReferences(mainCam, playerRoot.transform, globalVolume);
            EditorUtility.SetDirty(dynamicDof);

            CinemachineInputAxisController axisCtrl = BuildCinemachineRig(
                cameraTarget,
                lookActionRef,
                movementConfig,
                inputReader,
                dollController,
                out SeamCameraRigController camRig);
            WireCameraController(inputReader, axisCtrl, dollController, camRig);

            // 6. Neat Side Display of All 8 ERD Socket Prefabs (unique lookdev.* socketIds, clean minimal gizmos!)
            PlaceSampleSocketPrefabs();

            Physics.SyncTransforms();

            bool saved = EditorSceneManager.SaveScene(scene, LookDevScenePath);
            if (!saved)
            {
                Debug.LogError($"[Seamkeep LookDev] Failed to save '{LookDevScenePath}'.");
                return;
            }

            // 7. Bake Mixed GI + Skybox Reflection Probe synchronously
            Lightmapping.lightingSettings = lightingSettings;
            bool baked = Lightmapping.Bake();
            DynamicGI.UpdateEnvironment();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, LookDevScenePath);

            Selection.activeGameObject = null;
            Debug.Log($"[Seamkeep LookDev] Built & baked '{LookDevScenePath}' (GI Bake={baked}, lightmaps={LightmapSettings.lightmaps.Length}).");
        }

        [MenuItem("Tools/Seamkeep/LookDev/4. Capture 4R-1.5A LookDev Renders (PlayMode + Scene View)", false, 13)]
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

        [MenuItem("Tools/Seamkeep/LookDev/5. Capture Clean Scene Gizmos Render (EditMode)", false, 14)]
        public static void CaptureCleanSceneGizmosRender()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Seamkeep LookDev] Exit PlayMode before capturing Scene View gizmos.");
                return;
            }

            EditorPrefs.SetBool(SeamWorldSocketBase.ShowAllLabelsPrefKey, false);
            Selection.activeObject = null;

            SceneView sv = SceneView.lastActiveSceneView;
            if (sv == null)
            {
                sv = EditorWindow.GetWindow<SceneView>();
            }
            if (sv == null)
            {
                Debug.LogWarning("[Seamkeep LookDev] No SceneView available to capture gizmos.");
                return;
            }

            sv.drawGizmos = true;
            sv.sceneLighting = true;
            sv.orthographic = false;
            sv.LookAtDirect(new Vector3(4.2f, 1.2f, 1.8f), Quaternion.Euler(24f, -34f, 0f), 15.0f);
            sv.Focus();
            sv.Repaint();

            string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
            Directory.CreateDirectory(qaDir);
            string outPath = Path.Combine(qaDir, "phase4r15a_scene_gizmos_clean.png");

            // Wait 3 editor frames in EditMode so SceneView finishes repainting gizmos, then read back!
            int framesRemaining = 3;
            void CaptureTick()
            {
                if (--framesRemaining > 0)
                {
                    sv.Repaint();
                    return;
                }
                EditorApplication.update -= CaptureTick;

                try
                {
                    Rect r = sv.position;
                    int w = Mathf.Clamp(Mathf.RoundToInt(r.width), 320, 1920);
                    int h = Mathf.Clamp(Mathf.RoundToInt(r.height), 240, 1200);
                    Color[] pixels = InternalEditorUtility.ReadScreenPixel(new Vector2(r.x, r.y), w, h);
                    if (pixels != null && pixels.Length == w * h)
                    {
                        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                        try
                        {
                            tex.SetPixels(pixels);
                            tex.Apply(false, false);
                            File.WriteAllBytes(outPath, tex.EncodeToPNG());
                            Debug.Log($"[Seamkeep LookDev] Captured clean Scene View gizmos render ({w}x{h}): '{outPath}'.");
                        }
                        finally
                        {
                            UnityEngine.Object.DestroyImmediate(tex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Seamkeep LookDev] SceneView ReadScreenPixel warning: {ex.Message}");
                }
            }

            EditorApplication.update += CaptureTick;
        }

        [MenuItem("Tools/Seamkeep/LookDev/6. Capture 4R-1.5B Clean Diegetic UI Render (PlayMode)", false, 15)]
        public static void StartPlayModeCleanUiCapture()
        {
            if (EditorSceneManager.GetActiveScene().path != LookDevScenePath)
            {
                if (!File.Exists(Path.Combine(GetProjectRoot(), LookDevScenePath)))
                {
                    Debug.LogError($"[Seamkeep LookDev] Scene '{LookDevScenePath}' not found.");
                    return;
                }
                EditorSceneManager.OpenScene(LookDevScenePath, OpenSceneMode.Single);
            }

            EditorPrefs.SetBool(PrefCaptureUiPending, true);
            if (EditorApplication.isPlaying)
            {
                BeginUiCapture();
            }
            else
            {
                EditorApplication.isPlaying = true;
            }
        }

        // =====================================================================
        // Step 1: Poly Haven CC0 HDRI Import & Panoramic Skybox Material
        // =====================================================================
        private static Material EnsureSunlitHdriSkybox()
        {
            TextureImporter importer = AssetImporter.GetAtPath(HdriAssetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(HdriAssetPath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(HdriAssetPath) as TextureImporter;
            }
            if (importer == null)
            {
                Debug.LogError($"[Seamkeep LookDev] HDRI asset not found at '{HdriAssetPath}'. Run Tools/Python/fetch_lookdev_hdri_cc0.py first.");
                return null;
            }

            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (importer.textureShape != TextureImporterShape.Texture2D) { importer.textureShape = TextureImporterShape.Texture2D; changed = true; }
            if (importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
            if (importer.maxTextureSize != 2048) { importer.maxTextureSize = 2048; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            // Disable 2D mipmaps on panoramic skybox texture to prevent atan2 longitude wrap seam line!
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.wrapModeU != TextureWrapMode.Repeat) { importer.wrapModeU = TextureWrapMode.Repeat; changed = true; }
            if (importer.wrapModeV != TextureWrapMode.Clamp) { importer.wrapModeV = TextureWrapMode.Clamp; changed = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }

            Texture hdriTex = AssetDatabase.LoadAssetAtPath<Texture>(HdriAssetPath);
            if (hdriTex == null)
            {
                Debug.LogError($"[Seamkeep LookDev] Could not load HDRI texture at '{HdriAssetPath}'.");
                return null;
            }

            Shader skyShader = Shader.Find("Skybox/Panoramic");
            if (skyShader == null)
            {
                Debug.LogError("[Seamkeep LookDev] Built-in 'Skybox/Panoramic' shader not found.");
                return null;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            if (mat == null)
            {
                mat = new Material(skyShader);
                AssetDatabase.CreateAsset(mat, SkyboxMaterialPath);
            }
            else if (mat.shader != skyShader)
            {
                mat.shader = skyShader;
            }

            mat.SetTexture("_MainTex", hdriTex);
            // Skybox/Panoramic doubles _Tint (0.5 = 1.0x neutral); slight warm sunlit afternoon balance
            mat.SetColor("_Tint", new Color(0.525f, 0.508f, 0.488f, 1.0f));
            mat.SetFloat("_Exposure", 1.04f);
            // Aligns kloofendal_48d_partly_cloudy_puresky sun peak (u=0.595) with Sun_GoldenAfternoon_Key (Euler 30, 58, 0)
            mat.SetFloat("_Rotation", 246f);
            mat.SetFloat("_Mapping", 1f);    // Latitude Longitude Layout
            mat.SetFloat("_ImageType", 0f);  // 360 Degrees
            mat.SetFloat("_MirrorOnBack", 0f);
            mat.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            mat.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // Soft Feathered Sunlit Dust Mote Texture & Material
        // =====================================================================
        private static void EnsureSoftDustMoteMaterial()
        {
            string fullTexPath = Path.Combine(GetProjectRoot(), DustMoteTexturePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullTexPath));

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            try
            {
                Color32[] pixels = new Color32[size * size];
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float r2 = dx * dx + dy * dy;
                        float edge = Mathf.Clamp01(1f - Mathf.Sqrt(r2));
                        float alpha = Mathf.Exp(-r2 * 4.2f) * edge * edge;
                        byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                        pixels[y * size + x] = new Color32(255, 246, 224, a);
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                File.WriteAllBytes(fullTexPath, tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }

            AssetDatabase.ImportAsset(DustMoteTexturePath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(DustMoteTexturePath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = 64;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.SaveAndReimport();
            }

            Texture2D dustTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DustMoteTexturePath);
            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(DustMoteMaterialPath);
            if (mat == null && partShader != null)
            {
                EnsureFolder(SharedMaterialsFolder);
                mat = new Material(partShader);
                AssetDatabase.CreateAsset(mat, DustMoteMaterialPath);
            }

            if (mat != null)
            {
                if (partShader != null && mat.shader != partShader) mat.shader = partShader;
                mat.SetTexture("_BaseMap", dustTex);
                mat.SetColor("_BaseColor", new Color(1.0f, 0.94f, 0.78f, 0.52f));
                mat.SetFloat("_Surface", 1f);  // Transparent
                mat.SetFloat("_Blend", 0f);    // Alpha
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(mat);
            }
        }

        // =====================================================================
        // Step 3.3: Rebind SK_SeamDoll Materials to PlushCloth & TactileEnvironment
        // =====================================================================
        private static void UpgradeSeamDollPlushMaterials(Shader plushShader, Shader envShader)
        {
            // Plush cotton/linen head, arms & torso (ultra-fine silky brushed cotton/felt, zero UV pinching!)
            ApplyPlushMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_Linen.mat", plushShader,
                baseColor: new Color(0.94f, 0.88f, 0.78f, 1f),
                smoothness: 0.08f, metallic: 0f,
                weaveScale: 138f, weaveNormal: 0.11f, weaveColorVar: 0.026f, weaveStyle: 0f,
                fuzzColor: new Color(1.00f, 0.96f, 0.90f, 1f), fuzzPower: 2.3f, fuzzIntensity: 0.56f,
                wrapAmount: 0.36f, sssTint: new Color(1.00f, 0.78f, 0.60f, 1f), sssStrength: 0.28f,
                clearCoatMask: 0f, clearCoatSmoothness: 0.85f);

            // Indigo fine knit beanie dome & brushed denim overalls
            ApplyPlushMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_Denim.mat", plushShader,
                baseColor: new Color(0.21f, 0.36f, 0.58f, 1f),
                smoothness: 0.09f, metallic: 0f,
                weaveScale: 118f, weaveNormal: 0.14f, weaveColorVar: 0.032f, weaveStyle: 2f,
                fuzzColor: new Color(0.78f, 0.88f, 1.00f, 1f), fuzzPower: 2.1f, fuzzIntensity: 0.60f,
                wrapAmount: 0.32f, sssTint: new Color(0.58f, 0.74f, 0.98f, 1f), sssStrength: 0.22f,
                clearCoatMask: 0f, clearCoatSmoothness: 0.85f);

            // Cozy terracotta rolled knit beanie cuff, scarf & wrist cuffs (soft fuzzy knit wool)
            ApplyPlushMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_Terracotta.mat", plushShader,
                baseColor: new Color(0.84f, 0.35f, 0.24f, 1f),
                smoothness: 0.08f, metallic: 0f,
                weaveScale: 96f, weaveNormal: 0.15f, weaveColorVar: 0.036f, weaveStyle: 1f,
                fuzzColor: new Color(1.00f, 0.80f, 0.66f, 1f), fuzzPower: 2.0f, fuzzIntensity: 0.66f,
                wrapAmount: 0.36f, sssTint: new Color(1.00f, 0.54f, 0.34f, 1f), sssStrength: 0.32f,
                clearCoatMask: 0f, clearCoatSmoothness: 0.85f);

            // Fluffy cream knit pom-pom, cross-stitch eye thread & trim
            ApplyPlushMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_Cream.mat", plushShader,
                baseColor: new Color(0.96f, 0.92f, 0.84f, 1f),
                smoothness: 0.09f, metallic: 0f,
                weaveScale: 108f, weaveNormal: 0.12f, weaveColorVar: 0.030f, weaveStyle: 1f,
                fuzzColor: new Color(1.00f, 0.98f, 0.94f, 1f), fuzzPower: 1.9f, fuzzIntensity: 0.68f,
                wrapAmount: 0.38f, sssTint: new Color(1.00f, 0.86f, 0.70f, 1f), sssStrength: 0.26f,
                clearCoatMask: 0f, clearCoatSmoothness: 0.85f);

            // Soft rosy felt cheeks
            ApplyPlushMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_Blush.mat", plushShader,
                baseColor: new Color(0.89f, 0.50f, 0.44f, 1f),
                smoothness: 0.06f, metallic: 0f,
                weaveScale: 148f, weaveNormal: 0.08f, weaveColorVar: 0.022f, weaveStyle: 0f,
                fuzzColor: new Color(1.00f, 0.84f, 0.78f, 1f), fuzzPower: 2.2f, fuzzIntensity: 0.48f,
                wrapAmount: 0.38f, sssTint: new Color(1.00f, 0.62f, 0.52f, 1f), sssStrength: 0.30f,
                clearCoatMask: 0f, clearCoatSmoothness: 0.85f);

            // Soft cocoa suede booties, yarn bangs & stitched smile
            ApplyPlushMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_Booties.mat", plushShader,
                baseColor: new Color(0.32f, 0.19f, 0.13f, 1f),
                smoothness: 0.14f, metallic: 0f,
                weaveScale: 132f, weaveNormal: 0.10f, weaveColorVar: 0.028f, weaveStyle: 0f,
                fuzzColor: new Color(0.88f, 0.72f, 0.58f, 1f), fuzzPower: 2.5f, fuzzIntensity: 0.42f,
                wrapAmount: 0.30f, sssTint: new Color(0.84f, 0.54f, 0.38f, 1f), sssStrength: 0.20f,
                clearCoatMask: 0f, clearCoatSmoothness: 0.85f);

            // Golden braided thread on back spool (fine wound silk/cotton sheen)
            ApplyPlushMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_Thread.mat", plushShader,
                baseColor: new Color(0.95f, 0.81f, 0.44f, 1f),
                smoothness: 0.28f, metallic: 0f,
                weaveScale: 145f, weaveNormal: 0.14f, weaveColorVar: 0.035f, weaveStyle: 1f,
                fuzzColor: new Color(1.00f, 0.94f, 0.74f, 1f), fuzzPower: 2.3f, fuzzIntensity: 0.50f,
                wrapAmount: 0.28f, sssTint: new Color(1.00f, 0.82f, 0.46f, 1f), sssStrength: 0.22f,
                clearCoatMask: 0.18f, clearCoatSmoothness: 0.60f);

            // Rich dark glossy resin button eyes catching crisp sunlit HDRI sky reflections!
            ApplyPlushMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_ButtonEye.mat", plushShader,
                baseColor: new Color(0.055f, 0.045f, 0.042f, 1f),
                smoothness: 0.84f, metallic: 0.04f,
                weaveScale: 40f, weaveNormal: 0.00f, weaveColorVar: 0.00f, weaveStyle: 0f,
                fuzzColor: Color.black, fuzzPower: 4.0f, fuzzIntensity: 0.00f,
                wrapAmount: 0.00f, sssTint: Color.black, sssStrength: 0.00f,
                clearCoatMask: 1.00f, clearCoatSmoothness: 0.92f);

            // Turned warm satin wooden back spool (TactileEnvironment)
            Texture2D woodDiff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Wood_Furniture/diffuse_2k.png");
            Texture2D woodNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Wood_Furniture/nor_gl_2k.png");
            ApplyEnvMaterial(
                $"{DollMaterialsFolder}/Mat_SeamDoll_Wood.mat", envShader,
                baseColor: new Color(0.76f, 0.52f, 0.30f, 1f),
                baseMap: woodDiff, baseTiling: new Vector2(2f, 2f),
                bumpMap: woodNorm, bumpScale: 0.28f,
                metallicGlossMap: null, metallic: 0f, smoothness: 0.44f,
                useWorldSpaceUv: false, worldUvScale: 1.0f,
                macroScale: 1.2f, macroRoughVar: 0.05f, macroAlbedoVar: 0.025f,
                microGrainScale: 28f, microNormalStrength: 0.05f,
                ambientBounceTint: new Color(0.86f, 0.91f, 1.0f, 1f), ambientBounceStrength: 0.18f,
                warmHighlightBoost: 0.15f);
        }

        private static void BuildMasterSoftSemiRealismMaterials(Shader plushShader, Shader envShader)
        {
            Texture2D oakDiff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Floor_WarmOak/diffuse_2k.png");
            Texture2D oakNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Floor_WarmOak/nor_gl_2k.png");
            Texture2D oakMask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Floor_WarmOak/mask_urp.png");
            Texture2D woodDiff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Wood_Furniture/diffuse_2k.png");
            Texture2D woodNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cc0TexturesFolder}/Wood_Furniture/nor_gl_2k.png");

            // 1. MAT_Master_WarmOak — Crisp calibrated honey-oak planks (world-space triplanar = zero stretching!)
            ApplyEnvMaterial(
                $"{MasterMaterialsFolder}/MAT_Master_WarmOak.mat", envShader,
                baseColor: new Color(0.95f, 0.85f, 0.72f, 1f),
                baseMap: oakDiff, baseTiling: Vector2.one,
                bumpMap: oakNorm, bumpScale: 0.28f,
                metallicGlossMap: oakMask, metallic: 0f, smoothness: 0.76f, // Multiplied by oakMask.A (~0.72) -> ~0.55 varied satin sheen!
                useWorldSpaceUv: true, worldUvScale: 0.15f,
                macroScale: 0.26f, macroRoughVar: 0.10f, macroAlbedoVar: 0.035f,
                microGrainScale: 22f, microNormalStrength: 0.07f,
                ambientBounceTint: new Color(0.82f, 0.89f, 1.00f, 1f), ambientBounceStrength: 0.24f,
                warmHighlightBoost: 0.18f);

            // 2. MAT_Master_MattePlaster — Spotless warm ivory architectural plaster (ZERO dirty wall blotches!)
            ApplyEnvMaterial(
                $"{MasterMaterialsFolder}/MAT_Master_MattePlaster.mat", envShader,
                baseColor: new Color(0.95f, 0.925f, 0.885f, 1f),
                baseMap: null, baseTiling: Vector2.one,
                bumpMap: null, bumpScale: 0f,
                metallicGlossMap: null, metallic: 0f, smoothness: 0.10f,
                useWorldSpaceUv: false, worldUvScale: 0.25f,
                macroScale: 0.20f, macroRoughVar: 0.04f, macroAlbedoVar: 0.018f,
                microGrainScale: 26f, microNormalStrength: 0.025f,
                ambientBounceTint: new Color(0.80f, 0.88f, 1.00f, 1f), ambientBounceStrength: 0.30f,
                warmHighlightBoost: 0.02f);

            // 3. MAT_Master_SoftFabric — Plush slate-blue woven cloth (Seamkeep/PlushCloth!)
            ApplyPlushMaterial(
                $"{MasterMaterialsFolder}/MAT_Master_SoftFabric.mat", plushShader,
                baseColor: new Color(0.32f, 0.50f, 0.76f, 1f),
                smoothness: 0.09f, metallic: 0f,
                weaveScale: 48f, weaveNormal: 0.14f, weaveColorVar: 0.035f, weaveStyle: 0f,
                fuzzColor: new Color(0.86f, 0.93f, 1.00f, 1f), fuzzPower: 2.1f, fuzzIntensity: 0.62f,
                wrapAmount: 0.36f, sssTint: new Color(0.66f, 0.80f, 1.00f, 1f), sssStrength: 0.24f,
                clearCoatMask: 0f, clearCoatSmoothness: 0.85f);

            // 4. MAT_Master_SatinToyWood — Warm painted terracotta-cedar satin craft wood
            ApplyEnvMaterial(
                $"{MasterMaterialsFolder}/MAT_Master_SatinToyWood.mat", envShader,
                baseColor: new Color(0.86f, 0.54f, 0.36f, 1f),
                baseMap: woodDiff, baseTiling: Vector2.one,
                bumpMap: woodNorm, bumpScale: 0.24f,
                metallicGlossMap: null, metallic: 0f, smoothness: 0.42f,
                useWorldSpaceUv: true, worldUvScale: 0.36f,
                macroScale: 0.42f, macroRoughVar: 0.07f, macroAlbedoVar: 0.03f,
                microGrainScale: 24f, microNormalStrength: 0.055f,
                ambientBounceTint: new Color(0.85f, 0.90f, 1.00f, 1f), ambientBounceStrength: 0.22f,
                warmHighlightBoost: 0.14f);

            // 5. MAT_Master_GlossyCeramic — Glazed cream porcelain showcasing HDRI sky/cloud reflections!
            ApplyEnvMaterial(
                $"{MasterMaterialsFolder}/MAT_Master_GlossyCeramic.mat", envShader,
                baseColor: new Color(0.95f, 0.92f, 0.86f, 1f),
                baseMap: null, baseTiling: Vector2.one,
                bumpMap: null, bumpScale: 0f,
                metallicGlossMap: null, metallic: 0f, smoothness: 0.88f,
                useWorldSpaceUv: false, worldUvScale: 1.0f,
                macroScale: 0.45f, macroRoughVar: 0.025f, macroAlbedoVar: 0.012f,
                microGrainScale: 32f, microNormalStrength: 0.008f,
                ambientBounceTint: new Color(0.84f, 0.90f, 1.00f, 1f), ambientBounceStrength: 0.18f,
                warmHighlightBoost: 0.12f);

            // 6. MAT_Master_BrushedBrass — Storybook heirloom brushed brass catching rich HDRI IBL reflections!
            ApplyEnvMaterial(
                $"{MasterMaterialsFolder}/MAT_Master_BrushedBrass.mat", envShader,
                baseColor: new Color(0.88f, 0.70f, 0.40f, 1f),
                baseMap: null, baseTiling: Vector2.one,
                bumpMap: null, bumpScale: 0f,
                metallicGlossMap: null, metallic: 0.92f, smoothness: 0.70f,
                useWorldSpaceUv: false, worldUvScale: 1.0f,
                macroScale: 0.65f, macroRoughVar: 0.07f, macroAlbedoVar: 0.025f,
                microGrainScale: 38f, microNormalStrength: 0.045f,
                ambientBounceTint: new Color(0.86f, 0.90f, 1.00f, 1f), ambientBounceStrength: 0.12f,
                warmHighlightBoost: 0.16f);
        }

        private static void ApplyPlushMaterial(
            string path,
            Shader plushShader,
            Color baseColor,
            float smoothness,
            float metallic,
            float weaveScale,
            float weaveNormal,
            float weaveColorVar,
            float weaveStyle,
            Color fuzzColor,
            float fuzzPower,
            float fuzzIntensity,
            float wrapAmount,
            Color sssTint,
            float sssStrength,
            float clearCoatMask,
            float clearCoatSmoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(plushShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != plushShader)
            {
                mat.shader = plushShader;
            }

            // Clear stale URP/Lit keywords & detail normal bindings
            mat.DisableKeyword("_DETAIL_MULX2");
            mat.DisableKeyword("_DETAIL_SCALED");
            mat.DisableKeyword("_NORMALMAP");
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");

            mat.SetTexture("_BaseMap", null);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_UseNormalMap", 0f);
            mat.SetTexture("_BumpMap", null);
            mat.SetTexture("_OcclusionMap", null);
            mat.SetFloat("_OcclusionStrength", 1f);

            mat.SetFloat("_WeaveScale", weaveScale);
            mat.SetFloat("_WeaveNormalStrength", weaveNormal);
            mat.SetFloat("_WeaveColorVar", weaveColorVar);
            mat.SetFloat("_WeaveStyle", weaveStyle);

            mat.SetColor("_FuzzColor", fuzzColor);
            mat.SetFloat("_FuzzPower", fuzzPower);
            mat.SetFloat("_FuzzIntensity", fuzzIntensity);

            mat.SetFloat("_WrapAmount", wrapAmount);
            mat.SetColor("_SubsurfaceTint", sssTint);
            mat.SetFloat("_SubsurfaceStrength", sssStrength);

            mat.SetFloat("_ClearCoatMask", clearCoatMask);
            mat.SetFloat("_ClearCoatSmoothness", clearCoatSmoothness);
            mat.SetColor("_EmissionColor", Color.black);

            EditorUtility.SetDirty(mat);
        }

        private static void ApplyEnvMaterial(
            string path,
            Shader envShader,
            Color baseColor,
            Texture2D baseMap,
            Vector2 baseTiling,
            Texture2D bumpMap,
            float bumpScale,
            Texture2D metallicGlossMap,
            float metallic,
            float smoothness,
            bool useWorldSpaceUv,
            float worldUvScale,
            float macroScale,
            float macroRoughVar,
            float macroAlbedoVar,
            float microGrainScale,
            float microNormalStrength,
            Color ambientBounceTint,
            float ambientBounceStrength,
            float warmHighlightBoost)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(envShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != envShader)
            {
                mat.shader = envShader;
            }

            mat.DisableKeyword("_DETAIL_MULX2");
            mat.DisableKeyword("_DETAIL_SCALED");
            mat.DisableKeyword("_OCCLUSIONMAP");

            mat.SetColor("_BaseColor", baseColor);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTextureScale("_BaseMap", baseTiling);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);

            if (bumpMap != null && bumpScale > 0.001f)
            {
                mat.SetTexture("_BumpMap", bumpMap);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.SetFloat("_UseNormalMap", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.SetFloat("_BumpScale", 0f);
                mat.SetFloat("_UseNormalMap", 0f);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (metallicGlossMap != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicGlossMap);
                mat.SetFloat("_UseMetallicGlossMap", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetFloat("_UseMetallicGlossMap", 0f);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetTexture("_OcclusionMap", null);
            mat.SetFloat("_UseOcclusionMap", 0f);
            mat.SetFloat("_OcclusionStrength", 1f);

            mat.SetFloat("_UseWorldSpaceUV", useWorldSpaceUv ? 1f : 0f);
            if (useWorldSpaceUv) mat.EnableKeyword("_WORLD_SPACE_UV");
            else mat.DisableKeyword("_WORLD_SPACE_UV");
            mat.SetFloat("_WorldUVScale", worldUvScale);

            mat.SetFloat("_MacroScale", macroScale);
            mat.SetFloat("_MacroRoughnessVar", macroRoughVar);
            mat.SetFloat("_MacroAlbedoVar", macroAlbedoVar);
            mat.SetFloat("_MicroGrainScale", microGrainScale);
            mat.SetFloat("_MicroNormalStrength", microNormalStrength);

            mat.SetColor("_AmbientBounceTint", ambientBounceTint);
            mat.SetFloat("_AmbientBounceStrength", ambientBounceStrength);
            mat.SetFloat("_WarmHighlightBoost", warmHighlightBoost);
            mat.SetColor("_EmissionColor", Color.black);

            EditorUtility.SetDirty(mat);
        }

        // =====================================================================
        // Step 4.2: Clean URP Depth SSAO & Filmic ACES + SplitToning + Bokeh Profile
        // =====================================================================
        private static void ConfigureCleanUrpSsao()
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
                        SetPropBool(settings, "AfterOpaque", false);
                        SetPropInt(settings, "Source", 0);          // Depth = 0 -> crisp contact shadows injected directly into PBR GI + Direct lighting!
                        SetPropInt(settings, "NormalSamples", 1);   // Medium 3-tap depth normal (spotless + fast RTX 2050 fill!)
                        SetPropFloat(settings, "Intensity", 0.65f);
                        SetPropFloat(settings, "DirectLightingStrength", 0.25f);
                        SetPropFloat(settings, "Radius", 0.35f);    // Deep, realistic 14 cm contact shadows under stool legs, pillows, rug & boots!
                        SetPropInt(settings, "Samples", 1);         // Medium (8 samples)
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

            // Prune any broken null component entries before persisting sub-assets!
            for (int i = profile.components.Count - 1; i >= 0; i--)
            {
                if (profile.components[i] == null) profile.components.RemoveAt(i);
            }

            Tonemapping tonemap = GetOrAddPersistentOverride<Tonemapping>(profile);
            tonemap.active = true;
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.ACES;

            SplitToning split = GetOrAddPersistentOverride<SplitToning>(profile);
            split.active = true;
            split.highlights.overrideState = true;
            split.highlights.value = new Color(1.00f, 0.95f, 0.87f, 1.0f); // Warm sunlit golden highlights
            split.shadows.overrideState = true;
            split.shadows.value = new Color(0.84f, 0.91f, 1.00f, 1.0f);    // Soft cool slate-blue shadows
            split.balance.overrideState = true;
            split.balance.value = 6.0f;

            Bloom bloom = GetOrAddPersistentOverride<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.10f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.22f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.72f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = false; // Fast smooth bloom at 144 Hz on RTX 2050!

            ColorAdjustments colorAdj = GetOrAddPersistentOverride<ColorAdjustments>(profile);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.08f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 7.0f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 6.0f;

            Vignette vignette = GetOrAddPersistentOverride<Vignette>(profile);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.10f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.50f;

            DepthOfField dof = GetOrAddPersistentOverride<DepthOfField>(profile);
            dof.active = true;
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Gaussian; // Razor-sharp far-only Gaussian (gSharp >= 38, gSpan >= 75, gMaxRad <= 0.30)
            dof.gaussianStart.overrideState = true;
            dof.gaussianStart.value = 44.0f;
            dof.gaussianEnd.overrideState = true;
            dof.gaussianEnd.value = 124.0f;
            dof.gaussianMaxRadius.overrideState = true;
            dof.gaussianMaxRadius.value = 0.26f;
            dof.highQualitySampling.overrideState = true;
            dof.highQualitySampling.value = false;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T GetOrAddPersistentOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T comp) || comp == null)
            {
                comp = profile.Add<T>(overrides: true);
            }

            comp.hideFlags = HideFlags.HideInHierarchy;
            if (!AssetDatabase.Contains(comp))
            {
                AssetDatabase.AddObjectToAsset(comp, profile);
            }

            EditorUtility.SetDirty(comp);
            return comp;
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
            ls.lightmapResolution = 10f;
            ls.lightmapPadding = 4;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 128;
            ls.environmentSampleCount = 128;
            ls.maxBounces = 3; // Rich honey-oak floor bounce upward under doll's chin & walls!
            ls.ao = true;
            ls.aoMaxDistance = 0.65f;
            ls.aoExponentDirect = 0.30f;
            ls.aoExponentIndirect = 0.70f;
            ls.lightmapCompression = LightmapCompression.NormalQuality;

            EditorUtility.SetDirty(ls);
            return ls;
        }

        // =====================================================================
        // HDRI Skybox IBL, Warm Golden Afternoon Key Light & Studio Stage
        // =====================================================================
        private static void ConfigureMasterAfternoonLighting(LightingSettings lightingSettings, Material skyboxMat)
        {
            Lightmapping.lightingSettings = lightingSettings;
            RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.92f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1.0f;
            RenderSettings.reflectionBounces = 2;
            RenderSettings.fog = false;

            GameObject root = new GameObject("LookDev_Lighting");

            // Single Authoritative Warm Golden Afternoon Key Sun (1 Directional Shadow Caster, 0 Local Shadow Casters)
            GameObject sunGo = new GameObject("Sun_GoldenAfternoon_Key");
            sunGo.transform.SetParent(root.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(30f, 58f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.color = new Color(1.000f, 0.886f, 0.722f); // #FFE2B8 warm golden afternoon sunlight
            sun.intensity = 3.00f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.58f;
            sun.shadowBias = 0.025f;
            sun.shadowNormalBias = 0.18f; // Tight 10x scale shadow grounding without peter-panning
            RenderSettings.sun = sun;
        }

        private static Volume BuildGlobalPostVolume(VolumeProfile profile)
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

        private static UnityEngine.Camera BuildMainCamera()
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 1.88f, -3.85f);
            camGo.transform.LookAt(new Vector3(0f, 1.15f, 0f), Vector3.up);

            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.Skybox; // Real sunlit Poly Haven HDRI Skybox!
            cam.backgroundColor = new Color(0.55f, 0.72f, 0.90f, 1f);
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

        private static void BuildLookDevStage(
            Material matWarmOak,
            Material matPlaster,
            Material matFabric,
            Material matToyWood,
            Material matCeramic,
            Material matBrass)
        {
            GameObject stageRoot = new GameObject("LookDev_Stage");

            // 1. Calibrated Honey-Oak Floor Platform (top flush at Y = 0.000, unstretched world-space oak planks!)
            GameObject floor = CreateStaticBox(
                "Stage_WarmOak_Floor", stageRoot.transform,
                new Vector3(0f, -0.25f, 10f), new Vector3(26f, 0.50f, 52f),
                matWarmOak, addCollider: true);
            SeamSurfaceTag floorSurface = floor.AddComponent<SeamSurfaceTag>();
            SerializedObject surfSo = new SerializedObject(floorSurface);
            surfSo.FindProperty("surfaceKind").enumValueIndex = (int)SeamSurfaceKind.Wood;
            surfSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. West Wall with Real Architectural Window Cutout & Mullions (casts warm sunlit window patches!)
            GameObject windowWall = new GameObject("Stage_WindowWall_West");
            windowWall.transform.SetParent(stageRoot.transform, false);
            CreateStaticBox("Wall_West_SillLower", windowWall.transform, new Vector3(-6.8f, 0.80f, 3.0f), new Vector3(0.45f, 1.60f, 22f), matPlaster, true);
            CreateStaticBox("Wall_West_HeaderUpper", windowWall.transform, new Vector3(-6.8f, 8.80f, 3.0f), new Vector3(0.45f, 2.40f, 22f), matPlaster, true);
            CreateStaticBox("Wall_West_PillarSouth", windowWall.transform, new Vector3(-6.8f, 4.60f, -6.1f), new Vector3(0.45f, 6.00f, 3.8f), matPlaster, true);
            CreateStaticBox("Wall_West_PillarNorth", windowWall.transform, new Vector3(-6.8f, 4.60f, 9.1f), new Vector3(0.45f, 6.00f, 9.8f), matPlaster, true);

            CreateStaticBox("Window_SillLedge", windowWall.transform, new Vector3(-6.52f, 1.64f, 0.0f), new Vector3(0.68f, 0.14f, 8.6f), matToyWood, true);
            CreateStaticBox("Window_TopFrame", windowWall.transform, new Vector3(-6.68f, 7.56f, 0.0f), new Vector3(0.32f, 0.16f, 8.5f), matToyWood, false);
            CreateStaticBox("Window_Mullion_V1", windowWall.transform, new Vector3(-6.70f, 4.60f, -1.4f), new Vector3(0.18f, 5.95f, 0.18f), matToyWood, false);
            CreateStaticBox("Window_Mullion_V2", windowWall.transform, new Vector3(-6.70f, 4.60f, 1.4f), new Vector3(0.18f, 5.95f, 0.18f), matToyWood, false);
            CreateStaticBox("Window_Mullion_H1", windowWall.transform, new Vector3(-6.70f, 4.60f, 0.0f), new Vector3(0.18f, 0.18f, 8.4f), matToyWood, false);
            CreateStaticBox("Wall_West_Baseboard", windowWall.transform, new Vector3(-6.54f, 0.24f, 3.0f), new Vector3(0.08f, 0.48f, 22f), matToyWood, false);

            // 3. North Corner Backdrop Wall with Wide Sky-Facing Archway (shows sunlit HDRI sky + clouds & distant DoF!)
            GameObject northWall = new GameObject("Stage_BackdropCorner_North");
            northWall.transform.SetParent(stageRoot.transform, false);
            CreateStaticBox("Wall_North_LeftCorner", northWall.transform, new Vector3(-3.2f, 4.8f, 9.6f), new Vector3(7.2f, 9.6f, 0.45f), matPlaster, true);
            CreateStaticBox("Wall_North_LeftBaseboard", northWall.transform, new Vector3(-3.2f, 0.24f, 9.34f), new Vector3(7.2f, 0.48f, 0.08f), matToyWood, false);
            CreateStaticBox("Wall_North_RightPier", northWall.transform, new Vector3(10.0f, 4.8f, 9.6f), new Vector3(5.2f, 9.6f, 0.45f), matPlaster, true);
            CreateStaticBox("Wall_North_RightBaseboard", northWall.transform, new Vector3(10.0f, 0.24f, 9.34f), new Vector3(5.2f, 0.48f, 0.08f), matToyWood, false);

            // 4. Four Film-Grade PBR Calibration Stations: Satin Wood, Plush Cloth, Glossy Ceramic, Brushed Brass!
            GameObject calRoot = new GameObject("Material_Calibration_Stations");
            calRoot.transform.SetParent(stageRoot.transform, false);

            CreateCalibrationStation("Cal_01_SatinWood",       calRoot.transform, new Vector3(-3.55f, 0f, 3.65f), matToyWood,  matPlaster);
            CreateCalibrationStation("Cal_02_PlushCloth",      calRoot.transform, new Vector3(-1.35f, 0f, 4.45f), matFabric,   matPlaster);
            CreateCalibrationStation("Cal_03_GlossyCeramic",   calRoot.transform, new Vector3( 1.45f, 0f, 4.45f), matCeramic,  matToyWood);
            CreateCalibrationStation("Cal_04_BrushedBrass",    calRoot.transform, new Vector3( 3.65f, 0f, 3.65f), matBrass,    matPlaster);

            // 5. Open Distant Miniature Depth-of-Field Reference Columns & Blocks (framed cleanly against the real HDRI sky!)
            GameObject dofRoot = new GameObject("DepthOfField_FarBackdrop");
            dofRoot.transform.SetParent(stageRoot.transform, false);
            CreateStaticBox("Far_Pillar_Left",  dofRoot.transform, new Vector3(1.5f, 2.4f, 21.0f), new Vector3(1.0f, 4.8f, 1.0f), matPlaster, true);
            CreateStaticBox("Far_Pillar_Right", dofRoot.transform, new Vector3(6.2f, 2.8f, 24.5f), new Vector3(1.0f, 5.6f, 1.0f), matPlaster, true);
            CreateStaticBox("Far_ToyBlock_A",   dofRoot.transform, new Vector3(3.4f, 0.85f, 22.8f), new Vector3(1.7f, 1.7f, 1.7f), matToyWood, true);
            CreateStaticBox("Far_BrassCube_B",  dofRoot.transform, new Vector3(4.8f, 0.65f, 27.0f), new Vector3(1.3f, 1.3f, 1.3f), matBrass, true);
            // Low garden parapet wall flush across the far edge of the oak deck
            CreateStaticBox("Far_LowParapet",   dofRoot.transform, new Vector3(0.0f, 0.45f, 35.5f), new Vector3(26f, 0.90f, 0.5f), matPlaster, true);
        }

        private static void BuildSunlitDustMotes(Material matDustMote)
        {
            GameObject go = new GameObject("VFX_SunlitDustMotes");
            go.transform.position = new Vector3(-0.6f, 2.1f, 1.6f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 10.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.036f, 0.078f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.94f, 0.78f, 0.62f),
                new Color(1.00f, 0.98f, 0.88f, 0.85f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            main.playOnAwake = true;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 8.0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(6.8f, 3.2f, 5.4f);

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.025f, 0.035f);
            vel.z = new ParticleSystem.MinMaxCurve(0.01f, 0.06f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.06f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.22f),
                    new GradientAlphaKey(0.85f, 0.78f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                if (matDustMote != null) psr.sharedMaterial = matDustMote;
            }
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

            CreateStaticBox("Plinth", group.transform, new Vector3(0f, 0.30f, 0f), new Vector3(1.05f, 0.60f, 1.05f), plinthMat, true);

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "SampleSphere";
            sphere.transform.SetParent(group.transform, false);
            sphere.transform.localPosition = new Vector3(0f, 1.02f, 0f);
            sphere.transform.localScale = Vector3.one * 0.84f;
            sphere.GetComponent<Renderer>().sharedMaterial = sampleMat;
            GameObjectUtility.SetStaticEditorFlags(sphere, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);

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

            // Dense 3D LightProbeGroup capturing warm oak floor bounce right under the doll's chin + cool sky shadows!
            GameObject lpgGo = new GameObject("LookDev_LightProbeGroup");
            lpgGo.transform.SetParent(probesRoot.transform, false);
            LightProbeGroup lpg = lpgGo.AddComponent<LightProbeGroup>();
            List<Vector3> pts = new List<Vector3>();
            float[] xs = { -5.5f, -3.2f, -1.2f, 0.0f, 1.4f, 3.4f, 5.6f };
            float[] zs = { -3.5f, -1.2f, 0.3f, 2.0f, 4.2f, 6.8f, 8.6f };
            float[] ys = { 0.28f, 0.95f, 1.65f, 3.40f };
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

            // Box-projected baked ReflectionProbe sampling the REAL sunlit Poly Haven HDRI Skybox!
            GameObject rpGo = new GameObject("LookDev_ReflectionProbe");
            rpGo.transform.SetParent(probesRoot.transform, false);
            rpGo.transform.position = new Vector3(0.0f, 2.2f, 2.0f);
            ReflectionProbe rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.boxProjection = true;
            rp.size = new Vector3(18f, 9f, 20f);
            rp.resolution = 256;
            rp.hdr = true;
            rp.intensity = 1.0f;
            rp.clearFlags = ReflectionProbeClearFlags.Skybox;
        }

        private static void PlaceSampleSocketPrefabs()
        {
            GameObject root = new GameObject("ERD_Socket_Samples");
            (string prefabName, string id, Vector3 pos)[] samples =
            {
                ("PF_Socket_StitchPoint",  "lookdev.stitch.sample",    new Vector3(7.6f, 0.0f, -5.0f)),
                ("PF_Socket_QuietPerch",   "lookdev.perch.sample",     new Vector3(7.6f, 0.0f,  0.0f)),
                ("PF_Socket_Workshop",     "lookdev.workshop.sample",  new Vector3(7.6f, 0.0f,  2.8f)),
                ("PF_Socket_LivingBase",   "lookdev.base.sample",      new Vector3(11.5f, 0.0f, -2.5f)),
                ("PF_Socket_Sidequest",    "lookdev.sidequest.sample", new Vector3(7.6f, 0.0f,  6.2f)),
                ("PF_Socket_ZoneExit",     "lookdev.exit.sample",      new Vector3(11.5f, 0.0f,  4.0f)),
                ("PF_Socket_PlayArena",    "lookdev.rally.sample",     new Vector3(0.0f, 0.0f, 16.0f)),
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
        // Shared Authoritative Player + Cinemachine + LookDev Helper (Phase 4R-2+)
        // =====================================================================
        internal static GameObject SpawnAuthoritativePlayerRig(
            Vector3 spawnPos,
            Quaternion spawnRot,
            Transform mainCameraTransform,
            Volume globalVolume,
            out SeamDynamicDofFocus dynamicDof,
            out SeamCameraRigController camRig)
        {
            dynamicDof = null;
            camRig = null;

            InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            InputActionReference lookActionRef = FindInputActionReference(InputActionsPath, "Player", "Look");
            GameObject dollModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DollFbxPath);
            Avatar dollAvatar = SeamkeepHumanoidAnimBinder.LoadAvatarFromAsset(DollFbxPath);
            RuntimeAnimatorController dollControllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);
            SeamMovementConfig movementConfig = AssetDatabase.LoadAssetAtPath<SeamMovementConfig>(MovementConfigPath);

            if (dollModelAsset == null || dollAvatar == null || dollControllerAsset == null || movementConfig == null)
            {
                Debug.LogError("[Seamkeep LookDev] Missing authoritative doll/config assets for SpawnAuthoritativePlayerRig.");
                return null;
            }

            GameObject playerRoot = BuildPlayerSeamDoll(
                dollModelAsset,
                dollAvatar,
                dollControllerAsset,
                movementConfig,
                inputActions,
                mainCameraTransform,
                out Transform cameraTarget,
                out SeamInputReader inputReader,
                out SeamDollController dollController);

            playerRoot.transform.SetPositionAndRotation(
                new Vector3(spawnPos.x, spawnPos.y + movementConfig.SkinWidth, spawnPos.z),
                spawnRot);

            UnityEngine.Camera mainCam = mainCameraTransform != null ? mainCameraTransform.GetComponent<UnityEngine.Camera>() : null;
            if (mainCam != null)
            {
                dynamicDof = mainCam.GetComponent<SeamDynamicDofFocus>() ?? mainCam.gameObject.AddComponent<SeamDynamicDofFocus>();
                dynamicDof.ConfigureReferences(mainCam, playerRoot.transform, globalVolume);
                dynamicDof.SetQualityMode(SeamDofQualityMode.SoftGaussian);
                EditorUtility.SetDirty(dynamicDof);
            }

            CinemachineInputAxisController axisCtrl = BuildCinemachineRig(
                cameraTarget,
                lookActionRef,
                movementConfig,
                inputReader,
                dollController,
                out camRig);
            WireCameraController(inputReader, axisCtrl, dollController, camRig);
            return playerRoot;
        }

        internal static UnityEngine.Camera SpawnAuthoritativeMainCamera(Vector3 pos, Vector3 lookAt)
        {
            UnityEngine.Camera cam = BuildMainCamera();
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
            return cam;
        }

        internal static Volume SpawnAuthoritativeGlobalPostVolume()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(LookDevProfilePath);
            return BuildGlobalPostVolume(profile);
        }

        internal static void SpawnAuthoritativeDustMotes(Vector3 worldPos, Vector3 boxScale)
        {
            Material matDustMote = AssetDatabase.LoadAssetAtPath<Material>(DustMoteMaterialPath);
            BuildSunlitDustMotes(matDustMote);
            GameObject go = GameObject.Find("VFX_SunlitDustMotes");
            if (go != null)
            {
                go.transform.position = worldPos;
                ParticleSystem ps = go.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    ParticleSystem.ShapeModule shape = ps.shape;
                    shape.scale = boxScale;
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

            SeamInteractionSensor interactionSensor = playerRoot.AddComponent<SeamInteractionSensor>();
            SerializedObject sensorSo = new SerializedObject(interactionSensor);
            sensorSo.FindProperty("inputReader").objectReferenceValue = inputReader;
            sensorSo.ApplyModifiedPropertiesWithoutUndo();

            SeamDollSoulFX soulFx = playerRoot.AddComponent<SeamDollSoulFX>();
            SerializedObject soulSo = new SerializedObject(soulFx);
            soulSo.FindProperty("controller").objectReferenceValue = controller;
            soulSo.FindProperty("eyeLeftBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Eye_L");
            soulSo.FindProperty("eyeRightBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Eye_R");
            soulSo.FindProperty("scarfBone1").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Scarf_01");
            soulSo.FindProperty("scarfBone2").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Scarf_02");
            soulSo.FindProperty("pomPomBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "PomPom");
            soulSo.ApplyModifiedPropertiesWithoutUndo();

            SeamDollHeadLook headLook = playerRoot.AddComponent<SeamDollHeadLook>();
            SerializedObject headLookSo = new SerializedObject(headLook);
            headLookSo.FindProperty("controller").objectReferenceValue = controller;
            headLookSo.FindProperty("animatorBridge").objectReferenceValue = bridge;
            headLookSo.FindProperty("headBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Head");
            headLookSo.FindProperty("neckBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Neck");
            headLookSo.ApplyModifiedPropertiesWithoutUndo();

            SeamDollSecondaryMotion secondaryMotion = playerRoot.AddComponent<SeamDollSecondaryMotion>();
            SerializedObject secSo = new SerializedObject(secondaryMotion);
            secSo.FindProperty("controller").objectReferenceValue = controller;
            secSo.FindProperty("scarfLeftBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "ScarfTail_L");
            secSo.FindProperty("scarfRightBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "ScarfTail_R");
            secSo.FindProperty("beaniePomBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Beanie_Pom");
            secSo.ApplyModifiedPropertiesWithoutUndo();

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
            so.FindProperty("jumpPuffClip").objectReferenceValue = LoadSfx("SFX_Doll_JumpPuff");
            so.FindProperty("landThumpClip").objectReferenceValue = LoadSfx("SFX_Doll_LandThump");
            so.FindProperty("ledgeRustleClip").objectReferenceValue = LoadSfx("SFX_Doll_LedgeRustle");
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
        // Live PlayMode Verification Render Capture (Step 5: Macro + Wide Stage)
        // =====================================================================
        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (EditorPrefs.GetBool(PrefCaptureUiPending, false))
                {
                    EditorPrefs.DeleteKey(PrefCaptureUiPending);
                    BeginUiCapture();
                }
                else if (EditorPrefs.GetBool(PrefCapturePending, false))
                {
                    EditorPrefs.DeleteKey(PrefCapturePending);
                    BeginCapture();
                }
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                _captureActive = false;
                _captureUiMode = false;
                EditorApplication.update -= TickCapture;
            }
        }

        private static void BeginCapture()
        {
            _captureActive = true;
            _captureUiMode = false;
            _captureTimer = 0f;
            _captureStep = 0;
            EditorApplication.update += TickCapture;
        }

        private static void BeginUiCapture()
        {
            _captureActive = true;
            _captureUiMode = true;
            _captureTimer = 0f;
            _captureStep = 0;
            _captureWaitFrames = 0;
            string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
            Directory.CreateDirectory(qaDir);
            _captureUiOutPath = Path.Combine(qaDir, "phase4r15b_clean_ui_lookdev.png");
            if (File.Exists(_captureUiOutPath)) File.Delete(_captureUiOutPath);
            Application.runInBackground = true;
            EditorApplication.update += TickCapture;
        }

        private static void TickCapture()
        {
            if (!_captureActive || !EditorApplication.isPlaying) return;
            _captureTimer += Mathf.Min(Time.deltaTime, 0.05f);

            if (_captureUiMode)
            {
                TickCleanUiCapture();
                return;
            }

            // Wait 0.50s so Idle animation & dust motes settle naturally out of bind pose
            if (_captureStep == 0 && _captureTimer >= 0.50f)
            {
                _captureStep = 1;
                CapturePhase4R15ARenders();
                _captureActive = false;
                EditorApplication.update -= TickCapture;
                EditorApplication.isPlaying = false;
            }
        }

        private static void TickCleanUiCapture()
        {
            if (_captureStep == 0 && _captureTimer >= 0.35f)
            {
                // Move doll gently beside the real QuietPerch socket (with calibration stage & HDRI sky behind her!)
                SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
                SeamQuietPerchSocket perch = UnityEngine.Object.FindFirstObjectByType<SeamQuietPerchSocket>();
                SeamCameraRigController camRig = UnityEngine.Object.FindFirstObjectByType<SeamCameraRigController>();
                SeamInteractionSensor sensor = UnityEngine.Object.FindFirstObjectByType<SeamInteractionSensor>();
                SeamHudController hud = SeamHudController.EnsureCreated();

                if (doll != null && perch != null)
                {
                    // Place perch cleanly near foreground stage temporarily (PlayMode-only, never modifies scene on disk!)
                    perch.transform.position = new Vector3(0.45f, 0.0f, 0.55f);
                    Physics.SyncTransforms();
                    doll.TeleportTo(new Vector3(-0.35f, 0.03f, 0.25f), Quaternion.Euler(0f, 45f, 0f));
                    if (camRig != null) camRig.SetOrbitalYaw(14f);
                    Physics.SyncTransforms();

                    if (sensor != null) sensor.ForceRefreshFocus();
                    if (hud != null)
                    {
                        hud.SetControlsHintVisible(true);
                        hud.SnapVisualStateNow();
                        Canvas.ForceUpdateCanvases();
                    }
                }

                _captureStep = 1;
                _captureWaitFrames = 0;
                return;
            }

            if (_captureStep == 1)
            {
                _captureWaitFrames++;
                // Wait 4 rendered frames so Cinemachine + SoftGaussian DoF + Canvas layout settle completely
                if (_captureWaitFrames >= 4)
                {
                    SeamHudController hud = SeamHudController.Instance;
                    if (hud != null)
                    {
                        hud.SnapVisualStateNow();
                        Canvas.ForceUpdateCanvases();
                        Vector2 ctrlSize = hud.ControlsPillRect != null ? hud.ControlsPillRect.rect.size : Vector2.zero;
                        Vector2 promptSize = hud.PromptCardRect != null ? hud.PromptCardRect.rect.size : Vector2.zero;
                        Debug.Log($"[Seamkeep LookDev] Live UI Layout Check: ControlsPill={ctrlSize.x:F0}x{ctrlSize.y:F0}, InteractionPrompt={promptSize.x:F0}x{promptSize.y:F0}, PromptVisible={hud.IsInteractionPromptVisible}");
                    }

                    ScreenCapture.CaptureScreenshot(_captureUiOutPath, 2);
                    _captureStep = 2;
                    _captureWaitFrames = 0;
                }
                return;
            }

            if (_captureStep == 2)
            {
                _captureWaitFrames++;
                bool fileReady = File.Exists(_captureUiOutPath) && new FileInfo(_captureUiOutPath).Length > 1024;
                if ((fileReady && _captureWaitFrames >= 3) || _captureWaitFrames >= 45)
                {
                    Debug.Log($"[Seamkeep LookDev] Captured live PlayMode Diegetic UI render: '{_captureUiOutPath}' (exists={File.Exists(_captureUiOutPath)}).");
                    _captureActive = false;
                    _captureUiMode = false;
                    EditorApplication.update -= TickCapture;
                    EditorApplication.isPlaying = false;
                }
            }
        }

        private static void CapturePhase4R15ARenders()
        {
            SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
            if (doll == null)
            {
                Debug.LogError("[Seamkeep LookDev] Capture aborted: Player_SeamDoll not found.");
                return;
            }

            SeamDynamicDofFocus dynamicDof = UnityEngine.Object.FindFirstObjectByType<SeamDynamicDofFocus>();
            Vector3 dp = doll.transform.position;
            Vector3 fwd = doll.transform.forward;
            Vector3 right = doll.transform.right;

            GameObject camGo = new GameObject("__Seamkeep_LookDevCaptureCam");
            camGo.hideFlags = HideFlags.DontSave;
            UnityEngine.Camera capCam = camGo.AddComponent<UnityEngine.Camera>();
            capCam.enabled = false;
            capCam.cameraType = CameraType.Game;
            capCam.clearFlags = CameraClearFlags.Skybox;
            capCam.backgroundColor = new Color(0.55f, 0.72f, 0.90f, 1f);
            capCam.cullingMask = ~0;
            capCam.nearClipPlane = 0.05f;
            capCam.farClipPlane = 200f;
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

                // Render 1: Brutally honest tight macro of SK_SeamDoll face, beanie edge, button eyes, chin & back spool!
                Vector3 faceFocus = new Vector3(dp.x, dp.y + 1.02f, dp.z);
                Vector3 frontCamPos = faceFocus + fwd * 1.18f - right * 0.28f + Vector3.up * 0.08f;
                Vector3 backFocus = new Vector3(dp.x, dp.y + 0.94f, dp.z);
                Vector3 backCamPos = backFocus - fwd * 1.32f + right * 0.42f + Vector3.up * 0.14f;

                Color32[] leftPanel = RenderPixels(capCam, frontCamPos, faceFocus, 32f, 800, 900, dynamicDof);
                Color32[] rightPanel = RenderPixels(capCam, backCamPos, backFocus, 34f, 800, 900, dynamicDof);
                string macroPath = Path.Combine(qaDir, "phase4r15a_doll_face_macro.png");
                WriteSideBySidePng(leftPanel, rightPanel, 800, 900, macroPath);

                // Render 2: Wide LookDev Stage shot showing real sunlit HDRI sky, warm key vs cool shadow, spotless plaster,
                // calibrated oak planks, 4 calibration stations (Oak, Plush, Glossy Ceramic, Brushed Brass), dust motes & DoF!
                Vector3 wideCamPos = new Vector3(-0.15f, 1.95f, -4.55f);
                Vector3 wideTarget = new Vector3(0.45f, 1.25f, 4.20f);
                string stagePath = Path.Combine(qaDir, "phase4r15a_lookdev_stage.png");
                RenderSinglePng(capCam, wideCamPos, wideTarget, 44f, 1600, 900, stagePath, dynamicDof);

                Debug.Log($"[Seamkeep LookDev] Captured Phase 4R-1.5A PlayMode renders: '{macroPath}' & '{stagePath}'.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static Color32[] RenderPixels(
            UnityEngine.Camera cam,
            Vector3 pos,
            Vector3 lookAt,
            float fov,
            int w,
            int h,
            SeamDynamicDofFocus dynamicDof)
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
                // Keep SK_SeamDoll razor-sharp for every macro & wide verification render!
                if (dynamicDof != null) dynamicDof.SnapFocusNow(cam);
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

        private static void RenderSinglePng(
            UnityEngine.Camera cam,
            Vector3 pos,
            Vector3 lookAt,
            float fov,
            int w,
            int h,
            string path,
            SeamDynamicDofFocus dynamicDof)
        {
            Color32[] pixels = RenderPixels(cam, pos, lookAt, fov, w, h, dynamicDof);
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
