using System;
using System.Collections.Generic;
using System.IO;
using Seamkeep.Core;
using Seamkeep.Gameplay;
using Seamkeep.Player;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Seamkeep.Editor
{
    /// <summary>
    /// Deliverable 3 — Single-click SEAMKEEP Sprint 1 Movement Gym Builder & QA Orchestrator.
    /// Configures SK_SeamDoll.fbx (Generic rig + 8 clips + warm matte URP materials), generates
    /// AC_SeamDoll.controller (1D BlendTree + clean states), assembles Gym_MovementTest.unity
    /// with Scale-10x platforming courses, Cinemachine 3 rig, and ACES/Bloom/SMAA studio visuals,
    /// then runs SeamkeepSprint1QA automatically.
    /// </summary>
    public static class SeamkeepSprint1GymBuilder
    {
        private const string MenuPath = "Tools/Seamkeep/Sprint 1 - Build Movement Gym & Run QA";

        private const string SeamkeepRoot = "Assets/_Project/Seamkeep";
        private const string CharactersFolder = SeamkeepRoot + "/Art/Characters";
        private const string MaterialsFolder = SeamkeepRoot + "/Art/Materials";
        private const string DollMaterialsFolder = MaterialsFolder + "/SeamDoll";
        private const string StudioMaterialsFolder = MaterialsFolder + "/Studio";
        private const string SettingsFolder = SeamkeepRoot + "/Settings";
        private const string ScenesFolder = SeamkeepRoot + "/Scenes";

        private const string DollFbxPath = SeamkeepSprint1QA.DollFbxPath;
        private const string AnimatorControllerPath = SeamkeepSprint1QA.AnimatorControllerPath;
        private const string GymScenePath = SeamkeepSprint1QA.GymScenePath;
        private const string MovementConfigPath = SettingsFolder + "/SeamMovementConfig_Default.asset";
        private const string PostProfilePath = SettingsFolder + "/Gym_PostProcessProfile.asset";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        private readonly struct MatteMaterialSpec
        {
            public readonly string Name;
            public readonly Color BaseColor;
            public readonly float Smoothness;
            public readonly float Metallic;

            public MatteMaterialSpec(string name, Color baseColor, float smoothness, float metallic = 0f)
            {
                Name = name;
                BaseColor = baseColor;
                Smoothness = smoothness;
                Metallic = metallic;
            }
        }

        private static readonly MatteMaterialSpec[] DollMaterialSpecs =
        {
            new MatteMaterialSpec("Mat_SeamDoll_Linen",      new Color(0.91f, 0.84f, 0.72f), 0.12f),
            new MatteMaterialSpec("Mat_SeamDoll_Denim",      new Color(0.17f, 0.30f, 0.50f), 0.14f),
            new MatteMaterialSpec("Mat_SeamDoll_Terracotta", new Color(0.80f, 0.31f, 0.20f), 0.12f),
            new MatteMaterialSpec("Mat_SeamDoll_Cream",      new Color(0.96f, 0.92f, 0.82f), 0.14f),
            new MatteMaterialSpec("Mat_SeamDoll_Blush",      new Color(0.89f, 0.49f, 0.43f), 0.08f),
            new MatteMaterialSpec("Mat_SeamDoll_ButtonEye",  new Color(0.05f, 0.04f, 0.04f), 0.86f, 0.05f),
            new MatteMaterialSpec("Mat_SeamDoll_Booties",    new Color(0.28f, 0.16f, 0.11f), 0.20f),
            new MatteMaterialSpec("Mat_SeamDoll_Wood",       new Color(0.58f, 0.36f, 0.18f), 0.44f),
            new MatteMaterialSpec("Mat_SeamDoll_Thread",     new Color(0.96f, 0.85f, 0.50f), 0.26f),
        };

        [MenuItem(MenuPath, false, 10)]
        public static void BuildMovementGymAndRunQA()
        {
            List<string> buildErrors = new List<string>();
            List<string> buildWarnings = new List<string>();

            void HandleLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    buildErrors.Add($"[{type}] {condition}");
                }
                else if (type == LogType.Warning)
                {
                    buildWarnings.Add($"[Warning] {condition}");
                }
            }

            Application.logMessageReceived += HandleLog;
            try
            {
                EnsureFolder(CharactersFolder);
                EnsureFolder(DollMaterialsFolder);
                EnsureFolder(StudioMaterialsFolder);
                EnsureFolder(SettingsFolder);
                EnsureFolder(ScenesFolder);

                // Phase 1: Prepare persistent Humanoid rig, CC0 clips, AnimatorController & materials BEFORE NewScene
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                EnsureDollMaterials();
                AssetDatabase.SaveAssets();
                ConfigureDollHumanoidAndCc0Clips();
                EnsureMovementConfig();
                EnsureGymPostProcessProfile();
                EnsureStudioMaterials();
                AssetDatabase.SaveAssets();

                // Phase 2: Create fresh clean-slate scene FIRST, then load all persistent assets AFTER NewScene
                // (prevents Resources.UnloadUnusedAssets inside NewScene from nulling out serialized references!).
                Scene gymScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
                InputActionReference lookActionRef = FindInputActionReference(InputActionsPath, "Player", "Look");
                GameObject dollModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DollFbxPath);
                Avatar dollAvatar = SeamkeepHumanoidAnimBinder.LoadAvatarFromAsset(DollFbxPath);
                RuntimeAnimatorController dollControllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);
                SeamMovementConfig movementConfig = AssetDatabase.LoadAssetAtPath<SeamMovementConfig>(MovementConfigPath);
                VolumeProfile postProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);

                if (inputActions == null || dollModelAsset == null || dollAvatar == null || !dollAvatar.isValid || !dollAvatar.isHuman || dollControllerAsset == null || movementConfig == null)
                {
                    Debug.LogError(
                        $"[Seamkeep Builder] Missing or invalid required Humanoid asset after NewScene! " +
                        $"Input={inputActions != null}, DollFBX={dollModelAsset != null}, HumanAvatar={dollAvatar != null && dollAvatar.isValid && dollAvatar.isHuman}, AC={dollControllerAsset != null}, Config={movementConfig != null}");
                    return;
                }

                Dictionary<string, Material> studioMats = LoadStudioMaterials();

                ConfigureStudioLightingAndSky();
                BuildGlobalPostProcessVolume(postProfile);
                Camera mainCam = BuildMainCamera();
                BuildMovementGymEnvironment(studioMats);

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

                Physics.SyncTransforms();

                bool saved = EditorSceneManager.SaveScene(gymScene, GymScenePath);
                if (!saved)
                {
                    Debug.LogError($"[Seamkeep Builder] Failed to save scene to '{GymScenePath}'.");
                }

                Selection.activeGameObject = playerRoot;
            }
            finally
            {
                Application.logMessageReceived -= HandleLog;
            }

            // Phase 3: Run Automated Movement & Grounding Self-QA + Capture 3 crisp 1280x720 renders
            SeamkeepSprint1QA.RunFullSelfQA(buildErrors, buildWarnings);
        }

        // =====================================================================
        // 1 & 2. Humanoid T-Pose Rig, 13 CC0 Clips & Foot-IK AnimatorController
        // =====================================================================
        private static void ConfigureDollHumanoidAndCc0Clips()
        {
            List<string> dollMatNames = new List<string>(DollMaterialSpecs.Length);
            for (int i = 0; i < DollMaterialSpecs.Length; i++)
            {
                dollMatNames.Add(DollMaterialSpecs[i].Name);
            }

            SeamkeepHumanoidAnimBinder.ConfigureDollHumanoidFbx(DollFbxPath, DollMaterialsFolder, dollMatNames);
            Dictionary<string, AnimationClip> cc0Clips = SeamkeepHumanoidAnimBinder.ConfigureAndLoadCc0HumanoidClips();
            SeamkeepHumanoidAnimBinder.BuildHumanoidAnimatorController(AnimatorControllerPath, cc0Clips);
        }

        // =====================================================================
        // 3. Config, Post-Processing Profile & Warm Matte Studio Materials
        // =====================================================================
        private static void EnsureMovementConfig()
        {
            SeamMovementConfig existing = AssetDatabase.LoadAssetAtPath<SeamMovementConfig>(MovementConfigPath);
            if (existing == null)
            {
                SeamMovementConfig created = ScriptableObject.CreateInstance<SeamMovementConfig>();
                AssetDatabase.CreateAsset(created, MovementConfigPath);
                existing = created;
            }

            // Ensure calibrated defaults stay in sync (Walk 2.10, Run 4.65, Crouch 1.25, Push 0.65 w/ standoff & brace-in)
            SerializedObject so = new SerializedObject(existing);
            so.FindProperty("walkSpeed").floatValue = 2.10f;
            so.FindProperty("runSpeed").floatValue = 4.65f;
            so.FindProperty("crouchSpeed").floatValue = 1.25f;
            so.FindProperty("brakeEntrySpeedThreshold").floatValue = 3.65f;
            so.FindProperty("pushSpeed").floatValue = 0.78f;
            so.FindProperty("pushGraceDuration").floatValue = 0.14f;
            so.FindProperty("pushProbeDistance").floatValue = 0.64f;
            so.FindProperty("pushStandoffDistance").floatValue = 0.505f;
            so.FindProperty("pushBraceInDuration").floatValue = 0.16f;
            so.FindProperty("pushDriveRampDuration").floatValue = 0.10f;
            so.FindProperty("pushPalmSurfaceOffset").floatValue = 0.042f;
            so.FindProperty("mouseLookSensitivityX").floatValue = 0.34f;
            so.FindProperty("mouseLookSensitivityY").floatValue = 0.24f;
            so.FindProperty("gamepadLookSpeedX").floatValue = 185.0f;
            so.FindProperty("gamepadLookSpeedY").floatValue = 125.0f;
            so.FindProperty("cameraBaseRadius").floatValue = 3.85f;
            so.FindProperty("cameraRunRadiusBoost").floatValue = 0.30f;
            so.FindProperty("cameraBaseFov").floatValue = 52.0f;
            so.FindProperty("cameraRunFovBoost").floatValue = 2.0f;
            so.FindProperty("cameraBreathSmoothSpeed").floatValue = 4.5f;
            so.FindProperty("cameraShoulderOffsetX").floatValue = 0.0f;
            so.FindProperty("controllerHeight").floatValue = 1.40f;
            so.FindProperty("crouchHeight").floatValue = 0.88f;
            so.FindProperty("crouchStepOffset").floatValue = 0.10f;
            so.FindProperty("standingCameraTargetHeight").floatValue = 1.15f;
            so.FindProperty("crouchCameraTargetHeight").floatValue = 0.74f;
            so.FindProperty("toggleCrouch").boolValue = false;
            so.FindProperty("controllerRadius").floatValue = 0.25f;
            so.FindProperty("skinWidth").floatValue = 0.03f;
            so.FindProperty("stepOffset").floatValue = 0.46f;
            so.FindProperty("ledgeApproachDuration").floatValue = 0.08f;
            so.FindProperty("ledgeClimbDuration").floatValue = 0.80f;
            so.FindProperty("ledgeClimbStandoff").floatValue = 0.22f;
            so.FindProperty("ledgeHandEdgeInset").floatValue = 0.025f;
            so.FindProperty("ledgeHandSurfaceOffset").floatValue = 0.032f;
            so.FindProperty("ledgeFootWallOffset").floatValue = 0.055f;
            so.FindProperty("ledgeFootTopOffset").floatValue = 0.055f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(existing);
        }

        private static void EnsureGymPostProcessProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProfilePath);
            }

            for (int i = profile.components.Count - 1; i >= 0; i--)
            {
                if (profile.components[i] == null) profile.components.RemoveAt(i);
            }

            Tonemapping tonemap = GetOrAddGymOverride<Tonemapping>(profile);
            tonemap.active = true;
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.ACES;

            Bloom bloom = GetOrAddGymOverride<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.08f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.26f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

            ColorAdjustments colorAdj = GetOrAddGymOverride<ColorAdjustments>(profile);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.08f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 7f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 6f;

            Vignette vignette = GetOrAddGymOverride<Vignette>(profile);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.14f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;

            EditorUtility.SetDirty(profile);
        }

        private static T GetOrAddGymOverride<T>(VolumeProfile profile) where T : VolumeComponent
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

        private static void EnsureDollMaterials()
        {
            for (int i = 0; i < DollMaterialSpecs.Length; i++)
            {
                MatteMaterialSpec s = DollMaterialSpecs[i];
                CreateOrUpdateUrpLitMaterial(DollMaterialsFolder, s.Name, s.BaseColor, s.Smoothness, s.Metallic);
            }
        }

        private static readonly MatteMaterialSpec[] StudioMaterialSpecs =
        {
            new MatteMaterialSpec("Mat_Studio_Floor",           new Color(0.87f, 0.83f, 0.75f), 0.14f),
            new MatteMaterialSpec("Mat_Studio_FloorTrim",       new Color(0.79f, 0.74f, 0.64f), 0.12f),
            new MatteMaterialSpec("Mat_Studio_Step",            new Color(0.83f, 0.71f, 0.56f), 0.18f),
            new MatteMaterialSpec("Mat_Studio_BookSage",        new Color(0.41f, 0.54f, 0.46f), 0.14f),
            new MatteMaterialSpec("Mat_Studio_BookTerracotta",  new Color(0.73f, 0.41f, 0.31f), 0.14f),
            new MatteMaterialSpec("Mat_Studio_BookIndigo",      new Color(0.32f, 0.43f, 0.56f), 0.14f),
            new MatteMaterialSpec("Mat_Studio_BookPages",       new Color(0.94f, 0.90f, 0.82f), 0.08f),
            new MatteMaterialSpec("Mat_Studio_Ramp",            new Color(0.79f, 0.69f, 0.56f), 0.15f),
            new MatteMaterialSpec("Mat_Studio_GapPad",          new Color(0.60f, 0.68f, 0.72f), 0.16f),
            new MatteMaterialSpec("Mat_Studio_Beam",            new Color(0.67f, 0.48f, 0.30f), 0.20f),
            new MatteMaterialSpec("Mat_Studio_PushBox",         new Color(0.84f, 0.59f, 0.25f), 0.20f),
            new MatteMaterialSpec("Mat_Studio_TargetZone",      new Color(0.54f, 0.72f, 0.56f), 0.10f),
            new MatteMaterialSpec("Mat_Studio_Backdrop",        new Color(0.92f, 0.89f, 0.83f), 0.08f),
        };

        private static void EnsureStudioMaterials()
        {
            for (int i = 0; i < StudioMaterialSpecs.Length; i++)
            {
                MatteMaterialSpec s = StudioMaterialSpecs[i];
                CreateOrUpdateUrpLitMaterial(StudioMaterialsFolder, s.Name, s.BaseColor, s.Smoothness, s.Metallic);
            }
        }

        private static Dictionary<string, Material> LoadStudioMaterials()
        {
            Dictionary<string, Material> map = new Dictionary<string, Material>(StringComparer.Ordinal);
            for (int i = 0; i < StudioMaterialSpecs.Length; i++)
            {
                string name = StudioMaterialSpecs[i].Name;
                map[name] = AssetDatabase.LoadAssetAtPath<Material>($"{StudioMaterialsFolder}/{name}.mat");
            }

            return map;
        }

        private static Material CreateOrUpdateUrpLitMaterial(
            string folder,
            string matName,
            Color baseColor,
            float smoothness,
            float metallic)
        {
            string path = $"{folder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[Seamkeep Builder] Could not find shader 'Universal Render Pipeline/Lit'.");
                return null;
            }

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
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_SpecularHighlights", smoothness > 0.35f ? 1f : 0.4f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // 4. Studio Lighting, Post-Processing Volume & Camera
        // =====================================================================
        private static void ConfigureStudioLightingAndSky()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.84f, 0.88f, 0.94f);
            RenderSettings.ambientEquatorColor = new Color(0.84f, 0.79f, 0.71f);
            RenderSettings.ambientGroundColor = new Color(0.68f, 0.61f, 0.52f);
            RenderSettings.fog = false;

            GameObject lightingRoot = new GameObject("Studio_Lighting");

            // Warm key sunlight
            GameObject keyGo = new GameObject("Sun_WarmKeyLight");
            keyGo.transform.SetParent(lightingRoot.transform, false);
            keyGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
            Light key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1.00f, 0.95f, 0.86f);
            key.intensity = 1.75f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.72f;
            key.shadowBias = 0.03f;
            key.shadowNormalBias = 0.25f;
            RenderSettings.sun = key;

            // Soft sky fill light (no shadows, lifts underside shadows gently)
            GameObject fillGo = new GameObject("Sky_SoftFillLight");
            fillGo.transform.SetParent(lightingRoot.transform, false);
            fillGo.transform.rotation = Quaternion.Euler(26f, 142f, 0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.84f, 0.90f, 0.98f);
            fill.intensity = 0.38f;
            fill.shadows = LightShadows.None;
        }

        private static void BuildGlobalPostProcessVolume(VolumeProfile profile)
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
            camGo.transform.position = new Vector3(0.0f, 1.88f, -3.85f);
            camGo.transform.LookAt(new Vector3(0.0f, 1.15f, 0f), Vector3.up);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.89f, 0.91f, 0.94f, 1f);
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 250f;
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
        // 5. Player Rig Assembly & Cinemachine 3 Orbital Follow Camera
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
            // Strict idempotency: purge any pre-existing Player_SeamDoll, stray SK_SeamDoll rigs,
            // or leaked non-preview HideAndDontSave clones before spawning the single authoritative player doll!
            SeamkeepMCPDiagnostics.PurgeExistingDollsAndLeakedClones();

            GameObject playerRoot = new GameObject("Player_SeamDoll");
            playerRoot.tag = "Player";
            // Place root at Y = +skinWidth so Visual (local Y = -skinWidth) keeps soles flush at exact Y = 0.000
            // in BOTH Edit Mode and Play Mode (zero frame-1 snap, zero floating!).
            playerRoot.transform.position = new Vector3(0f, movementConfig.SkinWidth, 0f);
            playerRoot.transform.rotation = Quaternion.identity;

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

            GameObject dollInstance = PrefabUtility.InstantiatePrefab(dollModelAsset) as GameObject;
            if (dollInstance == null)
            {
                dollInstance = UnityEngine.Object.Instantiate(dollModelAsset);
            }

            dollInstance.name = "SK_SeamDoll";
            dollInstance.transform.SetParent(visualRoot.transform, false);
            dollInstance.transform.localPosition = Vector3.zero;
            dollInstance.transform.localRotation = Quaternion.identity;
            dollInstance.transform.localScale = Vector3.one;

            // Bind Humanoid Avatar + AC_SeamDoll.controller (Foot IK enabled on grounded states, Root Motion off)
            Animator animator = dollInstance.GetComponent<Animator>();
            if (animator == null)
            {
                animator = dollInstance.AddComponent<Animator>();
            }
            animator.avatar = dollAvatar;
            animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            SkinnedMeshRenderer smr = dollInstance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                smr.updateWhenOffscreen = true;
            }

            // Camera tracking anchor dead-center horizontally at cozy intimate shoulder height (1.15 UU)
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

            SeamDollAnimatorIKRelay ikRelay = dollInstance.GetComponent<SeamDollAnimatorIKRelay>();
            if (ikRelay == null)
            {
                ikRelay = dollInstance.AddComponent<SeamDollAnimatorIKRelay>();
            }
            ikRelay.Bind(bridge);

            SeamInteractionSensor interactionSensor = playerRoot.AddComponent<SeamInteractionSensor>();
            SerializedObject sensorSo = new SerializedObject(interactionSensor);
            sensorSo.FindProperty("inputReader").objectReferenceValue = inputReader;
            sensorSo.ApplyModifiedPropertiesWithoutUndo();

            // Doll Soul Pack: button-eye blink, velocity/jump cloth & pom-pom springs, and pre-allocated dust puffs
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
            secSo.FindProperty("scarfBone1").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Scarf_01");
            secSo.FindProperty("scarfBone2").objectReferenceValue = FindChildRecursive(dollInstance.transform, "Scarf_02");
            secSo.FindProperty("pomPomBone").objectReferenceValue = FindChildRecursive(dollInstance.transform, "PomPom");
            secSo.ApplyModifiedPropertiesWithoutUndo();

            return playerRoot;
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
            emission.enabled = false; // Emitted strictly on demand via ps.Emit(count) (0 GC!)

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
                Material dustMat = AssetDatabase.LoadAssetAtPath<Material>($"{StudioMaterialsFolder}/Mat_Studio_Floor.mat");
                if (dustMat != null)
                {
                    psr.sharedMaterial = dustMat;
                }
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
            out SeamCameraRigController rigController)
        {
            GameObject rigGo = new GameObject("CM_SeamkeepCamera");
            rigGo.transform.position = new Vector3(0.0f, 1.88f, -3.85f);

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
            vcam.Lens.FarClipPlane = 250f;

            // Strictly dead-center horizontal framing (X = 0) for balanced 3D platforming!
            Vector3 initialParallelOffset = Vector3.zero;

            CinemachineOrbitalFollow orbital = rigGo.AddComponent<CinemachineOrbitalFollow>();
            orbital.TargetOffset = initialParallelOffset;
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
                Value = 0f,
                Center = 0f,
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
            // Parallel shoulder offset (matching OrbitalFollow.TargetOffset) with ZERO ScreenPosition.x yaw skew!
            composer.TargetOffset = initialParallelOffset;
            composer.Damping = new Vector2(0.02f, 0.02f);
            ScreenComposerSettings cozyComp = ScreenComposerSettings.Default;
            cozyComp.ScreenPosition = new Vector2(0.0f, 0.04f);
            composer.Composition = cozyComp;

            CinemachineDeoccluder deoccluder = rigGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = ~0;
            deoccluder.IgnoreTag = "Player";
            deoccluder.TransparentLayers = 0;
            deoccluder.MinimumDistanceFromTarget = 0.5f;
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
                Damping = 0.25f,
                DampingWhenOccluded = 0.10f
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

        // =====================================================================
        // 6. Spacious 60x60 Warm Studio Playground & Scale-10x Movement Courses
        // =====================================================================
        private static void BuildMovementGymEnvironment(Dictionary<string, Material> mats)
        {
            GameObject envRoot = new GameObject("Gym_Environment");

            // 60x60 studio floor (top flush at exact Y = 0.000)
            CreateBox("Studio_Floor_60x60", envRoot.transform, new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1.0f, 60f), mats["Mat_Studio_Floor"]);

            // Subtle non-colliding floor lane guide strips so speed & stride calibration read crisply!
            GameObject guides = new GameObject("Floor_ScaleGuides");
            guides.transform.SetParent(envRoot.transform, false);
            for (int z = -20; z <= 25; z += 5)
            {
                CreateVisualStrip($"GridLine_Z_{z}", guides.transform, new Vector3(0f, 0.002f, z), new Vector3(56f, 0.004f, 0.08f), mats["Mat_Studio_FloorTrim"]);
            }
            for (int x = -25; x <= 25; x += 5)
            {
                CreateVisualStrip($"GridLine_X_{x}", guides.transform, new Vector3(x, 0.002f, 0f), new Vector3(0.08f, 0.004f, 56f), mats["Mat_Studio_FloorTrim"]);
            }

            // Gentle low perimeter studio curbs (60x60 boundary)
            GameObject perimeter = new GameObject("Studio_Perimeter");
            perimeter.transform.SetParent(envRoot.transform, false);
            CreateBox("Curb_North", perimeter.transform, new Vector3(0f, 0.35f, 30.25f), new Vector3(61f, 0.70f, 0.5f), mats["Mat_Studio_Backdrop"]);
            CreateBox("Curb_South", perimeter.transform, new Vector3(0f, 0.35f, -30.25f), new Vector3(61f, 0.70f, 0.5f), mats["Mat_Studio_Backdrop"]);
            CreateBox("Curb_East", perimeter.transform, new Vector3(30.25f, 0.35f, 0f), new Vector3(0.5f, 0.70f, 60f), mats["Mat_Studio_Backdrop"]);
            CreateBox("Curb_West", perimeter.transform, new Vector3(-30.25f, 0.35f, 0f), new Vector3(0.5f, 0.70f, 60f), mats["Mat_Studio_Backdrop"]);

            // -----------------------------------------------------------------
            // COURSE 1: Low Steps (0.40u stairs w/ clean flat approach runway + side 0.25u curb + 0.80u Low-Hop Block)
            // -----------------------------------------------------------------
            GameObject stepsRoot = new GameObject("Course_LowSteps");
            stepsRoot.transform.SetParent(envRoot.transform, false);
            // Place 0.25u test curb cleanly beside the staircase so the base of the 0.40u stairs opens onto flat Y=0 floor!
            CreateBox("Step_AutoCurb_025", stepsRoot.transform, new Vector3(-12.2f, 0.125f, 7.6f), new Vector3(2.8f, 0.25f, 2.2f), mats["Mat_Studio_Step"]);
            for (int s = 1; s <= 4; s++)
            {
                float h = s * 0.40f;
                CreateBox($"Step_{s:00}_{h:F1}u", stepsRoot.transform, new Vector3(-8.5f, h * 0.5f, 6.2f + s * 1.4f), new Vector3(3.4f, h, 1.4f), mats["Mat_Studio_Step"]);
            }
            CreateBox("Steps_TopLanding", stepsRoot.transform, new Vector3(-8.5f, 0.80f, 13.6f), new Vector3(3.4f, 1.60f, 3.0f), mats["Mat_Studio_Step"]);

            // Dedicated Tier 2 Agile Low-Hop Block (0.80u tall, right beside stairs & 1.40u book stack!)
            CreateBox("LowHop_Block_080", stepsRoot.transform, new Vector3(-3.6f, 0.40f, 10.6f), new Vector3(2.8f, 0.80f, 2.6f), mats["Mat_Studio_Step"]);

            // -----------------------------------------------------------------
            // COURSE 2: Climbable Book-Stack Ledges (1.40u, 2.00u, 2.50u)
            // -----------------------------------------------------------------
            GameObject ledgesRoot = new GameObject("Course_BookStackLedges");
            ledgesRoot.transform.SetParent(envRoot.transform, false);

            BuildBookStackLedge(
                "Ledge_BookStack_140",
                ledgesRoot.transform,
                new Vector3(3.2f, 0f, 7.6f),
                width: 3.0f,
                depth: 2.6f,
                totalHeight: 1.40f,
                bookCount: 3,
                coverMat: mats["Mat_Studio_BookSage"],
                pagesMat: mats["Mat_Studio_BookPages"]);

            BuildBookStackLedge(
                "Ledge_BookStack_200",
                ledgesRoot.transform,
                new Vector3(7.4f, 0f, 7.6f),
                width: 3.0f,
                depth: 2.6f,
                totalHeight: 2.00f,
                bookCount: 4,
                coverMat: mats["Mat_Studio_BookTerracotta"],
                pagesMat: mats["Mat_Studio_BookPages"]);

            BuildBookStackLedge(
                "Ledge_BookStack_250",
                ledgesRoot.transform,
                new Vector3(11.6f, 0f, 7.6f),
                width: 3.0f,
                depth: 2.6f,
                totalHeight: 2.50f,
                bookCount: 5,
                coverMat: mats["Mat_Studio_BookIndigo"],
                pagesMat: mats["Mat_Studio_BookPages"]);

            // Low-clearance blocked overhang test beside the 1.4u stack (0.8u clearance: capsule check MUST reject climbing into it!)
            BuildBookStackLedge(
                "Ledge_BlockedCeilingTest",
                ledgesRoot.transform,
                new Vector3(3.2f, 0f, 12.2f),
                width: 2.6f,
                depth: 2.2f,
                totalHeight: 1.40f,
                bookCount: 3,
                coverMat: mats["Mat_Studio_BookIndigo"],
                pagesMat: mats["Mat_Studio_BookPages"]);
            CreateBox("CeilingBlocker_Low", ledgesRoot.transform, new Vector3(3.2f, 2.45f, 12.2f), new Vector3(2.8f, 0.50f, 2.4f), mats["Mat_Studio_Backdrop"]);

            // -----------------------------------------------------------------
            // COURSE 3: Gentle Ramps (15 deg & 25 deg)
            // -----------------------------------------------------------------
            GameObject rampsRoot = new GameObject("Course_Ramps");
            rampsRoot.transform.SetParent(envRoot.transform, false);
            BuildRampWithLanding("Ramp_15deg", rampsRoot.transform, new Vector3(-15.5f, 0f, 5.0f), angleDeg: 15f, targetHeight: 2.0f, width: 3.4f, mats["Mat_Studio_Ramp"]);
            BuildRampWithLanding("Ramp_25deg", rampsRoot.transform, new Vector3(-20.2f, 0f, 5.0f), angleDeg: 25f, targetHeight: 2.4f, width: 3.4f, mats["Mat_Studio_Ramp"]);

            // -----------------------------------------------------------------
            // COURSE 4: Calibrated Gap Jumps (2.2u, 3.5u, 4.8u for RunSpeed = 6.25 UU/s)
            // -----------------------------------------------------------------
            GameObject gapsRoot = new GameObject("Course_GapJumps");
            gapsRoot.transform.SetParent(envRoot.transform, false);
            float padH = 1.20f;
            float gx = 18.0f;

            // Approach ramp seamlessly meeting Gap Pad A front edge at z = -5.0 (no coplanar overlap)
            BuildRampWithLanding("Gap_ApproachRamp", gapsRoot.transform, new Vector3(gx, 0f, -8.693f), angleDeg: 18f, targetHeight: padH, width: 3.4f, mats["Mat_Studio_Ramp"], addLanding: false);

            // Pad A: z = [-5.0 .. -1.0] (length 4.0)
            CreateBox("Gap_Pad_A", gapsRoot.transform, new Vector3(gx, padH * 0.5f, -3.0f), new Vector3(3.8f, padH, 4.0f), mats["Mat_Studio_GapPad"]);
            // Gap 1 = 2.2u -> Pad B starts at z = +1.2, length 3.6 (center z = +3.0, ends +4.8)
            CreateBox("Gap_Pad_B_After22", gapsRoot.transform, new Vector3(gx, padH * 0.5f, 3.0f), new Vector3(3.8f, padH, 3.6f), mats["Mat_Studio_GapPad"]);
            // Gap 2 = 3.5u -> Pad C starts at z = +8.3, length 3.8 (center z = +10.2, ends +12.1)
            CreateBox("Gap_Pad_C_After35", gapsRoot.transform, new Vector3(gx, padH * 0.5f, 10.2f), new Vector3(3.8f, padH, 3.8f), mats["Mat_Studio_GapPad"]);
            // Gap 3 = 4.8u -> Pad D Victory starts at z = +16.9, length 4.6 (center z = +19.2)
            CreateBox("Gap_Pad_D_After48", gapsRoot.transform, new Vector3(gx, padH * 0.5f, 19.2f), new Vector3(4.4f, padH, 4.6f), mats["Mat_Studio_BookSage"]);

            // -----------------------------------------------------------------
            // COURSE 5: Narrow Balance Beam (0.65u wide, 8.0u span)
            // -----------------------------------------------------------------
            GameObject beamRoot = new GameObject("Course_BalanceBeam");
            beamRoot.transform.SetParent(envRoot.transform, false);
            CreateBox("Beam_StartPedestal", beamRoot.transform, new Vector3(-2.0f, 0.60f, 15.5f), new Vector3(2.8f, 1.20f, 2.8f), mats["Mat_Studio_Step"]);
            CreateBox("Beam_Span_065w", beamRoot.transform, new Vector3(-2.0f, 1.05f, 20.9f), new Vector3(0.65f, 0.30f, 8.0f), mats["Mat_Studio_Beam"]);
            CreateBox("Beam_EndPedestal", beamRoot.transform, new Vector3(-2.0f, 0.60f, 26.3f), new Vector3(2.8f, 1.20f, 2.8f), mats["Mat_Studio_Step"]);

            // -----------------------------------------------------------------
            // COURSE 6: Pushable Wooden Block & Target Floor Pad
            // -----------------------------------------------------------------
            GameObject pushRoot = new GameObject("Course_PushBlock");
            pushRoot.transform.SetParent(envRoot.transform, false);

            GameObject pushBox = CreateBox(
                "Pushable_WoodenBlock",
                pushRoot.transform,
                new Vector3(-3.6f, 0.55f, 3.4f),
                new Vector3(1.10f, 1.10f, 1.10f),
                mats["Mat_Studio_PushBox"]);

            Rigidbody rb = pushBox.AddComponent<Rigidbody>();
            rb.mass = 2.5f;
            rb.linearDamping = 1.2f;
            rb.angularDamping = 4.0f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            PushableProp pushComp = pushBox.AddComponent<PushableProp>();
            SerializedObject pushSo = new SerializedObject(pushComp);
            pushSo.FindProperty("resistance").floatValue = 1.0f;
            pushSo.FindProperty("maxHorizontalSpeed").floatValue = 1.85f;
            pushSo.FindProperty("allowLedgeClimb").boolValue = false;
            pushSo.ApplyModifiedPropertiesWithoutUndo();

            CreateVisualStrip(
                "Push_TargetZonePad",
                pushRoot.transform,
                new Vector3(-3.6f, 0.004f, 7.6f),
                new Vector3(1.55f, 0.008f, 1.55f),
                mats["Mat_Studio_TargetZone"]);

            // -----------------------------------------------------------------
            // COURSE 7: Low Under-Bed Crawl Tunnel (1.08 UU clear height — blocked standing 1.40u, passable crouched 0.92u!)
            // -----------------------------------------------------------------
            GameObject tunnelRoot = new GameObject("Course_UnderBedTunnel");
            tunnelRoot.transform.SetParent(envRoot.transform, false);
            // Spans Z = -10.0 .. -5.0 (5.0 UU long), centered at X = -3.6, clear width 3.4 UU, roof underside at exact Y = 1.08 UU!
            // Side rails terminate cleanly at Y = 1.08 UU directly underneath the roof slab (zero coplanar z-fighting).
            CreateBox("Tunnel_SideRail_West", tunnelRoot.transform, new Vector3(-5.55f, 0.54f, -7.5f), new Vector3(0.50f, 1.08f, 5.0f), mats["Mat_Studio_Beam"]);
            CreateBox("Tunnel_SideRail_East", tunnelRoot.transform, new Vector3(-1.65f, 0.54f, -7.5f), new Vector3(0.50f, 1.08f, 5.0f), mats["Mat_Studio_Beam"]);
            CreateBox("Tunnel_LowRoof_108", tunnelRoot.transform, new Vector3(-3.60f, 1.33f, -7.5f), new Vector3(4.40f, 0.50f, 5.0f), mats["Mat_Studio_BookIndigo"]);
            CreateVisualStrip("Tunnel_FloorGuide", tunnelRoot.transform, new Vector3(-3.60f, 0.003f, -7.5f), new Vector3(2.40f, 0.006f, 6.2f), mats["Mat_Studio_FloorTrim"]);
        }

        private static void BuildBookStackLedge(
            string name,
            Transform parent,
            Vector3 basePos,
            float width,
            float depth,
            float totalHeight,
            int bookCount,
            Material coverMat,
            Material pagesMat)
        {
            GameObject stackRoot = new GameObject(name);
            stackRoot.transform.SetParent(parent, false);
            stackRoot.transform.position = basePos;

            // Single clean BoxCollider matching exact outer stack dimensions so Ledge Grab & Climb rays read crisp normals!
            BoxCollider col = stackRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, totalHeight * 0.5f, 0f);
            col.size = new Vector3(width, totalHeight, depth);

            // Stylized stacked books visual children (no extra internal colliders)
            float bookH = totalHeight / bookCount;
            float coverThick = Mathf.Clamp(bookH * 0.14f, 0.04f, 0.07f);
            for (int i = 0; i < bookCount; i++)
            {
                float yBase = i * bookH;
                float slightYaw = (i % 2 == 0 ? 1f : -1f) * 1.4f;
                GameObject bookGo = new GameObject($"Book_{i + 1:00}");
                bookGo.transform.SetParent(stackRoot.transform, false);
                bookGo.transform.localPosition = new Vector3(0f, yBase, 0f);
                bookGo.transform.localRotation = Quaternion.Euler(0f, slightYaw, 0f);

                // Bottom cover
                CreateVisualBox("Cover_Bottom", bookGo.transform, new Vector3(0f, coverThick * 0.5f, 0f), new Vector3(width, coverThick, depth), coverMat);
                // Top cover
                CreateVisualBox("Cover_Top", bookGo.transform, new Vector3(0f, bookH - coverThick * 0.5f, 0f), new Vector3(width, coverThick, depth), coverMat);
                // Ivory pages block recessed slightly from edges
                float pagesH = Mathf.Max(0.05f, bookH - coverThick * 2f);
                CreateVisualBox("Pages", bookGo.transform, new Vector3(0.04f, bookH * 0.5f, 0f), new Vector3(width - 0.14f, pagesH, depth - 0.12f), pagesMat);
                // Colored spine on -X side
                CreateVisualBox("Spine", bookGo.transform, new Vector3(-width * 0.5f + 0.06f, bookH * 0.5f, 0f), new Vector3(0.12f, bookH, depth), coverMat);
            }
        }

        private static void BuildRampWithLanding(
            string name,
            Transform parent,
            Vector3 startPos,
            float angleDeg,
            float targetHeight,
            float width,
            Material mat,
            bool addLanding = true)
        {
            GameObject rampRoot = new GameObject(name);
            rampRoot.transform.SetParent(parent, false);
            rampRoot.transform.position = startPos;

            float rad = angleDeg * Mathf.Deg2Rad;
            float horizRun = targetHeight / Mathf.Tan(rad);
            float slopeLen = targetHeight / Mathf.Sin(rad);
            float slabThick = 0.35f;

            // Position tilted slab so its top face begins right at local (0, 0, 0) and rises to (0, targetHeight, horizRun)
            Vector3 slopeNormal = new Vector3(0f, Mathf.Cos(rad), -Mathf.Sin(rad));
            Vector3 topMid = new Vector3(0f, targetHeight * 0.5f, horizRun * 0.5f);
            Vector3 slabCenter = topMid - slopeNormal * (slabThick * 0.5f);

            GameObject slope = CreateBox("Slope_Surface", rampRoot.transform, slabCenter, new Vector3(width, slabThick, slopeLen), mat);
            slope.transform.localRotation = Quaternion.Euler(-angleDeg, 0f, 0f);

            if (addLanding)
            {
                // Solid landing deck right at the top of the ramp
                float deckDepth = 2.6f;
                CreateBox("Top_Landing", rampRoot.transform, new Vector3(0f, targetHeight * 0.5f, horizRun + deckDepth * 0.5f), new Vector3(width, targetHeight, deckDepth), mat);
            }
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (mat != null && go.TryGetComponent(out Renderer r))
            {
                r.sharedMaterial = mat;
            }
            return go;
        }

        private static GameObject CreateVisualBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = CreateBox(name, parent, localPos, scale, mat);
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }
            return go;
        }

        private static GameObject CreateVisualStrip(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = CreateVisualBox(name, parent, localPos, scale, mat);
            if (go.TryGetComponent(out Renderer r))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private static InputActionReference FindInputActionReference(string assetPath, string mapName, string actionName)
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
            if (root == null)
            {
                return null;
            }

            Transform[] all = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].name, targetName, StringComparison.Ordinal))
                {
                    return all[i];
                }
            }

            return null;
        }

        private static void EnsureFolder(string folderPath)
        {
            string normalized = folderPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
            {
                return;
            }

            string[] parts = normalized.Split('/');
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
    }
}
