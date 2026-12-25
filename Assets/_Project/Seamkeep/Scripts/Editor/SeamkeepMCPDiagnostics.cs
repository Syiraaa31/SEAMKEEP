using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using MCPForUnity.Editor.Helpers;
using MCPForUnity.Editor.Tools;
using Newtonsoft.Json.Linq;
using Seamkeep.Core;
using Seamkeep.Core.Save;
using Seamkeep.Gameplay;
using Seamkeep.Player;
using Seamkeep.UI;
using Seamkeep.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Seamkeep.Editor
{
    // =========================================================================
    // SEAMKEEP Lean 3-Probe MCP Tool Registrations (Auto-discovered via TypeCache)
    // =========================================================================

    [McpForUnityTool(
        "seamkeep_core_integrity_audit",
        Description = "Probe #1 (Core Integrity): Verifies 0 Console errors/warnings, 0 missing scripts, 0 missing/pink materials, strictly 1/1 Player_SeamDoll (0 leaked clones, 0 T-Pose in Edit & Play), 1/1 MainCamera & AudioListener & CM_SeamkeepCamera, and valid unique permanent socketIds on all SeamWorldSocketBase components in scene.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 60)]
    public static class SeamkeepCoreIntegrityAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to poll/read result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing.", Required = false)]
            public string scene_path { get; set; }

            [ToolParameter("Whether to enter PlayMode briefly to verify live Animator/T-Pose & runtime integrity (default true).", Required = false, DefaultValue = "true")]
            public bool check_playmode { get; set; } = true;
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.CoreIntegrity, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_locomotion_ik_audit",
        Description = "Probe #2 (Locomotion & IK Regression): Live PlayMode check for Walk/Run/CrouchWalk/Push foot-slide, Push hand/head/chest contact, Crouch ceiling clearance, 4-limb LedgeClimb IK (L140/L200 on Gym), and CinemachineDeoccluder orbit visibility.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 90)]
    public static class SeamkeepLocomotionIkAuditTool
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
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.LocomotionIk, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_perf_budget_audit",
        Description = "Probe #3 (Perf & RTX 2050 Budget): Verifies active tris budget (<= 350k), texture size cap (<= 1024px), shadow-casting light cap (<= 1 dir + <= 2 local), SeamkeepFrameRateConfig MatchMonitor Hz-sync & RigidbodyInterpolation.Interpolate, 0 B/frame hot-path GC check on core scripts, and >= 60 FPS live PlayMode floor.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 60)]
    public static class SeamkeepPerfBudgetAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to poll/read result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing.", Required = false)]
            public string scene_path { get; set; }

            [ToolParameter("Whether to enter PlayMode briefly to measure live FPS & GC stability (default true).", Required = false, DefaultValue = "true")]
            public bool measure_fps { get; set; } = true;
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.PerfBudget, @params);
        }
    }

    // =========================================================================
    // SEAMKEEP Lean 3-Probe Technical Diagnostics Engine (Menu + MCP + JSON)
    // =========================================================================
    [InitializeOnLoad]
    public static class SeamkeepMCPDiagnostics
    {
        public enum ProbeKind
        {
            None = 0,
            CoreIntegrity = 1,
            LocomotionIk = 2,
            PerfBudget = 3,
            All = 99
        }

        private const string PrefPendingProbe = "Seamkeep_Diag_PendingProbe";
        private const string PrefRunningState = "Seamkeep_Diag_RunningState";
        private const string PrefMeasureFps = "Seamkeep_Diag_MeasureFps";
        private const string PrefEditCoreJson = "Seamkeep_Diag_EditCoreJson";

        private const float PlantHeightToleranceUu = 0.06f;
        private const float WalkPushSlipLimitUu = 0.06f;
        private const float RunSlipLimitUu = 0.09f;
        private const float PenetrationLimitUu = 0.025f;
        private const float LedgeHandMaxGapLimitUu = 0.045f;
        private const float LedgeFootWallMaxGapLimitUu = 0.060f;
        private const int MaxActiveTriangles = 350000;
        private const int MaxTextureDimPx = 1024;
        private const int MaxDirectionalShadowLights = 1;
        private const int MaxLocalShadowLights = 2;
        private const float MinTargetFps = 60.0f;
        private const float DrawerNeighborMinClearanceUu = 0.35f;
        private const float CurtainSillMinClearanceUu = 0.15f;
        private const float FootContactMaxGapUu = 0.03f;
        private const float DrawerMinHeadroomUu = 1.85f;
        private const float MinScarfSwingDeg = 12.0f;
        private const float DollFootSoleOffsetUu = 0.055f;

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
        public sealed class EntitySnapshot
        {
            public string mode;
            public int playerSeamDollCount;
            public int dollRigHierarchyCount;
            public int ikRelayCount;
            public int invalidAnimatorCount;
            public int tPoseStuckAnimatorCount;
            public int leakedHiddenDollCount;
            public int mainCameraCount;
            public int audioListenerCount;
            public int cmCameraCount;
            public int duplicateManagerCount;
            public List<string> findings = new List<string>();
        }

        [Serializable]
        public sealed class CoreIntegrityReport
        {
            public string probe = "seamkeep_core_integrity_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public int missingScripts;
            public int missingMaterials;
            public int pinkShaders;
            public int totalWorldSockets;
            public int invalidSocketIdCount;
            public int duplicateSocketIdCount;
            public int preExistingConsoleErrors;
            public int preExistingConsoleWarnings;
            public bool saveRoundTripPassed;
            public string saveRoundTripDetail;
            public bool coreBootstrapInitialized;
            public bool eventBusRoundTripPassed;
            public int interactionSensorCount;
            public int hudControllerCount;
            public bool propOverlapChecked;
            public int propOverlapViolations;
            public float drawerMinNeighborClearanceUu = 99f;
            public bool curtainAuditChecked;
            public int curtainStaticFlags;
            public int curtainLightmapIndex = -1;
            public string curtainShaderName;
            public float curtainWindAmplitude;
            public bool curtainBatchingStatic;
            public bool curtainSelfShadowing;
            public float curtainSillClearanceUu = 99f;
            public bool scarfBonesChecked;
            public bool scarfBonesWeightedValid;
            public string scarfBonesDetail;
            public EntitySnapshot editMode;
            public EntitySnapshot playMode;
            public List<string> materialIssues = new List<string>();
            public List<string> socketIssues = new List<string>();
            public List<string> propOverlapIssues = new List<string>();
            public List<string> curtainIssues = new List<string>();
            public List<string> runtimeConsoleErrors = new List<string>();
            public List<string> runtimeConsoleWarnings = new List<string>();
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class LedgeAuditMetrics
        {
            public string ledgeName;
            public float targetTopY;
            public bool completed;
            public int handSamples;
            public float leftHandMaxPenUu;
            public float rightHandMaxPenUu;
            public float leftHandMaxGapUu;
            public float rightHandMaxGapUu;
            public int wallFootSamples;
            public float wallFootMinGapUu = 99f;
            public float wallFootMaxGapUu;
            public float limbBodyMaxPenUu;
            public float finishMinFootY = 99f;
            public float finishFootTopGapUu;
            public float exitPopUu;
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
        public sealed class LocomotionIkReport
        {
            public string probe = "seamkeep_locomotion_ik_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public float walkMaxSlipUu;
            public float runMaxSlipUu;
            public float crouchWalkMaxSlipUu;
            public bool pushTested;
            public bool pushEntered;
            public float pushMaxSlipUu;
            public float pushBraceBlockMoveUu;
            public float pushTotalBlockMoveUu;
            public float pushLeftHandMaxPenUu;
            public float pushRightHandMaxPenUu;
            public float pushHeadMaxPenUu;
            public float pushChestMaxPenUu;
            public float crouchHeadCeilingMaxPenUu;
            public int animatorIkCalls;
            public bool ledgeTested;
            public LedgeAuditMetrics ledge140 = new LedgeAuditMetrics { ledgeName = "Ledge_BookStack_140", targetTopY = 1.40f };
            public LedgeAuditMetrics ledge200 = new LedgeAuditMetrics { ledgeName = "Ledge_BookStack_200", targetTopY = 2.00f };
            public int cameraAnglesChecked;
            public int cameraOccludedAngles;
            public int cameraNearPlaneClips;
            public bool footContactTested;
            public float rugVisualMaxY;
            public float rugBootBottomY;
            public float rugFootMaxGapUu;
            public bool drawerWalkInTested;
            public bool drawerWalkInReached;
            public string drawerBlockerColliderName;
            public float drawerHeadroomUu;
            public float drawerFootMaxGapUu;
            public bool scarfSwingTested;
            public float maxScarfAngleDeg;
            public List<CameraAngleSample> cameraSamples = new List<CameraAngleSample>();
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class PerfBudgetReport
        {
            public string probe = "seamkeep_perf_budget_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public int activeTriangles;
            public int maxSceneTexturePx;
            public int oversizedTextureCount;
            public int directionalShadowLights;
            public int localShadowLights;
            public bool frameRateConfigPresent;
            public string configuredFrameRateMode;
            public int pushableRigidbodiesChecked;
            public int nonInterpolatedRigidbodies;
            public int hotPathGcViolationsCount;
            public int steadyStateGen0Collections;
            public bool fpsMeasured;
            public float measuredFps;
            public List<string> budgetIssues = new List<string>();
            public List<string> gcIssues = new List<string>();
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class CombinedDiagnosticsReport
        {
            public string probe = "seamkeep_all_lean_diagnostics";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public CoreIntegrityReport coreIntegrity;
            public LocomotionIkReport locomotionIk;
            public PerfBudgetReport perfBudget;
            public List<string> failures = new List<string>();
        }

        // =====================================================================
        // Menu Items (Tools/Seamkeep/QA/*)
        // =====================================================================
        [MenuItem("Tools/Seamkeep/QA/1. Core Integrity Audit", false, 30)]
        public static void MenuCoreIntegrityAudit() => StartProbe(ProbeKind.CoreIntegrity, null, true);

        [MenuItem("Tools/Seamkeep/QA/2. Locomotion & IK Audit", false, 31)]
        public static void MenuLocomotionIkAudit() => StartProbe(ProbeKind.LocomotionIk, null, true);

        [MenuItem("Tools/Seamkeep/QA/3. Perf & Budget Audit", false, 32)]
        public static void MenuPerfBudgetAudit() => StartProbe(ProbeKind.PerfBudget, null, true);

        [MenuItem("Tools/Seamkeep/QA/Purge Leaked Doll Clones", false, 40)]
        public static void MenuPurgeLeakedClones()
        {
            int removed = PurgeLeakedDollClonesOnly();
            Debug.Log($"[Seamkeep Diagnostics] Purged {removed} leaked non-preview doll clone(s).");
        }

        [MenuItem("Tools/Seamkeep/QA/Run All 3 Lean Probes", false, 45)]
        public static void MenuRunAllDiagnostics() => StartProbe(ProbeKind.All, null, true);

        // =====================================================================
        // Public Idempotent Pre-Spawn Doll Sanitizer (Used by Gym & LookDev)
        // =====================================================================
        public static int PurgeExistingDollsAndLeakedClones()
        {
            int destroyed = 0;
            Scene activeScene = SceneManager.GetActiveScene();
            HashSet<GameObject> toDestroy = new HashSet<GameObject>();

            SeamDollController[] controllers = UnityEngine.Object.FindObjectsByType<SeamDollController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < controllers.Length; i++)
            {
                if (controllers[i] != null) toDestroy.Add(controllers[i].transform.root.gameObject);
            }

            if (activeScene.IsValid())
            {
                GameObject[] roots = activeScene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    GameObject root = roots[r];
                    if (root == null) continue;
                    if (IsDollHierarchyName(root.name) || root.GetComponentInChildren<SeamDollAnimatorIKRelay>(true) != null)
                    {
                        toDestroy.Add(root);
                    }
                }
            }

            CollectLeakedNonPreviewDollRoots(toDestroy);

            foreach (GameObject go in toDestroy)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                    destroyed++;
                }
            }

            return destroyed;
        }

        public static int PurgeLeakedDollClonesOnly()
        {
            HashSet<GameObject> leaked = new HashSet<GameObject>();
            CollectLeakedNonPreviewDollRoots(leaked);
            int removed = 0;
            foreach (GameObject go in leaked)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                    removed++;
                }
            }

            return removed;
        }

        private static void CollectLeakedNonPreviewDollRoots(HashSet<GameObject> targetSet)
        {
            SkinnedMeshRenderer[] allSmrs = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>();
            for (int i = 0; i < allSmrs.Length; i++)
            {
                SkinnedMeshRenderer smr = allSmrs[i];
                if (smr == null || EditorUtility.IsPersistent(smr)) continue;
                GameObject root = smr.transform.root.gameObject;
                if (root == null || EditorUtility.IsPersistent(root)) continue;
                if (EditorSceneManager.IsPreviewScene(root.scene)) continue;

                if (!root.scene.IsValid() && (IsDollHierarchyName(root.name) || IsDollHierarchyName(smr.name)))
                {
                    targetSet.Add(root);
                }
            }

            Animator[] allAnims = Resources.FindObjectsOfTypeAll<Animator>();
            for (int i = 0; i < allAnims.Length; i++)
            {
                Animator anim = allAnims[i];
                if (anim == null || EditorUtility.IsPersistent(anim)) continue;
                GameObject root = anim.transform.root.gameObject;
                if (root == null || EditorUtility.IsPersistent(root)) continue;
                if (EditorSceneManager.IsPreviewScene(root.scene)) continue;

                if (!root.scene.IsValid() && (IsDollHierarchyName(root.name) || IsDollHierarchyName(anim.name)))
                {
                    targetSet.Add(root);
                }
            }
        }

        private static bool IsDollHierarchyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("SeamDoll", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("CC0_SourceAvatar", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // =====================================================================
        // MCP Tool Entry Point
        // =====================================================================
        public static object HandleMcpToolCommand(ProbeKind kind, JObject @params)
        {
            string action = (@params?["action"]?.ToString() ?? "run").Trim().ToLowerInvariant();
            string scenePath = @params?["scene_path"]?.ToString();
            bool measureFps = @params?["measure_fps"] == null || @params["measure_fps"].ToObject<bool>();
            bool checkPlayMode = @params?["check_playmode"] == null || @params["check_playmode"].ToObject<bool>();

            if (action == "status")
            {
                return BuildStatusResponse(kind);
            }

            if (action != "run")
            {
                return new ErrorResponse($"Unsupported action '{action}'. Use 'run' or 'status'.");
            }

            if (kind == ProbeKind.CoreIntegrity && !checkPlayMode && !EditorApplication.isPlaying)
            {
                if (!EnsureSceneOpen(scenePath, requireDoll: false, out string openErr))
                {
                    return new ErrorResponse(openErr);
                }

                CoreIntegrityReport rep = RunStaticCoreIntegrityChecks();
                EvaluateCoreIntegrityReport(rep);
                string path = WriteReport(GetReportFileName(ProbeKind.CoreIntegrity), rep);
                return BuildFinalMcpResult(rep.passed, $"Core integrity audit (EditMode) {(rep.passed ? "PASSED" : "HARD-FAILED")}.", path, rep);
            }

            if (kind == ProbeKind.PerfBudget && !measureFps && !EditorApplication.isPlaying)
            {
                if (!EnsureSceneOpen(scenePath, requireDoll: false, out string openErr))
                {
                    return new ErrorResponse(openErr);
                }

                PerfBudgetReport rep = RunStaticPerfBudgetChecks();
                EvaluatePerfBudgetReport(rep);
                string path = WriteReport(GetReportFileName(ProbeKind.PerfBudget), rep);
                return BuildFinalMcpResult(rep.passed, $"Perf budget audit (static) {(rep.passed ? "PASSED" : "HARD-FAILED")}.", path, rep);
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

            bool requireDoll = kind == ProbeKind.LocomotionIk;
            if (!EditorApplication.isPlaying)
            {
                if (!EnsureSceneOpen(scenePath, requireDoll, out error))
                {
                    Debug.LogError($"[Seamkeep Diagnostics] {error}");
                    return false;
                }

                if (kind == ProbeKind.CoreIntegrity || kind == ProbeKind.All)
                {
                    CoreIntegrityReport editCore = RunStaticCoreIntegrityChecks();
                    EditorPrefs.SetString(PrefEditCoreJson, JsonUtility.ToJson(editCore));
                }
                else
                {
                    EditorPrefs.DeleteKey(PrefEditCoreJson);
                }
            }

            if (File.Exists(reportPath))
            {
                File.Delete(reportPath);
            }

            EditorPrefs.SetInt(PrefPendingProbe, (int)kind);
            EditorPrefs.SetString(PrefRunningState, "starting");
            EditorPrefs.SetBool(PrefMeasureFps, measureFps);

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
        // PlayMode Lifecycle (Survives Domain Reload via EditorPrefs)
        // =====================================================================
        private enum Stage
        {
            None = 0,
            Warmup,
            CoreIntegrity_Play,
            Loco_Walk,
            Loco_Run,
            Loco_CrouchWalk,
            Loco_FootContact,
            Loco_DrawerWalkIn,
            Loco_Push,
            Loco_CrouchCeiling,
            Loco_Ledge140,
            Loco_Ledge200,
            Loco_CameraOpen,
            Loco_CameraTunnel,
            Perf_FpsAndGc,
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
        private static Transform _leftLowerLeg;
        private static Transform _rightLowerLeg;
        private static Transform _leftHand;
        private static Transform _rightHand;
        private static Transform _head;
        private static Transform _chest;
        private static PushableProp _pushBox;
        private static Collider _pushCollider;
        private static Rigidbody _pushRb;
        private static Vector3 _pushBoxInitialPos;
        private static Quaternion _pushBoxInitialRot;

        private static CoreIntegrityReport _coreReport;
        private static LocomotionIkReport _locoReport;
        private static PerfBudgetReport _perfReport;

        private static FootSlipTracker _slipTracker;
        private static Vector3 _pushStartPos;
        private static bool _pushBraceSampled;
        private static Vector3 _pushBraceRefPos;
        private static bool _ledgeJumpSent;
        private static bool _ledgeSawClimb;
        private static Collider _activeLedgeCollider;
        private static int _camAngleIndex;
        private static float _camAngleTimer;
        private static float _fpsAccumTime;
        private static int _fpsFrames;
        private static int _gen0StartCount;
        private static bool _fpsSamplingStarted;
        private static GameObject _drawerTrayObj;
        private static GameObject _rugObj;
        private static SeamDollSecondaryMotion _secondaryMotion;
        private static float _drawerWalkTargetZ;
        private static float _drawerWalkLastZ;
        private static float _drawerWalkStallTimer;
        private static bool _drawerWalkSettling;
        private static float _drawerWalkSettleTimer;

        private static readonly float[] OrbitAngles = { 0f, 90f, 180f, 270f };
        private static readonly RaycastHit[] DiagRayBuffer = new RaycastHit[8];
        private static readonly Collider[] DiagOverlapBuffer = new Collider[8];

        private static bool IsGymScene => string.Equals(SceneManager.GetActiveScene().name, "Gym_MovementTest", StringComparison.Ordinal);

        static SeamkeepMCPDiagnostics()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                int pendingInt = EditorPrefs.GetInt(PrefPendingProbe, 0);
                if (pendingInt == 0) return;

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
            _secondaryMotion = _doll != null ? _doll.GetComponent<SeamDollSecondaryMotion>() : null;
            _animator = _doll != null ? _doll.GetComponentInChildren<Animator>() : null;

            if (_animator != null && _animator.isHuman)
            {
                _leftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                _leftLowerLeg = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                _rightLowerLeg = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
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

            _coreReport = null;
            _locoReport = null;
            _perfReport = null;

            _stageQueue = new Queue<Stage>();
            _stageQueue.Enqueue(Stage.Warmup);

            if (kind == ProbeKind.CoreIntegrity || kind == ProbeKind.All)
            {
                string editJson = EditorPrefs.GetString(PrefEditCoreJson, string.Empty);
                _coreReport = !string.IsNullOrEmpty(editJson)
                    ? JsonUtility.FromJson<CoreIntegrityReport>(editJson)
                    : RunStaticCoreIntegrityChecks();
                _stageQueue.Enqueue(Stage.CoreIntegrity_Play);
            }

            if (kind == ProbeKind.LocomotionIk || kind == ProbeKind.All)
            {
                _locoReport = new LocomotionIkReport { timestampUtc = nowUtc, sceneName = sceneName };
                _stageQueue.Enqueue(Stage.Loco_Walk);
                _stageQueue.Enqueue(Stage.Loco_Run);
                _stageQueue.Enqueue(Stage.Loco_CrouchWalk);
                _stageQueue.Enqueue(Stage.Loco_FootContact);
                if (GameObject.Find("Bed_Drawer_AjarTray") != null)
                {
                    _stageQueue.Enqueue(Stage.Loco_DrawerWalkIn);
                }

                if (_pushBox != null)
                {
                    _locoReport.pushTested = true;
                    _stageQueue.Enqueue(Stage.Loco_Push);
                }

                if (IsGymScene)
                {
                    _locoReport.ledgeTested = true;
                    _stageQueue.Enqueue(Stage.Loco_CrouchCeiling);
                    _stageQueue.Enqueue(Stage.Loco_Ledge140);
                    _stageQueue.Enqueue(Stage.Loco_Ledge200);
                }

                _stageQueue.Enqueue(Stage.Loco_CameraOpen);
                if (IsGymScene)
                {
                    _stageQueue.Enqueue(Stage.Loco_CameraTunnel);
                }
            }

            if (kind == ProbeKind.PerfBudget || kind == ProbeKind.All)
            {
                _perfReport = RunStaticPerfBudgetChecks();
                if (measureFps)
                {
                    _stageQueue.Enqueue(Stage.Perf_FpsAndGc);
                }
            }

            _stageQueue.Enqueue(Stage.Finalize);

            if (_input != null) _input.SetVirtualInputEnabled(true);
            Application.runInBackground = true;
            Time.timeScale = 1.0f;
            _active = true;
            _lastFrame = -1;
            Application.logMessageReceived += HandleDiagnosticLog;
            EditorApplication.update += TickDiagnostics;

            AdvanceStage();
            Debug.Log($"[Seamkeep Diagnostics] Started lean probe: {kind} on scene '{sceneName}'");
        }

        private static void CleanupPlayModeDiagnostics()
        {
            _active = false;
            EditorApplication.update -= TickDiagnostics;
            Application.logMessageReceived -= HandleDiagnosticLog;
            Time.timeScale = 1.0f;
            if (_input != null) _input.SetVirtualInputEnabled(false);
        }

        private static void HandleDiagnosticLog(string condition, string stackTrace, LogType type)
        {
            if (_coreReport == null) return;
            if (condition != null && condition.StartsWith("[Seamkeep Diagnostics]", StringComparison.Ordinal)) return;

            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _coreReport.runtimeConsoleErrors.Add($"[{type}] {condition}");
            }
            else if (type == LogType.Warning)
            {
                _coreReport.runtimeConsoleWarnings.Add($"[Warning] {condition}");
            }
        }

        private static void TickDiagnostics()
        {
            if (!_active || !EditorApplication.isPlaying) return;
            if (Time.frameCount == _lastFrame) return;
            _lastFrame = Time.frameCount;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _stageTime += dt;

            switch (_stage)
            {
                case Stage.Warmup:
                    if (_stageTime >= 0.25f) AdvanceStage();
                    break;
                case Stage.CoreIntegrity_Play:
                    TickCoreIntegrityPlay();
                    break;
                case Stage.Loco_Walk:
                    TickWalk();
                    break;
                case Stage.Loco_Run:
                    TickRun();
                    break;
                case Stage.Loco_CrouchWalk:
                    TickCrouchWalk();
                    break;
                case Stage.Loco_FootContact:
                    TickFootContact();
                    break;
                case Stage.Loco_DrawerWalkIn:
                    TickDrawerWalkIn();
                    break;
                case Stage.Loco_Push:
                    TickPush();
                    break;
                case Stage.Loco_CrouchCeiling:
                    TickCrouchCeiling();
                    break;
                case Stage.Loco_Ledge140:
                    TickLedge(_locoReport.ledge140, isHigh200: false);
                    break;
                case Stage.Loco_Ledge200:
                    TickLedge(_locoReport.ledge200, isHigh200: true);
                    break;
                case Stage.Loco_CameraOpen:
                    TickCameraSweep(isTunnel: false, dt);
                    break;
                case Stage.Loco_CameraTunnel:
                    TickCameraSweep(isTunnel: true, dt);
                    break;
                case Stage.Perf_FpsAndGc:
                    TickPerfFpsAndGc();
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
                case Stage.CoreIntegrity_Play:
                    if (_input != null) _input.SetVirtualInput(default);
                    break;
                case Stage.Loco_Walk:
                case Stage.Loco_Run:
                case Stage.Loco_CrouchWalk:
                    SetupOpenRunway(facingYaw: 90f);
                    _slipTracker.Reset();
                    break;
                case Stage.Loco_FootContact:
                    _rugObj = GameObject.Find("Rug_StripedCenter");
                    SetupRugFootContactSpot();
                    if (_input != null) _input.SetVirtualInput(default);
                    break;
                case Stage.Loco_DrawerWalkIn:
                    _drawerTrayObj = GameObject.Find("Bed_Drawer_AjarTray");
                    _rugObj = GameObject.Find("Rug_StripedCenter");
                    SetupDrawerWalkInOutsideSpot();
                    break;
                case Stage.Loco_Push:
                    SetupPushScenario();
                    _slipTracker.Reset();
                    _pushBraceSampled = false;
                    break;
                case Stage.Loco_CrouchCeiling:
                    SetupCrouchTunnelScenario();
                    break;
                case Stage.Loco_Ledge140:
                    SetupLedgeScenario(isHigh200: false);
                    _ledgeJumpSent = false;
                    _ledgeSawClimb = false;
                    break;
                case Stage.Loco_Ledge200:
                    SetupLedgeScenario(isHigh200: true);
                    _ledgeJumpSent = false;
                    _ledgeSawClimb = false;
                    break;
                case Stage.Loco_CameraOpen:
                    SetupOpenCameraSpot();
                    _camAngleIndex = 0;
                    _camAngleTimer = 0f;
                    if (_camRig != null) _camRig.SetOrbitalYaw(OrbitAngles[0]);
                    break;
                case Stage.Loco_CameraTunnel:
                    SetupTunnelCameraSpot();
                    _camAngleIndex = 0;
                    _camAngleTimer = 0f;
                    if (_camRig != null) _camRig.SetOrbitalYaw(OrbitAngles[0]);
                    break;
                case Stage.Perf_FpsAndGc:
                    if (_input != null) _input.SetVirtualInput(default);
                    _fpsAccumTime = 0f;
                    _fpsFrames = 0;
                    _fpsSamplingStarted = false;
                    break;
            }
        }

        // =====================================================================
        // Probe #1: Core Integrity Audit (Edit + Play Mode)
        // =====================================================================
        private static CoreIntegrityReport RunStaticCoreIntegrityChecks()
        {
            Scene scene = SceneManager.GetActiveScene();
            CoreIntegrityReport rep = new CoreIntegrityReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                sceneName = scene.IsValid() ? scene.name : "<invalid>"
            };

            if (!scene.IsValid())
            {
                rep.failures.Add("Active scene is invalid.");
                return rep;
            }

            GetEditorConsoleCounts(out rep.preExistingConsoleErrors, out rep.preExistingConsoleWarnings);

            // 1. Missing scripts & missing/pink materials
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
                    if (rend == null || rend is ParticleSystemRenderer) continue;

                    Material[] mats = rend.sharedMaterials;
                    if (mats == null || mats.Length == 0)
                    {
                        rep.missingMaterials++;
                        rep.materialIssues.Add($"{go.name}: no materials");
                        continue;
                    }

                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null)
                        {
                            rep.missingMaterials++;
                            rep.materialIssues.Add($"{go.name}: null material slot {m}");
                        }
                        else if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader" || !mat.shader.isSupported)
                        {
                            rep.pinkShaders++;
                            rep.materialIssues.Add($"{go.name}: invalid/pink shader '{(mat.shader != null ? mat.shader.name : "null")}'");
                        }
                    }
                }
            }

            // 2. ERD Semantic Socket permanent socketId validity & uniqueness
            SeamWorldSocketBase[] sockets = UnityEngine.Object.FindObjectsByType<SeamWorldSocketBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            rep.totalWorldSockets = sockets.Length;
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < sockets.Length; i++)
            {
                SeamWorldSocketBase sock = sockets[i];
                if (sock == null) continue;
                if (!sock.HasValidSocketId)
                {
                    rep.invalidSocketIdCount++;
                    rep.socketIssues.Add($"{sock.name} ({sock.GetType().Name}): empty/whitespace socketId");
                }
                else
                {
                    string normalized = sock.SocketId.Trim();
                    if (!seenIds.Add(normalized))
                    {
                        rep.duplicateSocketIdCount++;
                        rep.socketIssues.Add($"{sock.name}: duplicate socketId '{normalized}'");
                    }
                }
            }

            // 3. Automated in-memory + disk SeamSaveService JSON round-trip & .bak recovery test
            RunSaveServiceRoundTripSelfTest(rep);

            // 3b. Phase 4R-2.7 / 4R-2.8 Zero-Blindspot Audits: Prop Overlap, Curtain Cleanliness & Weighted Scarf Bones
            RunPropOverlapAudit(rep);
            RunCurtainClearanceAudit(rep);
            RunScarfWeightedBoneAudit(rep);

            // 4. EditMode entity snapshot
            rep.editMode = CaptureEntitySnapshot(isPlayMode: false);
            return rep;
        }

        private static void RunPropOverlapAudit(CoreIntegrityReport rep)
        {
            List<Bounds> drawerBounds = new List<Bounds>();
            List<(string name, Bounds b)> neighborBounds = new List<(string, Bounds)>();

            Renderer[] allRends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allRends.Length; i++)
            {
                Renderer r = allRends[i];
                if (r == null || !r.enabled) continue;
                string n = r.name;
                if (n.StartsWith("Bed_Drawer_Ajar", StringComparison.OrdinalIgnoreCase))
                {
                    drawerBounds.Add(r.bounds);
                }
                else if (n.StartsWith("Pillow_Floor", StringComparison.OrdinalIgnoreCase))
                {
                    neighborBounds.Add((n, r.bounds));
                }
                else if (n.StartsWith("Plush_BlueBunny", StringComparison.OrdinalIgnoreCase)
                    || (r.transform.parent != null && string.Equals(r.transform.parent.name, "Bulu_LivingPlush", StringComparison.OrdinalIgnoreCase)))
                {
                    neighborBounds.Add((n, r.bounds));
                }
            }

            if (drawerBounds.Count == 0) return;

            rep.propOverlapChecked = true;
            float minClearance = 99f;
            for (int d = 0; d < drawerBounds.Count; d++)
            {
                Bounds db = drawerBounds[d];
                for (int n = 0; n < neighborBounds.Count; n++)
                {
                    Bounds nb = neighborBounds[n].b;
                    float dist = ComputeBoundsDistance(db, nb);
                    if (dist < minClearance) minClearance = dist;
                    if (db.Intersects(nb) || dist < DrawerNeighborMinClearanceUu)
                    {
                        rep.propOverlapViolations++;
                        rep.propOverlapIssues.Add($"Bed_Drawer_Ajar* vs {neighborBounds[n].name}: clearance={dist:F3} UU (min {DrawerNeighborMinClearanceUu:F2} UU)");
                    }
                }
            }

            rep.drawerMinNeighborClearanceUu = minClearance;
        }

        private static void RunCurtainClearanceAudit(CoreIntegrityReport rep)
        {
            GameObject curtainGo = GameObject.Find("Curtain_Window");
            if (curtainGo == null) return;
            Renderer curtainRend = curtainGo.GetComponent<Renderer>();
            if (curtainRend == null || !curtainRend.enabled) return;

            rep.curtainAuditChecked = true;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(curtainGo);
            rep.curtainStaticFlags = (int)flags;
            rep.curtainBatchingStatic = (flags & StaticEditorFlags.BatchingStatic) != 0;
            rep.curtainLightmapIndex = curtainRend.lightmapIndex;
            rep.curtainShaderName = curtainRend.sharedMaterial != null && curtainRend.sharedMaterial.shader != null
                ? curtainRend.sharedMaterial.shader.name
                : "<null>";
            rep.curtainWindAmplitude = curtainRend.sharedMaterial != null && curtainRend.sharedMaterial.HasProperty("_WindAmplitude")
                ? curtainRend.sharedMaterial.GetFloat("_WindAmplitude")
                : 0f;

            if (rep.curtainStaticFlags != 0)
            {
                rep.curtainIssues.Add($"Curtain_Window StaticEditorFlags={flags} ({rep.curtainStaticFlags}) — must be 0 (no ContributeGI, no BatchingStatic).");
            }
            if (rep.curtainLightmapIndex != -1)
            {
                rep.curtainIssues.Add($"Curtain_Window lightmapIndex={rep.curtainLightmapIndex} (must be -1).");
            }
            if (!string.Equals(rep.curtainShaderName, "Seamkeep/SoftCurtainWind", StringComparison.Ordinal))
            {
                rep.curtainIssues.Add($"Curtain_Window uses shader '{rep.curtainShaderName}' instead of 'Seamkeep/SoftCurtainWind'.");
            }
            if (rep.curtainWindAmplitude < 0.30f)
            {
                rep.curtainIssues.Add($"Curtain_Window _WindAmplitude={rep.curtainWindAmplitude:F2} < 0.30 UU.");
            }

            rep.curtainSelfShadowing = curtainRend.shadowCastingMode != ShadowCastingMode.Off || curtainRend.receiveShadows;
            if (rep.curtainSelfShadowing)
            {
                rep.curtainIssues.Add($"Curtain_Window self-shadows (shadowCastingMode={curtainRend.shadowCastingMode}, receiveShadows={curtainRend.receiveShadows}).");
            }

            GameObject sillGo = GameObject.Find("Window_Sill");
            Renderer sillRend = sillGo != null ? sillGo.GetComponent<Renderer>() : null;
            if (sillRend != null)
            {
                float clearance = curtainRend.bounds.min.y - sillRend.bounds.max.y;
                rep.curtainSillClearanceUu = clearance;
                if (clearance < CurtainSillMinClearanceUu)
                {
                    rep.curtainIssues.Add($"Curtain_Window bottom ({curtainRend.bounds.min.y:F3}) clips/crowds Window_Sill top ({sillRend.bounds.max.y:F3}): clearance={clearance:F3} UU < {CurtainSillMinClearanceUu:F2} UU.");
                }
            }
        }

        private static void RunScarfWeightedBoneAudit(CoreIntegrityReport rep)
        {
            GameObject player = GameObject.Find("Player_SeamDoll");
            if (player == null) return;
            SeamDollSecondaryMotion sec = player.GetComponent<SeamDollSecondaryMotion>();
            SkinnedMeshRenderer smr = player.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null || smr.sharedMesh == null) return;

            rep.scarfBonesChecked = true;
            if (sec == null)
            {
                rep.scarfBonesWeightedValid = false;
                rep.scarfBonesDetail = "Missing SeamDollSecondaryMotion component";
                return;
            }

            SerializedObject so = new SerializedObject(sec);
            Transform tL = so.FindProperty("scarfLeftBone")?.objectReferenceValue as Transform;
            Transform tR = so.FindProperty("scarfRightBone")?.objectReferenceValue as Transform;
            Transform tP = so.FindProperty("beaniePomBone")?.objectReferenceValue as Transform;

            int wL = CountWeightedVertsForBone(smr, tL != null ? tL.name : null);
            int wR = CountWeightedVertsForBone(smr, tR != null ? tR.name : null);
            int wP = CountWeightedVertsForBone(smr, tP != null ? tP.name : null);

            rep.scarfBonesWeightedValid = tL != null && tR != null && tP != null && wL > 0 && wR > 0 && wP > 0;
            rep.scarfBonesDetail = $"L={(tL != null ? tL.name : "NULL")}({wL}v), R={(tR != null ? tR.name : "NULL")}({wR}v), Pom={(tP != null ? tP.name : "NULL")}({wP}v)";
        }

        private static int CountWeightedVertsForBone(SkinnedMeshRenderer smr, string boneName)
        {
            if (smr == null || smr.sharedMesh == null || string.IsNullOrEmpty(boneName)) return 0;
            Transform[] bones = smr.bones;
            int idx = Array.FindIndex(bones, b => b != null && string.Equals(b.name, boneName, StringComparison.Ordinal));
            if (idx < 0) return 0;
            BoneWeight[] weights = smr.sharedMesh.boneWeights;
            int count = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight bw = weights[i];
                if ((bw.boneIndex0 == idx && bw.weight0 > 0f)
                    || (bw.boneIndex1 == idx && bw.weight1 > 0f)
                    || (bw.boneIndex2 == idx && bw.weight2 > 0f)
                    || (bw.boneIndex3 == idx && bw.weight3 > 0f))
                {
                    count++;
                }
            }
            return count;
        }

        private static float ComputeBoundsDistance(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
            float dy = Mathf.Max(0f, Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y));
            float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static void RunSaveServiceRoundTripSelfTest(CoreIntegrityReport rep)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "Seamkeep_SaveSelfTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                const int testSlot = 99;
                const int legacyV1Slot = 98;

                // -------------------------------------------------------------
                // Part A: Full Schema v2 Round-Trip + Atomic .tmp -> .bak Test
                // -------------------------------------------------------------
                SeamSaveService writer = new SeamSaveService(tempDir);
                writer.ResetInMemoryState();
                writer.CurrentData.activeHouseZoneId = "zone.hallway";
                writer.CurrentData.currentDayIndex = 7;
                writer.CurrentData.currentTimeOfDay = "Evening";
                writer.CurrentData.currentWeather = "Rain";
                writer.SetStoryChapter(2, "beat.bedroom.bulu_met");
                writer.SetFlag("bedroom.stitch.fort_flap", true);
                writer.SetFlag("bedroom.sidequest.broken_toy", true);
                writer.RecordQuietPerch("bedroom.quiet.window_sill");
                writer.AddScrap("scrap.spring.pen", 4);
                writer.AddScrap("scrap.button.brass", 2);
                writer.SaveToyBlueprint(new SeamToyBlueprintData
                {
                    toyId = "toy.custom.pip",
                    customName = "Pip",
                    corePartId = "core.musicbox",
                    chassisPartId = "chassis.teacup",
                    locomotionPartId = "loco.spider_legs",
                    utilityPartId = "utility.magnet",
                    cosmeticStickerId = "sticker.star_gold",
                    threadColorHex = "#D98C3B"
                });
                writer.UpsertPlacedBaseItem(new SeamPlacedBaseItemData
                {
                    instanceId = "baseitem.sponge_01",
                    propDefId = "baseprop.sponge_bed",
                    zoneId = "zone.bedroom",
                    posX = 3.25f,
                    posY = 0.20f,
                    posZ = 9.50f,
                    rotY = 35.0f,
                    scale = 1.0f
                });
                writer.UpsertToyRosterEntry(new SeamToyRosterEntry
                {
                    toyId = "toy.tin_drummer",
                    displayName = "Tika",
                    archetype = "ClockworkScout",
                    homeZoneId = "zone.bedroom",
                    assignedRole = SeamToyRole.Guard,
                    isBroken = false,
                    isRestored = true,
                    trustLevel = 3
                });
                writer.CurrentData.settings = new SeamPlayerSettingsData
                {
                    frameRateMode = SeamkeepFrameRateMode.MatchMonitor,
                    dofMode = SeamDofQualityMode.SoftGaussian,
                    enableSubtleMotionBlur = false,
                    masterVolume = 0.90f,
                    musicVolume = 0.75f,
                    sfxVolume = 0.88f
                };

                bool savedFirst = writer.SaveSlot(testSlot);
                bool savedSecond = writer.SaveSlot(testSlot);

                SeamSaveService reader = new SeamSaveService(tempDir);
                bool loadedPrimary = reader.LoadSlot(testSlot);
                SeamSaveData d = reader.CurrentData;

                bool hasBuluV2 = reader.TryGetToyRosterEntry(SeamSaveData.CanonBuluToyId, out SeamToyRosterEntry buluV2)
                    && buluV2.displayName == "Bulu" && buluV2.isBroken;
                bool hasRecruitV2 = reader.TryGetToyRosterEntry("toy.tin_drummer", out SeamToyRosterEntry tikaV2)
                    && tikaV2.isRestored && tikaV2.assignedRole == SeamToyRole.Guard && tikaV2.trustLevel == 3;

                bool v2Match = savedFirst && savedSecond && loadedPrimary
                    && d.schemaVersion == SeamSaveData.CurrentSchemaVersion
                    && d.activeHouseZoneId == "zone.hallway"
                    && d.storyChapterIndex == 2
                    && reader.HasDiscoveredStoryBeat("beat.bedroom.bulu_met")
                    && d.currentDayIndex == 7
                    && d.currentTimeOfDay == "Evening"
                    && d.currentWeather == "Rain"
                    && reader.HasFlag("bedroom.stitch.fort_flap")
                    && reader.HasFlag("bedroom.sidequest.broken_toy")
                    && reader.HasDiscoveredQuietPerch("bedroom.quiet.window_sill")
                    && reader.GetScrapCount("scrap.spring.pen") == 4
                    && reader.GetScrapCount("scrap.button.brass") == 2
                    && d.toyBlueprints.Count == 1
                    && d.toyBlueprints[0].toyId == "toy.custom.pip"
                    && d.toyBlueprints[0].customName == "Pip"
                    && d.toyBlueprints[0].corePartId == "core.musicbox"
                    && d.toyBlueprints[0].chassisPartId == "chassis.teacup"
                    && d.toyBlueprints[0].locomotionPartId == "loco.spider_legs"
                    && d.toyBlueprints[0].utilityPartId == "utility.magnet"
                    && d.toyBlueprints[0].cosmeticStickerId == "sticker.star_gold"
                    && d.toyBlueprints[0].threadColorHex == "#D98C3B"
                    && d.placedBaseItems.Count == 1
                    && d.placedBaseItems[0].instanceId == "baseitem.sponge_01"
                    && d.placedBaseItems[0].propDefId == "baseprop.sponge_bed"
                    && Mathf.Approximately(d.placedBaseItems[0].rotY, 35.0f)
                    && hasBuluV2 && hasRecruitV2
                    && d.settings.frameRateMode == SeamkeepFrameRateMode.MatchMonitor
                    && d.settings.dofMode == SeamDofQualityMode.SoftGaussian
                    && !d.settings.enableSubtleMotionBlur
                    && Mathf.Approximately(d.settings.masterVolume, 0.90f)
                    && Mathf.Approximately(d.settings.musicVolume, 0.75f)
                    && Mathf.Approximately(d.settings.sfxVolume, 0.88f);

                // -------------------------------------------------------------
                // Part B: Schema v1 -> v2 Lossless Migration Test
                // -------------------------------------------------------------
                Directory.CreateDirectory(tempDir);
                string v1Json = "{\n"
                    + "  \"schemaVersion\": 1,\n"
                    + "  \"activeHouseZoneId\": \"zone.bedroom\",\n"
                    + "  \"currentDayIndex\": 3,\n"
                    + "  \"completedWorldFlags\": [\"bedroom.stitch.curtain_hem\"],\n"
                    + "  \"toyBlueprints\": [\n"
                    + "    {\n"
                    + "      \"toyId\": \"toy.legacy.v1\",\n"
                    + "      \"customName\": \"Bolt\",\n"
                    + "      \"chassisPartId\": \"chassis.box\",\n"
                    + "      \"locomotionPartId\": \"loco.wheels\",\n"
                    + "      \"powerPartId\": \"core.spring_windup\",\n"
                    + "      \"toolPartId\": \"utility.micro_lamp\"\n"
                    + "    }\n"
                    + "  ]\n"
                    + "}";
                File.WriteAllText(reader.GetSlotPath(legacyV1Slot), v1Json);

                SeamSaveService migratorReader = new SeamSaveService(tempDir);
                bool loadedV1 = migratorReader.LoadSlot(legacyV1Slot);
                SeamSaveData md = migratorReader.CurrentData;
                bool v1Migrated = loadedV1
                    && md.schemaVersion == SeamSaveData.CurrentSchemaVersion
                    && md.storyChapterIndex == 1
                    && migratorReader.HasFlag("bedroom.stitch.curtain_hem")
                    && md.toyBlueprints.Count == 1
                    && md.toyBlueprints[0].corePartId == "core.spring_windup"
                    && md.toyBlueprints[0].chassisPartId == "chassis.box"
                    && md.toyBlueprints[0].locomotionPartId == "loco.wheels"
                    && md.toyBlueprints[0].utilityPartId == "utility.micro_lamp"
                    && migratorReader.TryGetToyRosterEntry(SeamSaveData.CanonBuluToyId, out SeamToyRosterEntry migBulu)
                    && migBulu.isBroken && !migBulu.isRestored;

                string primaryPath = reader.GetSlotPath(testSlot);
                string bakPath = reader.GetSlotBackupPath(testSlot);
                bool bakExists = File.Exists(bakPath);

                writer.DeleteSlotFiles(testSlot);
                writer.DeleteSlotFiles(legacyV1Slot);
                bool cleanedUp = !File.Exists(primaryPath) && !File.Exists(bakPath);

                rep.saveRoundTripPassed = v2Match && v1Migrated && bakExists && cleanedUp;
                rep.saveRoundTripDetail = rep.saveRoundTripPassed
                    ? "SaveData v2 (4-slot core/chassis/loco/utility + placedBaseItems + toyRoster/Bulu + storyChapter) + v1->v2 migration + atomic .tmp/.bak PASS"
                    : $"v2Match={v2Match}, v1Migrated={v1Migrated}, bakExists={bakExists}, cleaned={cleanedUp}";
            }
            catch (Exception ex)
            {
                rep.saveRoundTripPassed = false;
                rep.saveRoundTripDetail = "Exception: " + ex.Message;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
                }
                catch { }
            }
        }

        private static void TickCoreIntegrityPlay()
        {
            if (_stageTime < 0.22f) return;
            if (_coreReport != null)
            {
                _coreReport.playMode = CaptureEntitySnapshot(isPlayMode: true);
                bool hasBuluResident = SeamGameBootstrap.IsInitialized
                    && SeamGameBootstrap.WorldState.TryGetResident(SeamSaveData.CanonBuluToyId, out _);
                _coreReport.coreBootstrapInitialized = SeamGameBootstrap.IsInitialized
                    && SeamGameBootstrap.Instance != null
                    && hasBuluResident;
                _coreReport.interactionSensorCount = UnityEngine.Object.FindObjectsByType<SeamInteractionSensor>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                _coreReport.hudControllerCount = UnityEngine.Object.FindObjectsByType<SeamHudController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

                // Verify SeamEventBus zero-GC struct round-trip (Scrap + SquadRally)
                int received = 0;
                void TestHandler(SeamScrapCollectedEvent evt)
                {
                    if (evt.scrapId == "__diag_probe_ping" && evt.newTotal == 1) received++;
                }
                void TestRallyHandler(SeamSquadRallyEvent evt)
                {
                    if (evt.command == SeamRallyCommand.Follow && evt.zoneId == "__diag_rally") received++;
                }
                SeamEventBus.Subscribe<SeamScrapCollectedEvent>(TestHandler);
                SeamEventBus.Subscribe<SeamSquadRallyEvent>(TestRallyHandler);
                SeamEventBus.Publish(new SeamScrapCollectedEvent("__diag_probe_ping", 1));
                SeamEventBus.Publish(new SeamSquadRallyEvent(SeamRallyCommand.Follow, Vector3.zero, Vector3.forward, "__diag_rally"));
                SeamEventBus.Unsubscribe<SeamScrapCollectedEvent>(TestHandler);
                SeamEventBus.Unsubscribe<SeamSquadRallyEvent>(TestRallyHandler);
                _coreReport.eventBusRoundTripPassed = (received == 2);
            }

            AdvanceStage();
        }

        private static EntitySnapshot CaptureEntitySnapshot(bool isPlayMode)
        {
            EntitySnapshot snap = new EntitySnapshot { mode = isPlayMode ? "PlayMode" : "EditMode" };
            Scene activeScene = SceneManager.GetActiveScene();

            SeamDollController[] controllers = UnityEngine.Object.FindObjectsByType<SeamDollController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            HashSet<GameObject> playerRoots = new HashSet<GameObject>();
            for (int i = 0; i < controllers.Length; i++)
            {
                if (controllers[i] != null) playerRoots.Add(controllers[i].gameObject);
            }

            if (activeScene.IsValid())
            {
                GameObject[] roots = activeScene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    if (roots[r] != null && string.Equals(roots[r].name, "Player_SeamDoll", StringComparison.Ordinal))
                    {
                        playerRoots.Add(roots[r]);
                    }
                }
            }

            snap.playerSeamDollCount = playerRoots.Count;
            if (snap.playerSeamDollCount != 1)
                snap.findings.Add($"[{snap.mode}] Player_SeamDoll count={snap.playerSeamDollCount} (expected 1)");

            HashSet<GameObject> dollVisualRoots = new HashSet<GameObject>();
            SkinnedMeshRenderer[] allSmrs = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>();
            for (int i = 0; i < allSmrs.Length; i++)
            {
                SkinnedMeshRenderer smr = allSmrs[i];
                if (smr == null || EditorUtility.IsPersistent(smr)) continue;
                GameObject root = smr.transform.root.gameObject;
                if (root == null || EditorUtility.IsPersistent(root) || EditorSceneManager.IsPreviewScene(root.scene)) continue;

                if (IsDollHierarchyName(root.name) || IsDollHierarchyName(smr.name))
                {
                    dollVisualRoots.Add(root);
                    if (!root.scene.IsValid())
                    {
                        snap.leakedHiddenDollCount++;
                        snap.findings.Add($"[{snap.mode}] Leaked hidden doll clone '{root.name}'");
                    }
                }
            }

            Animator[] allAnims = Resources.FindObjectsOfTypeAll<Animator>();
            for (int i = 0; i < allAnims.Length; i++)
            {
                Animator anim = allAnims[i];
                if (anim == null || EditorUtility.IsPersistent(anim)) continue;
                GameObject root = anim.transform.root.gameObject;
                if (root == null || EditorUtility.IsPersistent(root) || EditorSceneManager.IsPreviewScene(root.scene)) continue;

                if ((IsDollHierarchyName(root.name) || IsDollHierarchyName(anim.name)) && dollVisualRoots.Add(root) && !root.scene.IsValid())
                {
                    snap.leakedHiddenDollCount++;
                    snap.findings.Add($"[{snap.mode}] Leaked hidden Animator doll root '{root.name}'");
                }

                if (anim.gameObject.activeInHierarchy)
                {
                    bool missingCtrl = anim.runtimeAnimatorController == null;
                    bool badAvatar = anim.avatar == null || !anim.avatar.isValid || !anim.avatar.isHuman;
                    if (missingCtrl || badAvatar)
                    {
                        snap.invalidAnimatorCount++;
                        snap.findings.Add($"[{snap.mode}] Invalid Animator on '{root.name}/{anim.name}'");
                    }
                    else if (isPlayMode)
                    {
                        Transform lArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                        Transform rArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                        Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                        Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                        if (lArm != null && rArm != null && lHand != null && rHand != null)
                        {
                            float lDy = Mathf.Abs(lHand.position.y - lArm.position.y);
                            float rDy = Mathf.Abs(rHand.position.y - rArm.position.y);
                            float handSpan = Vector3.Distance(lHand.position, rHand.position);
                            if (lDy < 0.045f && rDy < 0.045f && handSpan > 0.72f)
                            {
                                snap.tPoseStuckAnimatorCount++;
                                snap.findings.Add($"[{snap.mode}] T-Pose stuck Animator on '{root.name}/{anim.name}'");
                            }
                        }
                    }
                }
            }

            snap.dollRigHierarchyCount = dollVisualRoots.Count;
            snap.ikRelayCount = UnityEngine.Object.FindObjectsByType<SeamDollAnimatorIKRelay>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

            Camera[] cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null && cams[i].CompareTag("MainCamera")) snap.mainCameraCount++;
            }

            snap.audioListenerCount = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            snap.cmCameraCount = UnityEngine.Object.FindObjectsByType<SeamCameraRigController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

            CheckSingletonCount<SeamInputReader>(snap, "SeamInputReader");
            CheckSingletonCount<SeamDollController>(snap, "SeamDollController");
            CheckSingletonCount<SeamDollAnimatorBridge>(snap, "SeamDollAnimatorBridge");
            CheckSingletonCount<SeamDollSoulFX>(snap, "SeamDollSoulFX");
            return snap;
        }

        private static void CheckSingletonCount<T>(EntitySnapshot snap, string label) where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (found.Length != 1)
            {
                snap.duplicateManagerCount += Mathf.Abs(found.Length - 1);
                snap.findings.Add($"[{snap.mode}] Singleton '{label}' count={found.Length} (expected 1)");
            }
        }

        private static void GetEditorConsoleCounts(out int errors, out int warnings)
        {
            errors = 0;
            warnings = 0;
            try
            {
                Type logEntriesType = Type.GetType("UnityEditor.LogEntries, UnityEditor.CoreModule");
                if (logEntriesType == null) return;
                MethodInfo method = logEntriesType.GetMethod("GetCountsByType", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (method == null) return;
                object[] args = { 0, 0, 0 };
                method.Invoke(null, args);
                errors = (int)args[0];
                warnings = (int)args[1];
            }
            catch
            {
                // Fallback safely if Unity internal signature changes
            }
        }

        // =====================================================================
        // Probe #2: Locomotion & IK Regression Audit
        // =====================================================================
        private static void SetupOpenRunway(float facingYaw)
        {
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(facingYaw);
            float spawnY = 0.03f;
            if (!IsGymScene)
            {
                GameObject rug = GameObject.Find("Rug_StripedCenter");
                Renderer rugR = rug != null ? rug.GetComponent<Renderer>() : null;
                if (rugR != null) spawnY = rugR.bounds.max.y + 0.03f;
            }
            Vector3 pos = IsGymScene ? new Vector3(-14.0f, 0.03f, -18.0f) : new Vector3(-2.5f, spawnY, -1.5f);
            _doll.TeleportTo(pos, Quaternion.Euler(0f, facingYaw, 0f));
        }

        private static void SetupRugFootContactSpot()
        {
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(90f);
            if (!IsGymScene && _rugObj != null)
            {
                Renderer rugR = _rugObj.GetComponent<Renderer>();
                if (rugR != null)
                {
                    Vector3 pos = new Vector3(-2.0f, rugR.bounds.max.y + 0.03f, -2.5f);
                    _doll.TeleportTo(pos, Quaternion.Euler(0f, 90f, 0f));
                    return;
                }
            }
            SetupOpenRunway(90f);
        }

        private static void SetupDrawerWalkInOutsideSpot()
        {
            if (_doll == null || _drawerTrayObj == null) return;
            Renderer trayR = _drawerTrayObj.GetComponent<Renderer>();
            if (trayR == null) return;
            Bounds tb = trayR.bounds;

            // Spawn OUTSIDE on the open rug in front of the "MARKAS RAHASIA" doorway (ZERO teleporting inside!)
            float startY = 0.18f;
            if (_rugObj != null && _rugObj.GetComponent<Renderer>() != null)
            {
                startY = _rugObj.GetComponent<Renderer>().bounds.max.y + 0.03f;
            }
            float startZ = tb.max.z + 3.2f; // Well outside on the rug (~2.6 UU in front of Bed_Drawer_Ajar)
            _drawerWalkTargetZ = tb.center.z - 0.6f; // Deep inside the tray underneath Bed_Hideout_CeilingSoffit!
            _drawerWalkLastZ = startZ;
            _drawerWalkStallTimer = 0f;
            _drawerWalkSettling = false;
            _drawerWalkSettleTimer = 0f;

            // Face straight toward -Z (yaw = 180 deg) into the drawer doorway
            if (_camRig != null) _camRig.SetOrbitalYaw(180f);
            _doll.TeleportTo(new Vector3(tb.center.x, startY, startZ), Quaternion.Euler(0f, 180f, 0f));
            Physics.SyncTransforms();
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
            Vector3 dollStart = new Vector3(b.center.x, 0.03f, b.min.z - 0.72f);
            if (_camRig != null) _camRig.SetOrbitalYaw(0f);
            _doll.TeleportTo(dollStart, Quaternion.identity);
        }

        private static void SetupCrouchTunnelScenario()
        {
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(0f);
            _doll.TeleportTo(new Vector3(-3.6f, 0.03f, -11.2f), Quaternion.identity);
        }

        private static void SetupLedgeScenario(bool isHigh200)
        {
            _activeLedgeCollider = null;
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(0f);
            string ledgeName = isHigh200 ? "Ledge_BookStack_200" : "Ledge_BookStack_140";
            GameObject ledgeGo = GameObject.Find(ledgeName);
            _activeLedgeCollider = ledgeGo != null ? ledgeGo.GetComponentInChildren<Collider>() : null;
            Vector3 startPos = isHigh200 ? new Vector3(7.4f, 0.03f, 5.05f) : new Vector3(3.2f, 0.03f, 5.20f);
            _doll.TeleportTo(startPos, Quaternion.identity);
        }

        private static void SetupOpenCameraSpot()
        {
            if (_doll == null) return;
            Vector3 pos = IsGymScene ? new Vector3(0f, 0.03f, -14.0f) : new Vector3(0f, 0.03f, -1.0f);
            _doll.TeleportTo(pos, Quaternion.identity);
            if (_input != null) _input.SetVirtualInput(default);
        }

        private static void SetupTunnelCameraSpot()
        {
            if (_doll == null) return;
            _doll.TeleportTo(new Vector3(-3.6f, 0.03f, -7.5f), Quaternion.identity);
            if (_input != null) _input.SetVirtualInput(new SeamInputReader.VirtualInputState { CrouchHeld = true });
        }

        private static void TickWalk()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, SprintHeld = false });
            if (_stageTime >= 0.35f && _leftFoot != null && _rightFoot != null)
            {
                _slipTracker.Sample(_leftFoot.position, _rightFoot.position, _doll.CurrentFeetY);
            }

            if (_stageTime >= 1.35f)
            {
                _locoReport.walkMaxSlipUu = _slipTracker.MaxSlipUu;
                _locoReport.animatorIkCalls = _animBridge != null ? _animBridge.AnimatorIkCallCount : 0;
                AdvanceStage();
            }
        }

        private static void TickRun()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, SprintHeld = true });
            if (_stageTime >= 0.40f && _leftFoot != null && _rightFoot != null)
            {
                _slipTracker.Sample(_leftFoot.position, _rightFoot.position, _doll.CurrentFeetY);
            }

            if (_secondaryMotion != null && _stageTime >= 0.30f)
            {
                _locoReport.scarfSwingTested = true;
                float scarfDeg = _secondaryMotion.CurrentScarfMaxAngleDeg;
                if (scarfDeg > _locoReport.maxScarfAngleDeg) _locoReport.maxScarfAngleDeg = scarfDeg;
            }

            if (_stageTime >= 1.25f)
            {
                _locoReport.runMaxSlipUu = _slipTracker.MaxSlipUu;
                AdvanceStage();
            }
        }

        private static void TickCrouchWalk()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, CrouchHeld = true });
            if (_stageTime >= 0.40f && _leftFoot != null && _rightFoot != null)
            {
                _slipTracker.Sample(_leftFoot.position, _rightFoot.position, _doll.CurrentFeetY);
            }

            if (_stageTime >= 1.35f)
            {
                _locoReport.crouchWalkMaxSlipUu = _slipTracker.MaxSlipUu;
                AdvanceStage();
            }
        }

        private static void TickFootContact()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }
            _input.SetVirtualInput(default);
            _locoReport.footContactTested = true;

            if (_stageTime >= 0.30f)
            {
                // Phase 4R-2.8 Honest Visual-Top Rug Contact Check:
                // Compare actual boot sole Y directly against Rug_StripedCenter MeshRenderer.bounds.max.y
                // (NEVER trust a raw raycast hit alone when Floor_OakPlanks sits underneath!).
                Renderer rugRend = _rugObj != null ? _rugObj.GetComponent<Renderer>() : null;
                if (rugRend != null && _leftFoot != null && _rightFoot != null)
                {
                    float visualTopY = rugRend.bounds.max.y;
                    float bootBottomY = Mathf.Min(_leftFoot.position.y, _rightFoot.position.y) - DollFootSoleOffsetUu;
                    float gap = Mathf.Abs(bootBottomY - visualTopY);
                    _locoReport.rugVisualMaxY = visualTopY;
                    _locoReport.rugBootBottomY = bootBottomY;
                    if (gap > _locoReport.rugFootMaxGapUu) _locoReport.rugFootMaxGapUu = gap;
                }
                else
                {
                    float gap = MeasureMaxFootGroundGapUu();
                    if (gap > _locoReport.rugFootMaxGapUu) _locoReport.rugFootMaxGapUu = gap;
                }
            }

            if (_stageTime >= 0.50f)
            {
                AdvanceStage();
            }
        }

        private static void TickDrawerWalkIn()
        {
            if (_doll == null || _input == null || _drawerTrayObj == null) { AdvanceStage(); return; }
            _locoReport.drawerWalkInTested = true;

            if (!_drawerWalkSettling)
            {
                // Physically walk straight forward (-Z, camera yaw=180) from outside rug straight INTO Bed_Drawer_AjarTray!
                _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, SprintHeld = false });

                float currZ = _doll.transform.position.z;
                if (currZ <= _drawerWalkTargetZ)
                {
                    _locoReport.drawerWalkInReached = true;
                    _drawerWalkSettling = true;
                    _drawerWalkSettleTimer = 0f;
                    _input.SetVirtualInput(default);
                    return;
                }

                // Detect physical barrier stall
                if (_drawerWalkLastZ - currZ > 0.04f)
                {
                    _drawerWalkLastZ = currZ;
                    _drawerWalkStallTimer = 0f;
                }
                else
                {
                    _drawerWalkStallTimer += Mathf.Min(Time.deltaTime, 0.05f);
                }

                if (_drawerWalkStallTimer >= 0.55f || _stageTime >= 6.5f)
                {
                    _locoReport.drawerWalkInReached = false;
                    _locoReport.drawerBlockerColliderName = DetectForwardDrawerBlocker();
                    _input.SetVirtualInput(default);
                    AdvanceStage();
                }
                return;
            }

            // Inside Bed_Drawer_AjarTray: settle IK & verify headroom + flush drawer floor contact
            _input.SetVirtualInput(default);
            _drawerWalkSettleTimer += Mathf.Min(Time.deltaTime, 0.05f);
            if (_drawerWalkSettleTimer >= 0.25f)
            {
                Vector3 dp = _doll.transform.position;
                float floorY = _doll.CurrentFeetY;
                if (TryRaycastSupportY(new Vector3(dp.x, dp.y + 0.5f, dp.z), 2.0f, out float hitFloorY))
                {
                    floorY = hitFloorY;
                }

                // Measure vertical headroom directly above doll inside the hideout
                float ceilingY = floorY + 5.0f;
                int upCount = Physics.RaycastNonAlloc(new Vector3(dp.x, floorY + 0.25f, dp.z), Vector3.up, DiagRayBuffer, 5.0f, ~0, QueryTriggerInteraction.Ignore);
                float bestUp = float.MaxValue;
                for (int i = 0; i < upCount; i++)
                {
                    Collider c = DiagRayBuffer[i].collider;
                    if (c == null || c.transform.IsChildOf(_doll.transform)) continue;
                    if (DiagRayBuffer[i].distance < bestUp)
                    {
                        bestUp = DiagRayBuffer[i].distance;
                        ceilingY = DiagRayBuffer[i].point.y;
                    }
                }
                _locoReport.drawerHeadroomUu = ceilingY - floorY;

                if (_leftFoot != null && _rightFoot != null)
                {
                    float bootBottomY = Mathf.Min(_leftFoot.position.y, _rightFoot.position.y) - DollFootSoleOffsetUu;
                    float gap = Mathf.Abs(bootBottomY - floorY);
                    if (gap > _locoReport.drawerFootMaxGapUu) _locoReport.drawerFootMaxGapUu = gap;
                }
            }

            if (_drawerWalkSettleTimer >= 0.45f)
            {
                AdvanceStage();
            }
        }

        private static string DetectForwardDrawerBlocker()
        {
            if (_doll == null) return "<no doll>";
            Vector3 p = _doll.transform.position;
            Vector3 p1 = p + Vector3.up * 0.30f;
            Vector3 p2 = p + Vector3.up * 1.15f;
            if (Physics.CapsuleCast(p1, p2, 0.24f, Vector3.back, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && !hit.collider.transform.IsChildOf(_doll.transform))
                {
                    return $"{hit.collider.name} @ {hit.point:F2}";
                }
            }
            return $"stalled at Z={p.z:F2} (target Z={_drawerWalkTargetZ:F2})";
        }

        private static float MeasureMaxFootGroundGapUu()
        {
            float maxGap = 0f;
            if (_leftFoot != null && TryRaycastSupportY(_leftFoot.position + Vector3.up * 0.25f, 1.5f, out float ly))
            {
                float gap = Mathf.Abs((_leftFoot.position.y - DollFootSoleOffsetUu) - ly);
                if (gap > maxGap) maxGap = gap;
            }
            if (_rightFoot != null && TryRaycastSupportY(_rightFoot.position + Vector3.up * 0.25f, 1.5f, out float ry))
            {
                float gap = Mathf.Abs((_rightFoot.position.y - DollFootSoleOffsetUu) - ry);
                if (gap > maxGap) maxGap = gap;
            }
            return maxGap;
        }

        private static bool TryRaycastSupportY(Vector3 origin, float maxDist, out float hitY)
        {
            hitY = 0f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, DiagRayBuffer, maxDist, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider col = DiagRayBuffer[i].collider;
                if (col == null || (_doll != null && col.transform.IsChildOf(_doll.transform))) continue;
                if (DiagRayBuffer[i].distance < bestDist)
                {
                    bestDist = DiagRayBuffer[i].distance;
                    hitY = DiagRayBuffer[i].point.y;
                    found = true;
                }
            }
            return found;
        }

        private static void TickPush()
        {
            if (_doll == null || _input == null || _pushBox == null) { AdvanceStage(); return; }
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up });

            if (_doll.State == SeamLocomotionState.Pushing || _doll.IsPushing)
            {
                _locoReport.pushEntered = true;
                if (_doll.IsPushBracing)
                {
                    if (!_pushBraceSampled)
                    {
                        _pushBraceSampled = true;
                        _pushBraceRefPos = _pushBox.transform.position;
                    }

                    float braceMove = Vector3.Distance(_pushBraceRefPos, _pushBox.transform.position);
                    if (braceMove > _locoReport.pushBraceBlockMoveUu) _locoReport.pushBraceBlockMoveUu = braceMove;
                }
                else if (_doll.PushDriveFactor >= 0.85f && _leftFoot != null && _rightFoot != null)
                {
                    _slipTracker.Sample(_leftFoot.position, _rightFoot.position, _doll.CurrentFeetY);
                }

                if (_pushCollider != null && _stageTime >= 0.25f)
                {
                    if (_leftHand != null)
                    {
                        float pen = ComputeColliderPenetrationDepth(_pushCollider, _leftHand.position, out _);
                        if (pen > _locoReport.pushLeftHandMaxPenUu) _locoReport.pushLeftHandMaxPenUu = pen;
                    }
                    if (_rightHand != null)
                    {
                        float pen = ComputeColliderPenetrationDepth(_pushCollider, _rightHand.position, out _);
                        if (pen > _locoReport.pushRightHandMaxPenUu) _locoReport.pushRightHandMaxPenUu = pen;
                    }
                    if (_head != null)
                    {
                        float pen = ComputeColliderPenetrationDepth(_pushCollider, _head.position, out _);
                        if (pen > _locoReport.pushHeadMaxPenUu) _locoReport.pushHeadMaxPenUu = pen;
                    }
                    if (_chest != null)
                    {
                        float pen = ComputeColliderPenetrationDepth(_pushCollider, _chest.position, out _);
                        if (pen > _locoReport.pushChestMaxPenUu) _locoReport.pushChestMaxPenUu = pen;
                    }
                }
            }

            if (_stageTime >= 1.85f)
            {
                _locoReport.pushMaxSlipUu = _slipTracker.MaxSlipUu;
                _locoReport.pushTotalBlockMoveUu = Vector3.Distance(_pushStartPos, _pushBox.transform.position);
                _locoReport.animatorIkCalls = _animBridge != null ? _animBridge.AnimatorIkCallCount : 0;
                AdvanceStage();
            }
        }

        private static void TickCrouchCeiling()
        {
            if (_doll == null || _input == null) { AdvanceStage(); return; }
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, CrouchHeld = true });

            if (_head != null && _doll.IsCrouching && _stageTime >= 0.30f)
            {
                Vector3 crownPos = _head.position + Vector3.up * 0.14f;
                int count = Physics.OverlapSphereNonAlloc(crownPos, 0.25f, DiagOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    Collider col = DiagOverlapBuffer[i];
                    if (col == null || col.transform.IsChildOf(_doll.transform)) continue;
                    if (col.bounds.min.y < _doll.CurrentFeetY + 0.55f) continue;

                    float pen = ComputeColliderPenetrationDepth(col, crownPos, out _);
                    if (pen > _locoReport.crouchHeadCeilingMaxPenUu) _locoReport.crouchHeadCeilingMaxPenUu = pen;
                }
            }

            if (_stageTime >= 2.0f) AdvanceStage();
        }

        private static void TickLedge(LedgeAuditMetrics metrics, bool isHigh200)
        {
            if (_doll == null || _input == null || !IsGymScene) { AdvanceStage(); return; }

            float jumpTriggerZ = isHigh200 ? 5.65f : 5.76f;
            bool jumpPress = false;
            if (!_ledgeJumpSent && _doll.transform.position.z >= jumpTriggerZ)
            {
                _ledgeJumpSent = true;
                jumpPress = true;
            }

            bool holdJump = isHigh200 && _ledgeJumpSent && !_ledgeSawClimb && _stageTime < 1.25f;
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState
            {
                Move = Vector2.up,
                JumpPressedThisFrame = jumpPress,
                JumpHeld = jumpPress || holdJump
            });

            if (_doll.State == SeamLocomotionState.LedgeClimbing)
            {
                _ledgeSawClimb = true;
                Collider ledgeCol = _doll.LedgeTopCollider ?? _doll.LedgeWallCollider ?? _activeLedgeCollider;
                if (ledgeCol != null && !_doll.IsInLedgeApproach)
                {
                    float u = _doll.LedgeClimbNormalizedTime;
                    if (u >= 0.05f && u <= 0.50f)
                    {
                        metrics.handSamples++;
                        if (_leftHand != null)
                        {
                            float pen = ComputeColliderPenetrationDepth(ledgeCol, _leftHand.position, out float gap);
                            if (pen > metrics.leftHandMaxPenUu) metrics.leftHandMaxPenUu = pen;
                            if (gap > metrics.leftHandMaxGapUu) metrics.leftHandMaxGapUu = gap;
                        }
                        if (_rightHand != null)
                        {
                            float pen = ComputeColliderPenetrationDepth(ledgeCol, _rightHand.position, out float gap);
                            if (pen > metrics.rightHandMaxPenUu) metrics.rightHandMaxPenUu = pen;
                            if (gap > metrics.rightHandMaxGapUu) metrics.rightHandMaxGapUu = gap;
                        }
                    }

                    if (u >= 0.08f && u <= 0.36f)
                    {
                        metrics.wallFootSamples++;
                        float bestGap = 99f;
                        if (_leftFoot != null)
                        {
                            ComputeColliderPenetrationDepth(ledgeCol, _leftFoot.position, out float lg);
                            if (lg < bestGap) bestGap = lg;
                        }
                        if (_rightFoot != null)
                        {
                            ComputeColliderPenetrationDepth(ledgeCol, _rightFoot.position, out float rg);
                            if (rg < bestGap) bestGap = rg;
                        }
                        if (bestGap < metrics.wallFootMinGapUu) metrics.wallFootMinGapUu = bestGap;
                        if (bestGap > metrics.wallFootMaxGapUu) metrics.wallFootMaxGapUu = bestGap;
                    }

                    if (u >= 0.05f && u <= 0.94f)
                    {
                        SampleBonePen(ledgeCol, _head, metrics);
                        SampleBonePen(ledgeCol, _chest, metrics);
                        SampleBonePen(ledgeCol, _leftLowerLeg, metrics);
                        SampleBonePen(ledgeCol, _rightLowerLeg, metrics);
                        SampleBonePen(ledgeCol, _leftFoot, metrics);
                        SampleBonePen(ledgeCol, _rightFoot, metrics);
                    }

                    if (u >= 0.80f) RecordFinishFootMetrics(metrics);
                }
            }
            else if (_ledgeSawClimb && _doll.IsGrounded)
            {
                RecordFinishFootMetrics(metrics);
                metrics.completed = _doll.CurrentFeetY >= (metrics.targetTopY - 0.06f);
                metrics.exitPopUu = _doll.LastLedgeExitPopDistance;
                AdvanceStage();
                return;
            }

            if (_stageTime >= 2.85f)
            {
                RecordFinishFootMetrics(metrics);
                metrics.completed = _doll.CurrentFeetY >= (metrics.targetTopY - 0.06f);
                metrics.exitPopUu = _doll.LastLedgeExitPopDistance;
                AdvanceStage();
            }
        }

        private static void SampleBonePen(Collider col, Transform bone, LedgeAuditMetrics metrics)
        {
            if (col == null || bone == null || metrics == null) return;
            float pen = ComputeColliderPenetrationDepth(col, bone.position, out _);
            if (pen > metrics.limbBodyMaxPenUu) metrics.limbBodyMaxPenUu = pen;
        }

        private static void RecordFinishFootMetrics(LedgeAuditMetrics metrics)
        {
            if (metrics == null) return;
            float topY = metrics.targetTopY;
            if (_leftFoot != null)
            {
                if (_leftFoot.position.y < metrics.finishMinFootY) metrics.finishMinFootY = _leftFoot.position.y;
                float gap = Mathf.Max(0f, (_leftFoot.position.y - 0.055f) - topY);
                if (gap > metrics.finishFootTopGapUu) metrics.finishFootTopGapUu = gap;
            }
            if (_rightFoot != null)
            {
                if (_rightFoot.position.y < metrics.finishMinFootY) metrics.finishMinFootY = _rightFoot.position.y;
                float gap = Mathf.Max(0f, (_rightFoot.position.y - 0.055f) - topY);
                if (gap > metrics.finishFootTopGapUu) metrics.finishFootTopGapUu = gap;
            }
        }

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
            if (_camAngleTimer < 0.34f) return;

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

            _locoReport.cameraAnglesChecked++;
            if (!chestClear && !headClear) _locoReport.cameraOccludedAngles++;
            if (!nearClear) _locoReport.cameraNearPlaneClips++;

            _locoReport.cameraSamples.Add(new CameraAngleSample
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
        // Probe #3: Performance & RTX 2050 Budget Audit
        // =====================================================================
        private static readonly string[] HotPathGcBannedTokens =
        {
            "Physics.RaycastAll(",
            "Physics.OverlapSphere(",
            "Physics.OverlapBox(",
            "Physics.SphereCastAll(",
            "FindObjectOfType",
            "FindObjectsOfType",
            "FindObjectsByType",
            "GetComponents<",
            "GetComponentsInChildren<",
            "new List<",
            "new Dictionary<",
            "new Collider[",
            "new RaycastHit["
        };

        private static PerfBudgetReport RunStaticPerfBudgetChecks()
        {
            Scene scene = SceneManager.GetActiveScene();
            PerfBudgetReport rep = new PerfBudgetReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                sceneName = scene.IsValid() ? scene.name : "<invalid>"
            };

            // 1. Active triangle count & texture cap (<= 1024px)
            HashSet<Texture> checkedTextures = new HashSet<Texture>();
            MeshFilter[] meshFilters = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || !mf.gameObject.activeInHierarchy || mf.sharedMesh == null) continue;
                Renderer mr = mf.GetComponent<Renderer>();
                if (mr == null || !mr.enabled) continue;
                rep.activeTriangles += mf.sharedMesh.triangles.Length / 3;
                InspectTextures(mr.sharedMaterials, checkedTextures, rep);
            }

            SkinnedMeshRenderer[] skinnedMeshes = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < skinnedMeshes.Length; i++)
            {
                SkinnedMeshRenderer smr = skinnedMeshes[i];
                if (smr == null || !smr.gameObject.activeInHierarchy || !smr.enabled || smr.sharedMesh == null) continue;
                rep.activeTriangles += smr.sharedMesh.triangles.Length / 3;
                InspectTextures(smr.sharedMaterials, checkedTextures, rep);
            }

            // 2. Shadow-casting lights cap (<= 1 dir + <= 2 local)
            Light[] allLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l == null || !l.gameObject.activeInHierarchy || !l.enabled || l.shadows == LightShadows.None) continue;
                if (l.type == LightType.Directional) rep.directionalShadowLights++;
                else rep.localShadowLights++;
            }

            // 3. SeamkeepFrameRateConfig (MatchMonitor Hz-sync) & RigidbodyInterpolation.Interpolate
            SeamkeepFrameRateConfig fpsCfg = Resources.Load<SeamkeepFrameRateConfig>(SeamkeepFrameRateConfig.ResourcesAssetPath);
            rep.frameRateConfigPresent = fpsCfg != null;
            rep.configuredFrameRateMode = fpsCfg != null ? fpsCfg.DefaultMode.ToString() : "<missing>";

            PushableProp[] pushables = UnityEngine.Object.FindObjectsByType<PushableProp>(FindObjectsSortMode.None);
            for (int i = 0; i < pushables.Length; i++)
            {
                Rigidbody rb = pushables[i] != null ? pushables[i].GetComponent<Rigidbody>() : null;
                if (rb == null) continue;
                rep.pushableRigidbodiesChecked++;
                if (rb.interpolation != RigidbodyInterpolation.Interpolate)
                {
                    rep.nonInterpolatedRigidbodies++;
                    rep.budgetIssues.Add($"PushableProp '{pushables[i].name}' Rigidbody.interpolation={rb.interpolation} (expected Interpolate)");
                }
            }

            // 4. Static hot-path 0 B/frame GC audit across Core / Player / World runtime scripts
            AuditRuntimeHotPathGc(rep);
            return rep;
        }

        private static void InspectTextures(Material[] mats, HashSet<Texture> visited, PerfBudgetReport rep)
        {
            if (mats == null) return;
            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null) continue;
                string[] texProps = mat.GetTexturePropertyNames();
                for (int p = 0; p < texProps.Length; p++)
                {
                    Texture tex = mat.GetTexture(texProps[p]);
                    if (tex == null || !visited.Add(tex)) continue;
                    int dim = Mathf.Max(tex.width, tex.height);
                    if (dim > rep.maxSceneTexturePx) rep.maxSceneTexturePx = dim;
                    if (dim > MaxTextureDimPx)
                    {
                        rep.oversizedTextureCount++;
                        rep.budgetIssues.Add($"Texture '{tex.name}' exceeds {MaxTextureDimPx}px cap ({tex.width}x{tex.height})");
                    }
                }
            }
        }

        private static void AuditRuntimeHotPathGc(PerfBudgetReport rep)
        {
            string scriptsRoot = Path.Combine(GetProjectRoot(), "Assets/_Project/Seamkeep/Scripts");
            string[] dirs = { "Core", "World", "Gameplay", "UI" };
            Regex hotMethodRegex = new Regex(@"\b(void)\s+(Update|FixedUpdate|LateUpdate|OnAnimatorIK)\s*\(", RegexOptions.Compiled);

            for (int d = 0; d < dirs.Length; d++)
            {
                string dirPath = Path.Combine(scriptsRoot, dirs[d]);
                if (!Directory.Exists(dirPath)) continue;

                string[] files = Directory.GetFiles(dirPath, "*.cs", SearchOption.AllDirectories);
                for (int f = 0; f < files.Length; f++)
                {
                    string src = File.ReadAllText(files[f]);
                    MatchCollection matches = hotMethodRegex.Matches(src);
                    for (int m = 0; m < matches.Count; m++)
                    {
                        int braceStart = src.IndexOf('{', matches[m].Index);
                        if (braceStart < 0) continue;
                        int depth = 0;
                        int braceEnd = braceStart;
                        for (int idx = braceStart; idx < src.Length; idx++)
                        {
                            if (src[idx] == '{') depth++;
                            else if (src[idx] == '}')
                            {
                                depth--;
                                if (depth == 0)
                                {
                                    braceEnd = idx;
                                    break;
                                }
                            }
                        }

                        string body = src.Substring(braceStart, braceEnd - braceStart + 1);
                        for (int t = 0; t < HotPathGcBannedTokens.Length; t++)
                        {
                            if (body.Contains(HotPathGcBannedTokens[t]))
                            {
                                rep.hotPathGcViolationsCount++;
                                rep.gcIssues.Add($"{Path.GetFileName(files[f])}::{matches[m].Groups[2].Value} contains allocating token '{HotPathGcBannedTokens[t]}'");
                            }
                        }
                    }
                }
            }
        }

        private static void TickPerfFpsAndGc()
        {
            if (_stageTime >= 0.60f)
            {
                if (!_fpsSamplingStarted)
                {
                    _fpsSamplingStarted = true;
                    _gen0StartCount = GC.CollectionCount(0);
                }

                _fpsAccumTime += Time.unscaledDeltaTime;
                _fpsFrames++;
            }

            if (_stageTime >= 1.45f)
            {
                if (_perfReport != null)
                {
                    _perfReport.fpsMeasured = true;
                    _perfReport.measuredFps = _fpsAccumTime > 0.001f ? (_fpsFrames / _fpsAccumTime) : 0f;
                    _perfReport.steadyStateGen0Collections = Mathf.Max(0, GC.CollectionCount(0) - _gen0StartCount);
                }

                AdvanceStage();
            }
        }

        // =====================================================================
        // Evaluation, JSON Report Output & Clean PlayMode Exit
        // =====================================================================
        private static void FinalizeAndExit()
        {
            if (_coreReport != null)
            {
                EvaluateCoreIntegrityReport(_coreReport);
                WriteReport(GetReportFileName(ProbeKind.CoreIntegrity), _coreReport);
            }

            if (_locoReport != null)
            {
                EvaluateLocomotionIkReport(_locoReport);
                WriteReport(GetReportFileName(ProbeKind.LocomotionIk), _locoReport);
            }

            if (_perfReport != null)
            {
                EvaluatePerfBudgetReport(_perfReport);
                WriteReport(GetReportFileName(ProbeKind.PerfBudget), _perfReport);
            }

            if (_activeProbe == ProbeKind.All)
            {
                CombinedDiagnosticsReport all = new CombinedDiagnosticsReport
                {
                    timestampUtc = DateTime.UtcNow.ToString("O"),
                    sceneName = SceneManager.GetActiveScene().name,
                    coreIntegrity = _coreReport,
                    locomotionIk = _locoReport,
                    perfBudget = _perfReport
                };

                if (_coreReport != null && !_coreReport.passed) all.failures.AddRange(_coreReport.failures);
                if (_locoReport != null && !_locoReport.passed) all.failures.AddRange(_locoReport.failures);
                if (_perfReport != null && !_perfReport.passed) all.failures.AddRange(_perfReport.failures);
                all.passed = all.failures.Count == 0;

                string allPath = WriteReport(GetReportFileName(ProbeKind.All), all);
                if (all.passed)
                {
                    Debug.Log($"[Seamkeep Diagnostics] ALL 3 LEAN PROBES PASSED! Report: {allPath}");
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

        private static void EvaluateCoreIntegrityReport(CoreIntegrityReport r)
        {
            int totalErrors = r.preExistingConsoleErrors + r.runtimeConsoleErrors.Count;
            int totalWarnings = r.preExistingConsoleWarnings + r.runtimeConsoleWarnings.Count;

            AddAssert(r.assertions, r.failures, "console_clean", totalErrors == 0 && totalWarnings == 0,
                "0 Console errors & 0 warnings", $"errors={totalErrors}, warnings={totalWarnings}");
            AddAssert(r.assertions, r.failures, "zero_missing_scripts", r.missingScripts == 0,
                "0 missing scripts", $"{r.missingScripts}");
            AddAssert(r.assertions, r.failures, "materials_and_shaders_valid", r.missingMaterials == 0 && r.pinkShaders == 0,
                "0 missing materials & 0 pink shaders", $"missing={r.missingMaterials}, pink={r.pinkShaders}");
            AddAssert(r.assertions, r.failures, "world_socket_ids_valid_unique",
                r.invalidSocketIdCount == 0 && r.duplicateSocketIdCount == 0,
                "All SeamWorldSocketBase have non-empty unique permanent socketIds",
                $"total={r.totalWorldSockets}, invalid={r.invalidSocketIdCount}, duplicate={r.duplicateSocketIdCount}");
            AddAssert(r.assertions, r.failures, "erd_save_json_roundtrip",
                r.saveRoundTripPassed,
                "SeamSaveService full ERD JSON save/reload/atomic .bak round-trip PASS",
                r.saveRoundTripDetail ?? "not run");

            if (r.propOverlapChecked)
            {
                AddAssert(r.assertions, r.failures, "drawer_neighbor_prop_clearance",
                    r.propOverlapViolations == 0 && r.drawerMinNeighborClearanceUu >= DrawerNeighborMinClearanceUu,
                    $"0 overlaps & clearance >= {DrawerNeighborMinClearanceUu:F2} UU (Bed_Drawer_Ajar* vs Pillow_Floor*/Bulu)",
                    $"violations={r.propOverlapViolations}, minClearance={r.drawerMinNeighborClearanceUu:F3} UU");
            }

            if (r.curtainAuditChecked)
            {
                bool curtainClean = r.curtainStaticFlags == 0
                    && r.curtainLightmapIndex == -1
                    && !r.curtainSelfShadowing
                    && string.Equals(r.curtainShaderName, "Seamkeep/SoftCurtainWind", StringComparison.Ordinal)
                    && r.curtainWindAmplitude >= 0.30f
                    && r.curtainSillClearanceUu >= CurtainSillMinClearanceUu;
                AddAssert(r.assertions, r.failures, "curtain_wind_shadow_sill_clearance",
                    curtainClean,
                    $"Curtain StaticFlags=0, lightmapIndex=-1, SoftCurtainWind (amp>=0.30), Shadows Off, sill >= {CurtainSillMinClearanceUu:F2} UU",
                    $"flags={r.curtainStaticFlags}, lm={r.curtainLightmapIndex}, shader={r.curtainShaderName}, amp={r.curtainWindAmplitude:F2}, selfShadow={r.curtainSelfShadowing}, sill={r.curtainSillClearanceUu:F3} UU");
            }

            if (r.scarfBonesChecked)
            {
                AddAssert(r.assertions, r.failures, "scarf_weighted_bones_bound",
                    r.scarfBonesWeightedValid,
                    "ScarfTail_L, ScarfTail_R & Beanie_Pom bound with >0 skinned vertices",
                    r.scarfBonesDetail ?? "n/a");
            }

            EvaluateSnapshot(r, r.editMode, "edit");
            if (r.playMode != null)
            {
                EvaluateSnapshot(r, r.playMode, "play");
                AddAssert(r.assertions, r.failures, "play_core_systems_live",
                    r.coreBootstrapInitialized && r.eventBusRoundTripPassed && r.interactionSensorCount == 1 && r.hudControllerCount == 1,
                    "Bootstrap=true, EventBus=true, InteractionSensor=1, HudController=1",
                    $"bootstrap={r.coreBootstrapInitialized}, bus={r.eventBusRoundTripPassed}, sensor={r.interactionSensorCount}, hud={r.hudControllerCount}");
            }

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Err={totalErrors}, Warn={totalWarnings}, MissingScripts={r.missingScripts}, BadMats={r.missingMaterials + r.pinkShaders}, Sockets={r.totalWorldSockets} (bad={r.invalidSocketIdCount + r.duplicateSocketIdCount}), PlayTPose={(r.playMode != null ? r.playMode.tPoseStuckAnimatorCount : 0)}",
                r.failures);
        }

        private static void EvaluateSnapshot(CoreIntegrityReport r, EntitySnapshot s, string prefix)
        {
            if (s == null) return;
            AddAssert(r.assertions, r.failures, $"{prefix}_single_player_doll", s.playerSeamDollCount == 1,
                "Exactly 1 Player_SeamDoll", $"{s.playerSeamDollCount}");
            AddAssert(r.assertions, r.failures, $"{prefix}_single_doll_rig", s.dollRigHierarchyCount == 1 && s.leakedHiddenDollCount == 0,
                "1 SK_SeamDoll rig & 0 leaked clones", $"rigs={s.dollRigHierarchyCount}, leaked={s.leakedHiddenDollCount}");
            AddAssert(r.assertions, r.failures, $"{prefix}_single_ik_relay", s.ikRelayCount == 1,
                "Exactly 1 SeamDollAnimatorIKRelay", $"{s.ikRelayCount}");
            AddAssert(r.assertions, r.failures, $"{prefix}_valid_animators", s.invalidAnimatorCount == 0 && s.tPoseStuckAnimatorCount == 0,
                "0 invalid Animators & 0 T-Pose stuck Animators",
                $"invalid={s.invalidAnimatorCount}, tPose={s.tPoseStuckAnimatorCount}");
            AddAssert(r.assertions, r.failures, $"{prefix}_single_camera_stack",
                s.mainCameraCount == 1 && s.audioListenerCount == 1 && s.cmCameraCount == 1,
                "1 MainCamera, 1 AudioListener, 1 CM_SeamkeepCamera",
                $"mainCam={s.mainCameraCount}, listener={s.audioListenerCount}, cmCam={s.cmCameraCount}");
            AddAssert(r.assertions, r.failures, $"{prefix}_no_duplicate_managers", s.duplicateManagerCount == 0,
                "0 duplicate singleton managers", $"{s.duplicateManagerCount}");
        }

        private static void EvaluateLocomotionIkReport(LocomotionIkReport r)
        {
            AddAssert(r.assertions, r.failures, "walk_foot_slip", r.walkMaxSlipUu <= WalkPushSlipLimitUu,
                $"Walk slip <= {WalkPushSlipLimitUu:F3} UU", $"{r.walkMaxSlipUu:F4} UU");
            AddAssert(r.assertions, r.failures, "run_foot_slip", r.runMaxSlipUu <= RunSlipLimitUu,
                $"Run slip <= {RunSlipLimitUu:F3} UU", $"{r.runMaxSlipUu:F4} UU");
            AddAssert(r.assertions, r.failures, "crouch_walk_foot_slip", r.crouchWalkMaxSlipUu <= WalkPushSlipLimitUu,
                $"CrouchWalk slip <= {WalkPushSlipLimitUu:F3} UU", $"{r.crouchWalkMaxSlipUu:F4} UU");
            AddAssert(r.assertions, r.failures, "animator_ik_active", r.animatorIkCalls > 0,
                "OnAnimatorIK fired (> 0 calls)", $"{r.animatorIkCalls} calls");

            if (r.footContactTested)
            {
                AddAssert(r.assertions, r.failures, "walkable_rug_visual_top_foot_contact", r.rugFootMaxGapUu <= FootContactMaxGapUu,
                    $"Boot sole Y vs Rug_StripedCenter visual top gap <= {FootContactMaxGapUu:F2} UU",
                    $"gap={r.rugFootMaxGapUu:F4} UU (bootY={r.rugBootBottomY:F4}, rugMaxY={r.rugVisualMaxY:F4})");
            }

            if (r.drawerWalkInTested)
            {
                AddAssert(r.assertions, r.failures, "drawer_real_walk_in_no_barrier",
                    r.drawerWalkInReached && r.drawerHeadroomUu >= DrawerMinHeadroomUu && r.drawerFootMaxGapUu <= FootContactMaxGapUu,
                    $"Walk from rug into Bed_Drawer_AjarTray unobstructed, headroom >= {DrawerMinHeadroomUu:F2} UU, foot gap <= {FootContactMaxGapUu:F2} UU",
                    $"reached={r.drawerWalkInReached}, blocker='{r.drawerBlockerColliderName ?? "none"}', headroom={r.drawerHeadroomUu:F2} UU, footGap={r.drawerFootMaxGapUu:F4} UU");
            }

            if (r.scarfSwingTested)
            {
                AddAssert(r.assertions, r.failures, "scarf_live_swing_motion",
                    r.maxScarfAngleDeg >= MinScarfSwingDeg,
                    $"Live ScarfTail_L/R deflection during run >= {MinScarfSwingDeg:F1} deg",
                    $"{r.maxScarfAngleDeg:F2} deg");
            }

            if (r.pushTested)
            {
                AddAssert(r.assertions, r.failures, "push_foot_slip", r.pushEntered && r.pushMaxSlipUu <= WalkPushSlipLimitUu,
                    $"Push entered & slip <= {WalkPushSlipLimitUu:F3} UU", $"entered={r.pushEntered}, slip={r.pushMaxSlipUu:F4} UU");
                AddAssert(r.assertions, r.failures, "push_brace_no_early_slide",
                    r.pushBraceBlockMoveUu <= 0.015f && r.pushTotalBlockMoveUu >= 0.20f,
                    "Brace move <= 0.015 UU & total push >= 0.20 UU",
                    $"braceMove={r.pushBraceBlockMoveUu:F4} UU, totalMove={r.pushTotalBlockMoveUu:F3} UU");
                AddAssert(r.assertions, r.failures, "push_hands_body_no_clip",
                    r.pushLeftHandMaxPenUu <= PenetrationLimitUu && r.pushRightHandMaxPenUu <= PenetrationLimitUu
                    && r.pushHeadMaxPenUu <= PenetrationLimitUu && r.pushChestMaxPenUu <= PenetrationLimitUu,
                    $"Push hand/head/chest pen <= {PenetrationLimitUu:F3} UU",
                    $"L={r.pushLeftHandMaxPenUu:F4}, R={r.pushRightHandMaxPenUu:F4}, H={r.pushHeadMaxPenUu:F4}, C={r.pushChestMaxPenUu:F4}");
            }

            if (r.ledgeTested)
            {
                AddAssert(r.assertions, r.failures, "crouch_ceiling_no_clip", r.crouchHeadCeilingMaxPenUu <= PenetrationLimitUu,
                    $"Crouch crown ceiling pen <= {PenetrationLimitUu:F3} UU", $"{r.crouchHeadCeilingMaxPenUu:F4} UU");
                EvaluateSingleLedgeAudit(r, r.ledge140, "ledge140");
                EvaluateSingleLedgeAudit(r, r.ledge200, "ledge200");
            }

            AddAssert(r.assertions, r.failures, "camera_deoccluder_clear",
                r.cameraAnglesChecked >= 4 && r.cameraOccludedAngles == 0 && r.cameraNearPlaneClips == 0,
                "0 occluded angles & 0 near-plane clips",
                $"checked={r.cameraAnglesChecked}, occluded={r.cameraOccludedAngles}, nearClips={r.cameraNearPlaneClips}");

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Walk={r.walkMaxSlipUu:F4}, Run={r.runMaxSlipUu:F4}, Crouch={r.crouchWalkMaxSlipUu:F4}, PushTested={r.pushTested}(slip={r.pushMaxSlipUu:F4}), LedgeTested={r.ledgeTested}(L140={r.ledge140.completed},L200={r.ledge200.completed}), CamOcc={r.cameraOccludedAngles}/{r.cameraAnglesChecked}",
                r.failures);
        }

        private static void EvaluateSingleLedgeAudit(LocomotionIkReport r, LedgeAuditMetrics m, string prefix)
        {
            float maxHandPen = Mathf.Max(m.leftHandMaxPenUu, m.rightHandMaxPenUu);
            float maxHandGap = Mathf.Max(m.leftHandMaxGapUu, m.rightHandMaxGapUu);

            AddAssert(r.assertions, r.failures, $"{prefix}_completed", m.completed && m.handSamples > 0,
                $"Completed climb on {m.ledgeName} (topY={m.targetTopY:F2})",
                $"completed={m.completed}, handSamples={m.handSamples}, exitPop={m.exitPopUu:F4}");
            AddAssert(r.assertions, r.failures, $"{prefix}_hands_contact",
                maxHandPen <= PenetrationLimitUu && maxHandGap <= LedgeHandMaxGapLimitUu,
                $"Hands pen <= {PenetrationLimitUu:F3} UU & gap <= {LedgeHandMaxGapLimitUu:F3} UU",
                $"pen=({m.leftHandMaxPenUu:F4},{m.rightHandMaxPenUu:F4}), gap=({m.leftHandMaxGapUu:F4},{m.rightHandMaxGapUu:F4})");
            AddAssert(r.assertions, r.failures, $"{prefix}_wall_feet_contact",
                m.wallFootSamples > 0 && m.wallFootMaxGapUu <= LedgeFootWallMaxGapLimitUu,
                $"Wall foot gap <= {LedgeFootWallMaxGapLimitUu:F3} UU",
                $"samples={m.wallFootSamples}, maxGap={m.wallFootMaxGapUu:F4}");
            AddAssert(r.assertions, r.failures, $"{prefix}_limb_body_no_clip",
                m.limbBodyMaxPenUu <= PenetrationLimitUu,
                $"Limb/body pen <= {PenetrationLimitUu:F3} UU", $"{m.limbBodyMaxPenUu:F4} UU");
            AddAssert(r.assertions, r.failures, $"{prefix}_step_up_grounded",
                m.finishMinFootY >= m.targetTopY - 0.02f && m.finishFootTopGapUu <= LedgeFootWallMaxGapLimitUu,
                $"Finish feet >= {m.targetTopY - 0.02f:F2} UU",
                $"minFootY={m.finishMinFootY:F4}, topGap={m.finishFootTopGapUu:F4}");
        }

        private static void EvaluatePerfBudgetReport(PerfBudgetReport r)
        {
            AddAssert(r.assertions, r.failures, "tris_budget", r.activeTriangles <= MaxActiveTriangles,
                $"Active tris <= {MaxActiveTriangles:N0}", $"{r.activeTriangles:N0} tris");
            AddAssert(r.assertions, r.failures, "textures_clamped_1024", r.oversizedTextureCount == 0,
                $"All bound textures <= {MaxTextureDimPx}px", $"maxPx={r.maxSceneTexturePx}, oversized={r.oversizedTextureCount}");
            AddAssert(r.assertions, r.failures, "shadow_lights_budget",
                r.directionalShadowLights <= MaxDirectionalShadowLights && r.localShadowLights <= MaxLocalShadowLights,
                $"<= {MaxDirectionalShadowLights} dir & <= {MaxLocalShadowLights} local shadow lights",
                $"dir={r.directionalShadowLights}, local={r.localShadowLights}");
            AddAssert(r.assertions, r.failures, "framerate_hz_sync_config",
                r.frameRateConfigPresent && string.Equals(r.configuredFrameRateMode, SeamkeepFrameRateMode.MatchMonitor.ToString(), StringComparison.Ordinal),
                "SeamkeepFrameRateConfig present & MatchMonitor Hz-sync",
                $"present={r.frameRateConfigPresent}, mode={r.configuredFrameRateMode}");
            AddAssert(r.assertions, r.failures, "rigidbody_interpolation", r.nonInterpolatedRigidbodies == 0,
                "All pushable Rigidbodies use RigidbodyInterpolation.Interpolate",
                $"checked={r.pushableRigidbodiesChecked}, nonInterpolated={r.nonInterpolatedRigidbodies}");
            AddAssert(r.assertions, r.failures, "zero_hotpath_gc_allocations", r.hotPathGcViolationsCount == 0,
                "0 hot-path GC allocating patterns in Core/World/Gameplay/UI scripts",
                $"violations={r.hotPathGcViolationsCount}");
            if (r.fpsMeasured)
            {
                AddAssert(r.assertions, r.failures, "runtime_fps_floor", r.measuredFps >= MinTargetFps,
                    $"Live PlayMode FPS >= {MinTargetFps:F0} (RTX 2050 floor)",
                    $"{r.measuredFps:F1} FPS (Gen0Collections={r.steadyStateGen0Collections})");
            }

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Tris={r.activeTriangles:N0}, MaxTex={r.maxSceneTexturePx}px, ShadLights={r.directionalShadowLights}d+{r.localShadowLights}l, HzSync={r.configuredFrameRateMode}, GcViol={r.hotPathGcViolationsCount}, FPS={r.measuredFps:F1}",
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
            if (!passed) failures.Add($"{id}: expected [{expected}], got [{actual}]");
        }

        private static void LogProbeSummary(string probe, bool passed, string metrics, List<string> failures)
        {
            if (passed) Debug.Log($"[Seamkeep Diagnostics] PASS {probe} | {metrics}");
            else Debug.LogError($"[Seamkeep Diagnostics] FAIL {probe} | {metrics} | Failures: {string.Join("; ", failures)}");
        }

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

            Bounds b = col.bounds;
            float px = Mathf.Min(Mathf.Abs(worldPoint.x - b.min.x), Mathf.Abs(b.max.x - worldPoint.x));
            float py = Mathf.Min(Mathf.Abs(worldPoint.y - b.min.y), Mathf.Abs(b.max.y - worldPoint.y));
            float pz = Mathf.Min(Mathf.Abs(worldPoint.z - b.min.z), Mathf.Abs(b.max.z - worldPoint.z));
            gapDistance = 0f;
            return Mathf.Min(px, Mathf.Min(py, pz));
        }

        private static string GetReportFileName(ProbeKind kind)
        {
            switch (kind)
            {
                case ProbeKind.CoreIntegrity: return "diag_core_integrity.json";
                case ProbeKind.LocomotionIk: return "diag_locomotion_ik.json";
                case ProbeKind.PerfBudget: return "diag_perf_budget.json";
                default: return "diag_all_lean_probes.json";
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
