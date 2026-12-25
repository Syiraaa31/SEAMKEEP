using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Seamkeep.CameraFX
{
    /// <summary>
    /// SEAMKEEP Phase 4R-1.5A — Zero-GC Dynamic Miniature Depth of Field Focus Tracker.
    /// Smoothly tracks real distance from the active Camera to SK_SeamDoll every frame
    /// and drives URP DepthOfField (Bokeh when RTX 2050 stays >= 90 FPS, automatically
    /// falling back to calibrated Gaussian with hysteresis if frame rate dips).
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

        [Header("Focus Damping")]
        [SerializeField] private float focusSmoothSpeed = 12f;
        [SerializeField] private float minFocusDistance = 0.65f;
        [SerializeField] private float maxFocusDistance = 40f;

        [Header("Bokeh Mode (Preferred >= 90 FPS)")]
        [SerializeField] private bool preferBokeh = true;
        [SerializeField] private float bokehMinFpsThreshold = 90f;
        [SerializeField] private float bokehFocalLength = 42f;
        [SerializeField] private float bokehAperture = 3.2f;
        [SerializeField] private int bokehBladeCount = 6;
        [SerializeField] private float bokehBladeCurvature = 1.0f;

        [Header("Calibrated Gaussian Fallback")]
        [SerializeField] private float gaussianSharpMargin = 8.5f;
        [SerializeField] private float gaussianFarBlurSpan = 22.0f;
        [SerializeField] private float gaussianMaxRadius = 0.85f;

        private DepthOfField _dof;
        private float _smoothedDistance = 4.2f;
        private float _smoothedFps = 120f;
        private bool _usingBokeh = true;
        private bool _initialized;

        public float CurrentFocusDistance => _smoothedDistance;
        public bool IsUsingBokeh => _usingBokeh;

        private void Awake()
        {
            InitializeCachedReferences();
        }

        private void OnEnable()
        {
            InitializeCachedReferences();
            SnapFocusNow(trackedCamera);
        }

        public void ConfigureReferences(UnityEngine.Camera cam, Transform target, Volume volume)
        {
            trackedCamera = cam;
            focusTarget = target;
            postProcessVolume = volume;
            _initialized = false;
            InitializeCachedReferences();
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

            _usingBokeh = preferBokeh;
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
            ApplyDofParameters(_smoothedDistance, _usingBokeh);
        }

        private void LateUpdate()
        {
            if (trackedCamera == null || focusTarget == null || _dof == null) return;

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f && dt < 0.25f)
            {
                float instFps = 1f / dt;
                _smoothedFps = Mathf.Lerp(_smoothedFps, instFps, 1f - Mathf.Exp(-2.0f * dt));

                if (preferBokeh)
                {
                    // Hysteresis prevents mode toggling jitter around 90 FPS
                    if (_usingBokeh && _smoothedFps < bokehMinFpsThreshold - 6f)
                    {
                        _usingBokeh = false;
                    }
                    else if (!_usingBokeh && _smoothedFps > bokehMinFpsThreshold + 8f)
                    {
                        _usingBokeh = true;
                    }
                }
                else
                {
                    _usingBokeh = false;
                }
            }

            Vector3 targetPos = focusTarget.position + targetLocalOffset;
            float targetDist = Mathf.Clamp(
                Vector3.Distance(trackedCamera.transform.position, targetPos),
                minFocusDistance,
                maxFocusDistance);

            float lerpAlpha = 1f - Mathf.Exp(-focusSmoothSpeed * Mathf.Min(dt, 0.05f));
            _smoothedDistance = Mathf.Lerp(_smoothedDistance, targetDist, lerpAlpha);

            ApplyDofParameters(_smoothedDistance, _usingBokeh);
        }

        private void ApplyDofParameters(float focusDist, bool bokeh)
        {
            _dof.active = true;
            _dof.mode.overrideState = true;

            if (bokeh)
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
                _dof.highQualitySampling.value = true;
            }
        }
    }
}
