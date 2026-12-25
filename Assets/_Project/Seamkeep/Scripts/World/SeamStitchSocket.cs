using Seamkeep.Core;
using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for Spool Seam-Stitching (Phase 4B-3+): torn fabric bridges,
    /// cardboard fort flaps, frayed companions, and persistent woven shortcuts.
    /// Implements ISeamInteractable (Hold F -> permanently sets world flag in SeamSaveService).
    /// </summary>
    public sealed class SeamStitchSocket : SeamWorldSocketBase, ISeamInteractable
    {
        [Header("Stitch Parameters")]
        [Min(0.2f)]
        [SerializeField] private float tearLength = 1.60f;

        [Range(2, 24)]
        [SerializeField] private int stitchCount = 6;

        [Tooltip("Optional scene visual toggled active once this seam is permanently stitched.")]
        [SerializeField] private GameObject linkedPersistentVisual;

        [Header("Interaction Contract")]
        [Tooltip("False until Phase 4B-3 wires real needle-and-thread stitching gameplay (prevents dummy HUD prompts).")]
        [SerializeField] private bool hasActiveGameplayHandler = false;
        [SerializeField] private string promptLabel = "Stitch Seam";
        [Min(0.25f)]
        [SerializeField] private float holdDuration = 1.10f;
        [SerializeField] private int interactionPriority = 20;

        public bool HasActiveGameplayHandler => hasActiveGameplayHandler;
        public float TearLength => tearLength;
        public int StitchCount => stitchCount;
        public GameObject LinkedPersistentVisual => linkedPersistentVisual;
        public bool IsStitched => IsWorldFlagCompleted;
        public float LastHoldProgress { get; private set; }

        // ISeamInteractable
        public string InteractableId => SocketId;
        public string PromptLabel => promptLabel;
        public string PromptKey => "F";
        public Transform PromptAnchor => transform;
        public int Priority => interactionPriority;
        public bool RequiresHold => true;
        public float HoldDuration => holdDuration;

        public void SetActiveGameplayHandler(bool active)
        {
            hasActiveGameplayHandler = active;
        }

        public bool CanInteract(GameObject interactor)
        {
            return hasActiveGameplayHandler && HasValidSocketId && !IsWorldFlagCompleted;
        }

        public void OnInteractStart(GameObject interactor)
        {
            LastHoldProgress = 0f;
        }

        public void OnInteractHold(GameObject interactor, float normalizedProgress)
        {
            LastHoldProgress = Mathf.Clamp01(normalizedProgress);
        }

        public void OnInteractEnd(GameObject interactor, bool completed)
        {
            if (completed && HasValidSocketId)
            {
                LastHoldProgress = 1f;
                SeamGameBootstrap.SaveService.SetFlag(SocketId, true);
            }
            else
            {
                LastHoldProgress = 0f;
            }
        }

        protected override void OnWorldFlagSynced(bool completed)
        {
            if (linkedPersistentVisual != null && linkedPersistentVisual.activeSelf != completed)
            {
                linkedPersistentVisual.SetActive(completed);
            }
        }

        protected override Color GizmoColor => new Color(0.95f, 0.74f, 0.28f, 1f);
        protected override string GizmoShortLabel => "STITCH";

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Vector3 p = transform.position;
            Vector3 dir = transform.right;
            Vector3 cross = transform.forward * 0.14f;
            float half = tearLength * 0.5f;
            Vector3 a = p - dir * half;
            Vector3 b = p + dir * half;

            Gizmos.DrawLine(a, b);
            Gizmos.DrawWireSphere(a, 0.08f);
            Gizmos.DrawWireSphere(b, 0.08f);

            int steps = Mathf.Max(2, stitchCount);
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps;
                Vector3 m = Vector3.Lerp(a, b, t);
                Gizmos.DrawLine(m - cross, m + cross);
            }
        }
    }
}
