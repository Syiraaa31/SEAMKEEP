using System.Collections.Generic;
using UnityEngine;

namespace BedroomDoll.Interactions
{
    /// <summary>
    /// Marks a world-space grapple point for cloth-doll thread swinging.
    /// Compatible with Blender-imported empties or meshes prefixed with "ANCHOR_Grapple_".
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GrappleAnchor : MonoBehaviour
    {
        private static readonly List<GrappleAnchor> s_ActiveAnchors = new List<GrappleAnchor>(16);

        public static IReadOnlyList<GrappleAnchor> ActiveAnchors => s_ActiveAnchors;

        [Header("Anchor Settings")]
        [SerializeField] private bool isAvailable = true;
        [Tooltip("Optional child transform used as the exact thread attach point. Defaults to this transform.")]
        [SerializeField] private Transform attachPoint;

        [Header("World-Space Highlight (Optional)")]
        [SerializeField] private GameObject idleVisual;
        [SerializeField] private GameObject targetedVisual;
        [SerializeField] private Renderer highlightRenderer;
        [SerializeField] private Material idleMaterial;
        [SerializeField] private Material targetedMaterial;

        public bool IsAvailable => isAvailable && isActiveAndEnabled;
        public Vector3 AttachPosition => attachPoint != null ? attachPoint.position : transform.position;
        public bool IsTargeted { get; private set; }

        private void OnEnable()
        {
            if (!s_ActiveAnchors.Contains(this))
            {
                s_ActiveAnchors.Add(this);
            }

            IsTargeted = false;
            ApplyVisualState(false);
        }

        private void OnDisable()
        {
            s_ActiveAnchors.Remove(this);
            IsTargeted = false;
            ApplyVisualState(false);
        }

        public void SetTargeted(bool targeted)
        {
            if (IsTargeted == targeted)
            {
                return;
            }

            IsTargeted = targeted;
            ApplyVisualState(targeted);
        }

        private void ApplyVisualState(bool targeted)
        {
            if (idleVisual != null)
            {
                idleVisual.SetActive(!targeted);
            }

            if (targetedVisual != null)
            {
                targetedVisual.SetActive(targeted);
            }

            if (highlightRenderer != null)
            {
                if (targeted && targetedMaterial != null)
                {
                    highlightRenderer.sharedMaterial = targetedMaterial;
                }
                else if (!targeted && idleMaterial != null)
                {
                    highlightRenderer.sharedMaterial = idleMaterial;
                }
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = !IsAvailable
                ? new Color(0.5f, 0.5f, 0.5f, 0.45f)
                : (IsTargeted ? new Color(0.2f, 0.95f, 0.92f, 0.9f) : new Color(0.95f, 0.72f, 0.28f, 0.7f));
            Gizmos.DrawWireSphere(AttachPosition, 0.35f);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 pos = AttachPosition;
            Gizmos.color = new Color(0.2f, 0.95f, 0.92f, 0.95f);
            Gizmos.DrawSphere(pos, 0.2f);
            Gizmos.DrawLine(pos, pos + Vector3.down * 2f);
        }
    }
}
