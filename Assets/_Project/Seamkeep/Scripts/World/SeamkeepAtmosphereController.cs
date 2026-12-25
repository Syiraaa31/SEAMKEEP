using Seamkeep.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Seamkeep.World
{
    /// <summary>
    /// 0 B/frame GC Story-Chapter Driven Atmosphere & Lighting Transition Helper for SEAMKEEP.
    /// Transitions lighting, warm eye-comfort post-processing, dust motes, rain glass, and ambient audio
    /// strictly in response to story chapter progression (escalating naturally across Acts I-V toward The Final Stitch).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamkeepAtmosphereController : MonoBehaviour
    {
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        [Header("Story-Chapter Atmosphere Presets (Acts I-V)")]
        [SerializeField] private SeamkeepMoodPreset morningPreset;
        [SerializeField] private SeamkeepMoodPreset eveningPreset;
        [SerializeField] private SeamkeepMoodPreset nightPreset;
        [SerializeField] private SeamkeepMoodPreset rainPreset;
        [SerializeField] private SeamkeepMoodKind initialMood = SeamkeepMoodKind.Evening;
        [SerializeField] private float transitionSpeed = 2.4f;

        [Header("Scene Lights (Strict <= 1 Dir + <= 2 Local Shadow Casters)")]
        [SerializeField] private Light sunDirectionalLight;
        [SerializeField] private Light windowBounceLight;
        [SerializeField] private Light deskSpotLight;
        [SerializeField] private Light deskBounceLight;
        [SerializeField] private Light nightstandSpotLight;
        [SerializeField] private Light nightstandBounceLight;
        [SerializeField] private Light ceilingWarmFillLight;
        [SerializeField] private Light underBedBaseFillLight;

        [Header("Post-Processing, Sky & Rain Visuals")]
        [SerializeField] private Volume globalVolume;
        [SerializeField] private Renderer windowSkyBackdropRenderer;
        [SerializeField] private Renderer rainCondensationRenderer;
        [SerializeField] private ParticleSystem dustMotesParticles;
        [SerializeField] private ParticleSystem windowRainParticles;

        [Header("Ambient Audio Beds")]
        [SerializeField] private AudioSource roomToneSource;
        [SerializeField] private AudioSource rainMurmurSource;

        private SeamkeepMoodPreset _targetPreset;
        private SeamkeepMoodKind _currentMood;
        private bool _initialized;

        // Cached runtime state (strictly 0 B/frame GC)
        private Color _curSunColor;
        private float _curSunIntensity;
        private float _curSunShadowStrength;
        private Quaternion _curSunRot = Quaternion.identity;

        private Color _curAmbSky;
        private Color _curAmbEq;
        private Color _curAmbGnd;

        private Color _curCamClear;
        private Color _curWinSkyBase;
        private Color _curWinSkyEmiss;
        private Color _curWinBounceCol;
        private float _curWinBounceInt;

        private float _curDeskSpotInt;
        private float _curDeskSpotShad;
        private float _curDeskBounceInt;
        private float _curNsSpotInt;
        private float _curNsSpotShad;
        private float _curNsBounceInt;
        private float _curCeilFillInt;
        private Color _curCeilFillCol;
        private float _curUnderBedInt;
        private Color _curUnderBedCol;

        private float _curPostExposure;
        private float _curContrast;
        private float _curSaturation;
        private Color _curColorFilter = Color.white;
        private float _curBloomThresh;
        private float _curBloomInt;
        private float _curBloomScatter;
        private float _curVignetteInt;

        private float _curDustRate;
        private Color _curDustColor;
        private float _curRainRate;
        private float _curRainAlpha;
        private float _curRoomToneVol;
        private float _curRainAudioVol;

        // Cached Volume overrides & MaterialPropertyBlocks
        private Bloom _bloom;
        private ColorAdjustments _colorAdj;
        private Vignette _vignette;
        private Tonemapping _tonemapping;
        private MaterialPropertyBlock _skyMpb;
        private MaterialPropertyBlock _rainMpb;
        private Camera _mainCam;

        public SeamkeepMoodKind CurrentMood => _currentMood;

        private void Awake()
        {
            _skyMpb = new MaterialPropertyBlock();
            _rainMpb = new MaterialPropertyBlock();
            CacheVolumeOverrides();
        }

        private void OnEnable()
        {
            SeamEventBus.Subscribe<SeamStoryChapterChangedEvent>(HandleStoryChapterChanged);
        }

        private void OnDisable()
        {
            SeamEventBus.Unsubscribe<SeamStoryChapterChangedEvent>(HandleStoryChapterChanged);
        }

        private void Start()
        {
            _mainCam = Camera.main;
            SetMood(initialMood, immediate: true);

            if (roomToneSource != null && roomToneSource.clip != null && !roomToneSource.isPlaying)
            {
                roomToneSource.loop = true;
                roomToneSource.Play();
            }

            if (rainMurmurSource != null && rainMurmurSource.clip != null && !rainMurmurSource.isPlaying)
            {
                rainMurmurSource.loop = true;
                rainMurmurSource.Play();
            }
        }

        private void Update()
        {
            if (!_initialized || _targetPreset == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float blend = 1f - Mathf.Exp(-transitionSpeed * dt);
            LerpStateToward(_targetPreset, blend);
            ApplyCurrentStateToScene();
        }

        public void ApplyStoryChapter(int storyChapterIndex, bool immediate = false)
        {
            SeamkeepMoodKind chapterMood;
            switch (Mathf.Max(1, storyChapterIndex))
            {
                case 1:
                    chapterMood = SeamkeepMoodKind.Evening; // Act I: Warm Honey-Gold Late Afternoon
                    break;
                case 2:
                    chapterMood = SeamkeepMoodKind.Morning; // Act II: Widening House & Crisp Daylight
                    break;
                case 3:
                    chapterMood = SeamkeepMoodKind.Rain;    // Act III: Gathering Storm & Grey Static Chill
                    break;
                case 4:
                    chapterMood = SeamkeepMoodKind.Night;   // Act IV: The Coldest Hour
                    break;
                default:
                    chapterMood = SeamkeepMoodKind.Evening; // Act V / Post-Game: Restored Warmth
                    break;
            }
            SetMood(chapterMood, immediate);
        }

        private void HandleStoryChapterChanged(SeamStoryChapterChangedEvent evt)
        {
            ApplyStoryChapter(evt.storyChapterIndex, immediate: false);
        }

        public void SetMood(SeamkeepMoodKind kind, bool immediate = false)
        {
            SeamkeepMoodPreset preset = ResolvePreset(kind);
            if (preset == null)
            {
                return;
            }

            _currentMood = kind;
            _targetPreset = preset;

            if (immediate || !_initialized)
            {
                if (_skyMpb == null) _skyMpb = new MaterialPropertyBlock();
                if (_rainMpb == null) _rainMpb = new MaterialPropertyBlock();
                if (_bloom == null && globalVolume != null) CacheVolumeOverrides();
                if (_mainCam == null) _mainCam = Camera.main;

                SnapStateTo(preset);
                _initialized = true;
                ApplyCurrentStateToScene();
            }

            SeamEventBus.Publish(new SeamMoodChangedEvent((int)kind, preset.displayBadge));
        }

        private SeamkeepMoodPreset ResolvePreset(SeamkeepMoodKind kind)
        {
            switch (kind)
            {
                case SeamkeepMoodKind.Morning: return morningPreset ?? eveningPreset;
                case SeamkeepMoodKind.Evening: return eveningPreset ?? morningPreset;
                case SeamkeepMoodKind.Night: return nightPreset ?? eveningPreset;
                case SeamkeepMoodKind.Rain: return rainPreset ?? eveningPreset;
                default: return eveningPreset;
            }
        }

        private void CacheVolumeOverrides()
        {
            if (globalVolume == null)
            {
                return;
            }

            // Use runtime instantiated profile in PlayMode so shared asset is never mutated unexpectedly
            VolumeProfile prof = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
            if (prof == null)
            {
                return;
            }

            prof.TryGet(out _tonemapping);
            prof.TryGet(out _bloom);
            prof.TryGet(out _colorAdj);
            prof.TryGet(out _vignette);
        }

        private void SnapStateTo(SeamkeepMoodPreset p)
        {
            _curSunColor = p.sunColor;
            _curSunIntensity = p.sunIntensity;
            _curSunShadowStrength = p.sunShadowStrength;
            _curSunRot = Quaternion.Euler(p.sunEulerAngles);

            _curAmbSky = p.ambientSkyColor;
            _curAmbEq = p.ambientEquatorColor;
            _curAmbGnd = p.ambientGroundColor;

            _curCamClear = p.cameraClearColor;
            _curWinSkyBase = p.windowSkyBaseColor;
            _curWinSkyEmiss = p.windowSkyEmission;
            _curWinBounceCol = p.windowBounceColor;
            _curWinBounceInt = p.windowBounceIntensity;

            _curDeskSpotInt = p.deskSpotIntensity;
            _curDeskSpotShad = p.deskSpotShadowStrength;
            _curDeskBounceInt = p.deskBounceIntensity;
            _curNsSpotInt = p.nightstandSpotIntensity;
            _curNsSpotShad = p.nightstandSpotShadowStrength;
            _curNsBounceInt = p.nightstandBounceIntensity;
            _curCeilFillInt = p.ceilingFillIntensity;
            _curCeilFillCol = p.ceilingFillColor;
            _curUnderBedInt = p.underBedBaseFillIntensity;
            _curUnderBedCol = p.underBedBaseFillColor;

            _curPostExposure = p.postExposure;
            _curContrast = p.contrast;
            _curSaturation = p.saturation;
            _curColorFilter = p.colorFilter;
            _curBloomThresh = p.bloomThreshold;
            _curBloomInt = p.bloomIntensity;
            _curBloomScatter = p.bloomScatter;
            _curVignetteInt = p.vignetteIntensity;

            _curDustRate = p.dustMotesRate;
            _curDustColor = p.dustMotesColor;
            _curRainRate = p.rainStreaksRate;
            _curRainAlpha = p.rainGlassAlpha;
            _curRoomToneVol = p.roomToneVolume;
            _curRainAudioVol = p.rainAudioVolume;
        }

        private void LerpStateToward(SeamkeepMoodPreset p, float t)
        {
            _curSunColor = Color.Lerp(_curSunColor, p.sunColor, t);
            _curSunIntensity = Mathf.Lerp(_curSunIntensity, p.sunIntensity, t);
            _curSunShadowStrength = Mathf.Lerp(_curSunShadowStrength, p.sunShadowStrength, t);
            _curSunRot = Quaternion.Slerp(_curSunRot, Quaternion.Euler(p.sunEulerAngles), t);

            _curAmbSky = Color.Lerp(_curAmbSky, p.ambientSkyColor, t);
            _curAmbEq = Color.Lerp(_curAmbEq, p.ambientEquatorColor, t);
            _curAmbGnd = Color.Lerp(_curAmbGnd, p.ambientGroundColor, t);

            _curCamClear = Color.Lerp(_curCamClear, p.cameraClearColor, t);
            _curWinSkyBase = Color.Lerp(_curWinSkyBase, p.windowSkyBaseColor, t);
            _curWinSkyEmiss = Color.Lerp(_curWinSkyEmiss, p.windowSkyEmission, t);
            _curWinBounceCol = Color.Lerp(_curWinBounceCol, p.windowBounceColor, t);
            _curWinBounceInt = Mathf.Lerp(_curWinBounceInt, p.windowBounceIntensity, t);

            _curDeskSpotInt = Mathf.Lerp(_curDeskSpotInt, p.deskSpotIntensity, t);
            _curDeskSpotShad = Mathf.Lerp(_curDeskSpotShad, p.deskSpotShadowStrength, t);
            _curDeskBounceInt = Mathf.Lerp(_curDeskBounceInt, p.deskBounceIntensity, t);
            _curNsSpotInt = Mathf.Lerp(_curNsSpotInt, p.nightstandSpotIntensity, t);
            _curNsSpotShad = Mathf.Lerp(_curNsSpotShad, p.nightstandSpotShadowStrength, t);
            _curNsBounceInt = Mathf.Lerp(_curNsBounceInt, p.nightstandBounceIntensity, t);
            _curCeilFillInt = Mathf.Lerp(_curCeilFillInt, p.ceilingFillIntensity, t);
            _curCeilFillCol = Color.Lerp(_curCeilFillCol, p.ceilingFillColor, t);
            _curUnderBedInt = Mathf.Lerp(_curUnderBedInt, p.underBedBaseFillIntensity, t);
            _curUnderBedCol = Color.Lerp(_curUnderBedCol, p.underBedBaseFillColor, t);

            _curPostExposure = Mathf.Lerp(_curPostExposure, p.postExposure, t);
            _curContrast = Mathf.Lerp(_curContrast, p.contrast, t);
            _curSaturation = Mathf.Lerp(_curSaturation, p.saturation, t);
            _curColorFilter = Color.Lerp(_curColorFilter, p.colorFilter, t);
            _curBloomThresh = Mathf.Lerp(_curBloomThresh, p.bloomThreshold, t);
            _curBloomInt = Mathf.Lerp(_curBloomInt, p.bloomIntensity, t);
            _curBloomScatter = Mathf.Lerp(_curBloomScatter, p.bloomScatter, t);
            _curVignetteInt = Mathf.Lerp(_curVignetteInt, p.vignetteIntensity, t);

            _curDustRate = Mathf.Lerp(_curDustRate, p.dustMotesRate, t);
            _curDustColor = Color.Lerp(_curDustColor, p.dustMotesColor, t);
            _curRainRate = Mathf.Lerp(_curRainRate, p.rainStreaksRate, t);
            _curRainAlpha = Mathf.Lerp(_curRainAlpha, p.rainGlassAlpha, t);
            _curRoomToneVol = Mathf.Lerp(_curRoomToneVol, p.roomToneVolume, t);
            _curRainAudioVol = Mathf.Lerp(_curRainAudioVol, p.rainAudioVolume, t);
        }

        private void ApplyCurrentStateToScene()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = _curAmbSky;
            RenderSettings.ambientEquatorColor = _curAmbEq;
            RenderSettings.ambientGroundColor = _curAmbGnd;

            if (_mainCam != null)
            {
                _mainCam.backgroundColor = _curCamClear;
            }

            if (sunDirectionalLight != null)
            {
                sunDirectionalLight.transform.rotation = _curSunRot;
                sunDirectionalLight.color = _curSunColor;
                sunDirectionalLight.intensity = _curSunIntensity;
                sunDirectionalLight.shadowStrength = _curSunShadowStrength;
            }

            if (windowBounceLight != null)
            {
                windowBounceLight.color = _curWinBounceCol;
                windowBounceLight.intensity = _curWinBounceInt;
            }

            if (deskSpotLight != null)
            {
                deskSpotLight.intensity = _curDeskSpotInt;
                deskSpotLight.shadowStrength = _curDeskSpotShad;
            }

            if (deskBounceLight != null)
            {
                deskBounceLight.intensity = _curDeskBounceInt;
            }

            if (nightstandSpotLight != null)
            {
                nightstandSpotLight.intensity = _curNsSpotInt;
                nightstandSpotLight.shadowStrength = _curNsSpotShad;
            }

            if (nightstandBounceLight != null)
            {
                nightstandBounceLight.intensity = _curNsBounceInt;
            }

            if (ceilingWarmFillLight != null)
            {
                ceilingWarmFillLight.color = _curCeilFillCol;
                ceilingWarmFillLight.intensity = _curCeilFillInt;
            }

            if (underBedBaseFillLight != null)
            {
                underBedBaseFillLight.color = _curUnderBedCol;
                underBedBaseFillLight.intensity = _curUnderBedInt;
            }

            // Sky backdrop MaterialPropertyBlock (0 GC, no shared asset dirtying)
            if (windowSkyBackdropRenderer != null)
            {
                _skyMpb.SetColor(PropBaseColor, _curWinSkyBase);
                _skyMpb.SetColor(PropEmissionColor, _curWinSkyEmiss);
                windowSkyBackdropRenderer.SetPropertyBlock(_skyMpb);
            }

            // Subtle rain condensation glass sheen
            if (rainCondensationRenderer != null)
            {
                bool showGlass = _curRainAlpha > 0.004f;
                if (rainCondensationRenderer.enabled != showGlass)
                {
                    rainCondensationRenderer.enabled = showGlass;
                }

                if (showGlass)
                {
                    _rainMpb.SetColor(PropBaseColor, new Color(0.76f, 0.84f, 0.90f, _curRainAlpha));
                    rainCondensationRenderer.SetPropertyBlock(_rainMpb);
                }
            }

            // URP Post-Processing Overrides
            if (_tonemapping != null)
            {
                _tonemapping.mode.value = TonemappingMode.ACES;
            }

            if (_bloom != null)
            {
                _bloom.threshold.value = _curBloomThresh;
                _bloom.intensity.value = _curBloomInt;
                _bloom.scatter.value = _curBloomScatter;
            }

            if (_colorAdj != null)
            {
                _colorAdj.postExposure.value = _curPostExposure;
                _colorAdj.contrast.value = _curContrast;
                _colorAdj.saturation.value = _curSaturation;
                _colorAdj.colorFilter.value = _curColorFilter;
            }

            if (_vignette != null)
            {
                _vignette.intensity.value = _curVignetteInt;
            }

            // Dust Motes & Window Rain Streaks Particles
            if (dustMotesParticles != null)
            {
                ParticleSystem.EmissionModule em = dustMotesParticles.emission;
                em.rateOverTime = _curDustRate;
                ParticleSystem.MainModule main = dustMotesParticles.main;
                main.startColor = _curDustColor;
                if (_curDustRate > 0.2f && !dustMotesParticles.isPlaying) dustMotesParticles.Play();
                else if (_curDustRate <= 0.1f && dustMotesParticles.isPlaying) dustMotesParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (windowRainParticles != null)
            {
                ParticleSystem.EmissionModule em = windowRainParticles.emission;
                em.rateOverTime = _curRainRate;
                if (_curRainRate > 0.5f && !windowRainParticles.isPlaying) windowRainParticles.Play();
                else if (_curRainRate <= 0.2f && windowRainParticles.isPlaying) windowRainParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            // Cozy Room Tone & Window Rain Ambient Beds
            if (roomToneSource != null)
            {
                roomToneSource.volume = _curRoomToneVol;
            }

            if (rainMurmurSource != null)
            {
                rainMurmurSource.volume = _curRainAudioVol;
            }
        }
    }
}
