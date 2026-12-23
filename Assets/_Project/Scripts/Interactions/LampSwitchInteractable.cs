using BedroomDoll.Systems;
using UnityEngine;

namespace BedroomDoll.Interactions
{
    /// <summary>
    /// Toggleable lamp or light fixture that implements both IInteractable and ILightZone.
    /// Compatible with Blender-imported objects prefixed with "LIGHT_".
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LampSwitchInteractable : MonoBehaviour, IInteractable, ILightZone
    {
        [Header("Light & Zone")]
        [Tooltip("Unity Light toggled by this switch. Auto-resolved from children if left unassigned.")]
        [SerializeField] private Light targetLight;
        [SerializeField] private bool startLit = true;
        [SerializeField] private bool interactable = true;
        [Tooltip("Optional override for the light zone center. Defaults to Target Light or this transform.")]
        [SerializeField] private Transform lightZoneOrigin;
        [Tooltip("When > 0, overrides Target Light range as the ILightZone radius.")]
        [Min(0f)] [SerializeField] private float zoneRadiusOverride = 0f;
        [Min(0.1f)] [SerializeField] private float fallbackRadius = 8f;

        [Header("Switchable Visuals (Optional)")]
        [SerializeField] private GameObject litVisual;
        [SerializeField] private GameObject unlitVisual;
        [SerializeField] private Renderer shadeRenderer;
        [SerializeField] private Material shadeLitMaterial;
        [SerializeField] private Material shadeUnlitMaterial;

        [Header("Interaction & Switch Noise")]
        [SerializeField] private string turnOffPrompt = "Turn Off Lamp";
        [SerializeField] private string turnOnPrompt = "Turn On Lamp";
        [Min(0f)] [SerializeField] private float clickNoiseRadius = 4f;
        [Min(0f)] [SerializeField] private float clickNoiseIntensity = 3f;

        private bool m_IsLit;
        private bool m_Initialized;

        public bool CanInteract => isActiveAndEnabled && interactable;
        public bool IsLit => m_IsLit && isActiveAndEnabled;
        public Vector3 Position => lightZoneOrigin != null
            ? lightZoneOrigin.position
            : (targetLight != null ? targetLight.transform.position : transform.position);
        public float Radius => zoneRadiusOverride > 0f
            ? zoneRadiusOverride
            : (targetLight != null ? targetLight.range : fallbackRadius);
        public float Intensity => IsLit ? (targetLight != null ? targetLight.intensity : 1f) : 0f;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
            ApplyVisualAndLightState();
            LightZoneRegistry.Register(this);
        }

        private void OnDisable()
        {
            LightZoneRegistry.Unregister(this);
        }

        public bool ContainsPoint(Vector3 point)
        {
            if (!IsLit)
            {
                return false;
            }

            float radius = Radius;
            if (radius <= 0f)
            {
                return false;
            }

            // TODO: Add line-of-sight shadow occlusion checks once bedroom walls and furniture are imported.
            return (point - Position).sqrMagnitude <= radius * radius;
        }

        public string GetPrompt()
        {
            return m_IsLit ? turnOffPrompt : turnOnPrompt;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract)
            {
                return;
            }

            SetLit(!m_IsLit);
            NoiseSystem.Emit(
                transform.position,
                clickNoiseRadius,
                clickNoiseIntensity,
                NoiseSourceType.Switch,
                gameObject);
        }

        public void SetLit(bool lit)
        {
            m_Initialized = true;
            m_IsLit = lit;
            ApplyVisualAndLightState();
        }

        private void InitializeIfNeeded()
        {
            if (targetLight == null)
            {
                targetLight = GetComponentInChildren<Light>(includeInactive: true);
            }

            if (!m_Initialized)
            {
                m_IsLit = startLit;
                m_Initialized = true;
            }
        }

        private void ApplyVisualAndLightState()
        {
            if (targetLight != null)
            {
                targetLight.enabled = m_IsLit;
            }

            if (litVisual != null)
            {
                litVisual.SetActive(m_IsLit);
            }

            if (unlitVisual != null)
            {
                unlitVisual.SetActive(!m_IsLit);
            }

            if (shadeRenderer != null)
            {
                Material targetShadeMaterial = m_IsLit ? shadeLitMaterial : shadeUnlitMaterial;
                if (targetShadeMaterial != null && shadeRenderer.sharedMaterial != targetShadeMaterial)
                {
                    shadeRenderer.sharedMaterial = targetShadeMaterial;
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            bool previewLit = Application.isPlaying ? IsLit : startLit;
            Gizmos.color = previewLit
                ? new Color(1f, 0.88f, 0.35f, 0.55f)
                : new Color(0.55f, 0.55f, 0.6f, 0.35f);
            Gizmos.DrawWireSphere(Position, Radius);
        }
    }
}
