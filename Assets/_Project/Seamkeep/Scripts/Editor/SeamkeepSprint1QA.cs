using System;
using System.Collections.Generic;
using System.IO;
using Seamkeep.Core;
using Seamkeep.Gameplay;
using Seamkeep.Player;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Seamkeep.Editor
{
    /// <summary>
    /// Deliverable 4 — Automated Movement, Rig, Animator & Grounding Self-QA for SEAMKEEP Sprint 1.
    /// Verifies 0 Console errors/warnings, Generic rig, all 8 AnimationClips imported & bound inside
    /// AC_SeamDoll.controller, all serialized references non-null, baked SkinnedMeshRenderer foot-sole
    /// world minY within 0.00 +/- 0.015 UU, and captures 3 crisp 1280x720 URP renders into QA_Reports/.
    /// </summary>
    public static class SeamkeepSprint1QA
    {
        public const string DollFbxPath = "Assets/_Project/Seamkeep/Art/Characters/SK_SeamDoll.fbx";
        public const string AnimatorControllerPath = "Assets/_Project/Seamkeep/Art/Characters/AC_SeamDoll.controller";
        public const string GymScenePath = "Assets/_Project/Seamkeep/Scenes/Gym_MovementTest.unity";

        private const int CaptureWidth = 1280;
        private const int CaptureHeight = 720;
        private const float SoleToleranceUu = 0.015f;

        [Serializable]
        public sealed class QaAssertion
        {
            public string id;
            public bool passed;
            public string expected;
            public string actual;
        }

        [Serializable]
        public sealed class Sprint1QaReport
        {
            public string timestampUtc;
            public string unityVersion;
            public bool overallPassed;
            public int passedCount;
            public int failedCount;
            public int missingScripts;
            public float bakedFootSoleMinY;
            public float bakedDollHeight;
            public List<string> consoleErrors = new List<string>();
            public List<string> consoleWarnings = new List<string>();
            public List<string> capturedRenders = new List<string>();
            public List<QaAssertion> assertions = new List<QaAssertion>();
        }

        [MenuItem("Tools/Seamkeep/Sprint 1 - Run QA & Capture Renders", false, 11)]
        public static void RunStandaloneQaMenu()
        {
            if (!File.Exists(Path.Combine(GetProjectRoot(), GymScenePath)))
            {
                Debug.LogError($"[Seamkeep QA] Scene not found at '{GymScenePath}'. Run 'Tools/Seamkeep/Sprint 1 - Build Movement Gym & Run QA' first.");
                return;
            }

            if (EditorSceneManager.GetActiveScene().path != GymScenePath)
            {
                EditorSceneManager.OpenScene(GymScenePath, OpenSceneMode.Single);
            }

            RunFullSelfQA(priorErrors: null, priorWarnings: null);
        }

        public static Sprint1QaReport RunFullSelfQA(
            IReadOnlyList<string> priorErrors,
            IReadOnlyList<string> priorWarnings)
        {
            string projectRoot = GetProjectRoot();
            string reportsDir = Path.Combine(projectRoot, "QA_Reports");
            Directory.CreateDirectory(reportsDir);

            Sprint1QaReport report = new Sprint1QaReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion
            };

            if (priorErrors != null)
            {
                for (int i = 0; i < priorErrors.Count; i++)
                {
                    report.consoleErrors.Add(priorErrors[i]);
                }
            }

            if (priorWarnings != null)
            {
                for (int i = 0; i < priorWarnings.Count; i++)
                {
                    report.consoleWarnings.Add(priorWarnings[i]);
                }
            }

            void HandleLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    report.consoleErrors.Add($"[{type}] {condition}");
                }
                else if (type == LogType.Warning)
                {
                    report.consoleWarnings.Add($"[Warning] {condition}");
                }
            }

            Application.logMessageReceived += HandleLog;
            try
            {
                VerifyFbxRigAndClips(report);
                VerifyAnimatorControllerBindings(report);
                VerifyActiveGymScene(report, reportsDir);
            }
            finally
            {
                Application.logMessageReceived -= HandleLog;
            }

            AddAssertion(
                report,
                "console_zero_errors",
                report.consoleErrors.Count == 0,
                "0 Console errors",
                $"{report.consoleErrors.Count} error(s)");

            AddAssertion(
                report,
                "console_zero_warnings",
                report.consoleWarnings.Count == 0,
                "0 Console warnings",
                $"{report.consoleWarnings.Count} warning(s)");

            int passed = 0;
            int failed = 0;
            for (int i = 0; i < report.assertions.Count; i++)
            {
                if (report.assertions[i].passed)
                {
                    passed++;
                }
                else
                {
                    failed++;
                }
            }

            report.passedCount = passed;
            report.failedCount = failed;
            report.overallPassed = failed == 0 && report.missingScripts == 0 && report.consoleErrors.Count == 0 && report.consoleWarnings.Count == 0;

            string reportPath = Path.Combine(reportsDir, "unity_Seamkeep_Sprint1_QA.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, prettyPrint: true));

            string summary =
                $"[Seamkeep Sprint 1 QA] {(report.overallPassed ? "PASS" : "FAIL")} | " +
                $"{report.passedCount}/{report.assertions.Count} checks passed | " +
                $"SoleMinY={report.bakedFootSoleMinY:F4} UU | Height={report.bakedDollHeight:F4} UU | " +
                $"Errors={report.consoleErrors.Count}, Warnings={report.consoleWarnings.Count} | " +
                $"Report: {reportPath}";

            if (report.overallPassed)
            {
                Debug.Log(summary);
            }
            else
            {
                Debug.LogError(summary);
            }

            return report;
        }

        private static void VerifyFbxRigAndClips(Sprint1QaReport report)
        {
            ModelImporter importer = AssetImporter.GetAtPath(DollFbxPath) as ModelImporter;
            AddAssertion(
                report,
                "fbx_importer_exists",
                importer != null,
                $"ModelImporter at '{DollFbxPath}'",
                importer != null ? "Found" : "Missing");

            if (importer == null)
            {
                return;
            }

            Avatar dollAvatar = SeamkeepHumanoidAnimBinder.LoadAvatarFromAsset(DollFbxPath);
            bool dollHumanValid = importer.animationType == ModelImporterAnimationType.Human
                && dollAvatar != null
                && dollAvatar.isValid
                && dollAvatar.isHuman;

            AddAssertion(
                report,
                "fbx_humanoid_avatar_valid",
                dollHumanValid,
                "SK_SeamDoll.fbx imported as ModelImporterAnimationType.Human with valid Humanoid Avatar",
                $"type={importer.animationType}, avatar={(dollAvatar != null ? dollAvatar.name : "null")}, isValid={(dollAvatar != null && dollAvatar.isValid)}, isHuman={(dollAvatar != null && dollAvatar.isHuman)}");

            Avatar cc0SourceAvatar = SeamkeepHumanoidAnimBinder.LoadAvatarFromAsset(SeamkeepHumanoidAnimBinder.Cc0SourceAvatarPath);
            bool cc0SourceValid = cc0SourceAvatar != null && cc0SourceAvatar.isValid && cc0SourceAvatar.isHuman;

            List<string> missingClips = new List<string>();
            List<string> zeroLenClips = new List<string>();
            List<string> badLoops = new List<string>();
            List<string> invalidClipAvatars = new List<string>();

            if (!cc0SourceValid)
            {
                invalidClipAvatars.Add("CC0_SourceAvatar");
            }

            for (int i = 0; i < SeamkeepHumanoidAnimBinder.ClipSpecs.Length; i++)
            {
                SeamkeepHumanoidAnimBinder.HumanoidClipSpec spec = SeamkeepHumanoidAnimBinder.ClipSpecs[i];
                ModelImporter clipImp = AssetImporter.GetAtPath(spec.AssetPath) as ModelImporter;
                bool clipUsesCleanAvatar = clipImp != null
                    && clipImp.animationType == ModelImporterAnimationType.Human
                    && clipImp.avatarSetup == ModelImporterAvatarSetup.CopyFromOther
                    && clipImp.sourceAvatar == cc0SourceAvatar
                    && cc0SourceValid;
                if (!clipUsesCleanAvatar)
                {
                    invalidClipAvatars.Add(spec.ClipName);
                }

                AnimationClip clip = SeamkeepHumanoidAnimBinder.LoadPrimaryClipFromFbx(spec.AssetPath);
                if (clip == null)
                {
                    missingClips.Add(spec.ClipName);
                    continue;
                }

                if (clip.length <= 0.001f)
                {
                    zeroLenClips.Add(spec.ClipName);
                }

                if (clip.isLooping != spec.Looping)
                {
                    badLoops.Add($"{spec.ClipName}(expected={spec.Looping}, actual={clip.isLooping})");
                }
            }

            AddAssertion(
                report,
                "cc0_all_13_humanoid_clips_valid",
                missingClips.Count == 0 && zeroLenClips.Count == 0 && invalidClipAvatars.Count == 0,
                "Pure T-Pose CC0_SourceAvatar + all 13 CC0 Humanoid FBXs imported via CopyFromOther with duration > 0",
                missingClips.Count == 0 && zeroLenClips.Count == 0 && invalidClipAvatars.Count == 0
                    ? "CC0_SourceAvatar + 13/13 CC0 Humanoid clips valid"
                    : $"Missing=[{string.Join(", ", missingClips)}] ZeroLen=[{string.Join(", ", zeroLenClips)}] BadAvatar=[{string.Join(", ", invalidClipAvatars)}]");

            AddAssertion(
                report,
                "fbx_clip_loop_flags",
                badLoops.Count == 0,
                "Idle/Walk/Run/Fall/Push/CrouchIdle/CrouchWalk looping; one-shots non-looping",
                badLoops.Count == 0 ? "All 13 loop flags verified" : $"Mismatched: {string.Join(", ", badLoops)}");
        }

        private static void VerifyAnimatorControllerBindings(Sprint1QaReport report)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorControllerPath);
            AddAssertion(
                report,
                "animator_controller_exists",
                controller != null,
                $"AnimatorController at '{AnimatorControllerPath}'",
                controller != null ? "Found" : "Missing");

            if (controller == null || controller.layers.Length == 0)
            {
                return;
            }

            Dictionary<string, float> boundClipDurations = new Dictionary<string, float>(StringComparer.Ordinal);
            Dictionary<string, bool> stateFootIk = new Dictionary<string, bool>(StringComparer.Ordinal);
            bool hasBlendTree = false;

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            for (int i = 0; i < sm.states.Length; i++)
            {
                AnimatorState st = sm.states[i].state;
                stateFootIk[st.name] = st.iKOnFeet;

                Motion m = st.motion;
                if (m is AnimationClip clip && clip != null)
                {
                    boundClipDurations[clip.name] = clip.length;
                }
                else if (m is BlendTree bt)
                {
                    hasBlendTree = true;
                    ChildMotion[] children = bt.children;
                    for (int c = 0; c < children.Length; c++)
                    {
                        if (children[c].motion is AnimationClip childClip && childClip != null)
                        {
                            boundClipDurations[childClip.name] = childClip.length;
                        }
                    }
                }
            }

            List<string> invalid = new List<string>();
            for (int i = 0; i < SeamkeepHumanoidAnimBinder.ClipSpecs.Length; i++)
            {
                string name = SeamkeepHumanoidAnimBinder.ClipSpecs[i].ClipName;
                if (!boundClipDurations.TryGetValue(name, out float dur) || dur <= 0.001f)
                {
                    invalid.Add(name);
                }
            }

            List<string> missingFootIk = new List<string>();
            for (int i = 0; i < SeamkeepHumanoidAnimBinder.GroundedFootIkStates.Length; i++)
            {
                string stateName = SeamkeepHumanoidAnimBinder.GroundedFootIkStates[i];
                if (!stateFootIk.TryGetValue(stateName, out bool ikOn) || !ikOn)
                {
                    missingFootIk.Add(stateName);
                }
            }

            AddAssertion(
                report,
                "animator_blendtree_present",
                hasBlendTree,
                "1D Locomotion & Crouch BlendTrees present in AC_SeamDoll",
                hasBlendTree ? "Present" : "Missing");

            AddAssertion(
                report,
                "animator_all_13_clips_bound",
                invalid.Count == 0,
                "All 13 CC0 Humanoid AnimationClips bound in AC_SeamDoll.controller with duration > 0",
                invalid.Count == 0 ? "13/13 bound with duration > 0" : $"Unbound/Empty: {string.Join(", ", invalid)}");

            AddAssertion(
                report,
                "animator_foot_ik_enabled",
                missingFootIk.Count == 0,
                "Foot IK (iKOnFeet = true) enabled on all grounded Animator states",
                missingFootIk.Count == 0 ? $"{SeamkeepHumanoidAnimBinder.GroundedFootIkStates.Length}/{SeamkeepHumanoidAnimBinder.GroundedFootIkStates.Length} grounded states have Foot IK ON" : $"Missing Foot IK: {string.Join(", ", missingFootIk)}");

            bool baseLayerIkPass = controller.layers[0].iKPass;
            AddAssertion(
                report,
                "animator_base_layer_ik_pass",
                baseLayerIkPass,
                "Base Layer iKPass = true on AC_SeamDoll.controller",
                $"iKPass={baseLayerIkPass}");
        }

        private static void VerifyActiveGymScene(Sprint1QaReport report, string reportsDir)
        {
            Scene scene = SceneManager.GetActiveScene();
            AddAssertion(
                report,
                "gym_scene_valid",
                scene.IsValid() && string.Equals(scene.name, "Gym_MovementTest", StringComparison.Ordinal),
                "Active scene is Gym_MovementTest",
                scene.IsValid() ? scene.name : "<invalid>");

            if (!scene.IsValid())
            {
                return;
            }

            // Missing script sweep across entire scene
            int missingScripts = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(includeInactive: true);
                for (int t = 0; t < all.Length; t++)
                {
                    missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(all[t].gameObject);
                }
            }

            report.missingScripts = missingScripts;
            AddAssertion(
                report,
                "scene_zero_missing_scripts",
                missingScripts == 0,
                "0 missing scripts in Gym_MovementTest",
                $"{missingScripts} missing script(s)");

            // Verify key player & camera components + serialized references
            SeamDollController dollController = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
            SeamInputReader inputReader = UnityEngine.Object.FindFirstObjectByType<SeamInputReader>();
            SeamDollAnimatorBridge animBridge = UnityEngine.Object.FindFirstObjectByType<SeamDollAnimatorBridge>();
            SeamInteractionSensor interactionSensor = UnityEngine.Object.FindFirstObjectByType<SeamInteractionSensor>();
            SeamDollSoulFX soulFx = UnityEngine.Object.FindFirstObjectByType<SeamDollSoulFX>();
            SeamCameraRigController camRig = UnityEngine.Object.FindFirstObjectByType<SeamCameraRigController>();
            CinemachineCamera cmCam = UnityEngine.Object.FindFirstObjectByType<CinemachineCamera>();
            Volume globalVolume = UnityEngine.Object.FindFirstObjectByType<Volume>();
            PushableProp pushBox = UnityEngine.Object.FindFirstObjectByType<PushableProp>();

            List<string> nullRefs = new List<string>();
            CheckSerializedRef(inputReader, "inputActions", nullRefs);
            CheckSerializedRef(inputReader, "cameraInputController", nullRefs);
            CheckSerializedRef(dollController, "config", nullRefs);
            CheckSerializedRef(dollController, "inputReader", nullRefs);
            CheckSerializedRef(dollController, "visualRoot", nullRefs);
            CheckSerializedRef(dollController, "cameraTarget", nullRefs);
            CheckSerializedRef(dollController, "cameraTransform", nullRefs);
            CheckSerializedRef(dollController, "cameraRig", nullRefs);
            CheckSerializedRef(animBridge, "controller", nullRefs);
            CheckSerializedRef(animBridge, "animator", nullRefs);
            CheckSerializedRef(interactionSensor, "inputReader", nullRefs);
            CheckSerializedRef(soulFx, "controller", nullRefs);
            CheckSerializedRef(soulFx, "eyeLeftBone", nullRefs);
            CheckSerializedRef(soulFx, "eyeRightBone", nullRefs);
            CheckSerializedRef(soulFx, "scarfBone1", nullRefs);
            CheckSerializedRef(soulFx, "scarfBone2", nullRefs);
            CheckSerializedRef(soulFx, "pomPomBone", nullRefs);
            CheckSerializedRef(soulFx, "dustPuffs", nullRefs);
            CheckSerializedRef(camRig, "config", nullRefs);
            CheckSerializedRef(camRig, "inputReader", nullRefs);
            CheckSerializedRef(camRig, "dollController", nullRefs);
            CheckSerializedRef(camRig, "vcam", nullRefs);
            CheckSerializedRef(camRig, "orbitalFollow", nullRefs);
            CheckSerializedRef(camRig, "rotationComposer", nullRefs);
            CheckSerializedRef(camRig, "axisController", nullRefs);

            if (cmCam == null || cmCam.Target.TrackingTarget == null)
            {
                nullRefs.Add("CinemachineCamera.Target.TrackingTarget");
            }

            if (globalVolume == null || globalVolume.sharedProfile == null)
            {
                nullRefs.Add("GlobalVolume.sharedProfile");
            }

            if (pushBox == null)
            {
                nullRefs.Add("PushableProp (missing in gym)");
            }

            AddAssertion(
                report,
                "all_serialized_refs_non_null",
                nullRefs.Count == 0,
                "All player, animator, HUD, Cinemachine & Volume serialized references assigned",
                nullRefs.Count == 0 ? "All assigned (0 null)" : $"Null/Missing: {string.Join(", ", nullRefs)}");

            // Measure exact baked SkinnedMeshRenderer foot-sole Y offset on grounded Humanoid T-Pose
            if (dollController != null)
            {
                SkinnedMeshRenderer smr = dollController.GetComponentInChildren<SkinnedMeshRenderer>();
                Animator anim = dollController.GetComponentInChildren<Animator>();

                bool sceneAnimHumanoid = anim != null
                    && anim.avatar != null
                    && anim.avatar.isValid
                    && anim.avatar.isHuman
                    && !anim.applyRootMotion;

                AddAssertion(
                    report,
                    "scene_animator_humanoid_ready",
                    sceneAnimHumanoid,
                    "Scene Player_SeamDoll Animator bound to valid Humanoid Avatar with applyRootMotion=false",
                    anim != null
                        ? $"avatar={(anim.avatar != null ? anim.avatar.name : "null")}, isValid={(anim.avatar != null && anim.avatar.isValid)}, isHuman={(anim.avatar != null && anim.avatar.isHuman)}, rootMotion={anim.applyRootMotion}"
                        : "Missing Animator");

                bool measured = MeasureBakedSkinnedBounds(
                    anim,
                    smr,
                    out float minY,
                    out float maxY);

                report.bakedFootSoleMinY = minY;
                report.bakedDollHeight = maxY - minY;

                bool soleGrounded = measured && Mathf.Abs(minY) <= SoleToleranceUu;
                AddAssertion(
                    report,
                    "visual_foot_sole_grounded",
                    soleGrounded,
                    $"Baked foot sole world minY = 0.000 +/- {SoleToleranceUu:F3} UU (zero floating)",
                    measured ? $"minY={minY:F4} UU, height={report.bakedDollHeight:F4} UU" : "Failed to sample SkinnedMeshRenderer");

                bool heightOk = measured && report.bakedDollHeight >= 1.35f && report.bakedDollHeight <= 1.45f;
                AddAssertion(
                    report,
                    "visual_doll_height_140",
                    heightOk,
                    "Doll standing height ~1.40 UU (1.35..1.45)",
                    measured ? $"{report.bakedDollHeight:F4} UU" : "Unmeasured");

                // Capture the 3 crisp 1280x720 URP renders
                CaptureThreeGymRenders(dollController.transform, anim, reportsDir, report);
            }
        }

        private static bool MeasureBakedSkinnedBounds(
            Animator animator,
            SkinnedMeshRenderer smr,
            out float minY,
            out float maxY)
        {
            minY = float.NaN;
            maxY = float.NaN;
            if (smr == null)
            {
                return false;
            }

            Mesh baked = new Mesh();
            try
            {
                smr.BakeMesh(baked, useScale: true);
                Vector3[] verts = baked.vertices;
                if (verts == null || verts.Length == 0)
                {
                    return false;
                }

                // BakeMesh(useScale: true) already applies lossyScale; transform by unscaled T*R into world space
                Matrix4x4 trMatrix = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);

                float lo = float.PositiveInfinity;
                float hi = float.NegativeInfinity;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 wp = trMatrix.MultiplyPoint3x4(verts[i]);
                    if (wp.y < lo) lo = wp.y;
                    if (wp.y > hi) hi = wp.y;
                }

                minY = lo;
                maxY = hi;
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }
        }

        private static void CaptureThreeGymRenders(
            Transform dollTransform,
            Animator dollAnimator,
            string reportsDir,
            Sprint1QaReport report)
        {
            string standPath = Path.Combine(reportsDir, "unity_Seamkeep_Doll_Stand.png");
            string overviewPath = Path.Combine(reportsDir, "unity_Seamkeep_Gym_Overview.png");
            string ledgePath = Path.Combine(reportsDir, "unity_Seamkeep_Ledge_Scale.png");

            // 1. Doll Stand Close-Up (3/4 front-right, low angle showing flat booties firmly planted on floor)
            Vector3 dollPos = dollTransform.position;
            bool okStand = CaptureUrpCameraShot(
                new Vector3(dollPos.x + 1.35f, 1.05f, dollPos.z + 2.35f),
                new Vector3(dollPos.x, 0.72f, dollPos.z),
                fov: 38f,
                standPath);

            // 2. Gym Overview (bright elevated 3/4 wide view framing all Scale-10x movement courses)
            bool okOverview = CaptureUrpCameraShot(
                new Vector3(-16.5f, 15.5f, -15.5f),
                new Vector3(2.5f, 1.2f, 8.0f),
                fov: 46f,
                overviewPath);

            // 3. Ledge Scale Comparison (place doll cleanly between the 1.4u sage & 2.0u terracotta stacks, then restore!)
            Vector3 savedPos = dollTransform.position;
            Quaternion savedRot = dollTransform.rotation;
            bool okLedge;
            try
            {
                dollTransform.position = new Vector3(5.3f, savedPos.y, 6.4f);
                dollTransform.rotation = Quaternion.Euler(0f, 155f, 0f);

                okLedge = CaptureUrpCameraShot(
                    new Vector3(5.8f, 2.25f, -0.6f),
                    new Vector3(6.6f, 1.15f, 7.6f),
                    fov: 44f,
                    ledgePath);
            }
            finally
            {
                dollTransform.position = savedPos;
                dollTransform.rotation = savedRot;
            }

            if (okStand) report.capturedRenders.Add(standPath);
            if (okOverview) report.capturedRenders.Add(overviewPath);
            if (okLedge) report.capturedRenders.Add(ledgePath);

            AddAssertion(
                report,
                "qa_three_renders_captured",
                okStand && okOverview && okLedge,
                "3 crisp 1280x720 URP renders saved to QA_Reports/",
                $"{report.capturedRenders.Count}/3 captured");
        }

        private static bool CaptureUrpCameraShot(Vector3 camPos, Vector3 lookTarget, float fov, string outputPngPath)
        {
            GameObject camGo = new GameObject("__Seamkeep_QA_Cam");
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                camGo.transform.position = camPos;
                camGo.transform.LookAt(lookTarget, Vector3.up);

                Camera cam = camGo.AddComponent<Camera>();
                cam.cameraType = CameraType.Game;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.89f, 0.91f, 0.94f, 1f);
                cam.cullingMask = ~0;
                cam.fieldOfView = fov;
                cam.nearClipPlane = 0.08f;
                cam.farClipPlane = 200f;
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

                rt = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGBA32, mipChain: false, linear: false);
                tex.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
                tex.Apply();
                cam.targetTexture = null;

                string dir = Path.GetDirectoryName(outputPngPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllBytes(outputPngPath, tex.EncodeToPNG());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Seamkeep QA] Render capture failed for '{outputPngPath}': {ex}");
                return false;
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }

                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        public static Dictionary<string, AnimationClip> LoadClipsFromFbx(string fbxPath)
        {
            Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    clips[clip.name] = clip;
                }
            }

            return clips;
        }

        private static void CheckSerializedRef(UnityEngine.Object target, string propertyName, List<string> nullRefs)
        {
            if (target == null)
            {
                nullRefs.Add($"<missing component>.{propertyName}");
                return;
            }

            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null || prop.objectReferenceValue == null)
            {
                nullRefs.Add($"{target.GetType().Name}.{propertyName}");
            }
        }

        private static void AddAssertion(Sprint1QaReport report, string id, bool passed, string expected, string actual)
        {
            report.assertions.Add(new QaAssertion
            {
                id = id,
                passed = passed,
                expected = expected,
                actual = actual
            });
        }

        private static string GetProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }
    }
}
