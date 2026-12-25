using System;
using Seamkeep.Core;
using Seamkeep.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seamkeep.Gameplay
{
    /// <summary>
    /// Zero-GC proximity & view-aligned interaction sensor mounted on Player_SeamDoll.
    /// Uses pre-allocated OverlapSphereNonAlloc buffers, scores nearby ISeamInteractable targets
    /// by priority + distance + camera/doll forward alignment, publishes SeamInteractableFocusedEvent
    /// strictly on focus/state/progress change, and routes clean Tap (E) & Hold (F) input without
    /// bloating SeamDollController.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamInteractionSensor : MonoBehaviour
    {
        [Header("Detection Settings")]
        [SerializeField] private float detectionRadius = 2.65f;
        [SerializeField] private float verticalOffset = 0.72f;
        [SerializeField] private LayerMask interactionMask = ~0;
        [SerializeField] private SeamInputReader inputReader;

        [Header("Scoring Weights")]
        [SerializeField] private float priorityWeight = 10.0f;
        [SerializeField] private float distancePenalty = 2.5f;
        [SerializeField] private float forwardAlignmentBonus = 3.5f;

        private readonly Collider[] _overlapBuffer = new Collider[24];

        private ISeamInteractable _focused;
        private ISeamInteractable _activeHoldTarget;
        private float _holdElapsed;
        private bool _isHolding;

        // Last published event state (strictly publishes ONLY on change — 0 redundant EventBus traffic!)
        private string _lastPublishedId = string.Empty;
        private string _lastPublishedLabel = string.Empty;
        private string _lastPublishedKey = string.Empty;
        private bool _lastPublishedIsHold;
        private float _lastPublishedHoldProgress = -1f;
        private bool _lastPublishedCanInteract;

        private Camera _cachedMainCamera;

        public ISeamInteractable FocusedInteractable => _focused;
        public float CurrentHoldProgress => (_isHolding && _activeHoldTarget != null && _activeHoldTarget.HoldDuration > 0.01f)
            ? Mathf.Clamp01(_holdElapsed / _activeHoldTarget.HoldDuration)
            : 0f;

        private void Awake()
        {
            if (inputReader == null) inputReader = GetComponent<SeamInputReader>();
            _cachedMainCamera = Camera.main;
        }

        private void OnDisable()
        {
            CancelActiveHold(notifyEnd: true);
            ClearPublishedFocus();
        }

        private void Update()
        {
            if (_cachedMainCamera == null)
            {
                _cachedMainCamera = Camera.main;
            }

            // Allow gentle movement or E press to exit Quiet Mode cleanly
            if (SeamGameBootstrap.IsInitialized && SeamGameBootstrap.WorldState.IsInQuietMode)
            {
                if (inputReader != null && inputReader.MoveInput.sqrMagnitude > 0.12f)
                {
                    SeamGameBootstrap.WorldState.SetQuietMode(false, string.Empty);
                }
            }

            ISeamInteractable best = ScanBestInteractable();

            // Cancel hold if target changed or became invalid
            if (_isHolding && (_activeHoldTarget == null || _activeHoldTarget != best || !_activeHoldTarget.CanInteract(gameObject)))
            {
                CancelActiveHold(notifyEnd: true);
            }

            _focused = best;
            ProcessInteractionInput(Time.deltaTime);
            PublishFocusIfChanged();
        }

        /// <summary>
        /// Forces an immediate scan and EventBus publication (useful for deterministic QA/screenshots).
        /// </summary>
        public void ForceRefreshFocus()
        {
            _focused = ScanBestInteractable();
            PublishFocusIfChanged(force: true);
        }

        private ISeamInteractable ScanBestInteractable()
        {
            Vector3 origin = transform.position + Vector3.up * verticalOffset;
            int count = Physics.OverlapSphereNonAlloc(origin, detectionRadius, _overlapBuffer, interactionMask, QueryTriggerInteraction.Collide);
            if (count <= 0) return null;

            Vector3 viewForward = (_cachedMainCamera != null) ? _cachedMainCamera.transform.forward : transform.forward;
            viewForward.y = 0f;
            if (viewForward.sqrMagnitude < 1e-4f) viewForward = transform.forward;
            else viewForward.Normalize();

            ISeamInteractable best = null;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null) continue;
                Transform colTr = col.transform;
                if (colTr.IsChildOf(transform)) continue;

                ISeamInteractable candidate = null;
                if (!col.TryGetComponent(out candidate))
                {
                    candidate = col.GetComponentInParent<ISeamInteractable>();
                }

                if (candidate == null || !candidate.CanInteract(gameObject)) continue;

                Transform anchor = candidate.PromptAnchor;
                Vector3 anchorPos = anchor != null ? anchor.position : colTr.position;
                Vector3 toTarget = anchorPos - origin;
                float dist = toTarget.magnitude;

                Vector3 flatDir = toTarget;
                flatDir.y = 0f;
                float flatLen = flatDir.magnitude;
                float alignDot = flatLen > 0.001f ? Vector3.Dot(viewForward, flatDir / flatLen) : 1f;

                float score = candidate.Priority * priorityWeight - dist * distancePenalty + alignDot * forwardAlignmentBonus;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        private void ProcessInteractionInput(float dt)
        {
            if (_focused == null)
            {
                if (_isHolding) CancelActiveHold(notifyEnd: true);
                return;
            }

            Keyboard kb = Keyboard.current;
            bool virtualBlock = inputReader != null && inputReader.IsVirtualInputActive;

            if (_focused.RequiresHold)
            {
                bool holdPressed = !virtualBlock && kb != null && IsPromptKeyPressed(kb, _focused.PromptKey);
                bool holdWasReleased = !virtualBlock && kb != null && IsPromptKeyReleased(kb, _focused.PromptKey);

                if (holdPressed)
                {
                    if (!_isHolding)
                    {
                        _isHolding = true;
                        _activeHoldTarget = _focused;
                        _holdElapsed = 0f;
                        _activeHoldTarget.OnInteractStart(gameObject);
                    }

                    float dur = Mathf.Max(0.1f, _activeHoldTarget.HoldDuration);
                    _holdElapsed += dt;
                    float progress = Mathf.Clamp01(_holdElapsed / dur);
                    _activeHoldTarget.OnInteractHold(gameObject, progress);

                    if (progress >= 1f)
                    {
                        ISeamInteractable doneTarget = _activeHoldTarget;
                        _isHolding = false;
                        _activeHoldTarget = null;
                        _holdElapsed = 0f;
                        doneTarget.OnInteractEnd(gameObject, completed: true);
                    }
                }
                else if (_isHolding || holdWasReleased)
                {
                    CancelActiveHold(notifyEnd: true);
                }
            }
            else
            {
                bool tapPressed = (!virtualBlock && kb != null && IsPromptKeyWasPressed(kb, _focused.PromptKey))
                    || (inputReader != null && inputReader.InteractPressedThisFrame && string.Equals(_focused.PromptKey, "E", StringComparison.OrdinalIgnoreCase));

                if (tapPressed)
                {
                    _focused.OnInteractStart(gameObject);
                    _focused.OnInteractEnd(gameObject, completed: true);
                }
            }
        }

        private void CancelActiveHold(bool notifyEnd)
        {
            if (!_isHolding) return;

            ISeamInteractable prev = _activeHoldTarget;
            _isHolding = false;
            _activeHoldTarget = null;
            _holdElapsed = 0f;

            if (notifyEnd && prev != null)
            {
                prev.OnInteractEnd(gameObject, completed: false);
            }
        }

        private void PublishFocusIfChanged(bool force = false)
        {
            if (_focused == null)
            {
                if (force || !string.IsNullOrEmpty(_lastPublishedId))
                {
                    ClearPublishedFocus();
                }
                return;
            }

            string id = _focused.InteractableId ?? string.Empty;
            string label = _focused.PromptLabel ?? string.Empty;
            string key = _focused.PromptKey ?? "E";
            bool isHold = _focused.RequiresHold;
            float progress = CurrentHoldProgress;
            bool canInteract = _focused.CanInteract(gameObject);

            bool changed = force
                || !string.Equals(id, _lastPublishedId, StringComparison.Ordinal)
                || !string.Equals(label, _lastPublishedLabel, StringComparison.Ordinal)
                || !string.Equals(key, _lastPublishedKey, StringComparison.Ordinal)
                || isHold != _lastPublishedIsHold
                || canInteract != _lastPublishedCanInteract
                || Mathf.Abs(progress - _lastPublishedHoldProgress) >= 0.005f;

            if (!changed) return;

            _lastPublishedId = id;
            _lastPublishedLabel = label;
            _lastPublishedKey = key;
            _lastPublishedIsHold = isHold;
            _lastPublishedHoldProgress = progress;
            _lastPublishedCanInteract = canInteract;

            Vector3 anchorPos = _focused.PromptAnchor != null ? _focused.PromptAnchor.position : transform.position;
            SeamEventBus.Publish(new SeamInteractableFocusedEvent(
                id,
                label,
                key,
                anchorPos,
                isHold,
                progress,
                canInteract));
        }

        private void ClearPublishedFocus()
        {
            _lastPublishedId = string.Empty;
            _lastPublishedLabel = string.Empty;
            _lastPublishedKey = string.Empty;
            _lastPublishedIsHold = false;
            _lastPublishedHoldProgress = -1f;
            _lastPublishedCanInteract = false;
            SeamEventBus.Publish(SeamInteractableFocusedEvent.Empty);
        }

        private static bool IsPromptKeyPressed(Keyboard kb, string key)
        {
            if (string.Equals(key, "F", StringComparison.OrdinalIgnoreCase)) return kb.fKey.isPressed;
            return kb.eKey.isPressed;
        }

        private static bool IsPromptKeyWasPressed(Keyboard kb, string key)
        {
            if (string.Equals(key, "F", StringComparison.OrdinalIgnoreCase)) return kb.fKey.wasPressedThisFrame;
            return kb.eKey.wasPressedThisFrame;
        }

        private static bool IsPromptKeyReleased(Keyboard kb, string key)
        {
            if (string.Equals(key, "F", StringComparison.OrdinalIgnoreCase)) return kb.fKey.wasReleasedThisFrame;
            return kb.eKey.wasReleasedThisFrame;
        }
    }
}
