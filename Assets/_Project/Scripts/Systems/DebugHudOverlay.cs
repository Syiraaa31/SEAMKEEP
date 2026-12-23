using BedroomDoll.AI;
using BedroomDoll.Player;
using UnityEngine;

namespace BedroomDoll.Systems
{
    /// <summary>
    /// Minimal IMGUI debug readout showing the Sleep Meter, active [E] interact prompt,
    /// player light-zone exposure, last emitted noise event, and ShadowEntityAI state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DebugHudOverlay : MonoBehaviour
    {
        [Header("References (Optional Auto-Find)")]
        [SerializeField] private ChildSleepSystem sleepSystem;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private ShadowEntityAI shadowEntity;

        [Header("Display")]
        [SerializeField] private bool showOverlay = true;
        [Min(0f)] [SerializeField] private float playerLightProbeHeight = 0.7f;

        private Texture2D m_WhiteTexture;
        private GUIStyle m_HeaderStyle;
        private GUIStyle m_LabelStyle;
        private GUIStyle m_StatusStyle;
        private GUIStyle m_PromptStyle;
        private GUIStyle m_CaughtBannerStyle;
        private bool m_HasLastNoise;
        private NoiseEvent m_LastNoise;

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            NoiseSystem.NoiseEmitted += HandleNoiseEmitted;

            if (NoiseSystem.LastEvent.HasValue)
            {
                m_LastNoise = NoiseSystem.LastEvent.Value;
                m_HasLastNoise = true;
            }
        }

        private void OnDisable()
        {
            NoiseSystem.NoiseEmitted -= HandleNoiseEmitted;
        }

        private void OnDestroy()
        {
            if (m_WhiteTexture != null)
            {
                Destroy(m_WhiteTexture);
                m_WhiteTexture = null;
            }
        }

        private void OnGUI()
        {
            if (!showOverlay)
            {
                return;
            }

            EnsureGuiResources();
            DrawStatusPanel();
            DrawInteractPrompt();
            DrawCaughtNotice();
        }

        private void DrawStatusPanel()
        {
            const float panelX = 16f;
            const float panelY = 16f;
            const float panelWidth = 356f;
            const float panelHeight = 152f;
            const float pad = 12f;

            DrawSolidRect(new Rect(panelX, panelY, panelWidth, panelHeight), new Color(0.08f, 0.09f, 0.12f, 0.82f));

            float innerX = panelX + pad;
            float innerWidth = panelWidth - pad * 2f;
            float y = panelY + 10f;

            if (sleepSystem != null)
            {
                string awakeSuffix = sleepSystem.IsAwake ? "  [AWAKE!]" : string.Empty;
                m_HeaderStyle.normal.textColor = sleepSystem.IsAwake
                    ? new Color(1f, 0.35f, 0.30f)
                    : new Color(0.95f, 0.95f, 0.97f);
                GUI.Label(
                    new Rect(innerX, y, innerWidth, 20f),
                    $"SLEEP METER: {sleepSystem.Agitation:0.0} / {sleepSystem.MaxAgitation:0}{awakeSuffix}",
                    m_HeaderStyle);

                y += 22f;
                Rect barBg = new Rect(innerX, y, innerWidth, 16f);
                DrawSolidRect(barBg, new Color(0.20f, 0.22f, 0.27f, 1f));

                float fillRatio = sleepSystem.NormalizedAgitation;
                if (fillRatio > 0f)
                {
                    Color fillColor = sleepSystem.IsAwake
                        ? new Color(0.95f, 0.25f, 0.22f, 1f)
                        : (fillRatio < 0.5f
                            ? Color.Lerp(new Color(0.26f, 0.72f, 0.92f, 1f), new Color(0.96f, 0.78f, 0.24f, 1f), fillRatio * 2f)
                            : Color.Lerp(new Color(0.96f, 0.78f, 0.24f, 1f), new Color(0.95f, 0.30f, 0.22f, 1f), (fillRatio - 0.5f) * 2f));
                    DrawSolidRect(new Rect(barBg.x, barBg.y, barBg.width * fillRatio, barBg.height), fillColor);
                }

                y += 24f;
            }
            else
            {
                m_HeaderStyle.normal.textColor = new Color(0.85f, 0.65f, 0.35f);
                GUI.Label(new Rect(innerX, y, innerWidth, 20f), "SLEEP METER: No ChildSleepSystem", m_HeaderStyle);
                y += 46f;
            }

            // Light Zone status
            if (playerTransform != null)
            {
                Vector3 probePoint = playerTransform.position + Vector3.up * playerLightProbeHeight;
                bool isLit = LightZoneRegistry.IsPointLit(probePoint);
                m_StatusStyle.normal.textColor = isLit
                    ? new Color(1f, 0.88f, 0.38f)
                    : new Color(0.62f, 0.76f, 0.92f);
                GUI.Label(
                    new Rect(innerX, y, innerWidth, 20f),
                    isLit ? "Light Zone: IN LIT ZONE" : "Light Zone: IN SHADOW",
                    m_StatusStyle);
            }
            else
            {
                m_StatusStyle.normal.textColor = new Color(0.75f, 0.75f, 0.78f);
                GUI.Label(new Rect(innerX, y, innerWidth, 20f), "Light Zone: N/A (No Player)", m_StatusStyle);
            }

            y += 22f;

            // Last emitted noise event
            string noiseText;
            if (m_HasLastNoise)
            {
                float age = Mathf.Max(0f, Time.time - m_LastNoise.Timestamp);
                noiseText = $"Last Noise: {m_LastNoise.SourceType} | Int {m_LastNoise.Intensity:0.0} | R {m_LastNoise.Radius:0.0}u | {age:0.0}s";
            }
            else
            {
                noiseText = "Last Noise: None";
            }

            GUI.Label(new Rect(innerX, y, innerWidth, 20f), noiseText, m_LabelStyle);

            y += 22f;

            // Shadow Entity AI status
            if (shadowEntity != null)
            {
                EntityAIState aiState = shadowEntity.CurrentState;
                float dist = shadowEntity.DistanceToPlayer;
                string distText = (!float.IsInfinity(dist) && !float.IsNaN(dist)) ? $"{dist:0.0}u" : "N/A";
                string wakeSuffix = shadowEntity.IsWakeBoostActive ? " [WAKE]" : string.Empty;

                m_StatusStyle.normal.textColor = aiState switch
                {
                    EntityAIState.Patrol => new Color(0.70f, 0.78f, 0.90f),
                    EntityAIState.Investigate => new Color(0.98f, 0.76f, 0.28f),
                    EntityAIState.Chase => new Color(1.00f, 0.34f, 0.28f),
                    EntityAIState.LightRecoil => new Color(0.45f, 0.92f, 0.98f),
                    EntityAIState.Caught => new Color(1.00f, 0.22f, 0.22f),
                    _ => new Color(0.85f, 0.85f, 0.88f)
                };

                GUI.Label(
                    new Rect(innerX, y, innerWidth, 20f),
                    $"Entity AI: {aiState} | Dist {distText}{wakeSuffix}",
                    m_StatusStyle);
            }
            else
            {
                m_LabelStyle.normal.textColor = new Color(0.70f, 0.72f, 0.76f);
                GUI.Label(new Rect(innerX, y, innerWidth, 20f), "Entity AI: None", m_LabelStyle);
                m_LabelStyle.normal.textColor = new Color(0.86f, 0.88f, 0.92f);
            }
        }

        private void DrawCaughtNotice()
        {
            if (shadowEntity == null || shadowEntity.CurrentState != EntityAIState.Caught)
            {
                return;
            }

            const float bannerWidth = 420f;
            const float bannerHeight = 56f;
            Rect bannerRect = new Rect(
                (Screen.width - bannerWidth) * 0.5f,
                (Screen.height - bannerHeight) * 0.5f - 40f,
                bannerWidth,
                bannerHeight);

            DrawSolidRect(bannerRect, new Color(0.24f, 0.04f, 0.05f, 0.92f));
            GUI.Label(bannerRect, "CAUGHT! Press [R] to Reset", m_CaughtBannerStyle);
        }

        private void DrawInteractPrompt()
        {
            if (playerInteractor == null)
            {
                return;
            }

            string prompt = playerInteractor.CurrentPrompt;
            if (string.IsNullOrEmpty(prompt))
            {
                return;
            }

            const float promptWidth = 300f;
            const float promptHeight = 36f;
            Rect promptRect = new Rect(
                (Screen.width - promptWidth) * 0.5f,
                Screen.height - 84f,
                promptWidth,
                promptHeight);

            DrawSolidRect(promptRect, new Color(0.08f, 0.09f, 0.12f, 0.85f));
            GUI.Label(promptRect, $"[E] {prompt}", m_PromptStyle);
        }

        private void HandleNoiseEmitted(NoiseEvent noiseEvent)
        {
            m_LastNoise = noiseEvent;
            m_HasLastNoise = true;
        }

        private void ResolveReferences()
        {
            if (sleepSystem == null)
            {
                sleepSystem = GetComponent<ChildSleepSystem>();
                if (sleepSystem == null)
                {
                    sleepSystem = FindFirstObjectByType<ChildSleepSystem>();
                }
            }

            if (playerInteractor == null)
            {
                playerInteractor = FindFirstObjectByType<PlayerInteractor>();
            }

            if (playerTransform == null)
            {
                if (playerInteractor != null)
                {
                    playerTransform = playerInteractor.transform;
                }
                else
                {
                    GameObject playerGo = GameObject.FindWithTag("Player");
                    if (playerGo != null)
                    {
                        playerTransform = playerGo.transform;
                    }
                }
            }

            if (shadowEntity == null)
            {
                shadowEntity = FindFirstObjectByType<ShadowEntityAI>();
            }
        }

        private void EnsureGuiResources()
        {
            if (m_WhiteTexture == null)
            {
                m_WhiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                m_WhiteTexture.SetPixel(0, 0, Color.white);
                m_WhiteTexture.Apply();
            }

            if (m_HeaderStyle == null)
            {
                m_HeaderStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
            }

            if (m_StatusStyle == null)
            {
                m_StatusStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
            }

            if (m_LabelStyle == null)
            {
                m_LabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    alignment = TextAnchor.MiddleLeft
                };
                m_LabelStyle.normal.textColor = new Color(0.86f, 0.88f, 0.92f);
            }

            if (m_PromptStyle == null)
            {
                m_PromptStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                m_PromptStyle.normal.textColor = new Color(0.98f, 0.96f, 0.86f);
            }

            if (m_CaughtBannerStyle == null)
            {
                m_CaughtBannerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 20,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                m_CaughtBannerStyle.normal.textColor = new Color(1f, 0.90f, 0.86f);
            }
        }

        private void DrawSolidRect(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, m_WhiteTexture);
            GUI.color = previous;
        }
    }
}
