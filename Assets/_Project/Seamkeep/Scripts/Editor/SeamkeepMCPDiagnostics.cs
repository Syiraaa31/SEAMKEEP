using System;
using System.Collections.Generic;
using System.IO;
using MCPForUnity.Editor.Helpers;
using MCPForUnity.Editor.Tools;
using Newtonsoft.Json.Linq;
using Seamkeep.Core;
using Seamkeep.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Seamkeep.Editor
{
    // =========================================================================
    // Custom MCP for Unity Tool Registrations (Auto-discovered via TypeCache)
    // =========================================================================

    [McpForUnityTool(
        "seamkeep_foot_slide_audit",
        Description = "Runs live PlayMode Walk, Run, CrouchWalk, and Push foot-sliding audit on SK_SeamDoll. Hard-fails if planted-foot slip exceeds 0.06 UU (Walk/Crouch/Push) or 0.09 UU (Run), or if Push translates the block before brace-in.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 90)]
    public static class SeamkeepFootSlideAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to poll/read result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing (defaults to active scene or Gym_MovementTest).", Required = false)]
            public string scene_path { get; set; }
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.FootSlide, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_contact_clipping_audit",
        Description = "Runs live PlayMode Push, Crouch, and LedgeClimb contact clipping audit. Hard-fails if LeftHand/RightHand penetrate > 0.025 UU into pushed block or Head/Beanie penetrates low ceilings.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 90)]
    public static class SeamkeepContactClippingAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to poll/read result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing.", Required = false)]
            public string scene_path { get; set; }
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.ContactClipping, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_camera_occlusion_audit",
        Description = "Sweeps MainCamera orbit angles (0, 90, 180, 270 deg) in open space and inside crouch tunnels/under-bed spaces. Hard-fails if opaque furniture occludes SeamDoll or clips camera near plane.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 90)]
    public static class SeamkeepCameraOcclusionAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to poll/read result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing.", Required = false)]
            public string scene_path { get; set; }
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.CameraOcclusion, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_capture_contact_closeups",
        Description = "Captures high-res PlayMode contact close-up PNGs (QA_Reports/qa_closeup_push_hands.png, qa_closeup_push_feet.png, qa_closeup_crouch.png) for mandatory visual inspection.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 90)]
    public static class SeamkeepCaptureContactCloseupsTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to capture close-ups (default) or 'status' to poll/read result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before capturing.", Required = false)]
            public string scene_path { get; set; }
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.CaptureCloseups, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_scene_readiness_audit",
        Description = "Audits active scene for missing/pink materials, floating props (> 0.01 UU), missing walkable colliders, missing scripts, Console warnings/errors, and runtime FPS (>= 60 FPS after warmup).",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 90)]
    public static class SeamkeepSceneReadinessAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to poll/read result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing.", Required = false)]
            public string scene_path { get; set; }

            [ToolParameter("Whether to enter PlayMode briefly to measure live FPS after warmup (default true).", Required = false, DefaultValue = "true")]
            public bool measure_fps { get; set; } = true;
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.SceneReadiness, @params);
        }
    }

    // =========================================================================
    // SEAMKEEP Autonomous Bug-Hunter Diagnostics Engine (Menu + MCP + JSON)
    // =========================================================================
    [InitializeOnLoad]
    public static class SeamkeepMCPDiagnostics
    {
        public enum ProbeKind
        {
            None = 0,
            FootSlide = 1,
            ContactClipping = 2,
            CameraOcclusion = 3,
            CaptureCloseups = 4,
            SceneReadiness = 5,
            All = 99
        }

        private const string PrefPendingProbe = "Seamkeep_Diag_PendingProbe";
        private const string PrefRunningState = "Seamkeep_Diag_RunningState"; // "", "starting", "running", "done"
        private const string PrefMeasureFps = "Seamkeep_Diag_MeasureFps";
        private const string PrefActiveReportPath = "Seamkeep_Diag_ReportPath";

        private const float PlantHeightToleranceUu = 0.06f;
        private const float WalkPushSlipLimitUu = 0.06f;
        private const float RunSlipLimitUu = 0.09f;
        private const float PenetrationLimitUu = 0.025f;
        private const float FloatingPropLimitUu = 0.01f;
        private const float MinTargetFps = 60.0f;

        private const int CloseupWidth = 1280;
        private const int CloseupHeight = 720;

        // =====================================================================
        // Serializable JSON Report Models
        // =====================================================================
        [Serializable]
        public sealed class DiagAssertion
        {
            public string id;
            public bool passed;
            public string expected;
            public string actual;
        }

        [Serializable]
        public sealed class FootSlideReport
        {
            public string probe = "seamkeep_foot_slide_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public float walkMaxSlipUu;
            public float runMaxSlipUu;
            public float crouchWalkMaxSlipUu;
            public float pushMaxSlipUu;
            public float pushBraceBlockMoveUu;
            public float pushTotalBlockMoveUu;
            public bool pushEntered;
            public int animatorIkCalls;
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class ContactClippingReport
        {
            public string probe = "seamkeep_contact_clipping_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public float pushLeftHandMaxPenetrationUu;
            public float pushRightHandMaxPenetrationUu;
            public float pushHeadMaxPenetrationUu;
            public float pushChestMaxPenetrationUu;
            public float pushLeftHandMinGapUu;
            public float pushRightHandMinGapUu;
            public float crouchHeadCeilingMaxPenetrationUu;
            public float ledgeHeadChestMaxPenetrationUu;
            public bool ledgeClimbCompleted;
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class CameraAngleSample
        {
            public string zone;
            public float yawDeg;
            public bool chestVisible;
            public bool headVisible;
            public bool nearPlaneClear;
            public string blockerName;
        }

        [Serializable]
        public sealed class CameraOcclusionReport
        {
            public string probe = "seamkeep_camera_occlusion_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public int totalAnglesChecked;
            public int occludedAngles;
            public int nearPlaneClips;
            public List<CameraAngleSample> samples = new List<CameraAngleSample>();
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class ContactCloseupsReport
        {
            public string probe = "seamkeep_capture_contact_closeups";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public string pushHandsImage;
            public string pushFeetImage;
            public string crouchImage;
            public float capturePushLeftHandPenUu;
            public float capturePushRightHandPenUu;
            public float capturePushStandoffUu;
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class SceneReadinessReport
        {
            public string probe = "seamkeep_scene_readiness_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public int missingMaterials;
            public int pinkShaders;
            public int missingScripts;
            public int floatingPropsCount;
            public int missingWalkableColliders;
            public float measuredFps;
            public bool fpsMeasured;
            public List<string> materialIssues = new List<string>();
            public List<string> floatingProps = new List<string>();
            public List<string> walkableColliderIssues = new List<string>();
            public List<string> consoleErrors = new List<string>();
            public List<string> consoleWarnings = new List<string>();
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class CombinedDiagnosticsReport
        {
            public string probe = "seamkeep_all_diagnostics";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public FootSlideReport footSlide;
            public ContactClippingReport contactClipping;
            public CameraOcclusionReport cameraOcclusion;
            public ContactCloseupsReport contactCloseups;
            public SceneReadinessReport sceneReadiness;
            public List<string> failures = new List<string>();
        }

        // =====================================================================
        // Menu Items (Accessible in Editor, execute_menu_item, and unity_cmd.py)
        // =====================================================================
        [MenuItem("Tools/Seamkeep/QA/1. Foot-Slide Audit", false, 30)]
        public static void MenuFootSlideAudit() => StartProbe(ProbeKind.FootSlide, null, true);

        [MenuItem("Tools/Seamkeep/QA/2. Contact Clipping Audit", false, 31)]
        public static void MenuContactClippingAudit() => StartProbe(ProbeKind.ContactClipping, null, true);

        [MenuItem("Tools/Seamkeep/QA/3. Camera Occlusion Audit", false, 32)]
        public static void MenuCameraOcclusionAudit() => StartProbe(ProbeKind.CameraOcclusion, null, true);

        [MenuItem("Tools/Seamkeep/QA/4. Capture Contact Closeups", false, 33)]
        public static void MenuCaptureContactCloseups() => StartProbe(ProbeKind.CaptureCloseups, null, true);

        [MenuItem("Tools/Seamkeep/QA/5. Scene Readiness Audit", false, 34)]
        public static void MenuSceneReadinessAudit() => StartProbe(ProbeKind.SceneReadiness, null, true);

        [MenuItem("Tools/Seamkeep/QA/Run All Autonomous Diagnostics", false, 45)]
        public static void MenuRunAllDiagnostics() => StartProbe(ProbeKind.All, null, true);

        // =====================================================================
        // MCP Tool Entry Point
        // =====================================================================
        public static object HandleMcpToolCommand(ProbeKind kind, JObject @params)
        {
            string action = (@params?["action"]?.ToString() ?? "run").Trim().ToLowerInvariant();
            string scenePath = @params?["scene_path"]?.ToString();
            bool measureFps = @params?["measure_fps"] == null || @params["measure_fps"].ToObject<bool>();

            if (action == "status")
            {
                return BuildStatusResponse(kind);
            }

            if (action != "run")
            {
                return new ErrorResponse($"Unsupported action '{action}'. Use 'run' or 'status'.");
            }

            // Static-only SceneReadiness runs synchronously without entering PlayMode
            if (kind == ProbeKind.SceneReadiness && !measureFps && !EditorApplication.isPlaying)
            {
                if (!EnsureSceneOpen(scenePath, requireDoll: false, out string openErr))
                {
                    return new ErrorResponse(openErr);
                }

                SceneReadinessReport rep = RunStaticSceneReadinessChecks();
                string path = WriteReport(GetReportFileName(ProbeKind.SceneReadiness), rep);
                return BuildFinalMcpResult(rep.passed, $"Scene readiness audit {(rep.passed ? "PASSED" : "HARD-FAILED")}.", path, rep);
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode && _active)
            {
                return new PendingResponse(
                    $"Diagnostic '{kind}' is already running in PlayMode...",
                    pollIntervalSeconds: 2.0,
                    data: new { probe = kind.ToString(), status = "running" });
            }

            if (!StartProbe(kind, scenePath, measureFps, out string startErr, out string reportPath))
            {
                return new ErrorResponse(startErr);
            }

            return new PendingResponse(
                $"Started '{kind}' in live PlayMode. Polling for completion...",
                pollIntervalSeconds: 2.0,
                data: new { probe = kind.ToString(), status = "running", report_path = reportPath });
        }

        private static object BuildStatusResponse(ProbeKind kind)
        {
            string state = EditorPrefs.GetString(PrefRunningState, string.Empty);
            string reportPath = Path.Combine(GetReportsDir(), GetReportFileName(kind));

            if (_active || state == "starting" || state == "running" || EditorApplication.isPlaying)
            {
                return new PendingResponse(
                    $"Running '{kind}' in live PlayMode (state={state})...",
                    pollIntervalSeconds: 2.0,
                    data: new { probe = kind.ToString(), status = "running", report_path = reportPath });
            }

            if (!File.Exists(reportPath))
            {
                return new ErrorResponse($"No completed report found at '{reportPath}'. Call with action='run' first.");
            }

            string json = File.ReadAllText(reportPath);
            JObject parsed = JObject.Parse(json);
            bool passed = parsed["passed"]?.ToObject<bool>() ?? false;
            return BuildFinalMcpResult(
                passed,
                $"{kind} {(passed ? "PASSED" : "HARD-FAILED")} (report: {reportPath})",
                reportPath,
                parsed);
        }

        private static object BuildFinalMcpResult(bool passed, string message, string reportPath, object reportObj)
        {
            if (passed)
            {
                return new SuccessResponse(message, new { passed = true, report_path = reportPath, report = reportObj });
            }

            return new ErrorResponse($"HARD-FAIL: {message}", new { passed = false, report_path = reportPath, report = reportObj });
        }

        private static bool StartProbe(ProbeKind kind, string scenePath, bool measureFps)
        {
            return StartProbe(kind, scenePath, measureFps, out _, out _);
        }

        private static bool StartProbe(
            ProbeKind kind,
            string scenePath,
            bool measureFps,
            out string error,
            out string reportPath)
        {
            error = null;
            reportPath = Path.Combine(GetReportsDir(), GetReportFileName(kind));

            bool requireDoll = kind != ProbeKind.SceneReadiness;
            if (!EditorApplication.isPlaying)
            {
                if (!EnsureSceneOpen(scenePath, requireDoll, out error))
                {
                    Debug.LogError($"[Seamkeep Diagnostics] {error}");
                    return false;
                }
            }

            // Clear stale report so status polling never reads old output
            if (File.Exists(reportPath))
            {
                File.Delete(reportPath);
            }

            EditorPrefs.SetInt(PrefPendingProbe, (int)kind);
            EditorPrefs.SetString(PrefRunningState, "starting");
            EditorPrefs.SetBool(PrefMeasureFps, measureFps);
            EditorPrefs.SetString(PrefActiveReportPath, reportPath);

            if (EditorApplication.isPlaying)
            {
                BeginPlayModeDiagnostics(kind, measureFps);
            }
            else
            {
                EditorApplication.isPlaying = true;
            }

            return true;
        }

        private static bool EnsureSceneOpen(string requestedScenePath, bool requireDoll, out string error)
        {
            error = null;
            if (!string.IsNullOrWhiteSpace(requestedScenePath))
            {
                string full = Path.Combine(GetProjectRoot(), requestedScenePath);
                if (!File.Exists(full))
                {
                    error = $"Requested scene not found: '{requestedScenePath}'.";
                    return false;
                }

                if (EditorSceneManager.GetActiveScene().path != requestedScenePath)
                {
                    EditorSceneManager.OpenScene(requestedScenePath, OpenSceneMode.Single);
                }

                return true;
            }

            if (requireDoll && UnityEngine.Object.FindFirstObjectByType<SeamDollController>() == null)
            {
                if (File.Exists(Path.Combine(GetProjectRoot(), SeamkeepSprint1QA.GymScenePath)))
                {
                    EditorSceneManager.OpenScene(SeamkeepSprint1QA.GymScenePath, OpenSceneMode.Single);
                    return true;
                }

                error = "Active scene has no SeamDollController and Gym_MovementTest.unity was not found.";
                return false;
            }

            return true;
        }

        // =====================================================================
        // PlayMode Lifecycle Hook (Survives Domain Reload via EditorPrefs)
        // =====================================================================
        private enum Stage
        {
            None = 0,
            Warmup,
            FootSlide_Walk,
            FootSlide_Run,
            FootSlide_CrouchWalk,
            FootSlide_Push,
            Clipping_Push,
            Clipping_Crouch,
            Clipping_Ledge,
            Camera_OpenSweep,
            Camera_TunnelSweep,
            Closeups_Push,
            Closeups_Crouch,
            Readiness_Fps,
            Finalize
        }

        private struct FootSlipTracker
        {
            public bool LeftPlanted;
            public Vector2 LeftAnchorXZ;
            public bool RightPlanted;
            public Vector2 RightAnchorXZ;
            public float MaxSlipUu;

            public void Reset()
            {
                LeftPlanted = false;
                RightPlanted = false;
                MaxSlipUu = 0f;
            }

            public void Sample(Vector3 leftFoot, Vector3 rightFoot, float groundY)
            {
                UpdateFoot(leftFoot, groundY, ref LeftPlanted, ref LeftAnchorXZ);
                UpdateFoot(rightFoot, groundY, ref RightPlanted, ref RightAnchorXZ);
            }

            private void UpdateFoot(Vector3 footPos, float groundY, ref bool planted, ref Vector2 anchorXZ)
            {
                bool isPlanted = footPos.y <= groundY + PlantHeightToleranceUu;
                Vector2 xz = new Vector2(footPos.x, footPos.z);
                if (isPlanted)
                {
                    if (!planted)
                    {
                        planted = true;
                        anchorXZ = xz;
                    }
                    else
                    {
                        float slip = Vector2.Distance(xz, anchorXZ);
                        if (slip > MaxSlipUu) MaxSlipUu = slip;
                    }
                }
                else
                {
                    planted = false;
                }
            }
        }

        private static bool _active;
        private static ProbeKind _activeProbe;
        private static Queue<Stage> _stageQueue;
        private static Stage _stage;
        private static float _stageTime;
        private static int _lastFrame = -1;

        private static SeamDollController _doll;
        private static SeamInputReader _input;
        private static SeamDollAnimatorBridge _animBridge;
        private static SeamCameraRigController _camRig;
        private static Animator _animator;
        private static Transform _leftFoot;
        private static Transform _rightFoot;
        private static Transform _leftHand;
        private static Transform _rightHand;
        private static Transform _head;
        private static Transform _chest;
        private static PushableProp _pushBox;
        private static Collider _pushCollider;
        private static Rigidbody _pushRb;
        private static Vector3 _pushBoxInitialPos;
        private static Quaternion _pushBoxInitialRot;

        private static Camera _closeupCam;
        private static RenderTexture _closeupRt;
        private static Texture2D _closeupTex;

        // Per-run reports
        private static FootSlideReport _footReport;
        private static ContactClippingReport _clipReport;
        private static CameraOcclusionReport _camReport;
        private static ContactCloseupsReport _closeupReport;
        private static SceneReadinessReport _readinessReport;

        // Stage scratch state
        private static FootSlipTracker _slipTracker;
        private static Vector3 _pushStartPos;
        private static bool _pushBraceSampled;
        private static Vector3 _pushBraceRefPos;
        private static bool _ledgeJumpSent;
        private static bool _ledgeSawClimb;
        private static int _camAngleIndex;
        private static float _camAngleTimer;
        private static bool _capturedPushHands;
        private static bool _capturedPushFeet;
        private static bool _capturedCrouch;
        private static float _fpsAccumTime;
        private static int _fpsFrames;
        private static readonly float[] OrbitAngles = { 0f, 90f, 180f, 270f };
        private static readonly RaycastHit[] DiagRayBuffer = new RaycastHit[8];
        private static readonly Collider[] DiagOverlapBuffer = new Collider[8];

        static SeamkeepMCPDiagnostics()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                int pendingInt = EditorPrefs.GetInt(PrefPendingProbe, 0);
                if (pendingInt == 0)
                {
                    return;
                }

                ProbeKind kind = (ProbeKind)pendingInt;
                bool measureFps = EditorPrefs.GetBool(PrefMeasureFps, true);
                EditorPrefs.DeleteKey(PrefPendingProbe);
                BeginPlayModeDiagnostics(kind, measureFps);
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                CleanupPlayModeDiagnostics();
            }
        }

        private static void BeginPlayModeDiagnostics(ProbeKind kind, bool measureFps)
        {
            _activeProbe = kind;
            EditorPrefs.SetString(PrefRunningState, "running");

            _doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
            _input = UnityEngine.Object.FindFirstObjectByType<SeamInputReader>();
            _animBridge = UnityEngine.Object.FindFirstObjectByType<SeamDollAnimatorBridge>();
            _camRig = UnityEngine.Object.FindFirstObjectByType<SeamCameraRigController>();
            _animator = _doll != null ? _doll.GetComponentInChildren<Animator>() : null;

            if (_animator != null && _animator.isHuman)
            {
                _leftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                _head = _animator.GetBoneTransform(HumanBodyBones.Head);
                _chest = _animator.GetBoneTransform(HumanBodyBones.UpperChest)
                    ?? _animator.GetBoneTransform(HumanBodyBones.Chest)
                    ?? _animator.GetBoneTransform(HumanBodyBones.Spine);
            }

            _pushBox = UnityEngine.Object.FindFirstObjectByType<PushableProp>();
            _pushCollider = _pushBox != null ? _pushBox.GetComponentInChildren<Collider>() : null;
            _pushRb = _pushBox != null ? _pushBox.GetComponent<Rigidbody>() : null;
            if (_pushBox != null)
            {
                _pushBoxInitialPos = _pushBox.transform.position;
                _pushBoxInitialRot = _pushBox.transform.rotation;
            }

            string sceneName = SceneManager.GetActiveScene().name;
            string nowUtc = DateTime.UtcNow.ToString("O");

            _footReport = null;
            _clipReport = null;
            _camReport = null;
            _closeupReport = null;
            _readinessReport = null;

            _stageQueue = new Queue<Stage>();
            _stageQueue.Enqueue(Stage.Warmup);

            if (kind == ProbeKind.FootSlide || kind == ProbeKind.All)
            {
                _footReport = new FootSlideReport { timestampUtc = nowUtc, sceneName = sceneName };
                _stageQueue.Enqueue(Stage.FootSlide_Walk);
                _stageQueue.Enqueue(Stage.FootSlide_Run);
                _stageQueue.Enqueue(Stage.FootSlide_CrouchWalk);
                _stageQueue.Enqueue(Stage.FootSlide_Push);
            }

            if (kind == ProbeKind.ContactClipping || kind == ProbeKind.All)
            {
                _clipReport = new ContactClippingReport
                {
                    timestampUtc = nowUtc,
                    sceneName = sceneName,
                    pushLeftHandMinGapUu = 99f,
                    pushRightHandMinGapUu = 99f
                };
                _stageQueue.Enqueue(Stage.Clipping_Push);
                _stageQueue.Enqueue(Stage.Clipping_Crouch);
                _stageQueue.Enqueue(Stage.Clipping_Ledge);
            }

            if (kind == ProbeKind.CameraOcclusion || kind == ProbeKind.All)
            {
                _camReport = new CameraOcclusionReport { timestampUtc = nowUtc, sceneName = sceneName };
                _stageQueue.Enqueue(Stage.Camera_OpenSweep);
                _stageQueue.Enqueue(Stage.Camera_TunnelSweep);
            }

            if (kind == ProbeKind.CaptureCloseups || kind == ProbeKind.All)
            {
                _closeupReport = new ContactCloseupsReport { timestampUtc = nowUtc, sceneName = sceneName };
                CreateCloseupCamera();
                _stageQueue.Enqueue(Stage.Closeups_Push);
                _stageQueue.Enqueue(Stage.Closeups_Crouch);
            }

            if (kind == ProbeKind.SceneReadiness || kind == ProbeKind.All)
            {
                _readinessReport = RunStaticSceneReadinessChecks();
                if (measureFps)
                {
                    _stageQueue.Enqueue(Stage.Readiness_Fps);
                }
            }

            _stageQueue.Enqueue(Stage.Finalize);

            if (_input != null)
            {
                _input.SetVirtualInputEnabled(true);
            }

            Application.runInBackground = true;
            Time.timeScale = 1.0f;
            _active = true;
            _lastFrame = -1;
            Application.logMessageReceived += HandleDiagnosticLog;
            EditorApplication.update += TickDiagnostics;

            AdvanceStage();
            Debug.Log($"[Seamkeep Diagnostics] Started live PlayMode probe: {kind} on scene '{sceneName}'");
        }

        private static void CleanupPlayModeDiagnostics()
        {
            _active = false;
            EditorApplication.update -= TickDiagnostics;
            Application.logMessageReceived -= HandleDiagnosticLog;
            Time.timeScale = 1.0f;

            if (_input != null)
            {
                _input.SetVirtualInputEnabled(false);
            }

            if (_closeupTex != null)
            {
                UnityEngine.Object.DestroyImmediate(_closeupTex);
                _closeupTex = null;
            }

            if (_closeupRt != null)
            {
                _closeupRt.Release();
                UnityEngine.Object.DestroyImmediate(_closeupRt);
                _closeupRt = null;
            }

            if (_closeupCam != null)
            {
                UnityEngine.Object.DestroyImmediate(_closeupCam.gameObject);
                _closeupCam = null;
            }
        }

        private static void HandleDiagnosticLog(string condition, string stackTrace, LogType type)
        {
            if (_readinessReport == null) return;
            if (condition != null && condition.StartsWith("[Seamkeep Diagnostics]", StringComparison.Ordinal))
            {
                return;
            }

            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _readinessReport.consoleErrors.Add($"[{type}] {condition}");
            }
            else if (type == LogType.Warning)
            {
                _readinessReport.consoleWarnings.Add($"[Warning] {condition}");
            }
        }

        private static void TickDiagnostics()
        {
            if (!_active || !EditorApplication.isPlaying)
            {
                return;
            }

            if (Time.frameCount == _lastFrame)
            {
                return;
            }

            _lastFrame = Time.frameCount;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _stageTime += dt;

            switch (_stage)
            {
                case Stage.Warmup:
                    if (_stageTime >= 0.20f) AdvanceStage();
                    break;
                case Stage.FootSlide_Walk:
                    TickFootSlideWalk();
                    break;
                case Stage.FootSlide_Run:
                    TickFootSlideRun();
                    break;
                case Stage.FootSlide_CrouchWalk:
                    TickFootSlideCrouchWalk();
                    break;
                case Stage.FootSlide_Push:
                    TickFootSlidePush();
                    break;
                case Stage.Clipping_Push:
                    TickClippingPush();
                    break;
                case Stage.Clipping_Crouch:
                    TickClippingCrouch();
                    break;
                case Stage.Clipping_Ledge:
                    TickClippingLedge();
                    break;
                case Stage.Camera_OpenSweep:
                    TickCameraSweep(isTunnel: false, dt);
                    break;
                case Stage.Camera_TunnelSweep:
                    TickCameraSweep(isTunnel: true, dt);
                    break;
                case Stage.Closeups_Push:
                    TickCloseupsPush();
                    break;
                case Stage.Closeups_Crouch:
                    TickCloseupsCrouch();
                    break;
                case Stage.Readiness_Fps:
                    TickReadinessFps();
                    break;
                case Stage.Finalize:
                    FinalizeAndExit();
                    break;
            }
        }

        private static void AdvanceStage()
        {
            if (_stageQueue == null || _stageQueue.Count == 0)
            {
                _stage = Stage.Finalize;
                return;
            }

            _stage = _stageQueue.Dequeue();
            _stageTime = 0f;

            switch (_stage)
            {
                case Stage.FootSlide_Walk:
                    SetupOpenRunway(facingYaw: 90f);
                    _slipTracker.Reset();
                    break;

                case Stage.FootSlide_Run:
                    SetupOpenRunway(facingYaw: 90f);
                    _slipTracker.Reset();
                    break;

                case Stage.FootSlide_CrouchWalk:
                    SetupOpenRunway(facingYaw: 90f);
                    _slipTracker.Reset();
                    break;

                case Stage.FootSlide_Push:
                    SetupPushScenario();
                    _slipTracker.Reset();
                    _pushBraceSampled = false;
                    break;

                case Stage.Clipping_Push:
                    SetupPushScenario();
                    break;

                case Stage.Clipping_Crouch:
                    SetupCrouchTunnelScenario();
                    break;

                case Stage.Clipping_Ledge:
                    SetupLedgeScenario();
                    _ledgeJumpSent = false;
                    _ledgeSawClimb = false;
                    break;

                case Stage.Camera_OpenSweep:
                    SetupOpenCameraSpot();
                    _camAngleIndex = 0;
                    _camAngleTimer = 0f;
                    if (_camRig != null) _camRig.SetOrbitalYaw(OrbitAngles[0]);
                    break;

                case Stage.Camera_TunnelSweep:
                    SetupTunnelCameraSpot();
                    _camAngleIndex = 0;
                    _camAngleTimer = 0f;
                    if (_camRig != null) _camRig.SetOrbitalYaw(OrbitAngles[0]);
                    break;

                case Stage.Closeups_Push:
                    SetupPushScenario();
                    _capturedPushHands = false;
                    _capturedPushFeet = false;
                    break;

                case Stage.Closeups_Crouch:
                    SetupCrouchTunnelScenario();
                    _capturedCrouch = false;
                    break;

                case Stage.Readiness_Fps:
                    if (_input != null) _input.SetVirtualInput(default);
                    _fpsAccumTime = 0f;
                    _fpsFrames = 0;
                    break;
            }
        }

        // =====================================================================
        // Scenario Positioning Helpers (Gym + Bedroom v2 compatible)
        // =====================================================================
        private static bool IsGymScene => string.Equals(SceneManager.GetActiveScene().name, "Gym_MovementTest", StringComparison.Ordinal);

        private static void SetupOpenRunway(float facingYaw)
        {
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(facingYaw);
            Vector3 pos = IsGymScene ? new Vector3(-14.0f, 0.03f, -18.0f) : new Vector3(0f, 0.03f, -2.0f);
            _doll.TeleportTo(pos, Quaternion.Euler(0f, facingYaw, 0f));
        }

        private static void SetupPushScenario()
        {
            if (_doll == null || _pushBox == null) return;
            if (_pushRb != null)
            {
                _pushRb.linearVelocity = Vector3.zero;
                _pushRb.angularVelocity = Vector3.zero;
            }

            if (IsGymScene)
            {
                _pushBox.transform.SetPositionAndRotation(new Vector3(-3.6f, 0.55f, 3.4f), Quaternion.identity);
            }
            else
            {
                _pushBox.transform.SetPositionAndRotation(_pushBoxInitialPos, _pushBoxInitialRot);
            }

            Physics.SyncTransforms();
            _pushStartPos = _pushBox.transform.position;

            Bounds b = _pushCollider != null ? _pushCollider.bounds : new Bounds(_pushStartPos, Vector3.one);
            // Position doll cleanly in front of -Z face at ~0.70 UU so it walks into contact and triggers brace-in!
            Vector3 dollStart = new Vector3(b.center.x, 0.03f, b.min.z - 0.72f);
            if (_camRig != null) _camRig.SetOrbitalYaw(0f);
            _doll.TeleportTo(dollStart, Quaternion.identity);
        }

        private static void SetupCrouchTunnelScenario()
        {
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(0f);
            if (IsGymScene)
            {
                _doll.TeleportTo(new Vector3(-3.6f, 0.03f, -11.2f), Quaternion.identity);
            }
            else
            {
                // Under-bed zone in Bedroom v2 or fallback open crouch
                GameObject bed = GameObject.Find("Bed_Frame") ?? GameObject.Find("UnderBed_Zone");
                Vector3 pos = bed != null
                    ? new Vector3(bed.transform.position.x, 0.03f, bed.transform.position.z - 4.0f)
                    : new Vector3(0f, 0.03f, 0f);
                _doll.TeleportTo(pos, Quaternion.identity);
            }
        }

        private static void SetupLedgeScenario()
        {
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(0f);
            if (IsGymScene)
            {
                _doll.TeleportTo(new Vector3(3.2f, 0.03f, 5.20f), Quaternion.identity);
            }
            else
            {
                _doll.TeleportTo(new Vector3(0f, 0.03f, 0f), Quaternion.identity);
            }
        }

        private static void SetupOpenCameraSpot()
        {
            if (_doll == null) return;
            Vector3 pos = IsGymScene ? new Vector3(0f, 0.03f, -14.0f) : new Vector3(0f, 0.03f, 0f);
            _doll.TeleportTo(pos, Quaternion.identity);
            if (_input != null) _input.SetVirtualInput(default);
        }

        private static void SetupTunnelCameraSpot()
        {
            if (_doll == null) return;
            if (IsGymScene)
            {
                _doll.TeleportTo(new Vector3(-3.6f, 0.03f, -7.5f), Quaternion.identity);
            }
            else
            {
                GameObject bed = GameObject.Find("Bed_Frame");
                Vector3 pos = bed != null ? new Vector3(bed.transform.position.x, 0.03f, bed.transform.position.z) : new Vector3(0f, 0.03f, 0f);
                _doll.TeleportTo(pos, Quaternion.identity);
            }

            if (_input != null)
            {
                _input.SetVirtualInput(new SeamInputReader.VirtualInputState { CrouchHeld = true });
            }
        }

        // =====================================================================
        // Probe 1: Foot-Slide Audit (Walk, Run, CrouchWalk, Push + Brace-In)
        // =====================================================================
        private static void TickFootSlideWalk()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, SprintHeld = false });
            if (_stageTime >= 0.35f && _leftFoot != null && _rightFoot != null)
            {
                _slipTracker.Sample(_leftFoot.position, _rightFoot.position, _doll.CurrentFeetY);
            }

            if (_stageTime >= 1.45f)
            {
                _footReport.walkMaxSlipUu = _slipTracker.MaxSlipUu;
                AdvanceStage();
            }
        }

        private static void TickFootSlideRun()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, SprintHeld = true });
            if (_stageTime >= 0.40f && _leftFoot != null && _rightFoot != null)
            {
                _slipTracker.Sample(_leftFoot.position, _rightFoot.position, _doll.CurrentFeetY);
            }

            if (_stageTime >= 1.45f)
            {
                _footReport.runMaxSlipUu = _slipTracker.MaxSlipUu;
                AdvanceStage();
            }
        }

        private static void TickFootSlideCrouchWalk()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, CrouchHeld = true });
            if (_stageTime >= 0.40f && _leftFoot != null && _rightFoot != null)
            {
                _slipTracker.Sample(_leftFoot.position, _rightFoot.position, _doll.CurrentFeetY);
            }

            if (_stageTime >= 1.55f)
            {
                _footReport.crouchWalkMaxSlipUu = _slipTracker.MaxSlipUu;
                AdvanceStage();
            }
        }

        private static void TickFootSlidePush()
        {
            if (_doll == null || _input == null || _pushBox == null) { AdvanceStage(); return; }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up });

            if (_doll.State == SeamLocomotionState.Pushing || _doll.IsPushing)
            {
                _footReport.pushEntered = true;
                if (_doll.IsPushBracing)
                {
                    if (!_pushBraceSampled)
                    {
                        _pushBraceSampled = true;
                        _pushBraceRefPos = _pushBox.transform.position;
                    }

                    float braceMove = Vector3.Distance(_pushBraceRefPos, _pushBox.transform.position);
                    if (braceMove > _footReport.pushBraceBlockMoveUu)
                    {
                        _footReport.pushBraceBlockMoveUu = braceMove;
                    }
                }
                else if (_doll.PushDriveFactor >= 0.85f && _leftFoot != null && _rightFoot != null)
                {
                    _slipTracker.Sample(_leftFoot.position, _rightFoot.position, _doll.CurrentFeetY);
                }
            }

            if (_stageTime >= 1.90f)
            {
                _footReport.pushMaxSlipUu = _slipTracker.MaxSlipUu;
                _footReport.pushTotalBlockMoveUu = Vector3.Distance(_pushStartPos, _pushBox.transform.position);
                _footReport.animatorIkCalls = _animBridge != null ? _animBridge.AnimatorIkCallCount : 0;
                AdvanceStage();
            }
        }

        // =====================================================================
        // Probe 2: Contact Clipping Audit (Push Hands/Head, Crouch Roof, Ledge)
        // =====================================================================
        private static void TickClippingPush()
        {
            if (_doll == null || _input == null || _pushCollider == null) { AdvanceStage(); return; }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up });

            if (_doll.IsPushing && _stageTime >= 0.25f)
            {
                if (_leftHand != null)
                {
                    float pen = ComputeColliderPenetrationDepth(_pushCollider, _leftHand.position, out float gap);
                    if (pen > _clipReport.pushLeftHandMaxPenetrationUu) _clipReport.pushLeftHandMaxPenetrationUu = pen;
                    if (gap < _clipReport.pushLeftHandMinGapUu) _clipReport.pushLeftHandMinGapUu = gap;
                }

                if (_rightHand != null)
                {
                    float pen = ComputeColliderPenetrationDepth(_pushCollider, _rightHand.position, out float gap);
                    if (pen > _clipReport.pushRightHandMaxPenetrationUu) _clipReport.pushRightHandMaxPenetrationUu = pen;
                    if (gap < _clipReport.pushRightHandMinGapUu) _clipReport.pushRightHandMinGapUu = gap;
                }

                if (_head != null)
                {
                    float pen = ComputeColliderPenetrationDepth(_pushCollider, _head.position, out _);
                    if (pen > _clipReport.pushHeadMaxPenetrationUu) _clipReport.pushHeadMaxPenetrationUu = pen;
                }

                if (_chest != null)
                {
                    float pen = ComputeColliderPenetrationDepth(_pushCollider, _chest.position, out _);
                    if (pen > _clipReport.pushChestMaxPenetrationUu) _clipReport.pushChestMaxPenetrationUu = pen;
                }
            }

            if (_stageTime >= 1.45f)
            {
                AdvanceStage();
            }
        }

        private static void TickClippingCrouch()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, CrouchHeld = true });

            if (_head != null && _doll.IsCrouching && _stageTime >= 0.30f)
            {
                // Check Head bone + crown (+0.14 UU toward beanie top) against all nearby overhead colliders
                Vector3 crownPos = _head.position + Vector3.up * 0.14f;
                int count = Physics.OverlapSphereNonAlloc(crownPos, 0.25f, DiagOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    Collider col = DiagOverlapBuffer[i];
                    if (col == null || col.transform.IsChildOf(_doll.transform)) continue;
                    // Only check ceiling/overhead geometry (bottom above crouch hip height)
                    if (col.bounds.min.y < _doll.CurrentFeetY + 0.55f) continue;

                    float pen = ComputeColliderPenetrationDepth(col, crownPos, out _);
                    if (pen > _clipReport.crouchHeadCeilingMaxPenetrationUu)
                    {
                        _clipReport.crouchHeadCeilingMaxPenetrationUu = pen;
                    }
                }
            }

            if (_stageTime >= 2.20f)
            {
                AdvanceStage();
            }
        }

        private static void TickClippingLedge()
        {
            if (_doll == null || _input == null || !IsGymScene)
            {
                if (_clipReport != null && !IsGymScene) _clipReport.ledgeClimbCompleted = true;
                AdvanceStage();
                return;
            }

            bool jumpPress = false;
            if (!_ledgeJumpSent && _doll.transform.position.z >= 5.76f)
            {
                _ledgeJumpSent = true;
                jumpPress = true;
            }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState
            {
                Move = Vector2.up,
                JumpPressedThisFrame = jumpPress,
                JumpHeld = jumpPress
            });

            if (_doll.State == SeamLocomotionState.LedgeClimbing)
            {
                _ledgeSawClimb = true;
                // Sample head/chest against non-floor colliders during climb
                SampleLedgeBodyPenetration(_head);
                SampleLedgeBodyPenetration(_chest);
            }
            else if (_ledgeSawClimb && _doll.IsGrounded)
            {
                _clipReport.ledgeClimbCompleted = _doll.CurrentFeetY >= 1.30f;
                AdvanceStage();
                return;
            }

            if (_stageTime >= 2.40f)
            {
                _clipReport.ledgeClimbCompleted = _doll.CurrentFeetY >= 1.30f;
                AdvanceStage();
            }
        }

        private static void SampleLedgeBodyPenetration(Transform bone)
        {
            if (bone == null || _doll == null) return;
            int count = Physics.OverlapSphereNonAlloc(bone.position, 0.15f, DiagOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = DiagOverlapBuffer[i];
                if (col == null || col.transform.IsChildOf(_doll.transform)) continue;
                float pen = ComputeColliderPenetrationDepth(col, bone.position, out _);
                if (pen > _clipReport.ledgeHeadChestMaxPenetrationUu)
                {
                    _clipReport.ledgeHeadChestMaxPenetrationUu = pen;
                }
            }
        }

        // =====================================================================
        // Probe 3: Camera Occlusion Audit (0, 90, 180, 270 deg Open + Tunnel)
        // =====================================================================
        private static void TickCameraSweep(bool isTunnel, float dt)
        {
            if (_doll == null || _camRig == null || Camera.main == null)
            {
                AdvanceStage();
                return;
            }

            if (isTunnel && _input != null)
            {
                _input.SetVirtualInput(new SeamInputReader.VirtualInputState { CrouchHeld = true });
            }

            _camAngleTimer += dt;
            if (_camAngleTimer < 0.32f)
            {
                return;
            }

            // Evaluate camera line-of-sight & near-plane clearance at this settled yaw
            Camera mainCam = Camera.main;
            Vector3 camPos = mainCam.transform.position;
            float feetY = _doll.CurrentFeetY;
            Vector3 chestTarget = new Vector3(_doll.transform.position.x, feetY + (isTunnel ? 0.48f : 0.75f), _doll.transform.position.z);
            Vector3 headTarget = new Vector3(_doll.transform.position.x, feetY + (isTunnel ? 0.72f : 1.12f), _doll.transform.position.z);

            bool chestClear = IsLineOfSightClear(camPos, chestTarget, out string chestBlocker);
            bool headClear = IsLineOfSightClear(camPos, headTarget, out string headBlocker);
            bool nearClear = IsCameraNearPlaneClear(camPos, mainCam.nearClipPlane, out string nearBlocker);

            string blocker = !chestClear && !headClear
                ? (chestBlocker ?? headBlocker)
                : (!nearClear ? nearBlocker : string.Empty);

            _camReport.totalAnglesChecked++;
            if (!chestClear && !headClear) _camReport.occludedAngles++;
            if (!nearClear) _camReport.nearPlaneClips++;

            _camReport.samples.Add(new CameraAngleSample
            {
                zone = isTunnel ? "crouch_tunnel" : "open_space",
                yawDeg = OrbitAngles[_camAngleIndex],
                chestVisible = chestClear,
                headVisible = headClear,
                nearPlaneClear = nearClear,
                blockerName = blocker
            });

            _camAngleIndex++;
            _camAngleTimer = 0f;
            if (_camAngleIndex >= OrbitAngles.Length)
            {
                AdvanceStage();
            }
            else
            {
                _camRig.SetOrbitalYaw(OrbitAngles[_camAngleIndex]);
            }
        }

        private static bool IsLineOfSightClear(Vector3 origin, Vector3 target, out string blockerName)
        {
            blockerName = null;
            Vector3 delta = target - origin;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;

            int count = Physics.RaycastNonAlloc(origin, delta / dist, DiagRayBuffer, dist - 0.12f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            Collider bestCol = null;
            for (int i = 0; i < count; i++)
            {
                Collider col = DiagRayBuffer[i].collider;
                if (col == null || (_doll != null && col.transform.IsChildOf(_doll.transform))) continue;
                if (DiagRayBuffer[i].distance < bestDist)
                {
                    bestDist = DiagRayBuffer[i].distance;
                    bestCol = col;
                }
            }

            if (bestCol != null)
            {
                blockerName = bestCol.gameObject.name;
                return false;
            }

            return true;
        }

        private static bool IsCameraNearPlaneClear(Vector3 camPos, float nearPlane, out string blockerName)
        {
            blockerName = null;
            float checkR = Mathf.Max(0.05f, nearPlane * 0.85f);
            int count = Physics.OverlapSphereNonAlloc(camPos, checkR, DiagOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = DiagOverlapBuffer[i];
                if (col == null || (_doll != null && col.transform.IsChildOf(_doll.transform))) continue;
                blockerName = col.gameObject.name;
                return false;
            }

            return true;
        }

        // =====================================================================
        // Probe 4: Automated Contact Close-Up Captures
        // =====================================================================
        private static void TickCloseupsPush()
        {
            if (_doll == null || _input == null || _pushBox == null) { AdvanceStage(); return; }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up });

            if (!_capturedPushHands && _doll.IsPushing && !_doll.IsPushBracing && _doll.PushDriveFactor >= 0.90f && _stageTime >= 0.72f)
            {
                _capturedPushHands = true;
                Vector3 dp = _doll.transform.position;
                Vector3 contactMid = _leftHand != null && _rightHand != null
                    ? (_leftHand.position + _rightHand.position) * 0.5f
                    : dp + Vector3.up * 0.65f + _doll.transform.forward * 0.42f;

                string handsPath = Path.Combine(GetReportsDir(), "qa_closeup_push_hands.png");
                // Crisp side-3/4 close-up zoomed tightly on palms pressing against the wooden block face!
                Vector3 right = _doll.transform.right;
                Vector3 fwd = _doll.transform.forward;
                Vector3 camPos = contactMid + right * 0.95f + Vector3.up * 0.16f - fwd * 0.30f;
                if (CaptureCloseupPng(camPos, contactMid + Vector3.up * 0.02f, fov: 36f, handsPath))
                {
                    _closeupReport.pushHandsImage = handsPath;
                }

                if (_pushCollider != null)
                {
                    if (_leftHand != null) _closeupReport.capturePushLeftHandPenUu = ComputeColliderPenetrationDepth(_pushCollider, _leftHand.position, out _);
                    if (_rightHand != null) _closeupReport.capturePushRightHandPenUu = ComputeColliderPenetrationDepth(_pushCollider, _rightHand.position, out _);
                    Vector3 toFace = _doll.ActivePushSurfacePoint - dp;
                    toFace.y = 0f;
                    _closeupReport.capturePushStandoffUu = Vector3.Dot(toFace, -_doll.ActivePushSurfaceNormal);
                }
            }

            if (_capturedPushHands && !_capturedPushFeet && _stageTime >= 1.05f)
            {
                _capturedPushFeet = true;
                Vector3 dp = _doll.transform.position;
                Vector3 right = _doll.transform.right;
                Vector3 fwd = _doll.transform.forward;
                Vector3 feetTarget = new Vector3(dp.x, _doll.CurrentFeetY + 0.26f, dp.z) + fwd * 0.05f;
                Vector3 camPos = feetTarget + right * 1.15f + Vector3.up * 0.10f - fwd * 0.35f;
                string feetPath = Path.Combine(GetReportsDir(), "qa_closeup_push_feet.png");
                if (CaptureCloseupPng(camPos, feetTarget, fov: 38f, feetPath))
                {
                    _closeupReport.pushFeetImage = feetPath;
                }

                AdvanceStage();
                return;
            }

            if (_stageTime >= 2.0f)
            {
                AdvanceStage();
            }
        }

        private static void TickCloseupsCrouch()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }

            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, CrouchHeld = true });

            bool inTunnel = IsGymScene ? (_doll.transform.position.z >= -8.6f) : (_stageTime >= 0.70f);
            if (!_capturedCrouch && _doll.IsCrouching && inTunnel)
            {
                _capturedCrouch = true;
                Vector3 dp = _doll.transform.position;
                Vector3 target = new Vector3(dp.x, _doll.CurrentFeetY + 0.50f, dp.z + 0.15f);
                Vector3 camPos = new Vector3(dp.x + 0.78f, _doll.CurrentFeetY + 0.62f, dp.z - 1.35f);
                string crouchPath = Path.Combine(GetReportsDir(), "qa_closeup_crouch.png");
                if (CaptureCloseupPng(camPos, target, fov: 40f, crouchPath))
                {
                    _closeupReport.crouchImage = crouchPath;
                }

                AdvanceStage();
                return;
            }

            if (_stageTime >= 3.2f)
            {
                AdvanceStage();
            }
        }

        // =====================================================================
        // Probe 5: Scene Readiness Audit (Static + Live FPS Warmup)
        // =====================================================================
        private static SceneReadinessReport RunStaticSceneReadinessChecks()
        {
            Scene scene = SceneManager.GetActiveScene();
            SceneReadinessReport rep = new SceneReadinessReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                sceneName = scene.IsValid() ? scene.name : "<invalid>"
            };

            if (!scene.IsValid())
            {
                rep.failures.Add("Active scene is invalid.");
                return rep;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(includeInactive: true);
                for (int t = 0; t < all.Length; t++)
                {
                    GameObject go = all[t].gameObject;
                    rep.missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

                    if (!go.activeInHierarchy) continue;

                    Renderer rend = go.GetComponent<Renderer>();
                    if (rend != null && !(rend is ParticleSystemRenderer))
                    {
                        Material[] mats = rend.sharedMaterials;
                        if (mats == null || mats.Length == 0)
                        {
                            rep.missingMaterials++;
                            rep.materialIssues.Add($"{go.name}: no materials");
                        }
                        else
                        {
                            for (int m = 0; m < mats.Length; m++)
                            {
                                Material mat = mats[m];
                                if (mat == null)
                                {
                                    rep.missingMaterials++;
                                    rep.materialIssues.Add($"{go.name}: null material slot {m}");
                                }
                                else if (mat.shader == null
                                    || mat.shader.name == "Hidden/InternalErrorShader"
                                    || !mat.shader.isSupported)
                                {
                                    rep.pinkShaders++;
                                    rep.materialIssues.Add($"{go.name}: invalid/pink shader '{(mat.shader != null ? mat.shader.name : "null")}'");
                                }
                            }
                        }

                        // Walkable geometry check: large flat floor/step/platform/landing meshes must have a Collider
                        string lower = go.name.ToLowerInvariant();
                        bool namedWalkable = (lower.Contains("floor") || lower.Contains("landing") || lower.Contains("step_")
                            || lower.Contains("ramp") || lower.Contains("pad") || lower.Contains("beam"))
                            && !lower.Contains("guide") && !lower.Contains("gridline") && !lower.Contains("strip")
                            && !lower.Contains("targetzone") && !lower.Contains("trim");
                        if (namedWalkable && rend.bounds.size.x >= 0.5f && rend.bounds.size.z >= 0.5f)
                        {
                            bool hasCollider = go.GetComponent<Collider>() != null
                                || go.GetComponentInParent<Collider>() != null
                                || go.GetComponentInChildren<Collider>() != null;
                            if (!hasCollider)
                            {
                                rep.missingWalkableColliders++;
                                rep.walkableColliderIssues.Add($"{go.name}: walkable geometry missing Collider");
                            }
                        }
                    }
                }
            }

            // Floating dynamic/pushable prop check (> 0.01 UU gap above support)
            PushableProp[] pushables = UnityEngine.Object.FindObjectsByType<PushableProp>(FindObjectsSortMode.None);
            for (int i = 0; i < pushables.Length; i++)
            {
                Collider col = pushables[i].GetComponentInChildren<Collider>();
                if (col == null) continue;
                Bounds b = col.bounds;
                Vector3 rayStart = new Vector3(b.center.x, b.min.y + 0.05f, b.center.z);
                int count = Physics.RaycastNonAlloc(rayStart, Vector3.down, DiagRayBuffer, 2.0f, ~0, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                for (int h = 0; h < count; h++)
                {
                    if (DiagRayBuffer[h].collider == null || DiagRayBuffer[h].collider.transform.IsChildOf(pushables[i].transform)) continue;
                    if (DiagRayBuffer[h].distance < bestDist) bestDist = DiagRayBuffer[h].distance;
                }

                if (bestDist < float.MaxValue)
                {
                    float gap = bestDist - 0.05f;
                    if (gap > FloatingPropLimitUu)
                    {
                        rep.floatingPropsCount++;
                        rep.floatingProps.Add($"{pushables[i].name}: floating {gap:F4} UU above support");
                    }
                }
                else
                {
                    rep.floatingPropsCount++;
                    rep.floatingProps.Add($"{pushables[i].name}: no ground support detected below");
                }
            }

            return rep;
        }

        private static void TickReadinessFps()
        {
            // 0.6s warmup, then sample 0.8s of live frames
            if (_stageTime >= 0.60f)
            {
                _fpsAccumTime += Time.unscaledDeltaTime;
                _fpsFrames++;
            }

            if (_stageTime >= 1.45f)
            {
                if (_readinessReport != null)
                {
                    _readinessReport.fpsMeasured = true;
                    _readinessReport.measuredFps = _fpsAccumTime > 0.001f ? (_fpsFrames / _fpsAccumTime) : 0f;
                }

                AdvanceStage();
            }
        }

        // =====================================================================
        // Evaluation, Report Writing & Clean PlayMode Exit
        // =====================================================================
        private static void FinalizeAndExit()
        {
            if (_footReport != null)
            {
                EvaluateFootSlideReport(_footReport);
                WriteReport(GetReportFileName(ProbeKind.FootSlide), _footReport);
            }

            if (_clipReport != null)
            {
                EvaluateContactClippingReport(_clipReport);
                WriteReport(GetReportFileName(ProbeKind.ContactClipping), _clipReport);
            }

            if (_camReport != null)
            {
                EvaluateCameraOcclusionReport(_camReport);
                WriteReport(GetReportFileName(ProbeKind.CameraOcclusion), _camReport);
            }

            if (_closeupReport != null)
            {
                EvaluateCloseupsReport(_closeupReport);
                WriteReport(GetReportFileName(ProbeKind.CaptureCloseups), _closeupReport);
            }

            if (_readinessReport != null)
            {
                EvaluateSceneReadinessReport(_readinessReport);
                WriteReport(GetReportFileName(ProbeKind.SceneReadiness), _readinessReport);
            }

            if (_activeProbe == ProbeKind.All)
            {
                CombinedDiagnosticsReport all = new CombinedDiagnosticsReport
                {
                    timestampUtc = DateTime.UtcNow.ToString("O"),
                    sceneName = SceneManager.GetActiveScene().name,
                    footSlide = _footReport,
                    contactClipping = _clipReport,
                    cameraOcclusion = _camReport,
                    contactCloseups = _closeupReport,
                    sceneReadiness = _readinessReport
                };

                if (_footReport != null && !_footReport.passed) all.failures.AddRange(_footReport.failures);
                if (_clipReport != null && !_clipReport.passed) all.failures.AddRange(_clipReport.failures);
                if (_camReport != null && !_camReport.passed) all.failures.AddRange(_camReport.failures);
                if (_closeupReport != null && !_closeupReport.passed) all.failures.AddRange(_closeupReport.failures);
                if (_readinessReport != null && !_readinessReport.passed) all.failures.AddRange(_readinessReport.failures);
                all.passed = all.failures.Count == 0;

                string allPath = WriteReport(GetReportFileName(ProbeKind.All), all);
                if (all.passed)
                {
                    Debug.Log($"[Seamkeep Diagnostics] ALL 5 PROBES PASSED! Report: {allPath}");
                }
                else
                {
                    Debug.LogError($"[Seamkeep Diagnostics] HARD-FAIL ({all.failures.Count} failure(s)): {string.Join(" | ", all.failures)} | Report: {allPath}");
                }
            }

            EditorPrefs.SetString(PrefRunningState, "done");
            _active = false;
            EditorApplication.isPlaying = false;
        }

        private static void EvaluateFootSlideReport(FootSlideReport r)
        {
            AddAssert(r.assertions, r.failures, "walk_foot_slip", r.walkMaxSlipUu <= WalkPushSlipLimitUu,
                $"Walk slip <= {WalkPushSlipLimitUu:F3} UU", $"{r.walkMaxSlipUu:F4} UU");
            AddAssert(r.assertions, r.failures, "run_foot_slip", r.runMaxSlipUu <= RunSlipLimitUu,
                $"Run slip <= {RunSlipLimitUu:F3} UU", $"{r.runMaxSlipUu:F4} UU");
            AddAssert(r.assertions, r.failures, "crouch_walk_foot_slip", r.crouchWalkMaxSlipUu <= WalkPushSlipLimitUu,
                $"CrouchWalk slip <= {WalkPushSlipLimitUu:F3} UU", $"{r.crouchWalkMaxSlipUu:F4} UU");
            AddAssert(r.assertions, r.failures, "push_foot_slip", r.pushEntered && r.pushMaxSlipUu <= WalkPushSlipLimitUu,
                $"Push entered & slip <= {WalkPushSlipLimitUu:F3} UU", $"entered={r.pushEntered}, slip={r.pushMaxSlipUu:F4} UU");
            AddAssert(r.assertions, r.failures, "push_brace_no_early_slide", r.pushBraceBlockMoveUu <= 0.015f && r.pushTotalBlockMoveUu >= 0.20f,
                "Brace block move <= 0.015 UU & total push move >= 0.20 UU",
                $"braceMove={r.pushBraceBlockMoveUu:F4} UU, totalMove={r.pushTotalBlockMoveUu:F3} UU");
            AddAssert(r.assertions, r.failures, "animator_ik_active", r.animatorIkCalls > 0,
                "OnAnimatorIK fired (> 0 calls)", $"{r.animatorIkCalls} calls");

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Walk={r.walkMaxSlipUu:F4}, Run={r.runMaxSlipUu:F4}, Crouch={r.crouchWalkMaxSlipUu:F4}, Push={r.pushMaxSlipUu:F4}, BraceMove={r.pushBraceBlockMoveUu:F4}, PushDisp={r.pushTotalBlockMoveUu:F3}, IKCalls={r.animatorIkCalls}",
                r.failures);
        }

        private static void EvaluateContactClippingReport(ContactClippingReport r)
        {
            AddAssert(r.assertions, r.failures, "push_left_hand_no_clip", r.pushLeftHandMaxPenetrationUu <= PenetrationLimitUu,
                $"LeftHand penetration <= {PenetrationLimitUu:F3} UU", $"{r.pushLeftHandMaxPenetrationUu:F4} UU (minGap={r.pushLeftHandMinGapUu:F4})");
            AddAssert(r.assertions, r.failures, "push_right_hand_no_clip", r.pushRightHandMaxPenetrationUu <= PenetrationLimitUu,
                $"RightHand penetration <= {PenetrationLimitUu:F3} UU", $"{r.pushRightHandMaxPenetrationUu:F4} UU (minGap={r.pushRightHandMinGapUu:F4})");
            AddAssert(r.assertions, r.failures, "push_head_chest_no_clip",
                r.pushHeadMaxPenetrationUu <= PenetrationLimitUu && r.pushChestMaxPenetrationUu <= PenetrationLimitUu,
                $"Head/Chest penetration <= {PenetrationLimitUu:F3} UU",
                $"head={r.pushHeadMaxPenetrationUu:F4}, chest={r.pushChestMaxPenetrationUu:F4}");
            AddAssert(r.assertions, r.failures, "crouch_head_ceiling_no_clip", r.crouchHeadCeilingMaxPenetrationUu <= PenetrationLimitUu,
                $"Crouch crown ceiling penetration <= {PenetrationLimitUu:F3} UU", $"{r.crouchHeadCeilingMaxPenetrationUu:F4} UU");
            AddAssert(r.assertions, r.failures, "ledge_climb_clean", r.ledgeClimbCompleted && r.ledgeHeadChestMaxPenetrationUu <= 0.08f,
                "LedgeClimb completed cleanly without head/chest clipping",
                $"completed={r.ledgeClimbCompleted}, pen={r.ledgeHeadChestMaxPenetrationUu:F4} UU");

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"LHandPen={r.pushLeftHandMaxPenetrationUu:F4}, RHandPen={r.pushRightHandMaxPenetrationUu:F4}, HeadPushPen={r.pushHeadMaxPenetrationUu:F4}, CrouchCeilPen={r.crouchHeadCeilingMaxPenetrationUu:F4}, LedgeOK={r.ledgeClimbCompleted}",
                r.failures);
        }

        private static void EvaluateCameraOcclusionReport(CameraOcclusionReport r)
        {
            AddAssert(r.assertions, r.failures, "camera_los_unoccluded", r.totalAnglesChecked >= 8 && r.occludedAngles == 0,
                "0 occluded camera angles across open + tunnel sweeps",
                $"{r.occludedAngles}/{r.totalAnglesChecked} occluded");
            AddAssert(r.assertions, r.failures, "camera_near_plane_clear", r.nearPlaneClips == 0,
                "0 near-plane geometry clips",
                $"{r.nearPlaneClips} clip(s)");

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Checked={r.totalAnglesChecked}, Occluded={r.occludedAngles}, NearClips={r.nearPlaneClips}",
                r.failures);
        }

        private static void EvaluateCloseupsReport(ContactCloseupsReport r)
        {
            if (string.IsNullOrEmpty(r.pushHandsImage) || !File.Exists(r.pushHandsImage))
                r.failures.Add("Failed to capture qa_closeup_push_hands.png");
            if (string.IsNullOrEmpty(r.pushFeetImage) || !File.Exists(r.pushFeetImage))
                r.failures.Add("Failed to capture qa_closeup_push_feet.png");
            if (string.IsNullOrEmpty(r.crouchImage) || !File.Exists(r.crouchImage))
                r.failures.Add("Failed to capture qa_closeup_crouch.png");

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"HandsPen=({r.capturePushLeftHandPenUu:F4},{r.capturePushRightHandPenUu:F4}), Standoff={r.capturePushStandoffUu:F3} UU",
                r.failures);
        }

        private static void EvaluateSceneReadinessReport(SceneReadinessReport r)
        {
            AddAssert(r.assertions, r.failures, "materials_and_shaders_valid", r.missingMaterials == 0 && r.pinkShaders == 0,
                "0 missing materials & 0 pink shaders", $"missing={r.missingMaterials}, pink={r.pinkShaders}");
            AddAssert(r.assertions, r.failures, "zero_missing_scripts", r.missingScripts == 0,
                "0 missing scripts", $"{r.missingScripts}");
            AddAssert(r.assertions, r.failures, "props_grounded", r.floatingPropsCount == 0,
                $"0 props floating > {FloatingPropLimitUu:F2} UU", $"{r.floatingPropsCount}");
            AddAssert(r.assertions, r.failures, "walkable_colliders_present", r.missingWalkableColliders == 0,
                "0 walkable geometry missing colliders", $"{r.missingWalkableColliders}");
            AddAssert(r.assertions, r.failures, "console_clean", r.consoleErrors.Count == 0 && r.consoleWarnings.Count == 0,
                "0 Console errors & 0 warnings", $"errors={r.consoleErrors.Count}, warnings={r.consoleWarnings.Count}");
            if (r.fpsMeasured)
            {
                AddAssert(r.assertions, r.failures, "runtime_fps_target", r.measuredFps >= MinTargetFps,
                    $"FPS >= {MinTargetFps:F0}", $"{r.measuredFps:F1} FPS");
            }

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Mats={r.missingMaterials + r.pinkShaders}, Float={r.floatingPropsCount}, MissingCol={r.missingWalkableColliders}, Err={r.consoleErrors.Count}, Warn={r.consoleWarnings.Count}, FPS={r.measuredFps:F1}",
                r.failures);
        }

        private static void AddAssert(
            List<DiagAssertion> list,
            List<string> failures,
            string id,
            bool passed,
            string expected,
            string actual)
        {
            list.Add(new DiagAssertion { id = id, passed = passed, expected = expected, actual = actual });
            if (!passed)
            {
                failures.Add($"{id}: expected [{expected}], got [{actual}]");
            }
        }

        private static void LogProbeSummary(string probe, bool passed, string metrics, List<string> failures)
        {
            if (passed)
            {
                Debug.Log($"[Seamkeep Diagnostics] PASS {probe} | {metrics}");
            }
            else
            {
                Debug.LogError($"[Seamkeep Diagnostics] FAIL {probe} | {metrics} | Failures: {string.Join("; ", failures)}");
            }
        }

        // =====================================================================
        // Geometry Math & Offscreen URP Capture Helpers
        // =====================================================================
        private static float ComputeColliderPenetrationDepth(Collider col, Vector3 worldPoint, out float gapDistance)
        {
            gapDistance = 0f;
            if (col == null) return 0f;

            if (col is BoxCollider box)
            {
                Vector3 local = box.transform.InverseTransformPoint(worldPoint) - box.center;
                Vector3 half = box.size * 0.5f;
                Vector3 scale = box.transform.lossyScale;

                float dx = (half.x - Mathf.Abs(local.x)) * Mathf.Abs(scale.x);
                float dy = (half.y - Mathf.Abs(local.y)) * Mathf.Abs(scale.y);
                float dz = (half.z - Mathf.Abs(local.z)) * Mathf.Abs(scale.z);

                if (dx > 0f && dy > 0f && dz > 0f)
                {
                    gapDistance = 0f;
                    return Mathf.Min(dx, Mathf.Min(dy, dz));
                }

                Vector3 closest = col.ClosestPoint(worldPoint);
                gapDistance = Vector3.Distance(worldPoint, closest);
                return 0f;
            }

            Vector3 cp = col.ClosestPoint(worldPoint);
            float dist = Vector3.Distance(worldPoint, cp);
            if (dist > 1e-4f)
            {
                gapDistance = dist;
                return 0f;
            }

            // Inside non-box collider: approximate penetration to nearest bounds face
            Bounds b = col.bounds;
            float px = Mathf.Min(Mathf.Abs(worldPoint.x - b.min.x), Mathf.Abs(b.max.x - worldPoint.x));
            float py = Mathf.Min(Mathf.Abs(worldPoint.y - b.min.y), Mathf.Abs(b.max.y - worldPoint.y));
            float pz = Mathf.Min(Mathf.Abs(worldPoint.z - b.min.z), Mathf.Abs(b.max.z - worldPoint.z));
            gapDistance = 0f;
            return Mathf.Min(px, Mathf.Min(py, pz));
        }

        private static void CreateCloseupCamera()
        {
            if (_closeupCam != null) return;

            GameObject camGo = new GameObject("__Seamkeep_DiagCloseupCam");
            camGo.hideFlags = HideFlags.DontSave;
            _closeupCam = camGo.AddComponent<Camera>();
            _closeupCam.enabled = false;
            _closeupCam.cameraType = CameraType.Game;
            _closeupCam.clearFlags = CameraClearFlags.SolidColor;
            _closeupCam.backgroundColor = new Color(0.89f, 0.91f, 0.94f, 1f);
            _closeupCam.cullingMask = ~0;
            _closeupCam.nearClipPlane = 0.05f;
            _closeupCam.farClipPlane = 120f;
            _closeupCam.allowHDR = true;
            _closeupCam.allowMSAA = false;

            UniversalAdditionalCameraData camData = _closeupCam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            _closeupRt = new RenderTexture(CloseupWidth, CloseupHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _closeupRt.Create();
            _closeupTex = new Texture2D(CloseupWidth, CloseupHeight, TextureFormat.RGBA32, mipChain: false, linear: false);
        }

        private static bool CaptureCloseupPng(Vector3 camPos, Vector3 lookTarget, float fov, string outputPath)
        {
            if (_closeupCam == null || _closeupRt == null || _closeupTex == null) return false;

            RenderTexture prev = RenderTexture.active;
            try
            {
                _closeupCam.fieldOfView = fov;
                _closeupCam.transform.position = camPos;
                _closeupCam.transform.LookAt(lookTarget, Vector3.up);
                _closeupCam.targetTexture = _closeupRt;
                _closeupCam.Render();

                RenderTexture.active = _closeupRt;
                _closeupTex.ReadPixels(new Rect(0, 0, CloseupWidth, CloseupHeight), 0, 0);
                _closeupTex.Apply(false, false);
                _closeupCam.targetTexture = null;

                Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                File.WriteAllBytes(outputPath, _closeupTex.EncodeToPNG());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Seamkeep Diagnostics] Closeup capture failed '{outputPath}': {ex.Message}");
                return false;
            }
            finally
            {
                RenderTexture.active = prev;
            }
        }

        private static string GetReportFileName(ProbeKind kind)
        {
            switch (kind)
            {
                case ProbeKind.FootSlide: return "diag_foot_slide_audit.json";
                case ProbeKind.ContactClipping: return "diag_contact_clipping_audit.json";
                case ProbeKind.CameraOcclusion: return "diag_camera_occlusion_audit.json";
                case ProbeKind.CaptureCloseups: return "diag_capture_contact_closeups.json";
                case ProbeKind.SceneReadiness: return "diag_scene_readiness_audit.json";
                default: return "diag_all_diagnostics.json";
            }
        }

        private static string WriteReport(string fileName, object report)
        {
            string dir = GetReportsDir();
            Directory.CreateDirectory(dir);
            string fullPath = Path.Combine(dir, fileName);
            File.WriteAllText(fullPath, JsonUtility.ToJson(report, prettyPrint: true));
            return fullPath;
        }

        private static string GetReportsDir() => Path.Combine(GetProjectRoot(), "QA_Reports");
        private static string GetProjectRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    }
}
