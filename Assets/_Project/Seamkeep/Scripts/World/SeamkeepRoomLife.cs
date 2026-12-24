using Seamkeep.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Seamkeep.World
{
    /// <summary>
    /// 0 B/frame GC Living Micro-Motion, Window Sunbeams, Outside Vista Sky Sync,
    /// Glow-Sticker Night Emission & Optional Subtle MotionBlur Controller for Bedroom Hub v4+.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamkeepRoomLife : MonoBehaviour
    {
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        [Header("Atmosphere & Post-FX Links")]
        [SerializeField] private SeamkeepAtmosphereController atmosphereController;
        [SerializeField] private Volume globalVolume;
        [SerializeField] private float moodBlendSpeed = 3.2f;

        [Header("Wind Micro-Motion Pivots")]
        [SerializeField] private Transform curtainLeft;
        [SerializeField] private Transform curtainRight;
        [SerializeField] private Transform pennantBunting;
        [SerializeField] private Transform outsideTreeBranch;

        [Header("Sway Tuning (Gentle, Cozy, Eye-Comfort)")]
        [SerializeField] private float curtainSwayDeg = 1.65f;
        [SerializeField] private float curtainSwayFreq = 0.62f;
        [SerializeField] private float buntingSwayDeg = 1.15f;
        [SerializeField] private float buntingSwayFreq = 0.78f;
        [SerializeField] private float treeSwayYawDeg = 2.40f;
        [SerializeField] private float treeSwayPitchDeg = 1.35f;
        [SerializeField] private float treeSwayFreq = 0.48f;

        [Header("Mood-Synced Visuals (0 B/frame GC via MaterialPropertyBlock)")]
        [SerializeField] private Renderer[] sunbeamRenderers;
        [SerializeField] private Renderer windowVistaRenderer;
        [SerializeField] private int vistaSkyMaterialIndex = -1;
        [SerializeField] private Renderer glowStickersRenderer;

        private Quaternion _curtainLeftBaseRot = Quaternion.identity;
        private Quaternion _curtainRightBaseRot = Quaternion.identity;
        private Quaternion _buntingBaseRot = Quaternion.identity;
        private Quaternion _treeBaseRot = Quaternion.identity;
        private bool _baseRotsCached;

        private MaterialPropertyBlock _sunbeamMpb;
        private MaterialPropertyBlock _vistaSkyMpb;
        private MaterialPropertyBlock _glowStickerMpb;
        private MotionBlur _motionBlur;

        private float _curSunbeamAlpha;
        private Color _curSunbeamColor = new Color(1.00f, 0.86f, 0.62f, 0.08f);
        private Color _curVistaSkyBase = new Color(0.96f, 0.76f, 0.56f, 1.0f);
        private Color _curVistaSkyEmiss = new Color(1.75f, 1.22f, 0.74f, 1.0f);
        private Color _curGlowEmiss = new Color(0.18f, 0.28f, 0.22f, 1.0f);
        private float _curWindScale = 1.0f;
        private float _swayPhase;
        private bool _moodStateInitialized;

        private void Awake()
        {
            CacheBaseRotations();
            EnsurePropertyBlocks();
            ResolveVistaSkyMaterialIndex();
            CacheMotionBlurOverride();
        }

        private void Start()
        {
            SeamkeepMoodKind initial = atmosphereController != null ? atmosphereController.CurrentMood : SeamkeepMoodKind.Evening;
            ApplyMoodVisualsImmediate(initial);
            SyncSubtleMotionBlur();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            SeamkeepMoodKind mood = atmosphereController != null ? atmosphereController.CurrentMood : SeamkeepMoodKind.Evening;
            GetMoodTargets(
                mood,
                out Color targetBeamCol,
                out float targetBeamAlpha,
                out Color targetSkyBase,
                out Color targetSkyEmiss,
                out Color targetGlowEmiss,
                out float targetWindScale);

            if (!_moodStateInitialized)
            {
                _curSunbeamColor = targetBeamCol;
                _curSunbeamAlpha = targetBeamAlpha;
                _curVistaSkyBase = targetSkyBase;
                _curVistaSkyEmiss = targetSkyEmiss;
                _curGlowEmiss = targetGlowEmiss;
                _curWindScale = targetWindScale;
                _moodStateInitialized = true;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-moodBlendSpeed * dt);
                _curSunbeamColor = Color.Lerp(_curSunbeamColor, targetBeamCol, blend);
                _curSunbeamAlpha = Mathf.Lerp(_curSunbeamAlpha, targetBeamAlpha, blend);
                _curVistaSkyBase = Color.Lerp(_curVistaSkyBase, targetSkyBase, blend);
                _curVistaSkyEmiss = Color.Lerp(_curVistaSkyEmiss, targetSkyEmiss, blend);
                _curGlowEmiss = Color.Lerp(_curGlowEmiss, targetGlowEmiss, blend);
                _curWindScale = Mathf.Lerp(_curWindScale, targetWindScale, blend);
            }

            _swayPhase += dt * _curWindScale;
            UpdateMicroMotion(_swayPhase);
            ApplyMoodPropertyBlocks();
            SyncSubtleMotionBlur();
        }

        /// <summary>
        /// Immediately snaps sunbeams, outside vista sky, glow stickers & motion blur for the given mood
        /// (safe in both EditMode and PlayMode, 0 B/frame GC).
        /// </summary>
        public void ApplyMoodVisualsImmediate(SeamkeepMoodKind mood)
        {
            CacheBaseRotations();
            EnsurePropertyBlocks();
            ResolveVistaSkyMaterialIndex();
            CacheMotionBlurOverride();

            GetMoodTargets(
                mood,
                out _curSunbeamColor,
                out _curSunbeamAlpha,
                out _curVistaSkyBase,
                out _curVistaSkyEmiss,
                out _curGlowEmiss,
                out _curWindScale);

            _moodStateInitialized = true;
            ApplyMoodPropertyBlocks();
            SyncSubtleMotionBlur();
        }

        private void CacheBaseRotations()
        {
            if (_baseRotsCached)
            {
                return;
            }

            if (curtainLeft != null) _curtainLeftBaseRot = curtainLeft.localRotation;
            if (curtainRight != null) _curtainRightBaseRot = curtainRight.localRotation;
            if (pennantBunting != null) _buntingBaseRot = pennantBunting.localRotation;
            if (outsideTreeBranch != null) _treeBaseRot = outsideTreeBranch.localRotation;
            _baseRotsCached = true;
        }

        private void EnsurePropertyBlocks()
        {
            if (_sunbeamMpb == null) _sunbeamMpb = new MaterialPropertyBlock();
            if (_vistaSkyMpb == null) _vistaSkyMpb = new MaterialPropertyBlock();
            if (_glowStickerMpb == null) _glowStickerMpb = new MaterialPropertyBlock();
        }

        private void ResolveVistaSkyMaterialIndex()
        {
            if (vistaSkyMaterialIndex >= 0 || windowVistaRenderer == null)
            {
                return;
            }

            Material[] shared = windowVistaRenderer.sharedMaterials;
            if (shared == null)
            {
                return;
            }

            for (int i = 0; i < shared.Length; i++)
            {
                if (shared[i] != null && shared[i].name.IndexOf("Vista_Sky", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    vistaSkyMaterialIndex = i;
                    return;
                }
            }

            vistaSkyMaterialIndex = 0;
        }

        private void CacheMotionBlurOverride()
        {
            if (_motionBlur != null || globalVolume == null)
            {
                return;
            }

            VolumeProfile prof = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
            if (prof != null)
            {
                prof.TryGet(out _motionBlur);
            }
        }

        private void SyncSubtleMotionBlur()
        {
            if (_motionBlur == null)
            {
                return;
            }

            bool wantActive = SeamkeepFrameRateConfig.SubtleMotionBlurEnabled;
            if (_motionBlur.active != wantActive)
            {
                _motionBlur.active = wantActive;
            }

            if (wantActive)
            {
                float targetIntensity = Mathf.Clamp(SeamkeepFrameRateConfig.SubtleMotionBlurStrength, 0.06f, 0.12f);
                if (Mathf.Abs(_motionBlur.intensity.value - targetIntensity) > 0.001f)
                {
                    _motionBlur.intensity.value = targetIntensity;
                }
            }
        }

        private void UpdateMicroMotion(float t)
        {
            if (curtainLeft != null)
            {
                float swayX = Mathf.Sin(t * curtainSwayFreq) * curtainSwayDeg
                    + Mathf.Sin(t * curtainSwayFreq * 1.73f + 0.9f) * (curtainSwayDeg * 0.35f);
                float swayZ = Mathf.Cos(t * curtainSwayFreq * 0.85f) * (curtainSwayDeg * 0.45f);
                curtainLeft.localRotation = _curtainLeftBaseRot * Quaternion.Euler(swayX, 0f, swayZ);
            }

            if (curtainRight != null)
            {
                float swayX = Mathf.Sin(t * curtainSwayFreq + 1.4f) * curtainSwayDeg
                    + Mathf.Cos(t * curtainSwayFreq * 1.61f) * (curtainSwayDeg * 0.35f);
                float swayZ = Mathf.Sin(t * curtainSwayFreq * 0.82f + 0.6f) * (curtainSwayDeg * 0.45f);
                curtainRight.localRotation = _curtainRightBaseRot * Quaternion.Euler(swayX, 0f, swayZ);
            }

            if (pennantBunting != null)
            {
                float swayX = Mathf.Sin(t * buntingSwayFreq + 0.4f) * buntingSwayDeg;
                float swayZ = Mathf.Cos(t * buntingSwayFreq * 0.72f + 1.1f) * (buntingSwayDeg * 0.55f);
                pennantBunting.localRotation = _buntingBaseRot * Quaternion.Euler(swayX, 0f, swayZ);
            }

            if (outsideTreeBranch != null)
            {
                float pitch = Mathf.Sin(t * treeSwayFreq) * treeSwayPitchDeg
                    + Mathf.Sin(t * treeSwayFreq * 2.13f + 0.5f) * (treeSwayPitchDeg * 0.32f);
                float yaw = Mathf.Cos(t * treeSwayFreq * 0.77f + 0.8f) * treeSwayYawDeg;
                outsideTreeBranch.localRotation = _treeBaseRot * Quaternion.Euler(pitch, yaw, pitch * 0.45f);
            }
        }

        private void ApplyMoodPropertyBlocks()
        {
            // 1. Soft Low-Alpha Window Sunbeam Cones (Morning & Evening only)
            if (sunbeamRenderers != null)
            {
                bool showBeam = _curSunbeamAlpha > 0.002f;
                Color beamCol = new Color(_curSunbeamColor.r, _curSunbeamColor.g, _curSunbeamColor.b, _curSunbeamAlpha);
                _sunbeamMpb.SetColor(PropBaseColor, beamCol);
                for (int i = 0; i < sunbeamRenderers.Length; i++)
                {
                    Renderer r = sunbeamRenderers[i];
                    if (r == null) continue;
                    if (r.enabled != showBeam) r.enabled = showBeam;
                    if (showBeam) r.SetPropertyBlock(_sunbeamMpb);
                }
            }

            // 2. Curved Ghibli Outside-Window Vista Sky Dome
            if (windowVistaRenderer != null && vistaSkyMaterialIndex >= 0)
            {
                _vistaSkyMpb.SetColor(PropBaseColor, _curVistaSkyBase);
                _vistaSkyMpb.SetColor(PropEmissionColor, _curVistaSkyEmiss);
                windowVistaRenderer.SetPropertyBlock(_vistaSkyMpb, vistaSkyMaterialIndex);
            }

            // 3. Glow-in-the-Dark Wall Star/Moon/Planet Stickers (soft pale mint glow in Night!)
            if (glowStickersRenderer != null)
            {
                _glowStickerMpb.SetColor(PropEmissionColor, _curGlowEmiss);
                glowStickersRenderer.SetPropertyBlock(_glowStickerMpb);
            }
        }

        private static void GetMoodTargets(
            SeamkeepMoodKind mood,
            out Color beamColor,
            out float beamAlpha,
            out Color skyBase,
            out Color skyEmiss,
            out Color glowEmiss,
            out float windScale)
        {
            switch (mood)
            {
                case SeamkeepMoodKind.Morning:
                    beamColor = new Color(1.00f, 0.96f, 0.86f, 1.0f);
                    beamAlpha = 0.14f;
                    skyBase = new Color(0.68f, 0.84f, 0.98f, 1.0f);
                    skyEmiss = new Color(1.18f, 1.48f, 1.82f, 1.0f);
                    glowEmiss = new Color(0.06f, 0.09f, 0.07f, 1.0f);
                    windScale = 1.00f;
                    break;

                case SeamkeepMoodKind.Night:
                    beamColor = new Color(0.66f, 0.78f, 0.98f, 1.0f);
                    beamAlpha = 0.0f;
                    skyBase = new Color(0.14f, 0.21f, 0.38f, 1.0f);
                    skyEmiss = new Color(0.24f, 0.36f, 0.68f, 1.0f);
                    glowEmiss = new Color(0.46f, 0.72f, 0.56f, 1.0f);
                    windScale = 0.68f;
                    break;

                case SeamkeepMoodKind.Rain:
                    beamColor = new Color(0.76f, 0.86f, 0.92f, 1.0f);
                    beamAlpha = 0.0f;
                    skyBase = new Color(0.42f, 0.52f, 0.60f, 1.0f);
                    skyEmiss = new Color(0.58f, 0.72f, 0.84f, 1.0f);
                    glowEmiss = new Color(0.16f, 0.25f, 0.20f, 1.0f);
                    windScale = 1.65f;
                    break;

                default: // Evening (Default Cozy Golden Hour)
                    beamColor = new Color(1.00f, 0.82f, 0.56f, 1.0f);
                    beamAlpha = 0.17f;
                    skyBase = new Color(0.96f, 0.74f, 0.52f, 1.0f);
                    skyEmiss = new Color(1.88f, 1.24f, 0.72f, 1.0f);
                    glowEmiss = new Color(0.12f, 0.18f, 0.14f, 1.0f);
                    windScale = 0.92f;
                    break;
            }
        }
    }
}
