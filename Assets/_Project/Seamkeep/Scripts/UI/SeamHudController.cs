using System;
using Seamkeep.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seamkeep.UI
{
    /// <summary>
    /// SEAMKEEP Phase 4R-1.5B — Clean Diegetic UI Controller (URP Canvas + CanvasGroup + TextMeshPro, 0 B/frame GC).
    /// Visual direction: Warm handcrafted storybook cream-paper badges with linen stitching border,
    /// crisp espresso-charcoal typography (>= 7:1 contrast), and golden-terracotta Hold fill bar
    /// matching Soft Semi-Realism (replaces legacy Sprint 1 dark bottom control bar).
    ///
    /// Features:
    /// 1. Auto-fading soft controls hint pill (fades out 5s after player starts moving; toggleable via [F1]).
    /// 2. Diegetic interaction prompt badge subscribing to SeamInteractableFocusedEvent (with Hold fill bar).
    /// 3. Quiet-Mode clean screen subscribing to SeamQuietModeChangedEvent (fades entire HUD to 0 alpha).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamHudController : MonoBehaviour
    {
        private const string ControlsHintCopy = "WASD Move   \u00B7   Shift Run   \u00B7   Ctrl Crouch   \u00B7   Space Jump / Climb   \u00B7   [F1] Hide Hints";
        private const float ControlsAutoFadeDelaySec = 5.0f;
        private const float ControlsFadeSpeed = 4.5f;
        private const float PromptFadeSpeed = 9.0f;
        private const float QuietFadeSpeed = 5.0f;

        // Soft Semi-Realism Cream-Paper Palette Tokens (Zero heavy dark black bars!)
        private static readonly Color ColCreamPaper = new Color(0.976f, 0.953f, 0.906f, 0.95f);
        private static readonly Color ColCreamPaperSoft = new Color(0.972f, 0.945f, 0.896f, 0.90f);
        private static readonly Color ColKeycapFill = new Color(0.922f, 0.855f, 0.745f, 1.00f);
        private static readonly Color ColLinenBorder = new Color(0.710f, 0.616f, 0.498f, 0.72f);
        private static readonly Color ColWarmShadow = new Color(0.200f, 0.145f, 0.100f, 0.28f);
        private static readonly Color ColCharcoalInk = new Color(0.157f, 0.122f, 0.098f, 1.00f);
        private static readonly Color ColSecondaryInk = new Color(0.267f, 0.212f, 0.169f, 0.96f);
        private static readonly Color ColHoldTrack = new Color(0.863f, 0.808f, 0.722f, 0.94f);
        private static readonly Color ColHoldFillGold = new Color(0.855f, 0.533f, 0.220f, 1.00f);

        private static SeamHudController _instance;

        public static SeamHudController Instance => _instance;

        // Runtime Canvas Hierarchy
        private Canvas _canvas;
        private CanvasGroup _rootCanvasGroup;
        private CanvasGroup _controlsCanvasGroup;
        private CanvasGroup _promptCanvasGroup;
        private RectTransform _promptCardRect;
        private TextMeshProUGUI _controlsHintText;
        private TextMeshProUGUI _promptKeyText;
        private TextMeshProUGUI _promptActionText;
        private GameObject _holdBarContainer;
        private UnityEngine.UI.Image _holdBarFillImage;
        private RectTransform _controlsPillRect;

        // Procedurally generated 9-sliced rounded pill sprite (built once in Awake, disposed in OnDestroy)
        private Texture2D _pillTexture;
        private Sprite _pillSprite;

        // Pure scalar runtime state (0 B/frame GC in Update!)
        private bool _playerStartedMoving;
        private float _timeSinceFirstMove;
        private bool _controlsManualToggleActive;
        private bool _controlsManualVisible = true;
        private bool _isQuietMode;

        private bool _hasPromptTarget;
        private string _cachedPromptKey = string.Empty;
        private string _cachedPromptLabel = string.Empty;
        private bool _cachedPromptIsHold;
        private float _promptBaseY = 104f;
        private float _promptLiftOffset;

        public bool IsControlsHintVisible => _controlsCanvasGroup != null && _controlsCanvasGroup.alpha > 0.02f;
        public bool IsInteractionPromptVisible => _promptCanvasGroup != null && _promptCanvasGroup.alpha > 0.02f;
        public bool IsQuietModeActive => _isQuietMode;
        public float RootHudAlpha => _rootCanvasGroup != null ? _rootCanvasGroup.alpha : 0f;
        public RectTransform ControlsPillRect => _controlsPillRect;
        public RectTransform PromptCardRect => _promptCardRect;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticForDomainReloadOff()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureDiegeticHud()
        {
            EnsureCreated();
        }

        public static SeamHudController EnsureCreated()
        {
            if (_instance != null) return _instance;

            SeamHudController existing = FindFirstObjectByType<SeamHudController>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            GameObject go = new GameObject("Seamkeep_DiegeticHUD");
            _instance = go.AddComponent<SeamHudController>();
            DontDestroyOnLoad(go);
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);

            CreateRoundedPillSprite();
            BuildDiegeticCanvasHierarchy();
        }

        private void OnEnable()
        {
            SeamEventBus.Subscribe<SeamInteractableFocusedEvent>(HandleInteractableFocused);
            SeamEventBus.Subscribe<SeamQuietModeChangedEvent>(HandleQuietModeChanged);

            if (SeamGameBootstrap.IsInitialized)
            {
                _isQuietMode = SeamGameBootstrap.WorldState.IsInQuietMode;
            }
        }

        private void OnDisable()
        {
            SeamEventBus.Unsubscribe<SeamInteractableFocusedEvent>(HandleInteractableFocused);
            SeamEventBus.Unsubscribe<SeamQuietModeChangedEvent>(HandleQuietModeChanged);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            if (_pillSprite != null)
            {
                Destroy(_pillSprite);
                _pillSprite = null;
            }

            if (_pillTexture != null)
            {
                Destroy(_pillTexture);
                _pillTexture = null;
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dt <= 0f) return;

            PollHudInput(dt);
            UpdateCanvasAlphas(dt);
        }

        /// <summary>
        /// Explicitly snaps HUD visual alphas immediately (used by automated screenshot verification).
        /// </summary>
        public void SnapVisualStateNow()
        {
            if (_rootCanvasGroup != null)
            {
                _rootCanvasGroup.alpha = _isQuietMode ? 0f : 1f;
            }

            if (_promptCanvasGroup != null)
            {
                _promptCanvasGroup.alpha = _hasPromptTarget ? 1f : 0f;
            }

            if (_promptCardRect != null)
            {
                _promptLiftOffset = _hasPromptTarget ? 0f : -10f;
                Vector2 pos = _promptCardRect.anchoredPosition;
                pos.y = _promptBaseY + _promptLiftOffset;
                _promptCardRect.anchoredPosition = pos;
            }

            if (_controlsCanvasGroup != null)
            {
                bool showControls = ShouldShowControlsHint();
                _controlsCanvasGroup.alpha = showControls ? 1f : 0f;
            }
        }

        public void SetControlsHintVisible(bool visible)
        {
            _controlsManualToggleActive = true;
            _controlsManualVisible = visible;
        }

        private void PollHudInput(float dt)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f1Key.wasPressedThisFrame)
                {
                    bool currentlyVisible = ShouldShowControlsHint();
                    _controlsManualToggleActive = true;
                    _controlsManualVisible = !currentlyVisible;
                }

                if (!_playerStartedMoving)
                {
                    if (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed
                        || kb.upArrowKey.isPressed || kb.downArrowKey.isPressed || kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed)
                    {
                        _playerStartedMoving = true;
                        _timeSinceFirstMove = 0f;
                    }
                }
            }

            if (!_playerStartedMoving)
            {
                Gamepad gp = Gamepad.current;
                if (gp != null && gp.leftStick.ReadValue().sqrMagnitude > 0.04f)
                {
                    _playerStartedMoving = true;
                    _timeSinceFirstMove = 0f;
                }
            }

            if (_playerStartedMoving && !_controlsManualToggleActive)
            {
                _timeSinceFirstMove += dt;
            }
        }

        private bool ShouldShowControlsHint()
        {
            if (_controlsManualToggleActive) return _controlsManualVisible;
            if (!_playerStartedMoving) return true;
            return _timeSinceFirstMove < ControlsAutoFadeDelaySec;
        }

        private void UpdateCanvasAlphas(float dt)
        {
            // 1. Quiet Mode clean-screen master fade
            if (_rootCanvasGroup != null)
            {
                float targetRoot = _isQuietMode ? 0f : 1f;
                _rootCanvasGroup.alpha = Mathf.MoveTowards(_rootCanvasGroup.alpha, targetRoot, QuietFadeSpeed * dt);
            }

            // 2. Soft controls hint pill fade (5s after moving, or [F1] toggle)
            if (_controlsCanvasGroup != null)
            {
                float targetControls = ShouldShowControlsHint() ? 1f : 0f;
                _controlsCanvasGroup.alpha = Mathf.MoveTowards(_controlsCanvasGroup.alpha, targetControls, ControlsFadeSpeed * dt);
            }

            // 3. Diegetic interaction prompt badge fade + gentle vertical rise
            if (_promptCanvasGroup != null)
            {
                float targetPrompt = _hasPromptTarget ? 1f : 0f;
                _promptCanvasGroup.alpha = Mathf.MoveTowards(_promptCanvasGroup.alpha, targetPrompt, PromptFadeSpeed * dt);
            }

            if (_promptCardRect != null)
            {
                float targetLift = _hasPromptTarget ? 0f : -10f;
                _promptLiftOffset = Mathf.Lerp(_promptLiftOffset, targetLift, 1f - Mathf.Exp(-14f * dt));
                Vector2 anchored = _promptCardRect.anchoredPosition;
                anchored.y = _promptBaseY + _promptLiftOffset;
                _promptCardRect.anchoredPosition = anchored;
            }
        }

        private void HandleInteractableFocused(SeamInteractableFocusedEvent evt)
        {
            if (!evt.HasTarget || !evt.canInteract)
            {
                _hasPromptTarget = false;
                if (_holdBarFillImage != null) _holdBarFillImage.fillAmount = 0f;
                return;
            }

            _hasPromptTarget = true;

            if (_promptKeyText != null && (!string.Equals(_cachedPromptKey, evt.promptKey, StringComparison.Ordinal) || _cachedPromptIsHold != evt.isHold))
            {
                _cachedPromptKey = evt.promptKey;
                _cachedPromptIsHold = evt.isHold;
                _promptKeyText.text = evt.isHold ? ("Hold " + evt.promptKey) : evt.promptKey;
            }

            if (_promptActionText != null && !string.Equals(_cachedPromptLabel, evt.promptLabel, StringComparison.Ordinal))
            {
                _cachedPromptLabel = evt.promptLabel;
                _promptActionText.text = evt.promptLabel;
            }

            if (_holdBarContainer != null && _holdBarContainer.activeSelf != evt.isHold)
            {
                _holdBarContainer.SetActive(evt.isHold);
            }

            if (_holdBarFillImage != null)
            {
                _holdBarFillImage.fillAmount = evt.isHold ? evt.holdProgress : 0f;
            }
        }

        private void HandleQuietModeChanged(SeamQuietModeChangedEvent evt)
        {
            _isQuietMode = evt.isResting;
        }

        // =====================================================================
        // Procedural Soft Semi-Realism Rounded-Pill 9-Slice Sprite + uGUI Setup
        // =====================================================================
        private void CreateRoundedPillSprite()
        {
            const int size = 64;
            const float radius = 18f;
            _pillTexture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: false);
            _pillTexture.wrapMode = TextureWrapMode.Clamp;
            _pillTexture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float innerHalf = half - radius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - innerHalf);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            _pillTexture.SetPixels32(pixels);
            _pillTexture.Apply(false, false);

            _pillSprite = Sprite.Create(
                _pillTexture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit: 100f,
                extrude: 0,
                meshType: SpriteMeshType.FullRect,
                border: new Vector4(radius, radius, radius, radius));
        }

        private void BuildDiegeticCanvasHierarchy()
        {
            // 1. Root Overlay Canvas (1920x1080 ScaleWithScreenSize Match 0.5 — crisp at any resolution!)
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 25;
            _canvas.pixelPerfect = false;

            UnityEngine.UI.CanvasScaler scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _rootCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            _rootCanvasGroup.alpha = 1f;
            _rootCanvasGroup.interactable = false;
            _rootCanvasGroup.blocksRaycasts = false;

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;

            // 2. Auto-Fading Soft Controls Hint Pill (bottom-center, warm cream-paper aesthetic)
            BuildControlsHintPill(font);

            // 3. Diegetic Interaction Prompt Badge (above controls pill, clean warm cream card + keycap + Hold bar)
            BuildInteractionPromptBadge(font);

            Canvas.ForceUpdateCanvases();
        }

        private void BuildControlsHintPill(TMP_FontAsset font)
        {
            GameObject pillGo = new GameObject("ControlsHintPill", typeof(RectTransform));
            pillGo.transform.SetParent(transform, false);

            _controlsPillRect = pillGo.GetComponent<RectTransform>();
            _controlsPillRect.anchorMin = new Vector2(0.5f, 0f);
            _controlsPillRect.anchorMax = new Vector2(0.5f, 0f);
            _controlsPillRect.pivot = new Vector2(0.5f, 0f);
            _controlsPillRect.anchoredPosition = new Vector2(0f, 28f);

            _controlsCanvasGroup = pillGo.AddComponent<CanvasGroup>();
            _controlsCanvasGroup.alpha = 1f;
            _controlsCanvasGroup.interactable = false;
            _controlsCanvasGroup.blocksRaycasts = false;

            UnityEngine.UI.Image bg = pillGo.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = _pillSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = ColCreamPaperSoft;
            bg.raycastTarget = false;

            UnityEngine.UI.Shadow shadow = pillGo.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = ColWarmShadow;
            shadow.effectDistance = new Vector2(0f, -3f);

            UnityEngine.UI.HorizontalLayoutGroup hlg = pillGo.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(28, 28, 10, 10);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            UnityEngine.UI.ContentSizeFitter fitter = pillGo.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            GameObject textGo = new GameObject("ControlsHintText", typeof(RectTransform));
            textGo.transform.SetParent(pillGo.transform, false);
            _controlsHintText = textGo.AddComponent<TextMeshProUGUI>();
            if (font != null) _controlsHintText.font = font;
            _controlsHintText.text = ControlsHintCopy;
            _controlsHintText.fontSize = 18f;
            _controlsHintText.fontStyle = FontStyles.Normal;
            _controlsHintText.color = ColSecondaryInk;
            _controlsHintText.alignment = TextAlignmentOptions.Center;
            _controlsHintText.textWrappingMode = TextWrappingModes.NoWrap;
            _controlsHintText.raycastTarget = false;
        }

        private void BuildInteractionPromptBadge(TMP_FontAsset font)
        {
            GameObject cardGo = new GameObject("InteractionPromptBadge", typeof(RectTransform));
            cardGo.transform.SetParent(transform, false);

            _promptCardRect = cardGo.GetComponent<RectTransform>();
            _promptCardRect.anchorMin = new Vector2(0.5f, 0f);
            _promptCardRect.anchorMax = new Vector2(0.5f, 0f);
            _promptCardRect.pivot = new Vector2(0.5f, 0f);
            _promptBaseY = 104f;
            _promptCardRect.anchoredPosition = new Vector2(0f, _promptBaseY);

            _promptCanvasGroup = cardGo.AddComponent<CanvasGroup>();
            _promptCanvasGroup.alpha = 0f;
            _promptCanvasGroup.interactable = false;
            _promptCanvasGroup.blocksRaycasts = false;

            UnityEngine.UI.Image cardBg = cardGo.AddComponent<UnityEngine.UI.Image>();
            cardBg.sprite = _pillSprite;
            cardBg.type = UnityEngine.UI.Image.Type.Sliced;
            cardBg.color = ColCreamPaper;
            cardBg.raycastTarget = false;

            UnityEngine.UI.Shadow cardShadow = cardGo.AddComponent<UnityEngine.UI.Shadow>();
            cardShadow.effectColor = ColWarmShadow;
            cardShadow.effectDistance = new Vector2(0f, -5f);

            UnityEngine.UI.VerticalLayoutGroup vlg = cardGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.padding = new RectOffset(18, 26, 11, 11);
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            UnityEngine.UI.ContentSizeFitter cardFitter = cardGo.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            cardFitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            cardFitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            // Top row: Keycap Chip + Action Label
            GameObject rowGo = new GameObject("PromptRow", typeof(RectTransform));
            rowGo.transform.SetParent(cardGo.transform, false);
            UnityEngine.UI.HorizontalLayoutGroup rowLayout = rowGo.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            rowLayout.spacing = 14f;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            // Keycap Chip
            GameObject chipGo = new GameObject("KeycapChip", typeof(RectTransform));
            chipGo.transform.SetParent(rowGo.transform, false);
            UnityEngine.UI.Image chipBg = chipGo.AddComponent<UnityEngine.UI.Image>();
            chipBg.sprite = _pillSprite;
            chipBg.type = UnityEngine.UI.Image.Type.Sliced;
            chipBg.color = ColKeycapFill;
            chipBg.raycastTarget = false;

            UnityEngine.UI.Shadow chipShadow = chipGo.AddComponent<UnityEngine.UI.Shadow>();
            chipShadow.effectColor = ColLinenBorder;
            chipShadow.effectDistance = new Vector2(0f, -2f);

            UnityEngine.UI.HorizontalLayoutGroup chipLayout = chipGo.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            chipLayout.padding = new RectOffset(13, 13, 5, 5);
            chipLayout.childAlignment = TextAnchor.MiddleCenter;
            chipLayout.childControlWidth = true;
            chipLayout.childControlHeight = true;
            chipLayout.childForceExpandWidth = false;
            chipLayout.childForceExpandHeight = false;

            UnityEngine.UI.LayoutElement chipLe = chipGo.AddComponent<UnityEngine.UI.LayoutElement>();
            chipLe.minWidth = 42f;
            chipLe.minHeight = 36f;

            GameObject keyTextGo = new GameObject("KeycapText", typeof(RectTransform));
            keyTextGo.transform.SetParent(chipGo.transform, false);
            _promptKeyText = keyTextGo.AddComponent<TextMeshProUGUI>();
            if (font != null) _promptKeyText.font = font;
            _promptKeyText.text = "E";
            _promptKeyText.fontSize = 21f;
            _promptKeyText.fontStyle = FontStyles.Bold;
            _promptKeyText.color = ColCharcoalInk;
            _promptKeyText.alignment = TextAlignmentOptions.Center;
            _promptKeyText.textWrappingMode = TextWrappingModes.NoWrap;
            _promptKeyText.raycastTarget = false;

            // Action Label
            GameObject actionTextGo = new GameObject("ActionLabelText", typeof(RectTransform));
            actionTextGo.transform.SetParent(rowGo.transform, false);
            _promptActionText = actionTextGo.AddComponent<TextMeshProUGUI>();
            if (font != null) _promptActionText.font = font;
            _promptActionText.text = "Sit & Rest";
            _promptActionText.fontSize = 23f;
            _promptActionText.fontStyle = FontStyles.Bold;
            _promptActionText.color = ColCharcoalInk;
            _promptActionText.alignment = TextAlignmentOptions.MidlineLeft;
            _promptActionText.textWrappingMode = TextWrappingModes.NoWrap;
            _promptActionText.raycastTarget = false;

            // Hold Progress Fill Bar (visible only for Hold interactions like Stitch)
            _holdBarContainer = new GameObject("HoldProgressTrack", typeof(RectTransform));
            _holdBarContainer.transform.SetParent(cardGo.transform, false);
            UnityEngine.UI.LayoutElement barLe = _holdBarContainer.AddComponent<UnityEngine.UI.LayoutElement>();
            barLe.minWidth = 180f;
            barLe.preferredHeight = 9f;
            barLe.flexibleWidth = 1f;

            UnityEngine.UI.Image trackImg = _holdBarContainer.AddComponent<UnityEngine.UI.Image>();
            trackImg.sprite = _pillSprite;
            trackImg.type = UnityEngine.UI.Image.Type.Sliced;
            trackImg.color = ColHoldTrack;
            trackImg.raycastTarget = false;

            GameObject fillGo = new GameObject("HoldProgressFill", typeof(RectTransform));
            fillGo.transform.SetParent(_holdBarContainer.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            _holdBarFillImage = fillGo.AddComponent<UnityEngine.UI.Image>();
            _holdBarFillImage.sprite = _pillSprite;
            _holdBarFillImage.type = UnityEngine.UI.Image.Type.Filled;
            _holdBarFillImage.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _holdBarFillImage.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            _holdBarFillImage.fillAmount = 0f;
            _holdBarFillImage.color = ColHoldFillGold;
            _holdBarFillImage.raycastTarget = false;

            _holdBarContainer.SetActive(false);
        }
    }
}
