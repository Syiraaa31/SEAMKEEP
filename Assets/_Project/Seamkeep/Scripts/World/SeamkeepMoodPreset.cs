using Seamkeep.Core;
using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Data-driven Eye-Comfort Lighting, Atmosphere, Post-FX & Ambient Audio preset
    /// for SEAMKEEP's 4 Living House Moods (Morning, Evening, Night, Rain).
    /// Calibrated strictly to Docs/SEAMKEEP_VISUAL_STYLE_GUIDE.md (soft shadows 0.55-0.72,
    /// generous ambient bounce fill, gentle ACES dynamic range, zero eye-straining black crush).
    /// </summary>
    [CreateAssetMenu(fileName = "Mood_Preset", menuName = "Seamkeep/Atmosphere Mood Preset")]
    public sealed class SeamkeepMoodPreset : ScriptableObject
    {
        [Header("Identity")]
        public SeamkeepMoodKind moodKind = SeamkeepMoodKind.Evening;
        public string displayBadge = "Sore \u00B7 Evening";

        [Header("Directional Window Light (Max 1 Shadow Caster)")]
        public Vector3 sunEulerAngles = new Vector3(24f, 152f, 0f);
        public Color sunColor = new Color(1.00f, 0.80f, 0.56f);
        public float sunIntensity = 2.05f;
        [Range(0.45f, 0.75f)] public float sunShadowStrength = 0.62f;

        [Header("Soft Eye-Comfort Trilight Ambient Fill")]
        public Color ambientSkyColor = new Color(0.54f, 0.58f, 0.68f);
        public Color ambientEquatorColor = new Color(0.64f, 0.55f, 0.46f);
        public Color ambientGroundColor = new Color(0.42f, 0.36f, 0.30f);

        [Header("Window Sky Backdrop & Soft Non-Shadow Bounce")]
        public Color cameraClearColor = new Color(0.32f, 0.38f, 0.52f);
        public Color windowSkyBaseColor = new Color(0.65f, 0.56f, 0.52f);
        public Color windowSkyEmission = new Color(1.55f, 1.08f, 0.72f);
        public Color windowBounceColor = new Color(1.00f, 0.82f, 0.62f);
        public float windowBounceIntensity = 36f;

        [Header("Practical Lamps (Max 2 Local Shadow Casters + Non-Shadow Warm Fills)")]
        public float deskSpotIntensity = 38f;
        public float deskSpotShadowStrength = 0.60f;
        public float deskBounceIntensity = 18f;
        public float nightstandSpotIntensity = 32f;
        public float nightstandSpotShadowStrength = 0.58f;
        public float nightstandBounceIntensity = 18f;
        public float ceilingFillIntensity = 22f;
        public Color ceilingFillColor = new Color(1.00f, 0.88f, 0.72f);
        public float underBedBaseFillIntensity = 16f;
        public Color underBedBaseFillColor = new Color(1.00f, 0.80f, 0.52f);
        public float lampEmissiveScale = 1.0f;
        public float fairyLightsEmissiveScale = 1.0f;

        [Header("Eye-Comfort URP Post-Processing (Zero Grain / Zero CA)")]
        public float postExposure = 0.14f;
        public float contrast = 6.0f;
        public float saturation = 6.0f;
        public Color colorFilter = Color.white;
        public float bloomThreshold = 1.16f;
        public float bloomIntensity = 0.26f;
        public float bloomScatter = 0.62f;
        public float vignetteIntensity = 0.14f;

        [Header("Atmospheric VFX & Ambient Audio")]
        public float dustMotesRate = 24f;
        public Color dustMotesColor = new Color(1.00f, 0.92f, 0.74f, 0.42f);
        public float rainStreaksRate = 0f;
        public float rainGlassAlpha = 0f;
        public float roomToneVolume = 0.24f;
        public float rainAudioVolume = 0f;
    }
}
