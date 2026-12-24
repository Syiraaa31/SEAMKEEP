using BedroomDoll.Interactions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace BedroomDoll.Systems
{
    public enum RoomMood
    {
        MorningSunbeam = 0,
        GoldenHourSunset = 1,
        CozyStarlightNight = 2
    }

    /// <summary>
    /// Live 3-Mood Cinematic Lighting & Atmosphere Controller for Syira's Bedroom.
    /// Switchable in Play Mode via [F1] Morning Sunbeam (default), [F2] Golden Hour Sunset,
    /// and [F3] Cozy Starlight Night. Uses MaterialPropertyBlock exclusively for zero-GC runtime
    /// transitions and leak-free EditMode instant switching (ApplyMoodImmediate).
    /// Maintains <= 4 realtime shadow-casting lights across all moods.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoomMoodController : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [Header("Default Mood")]
        [SerializeField] private RoomMood defaultMood = RoomMood.MorningSunbeam;
        [Min(0.5f)] [SerializeField] private float transitionSpeed = 3.5f;

        [Header("Scene Lighting & Practical Lamps")]
        [SerializeField] private Light mainDirectionalLight;
        [SerializeField] private LampSwitchInteractable deskLamp;
        [SerializeField] private LampSwitchInteractable nightstandLamp;

        [Header("Atmosphere & Window Backdrop")]
        [SerializeField] private Renderer skyBackdropRenderer;
        [SerializeField] private Texture2D skyMorningTexture;
        [SerializeField] private Texture2D skyGoldenTexture;
        [SerializeField] private Texture2D skyNightTexture;
        [SerializeField] private Renderer[] sunbeamRenderers;
        [SerializeField] private Transform sunbeamPivot;
        [SerializeField] private ParticleSystem dustMotes;
        [SerializeField] private Renderer dustMotesRenderer;

        private struct MoodPreset
        {
            public Vector3 LightEuler;
            public Color LightColor;
            public float LightIntensity;
            public float ShadowStrength;

            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;

            public Color FogColor;
            public float FogStart;
            public float FogEnd;

            public Color SunbeamColor;
            public Vector3 SunbeamPivotEuler;
            public Color DustTint;
            public Color SkyTint;

            public bool DeskLampLit;
            public float DeskLampIntensity;
            public bool NightstandLampLit;
            public float NightstandLampIntensity;
        }

        private RoomMood m_CurrentMood = RoomMood.MorningSunbeam;
        private RoomMood m_TargetMood = RoomMood.MorningSunbeam;
        private float m_BlendProgress = 1f;
        private bool m_Initialized;

        private MoodPreset m_FromPreset;
        private MoodPreset m_ToPreset;

        private MaterialPropertyBlock m_SkyMpb;
        private MaterialPropertyBlock m_SunbeamMpb;
        private MaterialPropertyBlock m_DustMpb;

        private Light m_DeskPointLight;
        private Light m_NightstandPointLight;

        public RoomMood CurrentMood => m_TargetMood;

        private void Awake()
        {
            ResolveMissingReferences();
            ApplyMoodImmediate(defaultMood);
        }

        private void OnEnable()
        {
            if (!m_Initialized)
            {
                ResolveMissingReferences();
                ApplyMoodImmediate(defaultMood);
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f1Key.wasPressedThisFrame)
                {
                    SetMood(RoomMood.MorningSunbeam);
                }
                else if (kb.f2Key.wasPressedThisFrame)
                {
                    SetMood(RoomMood.GoldenHourSunset);
                }
                else if (kb.f3Key.wasPressedThisFrame)
                {
                    SetMood(RoomMood.CozyStarlightNight);
                }
            }

            if (m_BlendProgress < 1f)
            {
                float dt = Time.deltaTime;
                if (dt > 0f)
                {
                    m_BlendProgress = Mathf.Min(1f, m_BlendProgress + dt * transitionSpeed);
                    float eased = m_BlendProgress * m_BlendProgress * (3f - 2f * m_BlendProgress);
                    ApplyBlendedPreset(m_FromPreset, m_ToPreset, eased, m_TargetMood);

                    if (m_BlendProgress >= 1f)
                    {
                        m_CurrentMood = m_TargetMood;
                    }
                }
            }
        }

        /// <summary>
        /// Smoothly transitions to the chosen lighting mood during Play Mode.
        /// </summary>
        public void SetMood(RoomMood mood)
        {
            ResolveMissingReferences();
            EnsurePropertyBlocks();

            if (!Application.isPlaying)
            {
                ApplyMoodImmediate(mood);
                return;
            }

            if (m_Initialized && m_TargetMood == mood && m_BlendProgress >= 1f)
            {
                return;
            }

            m_FromPreset = CaptureLivePreset();
            m_ToPreset = GetPreset(mood);
            m_TargetMood = mood;
            m_BlendProgress = 0f;
            m_Initialized = true;

            // Update discrete practical lamp states & sky texture right as the mood shifts.
            ApplyLampStates(m_ToPreset);
            ApplySkyTexture(mood, m_ToPreset.SkyTint);
        }

        /// <summary>
        /// EditMode-safe and runtime-safe instant mood application (zero .material leaks, zero GC).
        /// </summary>
        public void ApplyMoodImmediate(RoomMood mood)
        {
            ResolveMissingReferences();
            EnsurePropertyBlocks();

            MoodPreset preset = GetPreset(mood);
            m_CurrentMood = mood;
            m_TargetMood = mood;
            m_FromPreset = preset;
            m_ToPreset = preset;
            m_BlendProgress = 1f;
            m_Initialized = true;

            ApplyLampStates(preset);
            ApplySkyTexture(mood, preset.SkyTint);
            ApplyBlendedPreset(preset, preset, 1f, mood);
        }

        public static string GetMoodDisplayName(RoomMood mood)
        {
            switch (mood)
            {
                case RoomMood.MorningSunbeam: return "Morning Sunbeam";
                case RoomMood.GoldenHourSunset: return "Golden Hour";
                case RoomMood.CozyStarlightNight: return "Starlight Night";
                default: return "Morning Sunbeam";
            }
        }

        private void ApplyBlendedPreset(MoodPreset a, MoodPreset b, float t, RoomMood targetMood)
        {
            // 1. Main Directional Light (sun or moonlight)
            if (mainDirectionalLight != null)
            {
                mainDirectionalLight.transform.rotation = Quaternion.Slerp(
                    Quaternion.Euler(a.LightEuler),
                    Quaternion.Euler(b.LightEuler),
                    t);
                mainDirectionalLight.color = Color.Lerp(a.LightColor, b.LightColor, t);
                mainDirectionalLight.intensity = Mathf.Lerp(a.LightIntensity, b.LightIntensity, t);
                mainDirectionalLight.shadowStrength = Mathf.Lerp(a.ShadowStrength, b.ShadowStrength, t);
                mainDirectionalLight.shadows = LightShadows.Soft;
                RenderSettings.sun = mainDirectionalLight;
            }

            // 2. Trilight Ambient & subtle depth Fog
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(a.AmbientSky, b.AmbientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(a.AmbientGround, b.AmbientGround, t);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(a.FogColor, b.FogColor, t);
            RenderSettings.fogStartDistance = Mathf.Lerp(a.FogStart, b.FogStart, t);
            RenderSettings.fogEndDistance = Mathf.Lerp(a.FogEnd, b.FogEnd, t);

            // 3. Soft Volumetric Window Sunbeam Shafts (MaterialPropertyBlock — zero material leaks)
            Color beamCol = Color.Lerp(a.SunbeamColor, b.SunbeamColor, t);
            if (sunbeamPivot != null)
            {
                sunbeamPivot.localRotation = Quaternion.Slerp(
                    Quaternion.Euler(a.SunbeamPivotEuler),
                    Quaternion.Euler(b.SunbeamPivotEuler),
                    t);
            }

            if (sunbeamRenderers != null && sunbeamRenderers.Length > 0)
            {
                m_SunbeamMpb.SetColor(BaseColorId, beamCol);
                bool showBeams = beamCol.a > 0.005f;
                for (int i = 0; i < sunbeamRenderers.Length; i++)
                {
                    Renderer r = sunbeamRenderers[i];
                    if (r == null)
                    {
                        continue;
                    }

                    r.enabled = showBeams;
                    r.SetPropertyBlock(m_SunbeamMpb);
                }
            }

            // 4. Floating Dust Motes tint (MaterialPropertyBlock + ParticleSystem startColor)
            Color dustCol = Color.Lerp(a.DustTint, b.DustTint, t);
            if (dustMotes != null)
            {
                ParticleSystem.MainModule main = dustMotes.main;
                main.startColor = dustCol;
            }

            if (dustMotesRenderer != null)
            {
                m_DustMpb.SetColor(BaseColorId, dustCol);
                dustMotesRenderer.SetPropertyBlock(m_DustMpb);
            }

            // 5. Exterior Window Sky tint
            Color skyTint = Color.Lerp(a.SkyTint, b.SkyTint, t);
            ApplySkyTexture(targetMood, skyTint);

            // 6. Smooth practical lamp intensity balancing
            if (m_DeskPointLight != null)
            {
                m_DeskPointLight.intensity = Mathf.Lerp(a.DeskLampIntensity, b.DeskLampIntensity, t);
            }

            if (m_NightstandPointLight != null)
            {
                m_NightstandPointLight.intensity = Mathf.Lerp(a.NightstandLampIntensity, b.NightstandLampIntensity, t);
            }
        }

        private void ApplyLampStates(MoodPreset preset)
        {
            if (deskLamp != null)
            {
                deskLamp.SetLit(preset.DeskLampLit);
            }

            if (nightstandLamp != null)
            {
                nightstandLamp.SetLit(preset.NightstandLampLit);
            }
        }

        private void ApplySkyTexture(RoomMood mood, Color tint)
        {
            if (skyBackdropRenderer == null)
            {
                return;
            }

            Texture2D tex = mood switch
            {
                RoomMood.GoldenHourSunset => skyGoldenTexture != null ? skyGoldenTexture : skyMorningTexture,
                RoomMood.CozyStarlightNight => skyNightTexture != null ? skyNightTexture : skyMorningTexture,
                _ => skyMorningTexture
            };

            if (tex != null)
            {
                m_SkyMpb.SetTexture(BaseMapId, tex);
            }

            m_SkyMpb.SetColor(BaseColorId, tint);
            skyBackdropRenderer.SetPropertyBlock(m_SkyMpb);
        }

        private MoodPreset CaptureLivePreset()
        {
            MoodPreset fallback = GetPreset(m_CurrentMood);
            return new MoodPreset
            {
                LightEuler = mainDirectionalLight != null ? mainDirectionalLight.transform.eulerAngles : fallback.LightEuler,
                LightColor = mainDirectionalLight != null ? mainDirectionalLight.color : fallback.LightColor,
                LightIntensity = mainDirectionalLight != null ? mainDirectionalLight.intensity : fallback.LightIntensity,
                ShadowStrength = mainDirectionalLight != null ? mainDirectionalLight.shadowStrength : fallback.ShadowStrength,
                AmbientSky = RenderSettings.ambientSkyColor,
                AmbientEquator = RenderSettings.ambientEquatorColor,
                AmbientGround = RenderSettings.ambientGroundColor,
                FogColor = RenderSettings.fogColor,
                FogStart = RenderSettings.fogStartDistance,
                FogEnd = RenderSettings.fogEndDistance,
                SunbeamColor = m_SunbeamMpb != null ? m_SunbeamMpb.GetColor(BaseColorId) : fallback.SunbeamColor,
                SunbeamPivotEuler = sunbeamPivot != null ? sunbeamPivot.localEulerAngles : fallback.SunbeamPivotEuler,
                DustTint = m_DustMpb != null ? m_DustMpb.GetColor(BaseColorId) : fallback.DustTint,
                SkyTint = fallback.SkyTint,
                DeskLampLit = deskLamp != null ? deskLamp.IsLit : fallback.DeskLampLit,
                DeskLampIntensity = m_DeskPointLight != null ? m_DeskPointLight.intensity : fallback.DeskLampIntensity,
                NightstandLampLit = nightstandLamp != null ? nightstandLamp.IsLit : fallback.NightstandLampLit,
                NightstandLampIntensity = m_NightstandPointLight != null ? m_NightstandPointLight.intensity : fallback.NightstandLampIntensity
            };
        }

        private static MoodPreset GetPreset(RoomMood mood)
        {
            switch (mood)
            {
                case RoomMood.GoldenHourSunset:
                    return new MoodPreset
                    {
                        LightEuler = new Vector3(24f, 196f, 0f),
                        LightColor = new Color(1.00f, 0.67f, 0.36f),
                        LightIntensity = 2.45f,
                        ShadowStrength = 0.78f,
                        AmbientSky = new Color(0.50f, 0.36f, 0.48f),
                        AmbientEquator = new Color(0.58f, 0.35f, 0.24f),
                        AmbientGround = new Color(0.22f, 0.13f, 0.10f),
                        FogColor = new Color(0.68f, 0.43f, 0.30f),
                        FogStart = 24f,
                        FogEnd = 92f,
                        SunbeamColor = new Color(1.00f, 0.70f, 0.34f, 0.22f),
                        SunbeamPivotEuler = new Vector3(0f, 14f, 0f),
                        DustTint = new Color(1.00f, 0.78f, 0.42f, 0.84f),
                        SkyTint = new Color(1.04f, 0.96f, 0.88f, 1f),
                        DeskLampLit = true,
                        DeskLampIntensity = 18f,
                        NightstandLampLit = true,
                        NightstandLampIntensity = 16f
                    };

                case RoomMood.CozyStarlightNight:
                    return new MoodPreset
                    {
                        LightEuler = new Vector3(38f, 172f, 0f),
                        LightColor = new Color(0.54f, 0.70f, 0.96f),
                        LightIntensity = 1.05f,
                        ShadowStrength = 0.82f,
                        AmbientSky = new Color(0.18f, 0.24f, 0.39f),
                        AmbientEquator = new Color(0.12f, 0.16f, 0.26f),
                        AmbientGround = new Color(0.07f, 0.08f, 0.13f),
                        FogColor = new Color(0.09f, 0.12f, 0.22f),
                        FogStart = 24f,
                        FogEnd = 88f,
                        SunbeamColor = new Color(0.58f, 0.75f, 1.00f, 0.11f),
                        SunbeamPivotEuler = new Vector3(0f, -6f, 0f),
                        DustTint = new Color(0.80f, 0.88f, 1.00f, 0.56f),
                        SkyTint = new Color(1.00f, 1.00f, 1.05f, 1f),
                        DeskLampLit = true,
                        DeskLampIntensity = 25f,
                        NightstandLampLit = true,
                        NightstandLampIntensity = 28f
                    };

                case RoomMood.MorningSunbeam:
                default:
                    return new MoodPreset
                    {
                        LightEuler = new Vector3(34f, 162f, 0f),
                        LightColor = new Color(1.00f, 0.95f, 0.82f),
                        LightIntensity = 2.25f,
                        ShadowStrength = 0.72f,
                        AmbientSky = new Color(0.55f, 0.68f, 0.84f),
                        AmbientEquator = new Color(0.58f, 0.50f, 0.42f),
                        AmbientGround = new Color(0.28f, 0.21f, 0.16f),
                        FogColor = new Color(0.86f, 0.81f, 0.73f),
                        FogStart = 28f,
                        FogEnd = 98f,
                        SunbeamColor = new Color(1.00f, 0.94f, 0.74f, 0.18f),
                        SunbeamPivotEuler = new Vector3(0f, -12f, 0f),
                        DustTint = new Color(1.00f, 0.94f, 0.72f, 0.76f),
                        SkyTint = Color.white,
                        DeskLampLit = true,
                        DeskLampIntensity = 10f,
                        NightstandLampLit = false,
                        NightstandLampIntensity = 24f
                    };
            }
        }

        private void ResolveMissingReferences()
        {
            if (mainDirectionalLight == null)
            {
                mainDirectionalLight = RenderSettings.sun;
            }

            if (deskLamp != null && m_DeskPointLight == null)
            {
                m_DeskPointLight = deskLamp.GetComponentInChildren<Light>(includeInactive: true);
            }

            if (nightstandLamp != null && m_NightstandPointLight == null)
            {
                m_NightstandPointLight = nightstandLamp.GetComponentInChildren<Light>(includeInactive: true);
            }

            if (dustMotes != null && dustMotesRenderer == null)
            {
                dustMotesRenderer = dustMotes.GetComponent<Renderer>();
            }
        }

        private void EnsurePropertyBlocks()
        {
            if (m_SkyMpb == null) m_SkyMpb = new MaterialPropertyBlock();
            if (m_SunbeamMpb == null) m_SunbeamMpb = new MaterialPropertyBlock();
            if (m_DustMpb == null) m_DustMpb = new MaterialPropertyBlock();
        }
    }
}
