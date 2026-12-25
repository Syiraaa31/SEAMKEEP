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
        Description = "Runs live PlayMode Push, Crouch, and LedgeClimb (1.40 UU & 2.00 UU) contact clipping & floating-gap audit. Hard-fails if hands/feet/knees/head/chest penetrate > 0.025 UU or if LedgeClimb hands/feet float off the ledge lip or wall.",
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
        Description = "Captures high-res PlayMode contact close-up PNGs (qa_closeup_push_hands.png, qa_closeup_push_feet.png, qa_closeup_crouch.png, qa_closeup_ledge_side.png, qa_closeup_ledge_front.png) for mandatory visual inspection.",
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

    [McpForUnityTool(
        "seamkeep_entity_integrity_audit",
        Description = "Audits active scene in BOTH Edit Mode and Play Mode. Hard-fails if Player_SeamDoll count != 1, SK_SeamDoll rigged hierarchies (including leaked HideAndDontSave clones) != 1, any Animator lacks controller/valid avatar or stays stuck in T-Pose, or duplicate cameras/listeners/managers exist.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 60)]
    public static class SeamkeepEntityIntegrityAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to poll/read result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing.", Required = false)]
            public string scene_path { get; set; }

            [ToolParameter("Whether to also enter PlayMode to verify live Animator/T-Pose & runtime entity counts (default true).", Required = false, DefaultValue = "true")]
            public bool check_playmode { get; set; } = true;
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.EntityIntegrity, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_prop_solidity_audit",
        Description = "Probe #7: Scans all visible solid furniture/prop renderers (excluding non-solid FX/background/decals and Player_SeamDoll). Hard-fails if any solid furniture/prop lacks an enabled non-trigger Collider or has floating detached sub-parts separated by > 0.03 UU.",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 60)]
    public static class SeamkeepPropSolidityAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to read latest result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing.", Required = false)]
            public string scene_path { get; set; }
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.PropSolidity, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_layout_sanity_audit",
        Description = "Probe #8: Audits solid-furniture interpenetration (> 0.08 UU), ungrounded props hovering > 0.01 UU, missing UVs or untextured placeholder meshes on organic props, rug vs ajar door sweep clearance, Under-Bed Living Base entry clearances (1.40 UU standing & 0.88 UU crouched), and RTX 2050 budgets (tris, <= 1024px textures, shadow lights).",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 60)]
    public static class SeamkeepLayoutSanityAuditTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Action: 'run' to start audit (default) or 'status' to read latest result.", Required = false, DefaultValue = "run")]
            public string action { get; set; }

            [ToolParameter("Optional Unity scene path to open before auditing.", Required = false)]
            public string scene_path { get; set; }
        }

        public static object HandleCommand(JObject @params)
        {
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.LayoutSanity, @params);
        }
    }

    [McpForUnityTool(
        "seamkeep_collider_fidelity_and_luminance_audit",
        Description = "Probe #9: Audits Collider-to-Mesh fidelity (<= 0.15 UU max overhang; floor-walkable props Rug/Gamepad/Comic <= 0.25 UU collider top & raycast) AND live PlayMode default-mood interior readability luminance (room >= 0.28 sRGB excluding outside sky; Player_SeamDoll bbox >= 0.20 sRGB).",
        AutoRegister = true,
        Group = "core",
        RequiresPolling = true,
        PollAction = "status",
        MaxPollSeconds = 60)]
    public static class SeamkeepColliderFidelityAndLuminanceAuditTool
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
            return SeamkeepMCPDiagnostics.HandleMcpToolCommand(SeamkeepMCPDiagnostics.ProbeKind.ColliderFidelityAndLuminance, @params);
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
            EntityIntegrity = 6,
            PropSolidity = 7,
            LayoutSanity = 8,
            ColliderFidelityAndLuminance = 9,
            All = 99
        }

        private const string PrefPendingProbe = "Seamkeep_Diag_PendingProbe";
        private const string PrefRunningState = "Seamkeep_Diag_RunningState"; // "", "starting", "running", "done"
        private const string PrefMeasureFps = "Seamkeep_Diag_MeasureFps";
        private const string PrefActiveReportPath = "Seamkeep_Diag_ReportPath";
        private const string PrefEditIntegrityJson = "Seamkeep_Diag_EditIntegrityJson";

        private const float PlantHeightToleranceUu = 0.06f;
        private const float WalkPushSlipLimitUu = 0.06f;
        private const float RunSlipLimitUu = 0.09f;
        private const float PenetrationLimitUu = 0.025f;
        private const float LedgeHandMaxGapLimitUu = 0.045f;
        private const float LedgeFootWallMaxGapLimitUu = 0.060f;
        private const float FloatingPropLimitUu = 0.01f;
        private const float DetachedSubPartLimitUu = 0.03f;
        private const float FurnitureInterpenetrationLimitUu = 0.08f;
        private const float ColliderMeshOverhangLimitUu = 0.15f;
        private const float FloorPropMaxHeightUu = 0.25f;
        private const float MinRoomLuminanceSrgb = 0.28f;
        private const float MinDollLuminanceSrgb = 0.20f;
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
            public LedgeAuditMetrics ledge140 = new LedgeAuditMetrics { ledgeName = "Ledge_BookStack_140", targetTopY = 1.40f };
            public LedgeAuditMetrics ledge200 = new LedgeAuditMetrics { ledgeName = "Ledge_BookStack_200", targetTopY = 2.00f };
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
            public string ledgeSideImage;
            public string ledgeFrontImage;
            public float capturePushLeftHandPenUu;
            public float capturePushRightHandPenUu;
            public float capturePushStandoffUu;
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class EntityIntegritySnapshot
        {
            public string mode; // "EditMode" or "PlayMode"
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
        public sealed class EntityIntegrityReport
        {
            public string probe = "seamkeep_entity_integrity_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public EntityIntegritySnapshot editMode;
            public EntityIntegritySnapshot playMode;
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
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
            public int totalSceneTriangles;
            public int maxSceneTexturePx;
            public int oversizedTextureCount;
            public int directionalShadowLights;
            public int localShadowLights;
            public float measuredFps;
            public bool fpsMeasured;
            public List<string> materialIssues = new List<string>();
            public List<string> floatingProps = new List<string>();
            public List<string> walkableColliderIssues = new List<string>();
            public List<string> budgetIssues = new List<string>();
            public List<string> consoleErrors = new List<string>();
            public List<string> consoleWarnings = new List<string>();
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class PropSolidityReport
        {
            public string probe = "seamkeep_prop_solidity_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public int totalVisibleRenderersChecked;
            public int excludedNonSolidCount;
            public int missingColliderCount;
            public int detachedSubPartCount;
            public List<string> missingColliderObjects = new List<string>();
            public List<string> detachedSubPartIssues = new List<string>();
            public List<string> offendingObjects = new List<string>();
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class LayoutSanityReport
        {
            public string probe = "seamkeep_layout_sanity_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public int activeTriangles;
            public int maxTextureImportSizePx;
            public int oversizedTextureCount;
            public int directionalShadowLights;
            public int localShadowLights;
            public int interpenetrationCount;
            public int ungroundedPropCount;
            public int uvOrPlaceholderCount;
            public int doorRugConflictCount;
            public int underBedTunnelBlockerCount;
            public bool underBedChecked;
            public bool underBedCrouchClear;
            public bool underBedStandingClear;
            public List<string> interpenetrations = new List<string>();
            public List<string> ungroundedProps = new List<string>();
            public List<string> uvOrPlaceholderIssues = new List<string>();
            public List<string> doorRugConflicts = new List<string>();
            public List<string> underBedTunnelBlockers = new List<string>();
            public List<string> budgetIssues = new List<string>();
            public List<string> offendingObjects = new List<string>();
            public List<DiagAssertion> assertions = new List<DiagAssertion>();
            public List<string> failures = new List<string>();
        }

        [Serializable]
        public sealed class ColliderFidelityAndLuminanceReport
        {
            public string probe = "seamkeep_collider_fidelity_and_luminance_audit";
            public string timestampUtc;
            public string sceneName;
            public bool passed;
            public int totalCollidersChecked;
            public int overhangViolationsCount;
            public float maxColliderOverhangUu;
            public int floorPropViolationsCount;
            public float maxFloorPropColliderTopUu;
            public float maxFloorPropRaycastTopUu;
            public bool luminanceMeasured;
            public float roomMeanLuminanceSrgb;
            public float dollMeanLuminanceSrgb;
            public int roomPixelsSampled;
            public int dollPixelsSampled;
            public List<string> overhangViolations = new List<string>();
            public List<string> floorPropViolations = new List<string>();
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
            public EntityIntegrityReport entityIntegrity;
            public PropSolidityReport propSolidity;
            public LayoutSanityReport layoutSanity;
            public ColliderFidelityAndLuminanceReport colliderLuminance;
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

        [MenuItem("Tools/Seamkeep/QA/6. Entity Integrity Audit", false, 35)]
        public static void MenuEntityIntegrityAudit() => StartProbe(ProbeKind.EntityIntegrity, null, true);

        [MenuItem("Tools/Seamkeep/QA/7. Prop Solidity Audit", false, 36)]
        public static void MenuPropSolidityAudit() => StartProbe(ProbeKind.PropSolidity, null, false);

        [MenuItem("Tools/Seamkeep/QA/8. Layout Sanity Audit", false, 37)]
        public static void MenuLayoutSanityAudit() => StartProbe(ProbeKind.LayoutSanity, null, false);

        [MenuItem("Tools/Seamkeep/QA/9. Collider Fidelity & Luminance Audit", false, 38)]
        public static void MenuColliderFidelityAndLuminanceAudit() => StartProbe(ProbeKind.ColliderFidelityAndLuminance, null, true);

        [MenuItem("Tools/Seamkeep/QA/Purge Leaked Doll Clones", false, 40)]
        public static void MenuPurgeLeakedClones()
        {
            int removed = PurgeLeakedDollClonesOnly();
            Debug.Log($"[Seamkeep Diagnostics] Purged {removed} leaked non-preview doll clone(s).");
        }

        [MenuItem("Tools/Seamkeep/QA/Run All Autonomous Diagnostics", false, 45)]
        public static void MenuRunAllDiagnostics() => StartProbe(ProbeKind.All, null, true);

        /// <summary>
        /// Strictly idempotent pre-spawn sanitizer called by Seamkeep scene builders BEFORE
        /// creating Player_SeamDoll: destroys any pre-existing Player_SeamDoll, stray SK_SeamDoll
        /// rigs in the active scene, AND any leaked non-preview HideAndDontSave SK_SeamDoll(Clone) ghosts.
        /// </summary>
        public static int PurgeExistingDollsAndLeakedClones()
        {
            int destroyed = 0;
            Scene activeScene = SceneManager.GetActiveScene();
            HashSet<GameObject> toDestroy = new HashSet<GameObject>();

            // 1. Any existing Player_SeamDoll or SeamDollController in loaded scenes
            SeamDollController[] controllers = UnityEngine.Object.FindObjectsByType<SeamDollController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < controllers.Length; i++)
            {
                if (controllers[i] != null)
                {
                    toDestroy.Add(controllers[i].transform.root.gameObject);
                }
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

            // 2. Any non-persistent, non-preview leaked HideAndDontSave SK_SeamDoll / CC0_SourceAvatar clones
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

        /// <summary>
        /// Purges ONLY leaked non-preview HideAndDontSave doll clones outside valid loaded scenes
        /// (leaves the legitimate Player_SeamDoll in the active scene untouched).
        /// </summary>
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

                // Unassigned/invalid scene (handle == 0, HideAndDontSave ghost) OR stray SK_SeamDoll clone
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

            // Static-only SceneReadiness runs synchronously without entering PlayMode
            if (kind == ProbeKind.SceneReadiness && !measureFps && !EditorApplication.isPlaying)
            {
                if (!EnsureSceneOpen(scenePath, requireDoll: false, out string openErr))
                {
                    return new ErrorResponse(openErr);
                }

                SceneReadinessReport rep = RunStaticSceneReadinessChecks();
                EvaluateSceneReadinessReport(rep);
                string path = WriteReport(GetReportFileName(ProbeKind.SceneReadiness), rep);
                return BuildFinalMcpResult(rep.passed, $"Scene readiness audit {(rep.passed ? "PASSED" : "HARD-FAILED")}.", path, rep);
            }

            // Edit-only EntityIntegrity runs synchronously when check_playmode=false
            if (kind == ProbeKind.EntityIntegrity && !checkPlayMode && !EditorApplication.isPlaying)
            {
                if (!EnsureSceneOpen(scenePath, requireDoll: false, out string openErr))
                {
                    return new ErrorResponse(openErr);
                }

                EntityIntegrityReport rep = new EntityIntegrityReport
                {
                    timestampUtc = DateTime.UtcNow.ToString("O"),
                    sceneName = SceneManager.GetActiveScene().name,
                    editMode = CaptureEntityIntegritySnapshot(isPlayMode: false)
                };
                EvaluateEntityIntegrityReport(rep);
                string path = WriteReport(GetReportFileName(ProbeKind.EntityIntegrity), rep);
                return BuildFinalMcpResult(rep.passed, $"Entity integrity audit (EditMode) {(rep.passed ? "PASSED" : "HARD-FAILED")}.", path, rep);
            }

            // Probe #7 (Prop Solidity) runs synchronously in active scene (EditMode or PlayMode)
            if (kind == ProbeKind.PropSolidity)
            {
                if (!EditorApplication.isPlaying && !EnsureSceneOpen(scenePath, requireDoll: false, out string openErr))
                {
                    return new ErrorResponse(openErr);
                }

                PropSolidityReport rep = RunPropSolidityAudit();
                EvaluatePropSolidityReport(rep);
                string path = WriteReport(GetReportFileName(ProbeKind.PropSolidity), rep);
                return BuildFinalMcpResult(rep.passed, $"Prop solidity audit {(rep.passed ? "PASSED" : "HARD-FAILED")}.", path, rep);
            }

            // Probe #8 (Layout Sanity) runs synchronously in active scene (EditMode or PlayMode)
            if (kind == ProbeKind.LayoutSanity)
            {
                if (!EditorApplication.isPlaying && !EnsureSceneOpen(scenePath, requireDoll: false, out string openErr))
                {
                    return new ErrorResponse(openErr);
                }

                LayoutSanityReport rep = RunLayoutSanityAudit();
                EvaluateLayoutSanityReport(rep);
                string path = WriteReport(GetReportFileName(ProbeKind.LayoutSanity), rep);
                return BuildFinalMcpResult(rep.passed, $"Layout sanity audit {(rep.passed ? "PASSED" : "HARD-FAILED")}.", path, rep);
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

            // Probes #7 & #8 execute synchronously without forcing PlayMode restart
            if (kind == ProbeKind.PropSolidity)
            {
                if (!EditorApplication.isPlaying && !EnsureSceneOpen(scenePath, requireDoll: false, out error))
                {
                    Debug.LogError($"[Seamkeep Diagnostics] {error}");
                    return false;
                }

                PropSolidityReport rep = RunPropSolidityAudit();
                EvaluatePropSolidityReport(rep);
                reportPath = WriteReport(GetReportFileName(ProbeKind.PropSolidity), rep);
                return true;
            }

            if (kind == ProbeKind.LayoutSanity)
            {
                if (!EditorApplication.isPlaying && !EnsureSceneOpen(scenePath, requireDoll: false, out error))
                {
                    Debug.LogError($"[Seamkeep Diagnostics] {error}");
                    return false;
                }

                LayoutSanityReport rep = RunLayoutSanityAudit();
                EvaluateLayoutSanityReport(rep);
                reportPath = WriteReport(GetReportFileName(ProbeKind.LayoutSanity), rep);
                return true;
            }

            bool requireDoll = kind != ProbeKind.SceneReadiness && kind != ProbeKind.EntityIntegrity;
            if (!EditorApplication.isPlaying)
            {
                if (!EnsureSceneOpen(scenePath, requireDoll, out error))
                {
                    Debug.LogError($"[Seamkeep Diagnostics] {error}");
                    return false;
                }

                // Capture EditMode Entity Integrity snapshot BEFORE entering PlayMode (survives Domain Reload!)
                if (kind == ProbeKind.EntityIntegrity || kind == ProbeKind.All)
                {
                    EntityIntegritySnapshot editSnap = CaptureEntityIntegritySnapshot(isPlayMode: false);
                    EditorPrefs.SetString(PrefEditIntegrityJson, JsonUtility.ToJson(editSnap));
                }
                else
                {
                    EditorPrefs.DeleteKey(PrefEditIntegrityJson);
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
            ColliderLuminance_Play,
            EntityIntegrity_Play,
            FootSlide_Walk,
            FootSlide_Run,
            FootSlide_CrouchWalk,
            FootSlide_Push,
            Clipping_Push,
            Clipping_Crouch,
            Clipping_Ledge140,
            Clipping_Ledge200,
            Camera_OpenSweep,
            Camera_TunnelSweep,
            Camera_CornerSweep,
            Closeups_Push,
            Closeups_Crouch,
            Closeups_Ledge,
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

        private static Camera _closeupCam;
        private static RenderTexture _closeupRt;
        private static Texture2D _closeupTex;

        // Per-run reports
        private static FootSlideReport _footReport;
        private static ContactClippingReport _clipReport;
        private static CameraOcclusionReport _camReport;
        private static ContactCloseupsReport _closeupReport;
        private static SceneReadinessReport _readinessReport;
        private static EntityIntegrityReport _entityReport;
        private static PropSolidityReport _propSolidityReport;
        private static LayoutSanityReport _layoutSanityReport;
        private static ColliderFidelityAndLuminanceReport _colliderLuminanceReport;

        // Stage scratch state
        private static FootSlipTracker _slipTracker;
        private static Vector3 _pushStartPos;
        private static bool _pushBraceSampled;
        private static Vector3 _pushBraceRefPos;
        private static bool _ledgeJumpSent;
        private static bool _ledgeSawClimb;
        private static Collider _activeLedgeCollider;
        private static int _camAngleIndex;
        private static float _camAngleTimer;
        private static bool _capturedPushHands;
        private static bool _capturedPushFeet;
        private static bool _capturedCrouch;
        private static readonly List<Color32[]> LedgeSideTiles = new List<Color32[]>(4);
        private static readonly List<Color32[]> LedgeFrontTiles = new List<Color32[]>(2);
        private static int _ledgeSideCaptureIdx;
        private static int _ledgeFrontCaptureIdx;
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

            _footReport = null;
            _clipReport = null;
            _camReport = null;
            _closeupReport = null;
            _readinessReport = null;
            _entityReport = null;
            _propSolidityReport = null;
            _layoutSanityReport = null;
            _colliderLuminanceReport = null;

            _stageQueue = new Queue<Stage>();
            _stageQueue.Enqueue(Stage.Warmup);

            // Probe #9 runs immediately after Warmup at default spawn & default mood BEFORE any teleports!
            if (kind == ProbeKind.ColliderFidelityAndLuminance || kind == ProbeKind.All)
            {
                _colliderLuminanceReport = new ColliderFidelityAndLuminanceReport
                {
                    timestampUtc = nowUtc,
                    sceneName = sceneName
                };
                _stageQueue.Enqueue(Stage.ColliderLuminance_Play);
            }

            if (kind == ProbeKind.EntityIntegrity || kind == ProbeKind.All)
            {
                _entityReport = new EntityIntegrityReport
                {
                    timestampUtc = nowUtc,
                    sceneName = sceneName
                };
                string editJson = EditorPrefs.GetString(PrefEditIntegrityJson, string.Empty);
                if (!string.IsNullOrEmpty(editJson))
                {
                    _entityReport.editMode = JsonUtility.FromJson<EntityIntegritySnapshot>(editJson);
                }
                _stageQueue.Enqueue(Stage.EntityIntegrity_Play);
            }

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
                _stageQueue.Enqueue(Stage.Clipping_Ledge140);
                _stageQueue.Enqueue(Stage.Clipping_Ledge200);
            }

            if (kind == ProbeKind.CameraOcclusion || kind == ProbeKind.All)
            {
                _camReport = new CameraOcclusionReport { timestampUtc = nowUtc, sceneName = sceneName };
                _stageQueue.Enqueue(Stage.Camera_OpenSweep);
                _stageQueue.Enqueue(Stage.Camera_TunnelSweep);
                if (IsBedroomHubScene)
                {
                    _stageQueue.Enqueue(Stage.Camera_CornerSweep);
                }
            }

            if (kind == ProbeKind.CaptureCloseups || kind == ProbeKind.All)
            {
                _closeupReport = new ContactCloseupsReport { timestampUtc = nowUtc, sceneName = sceneName };
                CreateCloseupCamera();
                _stageQueue.Enqueue(Stage.Closeups_Push);
                _stageQueue.Enqueue(Stage.Closeups_Crouch);
                _stageQueue.Enqueue(Stage.Closeups_Ledge);
            }

            if (kind == ProbeKind.SceneReadiness || kind == ProbeKind.All)
            {
                _readinessReport = RunStaticSceneReadinessChecks();
                if (measureFps)
                {
                    _stageQueue.Enqueue(Stage.Readiness_Fps);
                }
            }

            if (kind == ProbeKind.PropSolidity || kind == ProbeKind.All)
            {
                _propSolidityReport = RunPropSolidityAudit();
            }

            if (kind == ProbeKind.LayoutSanity || kind == ProbeKind.All)
            {
                _layoutSanityReport = RunLayoutSanityAudit();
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
                    if (_stageTime >= 0.25f) AdvanceStage();
                    break;
                case Stage.ColliderLuminance_Play:
                    TickColliderLuminancePlay();
                    break;
                case Stage.EntityIntegrity_Play:
                    TickEntityIntegrityPlay();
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
                case Stage.Clipping_Ledge140:
                    TickClippingLedge(_clipReport.ledge140, isHigh200: false);
                    break;
                case Stage.Clipping_Ledge200:
                    TickClippingLedge(_clipReport.ledge200, isHigh200: true);
                    break;
                case Stage.Camera_OpenSweep:
                    TickCameraSweep(zoneKind: 0, dt);
                    break;
                case Stage.Camera_TunnelSweep:
                    TickCameraSweep(zoneKind: 1, dt);
                    break;
                case Stage.Camera_CornerSweep:
                    TickCameraSweep(zoneKind: 2, dt);
                    break;
                case Stage.Closeups_Push:
                    TickCloseupsPush();
                    break;
                case Stage.Closeups_Crouch:
                    TickCloseupsCrouch();
                    break;
                case Stage.Closeups_Ledge:
                    TickCloseupsLedge();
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

                case Stage.ColliderLuminance_Play:
                    if (_input != null) _input.SetVirtualInput(default);
                    break;

                case Stage.EntityIntegrity_Play:
                    if (_input != null) _input.SetVirtualInput(default);
                    break;

                case Stage.Clipping_Ledge140:
                    SetupLedgeScenario(isHigh200: false);
                    _ledgeJumpSent = false;
                    _ledgeSawClimb = false;
                    break;

                case Stage.Clipping_Ledge200:
                    SetupLedgeScenario(isHigh200: true);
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

                case Stage.Camera_CornerSweep:
                    SetupCornerCameraSpot();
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

                case Stage.Closeups_Ledge:
                    SetupLedgeScenario(isHigh200: false);
                    _ledgeJumpSent = false;
                    _ledgeSawClimb = false;
                    LedgeSideTiles.Clear();
                    LedgeFrontTiles.Clear();
                    _ledgeSideCaptureIdx = 0;
                    _ledgeFrontCaptureIdx = 0;
                    break;

                case Stage.Readiness_Fps:
                    if (_input != null) _input.SetVirtualInput(default);
                    _fpsAccumTime = 0f;
                    _fpsFrames = 0;
                    break;
            }
        }

        // =====================================================================
        // Scenario Positioning Helpers (Gym + Bedroom v2 + Bedroom v3 + Bedroom v4 compatible)
        // =====================================================================
        private static bool IsGymScene => string.Equals(SceneManager.GetActiveScene().name, "Gym_MovementTest", StringComparison.Ordinal);
        private static bool IsBedroomV3Scene => string.Equals(SceneManager.GetActiveScene().name, "Seamkeep_Bedroom_v3", StringComparison.Ordinal);
        private static bool IsBedroomV4Scene => string.Equals(SceneManager.GetActiveScene().name, "Seamkeep_Bedroom_v4", StringComparison.Ordinal);
        private static bool IsBedroomHubScene => IsBedroomV3Scene || IsBedroomV4Scene;

        private static void SetupOpenRunway(float facingYaw)
        {
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(facingYaw);
            Vector3 pos = IsGymScene
                ? new Vector3(-14.0f, 0.03f, -18.0f)
                : (IsBedroomV4Scene
                    ? new Vector3(-4.5f, 0.03f, -10.5f)
                    : (IsBedroomHubScene ? new Vector3(-7.0f, 0.03f, -10.5f) : new Vector3(0f, 0.03f, -2.0f)));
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
            else if (IsBedroomV4Scene)
            {
                // SE corner of City Road Rug: pushing +Z glides cleanly across rug & oak floor!
                _pushBox.transform.SetPositionAndRotation(new Vector3(7.0f, 0.0f, -5.5f), Quaternion.identity);
            }
            else if (IsBedroomHubScene)
            {
                // Just South of the beveled rug lip so pushing +Z glides cleanly onto the play rug!
                _pushBox.transform.SetPositionAndRotation(new Vector3(1.5f, 0.0f, -14.1f), Quaternion.identity);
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
            if (IsGymScene)
            {
                if (_camRig != null) _camRig.SetOrbitalYaw(0f);
                _doll.TeleportTo(new Vector3(-3.6f, 0.03f, -11.2f), Quaternion.identity);
            }
            else if (IsBedroomV4Scene)
            {
                // Enter deep into the wide-open 2.10 UU Under-Bed Living Base cavern from East side (-X)!
                if (_camRig != null) _camRig.SetOrbitalYaw(-90f);
                _doll.TeleportTo(new Vector3(-6.8f, 0.03f, -2.2f), Quaternion.Euler(0f, -90f, 0f));
            }
            else if (IsBedroomHubScene)
            {
                if (_camRig != null) _camRig.SetOrbitalYaw(0f);
                // Enter deep into the 2.05 UU Under-Bed Living Base cavern from South entrance!
                _doll.TeleportTo(new Vector3(-18.5f, 0.03f, -0.6f), Quaternion.identity);
            }
            else
            {
                if (_camRig != null) _camRig.SetOrbitalYaw(0f);
                GameObject bed = GameObject.Find("Bed_Frame") ?? GameObject.Find("ENV_Bed_v2");
                Vector3 pos = bed != null
                    ? new Vector3(bed.transform.position.x, 0.03f, bed.transform.position.z - 4.0f)
                    : new Vector3(0f, 0.03f, 0f);
                _doll.TeleportTo(pos, Quaternion.identity);
            }
        }

        private static void SetupLedgeScenario(bool isHigh200)
        {
            _activeLedgeCollider = null;
            if (_doll == null) return;
            if (_camRig != null) _camRig.SetOrbitalYaw(0f);
            if (IsGymScene)
            {
                string ledgeName = isHigh200 ? "Ledge_BookStack_200" : "Ledge_BookStack_140";
                GameObject ledgeGo = GameObject.Find(ledgeName);
                _activeLedgeCollider = ledgeGo != null ? ledgeGo.GetComponentInChildren<Collider>() : null;
                Vector3 startPos = isHigh200
                    ? new Vector3(7.4f, 0.03f, 5.05f)
                    : new Vector3(3.2f, 0.03f, 5.20f);
                _doll.TeleportTo(startPos, Quaternion.identity);
            }
            else if (IsBedroomV4Scene)
            {
                if (!isHigh200)
                {
                    // Organic Climb #1: Nightstand (Y=2.85) -> Boy's Bed Mattress (topY=4.30, Delta=1.45 UU!)
                    GameObject bedSlab = GameObject.Find("Col_Bed_MattressSlab") ?? GameObject.Find("ENV_Bed_v4");
                    _activeLedgeCollider = bedSlab != null ? bedSlab.GetComponentInChildren<Collider>() : null;
                    if (_clipReport != null)
                    {
                        _clipReport.ledge140.ledgeName = "Nightstand_To_Bed";
                        _clipReport.ledge140.targetTopY = 4.30f;
                    }
                    _doll.TeleportTo(new Vector3(-16.1f, 2.88f, -13.55f), Quaternion.identity);
                }
                else
                {
                    // Organic Climb #2: Floor (Y=0.00) -> Wooden Stool (topY=1.90, Delta=1.90 UU!)
                    GameObject stoolCol = GameObject.Find("Col_WoodenStool") ?? GameObject.Find("CC0_Stool_Wooden");
                    _activeLedgeCollider = stoolCol != null ? stoolCol.GetComponentInChildren<Collider>() : null;
                    if (_clipReport != null)
                    {
                        _clipReport.ledge200.ledgeName = "Floor_To_WoodenStool";
                        _clipReport.ledge200.targetTopY = 1.90f;
                    }
                    _doll.TeleportTo(new Vector3(-11.5f, 0.03f, -16.15f), Quaternion.identity);
                }
            }
            else if (IsBedroomHubScene)
            {
                if (!isHigh200)
                {
                    // BookStack Step 4 (Y=1.40) -> Nightstand (topY=2.85, Delta=1.45 UU!)
                    GameObject ns = GameObject.Find("Col_Nightstand") ?? GameObject.Find("CC0_Nightstand_Painted") ?? GameObject.Find("ENV_Nightstand_v3");
                    _activeLedgeCollider = ns != null ? ns.GetComponentInChildren<Collider>() : null;
                    if (_clipReport != null)
                    {
                        _clipReport.ledge140.ledgeName = "BookStack_To_Nightstand";
                        _clipReport.ledge140.targetTopY = 2.85f;
                    }
                    _doll.TeleportTo(new Vector3(-10.4f, 1.43f, -5.05f), Quaternion.identity);
                }
                else
                {
                    // Nightstand (Y=2.85) -> Hero Bed Mattress (topY=4.35, Delta=1.50 UU!)
                    GameObject bedSlab = GameObject.Find("Col_Bed_MattressSlab") ?? GameObject.Find("ENV_Bed_v4") ?? GameObject.Find("ENV_Bed_v3");
                    _activeLedgeCollider = bedSlab != null ? bedSlab.GetComponentInChildren<Collider>() : null;
                    if (_clipReport != null)
                    {
                        _clipReport.ledge200.ledgeName = "Nightstand_To_Bed";
                        _clipReport.ledge200.targetTopY = 4.35f;
                    }
                    _doll.TeleportTo(new Vector3(-10.2f, 2.88f, -1.05f), Quaternion.identity);
                }
            }
            else
            {
                _doll.TeleportTo(new Vector3(0f, 0.03f, 0f), Quaternion.identity);
            }
        }

        private static void SetupOpenCameraSpot()
        {
            if (_doll == null) return;
            Vector3 pos = IsGymScene
                ? new Vector3(0f, 0.03f, -14.0f)
                : (IsBedroomV4Scene
                    ? new Vector3(2.0f, 0.03f, -1.5f)
                    : (IsBedroomHubScene ? new Vector3(-2.0f, 0.03f, -9.5f) : new Vector3(0f, 0.03f, 0f)));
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
            else if (IsBedroomV4Scene)
            {
                // Deep INSIDE the 2.10 UU Under-Bed Living Base cavern!
                _doll.TeleportTo(new Vector3(-13.5f, 0.03f, -2.2f), Quaternion.identity);
            }
            else if (IsBedroomHubScene)
            {
                // Deep INSIDE the 2.05 UU Under-Bed Living Base cavern!
                _doll.TeleportTo(new Vector3(-18.2f, 0.03f, 6.2f), Quaternion.identity);
            }
            else
            {
                GameObject bed = GameObject.Find("Bed_Frame") ?? GameObject.Find("ENV_Bed_v2");
                Vector3 pos = bed != null ? new Vector3(bed.transform.position.x, 0.03f, bed.transform.position.z) : new Vector3(0f, 0.03f, 0f);
                _doll.TeleportTo(pos, Quaternion.identity);
            }

            if (_input != null)
            {
                _input.SetVirtualInput(new SeamInputReader.VirtualInputState { CrouchHeld = true });
            }
        }

        private static void SetupCornerCameraSpot()
        {
            if (_doll == null) return;
            // SidequestPocket_BrokenToy between Wardrobe, Bookshelf & Toy Chest in Bedroom v4!
            Vector3 pos = IsBedroomV4Scene ? new Vector3(12.0f, 0.03f, -1.2f) : new Vector3(17.8f, 0.03f, -2.5f);
            _doll.TeleportTo(pos, Quaternion.identity);
            if (_input != null)
            {
                _input.SetVirtualInput(default);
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

        private static void TickClippingLedge(LedgeAuditMetrics metrics, bool isHigh200)
        {
            bool supportsLedge = IsGymScene || IsBedroomHubScene;
            if (_doll == null || _input == null || !supportsLedge)
            {
                if (metrics != null && !supportsLedge) metrics.completed = true;
                if (_clipReport != null && !supportsLedge) _clipReport.ledgeClimbCompleted = true;
                AdvanceStage();
                return;
            }

            float jumpTriggerZ;
            if (IsGymScene)
            {
                jumpTriggerZ = isHigh200 ? 5.65f : 5.76f;
            }
            else if (IsBedroomV4Scene)
            {
                // Bedroom v4 (38x42): Nightstand -> Bed (South wall Z=-12.0, trigger <= 0.45 UU for ground LedgeClimb!) & Floor -> Stool (South face Z=-15.11)
                jumpTriggerZ = isHigh200 ? -15.62f : -12.48f;
            }
            else
            {
                // Bedroom v3: BookStack4 -> Nightstand (wall Z=-4.075) & Nightstand -> Bed (wall Z=+0.30)
                jumpTriggerZ = isHigh200 ? -0.30f : -4.60f;
            }

            bool jumpPress = false;
            if (!_ledgeJumpSent && _doll.transform.position.z >= jumpTriggerZ)
            {
                _ledgeJumpSent = true;
                jumpPress = true;
            }

            bool holdJump = isHigh200 && (IsGymScene || IsBedroomV4Scene) && _ledgeJumpSent && !_ledgeSawClimb && _stageTime < 1.25f;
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

                    // 1. Grab/Pull Phase (u in 0.05..0.50): Hands MUST stay flush on ledge lip (zero clip AND zero floating!)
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

                    // 2. Wall Push-Up Phase (u in 0.08..0.36): Active pushing feet stay flush against front wall face
                    if (u >= 0.08f && u <= 0.36f)
                    {
                        metrics.wallFootSamples++;
                        float bestFootGap = 99f;
                        if (_leftFoot != null)
                        {
                            ComputeColliderPenetrationDepth(ledgeCol, _leftFoot.position, out float lg);
                            if (lg < bestFootGap) bestFootGap = lg;
                        }
                        if (_rightFoot != null)
                        {
                            ComputeColliderPenetrationDepth(ledgeCol, _rightFoot.position, out float rg);
                            if (rg < bestFootGap) bestFootGap = rg;
                        }

                        if (bestFootGap < metrics.wallFootMinGapUu) metrics.wallFootMinGapUu = bestFootGap;
                        if (bestFootGap > metrics.wallFootMaxGapUu) metrics.wallFootMaxGapUu = bestFootGap;
                    }

                    // 3. Full-Climb Anti-Clipping Audit (Head, Chin/Face, Chest, Knees, Feet against ledge collider!)
                    if (u >= 0.05f && u <= 0.94f)
                    {
                        SampleLedgeSpecificPenetration(ledgeCol, _head, metrics, alsoRecordHeadChest: true);
                        if (_head != null)
                        {
                            Vector3 chinProbe = _head.position + Vector3.down * 0.07f + _doll.transform.forward * 0.06f;
                            float chinPen = ComputeColliderPenetrationDepth(ledgeCol, chinProbe, out _);
                            if (chinPen > metrics.limbBodyMaxPenUu) metrics.limbBodyMaxPenUu = chinPen;
                            if (chinPen > _clipReport.ledgeHeadChestMaxPenetrationUu) _clipReport.ledgeHeadChestMaxPenetrationUu = chinPen;
                        }
                        SampleLedgeSpecificPenetration(ledgeCol, _chest, metrics, alsoRecordHeadChest: true);
                        SampleLedgeSpecificPenetration(ledgeCol, _leftLowerLeg, metrics, alsoRecordHeadChest: false);
                        SampleLedgeSpecificPenetration(ledgeCol, _rightLowerLeg, metrics, alsoRecordHeadChest: false);
                        SampleLedgeSpecificPenetration(ledgeCol, _leftFoot, metrics, alsoRecordHeadChest: false);
                        SampleLedgeSpecificPenetration(ledgeCol, _rightFoot, metrics, alsoRecordHeadChest: false);
                    }

                    // 4. Step-Up Finish (u >= 0.80): Both feet on ledgeTopY
                    if (u >= 0.80f)
                    {
                        RecordFinishFootMetrics(metrics);
                    }
                }
            }
            else if (_ledgeSawClimb && _doll.IsGrounded)
            {
                RecordFinishFootMetrics(metrics);
                metrics.completed = _doll.CurrentFeetY >= (metrics.targetTopY - 0.06f);
                metrics.exitPopUu = _doll.LastLedgeExitPopDistance;
                _clipReport.ledgeClimbCompleted = _clipReport.ledge140.completed && (!isHigh200 || _clipReport.ledge200.completed);
                AdvanceStage();
                return;
            }

            if (_stageTime >= 2.85f)
            {
                RecordFinishFootMetrics(metrics);
                metrics.completed = _doll.CurrentFeetY >= (metrics.targetTopY - 0.06f);
                metrics.exitPopUu = _doll.LastLedgeExitPopDistance;
                _clipReport.ledgeClimbCompleted = _clipReport.ledge140.completed && (!isHigh200 || _clipReport.ledge200.completed);
                AdvanceStage();
            }
        }

        private static void SampleLedgeSpecificPenetration(
            Collider ledgeCol,
            Transform bone,
            LedgeAuditMetrics metrics,
            bool alsoRecordHeadChest)
        {
            if (ledgeCol == null || bone == null || metrics == null) return;
            float pen = ComputeColliderPenetrationDepth(ledgeCol, bone.position, out _);
            if (pen > metrics.limbBodyMaxPenUu)
            {
                metrics.limbBodyMaxPenUu = pen;
            }

            if (alsoRecordHeadChest && _clipReport != null && pen > _clipReport.ledgeHeadChestMaxPenetrationUu)
            {
                _clipReport.ledgeHeadChestMaxPenetrationUu = pen;
            }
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

        // =====================================================================
        // Probe 3: Camera Occlusion Audit (0, 90, 180, 270 deg Open + Tunnel + Corner)
        // =====================================================================
        private static void TickCameraSweep(int zoneKind, float dt)
        {
            if (_doll == null || _camRig == null || Camera.main == null)
            {
                AdvanceStage();
                return;
            }

            bool isTunnel = zoneKind == 1;
            if (isTunnel && _input != null)
            {
                _input.SetVirtualInput(new SeamInputReader.VirtualInputState { CrouchHeld = true });
            }

            _camAngleTimer += dt;
            if (_camAngleTimer < 0.34f)
            {
                return;
            }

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

            string zoneLabel = zoneKind == 0 ? "open_space" : (zoneKind == 1 ? (IsBedroomHubScene ? "underbed_living_base" : "crouch_tunnel") : "desk_wardrobe_corner");
            _camReport.samples.Add(new CameraAngleSample
            {
                zone = zoneLabel,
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

            bool inTunnel = IsGymScene
                ? (_doll.transform.position.z >= -8.6f)
                : (IsBedroomV4Scene
                    ? (_doll.transform.position.x <= -10.5f)
                    : (IsBedroomHubScene ? (_doll.transform.position.z >= 1.8f) : (_stageTime >= 0.70f)));
            if (!_capturedCrouch && _doll.IsCrouching && inTunnel)
            {
                _capturedCrouch = true;
                Vector3 dp = _doll.transform.position;
                Vector3 target = new Vector3(dp.x, _doll.CurrentFeetY + 0.50f, dp.z + 0.15f);
                Vector3 camPos = IsBedroomV4Scene
                    ? new Vector3(dp.x + 1.45f, _doll.CurrentFeetY + 0.62f, dp.z - 0.85f)
                    : new Vector3(dp.x + 0.78f, _doll.CurrentFeetY + 0.62f, dp.z - 1.35f);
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

        private static readonly float[] LedgeSideSampleUs = { 0.10f, 0.35f, 0.60f, 0.94f };
        private static readonly float[] LedgeFrontSampleUs = { 0.12f, 0.36f };

        private static void TickCloseupsLedge()
        {
            bool supportsLedge = IsGymScene || IsBedroomHubScene;
            if (_doll == null || _input == null || !supportsLedge)
            {
                AdvanceStage();
                return;
            }

            float jumpTriggerZ = IsGymScene ? 5.76f : (IsBedroomV4Scene ? -12.48f : -4.60f);
            bool jumpPress = false;
            if (!_ledgeJumpSent && _doll.transform.position.z >= jumpTriggerZ)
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
                if (!_doll.IsInLedgeApproach)
                {
                    float u = _doll.LedgeClimbNormalizedTime;
                    Vector3 edge = _doll.LedgeEdgeCenter;
                    Vector3 wallNormal = _doll.LedgeWallNormal;
                    Vector3 wallInward = _doll.LedgeWallInward;
                    Vector3 sideRight = Vector3.Cross(Vector3.up, wallInward).normalized;

                    // Side profile strip (4 panels: Grab -> Pull -> Step-Up -> Stand)
                    if (_ledgeSideCaptureIdx < LedgeSideSampleUs.Length && u >= LedgeSideSampleUs[_ledgeSideCaptureIdx])
                    {
                        Vector3 lookFocus = edge + Vector3.up * (_ledgeSideCaptureIdx >= 2 ? 0.32f : -0.10f) + wallInward * 0.08f;
                        Vector3 camPos = lookFocus + sideRight * 2.15f + wallNormal * 0.15f + Vector3.up * 0.12f;
                        Color32[] tile = CaptureTilePixels(camPos, lookFocus, fov: 44f, 480, 540);
                        if (tile != null) LedgeSideTiles.Add(tile);
                        _ledgeSideCaptureIdx++;
                    }

                    // 3/4 Front-Top strip (2 panels: symmetric hands planted on ledge lip during Grab & Pull!)
                    if (_ledgeFrontCaptureIdx < LedgeFrontSampleUs.Length && u >= LedgeFrontSampleUs[_ledgeFrontCaptureIdx])
                    {
                        Vector3 lipFocus = edge + wallInward * 0.04f + Vector3.up * 0.04f;
                        Vector3 camPos = lipFocus + wallInward * 0.85f + sideRight * 0.62f + Vector3.up * 0.68f;
                        Color32[] tile = CaptureTilePixels(camPos, lipFocus, fov: 42f, 640, 640);
                        if (tile != null) LedgeFrontTiles.Add(tile);
                        _ledgeFrontCaptureIdx++;
                    }
                }
            }
            else if (_ledgeSawClimb && _doll.IsGrounded)
            {
                // Ensure final standing frame is captured if climb exited slightly before 0.94 sample
                if (LedgeSideTiles.Count < LedgeSideSampleUs.Length)
                {
                    Vector3 dp = _doll.transform.position;
                    Vector3 lookFocus = new Vector3(dp.x, dp.y + 0.50f, dp.z - 0.15f);
                    Vector3 camPos = lookFocus + Vector3.right * 2.15f + Vector3.back * 0.15f + Vector3.up * 0.12f;
                    Color32[] tile = CaptureTilePixels(camPos, lookFocus, fov: 44f, 480, 540);
                    if (tile != null) LedgeSideTiles.Add(tile);
                }

                SaveLedgeCloseupStrips();
                AdvanceStage();
                return;
            }

            if (_stageTime >= 2.8f)
            {
                SaveLedgeCloseupStrips();
                AdvanceStage();
            }
        }

        private static void SaveLedgeCloseupStrips()
        {
            if (LedgeSideTiles.Count > 0)
            {
                string sidePath = Path.Combine(GetReportsDir(), "qa_closeup_ledge_side.png");
                if (WriteHorizontalStripPng(LedgeSideTiles, 480, 540, sidePath))
                {
                    _closeupReport.ledgeSideImage = sidePath;
                }
            }

            if (LedgeFrontTiles.Count > 0)
            {
                string frontPath = Path.Combine(GetReportsDir(), "qa_closeup_ledge_front.png");
                if (WriteHorizontalStripPng(LedgeFrontTiles, 640, 640, frontPath))
                {
                    _closeupReport.ledgeFrontImage = frontPath;
                }
            }
        }

        private static Color32[] CaptureTilePixels(Vector3 camPos, Vector3 lookTarget, float fov, int w, int h)
        {
            if (_closeupCam == null) return null;
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture prev = RenderTexture.active;
            try
            {
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                _closeupCam.fieldOfView = fov;
                _closeupCam.transform.position = camPos;
                _closeupCam.transform.LookAt(lookTarget, Vector3.up);
                _closeupCam.targetTexture = rt;
                _closeupCam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false, false);
                _closeupCam.targetTexture = null;
                return tex.GetPixels32();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Seamkeep Diagnostics] Strip tile capture failed: {ex.Message}");
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            }
        }

        private static bool WriteHorizontalStripPng(List<Color32[]> tiles, int tileW, int tileH, string outputPath)
        {
            if (tiles == null || tiles.Count == 0) return false;
            int totalW = tileW * tiles.Count;
            Texture2D strip = new Texture2D(totalW, tileH, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                for (int i = 0; i < tiles.Count; i++)
                {
                    if (tiles[i] != null && tiles[i].Length == tileW * tileH)
                    {
                        strip.SetPixels32(i * tileW, 0, tileW, tileH, tiles[i]);
                    }
                }
                // Crisp 2px dark divider line between strip frames
                Color32 divider = new Color32(28, 28, 32, 255);
                for (int i = 1; i < tiles.Count; i++)
                {
                    int x = i * tileW;
                    for (int y = 0; y < tileH; y++)
                    {
                        strip.SetPixel(x - 1, y, divider);
                        strip.SetPixel(x, y, divider);
                    }
                }

                strip.Apply(false, false);
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                File.WriteAllBytes(outputPath, strip.EncodeToPNG());
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(strip);
            }
        }

        // =====================================================================
        // Probe 6: Entity Integrity Audit (Edit Mode + Play Mode Anti-Duplicate)
        // =====================================================================
        private static void TickEntityIntegrityPlay()
        {
            // Allow 0.20s in PlayMode so Animator leaves bind T-Pose into Idle before T-Pose check
            if (_stageTime < 0.20f)
            {
                return;
            }

            if (_entityReport != null)
            {
                _entityReport.playMode = CaptureEntityIntegritySnapshot(isPlayMode: true);
            }

            AdvanceStage();
        }

        private static EntityIntegritySnapshot CaptureEntityIntegritySnapshot(bool isPlayMode)
        {
            EntityIntegritySnapshot snap = new EntityIntegritySnapshot
            {
                mode = isPlayMode ? "PlayMode" : "EditMode"
            };

            Scene activeScene = SceneManager.GetActiveScene();

            // 1. Count Player_SeamDoll & SeamDollController instances in loaded scenes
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
            {
                snap.findings.Add($"[{snap.mode}] Player_SeamDoll count={snap.playerSeamDollCount} (expected 1)");
            }

            // 2. Count ALL non-persistent, non-preview SK_SeamDoll / CC0_SourceAvatar rigged visual hierarchies
            //    (Uses Resources.FindObjectsOfTypeAll so leaked HideAndDontSave clones are ALWAYS caught!)
            HashSet<GameObject> dollVisualRoots = new HashSet<GameObject>();
            SkinnedMeshRenderer[] allSmrs = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>();
            for (int i = 0; i < allSmrs.Length; i++)
            {
                SkinnedMeshRenderer smr = allSmrs[i];
                if (smr == null || EditorUtility.IsPersistent(smr)) continue;
                GameObject root = smr.transform.root.gameObject;
                if (root == null || EditorUtility.IsPersistent(root)) continue;
                if (EditorSceneManager.IsPreviewScene(root.scene)) continue;

                if (IsDollHierarchyName(root.name) || IsDollHierarchyName(smr.name))
                {
                    dollVisualRoots.Add(root);
                    if (!root.scene.IsValid())
                    {
                        snap.leakedHiddenDollCount++;
                        snap.findings.Add($"[{snap.mode}] Leaked hidden non-preview doll clone '{root.name}' (hideFlags={root.hideFlags}, pos={root.transform.position})");
                    }
                }
            }

            // Also scan Animators (catches skeletal roots even without SMR or with disabled SMR)
            Animator[] allAnims = Resources.FindObjectsOfTypeAll<Animator>();
            for (int i = 0; i < allAnims.Length; i++)
            {
                Animator anim = allAnims[i];
                if (anim == null || EditorUtility.IsPersistent(anim)) continue;
                GameObject root = anim.transform.root.gameObject;
                if (root == null || EditorUtility.IsPersistent(root)) continue;
                if (EditorSceneManager.IsPreviewScene(root.scene)) continue;

                bool isDoll = IsDollHierarchyName(root.name) || IsDollHierarchyName(anim.name);
                if (isDoll)
                {
                    if (dollVisualRoots.Add(root) && !root.scene.IsValid())
                    {
                        snap.leakedHiddenDollCount++;
                        snap.findings.Add($"[{snap.mode}] Leaked hidden Animator doll root '{root.name}' (hideFlags={root.hideFlags})");
                    }
                }

                // Every active non-preview Animator must have valid controller + valid Humanoid avatar
                if (anim.gameObject.activeInHierarchy)
                {
                    bool missingCtrl = anim.runtimeAnimatorController == null;
                    bool badAvatar = anim.avatar == null || !anim.avatar.isValid || !anim.avatar.isHuman;
                    if (missingCtrl || badAvatar)
                    {
                        snap.invalidAnimatorCount++;
                        snap.findings.Add($"[{snap.mode}] Invalid Animator on '{root.name}/{anim.name}': ctrl={(missingCtrl ? "NULL" : anim.runtimeAnimatorController.name)}, avatar={(anim.avatar != null ? anim.avatar.name : "NULL")}, valid={(anim.avatar != null && anim.avatar.isValid)}");
                    }
                    else if (isPlayMode)
                    {
                        // Geometric T-Pose check: in static T-Pose, arms stick straight out horizontally at shoulder height!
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
                                snap.findings.Add($"[{snap.mode}] Animator stuck in T-Pose on '{root.name}/{anim.name}' (lDy={lDy:F3}, rDy={rDy:F3}, span={handSpan:F3})");
                            }
                        }
                    }
                }
            }

            snap.dollRigHierarchyCount = dollVisualRoots.Count;
            if (snap.dollRigHierarchyCount != 1)
            {
                snap.findings.Add($"[{snap.mode}] Total SK_SeamDoll/CC0 rigged hierarchies={snap.dollRigHierarchyCount} (expected 1)");
            }

            // 3. SeamDollAnimatorIKRelay count
            SeamDollAnimatorIKRelay[] relays = UnityEngine.Object.FindObjectsByType<SeamDollAnimatorIKRelay>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            snap.ikRelayCount = relays.Length;
            if (snap.ikRelayCount != 1)
            {
                snap.findings.Add($"[{snap.mode}] SeamDollAnimatorIKRelay count={snap.ikRelayCount} (expected 1)");
            }

            // 4. Cameras & AudioListeners
            Camera[] cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null && cams[i].CompareTag("MainCamera"))
                {
                    snap.mainCameraCount++;
                }
            }
            if (snap.mainCameraCount != 1)
            {
                snap.findings.Add($"[{snap.mode}] MainCamera count={snap.mainCameraCount} (expected 1)");
            }

            AudioListener[] listeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            snap.audioListenerCount = listeners.Length;
            if (snap.audioListenerCount != 1)
            {
                snap.findings.Add($"[{snap.mode}] AudioListener count={snap.audioListenerCount} (expected 1)");
            }

            SeamCameraRigController[] cmRigs = UnityEngine.Object.FindObjectsByType<SeamCameraRigController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            snap.cmCameraCount = cmRigs.Length;
            if (snap.cmCameraCount != 1)
            {
                snap.findings.Add($"[{snap.mode}] CM_SeamkeepCamera / SeamCameraRigController count={snap.cmCameraCount} (expected 1)");
            }

            // 5. Singleton manager duplicates
            CheckSingletonCount<SeamInputReader>(snap, "SeamInputReader");
            CheckSingletonCount<SeamDollController>(snap, "SeamDollController");
            CheckSingletonCount<SeamDollAnimatorBridge>(snap, "SeamDollAnimatorBridge");
            CheckSingletonCount<SeamDollSoulFX>(snap, "SeamDollSoulFX");
            CheckSingletonCount<SeamStudioHud>(snap, "SeamStudioHud");

            return snap;
        }

        private static void CheckSingletonCount<T>(EntityIntegritySnapshot snap, string label) where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (found.Length != 1)
            {
                snap.duplicateManagerCount += Mathf.Abs(found.Length - 1);
                snap.findings.Add($"[{snap.mode}] Singleton '{label}' count={found.Length} (expected 1)");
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
                            && !lower.Contains("targetzone") && !lower.Contains("trim") && !lower.Contains("vfx_")
                            && !lower.Contains("sunbeam");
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

            // RTX 2050 Technical Budgets Audit: Active Triangles, Shadow-Casting Lights, Texture Cap (<= 1024px)
            HashSet<Texture> checkedTextures = new HashSet<Texture>();
            MeshFilter[] meshFilters = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || !mf.gameObject.activeInHierarchy || mf.sharedMesh == null) continue;
                Renderer mr = mf.GetComponent<Renderer>();
                if (mr == null || !mr.enabled) continue;
                rep.totalSceneTriangles += mf.sharedMesh.triangles.Length / 3;
                InspectMaterialTexturesForCap(mr.sharedMaterials, checkedTextures, rep);
            }

            SkinnedMeshRenderer[] skinnedMeshes = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < skinnedMeshes.Length; i++)
            {
                SkinnedMeshRenderer smr = skinnedMeshes[i];
                if (smr == null || !smr.gameObject.activeInHierarchy || !smr.enabled || smr.sharedMesh == null) continue;
                rep.totalSceneTriangles += smr.sharedMesh.triangles.Length / 3;
                InspectMaterialTexturesForCap(smr.sharedMaterials, checkedTextures, rep);
            }

            Light[] allLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l == null || !l.gameObject.activeInHierarchy || !l.enabled || l.shadows == LightShadows.None) continue;
                if (l.type == LightType.Directional) rep.directionalShadowLights++;
                else rep.localShadowLights++;
            }

            return rep;
        }

        private static void InspectMaterialTexturesForCap(Material[] mats, HashSet<Texture> visited, SceneReadinessReport rep)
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
                    if (dim > 1024)
                    {
                        rep.oversizedTextureCount++;
                        rep.budgetIssues.Add($"Texture '{tex.name}' exceeds 1024px cap ({tex.width}x{tex.height})");
                    }
                }
            }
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
        // Probe 7: Prop Solidity & Sub-Part Connectivity Audit
        // =====================================================================
        private static readonly string[] NonSolidNameTokens =
        {
            "vfx_", "particle", "dust", "rain", "backdrop_", "skydome", "skybackdrop",
            "vista_", "outsidevista", "windowglass", "glasspane", "decal_", "poster_",
            "sticker_", "glowsticker", "drawing_", "heightchart", "nonsolid", "curtaincloth"
        };

        private static readonly string[] ScatterOrShellTokens =
        {
            "roomshell", "cluster", "scatter", "scraps", "underbedbase",
            "storageboxsteps", "bookstack", "futureanchors", "environment", "powerstrip"
        };

        private static bool IsExcludedNonSolid(GameObject go, Renderer rend)
        {
            if (go == null || rend == null || !go.activeInHierarchy || !rend.enabled)
            {
                return true;
            }

            if (rend is ParticleSystemRenderer)
            {
                return true;
            }

            Transform cur = go.transform;
            while (cur != null)
            {
                GameObject cgo = cur.gameObject;
                if (cgo.GetComponent<SeamDollController>() != null
                    || string.Equals(cgo.tag, "Player", StringComparison.Ordinal)
                    || string.Equals(cgo.tag, "NonSolidFX", StringComparison.OrdinalIgnoreCase)
                    || IsDollHierarchyName(cgo.name))
                {
                    return true;
                }

                string layerName = LayerMask.LayerToName(cgo.layer);
                if (!string.IsNullOrEmpty(layerName) && (
                    layerName.IndexOf("NonSolid", StringComparison.OrdinalIgnoreCase) >= 0
                    || layerName.IndexOf("Ignore Raycast", StringComparison.OrdinalIgnoreCase) >= 0
                    || layerName.IndexOf("FX", StringComparison.OrdinalIgnoreCase) >= 0
                    || layerName.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0
                    || layerName.IndexOf("Sky", StringComparison.OrdinalIgnoreCase) >= 0
                    || layerName.IndexOf("Vista", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return true;
                }

                string lower = cgo.name.ToLowerInvariant();
                for (int i = 0; i < NonSolidNameTokens.Length; i++)
                {
                    if (lower.Contains(NonSolidNameTokens[i]))
                    {
                        return true;
                    }
                }

                cur = cur.parent;
            }

            return false;
        }

        private static bool IsScatterOrShellName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string lower = name.ToLowerInvariant();
            for (int i = 0; i < ScatterOrShellTokens.Length; i++)
            {
                if (lower.Contains(ScatterOrShellTokens[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static Transform ResolveAssemblyRoot(Transform tf)
        {
            if (tf == null) return null;
            Transform cur = tf;
            while (cur.parent != null)
            {
                Transform p = cur.parent;
                string pLower = p.name.ToLowerInvariant();
                bool isEnvContainer = p.GetComponent<Renderer>() == null
                    && p.GetComponent<Collider>() == null
                    && (pLower.Contains("environment") || pLower.Contains("props") || pLower.Contains("furniture")
                        || pLower.Contains("decor") || pLower.Contains("atmosphere") || pLower.Contains("zone_")
                        || pLower.Contains("gym_"));
                if (isEnvContainer)
                {
                    return cur;
                }

                cur = p;
            }

            return cur;
        }

        private static float BoundsGap(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
            float dy = Mathf.Max(0f, Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y));
            float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static PropSolidityReport RunPropSolidityAudit()
        {
            Physics.SyncTransforms();
            Scene scene = SceneManager.GetActiveScene();
            PropSolidityReport rep = new PropSolidityReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                sceneName = scene.IsValid() ? scene.name : "<invalid>"
            };

            if (!scene.IsValid())
            {
                rep.failures.Add("Active scene is invalid.");
                return rep;
            }

            HashSet<string> offendingSet = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<Transform, List<Renderer>> assemblies = new Dictionary<Transform, List<Renderer>>();

            Renderer[] allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer rend = allRenderers[i];
                if (rend == null || rend.gameObject.scene != scene) continue;
                if (!(rend is MeshRenderer) && !(rend is SkinnedMeshRenderer)) continue;

                if (IsExcludedNonSolid(rend.gameObject, rend))
                {
                    rep.excludedNonSolidCount++;
                    continue;
                }

                rep.totalVisibleRenderersChecked++;
                Transform assemblyRoot = ResolveAssemblyRoot(rend.transform);
                if (!assemblies.TryGetValue(assemblyRoot, out List<Renderer> list))
                {
                    list = new List<Renderer>();
                    assemblies[assemblyRoot] = list;
                }
                list.Add(rend);

                // Check 1: Must have an enabled non-trigger Collider on self, descendants, or covering parent assembly
                if (!HasSolidColliderCoverage(rend, assemblyRoot))
                {
                    rep.missingColliderCount++;
                    string objLabel = GetHierarchyPath(rend.transform);
                    rep.missingColliderObjects.Add($"{objLabel}: visible solid mesh lacks enabled non-trigger Collider");
                    offendingSet.Add(assemblyRoot != null ? assemblyRoot.name : rend.name);
                }
            }

            // Check 2: Multi-part assembly connectivity (> 0.03 UU gap between sibling meshes or internal mesh islands)
            foreach (KeyValuePair<Transform, List<Renderer>> kv in assemblies)
            {
                Transform root = kv.Key;
                List<Renderer> renderers = kv.Value;
                if (root == null || IsScatterOrShellName(root.name)) continue;

                // 2A. Multi-renderer sibling AABB connectivity inside same assembly
                if (renderers.Count >= 2)
                {
                    for (int i = 0; i < renderers.Count; i++)
                    {
                        Bounds bi = renderers[i].bounds;
                        if (bi.size.magnitude < 0.04f) continue;

                        float minGap = float.MaxValue;
                        for (int j = 0; j < renderers.Count; j++)
                        {
                            if (i == j) continue;
                            float gap = BoundsGap(bi, renderers[j].bounds);
                            if (gap < minGap) minGap = gap;
                        }

                        if (minGap > DetachedSubPartLimitUu)
                        {
                            rep.detachedSubPartCount++;
                            rep.detachedSubPartIssues.Add(
                                $"{root.name}/{renderers[i].name}: detached sibling sub-part gap={minGap:F4} UU (> {DetachedSubPartLimitUu:F2} UU)");
                            offendingSet.Add(root.name);
                        }
                    }
                }
                // 2B. Single-mesh internal disconnected floating island check (catches detached Blender elbows/lids!)
                else if (renderers.Count == 1 && renderers[0] is MeshRenderer)
                {
                    MeshFilter mf = renderers[0].GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        CheckSingleMeshFloatingIslands(root, mf, rep, offendingSet);
                    }
                }
            }

            rep.offendingObjects.AddRange(offendingSet);
            return rep;
        }

        private static bool HasSolidColliderCoverage(Renderer rend, Transform assemblyRoot)
        {
            // Direct self or descendant collider
            Collider[] ownCols = rend.GetComponentsInChildren<Collider>(includeInactive: false);
            for (int i = 0; i < ownCols.Length; i++)
            {
                if (ownCols[i] != null && ownCols[i].enabled && !ownCols[i].isTrigger)
                {
                    return true;
                }
            }

            // Ancestor collider up to assemblyRoot
            Transform cur = rend.transform.parent;
            while (cur != null)
            {
                Collider[] pCols = cur.GetComponents<Collider>();
                for (int i = 0; i < pCols.Length; i++)
                {
                    if (pCols[i] != null && pCols[i].enabled && !pCols[i].isTrigger)
                    {
                        return true;
                    }
                }

                if (cur == assemblyRoot) break;
                cur = cur.parent;
            }

            // Compound collider children on assemblyRoot whose bounds cover this sub-renderer
            if (assemblyRoot != null)
            {
                Bounds rb = rend.bounds;
                rb.Expand(0.04f);
                Collider[] asmCols = assemblyRoot.GetComponentsInChildren<Collider>(includeInactive: false);
                for (int i = 0; i < asmCols.Length; i++)
                {
                    Collider c = asmCols[i];
                    if (c == null || !c.enabled || c.isTrigger) continue;
                    if (c.bounds.Intersects(rb))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void CheckSingleMeshFloatingIslands(
            Transform root,
            MeshFilter mf,
            PropSolidityReport rep,
            HashSet<string> offendingSet)
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null) return;
            int vertCount = mesh.vertexCount;
            if (vertCount < 6 || vertCount > 45000) return;

            string lower = root.name.ToLowerInvariant();
            if (lower.Contains("rug") || lower.Contains("carpet") || lower.Contains("curtain") || lower.Contains("bookshelf"))
            {
                return;
            }

            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            if (verts == null || tris == null || tris.Length < 3) return;

            // Weld coincident split-normal/UV vertices at 2mm local quantization so solid beveled pieces stay connected
            Dictionary<long, int> quantToRep = new Dictionary<long, int>(vertCount);
            int[] parent = new int[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                parent[i] = i;
                long qx = (long)Mathf.RoundToInt(verts[i].x * 500f);
                long qy = (long)Mathf.RoundToInt(verts[i].y * 500f);
                long qz = (long)Mathf.RoundToInt(verts[i].z * 500f);
                long key = ((qx & 0x1FFFFFL) << 42) | ((qy & 0x1FFFFFL) << 21) | (qz & 0x1FFFFFL);
                if (quantToRep.TryGetValue(key, out int existing))
                {
                    UnionFindUnion(parent, i, existing);
                }
                else
                {
                    quantToRep[key] = i;
                }
            }

            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = tris[t];
                int b = tris[t + 1];
                int c = tris[t + 2];
                UnionFindUnion(parent, a, b);
                UnionFindUnion(parent, b, c);
            }

            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            Dictionary<int, Bounds> islandBoundsMap = new Dictionary<int, Bounds>();
            for (int i = 0; i < vertCount; i++)
            {
                int r = UnionFindFind(parent, i);
                Vector3 wp = l2w.MultiplyPoint3x4(verts[i]);
                if (islandBoundsMap.TryGetValue(r, out Bounds ib))
                {
                    ib.Encapsulate(wp);
                    islandBoundsMap[r] = ib;
                }
                else
                {
                    islandBoundsMap[r] = new Bounds(wp, Vector3.zero);
                }
            }

            if (islandBoundsMap.Count < 2) return;

            List<Bounds> islands = new List<Bounds>(islandBoundsMap.Count);
            foreach (Bounds ib in islandBoundsMap.Values)
            {
                if (ib.size.magnitude >= 0.06f)
                {
                    islands.Add(ib);
                }
            }

            if (islands.Count < 2) return;

            for (int i = 0; i < islands.Count; i++)
            {
                Bounds bi = islands[i];
                // Skip secondary grounded floor sub-parts (e.g. separate box sitting on the floor beside main prop)
                if (bi.min.y <= 0.04f) continue;

                float minGap = float.MaxValue;
                for (int j = 0; j < islands.Count; j++)
                {
                    if (i == j) continue;
                    float gap = BoundsGap(bi, islands[j]);
                    if (gap < minGap) minGap = gap;
                }

                if (minGap > DetachedSubPartLimitUu)
                {
                    rep.detachedSubPartCount++;
                    rep.detachedSubPartIssues.Add(
                        $"{root.name}: detached floating mesh island #{i} (center={bi.center:F2}, size={bi.size:F2}) gap={minGap:F4} UU (> {DetachedSubPartLimitUu:F2} UU)");
                    offendingSet.Add(root.name);
                }
            }
        }

        private static int UnionFindFind(int[] parent, int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        private static void UnionFindUnion(int[] parent, int a, int b)
        {
            int ra = UnionFindFind(parent, a);
            int rb = UnionFindFind(parent, b);
            if (ra != rb) parent[ra] = rb;
        }

        private static void EvaluatePropSolidityReport(PropSolidityReport r)
        {
            AddAssert(r.assertions, r.failures, "all_solid_props_have_colliders", r.missingColliderCount == 0,
                "0 visible solid props/furniture missing enabled non-trigger Collider",
                $"{r.missingColliderCount} missing ({string.Join(", ", r.missingColliderObjects)})");
            AddAssert(r.assertions, r.failures, "zero_detached_floating_subparts", r.detachedSubPartCount == 0,
                $"0 floating detached sub-parts separated by > {DetachedSubPartLimitUu:F2} UU",
                $"{r.detachedSubPartCount} detached");

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Checked={r.totalVisibleRenderersChecked}, ExcludedFX={r.excludedNonSolidCount}, MissingCol={r.missingColliderCount}, DetachedParts={r.detachedSubPartCount}",
                r.failures);
        }

        // =====================================================================
        // Probe 8: Layout Sanity, Grounding, UV/Placeholder, Tunnel & Budgets Audit
        // =====================================================================
        private sealed class SolidAssemblyInfo
        {
            public Transform Root;
            public string Name;
            public List<Renderer> Renderers = new List<Renderer>();
            public List<Collider> Colliders = new List<Collider>();
            public Bounds VisualBounds;
            public Bounds ColliderBounds;
            public bool HasVisualBounds;
            public bool HasColliderBounds;
            public bool IsRoomShell;
            public bool IsRugOrMat;
            public bool IsWallOrCeilingMounted;
            public bool IsBed;
        }

        private static LayoutSanityReport RunLayoutSanityAudit()
        {
            Physics.SyncTransforms();
            Scene scene = SceneManager.GetActiveScene();
            LayoutSanityReport rep = new LayoutSanityReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                sceneName = scene.IsValid() ? scene.name : "<invalid>"
            };

            if (!scene.IsValid())
            {
                rep.failures.Add("Active scene is invalid.");
                return rep;
            }

            HashSet<string> offendingSet = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<Transform, SolidAssemblyInfo> asmMap = new Dictionary<Transform, SolidAssemblyInfo>();

            // Collect solid assemblies + compute active tris & texture import caps
            HashSet<Texture> checkedTextures = new HashSet<Texture>();
            Renderer[] allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer rend = allRenderers[i];
                if (rend == null || rend.gameObject.scene != scene || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;

                Mesh mesh = null;
                if (rend is MeshRenderer)
                {
                    MeshFilter mf = rend.GetComponent<MeshFilter>();
                    if (mf != null) mesh = mf.sharedMesh;
                }
                else if (rend is SkinnedMeshRenderer smr)
                {
                    mesh = smr.sharedMesh;
                }

                if (mesh != null)
                {
                    rep.activeTriangles += mesh.triangles.Length / 3;
                }

                InspectMaterialTexturesForLayoutCap(rend.sharedMaterials, checkedTextures, rep, offendingSet);

                if (!(rend is MeshRenderer) && !(rend is SkinnedMeshRenderer)) continue;
                if (IsExcludedNonSolid(rend.gameObject, rend)) continue;

                Transform root = ResolveAssemblyRoot(rend.transform);
                if (root == null) continue;

                if (!asmMap.TryGetValue(root, out SolidAssemblyInfo info))
                {
                    string lower = root.name.ToLowerInvariant();
                    info = new SolidAssemblyInfo
                    {
                        Root = root,
                        Name = root.name,
                        IsRoomShell = lower.Contains("roomshell") || lower.Contains("floor_main") || lower.Contains("gym_floor"),
                        IsRugOrMat = lower.Contains("rug") || lower.Contains("carpet") || lower.Contains("doormat"),
                        IsBed = lower.Contains("bed") && !lower.Contains("underbed") && !lower.Contains("bedroom"),
                        IsWallOrCeilingMounted = lower.Contains("wall") || lower.Contains("ceiling") || lower.Contains("frame")
                            || lower.Contains("poster") || lower.Contains("shelf") || lower.Contains("curtain")
                            || lower.Contains("vent") || lower.Contains("pendant") || lower.Contains("pegboard")
                            || lower.Contains("corkboard") || lower.Contains("sign") || lower.Contains("clock")
                    };
                    asmMap[root] = info;
                }

                info.Renderers.Add(rend);
                if (!info.HasVisualBounds)
                {
                    info.VisualBounds = rend.bounds;
                    info.HasVisualBounds = true;
                }
                else
                {
                    info.VisualBounds.Encapsulate(rend.bounds);
                }
            }

            // Attach enabled non-trigger colliders to each solid assembly
            foreach (SolidAssemblyInfo info in asmMap.Values)
            {
                Collider[] cols = info.Root.GetComponentsInChildren<Collider>(includeInactive: false);
                for (int c = 0; c < cols.Length; c++)
                {
                    Collider col = cols[c];
                    if (col == null || !col.enabled || col.isTrigger) continue;
                    info.Colliders.Add(col);
                    if (!info.HasColliderBounds)
                    {
                        info.ColliderBounds = col.bounds;
                        info.HasColliderBounds = true;
                    }
                    else
                    {
                        info.ColliderBounds.Encapsulate(col.bounds);
                    }
                }
            }

            List<SolidAssemblyInfo> solidList = new List<SolidAssemblyInfo>(asmMap.Values);

            // 1. Solid-furniture interpenetration (> 0.08 UU core overlap between distinct solid roots)
            for (int i = 0; i < solidList.Count; i++)
            {
                SolidAssemblyInfo a = solidList[i];
                if (a.IsRoomShell || a.IsRugOrMat || !a.HasColliderBounds) continue;

                for (int j = i + 1; j < solidList.Count; j++)
                {
                    SolidAssemblyInfo b = solidList[j];
                    if (b.IsRoomShell || b.IsRugOrMat || !b.HasColliderBounds) continue;
                    if (!a.ColliderBounds.Intersects(b.ColliderBounds)) continue;

                    // Ignore Bed <-> UnderBedBase interior placement relationship
                    bool isBedPair = (a.IsBed && b.Name.IndexOf("UnderBed", StringComparison.OrdinalIgnoreCase) >= 0)
                        || (b.IsBed && a.Name.IndexOf("UnderBed", StringComparison.OrdinalIgnoreCase) >= 0);

                    float worstPen = 0f;
                    string worstSubPair = string.Empty;
                    for (int ci = 0; ci < a.Colliders.Count; ci++)
                    {
                        Collider colA = a.Colliders[ci];
                        if (isBedPair && colA.bounds.size.y <= 0.08f) continue;

                        for (int cj = 0; cj < b.Colliders.Count; cj++)
                        {
                            Collider colB = b.Colliders[cj];
                            if (isBedPair && colB.bounds.size.y <= 0.08f) continue;
                            if (!colA.bounds.Intersects(colB.bounds)) continue;

                            if (Physics.ComputePenetration(
                                colA, colA.transform.position, colA.transform.rotation,
                                colB, colB.transform.position, colB.transform.rotation,
                                out Vector3 sepDir, out float sepDist))
                            {
                                // Allow resting-on-top vertical flush contacts up to tolerance
                                if (sepDist > FurnitureInterpenetrationLimitUu && sepDist > worstPen)
                                {
                                    worstPen = sepDist;
                                    worstSubPair = $"{colA.name} <-> {colB.name} (dir={sepDir:F2})";
                                }
                            }
                        }
                    }

                    if (worstPen > FurnitureInterpenetrationLimitUu)
                    {
                        rep.interpenetrationCount++;
                        rep.interpenetrations.Add(
                            $"{a.Name} overlaps {b.Name} by {worstPen:F3} UU (> {FurnitureInterpenetrationLimitUu:F2} UU) [{worstSubPair}]");
                        offendingSet.Add(a.Name);
                        offendingSet.Add(b.Name);
                    }
                }
            }

            // 2. Ungrounded floor/surface props hovering > 0.01 UU above support surface
            for (int i = 0; i < solidList.Count; i++)
            {
                SolidAssemblyInfo info = solidList[i];
                if (info.IsRoomShell || info.IsRugOrMat) continue;
                if (info.IsWallOrCeilingMounted && info.HasVisualBounds && info.VisualBounds.min.y > 2.5f) continue;

                float bestGap = MeasureAssemblySupportGap(info);
                if (bestGap > FloatingPropLimitUu)
                {
                    rep.ungroundedPropCount++;
                    string gapText = bestGap > 90f ? "no support below" : $"{bestGap:F4} UU gap";
                    rep.ungroundedProps.Add($"{info.Name}: ungrounded ({gapText} > {FloatingPropLimitUu:F2} UU)");
                    offendingSet.Add(info.Name);
                }
            }

            // 3. Missing UVs, raw Unity primitive placeholder meshes, or untextured single-color placeholder shaders
            for (int i = 0; i < solidList.Count; i++)
            {
                SolidAssemblyInfo info = solidList[i];
                if (info.IsRoomShell) continue;

                for (int r = 0; r < info.Renderers.Count; r++)
                {
                    Renderer rend = info.Renderers[r];
                    Mesh mesh = null;
                    if (rend is MeshRenderer)
                    {
                        MeshFilter mf = rend.GetComponent<MeshFilter>();
                        if (mf != null) mesh = mf.sharedMesh;
                    }
                    else if (rend is SkinnedMeshRenderer smr)
                    {
                        mesh = smr.sharedMesh;
                    }

                    if (mesh != null)
                    {
                        if (mesh.uv == null || mesh.uv.Length == 0)
                        {
                            rep.uvOrPlaceholderCount++;
                            rep.uvOrPlaceholderIssues.Add($"{info.Name}/{rend.name}: mesh '{mesh.name}' has missing UVs");
                            offendingSet.Add(info.Name);
                        }

                        if (!info.IsRugOrMat && IsBuiltInPrimitiveMeshName(mesh.name))
                        {
                            rep.uvOrPlaceholderCount++;
                            rep.uvOrPlaceholderIssues.Add($"{info.Name}/{rend.name}: uses raw Unity primitive '{mesh.name}' placeholder mesh");
                            offendingSet.Add(info.Name);
                        }
                    }

                    Material[] mats = rend.sharedMaterials;
                    if (mats != null)
                    {
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Material mat = mats[m];
                            if (mat == null) continue;
                            if (IsUntexturedPlaceholderMaterial(mat))
                            {
                                rep.uvOrPlaceholderCount++;
                                rep.uvOrPlaceholderIssues.Add(
                                    $"{info.Name}/{rend.name}: material '{mat.name}' is an untextured single-color placeholder (no _BaseMap and no _BumpMap)");
                                offendingSet.Add(info.Name);
                            }
                        }
                    }
                }
            }

            // 4. Verify rugs do NOT collide/block the ajar door sweep path
            CheckDoorSweepVsRugs(solidList, rep, offendingSet);

            // 5. Verify zero invisible collider slabs blocking Under-Bed Living Base entry tunnels (1.40 UU & 0.88 UU)
            CheckUnderBedEntryTunnels(solidList, rep, offendingSet);

            // 6. Shadow-casting light counts
            Light[] allLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l == null || !l.gameObject.activeInHierarchy || !l.enabled || l.shadows == LightShadows.None) continue;
                if (l.type == LightType.Directional) rep.directionalShadowLights++;
                else rep.localShadowLights++;
            }

            if (rep.directionalShadowLights > 1 || rep.localShadowLights > 3)
            {
                rep.budgetIssues.Add($"Shadow lights exceed budget: {rep.directionalShadowLights} dir (max 1), {rep.localShadowLights} local (max 3)");
            }

            rep.offendingObjects.AddRange(offendingSet);
            return rep;
        }

        private static float MeasureAssemblySupportGap(SolidAssemblyInfo info)
        {
            List<Bounds> bottomFootprints = new List<Bounds>();
            if (info.Colliders.Count > 0)
            {
                float minY = info.ColliderBounds.min.y;
                for (int i = 0; i < info.Colliders.Count; i++)
                {
                    Bounds cb = info.Colliders[i].bounds;
                    if (cb.min.y <= minY + 0.15f)
                    {
                        bottomFootprints.Add(cb);
                    }
                }
            }
            else if (info.HasVisualBounds)
            {
                bottomFootprints.Add(info.VisualBounds);
            }

            if (bottomFootprints.Count == 0) return 0f;

            float bestGap = 999f;
            const float lift = 0.06f;

            for (int f = 0; f < bottomFootprints.Count; f++)
            {
                Bounds b = bottomFootprints[f];
                float ex = Mathf.Max(0.01f, b.extents.x * 0.72f);
                float ez = Mathf.Max(0.01f, b.extents.z * 0.72f);
                Vector3 c = b.center;
                float startY = b.min.y + lift;

                Vector3[] probes =
                {
                    new Vector3(c.x, startY, c.z),
                    new Vector3(c.x + ex, startY, c.z + ez),
                    new Vector3(c.x - ex, startY, c.z + ez),
                    new Vector3(c.x + ex, startY, c.z - ez),
                    new Vector3(c.x - ex, startY, c.z - ez)
                };

                for (int p = 0; p < probes.Length; p++)
                {
                    int hitCount = Physics.RaycastNonAlloc(probes[p], Vector3.down, DiagRayBuffer, 25.0f, ~0, QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < hitCount; h++)
                    {
                        Collider col = DiagRayBuffer[h].collider;
                        if (col == null || col.transform.IsChildOf(info.Root)) continue;
                        float gap = Mathf.Max(0f, DiagRayBuffer[h].distance - lift);
                        if (gap < bestGap) bestGap = gap;
                    }
                }
            }

            // Also catch visual mesh hovering > 0.03 UU above its own lowest collider
            if (info.HasVisualBounds && info.HasColliderBounds)
            {
                float visualHover = info.VisualBounds.min.y - info.ColliderBounds.min.y;
                if (visualHover > 0.03f && visualHover > bestGap)
                {
                    bestGap = visualHover;
                }
            }

            return bestGap;
        }

        private static bool IsBuiltInPrimitiveMeshName(string meshName)
        {
            if (string.IsNullOrEmpty(meshName)) return false;
            return string.Equals(meshName, "Cube", StringComparison.Ordinal)
                || string.Equals(meshName, "Sphere", StringComparison.Ordinal)
                || string.Equals(meshName, "Cylinder", StringComparison.Ordinal)
                || string.Equals(meshName, "Capsule", StringComparison.Ordinal);
        }

        private static bool IsUntexturedPlaceholderMaterial(Material mat)
        {
            if (mat == null) return false;
            // Skip intentional emissives (lamp bulbs, sky backdrop, glow stickers)
            if (mat.HasProperty("_EmissionColor") && mat.GetColor("_EmissionColor").maxColorComponent > 0.35f)
            {
                return false;
            }
            // Skip transparent glass / water / FX
            if (mat.HasProperty("_Surface") && mat.GetFloat("_Surface") >= 0.5f)
            {
                return false;
            }
            // Skip metallic dark-iron / hardware brackets
            if (mat.HasProperty("_Metallic") && mat.GetFloat("_Metallic") >= 0.65f)
            {
                return false;
            }

            Texture baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
            return baseMap == null && mainTex == null && bumpMap == null;
        }

        private static void CheckDoorSweepVsRugs(
            List<SolidAssemblyInfo> solidList,
            LayoutSanityReport rep,
            HashSet<string> offendingSet)
        {
            GameObject doorAnchor = GameObject.Find("ExitHook_SouthDoor_Hallway")
                ?? GameObject.Find("Col_Wall_South_DoorStop")
                ?? GameObject.Find("ExitHook_Door");
            if (doorAnchor == null) return;

            Vector3 dp = doorAnchor.transform.position;
            // Door leaf (~8.5 UU wide) swings inward (+Z on South wall, or toward room origin (0,0,0))
            Vector3 inward = new Vector3(-dp.x, 0f, -dp.z);
            inward = Mathf.Abs(inward.z) >= Mathf.Abs(inward.x)
                ? new Vector3(0f, 0f, Mathf.Sign(inward.z == 0f ? 1f : inward.z))
                : new Vector3(Mathf.Sign(inward.x), 0f, 0f);

            const float doorWidth = 8.6f;
            const float sweepDepth = 8.2f;
            Vector3 sweepCenter = new Vector3(dp.x, 0.25f, dp.z) + inward * (sweepDepth * 0.5f);
            Vector3 sweepSize = Mathf.Abs(inward.z) > 0.5f
                ? new Vector3(doorWidth, 1.0f, sweepDepth)
                : new Vector3(sweepDepth, 1.0f, doorWidth);
            Bounds sweepBounds = new Bounds(sweepCenter, sweepSize);

            for (int i = 0; i < solidList.Count; i++)
            {
                SolidAssemblyInfo info = solidList[i];
                if (!info.IsRugOrMat || !info.HasVisualBounds) continue;

                Bounds rb = info.HasColliderBounds ? info.ColliderBounds : info.VisualBounds;
                Bounds flatRug = new Bounds(new Vector3(rb.center.x, 0.25f, rb.center.z), new Vector3(rb.size.x, 0.5f, rb.size.z));
                if (flatRug.Intersects(sweepBounds))
                {
                    rep.doorRugConflictCount++;
                    rep.doorRugConflicts.Add($"{info.Name} intersects ajar door sweep zone around '{doorAnchor.name}'");
                    offendingSet.Add(info.Name);
                }
            }
        }

        private static void CheckUnderBedEntryTunnels(
            List<SolidAssemblyInfo> solidList,
            LayoutSanityReport rep,
            HashSet<string> offendingSet)
        {
            SolidAssemblyInfo bed = null;
            for (int i = 0; i < solidList.Count; i++)
            {
                if (solidList[i].IsBed)
                {
                    bed = solidList[i];
                    break;
                }
            }

            if (bed == null || !bed.HasVisualBounds) return;
            rep.underBedChecked = true;

            Bounds b = bed.HasColliderBounds ? bed.ColliderBounds : bed.VisualBounds;
            // Test the 4 cardinal sides; skip any side backed tightly against a room wall or headboard
            Vector3[] sideNormals = { Vector3.right, Vector3.left, Vector3.back, Vector3.forward };
            string[] sideLabels = { "East(+X)", "West(-X)", "South(-Z)", "North(+Z)" };

            int openSidesFound = 0;
            int crouchClearSides = 0;
            int standClearSides = 0;

            for (int s = 0; s < sideNormals.Length; s++)
            {
                Vector3 n = sideNormals[s];
                Vector3 tang = new Vector3(-n.z, 0f, n.x);
                float halfDepth = Mathf.Abs(n.x) > 0.5f ? b.extents.x : b.extents.z;
                float halfSpan = Mathf.Abs(n.x) > 0.5f ? b.extents.z : b.extents.x;

                // Check if outside mouth (0.5 UU or 1.5 UU outside bed edge) hits a room wall (bed backed flush against wall!)
                Vector3 outsideNear = new Vector3(b.center.x, 0.70f, b.center.z) + n * (halfDepth + 0.55f);
                Vector3 outsideFar = new Vector3(b.center.x, 0.70f, b.center.z) + n * (halfDepth + 1.55f);
                if ((HasTunnelBlockerAt(outsideNear, 0.24f, 0.88f, out Collider wallHitNear)
                    && wallHitNear.name.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0)
                    || (HasTunnelBlockerAt(outsideFar, 0.24f, 0.88f, out Collider wallHitFar)
                    && wallHitFar.name.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                // Skip headboard side if bed has a tall headboard collider at this edge
                Vector3 edgeCenter = new Vector3(b.center.x, 0.70f, b.center.z) + n * (halfDepth - 0.35f);
                if (HasTunnelBlockerAt(edgeCenter, 0.24f, 0.88f, out Collider hbHit)
                    && hbHit.name.IndexOf("Headboard", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                openSidesFound++;
                bool sideCrouchOk = false;
                bool sideStandOk = false;
                string lastBlocker = null;

                // Check 3 lanes across the open side (center and +/- 30% span)
                float laneOff = Mathf.Min(2.0f, halfSpan * 0.35f);
                float[] lanes = { 0f, -laneOff, laneOff };

                for (int l = 0; l < lanes.Length; l++)
                {
                    bool laneCrouchClear = true;
                    bool laneStandClear = true;

                    for (int step = 0; step <= 6; step++)
                    {
                        float dFromEdge = Mathf.Lerp(1.2f, -2.4f, step / 6f);
                        Vector3 pt = new Vector3(b.center.x, 0f, b.center.z)
                            + n * (halfDepth + dFromEdge)
                            + tang * lanes[l];

                        if (laneCrouchClear && HasTunnelBlockerAt(pt, 0.24f, 0.88f, out Collider cBlock))
                        {
                            laneCrouchClear = false;
                            lastBlocker = $"{cBlock.name} (crouch 0.88 UU on {sideLabels[s]})";
                        }

                        if (laneStandClear && HasTunnelBlockerAt(pt, 0.24f, 1.40f, out Collider sBlock))
                        {
                            laneStandClear = false;
                            if (lastBlocker == null)
                            {
                                lastBlocker = $"{sBlock.name} (standing 1.40 UU on {sideLabels[s]})";
                            }
                        }
                    }

                    if (laneCrouchClear) sideCrouchOk = true;
                    if (laneStandClear) sideStandOk = true;
                }

                if (sideCrouchOk) crouchClearSides++;
                if (sideStandOk) standClearSides++;

                // Flag invisible collider slab if bed itself blocks entry on a non-headboard open side
                if (!sideCrouchOk && lastBlocker != null)
                {
                    rep.underBedTunnelBlockerCount++;
                    rep.underBedTunnelBlockers.Add($"Under-Bed entry blocked on {sideLabels[s]}: {lastBlocker}");
                    offendingSet.Add(bed.Name);
                }
            }

            rep.underBedCrouchClear = openSidesFound > 0 && crouchClearSides >= 1;
            rep.underBedStandingClear = openSidesFound > 0 && standClearSides >= 1;

            if (openSidesFound > 0 && !rep.underBedCrouchClear)
            {
                rep.underBedTunnelBlockerCount++;
                rep.underBedTunnelBlockers.Add("No clear 0.88 UU crouched entry lane into Under-Bed Living Base");
                offendingSet.Add(bed.Name);
            }

            if (openSidesFound > 0 && !rep.underBedStandingClear)
            {
                rep.underBedTunnelBlockerCount++;
                rep.underBedTunnelBlockers.Add("No clear 1.40 UU standing entry lane into Under-Bed Living Base");
                offendingSet.Add(bed.Name);
            }
        }

        private static bool HasTunnelBlockerAt(Vector3 floorPt, float radius, float height, out Collider blocker)
        {
            blocker = null;
            Vector3 p0 = new Vector3(floorPt.x, radius + 0.08f, floorPt.z);
            Vector3 p1 = new Vector3(floorPt.x, Mathf.Max(p0.y, height - radius), floorPt.z);
            int count = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, DiagOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = DiagOverlapBuffer[i];
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (string.Equals(col.tag, "Player", StringComparison.Ordinal) || col.GetComponentInParent<SeamDollController>() != null) continue;
                // Ignore floor & thin floor mats/cardboard mats
                if (col.bounds.max.y <= 0.08f) continue;
                blocker = col;
                return true;
            }
            return false;
        }

        private static void InspectMaterialTexturesForLayoutCap(
            Material[] mats,
            HashSet<Texture> visited,
            LayoutSanityReport rep,
            HashSet<string> offendingSet)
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
                    string assetPath = AssetDatabase.GetAssetPath(tex);
                    if (!string.IsNullOrEmpty(assetPath) && AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
                    {
                        dim = Mathf.Max(dim, Mathf.Min(Mathf.Max(tex.width, tex.height), ti.maxTextureSize));
                    }
                    if (dim > rep.maxTextureImportSizePx) rep.maxTextureImportSizePx = dim;
                    if (dim > 1024)
                    {
                        rep.oversizedTextureCount++;
                        rep.budgetIssues.Add($"Texture '{tex.name}' exceeds 1024px cap ({tex.width}x{tex.height})");
                        offendingSet.Add(tex.name);
                    }
                }
            }
        }

        private static string GetHierarchyPath(Transform tf)
        {
            if (tf == null) return "<null>";
            string path = tf.name;
            Transform cur = tf.parent;
            while (cur != null)
            {
                path = cur.name + "/" + path;
                cur = cur.parent;
            }
            return path;
        }

        private static void EvaluateLayoutSanityReport(LayoutSanityReport r)
        {
            AddAssert(r.assertions, r.failures, "zero_furniture_interpenetration", r.interpenetrationCount == 0,
                $"0 solid-furniture core overlaps > {FurnitureInterpenetrationLimitUu:F2} UU",
                $"{r.interpenetrationCount} overlap(s)");
            AddAssert(r.assertions, r.failures, "zero_ungrounded_floating_props", r.ungroundedPropCount == 0,
                $"0 props hovering > {FloatingPropLimitUu:F2} UU above support",
                $"{r.ungroundedPropCount} ungrounded");
            AddAssert(r.assertions, r.failures, "valid_uvs_and_textured_props", r.uvOrPlaceholderCount == 0,
                "0 missing UVs, raw primitive placeholders, or untextured single-color prop materials",
                $"{r.uvOrPlaceholderCount} issue(s)");
            AddAssert(r.assertions, r.failures, "rug_clears_ajar_door_sweep", r.doorRugConflictCount == 0,
                "0 rugs obstructing ajar door sweep path",
                $"{r.doorRugConflictCount} conflict(s)");
            if (r.underBedChecked)
            {
                AddAssert(r.assertions, r.failures, "underbed_living_base_entry_clear",
                    r.underBedCrouchClear && r.underBedStandingClear && r.underBedTunnelBlockerCount == 0,
                    "Under-Bed Living Base entry tunnels clear at 1.40 UU standing & 0.88 UU crouched",
                    $"crouchClear={r.underBedCrouchClear}, standClear={r.underBedStandingClear}, blockers={r.underBedTunnelBlockerCount}");
            }
            AddAssert(r.assertions, r.failures, "textures_clamped_1024", r.oversizedTextureCount == 0,
                "All active textures <= 1024px",
                $"maxPx={r.maxTextureImportSizePx}, oversized={r.oversizedTextureCount}");
            AddAssert(r.assertions, r.failures, "shadow_lights_budget", r.directionalShadowLights <= 1 && r.localShadowLights <= 3,
                "<= 1 dir & <= 3 local shadow-casting lights",
                $"dir={r.directionalShadowLights}, local={r.localShadowLights}");
            if (r.sceneName != null && r.sceneName.IndexOf("Bedroom", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AddAssert(r.assertions, r.failures, "bedroom_tris_budget", r.activeTriangles >= 150000 && r.activeTriangles <= 350000,
                    "Active bedroom geometry within 150k-350k tris",
                    $"{r.activeTriangles:N0} tris");
            }

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Tris={r.activeTriangles:N0}, MaxTex={r.maxTextureImportSizePx}px, ShadLights={r.directionalShadowLights}d+{r.localShadowLights}l, Overlaps={r.interpenetrationCount}, Float={r.ungroundedPropCount}, UV/Placeholder={r.uvOrPlaceholderCount}, DoorRug={r.doorRugConflictCount}, UnderBedBlocker={r.underBedTunnelBlockerCount}",
                r.failures);
        }

        // =====================================================================
        // Probe 9: Collider-to-Mesh Fidelity & Live Interior/Doll Luminance Audit
        // =====================================================================
        private static void TickColliderLuminancePlay()
        {
            // Wait 0.25s after Warmup so Cinemachine Brain & Default Mood are fully settled
            if (_stageTime < 0.25f)
            {
                return;
            }

            if (_colliderLuminanceReport != null)
            {
                RunColliderFidelityAudit(_colliderLuminanceReport);
                MeasureDefaultMoodLuminance(_colliderLuminanceReport);
            }

            AdvanceStage();
        }

        private static void RunColliderFidelityAudit(ColliderFidelityAndLuminanceReport rep)
        {
            Physics.SyncTransforms();
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                rep.failures.Add("Active scene is invalid.");
                return;
            }

            Dictionary<Transform, SolidAssemblyInfo> asmMap = new Dictionary<Transform, SolidAssemblyInfo>();
            Renderer[] allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer rend = allRenderers[i];
                if (rend == null || rend.gameObject.scene != scene || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;
                if (!(rend is MeshRenderer) && !(rend is SkinnedMeshRenderer)) continue;
                if (IsExcludedNonSolid(rend.gameObject, rend)) continue;

                Transform root = ResolveAssemblyRoot(rend.transform);
                if (root == null) continue;

                if (!asmMap.TryGetValue(root, out SolidAssemblyInfo info))
                {
                    string lower = root.name.ToLowerInvariant();
                    info = new SolidAssemblyInfo
                    {
                        Root = root,
                        Name = root.name,
                        IsRoomShell = lower.Contains("roomshell") || lower.Contains("floor_main") || lower.Contains("gym_floor"),
                        IsRugOrMat = lower.Contains("rug") || lower.Contains("carpet") || lower.Contains("doormat")
                    };
                    asmMap[root] = info;
                }

                info.Renderers.Add(rend);
                if (!info.HasVisualBounds)
                {
                    info.VisualBounds = rend.bounds;
                    info.HasVisualBounds = true;
                }
                else
                {
                    info.VisualBounds.Encapsulate(rend.bounds);
                }
            }

            foreach (SolidAssemblyInfo info in asmMap.Values)
            {
                if (info.IsRoomShell || !info.HasVisualBounds) continue;

                Bounds visB = info.VisualBounds;
                Collider[] cols = info.Root.GetComponentsInChildren<Collider>(includeInactive: false);
                string lowerName = info.Name.ToLowerInvariant();
                bool isFloorWalkableProp = lowerName.Contains("rug")
                    || lowerName.Contains("gamepad")
                    || lowerName.Contains("comic");

                for (int c = 0; c < cols.Length; c++)
                {
                    Collider col = cols[c];
                    if (col == null || !col.enabled || col.isTrigger) continue;

                    rep.totalCollidersChecked++;
                    Bounds colB = col.bounds;

                    float overTop = colB.max.y - visB.max.y;
                    float overMinX = visB.min.x - colB.min.x;
                    float overMaxX = colB.max.x - visB.max.x;
                    float overMinZ = visB.min.z - colB.min.z;
                    float overMaxZ = colB.max.z - visB.max.z;
                    float worstOverhang = Mathf.Max(overTop, Mathf.Max(Mathf.Max(overMinX, overMaxX), Mathf.Max(overMinZ, overMaxZ)));

                    if (worstOverhang > rep.maxColliderOverhangUu)
                    {
                        rep.maxColliderOverhangUu = worstOverhang;
                    }

                    if (worstOverhang > ColliderMeshOverhangLimitUu)
                    {
                        rep.overhangViolationsCount++;
                        rep.overhangViolations.Add(
                            $"{info.Name}/{col.name}: overhang={worstOverhang:F3} UU (> {ColliderMeshOverhangLimitUu:F2} UU; top={overTop:F3}, sideX={Mathf.Max(overMinX, overMaxX):F3}, sideZ={Mathf.Max(overMinZ, overMaxZ):F3})");
                    }

                    if (isFloorWalkableProp)
                    {
                        if (colB.max.y > rep.maxFloorPropColliderTopUu)
                        {
                            rep.maxFloorPropColliderTopUu = colB.max.y;
                        }

                        if (colB.max.y > FloorPropMaxHeightUu)
                        {
                            rep.floorPropViolationsCount++;
                            rep.floorPropViolations.Add(
                                $"{info.Name}/{col.name}: floor-prop collider top Y={colB.max.y:F3} UU (> {FloorPropMaxHeightUu:F2} UU)");
                        }
                    }
                }

                // Also verify downward raycasts over floor-walkable props hit cleanly in Y = 0.00..0.25 UU (zero floating invisible boxes!)
                if (isFloorWalkableProp)
                {
                    float ex = visB.extents.x * 0.55f;
                    float ez = visB.extents.z * 0.55f;
                    Vector3[] pts =
                    {
                        new Vector3(visB.center.x, 3.0f, visB.center.z),
                        new Vector3(visB.center.x + ex, 3.0f, visB.center.z + ez),
                        new Vector3(visB.center.x - ex, 3.0f, visB.center.z + ez),
                        new Vector3(visB.center.x + ex, 3.0f, visB.center.z - ez),
                        new Vector3(visB.center.x - ex, 3.0f, visB.center.z - ez),
                    };

                    for (int p = 0; p < pts.Length; p++)
                    {
                        int hitCount = Physics.RaycastNonAlloc(pts[p], Vector3.down, DiagRayBuffer, 3.2f, ~0, QueryTriggerInteraction.Ignore);
                        float highestNonPlayerY = -1f;
                        string highestBlocker = null;
                        for (int h = 0; h < hitCount; h++)
                        {
                            Collider hc = DiagRayBuffer[h].collider;
                            if (hc == null || hc.isTrigger) continue;
                            if (string.Equals(hc.tag, "Player", StringComparison.Ordinal) || hc.GetComponentInParent<SeamDollController>() != null) continue;
                            if (info.IsRugOrMat && !hc.transform.IsChildOf(info.Root) && hc.bounds.max.y > FloorPropMaxHeightUu)
                            {
                                bool isKnownAboveProp = hc.GetComponentInParent<PushableProp>() != null;
                                if (isKnownAboveProp) continue;
                            }

                            if (DiagRayBuffer[h].point.y > highestNonPlayerY)
                            {
                                highestNonPlayerY = DiagRayBuffer[h].point.y;
                                highestBlocker = hc.name;
                            }
                        }

                        if (highestNonPlayerY >= 0f)
                        {
                            if (highestNonPlayerY > rep.maxFloorPropRaycastTopUu)
                            {
                                rep.maxFloorPropRaycastTopUu = highestNonPlayerY;
                            }

                            if (highestNonPlayerY > FloorPropMaxHeightUu)
                            {
                                rep.floorPropViolationsCount++;
                                rep.floorPropViolations.Add(
                                    $"{info.Name} raycast probe #{p} hit '{highestBlocker}' at Y={highestNonPlayerY:F3} UU (> {FloorPropMaxHeightUu:F2} UU)");
                            }
                        }
                    }
                }
            }
        }

        private static void MeasureDefaultMoodLuminance(ColliderFidelityAndLuminanceReport rep)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                rep.failures.Add("Main Camera not found for luminance audit.");
                return;
            }

            const int w = 640;
            const int h = 360;
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = mainCam.targetTexture;
            try
            {
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                mainCam.targetTexture = rt;
                mainCam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false, false);
                Color32[] pixels = tex.GetPixels32();

                // Exclude projected screen-space window opening so outside sky doesn't skew interior room luminance
                bool hasWinRect = TryComputeProjectedScreenRect(mainCam, GameObject.Find("WindowGlass_Pane"), w, h, out Rect winRect);

                // Projected screen-space bounding box of Player_SeamDoll
                bool hasDollRect = false;
                Rect dollRect = default;
                if (_doll != null)
                {
                    SkinnedMeshRenderer smr = _doll.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (smr != null)
                    {
                        hasDollRect = TryComputeProjectedBoundsRect(mainCam, smr.bounds, w, h, out dollRect);
                    }
                }

                double roomLumSum = 0.0;
                int roomCount = 0;
                double dollLumSum = 0.0;
                int dollCount = 0;

                for (int y = 0; y < h; y += 2)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x += 2)
                    {
                        Color32 px = pixels[row + x];
                        float lum = (0.2126f * px.r + 0.7152f * px.g + 0.0722f * px.b) / 255f;

                        if (!hasWinRect || !winRect.Contains(new Vector2(x, y)))
                        {
                            roomLumSum += lum;
                            roomCount++;
                        }
                    }
                }

                if (hasDollRect)
                {
                    int xMin = Mathf.Clamp(Mathf.FloorToInt(dollRect.xMin), 0, w - 1);
                    int xMax = Mathf.Clamp(Mathf.CeilToInt(dollRect.xMax), 0, w - 1);
                    int yMin = Mathf.Clamp(Mathf.FloorToInt(dollRect.yMin), 0, h - 1);
                    int yMax = Mathf.Clamp(Mathf.CeilToInt(dollRect.yMax), 0, h - 1);
                    for (int y = yMin; y <= yMax; y++)
                    {
                        int row = y * w;
                        for (int x = xMin; x <= xMax; x++)
                        {
                            Color32 px = pixels[row + x];
                            float lum = (0.2126f * px.r + 0.7152f * px.g + 0.0722f * px.b) / 255f;
                            dollLumSum += lum;
                            dollCount++;
                        }
                    }
                }

                rep.luminanceMeasured = true;
                rep.roomPixelsSampled = roomCount;
                rep.dollPixelsSampled = dollCount;
                rep.roomMeanLuminanceSrgb = roomCount > 0 ? (float)(roomLumSum / roomCount) : 0f;
                rep.dollMeanLuminanceSrgb = dollCount > 0 ? (float)(dollLumSum / dollCount) : 0f;
            }
            catch (Exception ex)
            {
                rep.failures.Add($"Luminance ReadPixels failed: {ex.Message}");
            }
            finally
            {
                mainCam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            }
        }

        private static bool TryComputeProjectedScreenRect(Camera cam, GameObject go, int w, int h, out Rect rect)
        {
            rect = default;
            if (cam == null || go == null) return false;
            Renderer rend = go.GetComponentInChildren<Renderer>();
            if (rend == null) return false;
            return TryComputeProjectedBoundsRect(cam, rend.bounds, w, h, out rect);
        }

        private static bool TryComputeProjectedBoundsRect(Camera cam, Bounds b, int w, int h, out Rect rect)
        {
            rect = default;
            if (cam == null) return false;

            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            bool anyInFront = false;

            Vector3 min = b.min;
            Vector3 max = b.max;
            for (int ix = 0; ix < 2; ix++)
            for (int iy = 0; iy < 2; iy++)
            for (int iz = 0; iz < 2; iz++)
            {
                Vector3 corner = new Vector3(ix == 0 ? min.x : max.x, iy == 0 ? min.y : max.y, iz == 0 ? min.z : max.z);
                Vector3 vp = cam.WorldToViewportPoint(corner);
                if (vp.z > 0.05f)
                {
                    anyInFront = true;
                    float px = vp.x * w;
                    float py = vp.y * h;
                    if (px < minX) minX = px;
                    if (px > maxX) maxX = px;
                    if (py < minY) minY = py;
                    if (py > maxY) maxY = py;
                }
            }

            if (!anyInFront || maxX <= minX || maxY <= minY) return false;
            rect = Rect.MinMaxRect(
                Mathf.Clamp(minX, 0f, w),
                Mathf.Clamp(minY, 0f, h),
                Mathf.Clamp(maxX, 0f, w),
                Mathf.Clamp(maxY, 0f, h));
            return rect.width >= 2f && rect.height >= 2f;
        }

        private static void EvaluateColliderFidelityAndLuminanceReport(ColliderFidelityAndLuminanceReport r)
        {
            AddAssert(r.assertions, r.failures, "collider_mesh_fidelity_overhang",
                r.overhangViolationsCount == 0,
                $"0 solid-prop colliders extending > {ColliderMeshOverhangLimitUu:F2} UU beyond visible mesh",
                $"violations={r.overhangViolationsCount}, maxOverhang={r.maxColliderOverhangUu:F3} UU");
            AddAssert(r.assertions, r.failures, "floor_walkable_props_low_profile",
                r.floorPropViolationsCount == 0,
                $"Floor props (Rug/Gamepad/Comic) collider & raycast top <= {FloorPropMaxHeightUu:F2} UU",
                $"violations={r.floorPropViolationsCount}, maxColTop={r.maxFloorPropColliderTopUu:F3} UU, maxRayTop={r.maxFloorPropRaycastTopUu:F3} UU");
            AddAssert(r.assertions, r.failures, "interior_room_luminance_readable",
                r.luminanceMeasured && r.roomMeanLuminanceSrgb >= MinRoomLuminanceSrgb,
                $"Room luminance (excl. sky) >= {MinRoomLuminanceSrgb:F2} sRGB",
                $"{r.roomMeanLuminanceSrgb:F3} sRGB ({r.roomPixelsSampled} px)");
            AddAssert(r.assertions, r.failures, "player_doll_silhouette_readable",
                r.luminanceMeasured && r.dollPixelsSampled > 0 && r.dollMeanLuminanceSrgb >= MinDollLuminanceSrgb,
                $"Player_SeamDoll bbox luminance >= {MinDollLuminanceSrgb:F2} sRGB",
                $"{r.dollMeanLuminanceSrgb:F3} sRGB ({r.dollPixelsSampled} px)");

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"ColsChecked={r.totalCollidersChecked}, MaxOverhang={r.maxColliderOverhangUu:F3} UU, FloorMaxTop={r.maxFloorPropColliderTopUu:F3}/{r.maxFloorPropRaycastTopUu:F3} UU, RoomLum={r.roomMeanLuminanceSrgb:F3} sRGB, DollLum={r.dollMeanLuminanceSrgb:F3} sRGB",
                r.failures);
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

            if (_entityReport != null)
            {
                EvaluateEntityIntegrityReport(_entityReport);
                WriteReport(GetReportFileName(ProbeKind.EntityIntegrity), _entityReport);
            }

            if (_propSolidityReport != null)
            {
                EvaluatePropSolidityReport(_propSolidityReport);
                WriteReport(GetReportFileName(ProbeKind.PropSolidity), _propSolidityReport);
            }

            if (_layoutSanityReport != null)
            {
                EvaluateLayoutSanityReport(_layoutSanityReport);
                WriteReport(GetReportFileName(ProbeKind.LayoutSanity), _layoutSanityReport);
            }

            if (_colliderLuminanceReport != null)
            {
                EvaluateColliderFidelityAndLuminanceReport(_colliderLuminanceReport);
                WriteReport(GetReportFileName(ProbeKind.ColliderFidelityAndLuminance), _colliderLuminanceReport);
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
                    sceneReadiness = _readinessReport,
                    entityIntegrity = _entityReport,
                    propSolidity = _propSolidityReport,
                    layoutSanity = _layoutSanityReport,
                    colliderLuminance = _colliderLuminanceReport
                };

                if (_footReport != null && !_footReport.passed) all.failures.AddRange(_footReport.failures);
                if (_clipReport != null && !_clipReport.passed) all.failures.AddRange(_clipReport.failures);
                if (_camReport != null && !_camReport.passed) all.failures.AddRange(_camReport.failures);
                if (_closeupReport != null && !_closeupReport.passed) all.failures.AddRange(_closeupReport.failures);
                if (_readinessReport != null && !_readinessReport.passed) all.failures.AddRange(_readinessReport.failures);
                if (_entityReport != null && !_entityReport.passed) all.failures.AddRange(_entityReport.failures);
                if (_propSolidityReport != null && !_propSolidityReport.passed) all.failures.AddRange(_propSolidityReport.failures);
                if (_layoutSanityReport != null && !_layoutSanityReport.passed) all.failures.AddRange(_layoutSanityReport.failures);
                if (_colliderLuminanceReport != null && !_colliderLuminanceReport.passed) all.failures.AddRange(_colliderLuminanceReport.failures);
                all.passed = all.failures.Count == 0;

                string allPath = WriteReport(GetReportFileName(ProbeKind.All), all);
                if (all.passed)
                {
                    Debug.Log($"[Seamkeep Diagnostics] ALL 9 PROBES PASSED! Report: {allPath}");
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

            if (string.Equals(r.sceneName, "Gym_MovementTest", StringComparison.Ordinal)
                || string.Equals(r.sceneName, "Seamkeep_Bedroom_v3", StringComparison.Ordinal)
                || string.Equals(r.sceneName, "Seamkeep_Bedroom_v4", StringComparison.Ordinal))
            {
                EvaluateSingleLedgeAudit(r, r.ledge140, "ledge140");
                EvaluateSingleLedgeAudit(r, r.ledge200, "ledge200");
            }
            else
            {
                AddAssert(r.assertions, r.failures, "ledge_climb_clean", r.ledgeClimbCompleted && r.ledgeHeadChestMaxPenetrationUu <= PenetrationLimitUu,
                    "LedgeClimb completed cleanly without head/chest clipping",
                    $"completed={r.ledgeClimbCompleted}, pen={r.ledgeHeadChestMaxPenetrationUu:F4} UU");
            }

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"LHandPen={r.pushLeftHandMaxPenetrationUu:F4}, RHandPen={r.pushRightHandMaxPenetrationUu:F4}, CrouchCeilPen={r.crouchHeadCeilingMaxPenetrationUu:F4}, L140(ok={r.ledge140.completed},hGap={Mathf.Max(r.ledge140.leftHandMaxGapUu, r.ledge140.rightHandMaxGapUu):F4},fGap={r.ledge140.wallFootMaxGapUu:F4},pen={r.ledge140.limbBodyMaxPenUu:F4}), L200(ok={r.ledge200.completed},hGap={Mathf.Max(r.ledge200.leftHandMaxGapUu, r.ledge200.rightHandMaxGapUu):F4},fGap={r.ledge200.wallFootMaxGapUu:F4},pen={r.ledge200.limbBodyMaxPenUu:F4})",
                r.failures);
        }

        private static void EvaluateSingleLedgeAudit(ContactClippingReport r, LedgeAuditMetrics m, string prefix)
        {
            float maxHandPen = Mathf.Max(m.leftHandMaxPenUu, m.rightHandMaxPenUu);
            float maxHandGap = Mathf.Max(m.leftHandMaxGapUu, m.rightHandMaxGapUu);

            AddAssert(r.assertions, r.failures, $"{prefix}_completed", m.completed && m.handSamples > 0,
                $"Completed climb on {m.ledgeName} (topY={m.targetTopY:F2}) with hand samples",
                $"completed={m.completed}, handSamples={m.handSamples}, exitPop={m.exitPopUu:F4}");
            AddAssert(r.assertions, r.failures, $"{prefix}_hands_contact",
                maxHandPen <= PenetrationLimitUu && maxHandGap <= LedgeHandMaxGapLimitUu,
                $"Grab/Pull hands pen <= {PenetrationLimitUu:F3} UU & floating gap <= {LedgeHandMaxGapLimitUu:F3} UU",
                $"pen=({m.leftHandMaxPenUu:F4},{m.rightHandMaxPenUu:F4}), gap=({m.leftHandMaxGapUu:F4},{m.rightHandMaxGapUu:F4})");
            AddAssert(r.assertions, r.failures, $"{prefix}_wall_feet_contact",
                m.wallFootSamples > 0 && m.wallFootMaxGapUu <= LedgeFootWallMaxGapLimitUu,
                $"Wall push-up foot gap <= {LedgeFootWallMaxGapLimitUu:F3} UU",
                $"samples={m.wallFootSamples}, minGap={m.wallFootMinGapUu:F4}, maxGap={m.wallFootMaxGapUu:F4}");
            AddAssert(r.assertions, r.failures, $"{prefix}_zero_limb_body_clipping",
                m.limbBodyMaxPenUu <= PenetrationLimitUu,
                $"Feet/Knees/Chest/Head penetration <= {PenetrationLimitUu:F3} UU",
                $"{m.limbBodyMaxPenUu:F4} UU");
            AddAssert(r.assertions, r.failures, $"{prefix}_step_up_feet_planted",
                m.finishMinFootY >= m.targetTopY - 0.02f && m.finishFootTopGapUu <= LedgeFootWallMaxGapLimitUu,
                $"Finish feet >= {m.targetTopY - 0.02f:F2} UU & top gap <= {LedgeFootWallMaxGapLimitUu:F3} UU",
                $"minFootY={m.finishMinFootY:F4}, topGap={m.finishFootTopGapUu:F4}");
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
            if (string.Equals(r.sceneName, "Gym_MovementTest", StringComparison.Ordinal)
                || string.Equals(r.sceneName, "Seamkeep_Bedroom_v3", StringComparison.Ordinal)
                || string.Equals(r.sceneName, "Seamkeep_Bedroom_v4", StringComparison.Ordinal))
            {
                if (string.IsNullOrEmpty(r.ledgeSideImage) || !File.Exists(r.ledgeSideImage))
                    r.failures.Add("Failed to capture qa_closeup_ledge_side.png");
                if (string.IsNullOrEmpty(r.ledgeFrontImage) || !File.Exists(r.ledgeFrontImage))
                    r.failures.Add("Failed to capture qa_closeup_ledge_front.png");
            }

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"HandsPen=({r.capturePushLeftHandPenUu:F4},{r.capturePushRightHandPenUu:F4}), Standoff={r.capturePushStandoffUu:F3} UU, LedgeStrips=({!string.IsNullOrEmpty(r.ledgeSideImage)},{!string.IsNullOrEmpty(r.ledgeFrontImage)})",
                r.failures);
        }

        private static void EvaluateEntityIntegrityReport(EntityIntegrityReport r)
        {
            EvaluateIntegritySnapshot(r, r.editMode, "edit");
            if (r.playMode != null)
            {
                EvaluateIntegritySnapshot(r, r.playMode, "play");
            }

            r.passed = r.failures.Count == 0;
            string editInfo = r.editMode != null
                ? $"Edit(Players={r.editMode.playerSeamDollCount},Rigs={r.editMode.dollRigHierarchyCount},Leaked={r.editMode.leakedHiddenDollCount},BadAnim={r.editMode.invalidAnimatorCount})"
                : "Edit=skip";
            string playInfo = r.playMode != null
                ? $"Play(Players={r.playMode.playerSeamDollCount},Rigs={r.playMode.dollRigHierarchyCount},Leaked={r.playMode.leakedHiddenDollCount},TPose={r.playMode.tPoseStuckAnimatorCount},Cams={r.playMode.mainCameraCount}/{r.playMode.cmCameraCount})"
                : "Play=skip";
            LogProbeSummary(r.probe, r.passed, $"{editInfo} | {playInfo}", r.failures);
        }

        private static void EvaluateIntegritySnapshot(EntityIntegrityReport r, EntityIntegritySnapshot s, string prefix)
        {
            if (s == null) return;
            AddAssert(r.assertions, r.failures, $"{prefix}_single_player_doll", s.playerSeamDollCount == 1,
                "Exactly 1 Player_SeamDoll", $"{s.playerSeamDollCount}");
            AddAssert(r.assertions, r.failures, $"{prefix}_single_doll_rig", s.dollRigHierarchyCount == 1 && s.leakedHiddenDollCount == 0,
                "Exactly 1 SK_SeamDoll rigged hierarchy & 0 leaked hidden clones",
                $"rigs={s.dollRigHierarchyCount}, leaked={s.leakedHiddenDollCount}");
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
            AddAssert(r.assertions, r.failures, "shadow_lights_budget", r.directionalShadowLights <= 1 && r.localShadowLights <= 3,
                "<= 1 directional & <= 3 local shadow-casting lights",
                $"dir={r.directionalShadowLights}, local={r.localShadowLights}");
            AddAssert(r.assertions, r.failures, "textures_clamped_1024", r.oversizedTextureCount == 0,
                "All active scene textures <= 1024px",
                $"maxPx={r.maxSceneTexturePx}, oversized={r.oversizedTextureCount}");
            if (string.Equals(r.sceneName, "Seamkeep_Bedroom_v3", StringComparison.Ordinal)
                || string.Equals(r.sceneName, "Seamkeep_Bedroom_v4", StringComparison.Ordinal))
            {
                AddAssert(r.assertions, r.failures, "bedroom_tris_budget", r.totalSceneTriangles >= 150000 && r.totalSceneTriangles <= 350000,
                    "Active scene geometry within 150k-350k tris",
                    $"{r.totalSceneTriangles:N0} tris");
            }
            if (r.fpsMeasured)
            {
                AddAssert(r.assertions, r.failures, "runtime_fps_target", r.measuredFps >= MinTargetFps,
                    $"FPS >= {MinTargetFps:F0}", $"{r.measuredFps:F1} FPS");
            }

            r.passed = r.failures.Count == 0;
            LogProbeSummary(r.probe, r.passed,
                $"Mats={r.missingMaterials + r.pinkShaders}, Float={r.floatingPropsCount}, MissingCol={r.missingWalkableColliders}, Tris={r.totalSceneTriangles:N0}, MaxTex={r.maxSceneTexturePx}px, ShadLights={r.directionalShadowLights}d+{r.localShadowLights}l, Err={r.consoleErrors.Count}, Warn={r.consoleWarnings.Count}, FPS={r.measuredFps:F1}",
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
                case ProbeKind.EntityIntegrity: return "diag_entity_integrity_audit.json";
                case ProbeKind.PropSolidity: return "diag_prop_solidity.json";
                case ProbeKind.LayoutSanity: return "diag_layout_sanity.json";
                case ProbeKind.ColliderFidelityAndLuminance: return "diag_collider_luminance.json";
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
