using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Display frame-rate synchronization mode for SEAMKEEP.
    /// Default MatchMonitor dynamically adapts to 60 Hz, 120 Hz, 144 Hz+ panels
    /// while preserving 60 FPS as the minimum worst-case RTX 2050 4 GB floor.
    /// </summary>
    public enum SeamkeepFrameRateMode
    {
        MatchMonitor = 0,
        Cap60 = 1,
        Cap120 = 2,
        Cap144 = 3,
        Unlimited = 4
    }

    /// <summary>
    /// Minimal ScriptableObject asset (Phase 5/10 Options UI hook) + 0 B/frame GC runtime
    /// initializer that automatically applies dynamic monitor-matched Hz-sync at PlayMode startup.
    /// </summary>
    [CreateAssetMenu(fileName = "SeamkeepFrameRateConfig", menuName = "Seamkeep/Frame Rate Config")]
    public sealed class SeamkeepFrameRateConfig : ScriptableObject
    {
        public const string ResourcesAssetPath = "SeamkeepFrameRateConfig_Default";

        [Header("Display Frame-Rate Policy")]
        [Tooltip("MatchMonitor (default) uses VSync=1, targetFrameRate=-1 so 144 Hz panels run smoothly at 144 FPS.")]
        [SerializeField] private SeamkeepFrameRateMode defaultMode = SeamkeepFrameRateMode.MatchMonitor;

        [Tooltip("Optional subtle camera motion blur toggle (intensity 0.06-0.12 when enabled; depth comes primarily from SSAO + Baked Mixed GI + Probes).")]
        [SerializeField] private bool enableSubtleMotionBlur = false;

        [Range(0.06f, 0.12f)]
        [SerializeField] private float subtleMotionBlurIntensity = 0.08f;

        private static SeamkeepFrameRateMode _activeMode = SeamkeepFrameRateMode.MatchMonitor;
        private static bool _enableSubtleMotionBlur;
        private static float _subtleMotionBlurIntensity = 0.08f;
        private static bool _initialized;

        public SeamkeepFrameRateMode DefaultMode => defaultMode;
        public bool EnableSubtleMotionBlur => enableSubtleMotionBlur;
        public float SubtleMotionBlurIntensity => subtleMotionBlurIntensity;

        public static SeamkeepFrameRateMode ActiveMode => _activeMode;
        public static bool SubtleMotionBlurEnabled => _enableSubtleMotionBlur;
        public static float SubtleMotionBlurStrength => _subtleMotionBlurIntensity;
        public static bool IsInitialized => _initialized;

        /// <summary>Current display refresh rate in Hz (0 B GC readout via RefreshRate ratio).</summary>
        public static double MonitorRefreshRateHz => Screen.currentResolution.refreshRateRatio.value;

        /// <summary>
        /// Loads SeamkeepFrameRateConfig_Default from Resources and applies dynamic Hz-sync.
        /// Invoked deterministically by SeamGameBootstrap before the first scene loads.
        /// </summary>
        public static void InitializeFromResources()
        {
            SeamkeepFrameRateConfig asset = Resources.Load<SeamkeepFrameRateConfig>(ResourcesAssetPath);
            if (asset != null)
            {
                Apply(asset);
            }
            else
            {
                ApplyMode(SeamkeepFrameRateMode.MatchMonitor);
                _enableSubtleMotionBlur = false;
                _subtleMotionBlurIntensity = 0.08f;
            }

            _initialized = true;
        }

        public static void Apply(SeamkeepFrameRateConfig config)
        {
            if (config == null)
            {
                ApplyMode(SeamkeepFrameRateMode.MatchMonitor);
                return;
            }

            ApplyMode(config.defaultMode);
            _enableSubtleMotionBlur = config.enableSubtleMotionBlur;
            _subtleMotionBlurIntensity = Mathf.Clamp(config.subtleMotionBlurIntensity, 0.06f, 0.12f);
            _initialized = true;
        }

        /// <summary>
        /// Applies the requested frame-rate synchronization mode with 0 B GC allocation.
        /// Safe to invoke at startup or live from Phase 5/10 Options UI.
        /// </summary>
        public static void ApplyMode(SeamkeepFrameRateMode mode)
        {
            _activeMode = mode;
            switch (mode)
            {
                case SeamkeepFrameRateMode.MatchMonitor:
                    QualitySettings.vSyncCount = 1;
                    Application.targetFrameRate = -1;
                    break;
                case SeamkeepFrameRateMode.Cap60:
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = 60;
                    break;
                case SeamkeepFrameRateMode.Cap120:
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = 120;
                    break;
                case SeamkeepFrameRateMode.Cap144:
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = 144;
                    break;
                case SeamkeepFrameRateMode.Unlimited:
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    break;
            }
        }

        public static void SetSubtleMotionBlur(bool enabled, float intensity = 0.08f)
        {
            _enableSubtleMotionBlur = enabled;
            _subtleMotionBlurIntensity = Mathf.Clamp(intensity, 0.06f, 0.12f);
        }

        private void OnValidate()
        {
            subtleMotionBlurIntensity = Mathf.Clamp(subtleMotionBlurIntensity, 0.06f, 0.12f);
        }
    }
}
