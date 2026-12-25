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
    /// SEAMKEEP Phase 4B-2.6 — Live PlayMode 6-Shot Visual Critique Capturer for 38x42 Bedroom Hub v4.
    /// Captures all 6 requested renders under QA_Reports/phase4b26_*.png:
    ///   1. phase4b26_overview_wide.png
    ///   2. phase4b26_doll_pov_rug.png
    ///   3. phase4b26_bed_climb_route.png
    ///   4. phase4b26_desk_window_vista.png
    ///   5. phase4b26_east_storage_pocket.png
    ///   6. phase4b26_moods_4up.png (F5 Morning default / F6 Evening / F7 Night / F8 Rain)
    /// </summary>
    [InitializeOnLoad]
    public static class SeamkeepBedroomV4QaCapturer
    {
        public const string MenuPath = "Tools/Seamkeep/Phase 4B-2.6 - Capture Bedroom v4 6-Shot Visual QA";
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
        private static Color32[][] _moodTiles;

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
            _step = 0;
            _timer = 0f;
            _active = true;
            if (_input != null) _input.SetVirtualInputEnabled(true);
            Application.runInBackground = true;
            EditorApplication.update += Tick;
            Debug.Log("[BedroomV4 Visual QA] Started live PlayMode 6-shot capture (Phase 4B-2.6)...");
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

            // Step 0: Warmup 0.35s in Default Bright Sunny Morning (F5)
            if (_step == 0)
            {
                if (_timer < 0.35f) return;
                SnapMood(SeamkeepMoodKind.Morning);
                _step = 1;
                _timer = 0f;
                return;
            }

            // Step 1: Capture 5 core Bright Sunny Morning shots
            if (_step == 1)
            {
                if (_timer < 0.08f) return;

                // 1. overview_wide.png (Unobstructed SE door corner -> NW full 38x42 ergonomic layout, bright walls & honey-oak floor!)
                SaveShot(new Vector3(+9.8f, 13.8f, -19.2f), new Vector3(-2.4f, 4.2f, +4.0f), 62f,
                    Path.Combine(qaDir, "phase4b26_overview_wide.png"));

                // 2. doll_pov_rug.png (Live Main Camera behind doll on City Road Rug — bright readable doll, sharp wood/rug, zero Y=1.53 float!)
                Vector3 dp = _doll != null ? _doll.transform.position : new Vector3(1.2f, 0.03f, -6.2f);
                SaveShot(new Vector3(dp.x - 0.55f, dp.y + 1.55f, dp.z - 3.30f), new Vector3(dp.x + 0.5f, dp.y + 1.25f, dp.z + 5.5f), 50f,
                    Path.Combine(qaDir, "phase4b26_doll_pov_rug.png"));

                // 3. bed_climb_route.png (Showing Stool 1.90 -> Nightstand 2.85 -> Bed 4.30 + clean MARKAS RAHASIA under-bed entry, ZERO ramps/stairs!)
                SaveShot(new Vector3(-2.8f, 4.8f, -17.8f), new Vector3(-13.8f, 2.3f, -8.5f), 54f,
                    Path.Combine(qaDir, "phase4b26_bed_climb_route.png"));

                // 4. desk_window_vista.png (Desk bathed in natural North window light + Ghibli outside vista + organic Box->Chair->Desk->Sill route!)
                SaveShot(new Vector3(-1.5f, 7.6f, +4.5f), new Vector3(+4.2f, 6.2f, +21.0f), 56f,
                    Path.Combine(qaDir, "phase4b26_desk_window_vista.png"));

                // 5. east_storage_pocket.png (Wardrobe, Bookshelf+Duck, AirVent, Heavy Toy Chest & clean SidequestPocket_BrokenToy!)
                SaveShot(new Vector3(+1.2f, 8.2f, -11.5f), new Vector3(+16.2f, 5.2f, -1.5f), 58f,
                    Path.Combine(qaDir, "phase4b26_east_storage_pocket.png"));

                // Prepare 4-up moods (F5 Morning, F6 Evening, F7 Night, F8 Rain)
                SnapMood(SeamkeepMoodKind.Morning);
                _step = 2;
                _timer = 0f;
                return;
            }

            Vector3 moodCamPos = new Vector3(+9.8f, 13.6f, -19.0f);
            Vector3 moodLookTarget = new Vector3(-2.4f, 4.4f, +4.2f);

            if (_step == 2 && _timer >= 0.14f)
            {
                _moodTiles[0] = CapturePixels(moodCamPos, moodLookTarget, 58f, 640, 360);
                SnapMood(SeamkeepMoodKind.Evening);
                _step = 3;
                _timer = 0f;
                return;
            }
            if (_step == 3 && _timer >= 0.14f)
            {
                _moodTiles[1] = CapturePixels(moodCamPos, moodLookTarget, 58f, 640, 360);
                SnapMood(SeamkeepMoodKind.Night);
                _step = 4;
                _timer = 0f;
                return;
            }
            if (_step == 4 && _timer >= 0.14f)
            {
                _moodTiles[2] = CapturePixels(moodCamPos, moodLookTarget, 58f, 640, 360);
                SnapMood(SeamkeepMoodKind.Rain);
                _step = 5;
                _timer = 0f;
                return;
            }
            if (_step == 5 && _timer >= 0.45f)
            {
                _moodTiles[3] = CapturePixels(moodCamPos, moodLookTarget, 58f, 640, 360);
                Write2x2GridPng(_moodTiles, 640, 360, Path.Combine(qaDir, "phase4b26_moods_4up.png"));
                SnapMood(SeamkeepMoodKind.Morning);
                Debug.Log("[BedroomV4 Visual QA] Captured ALL 6 live PlayMode renders (QA_Reports/phase4b26_*.png)!");
                _active = false;
                EditorApplication.isPlaying = false;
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
    }
}
