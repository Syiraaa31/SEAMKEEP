using System;
using Seamkeep.Core;
using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for Quiet Moment Perches ("Duduk & Menikmati Suasana", Phase 4B-3+):
    /// window sills, bookstack overlooks, cozy base corners, and balcony rims.
    /// Implements ISeamInteractable (Tap E -> records perch discovery & toggles Quiet Mode cleanly).
    /// </summary>
    public sealed class SeamQuietPerchSocket : SeamWorldSocketBase, ISeamInteractable
    {
        [Header("Quiet Perch Framing")]
        [SerializeField] private Transform seatTransform;
        [SerializeField] private Transform cameraFramingTransform;
        [SerializeField] private string ambientCueId = "audio.quiet.afternoon_breeze";

        [Header("Interaction Contract")]
        [Tooltip("False until Phase 4B-3 wires real sit/camera/music-box Quiet Moment gameplay (prevents dummy HUD prompts).")]
        [SerializeField] private bool hasActiveGameplayHandler = false;
        [SerializeField] private string sitPromptLabel = "Sit & Rest";
        [SerializeField] private string standPromptLabel = "Stand Up";
        [SerializeField] private int interactionPriority = 15;

        private bool _isRestingHere;

        public bool HasActiveGameplayHandler => hasActiveGameplayHandler;
        public Transform SeatTransform => seatTransform != null ? seatTransform : transform;
        public Transform CameraFramingTransform => cameraFramingTransform;
        public string AmbientCueId => ambientCueId;
        public bool IsRestingHere => _isRestingHere;
        public bool IsDiscovered => Application.isPlaying && HasValidSocketId && SeamGameBootstrap.SaveService.HasDiscoveredQuietPerch(SocketId);

        // ISeamInteractable
        public string InteractableId => SocketId;
        public string PromptLabel => _isRestingHere ? standPromptLabel : sitPromptLabel;
        public string PromptKey => "E";
        public Transform PromptAnchor => SeatTransform;
        public int Priority => interactionPriority;
        public bool RequiresHold => false;
        public float HoldDuration => 0f;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (Application.isPlaying)
            {
                SeamEventBus.Subscribe<SeamQuietModeChangedEvent>(HandleQuietModeChanged);
                SyncRestingStateFromRegistry();
            }
        }

        protected override void OnDisable()
        {
            if (Application.isPlaying)
            {
                SeamEventBus.Unsubscribe<SeamQuietModeChangedEvent>(HandleQuietModeChanged);
            }
            base.OnDisable();
        }

        public void SetActiveGameplayHandler(bool active)
        {
            hasActiveGameplayHandler = active;
        }

        public bool CanInteract(GameObject interactor)
        {
            return hasActiveGameplayHandler && HasValidSocketId;
        }

        public void OnInteractStart(GameObject interactor) { }

        public void OnInteractHold(GameObject interactor, float normalizedProgress) { }

        public void OnInteractEnd(GameObject interactor, bool completed)
        {
            if (!completed || !HasValidSocketId) return;

            bool enterRest = !_isRestingHere;
            if (enterRest)
            {
                SeamGameBootstrap.SaveService.RecordQuietPerch(SocketId);
                SeamGameBootstrap.WorldState.SetQuietMode(true, SocketId);
            }
            else
            {
                SeamGameBootstrap.WorldState.SetQuietMode(false, string.Empty);
            }
        }

        private void HandleQuietModeChanged(SeamQuietModeChangedEvent evt)
        {
            _isRestingHere = evt.isResting
                && HasValidSocketId
                && string.Equals(evt.perchId, SocketId.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private void SyncRestingStateFromRegistry()
        {
            if (!SeamGameBootstrap.IsInitialized || !HasValidSocketId)
            {
                _isRestingHere = false;
                return;
            }

            SeamWorldStateRegistry ws = SeamGameBootstrap.WorldState;
            _isRestingHere = ws.IsInQuietMode
                && string.Equals(ws.ActiveQuietPerchId, SocketId.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        protected override Color GizmoColor => new Color(0.56f, 0.76f, 0.96f, 1f);
        protected override string GizmoShortLabel => "PERCH";

        public void SetChildAnchors(Transform seat, Transform camFrame, string cueId)
        {
            seatTransform = seat;
            cameraFramingTransform = camFrame;
            if (!string.IsNullOrEmpty(cueId)) ambientCueId = cueId;
        }

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Transform seat = SeatTransform;
            Vector3 sp = seat.position;
            Gizmos.DrawWireCube(sp + Vector3.up * 0.12f, new Vector3(0.55f, 0.24f, 0.55f));
            Gizmos.DrawLine(sp + Vector3.up * 0.15f, sp + Vector3.up * 0.15f + seat.forward * 0.75f);

            if (cameraFramingTransform != null)
            {
                Vector3 cp = cameraFramingTransform.position;
                Gizmos.DrawLine(sp + Vector3.up * 0.35f, cp);
                Gizmos.DrawWireCube(cp, new Vector3(0.28f, 0.20f, 0.36f));
            }
        }
    }
}
