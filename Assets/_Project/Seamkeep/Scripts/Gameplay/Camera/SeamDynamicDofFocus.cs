using Seamkeep.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Seamkeep.CameraFX
{
    /// <summary>
    /// SEAMKEEP Phase 4R-1.5B — Zero-GC Dynamic Miniature Depth of Field Focus Tracker.
    /// Smoothly tracks real distance from the active Camera to SK_SeamDoll every frame
    /// using an explicit, player-selected SeamDofQualityMode (Off / SoftGaussian / PhotoBokeh)
    /// synced with SeamPlayerSettingsData.
    /// Defaults to SoftGaussian (smooth, flicker-free, 144 Hz RTX 2050 friendly — ZERO runtime FPS auto-pop!).
    /// Strictly 0 B/frame GC in LateUpdate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamDynamicDofFocus : MonoBehaviour
    {
        [Header("Focus Target")]
        [SerializeField] private UnityEngine.Camera trackedCamera;
        [SerializeField] private Transform focusTarget;
        [SerializeField] private Vector3 targetLocalOffset = new Vector3(0f, 0.95f, 0f);
        [SerializeField] private Volume postProcessVolume;

        [Header("Explicit Quality Mode (Synced with SeamPlayerSettingsData)")]
        [SerializeField] private SeamDofQualityMode qualityMode = SeamDofQualityMode.SoftGaussian;
        [SerializeField] private bool syncWithPlayerSettings = true;

        [Header("Focus Damping")]
        [SerializeField] private float focusSmoothSpeed = 12f;
        [SerializeField] private float minFocusDistance = 0.65f;
        [SerializeField] private float maxFocusDistance = 40f;

        [Header("Soft Gaussian Mode (Default — Razor-Sharp Far-Only, 144 Hz Smooth)")]
        [SerializeField] private float gaussianSharpMargin = 40.0f;
        [SerializeField] private float gaussianFarBlurSpan = 80.0f;
        [SerializeField] private float gaussianMaxRadius = 0.26f;
        [SerializeField] private bool gaussianHighQualitySampling = false;

        [Header("Photo Bokeh Mode (Optional Photo Mode / High-End Setting)")]
        [SerializeField] private float bokehFocalLength = 42f;
        [SerializeField] private float bokehAperture = 3.2f;
        [SerializeField] private int bokehBladeCount = 6;
        [SerializeField] private float bokehBladeCurvature = 1.0f;

        private DepthOfField _dof;
        private float _smoothedDistance = 4.2f;
        private bool _initialized;

        public float CurrentFocusDistance => _smoothedDistance;
        public SeamDofQualityMode ActiveQualityMode => qualityMode;
        public bool IsUsingBokeh => qualityMode == SeamDofQualityMode.PhotoBokeh;

        private void Awake()
        {
            InitializeCachedReferences();
        }

        private void OnEnable()
        {
            InitializeCachedReferences();
            if (Application.isPlaying && syncWithPlayerSettings)
            {
                qualityMode = SeamGameBootstrap.SaveService.CurrentData.settings.dofMode;
                SeamEventBus.Subscribe<SeamSettingsChangedEvent>(HandleSettingsChanged);
            }
            SnapFocusNow(trackedCamera);
        }

        private void OnDisable()
        {
            if (Application.isPlaying)
            {
                SeamEventBus.Unsubscribe<SeamSettingsChangedEvent>(HandleSettingsChanged);
            }
        }

        public void SetQualityMode(SeamDofQualityMode mode)
        {
            qualityMode = mode;
            if (_dof != null)
            {
                ApplyDofParameters(_smoothedDistance, qualityMode);
            }
        }

        public void ConfigureReferences(UnityEngine.Camera cam, Transform target, Volume volume)
        {
            trackedCamera = cam;
            focusTarget = target;
            postProcessVolume = volume;
            _initialized = false;
            InitializeCachedReferences();
        }

        private void HandleSettingsChanged(SeamSettingsChangedEvent evt)
        {
            if (!syncWithPlayerSettings) return;
            SetQualityMode(evt.dofMode);
        }

        private void InitializeCachedReferences()
        {
            if (_initialized) return;

            if (trackedCamera == null)
            {
                trackedCamera = GetComponent<UnityEngine.Camera>();
            }

            if (postProcessVolume == null)
            {
                postProcessVolume = UnityEngine.Object.FindFirstObjectByType<Volume>();
            }

            if (postProcessVolume != null)
            {
                // Access .profile (not .sharedProfile) in PlayMode so we clone once and never mutate the asset on disk!
                VolumeProfile runtimeProfile = Application.isPlaying
                    ? postProcessVolume.profile
                    : postProcessVolume.sharedProfile;

                if (runtimeProfile != null && !runtimeProfile.TryGet(out _dof) && Application.isPlaying)
                {
                    _dof = runtimeProfile.Add<DepthOfField>(overrides: true);
                }
            }

            _initialized = true;
        }

        /// <summary>
        /// Immediately snaps focus distance to the specified camera (used on spawn or render-capture switches).
        /// </summary>
        public void SnapFocusNow(UnityEngine.Camera overrideCamera = null)
        {
            InitializeCachedReferences();
            UnityEngine.Camera activeCam = overrideCamera != null ? overrideCamera : trackedCamera;
            if (activeCam == null || focusTarget == null || _dof == null) return;

            Vector3 targetPos = focusTarget.position + targetLocalOffset;
            float dist = Vector3.Distance(activeCam.transform.position, targetPos);
            _smoothedDistance = Mathf.Clamp(dist, minFocusDistance, maxFocusDistance);
            ApplyDofParameters(_smoothedDistance, qualityMode);
        }

        private void LateUpdate()
        {
            if (trackedCamera == null || focusTarget == null || _dof == null) return;

            if (qualityMode == SeamDofQualityMode.Off)
            {
                if (_dof.active)
                {
                    _dof.active = false;
                }
                return;
            }

            float dt = Time.unscaledDeltaTime;
            Vector3 targetPos = focusTarget.position + targetLocalOffset;
            float targetDist = Mathf.Clamp(
                Vector3.Distance(trackedCamera.transform.position, targetPos),
                minFocusDistance,
                maxFocusDistance);

            float lerpAlpha = 1f - Mathf.Exp(-focusSmoothSpeed * Mathf.Min(dt, 0.05f));
            _smoothedDistance = Mathf.Lerp(_smoothedDistance, targetDist, lerpAlpha);

            ApplyDofParameters(_smoothedDistance, qualityMode);
        }

        private void ApplyDofParameters(float focusDist, SeamDofQualityMode mode)
        {
            if (mode == SeamDofQualityMode.Off)
            {
                _dof.active = false;
                return;
            }

            _dof.active = true;
            _dof.mode.overrideState = true;

            if (mode == SeamDofQualityMode.PhotoBokeh)
            {
                _dof.mode.value = DepthOfFieldMode.Bokeh;
                _dof.focusDistance.overrideState = true;
                _dof.focusDistance.value = focusDist;
                _dof.focalLength.overrideState = true;
                _dof.focalLength.value = bokehFocalLength;
                _dof.aperture.overrideState = true;
                _dof.aperture.value = bokehAperture;
                _dof.bladeCount.overrideState = true;
                _dof.bladeCount.value = bokehBladeCount;
                _dof.bladeCurvature.overrideState = true;
                _dof.bladeCurvature.value = bokehBladeCurvature;
            }
            else
            {
                _dof.mode.value = DepthOfFieldMode.Gaussian;
                _dof.gaussianStart.overrideState = true;
                _dof.gaussianStart.value = focusDist + gaussianSharpMargin;
                _dof.gaussianEnd.overrideState = true;
                _dof.gaussianEnd.value = focusDist + gaussianSharpMargin + gaussianFarBlurSpan;
                _dof.gaussianMaxRadius.overrideState = true;
                _dof.gaussianMaxRadius.value = gaussianMaxRadius;
                _dof.highQualitySampling.overrideState = true;
                _dof.highQualitySampling.value = gaussianHighQualitySampling;
            }
        }
    }
}
