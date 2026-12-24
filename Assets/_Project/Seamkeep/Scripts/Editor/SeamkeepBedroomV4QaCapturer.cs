using System;
using System.IO;
using Seamkeep.Core;
using Seamkeep.Player;
using Seamkeep.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Seamkeep.Editor
{
    /// <summary>
    /// SEAMKEEP Phase 4B-2.5b — Live PlayMode 9-Shot Visual Critique Capturer for Bedroom Hub v4.
    /// Captures all 9 requested renders under QA_Reports/phase4b25b_v4_*.png:
    ///   1. overview_se.png
    ///   2. overview_nw.png
    ///   3. doll_pov.png
    ///   4. window_vista.png
    ///   5. underbed_fort.png
    ///   6. desk_closeup.png
    ///   7. material_ssao.png
    ///   8. moods_4up.png (F5 Morning / F6 Evening / F7 Night / F8 Rain side-by-side)
    ///   9. contacts_strip.png (Push Hands | LedgeClimb Side | Under-Bed Crouch)
    /// </summary>
    [InitializeOnLoad]
    public static class SeamkeepBedroomV4QaCapturer
    {
        public const string MenuPath = "Tools/Seamkeep/Phase 4B-2.5b - Capture Bedroom v4 9-Shot Visual QA";
        private const string PrefPending = "Seamkeep_V4Shots_Pending";
        private const int ShotW = 1280;
        private const int ShotH = 720;

        private static bool _active;
        private static int _step;
        private static float _timer;
        private static Camera _capCam;
        private static SeamkeepAtmosphereController _atmo;
        private static SeamkeepRoomLife _roomLife;
        private static SeamDollController _doll;
        private static SeamInputReader _input;
        private static PushableProp _pushProp;
        private static Animator _animator;
        private static Transform _leftHand;
        private static Transform _rightHand;
        private static Color32[][] _moodTiles;
        private static Color32[][] _contactTiles;
        private static bool _ledgeJumpSent;

        static SeamkeepBedroomV4QaCapturer()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem(MenuPath, false, 26)]
        public static void RunVisualQaCapture()
        {
            if (!EditorApplication.isPlaying)
            {
                if (EditorSceneManager.GetActiveScene().path != SeamkeepBedroomV4Builder.ScenePath)
                {
                    EditorSceneManager.OpenScene(SeamkeepBedroomV4Builder.ScenePath, OpenSceneMode.Single);
                }

                EditorPrefs.SetInt(PrefPending, 1);
                EditorApplication.isPlaying = true;
            }
            else
            {
                BeginCaptureInPlayMode();
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (EditorPrefs.GetInt(PrefPending, 0) == 1)
                {
                    EditorPrefs.DeleteKey(PrefPending);
                    BeginCaptureInPlayMode();
                }
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                Cleanup();
            }
        }

        private static void BeginCaptureInPlayMode()
        {
            _atmo = UnityEngine.Object.FindFirstObjectByType<SeamkeepAtmosphereController>();
            _roomLife = UnityEngine.Object.FindFirstObjectByType<SeamkeepRoomLife>();
            _doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
            _input = UnityEngine.Object.FindFirstObjectByType<SeamInputReader>();
            _pushProp = UnityEngine.Object.FindFirstObjectByType<PushableProp>();
            _animator = _doll != null ? _doll.GetComponentInChildren<Animator>() : null;
            if (_animator != null && _animator.isHuman)
            {
                _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            }

            GameObject camGo = new GameObject("__Seamkeep_V4QaCam");
            camGo.hideFlags = HideFlags.DontSave;
            _capCam = camGo.AddComponent<Camera>();
            _capCam.enabled = false;
            _capCam.cameraType = CameraType.Game;
            _capCam.clearFlags = CameraClearFlags.SolidColor;
            _capCam.cullingMask = ~0;
            _capCam.nearClipPlane = 0.08f;
            _capCam.farClipPlane = 240f;
            _capCam.allowHDR = true;
            _capCam.allowMSAA = false;

            UniversalAdditionalCameraData camData = _capCam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            _moodTiles = new Color32[4][];
            _contactTiles = new Color32[3][];
            _step = 0;
            _timer = 0f;
            _ledgeJumpSent = false;
            _active = true;
            if (_input != null) _input.SetVirtualInputEnabled(true);
            Application.runInBackground = true;
            EditorApplication.update += Tick;
            Debug.Log("[BedroomV4 Visual QA] Started live PlayMode 9-shot capture...");
        }

        private static void Cleanup()
        {
            _active = false;
            EditorApplication.update -= Tick;
            if (_input != null) _input.SetVirtualInputEnabled(false);
            if (_capCam != null)
            {
                UnityEngine.Object.DestroyImmediate(_capCam.gameObject);
                _capCam = null;
            }
        }

        private static void SnapMood(SeamkeepMoodKind kind)
        {
            if (_atmo != null) _atmo.SetMood(kind, immediate: true);
            if (_roomLife != null) _roomLife.ApplyMoodVisualsImmediate(kind);
        }

        private static void Tick()
        {
            if (!_active || !EditorApplication.isPlaying) return;
            _timer += Mathf.Min(Time.deltaTime, 0.05f);

            string qaDir = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "QA_Reports");
            Directory.CreateDirectory(qaDir);

            // Step 0: Warmup 0.35s so Animator settles into Idle & Evening mood + sunbeams/dust motes are active
            if (_step == 0)
            {
                if (_timer < 0.35f) return;
                SnapMood(SeamkeepMoodKind.Evening);
                _step = 1;
                _timer = 0f;
                return;
            }

            // Step 1: Capture 7 core Evening shots
            if (_step == 1)
            {
                if (_timer < 0.08f) return;

                // 1. overview_se.png (SE -> NW wide diorama showing City Road rug, Bed/Fort, posters, bunting, North window!)
                SaveShot(new Vector3(18.5f, 19.2f, -23.4f), new Vector3(-6.2f, 4.4f, 4.8f), 58f,
                    Path.Combine(qaDir, "phase4b25b_v4_overview_se.png"));

                // 2. overview_nw.png (NW -> SE framed cleanly below pennant bunting showing Desk, Mecha poster, Bookshelf+Duck, Wardrobe+SidequestPocket, Door!)
                SaveShot(new Vector3(-23.2f, 15.6f, 19.4f), new Vector3(8.8f, 4.6f, -5.8f), 58f,
                    Path.Combine(qaDir, "phase4b25b_v4_overview_nw.png"));

                // 3. doll_pov.png (10x behind-the-doll facing City Road-Map rug & desk!)
                Vector3 dp = _doll != null ? _doll.transform.position : new Vector3(-2.4f, 0.03f, -10.8f);
                SaveShot(new Vector3(dp.x - 1.15f, dp.y + 1.50f, dp.z - 2.90f), new Vector3(dp.x + 2.8f, dp.y + 1.35f, dp.z + 7.4f), 50f,
                    Path.Combine(qaDir, "phase4b25b_v4_doll_pov.png"));

                // 4. window_vista.png (Looking OUT North twin-bay window past cushion/binoculars to Ghibli rooftops, power lines & swaying tree!)
                SaveShot(new Vector3(-3.0f, 10.6f, 15.8f), new Vector3(-3.0f, 11.4f, 44.0f), 54f,
                    Path.Combine(qaDir, "phase4b25b_v4_window_vista.png"));

                // 5. underbed_fort.png (Looking right into "MARKAS RAHASIA" Under-Bed Fort showing un-mirrored sign, open arch, fairy lights, cushion & slipper!)
                SaveShot(new Vector3(-13.8f, 1.12f, -4.4f), new Vector3(-18.5f, 0.92f, 5.8f), 54f,
                    Path.Combine(qaDir, "phase4b25b_v4_underbed_fort.png"));

                // 6. desk_closeup.png (Boy desk: CC0 lamp/stationery/succulent, cutting mat, sketchbook, BARANG KEREN tray, mug, dimmed tablet!)
                SaveShot(new Vector3(14.2f, 9.6f, 3.6f), new Vector3(24.0f, 5.3f, 7.6f), 48f,
                    Path.Combine(qaDir, "phase4b25b_v4_desk_closeup.png"));

                // 7. material_ssao.png (Macro contact weight & roughness contrast: City Road-Map rug lip, PushBlock, oak planks & comic!)
                SaveShot(new Vector3(-1.4f, 2.40f, -16.8f), new Vector3(2.0f, 0.42f, -12.4f), 44f,
                    Path.Combine(qaDir, "phase4b25b_v4_material_ssao.png"));

                SnapMood(SeamkeepMoodKind.Morning);
                _step = 2;
                _timer = 0f;
                return;
            }

            // Steps 2..5: Capture 4-Mood Side-by-Side Comparison (F5 Morning, F6 Evening, F7 Night, F8 Rain)
            Vector3 moodCamPos = new Vector3(17.2f, 12.4f, -18.2f);
            Vector3 moodLookTarget = new Vector3(-5.2f, 6.2f, 11.5f);

            if (_step == 2 && _timer >= 0.14f)
            {
                _moodTiles[0] = CapturePixels(moodCamPos, moodLookTarget, 56f, 640, 360);
                SnapMood(SeamkeepMoodKind.Evening);
                _step = 3;
                _timer = 0f;
                return;
            }
            if (_step == 3 && _timer >= 0.14f)
            {
                _moodTiles[1] = CapturePixels(moodCamPos, moodLookTarget, 56f, 640, 360);
                SnapMood(SeamkeepMoodKind.Night);
                _step = 4;
                _timer = 0f;
                return;
            }
            if (_step == 4 && _timer >= 0.14f)
            {
                _moodTiles[2] = CapturePixels(moodCamPos, moodLookTarget, 56f, 640, 360);
                SnapMood(SeamkeepMoodKind.Rain);
                _step = 5;
                _timer = 0f;
                return;
            }
            if (_step == 5 && _timer >= 0.48f)
            {
                _moodTiles[3] = CapturePixels(moodCamPos, moodLookTarget, 56f, 640, 360);
                Write2x2GridPng(_moodTiles, 640, 360, Path.Combine(qaDir, "phase4b25b_v4_moods_4up.png"));

                // Restore Evening & prepare Contact Strip Panel 0: Push Hands across City Road Rug lip!
                SnapMood(SeamkeepMoodKind.Evening);
                if (_doll != null && _pushProp != null)
                {
                    Rigidbody rb = _pushProp.GetComponent<Rigidbody>();
                    if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                    _pushProp.transform.SetPositionAndRotation(new Vector3(1.5f, 0.0f, -14.1f), Quaternion.identity);
                    Physics.SyncTransforms();
                    _doll.TeleportTo(new Vector3(1.5f, 0.03f, -15.55f), Quaternion.identity);
                    if (_doll.CameraRig != null) _doll.CameraRig.SetOrbitalYaw(0f);
                }
                _step = 6;
                _timer = 0f;
                return;
            }

            // Step 6: Panel 0 — Push Hands Close-Up
            if (_step == 6)
            {
                if (_input != null) _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up });
                if (_doll != null && _doll.IsPushing && !_doll.IsPushBracing && _doll.PushDriveFactor >= 0.85f && _timer >= 0.80f)
                {
                    Vector3 dp = _doll.transform.position;
                    Vector3 mid = (_leftHand != null && _rightHand != null)
                        ? (_leftHand.position + _rightHand.position) * 0.5f
                        : dp + Vector3.up * 0.65f + _doll.transform.forward * 0.42f;
                    Vector3 cPos = mid + _doll.transform.right * 1.10f + Vector3.up * 0.22f - _doll.transform.forward * 0.35f;
                    _contactTiles[0] = CapturePixels(cPos, mid, 38f, 480, 480);

                    // Prepare Panel 1: LedgeClimb Side (BookStack Step 4 -> Nightstand!)
                    _doll.TeleportTo(new Vector3(-10.4f, 1.43f, -5.05f), Quaternion.identity);
                    if (_doll.CameraRig != null) _doll.CameraRig.SetOrbitalYaw(0f);
                    _ledgeJumpSent = false;
                    _step = 7;
                    _timer = 0f;
                    return;
                }
                if (_timer >= 2.2f)
                {
                    _doll?.TeleportTo(new Vector3(-10.4f, 1.43f, -5.05f), Quaternion.identity);
                    _ledgeJumpSent = false;
                    _step = 7;
                    _timer = 0f;
                }
                return;
            }

            // Step 7: Panel 1 — LedgeClimb Side Contact
            if (_step == 7)
            {
                bool jp = false;
                if (!_ledgeJumpSent && _doll != null && _doll.transform.position.z >= -4.60f)
                {
                    _ledgeJumpSent = true;
                    jp = true;
                }
                if (_input != null) _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, JumpPressedThisFrame = jp, JumpHeld = jp });

                if (_doll != null && _doll.State == SeamLocomotionState.LedgeClimbing && !_doll.IsInLedgeApproach && _doll.LedgeClimbNormalizedTime >= 0.30f)
                {
                    Vector3 edge = _doll.LedgeEdgeCenter;
                    Vector3 sideRight = Vector3.Cross(Vector3.up, _doll.LedgeWallInward).normalized;
                    Vector3 focus = edge + Vector3.up * -0.06f + _doll.LedgeWallInward * 0.06f;
                    Vector3 cPos = focus + sideRight * 2.05f + _doll.LedgeWallNormal * 0.22f + Vector3.up * 0.14f;
                    _contactTiles[1] = CapturePixels(cPos, focus, 42f, 480, 480);

                    // Prepare Panel 2: Under-Bed Crouch inside MARKAS RAHASIA!
                    if (_input != null) _input.SetVirtualInput(default);
                    CharacterController cc = _doll.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = true;
                    _doll.TeleportTo(new Vector3(-18.5f, 0.03f, 2.2f), Quaternion.identity);
                    if (_doll.CameraRig != null) _doll.CameraRig.SetOrbitalYaw(0f);
                    _step = 8;
                    _timer = 0f;
                    return;
                }
                if (_timer >= 2.6f)
                {
                    if (_input != null) _input.SetVirtualInput(default);
                    CharacterController cc = _doll != null ? _doll.GetComponent<CharacterController>() : null;
                    if (cc != null) cc.enabled = true;
                    _doll?.TeleportTo(new Vector3(-18.5f, 0.03f, 2.2f), Quaternion.identity);
                    _step = 8;
                    _timer = 0f;
                }
                return;
            }

            // Step 8: Panel 2 — Under-Bed Crouch inside Fort
            if (_step == 8)
            {
                if (_input != null) _input.SetVirtualInput(new SeamInputReader.VirtualInputState { Move = Vector2.up, CrouchHeld = true });
                if (_doll != null && _doll.IsCrouching && _timer >= 0.55f)
                {
                    Vector3 dp = _doll.transform.position;
                    Vector3 target = new Vector3(dp.x, _doll.CurrentFeetY + 0.50f, dp.z + 0.15f);
                    Vector3 cPos = new Vector3(dp.x + 1.05f, _doll.CurrentFeetY + 0.65f, dp.z - 1.55f);
                    _contactTiles[2] = CapturePixels(cPos, target, 42f, 480, 480);

                    WriteHorizontalStrip(_contactTiles, 480, 480, Path.Combine(qaDir, "phase4b25b_v4_contacts_strip.png"));
                    Debug.Log("[BedroomV4 Visual QA] Captured ALL 9 live PlayMode renders cleanly!");
                    _active = false;
                    EditorApplication.isPlaying = false;
                    return;
                }
                if (_timer >= 2.2f)
                {
                    WriteHorizontalStrip(_contactTiles, 480, 480, Path.Combine(qaDir, "phase4b25b_v4_contacts_strip.png"));
                    _active = false;
                    EditorApplication.isPlaying = false;
                }
            }
        }

        private static void SaveShot(Vector3 camPos, Vector3 lookTarget, float fov, string path)
        {
            Color32[] pixels = CapturePixels(camPos, lookTarget, fov, ShotW, ShotH);
            if (pixels == null) return;
            Texture2D tex = new Texture2D(ShotW, ShotH, TextureFormat.RGBA32, false, false);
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

        private static Color32[] CapturePixels(Vector3 camPos, Vector3 lookTarget, float fov, int w, int h)
        {
            if (_capCam == null) return null;
            if (Camera.main != null) _capCam.backgroundColor = Camera.main.backgroundColor;

            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture prev = RenderTexture.active;
            try
            {
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                _capCam.fieldOfView = fov;
                _capCam.transform.position = camPos;
                _capCam.transform.LookAt(lookTarget, Vector3.up);
                _capCam.targetTexture = rt;
                _capCam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false, false);
                _capCam.targetTexture = null;
                return tex.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            }
        }

        private static void Write2x2GridPng(Color32[][] tiles, int tw, int th, string outPath)
        {
            Texture2D grid = new Texture2D(tw * 2, th * 2, TextureFormat.RGBA32, false, false);
            try
            {
                if (tiles[0] != null) grid.SetPixels32(0, th, tw, th, tiles[0]);
                if (tiles[1] != null) grid.SetPixels32(tw, th, tw, th, tiles[1]);
                if (tiles[2] != null) grid.SetPixels32(0, 0, tw, th, tiles[2]);
                if (tiles[3] != null) grid.SetPixels32(tw, 0, tw, th, tiles[3]);

                Color32 div = new Color32(24, 22, 20, 255);
                for (int x = 0; x < tw * 2; x++) { grid.SetPixel(x, th - 1, div); grid.SetPixel(x, th, div); }
                for (int y = 0; y < th * 2; y++) { grid.SetPixel(tw - 1, y, div); grid.SetPixel(tw, y, div); }

                grid.Apply(false, false);
                File.WriteAllBytes(outPath, grid.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(grid);
            }
        }

        private static void WriteHorizontalStrip(Color32[][] tiles, int tw, int th, string outPath)
        {
            int count = 0;
            for (int i = 0; i < tiles.Length; i++) if (tiles[i] != null) count++;
            if (count == 0) return;

            Texture2D strip = new Texture2D(tw * count, th, TextureFormat.RGBA32, false, false);
            try
            {
                int idx = 0;
                for (int i = 0; i < tiles.Length; i++)
                {
                    if (tiles[i] != null)
                    {
                        strip.SetPixels32(idx * tw, 0, tw, th, tiles[i]);
                        idx++;
                    }
                }
                Color32 div = new Color32(24, 22, 20, 255);
                for (int d = 1; d < count; d++)
                {
                    int x = d * tw;
                    for (int y = 0; y < th; y++)
                    {
                        strip.SetPixel(x - 1, y, div);
                        strip.SetPixel(x, y, div);
                    }
                }
                strip.Apply(false, false);
                File.WriteAllBytes(outPath, strip.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(strip);
            }
        }
    }
}
