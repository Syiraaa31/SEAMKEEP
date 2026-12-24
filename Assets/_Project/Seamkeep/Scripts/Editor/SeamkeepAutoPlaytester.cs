using System;
using System.Collections.Generic;
using System.IO;
using Seamkeep.Core;
using Seamkeep.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Seamkeep.Editor
{
    /// <summary>
    /// Pillar 4 — Autonomous PlayMode Self-Testing Bot & 6-Frame Filmstrip Visualizer.
    /// Rebuilds Gym_MovementTest.unity, enters Play Mode automatically, drives the real
    /// SeamDollController via VirtualInputOverride through 5 live-physics tests, records 5
    /// 1920x640 (3x2) filmstrips into QA_Reports/playtest_*_Filmstrip.png, writes structured
    /// telemetry to QA_Reports/unity_Seamkeep_Playtest_Report.json, and exits Play Mode cleanly.
    /// </summary>
    [InitializeOnLoad]
    public static class SeamkeepAutoPlaytester
    {
        private const string MenuPath = "Tools/Seamkeep/Sprint 1.9 - Build Gym & Run Autonomous Playtest";
        private const string RunOnlyMenuPath = "Tools/Seamkeep/Sprint 1.9 - Run Autonomous Playtest Only";
        private const string PendingPrefKey = "Seamkeep_Sprint19_AutoPlaytest_Pending";

        private const int TileWidth = 640;
        private const int TileHeight = 320;
        private const int StripCols = 3;
        private const int StripRows = 2;
        private const int StripWidth = TileWidth * StripCols;   // 1920
        private const int StripHeight = TileHeight * StripRows; // 640

        private enum Phase
        {
            Idle = 0,
            Warmup,
            Test1A_WalkPosture,
            Test1_Run,
            Test2_StairsUp,
            Test2_StairsDown,
            Test3A_Ledge140,
            Test3B_Ledge200,
            Test4_Push,
            Test5_IdleSoul,
            Test6_CrouchTunnel,
            Complete
        }

        [Serializable]
        public sealed class PlaytestAssertion
        {
            public string id;
            public bool passed;
            public string expected;
            public string actual;
        }

        [Serializable]
        public sealed class PlaytestReport
        {
            public string timestampUtc;
            public string unityVersion;
            public bool overallPassed;
            public int passedCount;
            public int failedCount;
            public float runAvgSpeed;
            public float runMaxSpeed;
            public float runForwardDriftDeg;
            public float idleSignedMeanHipsYawDeg;
            public float idleSignedMeanChestYawDeg;
            public float idleMaxRollDeg;
            public float walkSignedMeanHipsYawDeg;
            public float walkSignedMeanChestYawDeg;
            public float walkMaxChestYawDeg;
            public float walkMaxRollDeg;
            public float runSignedMeanHipsYawDeg;
            public float runSignedMeanChestYawDeg;
            public float runMaxChestYawDeg;
            public float runMaxChestRollDeg;
            public int runFallTriggers;
            public float stairsMaxElevation;
            public float stairsEndElevation;
            public int stairsFallTriggers;
            public bool ledge140Reached;
            public float ledge140ExitPop;
            public bool ledge200Reached;
            public float ledge200ExitPop;
            public bool pushStateEntered;
            public float pushBoxDisplacement;
            public int blinkCount;
            public float minEyeScaleY;
            public int boredIdleCount;
            public string lastBoredIdleClip;
            public bool crouchStayedUnderRoof;
            public bool crouchStoodUpOnExit;
            public bool crouchTunnelTraversed;
            public float crouchMinFootY;
            public List<string> consoleErrors = new List<string>();
            public List<string> consoleWarnings = new List<string>();
            public List<string> filmstrips = new List<string>();
            public List<PlaytestAssertion> assertions = new List<PlaytestAssertion>();
        }

        private sealed class FilmstripBuffer
        {
            public readonly string FileName;
            public readonly List<Color32[]> Tiles = new List<Color32[]>(6);
            public readonly List<string> Labels = new List<string>(6);

            public FilmstripBuffer(string fileName)
            {
                FileName = fileName;
            }
        }

        // Active session state (lives only while PlayMode bot is running)
        private static bool _active;
        private static Phase _phase;
        private static float _phaseTime;
        private static int _lastProcessedFrame = -1;

        private static SeamDollController _doll;
        private static SeamInputReader _input;
        private static SeamDollAnimatorBridge _animBridge;
        private static SeamDollSoulFX _soulFx;
        private static SeamCameraRigController _camRig;
        private static Animator _dollAnimator;
        private static Transform _leftUpperArm;
        private static Transform _rightUpperArm;
        private static Transform _leftUpperLeg;
        private static Transform _rightUpperLeg;
        private static PushableProp _pushBox;
        private static Rigidbody _pushBoxRb;

        private static Camera _captureCam;
        private static RenderTexture _captureRt;
        private static Texture2D _captureTex;

        private static PlaytestReport _report;
        private static FilmstripBuffer _runStrip;
        private static FilmstripBuffer _stairsStrip;
        private static FilmstripBuffer _ledgeStrip;
        private static FilmstripBuffer _pushStrip;
        private static FilmstripBuffer _soulStrip;
        private static FilmstripBuffer _crouchStrip;

        // Per-test tracking accumulators
        private struct PostureAccumulator
        {
            public float HipsYawSignedSum;
            public float ChestYawSignedSum;
            public float ChestYawAbsMax;
            public float RollAbsMax;
            public int Samples;

            public void Reset()
            {
                HipsYawSignedSum = 0f;
                ChestYawSignedSum = 0f;
                ChestYawAbsMax = 0f;
                RollAbsMax = 0f;
                Samples = 0;
            }

            public float MeanHipsYaw => Samples > 0 ? HipsYawSignedSum / Samples : 90f;
            public float MeanChestYaw => Samples > 0 ? ChestYawSignedSum / Samples : 90f;
            public float MaxChestYaw => Samples > 0 ? ChestYawAbsMax : 90f;
            public float MaxRoll => Samples > 0 ? RollAbsMax : 90f;
        }

        private static Vector3 _runStartPos;
        private static float _runSpeedSum;
        private static int _runSpeedSamples;
        private static PostureAccumulator _idlePosture;
        private static PostureAccumulator _walkPosture;
        private static PostureAccumulator _runPosture;
        private static int _runNextTileIdx;

        private static float _stairsMaxY;
        private static int _stairsUpTiles;
        private static int _stairsDownTiles;

        private static bool _ledgeJumpSent;
        private static bool _ledgeSawClimb;
        private static int _ledgeSubTiles;

        private static Vector3 _pushStartPos;
        private static int _pushNextTileIdx;

        private static bool _soulCapturedNeutral;
        private static bool _soulCapturedBlink;
        private static float _soulBlinkCaptureTime;
        private static bool _soulCapturedPostBlink;
        private static float _soulBoredStartTime;
        private static int _soulBoredTilesCaptured;

        private static bool _crouchReleasedUnderRoof;
        private static bool _crouchCheckedUnderRoof;
        private static float _crouchExitTime;
        private static float _crouchMinFootY;
        private static int _crouchNextTileIdx;

        static SeamkeepAutoPlaytester()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem(MenuPath, false, 12)]
        public static void BuildGymAndRunAutonomousPlaytest()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Seamkeep AutoPlaytest] Stop Play Mode before running Build + Autonomous Playtest.");
                return;
            }

            SeamkeepSprint1GymBuilder.BuildMovementGymAndRunQA();

            if (!File.Exists(Path.Combine(GetProjectRoot(), SeamkeepSprint1QA.GymScenePath)))
            {
                Debug.LogError("[Seamkeep AutoPlaytest] Gym scene failed to build; aborting PlayMode test.");
                return;
            }

            EditorPrefs.SetBool(PendingPrefKey, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem(RunOnlyMenuPath, false, 13)]
        public static void RunAutonomousPlaytestOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Seamkeep AutoPlaytest] Already in Play Mode.");
                return;
            }

            if (EditorSceneManager.GetActiveScene().path != SeamkeepSprint1QA.GymScenePath)
            {
                EditorSceneManager.OpenScene(SeamkeepSprint1QA.GymScenePath, OpenSceneMode.Single);
            }

            EditorPrefs.SetBool(PendingPrefKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (!EditorPrefs.GetBool(PendingPrefKey, false))
                {
                    return;
                }

                EditorPrefs.DeleteKey(PendingPrefKey);
                BeginPlaytestSession();
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                CleanupPlaytestSession();
            }
        }

        private static void BeginPlaytestSession()
        {
            _doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
            _input = UnityEngine.Object.FindFirstObjectByType<SeamInputReader>();
            _animBridge = UnityEngine.Object.FindFirstObjectByType<SeamDollAnimatorBridge>();
            _soulFx = UnityEngine.Object.FindFirstObjectByType<SeamDollSoulFX>();
            _camRig = UnityEngine.Object.FindFirstObjectByType<SeamCameraRigController>();
            _dollAnimator = _doll != null ? _doll.GetComponentInChildren<Animator>() : null;
            _leftUpperArm = _dollAnimator != null && _dollAnimator.isHuman ? _dollAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null;
            _rightUpperArm = _dollAnimator != null && _dollAnimator.isHuman ? _dollAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            _leftUpperLeg = _dollAnimator != null && _dollAnimator.isHuman ? _dollAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg) : null;
            _rightUpperLeg = _dollAnimator != null && _dollAnimator.isHuman ? _dollAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg) : null;
            _pushBox = UnityEngine.Object.FindFirstObjectByType<PushableProp>();
            _pushBoxRb = _pushBox != null ? _pushBox.GetComponent<Rigidbody>() : null;

            if (_doll == null || _input == null || _animBridge == null)
            {
                Debug.LogError("[Seamkeep AutoPlaytest] Missing SeamDollController / SeamInputReader / SeamDollAnimatorBridge in Play Mode!");
                EditorApplication.isPlaying = false;
                return;
            }

            _report = new PlaytestReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion,
                minEyeScaleY = 1.0f,
                crouchMinFootY = 99f
            };

            _runStrip = new FilmstripBuffer("playtest_Run_Filmstrip.png");
            _stairsStrip = new FilmstripBuffer("playtest_Stairs_Filmstrip.png");
            _ledgeStrip = new FilmstripBuffer("playtest_LedgeClimb_Filmstrip.png");
            _pushStrip = new FilmstripBuffer("playtest_Push_Filmstrip.png");
            _soulStrip = new FilmstripBuffer("playtest_IdleSoul_Filmstrip.png");
            _crouchStrip = new FilmstripBuffer("playtest_Crouch_Filmstrip.png");

            CreateCaptureCamera();
            _input.SetVirtualInputEnabled(true);
            Application.runInBackground = true;
            Time.timeScale = 1.0f;

            _active = true;
            _phase = Phase.Warmup;
            _phaseTime = 0f;
            _lastProcessedFrame = -1;

            Application.logMessageReceived += HandlePlaytestLog;
            EditorApplication.update += TickPlaytest;
            Debug.Log("[Seamkeep AutoPlaytest] Started 5-stage autonomous PlayMode verification...");
        }

        private static void CleanupPlaytestSession()
        {
            if (!_active && _captureCam == null && _captureRt == null)
            {
                return;
            }

            _active = false;
            EditorApplication.update -= TickPlaytest;
            Application.logMessageReceived -= HandlePlaytestLog;
            Time.timeScale = 1.0f;

            if (_input != null)
            {
                _input.SetVirtualInputEnabled(false);
            }

            if (_captureTex != null)
            {
                UnityEngine.Object.DestroyImmediate(_captureTex);
                _captureTex = null;
            }

            if (_captureRt != null)
            {
                _captureRt.Release();
                UnityEngine.Object.DestroyImmediate(_captureRt);
                _captureRt = null;
            }

            if (_captureCam != null)
            {
                UnityEngine.Object.DestroyImmediate(_captureCam.gameObject);
                _captureCam = null;
            }

            _dollAnimator = null;
            _leftUpperArm = null;
            _rightUpperArm = null;
            _leftUpperLeg = null;
            _rightUpperLeg = null;
        }

        private static void HandlePlaytestLog(string condition, string stackTrace, LogType type)
        {
            if (_report == null) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _report.consoleErrors.Add($"[{type}] {condition}");
            }
            else if (type == LogType.Warning)
            {
                _report.consoleWarnings.Add($"[Warning] {condition}");
            }
        }

        private static void TickPlaytest()
        {
            if (!_active || !EditorApplication.isPlaying || _doll == null || _input == null)
            {
                return;
            }

            // Gate strictly to once per PlayMode frame so timing stays locked to Update()
            if (Time.frameCount == _lastProcessedFrame)
            {
                return;
            }

            _lastProcessedFrame = Time.frameCount;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _phaseTime += dt;

            switch (_phase)
            {
                case Phase.Warmup:
                    if (_phaseTime >= 0.15f)
                    {
                        StartTest1A_WalkPosture();
                    }
                    break;

                case Phase.Test1A_WalkPosture:
                    TickTest1A_WalkPosture();
                    break;

                case Phase.Test1_Run:
                    TickTest1_Run();
                    break;

                case Phase.Test2_StairsUp:
                    TickTest2_StairsUp();
                    break;

                case Phase.Test2_StairsDown:
                    TickTest2_StairsDown();
                    break;

                case Phase.Test3A_Ledge140:
                    TickTest3A_Ledge140();
                    break;

                case Phase.Test3B_Ledge200:
                    TickTest3B_Ledge200();
                    break;

                case Phase.Test4_Push:
                    TickTest4_Push();
                    break;

                case Phase.Test5_IdleSoul:
                    TickTest5_IdleSoul();
                    break;

                case Phase.Test6_CrouchTunnel:
                    TickTest6_CrouchTunnel();
                    break;

                case Phase.Complete:
                    FinishAndExitPlayMode();
                    break;
            }
        }

        // =====================================================================
        // TEST 1A: Flat Straight Walk Posture Check (Signed Hips/Chest Yaw & Roll)
        // =====================================================================
        private static void StartTest1A_WalkPosture()
        {
            _phase = Phase.Test1A_WalkPosture;
            _phaseTime = 0f;
            _walkPosture.Reset();
            _doll.ResetTelemetry();
            if (_camRig != null) _camRig.SetOrbitalYaw(90f);
            _doll.TeleportTo(new Vector3(-15.0f, 0.03f, -18.0f), Quaternion.Euler(0f, 90f, 0f));
        }

        private static void TickTest1A_WalkPosture()
        {
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState
            {
                Move = Vector2.up,
                SprintHeld = false
            });

            if (_phaseTime >= 0.35f)
            {
                SampleHumanoidPosture(Vector3.right, ref _walkPosture);
            }

            if (_phaseTime >= 1.22f)
            {
                _report.walkSignedMeanHipsYawDeg = _walkPosture.MeanHipsYaw;
                _report.walkSignedMeanChestYawDeg = _walkPosture.MeanChestYaw;
                _report.walkMaxChestYawDeg = _walkPosture.MaxChestYaw;
                _report.walkMaxRollDeg = _walkPosture.MaxRoll;
                StartTest1_Run();
            }
        }

        // =====================================================================
        // TEST 1: Smooth Upright Run (4.65 UU/s) + Pure-Forward W Drift < 1.0 deg + Rear-View Proof!
        // =====================================================================
        private static void StartTest1_Run()
        {
            _phase = Phase.Test1_Run;
            _phaseTime = 0f;
            _runSpeedSum = 0f;
            _runSpeedSamples = 0;
            _runPosture.Reset();
            _runNextTileIdx = 0;
            _doll.ResetTelemetry();
            if (_camRig != null) _camRig.SetOrbitalYaw(90f); // Aim orbital heading straight along +X
            _runStartPos = new Vector3(-11.0f, 0.03f, -18.0f);
            _doll.TeleportTo(_runStartPos, Quaternion.Euler(0f, 90f, 0f));
        }

        private static void TickTest1_Run()
        {
            // Inject PURE forward Move=(0, 1) directly (uncompensated!) to verify zero diagonal drift!
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState
            {
                Move = Vector2.up,
                SprintHeld = true
            });

            if (_phaseTime >= 0.40f)
            {
                float spd = _doll.HorizontalSpeed;
                _runSpeedSum += spd;
                _runSpeedSamples++;
                if (spd > _report.runMaxSpeed) _report.runMaxSpeed = spd;
                SampleHumanoidPosture(Vector3.right, ref _runPosture);
            }

            // Top row (Tiles 0..2): 3/4 side stride view; Bottom row (Tiles 3..5): DEAD-BEHIND straight rear view!
            float[] sampleTimes = { 0.45f, 0.60f, 0.75f, 0.90f, 1.05f, 1.20f };
            if (_runNextTileIdx < sampleTimes.Length && _phaseTime >= sampleTimes[_runNextTileIdx])
            {
                Vector3 p = _doll.transform.position;
                bool isRearRow = _runNextTileIdx >= 3;
                if (!isRearRow)
                {
                    CaptureTile(
                        _runStrip,
                        p + new Vector3(0.85f, 1.00f, -2.45f),
                        p + new Vector3(0.20f, 0.72f, 0f),
                        $"RUN SIDE F{_runNextTileIdx + 1} V={_doll.HorizontalSpeed:F2}");
                }
                else
                {
                    // Dead-behind straight camera looking directly down the doll's spine along +X!
                    CaptureTile(
                        _runStrip,
                        p + new Vector3(-2.35f, 1.12f, 0.0f),
                        p + new Vector3(0.40f, 0.78f, 0.0f),
                        $"RUN REAR F{_runNextTileIdx + 1} V={_doll.HorizontalSpeed:F2}");
                }

                _runNextTileIdx++;
            }

            if (_phaseTime >= 1.60f)
            {
                Vector3 disp = _doll.transform.position - _runStartPos;
                float driftDeg = disp.x > 0.1f ? Mathf.Abs(Mathf.Atan2(disp.z, disp.x) * Mathf.Rad2Deg) : 90f;
                _report.runAvgSpeed = _runSpeedSamples > 0 ? _runSpeedSum / _runSpeedSamples : 0f;
                _report.runForwardDriftDeg = driftDeg;
                _report.runSignedMeanHipsYawDeg = _runPosture.MeanHipsYaw;
                _report.runSignedMeanChestYawDeg = _runPosture.MeanChestYaw;
                _report.runMaxChestYawDeg = _runPosture.MaxChestYaw;
                _report.runMaxChestRollDeg = _runPosture.MaxRoll;
                _report.runFallTriggers = _doll.FallStateTriggerCount;
                if (_camRig != null) _camRig.SetOrbitalYaw(0f);
                StartTest2_StairsUp();
            }
        }

        private static void SampleHumanoidPosture(Vector3 expectedForwardFlat, ref PostureAccumulator acc)
        {
            if (_leftUpperArm == null || _rightUpperArm == null || _leftUpperLeg == null || _rightUpperLeg == null)
            {
                return;
            }

            Vector3 shL2R = _rightUpperArm.position - _leftUpperArm.position;
            Vector3 hipL2R = _rightUpperLeg.position - _leftUpperLeg.position;
            if (shL2R.sqrMagnitude < 1e-5f || hipL2R.sqrMagnitude < 1e-5f)
            {
                return;
            }

            Vector3 shDir = shL2R.normalized;
            Vector3 chestFwd = Vector3.Cross(shDir, Vector3.up);
            chestFwd.y = 0f;

            Vector3 hipFwd = Vector3.Cross(hipL2R.normalized, Vector3.up);
            hipFwd.y = 0f;

            if (chestFwd.sqrMagnitude < 1e-5f || hipFwd.sqrMagnitude < 1e-5f)
            {
                return;
            }

            float signedChestYaw = Vector3.SignedAngle(expectedForwardFlat, chestFwd.normalized, Vector3.up);
            float signedHipsYaw = Vector3.SignedAngle(expectedForwardFlat, hipFwd.normalized, Vector3.up);
            float absRoll = Mathf.Abs(Mathf.Asin(Mathf.Clamp(shDir.y, -1f, 1f)) * Mathf.Rad2Deg);

            acc.HipsYawSignedSum += signedHipsYaw;
            acc.ChestYawSignedSum += signedChestYaw;
            float absChestYaw = Mathf.Abs(signedChestYaw);
            if (absChestYaw > acc.ChestYawAbsMax) acc.ChestYawAbsMax = absChestYaw;
            if (absRoll > acc.RollAbsMax) acc.RollAbsMax = absRoll;
            acc.Samples++;
        }

        // =====================================================================
        // TEST 2: Low Stairs Up & Down (0.40u, ZERO Jump, 0 Fall triggers!)
        // =====================================================================
        private static void StartTest2_StairsUp()
        {
            _phase = Phase.Test2_StairsUp;
            _phaseTime = 0f;
            _stairsMaxY = 0f;
            _stairsUpTiles = 0;
            _stairsDownTiles = 0;
            _doll.ResetTelemetry();
            // Start cleanly right at base of 0.40u stairs (Course_LowSteps: Z = 6.9..12.5, top landing 12.1..15.1)
            _doll.TeleportTo(new Vector3(-8.5f, 0.03f, 6.25f), Quaternion.identity);
        }

        private static void TickTest2_StairsUp()
        {
            // ZERO Jump input! Walk straight up all four 0.40u steps
            SendVirtualMove(Vector3.forward, sprint: false);

            float feetY = _doll.transform.position.y - _doll.Config.SkinWidth;
            if (feetY > _stairsMaxY) _stairsMaxY = feetY;

            float[] upZMarks = { 7.5f, 9.5f, 11.6f };
            if (_stairsUpTiles < upZMarks.Length && _doll.transform.position.z >= upZMarks[_stairsUpTiles])
            {
                Vector3 p = _doll.transform.position;
                CaptureTile(
                    _stairsStrip,
                    p + new Vector3(2.90f, 1.25f, -1.65f),
                    p + new Vector3(0f, 0.68f, 0.2f),
                    $"UP {_stairsUpTiles + 1} Y={feetY:F2} F={_doll.FallStateTriggerCount}");
                _stairsUpTiles++;
            }

            // Give slightly more walk time at human-cadence WalkSpeed = 2.40 UU/s (~3.3s for full climb/descent)
            if (_doll.transform.position.z >= 13.3f || _phaseTime >= 4.5f)
            {
                _report.stairsMaxElevation = _stairsMaxY;
                _phase = Phase.Test2_StairsDown;
                _phaseTime = 0f;
            }
        }

        private static void TickTest2_StairsDown()
        {
            // ZERO Jump input! Walk straight back down all four 0.40u steps onto flat Y = 0.00 studio floor
            SendVirtualMove(Vector3.back, sprint: false);

            float feetY = _doll.transform.position.y - _doll.Config.SkinWidth;
            float[] downZMarks = { 11.4f, 9.2f, 6.45f };
            if (_stairsDownTiles < downZMarks.Length && _doll.transform.position.z <= downZMarks[_stairsDownTiles])
            {
                Vector3 p = _doll.transform.position;
                CaptureTile(
                    _stairsStrip,
                    p + new Vector3(2.90f, 1.25f, -1.65f),
                    p + new Vector3(0f, 0.68f, -0.2f),
                    $"DOWN {_stairsDownTiles + 1} Y={feetY:F2} F={_doll.FallStateTriggerCount}");
                _stairsDownTiles++;
            }

            if (_doll.transform.position.z <= 5.8f || _phaseTime >= 4.5f)
            {
                _report.stairsEndElevation = feetY;
                _report.stairsFallTriggers = _doll.FallStateTriggerCount;
                StartTest3A_Ledge140();
            }
        }

        // =====================================================================
        // TEST 3: Silky Ledge Climb (1.40u & 2.00u Book Stacks)
        // =====================================================================
        private static void StartTest3A_Ledge140()
        {
            _phase = Phase.Test3A_Ledge140;
            _phaseTime = 0f;
            _ledgeJumpSent = false;
            _ledgeSawClimb = false;
            _ledgeSubTiles = 0;
            _doll.ResetTelemetry();
            // Ledge_BookStack_140 at X=3.2, Z=7.6, depth=2.6 -> front face at Z=6.3
            _doll.TeleportTo(new Vector3(3.2f, 0.03f, 5.20f), Quaternion.identity);
        }

        private static void TickTest3A_Ledge140()
        {
            bool triggerJump = false;
            if (!_ledgeJumpSent && _doll.transform.position.z >= 5.76f)
            {
                _ledgeJumpSent = true;
                triggerJump = true;
            }

            SendVirtualMove(Vector3.forward, sprint: false, jumpPress: triggerJump, jumpHold: triggerJump);

            if (_doll.State == SeamLocomotionState.LedgeClimbing)
            {
                _ledgeSawClimb = true;
                float u = _doll.LedgeClimbNormalizedTime;
                float[] marks = { 0.05f, 0.40f, 0.74f };
                if (_ledgeSubTiles < marks.Length && u >= marks[_ledgeSubTiles])
                {
                    Vector3 p = _doll.transform.position;
                    CaptureTile(
                        _ledgeStrip,
                        new Vector3(0.55f, 2.05f, 4.30f),
                        p + new Vector3(0f, 0.72f, 0.15f),
                        $"1.4U CLIMB {Mathf.RoundToInt(u * 100)}%");
                    _ledgeSubTiles++;
                }
            }
            else if (_ledgeSawClimb && _doll.IsGrounded)
            {
                float feetY = _doll.transform.position.y - _doll.Config.SkinWidth;
                _report.ledge140Reached = feetY >= 1.32f;
                _report.ledge140ExitPop = _doll.LastLedgeExitPopDistance;

                Vector3 p = _doll.transform.position;
                CaptureTile(
                    _ledgeStrip,
                    new Vector3(0.55f, 2.35f, 4.50f),
                    p + new Vector3(0f, 0.72f, 0f),
                    $"1.4U TOP Y={feetY:F2}");

                StartTest3B_Ledge200();
                return;
            }

            if (_phaseTime >= 2.8f)
            {
                float feetY = _doll.transform.position.y - _doll.Config.SkinWidth;
                _report.ledge140Reached = feetY >= 1.32f;
                _report.ledge140ExitPop = _doll.LastLedgeExitPopDistance;
                StartTest3B_Ledge200();
            }
        }

        private static void StartTest3B_Ledge200()
        {
            _phase = Phase.Test3B_Ledge200;
            _phaseTime = 0f;
            _ledgeJumpSent = false;
            _ledgeSawClimb = false;
            _ledgeSubTiles = 0;
            // Ledge_BookStack_200 at X=7.4, Z=7.6, depth=2.6 -> front face at Z=6.3
            _doll.TeleportTo(new Vector3(7.4f, 0.03f, 5.05f), Quaternion.identity);
        }

        private static void TickTest3B_Ledge200()
        {
            bool triggerJump = false;
            if (!_ledgeJumpSent && _doll.transform.position.z >= 5.65f)
            {
                _ledgeJumpSent = true;
                triggerJump = true;
            }

            // Hold jump briefly so doll jumps cleanly up to catch the 2.00u ledge midair
            bool holdJump = _ledgeJumpSent && !_ledgeSawClimb && _phaseTime < 1.2f;
            SendVirtualMove(Vector3.forward, sprint: false, jumpPress: triggerJump, jumpHold: holdJump);

            if (_doll.State == SeamLocomotionState.LedgeClimbing)
            {
                _ledgeSawClimb = true;
                if (_ledgeSubTiles == 0 && _doll.LedgeClimbNormalizedTime >= 0.42f)
                {
                    Vector3 p = _doll.transform.position;
                    CaptureTile(
                        _ledgeStrip,
                        new Vector3(4.60f, 2.55f, 4.20f),
                        p + new Vector3(0f, 0.75f, 0.15f),
                        $"2.0U HOIST {Mathf.RoundToInt(_doll.LedgeClimbNormalizedTime * 100)}%");
                    _ledgeSubTiles++;
                }
            }
            else if (_ledgeSawClimb && _doll.IsGrounded)
            {
                float feetY = _doll.transform.position.y - _doll.Config.SkinWidth;
                _report.ledge200Reached = feetY >= 1.92f;
                _report.ledge200ExitPop = _doll.LastLedgeExitPopDistance;

                Vector3 p = _doll.transform.position;
                CaptureTile(
                    _ledgeStrip,
                    new Vector3(4.60f, 2.85f, 4.40f),
                    p + new Vector3(0f, 0.72f, 0f),
                    $"2.0U TOP Y={feetY:F2}");

                StartTest4_Push();
                return;
            }

            if (_phaseTime >= 3.0f)
            {
                float feetY = _doll.transform.position.y - _doll.Config.SkinWidth;
                _report.ledge200Reached = feetY >= 1.92f;
                _report.ledge200ExitPop = _doll.LastLedgeExitPopDistance;
                StartTest4_Push();
            }
        }

        // =====================================================================
        // TEST 4: Hand-Planted Box Push (Anim_Push + Block Displacement)
        // =====================================================================
        private static void StartTest4_Push()
        {
            _phase = Phase.Test4_Push;
            _phaseTime = 0f;
            _pushNextTileIdx = 0;

            if (_pushBox != null)
            {
                if (_pushBoxRb != null)
                {
                    _pushBoxRb.linearVelocity = Vector3.zero;
                    _pushBoxRb.angularVelocity = Vector3.zero;
                }

                _pushBox.transform.SetPositionAndRotation(new Vector3(-3.6f, 0.55f, 3.4f), Quaternion.identity);
                Physics.SyncTransforms();
                _pushStartPos = _pushBox.transform.position;
            }

            _doll.TeleportTo(new Vector3(-3.6f, 0.03f, 2.38f), Quaternion.identity);
        }

        private static void TickTest4_Push()
        {
            SendVirtualMove(Vector3.forward, sprint: false);

            if (_doll.State == SeamLocomotionState.Pushing || _doll.IsPushing)
            {
                _report.pushStateEntered = true;
            }

            float[] sampleTimes = { 0.35f, 0.55f, 0.75f, 0.95f, 1.15f, 1.35f };
            if (_pushNextTileIdx < sampleTimes.Length && _phaseTime >= sampleTimes[_pushNextTileIdx])
            {
                Vector3 dp = _doll.transform.position;
                Vector3 bp = _pushBox != null ? _pushBox.transform.position : (dp + Vector3.forward * 0.8f);
                Vector3 mid = (dp + bp) * 0.5f;
                float disp = _pushBox != null ? Vector3.Distance(_pushStartPos, bp) : 0f;
                CaptureTile(
                    _pushStrip,
                    mid + new Vector3(2.15f, 0.95f, -0.75f),
                    mid + new Vector3(0f, 0.62f, 0f),
                    $"PUSH F{_pushNextTileIdx + 1} D={disp:F2}U");
                _pushNextTileIdx++;
            }

            if (_phaseTime >= 1.55f)
            {
                _report.pushBoxDisplacement = _pushBox != null
                    ? Vector3.Distance(_pushStartPos, _pushBox.transform.position)
                    : 0f;
                StartTest5_IdleSoul();
            }
        }

        // =====================================================================
        // TEST 5: Doll Soul (Button-Eye Squash Blink & Playful Bored Idle)
        // =====================================================================
        private static void StartTest5_IdleSoul()
        {
            _phase = Phase.Test5_IdleSoul;
            _phaseTime = 0f;
            _soulCapturedNeutral = false;
            _soulCapturedBlink = false;
            _soulCapturedPostBlink = false;
            _soulBlinkCaptureTime = -1f;
            _soulBoredStartTime = -1f;
            _soulBoredTilesCaptured = 0;
            _idlePosture.Reset();

            _doll.TeleportTo(new Vector3(0f, 0.03f, 0f), Quaternion.identity);
            _input.SetVirtualInput(default);
            _animBridge.ResetTelemetry();
            if (_soulFx != null) _soulFx.ResetTelemetry();

            // Run at 1.5x speed during stationary idle wait (5+ frames per blink, ~6s wall-clock total)
            Time.timeScale = 1.5f;
        }

        private static void TickTest5_IdleSoul()
        {
            _input.SetVirtualInput(default);

            // Sample steady neutral Idle posture before Bored Idle starts (verifies 0 deg straight rest stance!)
            if (!_animBridge.IsPlayingBoredIdle && _phaseTime >= 0.25f && _phaseTime <= 1.80f)
            {
                SampleHumanoidPosture(Vector3.forward, ref _idlePosture);
            }

            Vector3 faceCamPos = new Vector3(0.45f, 1.06f, 1.85f);
            Vector3 faceTarget = new Vector3(0f, 0.96f, 0f);

            // Tile 0: Neutral open button eyes
            if (!_soulCapturedNeutral && _phaseTime >= 0.30f)
            {
                _soulCapturedNeutral = true;
                CaptureTile(_soulStrip, faceCamPos, faceTarget, "IDLE OPEN EYES");
            }

            // Tile 1: Active button-eye squash blink!
            if (_soulFx != null && !_soulCapturedBlink && _soulFx.CurrentEyeScaleY <= 0.50f)
            {
                _soulCapturedBlink = true;
                _soulBlinkCaptureTime = _phaseTime;
                CaptureTile(_soulStrip, faceCamPos, faceTarget, $"BLINK EYEY={_soulFx.CurrentEyeScaleY:F2}");
            }

            // Tile 2: Post-blink recovered open eyes
            if (_soulCapturedBlink && !_soulCapturedPostBlink && (_phaseTime - _soulBlinkCaptureTime) >= 0.25f)
            {
                _soulCapturedPostBlink = true;
                CaptureTile(_soulStrip, faceCamPos, faceTarget, "POST-BLINK OPEN");
            }

            // Tiles 3, 4, 5: Active Bored Idle (AdjustBeanie / LookAround)!
            if (_animBridge.IsPlayingBoredIdle)
            {
                if (_soulBoredStartTime < 0f) _soulBoredStartTime = _phaseTime;
                float elapsed = _phaseTime - _soulBoredStartTime;
                float[] marks = { 0.32f, 0.65f, 1.00f };
                if (_soulBoredTilesCaptured < marks.Length && elapsed >= marks[_soulBoredTilesCaptured])
                {
                    Vector3 bodyCamPos = new Vector3(0.75f, 1.02f, 2.35f);
                    Vector3 bodyTarget = new Vector3(0f, 0.80f, 0f);
                    CaptureTile(
                        _soulStrip,
                        bodyCamPos,
                        bodyTarget,
                        $"SOUL {_soulBoredTilesCaptured + 1} ({ShortClipTag(_animBridge.LastBoredIdleName)})");
                    _soulBoredTilesCaptured++;
                }
            }

            bool allDone = _soulCapturedPostBlink && _soulBoredTilesCaptured >= 3;
            if (allDone || _phaseTime >= 11.5f)
            {
                Time.timeScale = 1.0f;
                _report.idleSignedMeanHipsYawDeg = _idlePosture.MeanHipsYaw;
                _report.idleSignedMeanChestYawDeg = _idlePosture.MeanChestYaw;
                _report.idleMaxRollDeg = _idlePosture.MaxRoll;
                if (_soulFx != null)
                {
                    _report.blinkCount = _soulFx.BlinkCount;
                    _report.minEyeScaleY = _soulFx.MinEyeScaleYObserved;
                }

                _report.boredIdleCount = _animBridge.BoredIdleTriggerCount;
                _report.lastBoredIdleClip = _animBridge.LastBoredIdleName;
                StartTest6_CrouchTunnel();
            }
        }

        // =====================================================================
        // TEST 6: Grounded Crouch & 1.08 UU Under-Bed Tunnel + Ceiling Safety
        // =====================================================================
        private static void StartTest6_CrouchTunnel()
        {
            _phase = Phase.Test6_CrouchTunnel;
            _phaseTime = 0f;
            _crouchReleasedUnderRoof = false;
            _crouchCheckedUnderRoof = false;
            _crouchExitTime = -1f;
            _crouchMinFootY = 99f;
            _crouchNextTileIdx = 0;

            if (_camRig != null) _camRig.SetOrbitalYaw(0f);
            // Course_UnderBedTunnel spans Z = -10.0 .. -5.0 at X = -3.6, clear roof height 1.08 UU
            _doll.TeleportTo(new Vector3(-3.6f, 0.03f, -11.4f), Quaternion.identity);
        }

        private static void TickTest6_CrouchTunnel()
        {
            float z = _doll.transform.position.z;
            float feetY = _doll.CurrentFeetY;
            if (feetY < _crouchMinFootY) _crouchMinFootY = feetY;

            // Release crouch input midway INSIDE the 1.08 UU tunnel to test overhead ceiling clearance safety!
            if (z >= -7.8f)
            {
                _crouchReleasedUnderRoof = true;
            }

            // While still deep inside tunnel AFTER releasing Crouch, verify doll stays safely crouched!
            if (_crouchReleasedUnderRoof && !_crouchCheckedUnderRoof && z >= -7.2f && z <= -5.5f)
            {
                _crouchCheckedUnderRoof = true;
                _report.crouchStayedUnderRoof = _doll.IsCrouching;
            }

            bool wantWalkForward = z < -3.9f;
            bool holdCrouch = !_crouchReleasedUnderRoof;
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState
            {
                Move = wantWalkForward ? Vector2.up : Vector2.zero,
                CrouchHeld = holdCrouch
            });

            // Capture 6 crisp frames: duck entry -> inside tunnel -> crouch released under roof -> emerging -> standing up!
            float[] zMarks = { -10.7f, -9.2f, -7.6f, -6.2f, -4.6f, -3.95f };
            if (_crouchNextTileIdx < zMarks.Length && z >= zMarks[_crouchNextTileIdx])
            {
                Vector3 p = _doll.transform.position;
                string tag = _crouchNextTileIdx == 0 ? "CROUCH ENTER"
                    : (_crouchNextTileIdx == 2 ? "REL UNDER ROOF"
                    : (_crouchNextTileIdx == 5 ? "EXIT STAND UP"
                    : $"TUNNEL Z={z:F1}"));
                CaptureTile(
                    _crouchStrip,
                    new Vector3(-3.02f, 0.84f, p.z - 2.05f),
                    p + new Vector3(0f, 0.46f, 0.25f),
                    $"{tag} C={(_doll.IsCrouching ? 1 : 0)}");
                _crouchNextTileIdx++;
            }

            if (z >= -3.95f)
            {
                if (_crouchExitTime < 0f) _crouchExitTime = _phaseTime;
                if (_phaseTime - _crouchExitTime >= 0.35f)
                {
                    // Capture final stood-up tile if slot 5 wasn't caught post-standup
                    if (_crouchStrip.Tiles.Count < 6)
                    {
                        Vector3 p = _doll.transform.position;
                        CaptureTile(
                            _crouchStrip,
                            new Vector3(-2.60f, 1.18f, p.z - 2.35f),
                            p + new Vector3(0f, 0.72f, 0f),
                            $"STOOD UP C={(_doll.IsCrouching ? 1 : 0)}");
                    }

                    _report.crouchTunnelTraversed = true;
                    _report.crouchStoodUpOnExit = !_doll.IsCrouching;
                    _report.crouchMinFootY = _crouchMinFootY;
                    _phase = Phase.Complete;
                    return;
                }
            }

            if (_phaseTime >= 7.5f)
            {
                _report.crouchTunnelTraversed = z >= -4.2f;
                _report.crouchStoodUpOnExit = !_doll.IsCrouching;
                _report.crouchMinFootY = _crouchMinFootY;
                _phase = Phase.Complete;
            }
        }

        // =====================================================================
        // Finalize Report, Save 5 Filmstrips & Auto-Exit Play Mode
        // =====================================================================
        private static void FinishAndExitPlayMode()
        {
            string reportsDir = Path.Combine(GetProjectRoot(), "QA_Reports");
            Directory.CreateDirectory(reportsDir);

            SaveFilmstrip(_runStrip, reportsDir);
            SaveFilmstrip(_stairsStrip, reportsDir);
            SaveFilmstrip(_ledgeStrip, reportsDir);
            SaveFilmstrip(_pushStrip, reportsDir);
            SaveFilmstrip(_soulStrip, reportsDir);
            SaveFilmstrip(_crouchStrip, reportsDir);

            bool straightIdle = Mathf.Abs(_report.idleSignedMeanChestYawDeg) <= 3.5f
                && Mathf.Abs(_report.idleSignedMeanHipsYawDeg) <= 3.5f
                && _report.idleMaxRollDeg <= 6.5f;
            bool straightWalk = Mathf.Abs(_report.walkSignedMeanChestYawDeg) <= 3.5f
                && Mathf.Abs(_report.walkSignedMeanHipsYawDeg) <= 3.5f
                && _report.walkMaxRollDeg <= 6.5f;
            bool straightRun = Mathf.Abs(_report.runSignedMeanChestYawDeg) <= 3.5f
                && Mathf.Abs(_report.runSignedMeanHipsYawDeg) <= 3.5f
                && _report.runMaxChestYawDeg <= 12.0f
                && _report.runMaxChestRollDeg <= 6.5f;

            AddAssertion(
                "test1_upright_run_and_zero_drift",
                _report.runAvgSpeed >= 4.25f && _report.runAvgSpeed <= 5.05f
                    && _report.runForwardDriftDeg < 1.0f
                    && straightIdle && straightWalk && straightRun
                    && _report.runFallTriggers == 0,
                "Run ~4.65 UU/s, drift < 1.0 deg, Idle/Walk/Run |meanYaw| <= 3.5 deg, Run maxChestYaw <= 12 deg, maxRoll <= 6.5 deg, 0 falls",
                $"avg={_report.runAvgSpeed:F2}, drift={_report.runForwardDriftDeg:F3}deg, " +
                $"Idle(h={_report.idleSignedMeanHipsYawDeg:+0.0;-0.0},c={_report.idleSignedMeanChestYawDeg:+0.0;-0.0},r={_report.idleMaxRollDeg:F1}), " +
                $"Walk(h={_report.walkSignedMeanHipsYawDeg:+0.0;-0.0},c={_report.walkSignedMeanChestYawDeg:+0.0;-0.0},r={_report.walkMaxRollDeg:F1}), " +
                $"Run(h={_report.runSignedMeanHipsYawDeg:+0.0;-0.0},c={_report.runSignedMeanChestYawDeg:+0.0;-0.0},maxC={_report.runMaxChestYawDeg:F1},r={_report.runMaxChestRollDeg:F1}), falls={_report.runFallTriggers}");

            AddAssertion(
                "test2_stairs_zero_fall_triggers",
                _report.stairsFallTriggers == 0 && _report.stairsMaxElevation >= 1.50f && _report.stairsEndElevation <= 0.15f,
                "0 Fall triggers, climbed >=1.50u & descended <=0.15u with ZERO jump",
                $"falls={_report.stairsFallTriggers}, maxY={_report.stairsMaxElevation:F2}, endY={_report.stairsEndElevation:F2}");

            float maxPop = Mathf.Max(_report.ledge140ExitPop, _report.ledge200ExitPop);
            AddAssertion(
                "test3_silky_ledge_climbs",
                _report.ledge140Reached && _report.ledge200Reached && maxPop <= 0.04f,
                "Both 1.40u & 2.00u climbed cleanly with exit pop <= 0.04 UU",
                $"1.4u={_report.ledge140Reached}(pop={_report.ledge140ExitPop:F4}), 2.0u={_report.ledge200Reached}(pop={_report.ledge200ExitPop:F4})");

            AddAssertion(
                "test4_hand_planted_push",
                _report.pushStateEntered && _report.pushBoxDisplacement >= 0.25f,
                "Anim_Push entered & box displaced >= 0.25 UU",
                $"pushEntered={_report.pushStateEntered}, disp={_report.pushBoxDisplacement:F2} UU");

            AddAssertion(
                "test5_doll_soul_blink_and_bored_idle",
                _report.blinkCount >= 1 && _report.minEyeScaleY <= 0.35f && _report.boredIdleCount >= 1,
                "BlinkCount >= 1 (eyeScaleY <= 0.35) & BoredIdle >= 1",
                $"blinks={_report.blinkCount}(minEyeY={_report.minEyeScaleY:F2}), boredIdles={_report.boredIdleCount}({_report.lastBoredIdleClip})");

            AddAssertion(
                "test7_crouch_tunnel_grounded",
                _report.crouchTunnelTraversed && _report.crouchStayedUnderRoof && _report.crouchStoodUpOnExit && _report.crouchMinFootY >= -0.02f,
                "Traversed 1.08u tunnel, stayed crouched under roof, stood on exit, minFootY >= -0.02",
                $"traversed={_report.crouchTunnelTraversed}, underRoof={_report.crouchStayedUnderRoof}, stoodExit={_report.crouchStoodUpOnExit}, minFootY={_report.crouchMinFootY:F4}");

            AddAssertion(
                "playmode_zero_console_errors",
                _report.consoleErrors.Count == 0,
                "0 PlayMode Console errors",
                $"{_report.consoleErrors.Count} error(s)");

            int passed = 0;
            int failed = 0;
            for (int i = 0; i < _report.assertions.Count; i++)
            {
                if (_report.assertions[i].passed) passed++;
                else failed++;
            }

            _report.passedCount = passed;
            _report.failedCount = failed;
            _report.overallPassed = failed == 0 && _report.consoleErrors.Count == 0;

            string reportPath = Path.Combine(reportsDir, "unity_Seamkeep_Playtest_Report.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(_report, prettyPrint: true));

            string msg =
                $"[Seamkeep Autonomous Playtest] {(_report.overallPassed ? "ALL PASS" : "FAIL")} | " +
                $"{passed}/{_report.assertions.Count} passed | " +
                $"Run={_report.runAvgSpeed:F2} UU/s (Drift={_report.runForwardDriftDeg:F3}deg, MeanYaw={_report.runSignedMeanChestYawDeg:+0.0;-0.0}deg, MaxYaw={_report.runMaxChestYawDeg:F1}deg, Roll={_report.runMaxChestRollDeg:F1}deg) | " +
                $"StairsFalls={_report.stairsFallTriggers} | LedgePop={maxPop:F4}u | PushDisp={_report.pushBoxDisplacement:F2}u | " +
                $"Blinks={_report.blinkCount} | CrouchTunnel={_report.crouchTunnelTraversed} (MinFootY={_report.crouchMinFootY:F4}) | " +
                $"Report: {reportPath}";

            if (_report.overallPassed) Debug.Log(msg);
            else Debug.LogError(msg);

            _active = false;
            EditorApplication.isPlaying = false;
        }

        // =====================================================================
        // Helpers: Camera-Relative Virtual Input & Filmstrip Compositing
        // =====================================================================
        private static void SendVirtualMove(Vector3 desiredWorldDir, bool sprint, bool jumpPress = false, bool jumpHold = false)
        {
            Vector2 stick = WorldDirToCameraMoveInput(_camRig, _doll.CameraTransform, desiredWorldDir);
            _input.SetVirtualInput(new SeamInputReader.VirtualInputState
            {
                Move = stick,
                SprintHeld = sprint,
                JumpPressedThisFrame = jumpPress,
                JumpHeld = jumpHold
            });
        }

        private static Vector2 WorldDirToCameraMoveInput(SeamCameraRigController camRig, Transform cam, Vector3 desiredWorldDir)
        {
            desiredWorldDir.y = 0f;
            if (desiredWorldDir.sqrMagnitude < 1e-5f) return Vector2.zero;
            desiredWorldDir.Normalize();

            Vector3 fwd;
            Vector3 right;
            if (camRig != null)
            {
                fwd = camRig.ParallelForward;
                right = camRig.ParallelRight;
            }
            else if (cam != null)
            {
                fwd = cam.forward;
                fwd.y = 0f;
                fwd = fwd.sqrMagnitude < 1e-5f ? Vector3.forward : fwd.normalized;
                right = cam.right;
                right.y = 0f;
                right.Normalize();
            }
            else
            {
                return new Vector2(desiredWorldDir.x, desiredWorldDir.z);
            }

            Vector2 stick = new Vector2(Vector3.Dot(desiredWorldDir, right), Vector3.Dot(desiredWorldDir, fwd));
            return stick.sqrMagnitude > 1e-5f ? stick.normalized : Vector2.zero;
        }

        private static void CreateCaptureCamera()
        {
            GameObject camGo = new GameObject("__Seamkeep_PlaytestCam");
            camGo.hideFlags = HideFlags.DontSave;

            _captureCam = camGo.AddComponent<Camera>();
            _captureCam.enabled = false; // Manual Render() only so it never interferes with Game View
            _captureCam.cameraType = CameraType.Game;
            _captureCam.clearFlags = CameraClearFlags.SolidColor;
            _captureCam.backgroundColor = new Color(0.89f, 0.91f, 0.94f, 1f);
            _captureCam.cullingMask = ~0;
            _captureCam.fieldOfView = 42f;
            _captureCam.nearClipPlane = 0.08f;
            _captureCam.farClipPlane = 200f;
            _captureCam.allowHDR = true;
            _captureCam.allowMSAA = false;

            UniversalAdditionalCameraData camData = _captureCam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            _captureRt = new RenderTexture(TileWidth, TileHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _captureRt.Create();
            _captureTex = new Texture2D(TileWidth, TileHeight, TextureFormat.RGBA32, mipChain: false, linear: false);
        }

        private static void CaptureTile(FilmstripBuffer strip, Vector3 camPos, Vector3 lookTarget, string label)
        {
            if (strip == null || strip.Tiles.Count >= StripCols * StripRows || _captureCam == null || _captureRt == null)
            {
                return;
            }

            RenderTexture prevActive = RenderTexture.active;
            try
            {
                _captureCam.transform.position = camPos;
                _captureCam.transform.LookAt(lookTarget, Vector3.up);
                _captureCam.targetTexture = _captureRt;
                _captureCam.Render();

                RenderTexture.active = _captureRt;
                _captureTex.ReadPixels(new Rect(0, 0, TileWidth, TileHeight), 0, 0);
                _captureTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                _captureCam.targetTexture = null;

                strip.Tiles.Add(_captureTex.GetPixels32());
                strip.Labels.Add(label);
            }
            finally
            {
                RenderTexture.active = prevActive;
            }
        }

        private static void SaveFilmstrip(FilmstripBuffer strip, string reportsDir)
        {
            if (strip == null || strip.Tiles.Count == 0)
            {
                return;
            }

            Texture2D outTex = new Texture2D(StripWidth, StripHeight, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                Color32[] canvas = new Color32[StripWidth * StripHeight];
                Color32 bg = new Color32(24, 23, 22, 255);
                for (int i = 0; i < canvas.Length; i++) canvas[i] = bg;

                for (int idx = 0; idx < strip.Tiles.Count && idx < StripCols * StripRows; idx++)
                {
                    int row = idx / StripCols; // 0 = top row, 1 = bottom row
                    int col = idx % StripCols;
                    int dstX0 = col * TileWidth;
                    int dstY0 = (StripRows - 1 - row) * TileHeight; // Unity Texture2D is bottom-up

                    Color32[] src = strip.Tiles[idx];
                    for (int y = 0; y < TileHeight; y++)
                    {
                        int dstRowStart = (dstY0 + y) * StripWidth + dstX0;
                        int srcRowStart = y * TileWidth;
                        Array.Copy(src, srcRowStart, canvas, dstRowStart, TileWidth);
                    }

                    // Draw crisp dark divider lines & readable top-left badge
                    DrawLabelBadge(canvas, StripWidth, StripHeight, dstX0 + 10, (row * TileHeight) + 10, strip.Labels[idx]);
                }

                // Crisp 2px grid borders between tiles
                Color32 divider = new Color32(18, 17, 16, 255);
                for (int x = 0; x < StripWidth; x++)
                {
                    canvas[TileHeight * StripWidth + x] = divider;
                    canvas[(TileHeight - 1) * StripWidth + x] = divider;
                }
                for (int c = 1; c < StripCols; c++)
                {
                    int bx = c * TileWidth;
                    for (int y = 0; y < StripHeight; y++)
                    {
                        canvas[y * StripWidth + bx] = divider;
                        canvas[y * StripWidth + bx - 1] = divider;
                    }
                }

                outTex.SetPixels32(canvas);
                outTex.Apply(false, false);

                string fullPath = Path.Combine(reportsDir, strip.FileName);
                File.WriteAllBytes(fullPath, outTex.EncodeToPNG());
                _report.filmstrips.Add(fullPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(outTex);
            }
        }

        private static string ShortClipTag(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return "NONE";
            if (clipName.Contains("BoredA")) return "SHAKEOFF";
            if (clipName.Contains("BoredB")) return "GREETING";
            if (clipName.Contains("Beanie")) return "BEANIE";
            if (clipName.Contains("Look")) return "LOOK";
            return clipName;
        }

        private static void AddAssertion(string id, bool passed, string expected, string actual)
        {
            _report.assertions.Add(new PlaytestAssertion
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

        // Minimal 5x7 uppercase bitmap font for crisp tile badges on filmstrips
        private static readonly Dictionary<char, string[]> Font5x7 = new Dictionary<char, string[]>
        {
            ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['B'] = new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
            ['C'] = new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" },
            ['D'] = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
            ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
            ['F'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
            ['G'] = new[] { "01111", "10000", "10000", "10111", "10001", "10001", "01110" },
            ['H'] = new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['I'] = new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" },
            ['K'] = new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
            ['L'] = new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
            ['M'] = new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" },
            ['N'] = new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
            ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['P'] = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
            ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
            ['S'] = new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" },
            ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
            ['U'] = new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['V'] = new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" },
            ['W'] = new[] { "10001", "10001", "10001", "10101", "10101", "11011", "10001" },
            ['X'] = new[] { "10001", "10001", "01010", "00100", "01010", "10001", "10001" },
            ['Y'] = new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" },
            ['Z'] = new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" },
            ['0'] = new[] { "01110", "10011", "10101", "10101", "11001", "10001", "01110" },
            ['1'] = new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" },
            ['2'] = new[] { "01110", "10001", "00001", "00110", "01000", "10000", "11111" },
            ['3'] = new[] { "11110", "00001", "00001", "01110", "00001", "00001", "11110" },
            ['4'] = new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" },
            ['5'] = new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" },
            ['6'] = new[] { "01110", "10000", "11110", "10001", "10001", "10001", "01110" },
            ['7'] = new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" },
            ['8'] = new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" },
            ['9'] = new[] { "01110", "10001", "10001", "01111", "00001", "00001", "01110" },
            [' '] = new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" },
            ['.'] = new[] { "00000", "00000", "00000", "00000", "00000", "01100", "01100" },
            ['='] = new[] { "00000", "00000", "11111", "00000", "11111", "00000", "00000" },
            ['-'] = new[] { "00000", "00000", "00000", "11111", "00000", "00000", "00000" },
            ['%'] = new[] { "11001", "11010", "00100", "01000", "10110", "00110", "00000" },
            ['('] = new[] { "00010", "00100", "01000", "01000", "01000", "00100", "00010" },
            [')'] = new[] { "01000", "00100", "00010", "00010", "00010", "00100", "01000" },
        };

        private static void DrawLabelBadge(Color32[] canvas, int w, int h, int x0, int yTop0, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            string up = text.ToUpperInvariant();
            const int scale = 2;
            const int pad = 6;
            const int charW = 6 * scale;
            const int charH = 7 * scale;
            int boxW = up.Length * charW - scale + pad * 2;
            int boxH = charH + pad * 2;

            for (int dy = 0; dy < boxH; dy++)
            {
                int pyTop = yTop0 + dy;
                if (pyTop < 0 || pyTop >= h) continue;
                int rowIdx = (h - 1 - pyTop) * w;
                for (int dx = 0; dx < boxW; dx++)
                {
                    int px = x0 + dx;
                    if (px < 0 || px >= w) continue;
                    Color32 old = canvas[rowIdx + px];
                    canvas[rowIdx + px] = new Color32(
                        (byte)((old.r * 2 + 16 * 8) / 10),
                        (byte)((old.g * 2 + 16 * 8) / 10),
                        (byte)((old.b * 2 + 18 * 8) / 10),
                        255);
                }
            }

            Color32 fg = new Color32(248, 244, 232, 255);
            int cx = x0 + pad;
            int cy = yTop0 + pad;
            for (int c = 0; c < up.Length; c++)
            {
                if (!Font5x7.TryGetValue(up[c], out string[] glyph)) glyph = Font5x7[' '];
                for (int r = 0; r < 7; r++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        if (glyph[r][col] != '1') continue;
                        for (int sy = 0; sy < scale; sy++)
                        {
                            int pyTop = cy + r * scale + sy;
                            if (pyTop < 0 || pyTop >= h) continue;
                            int rowIdx = (h - 1 - pyTop) * w;
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int px = cx + col * scale + sx;
                                if (px >= 0 && px < w) canvas[rowIdx + px] = fg;
                            }
                        }
                    }
                }

                cx += charW;
            }
        }
    }
}
