using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for Spool Seam-Stitching (Phase 4B-3+): torn fabric bridges,
    /// cardboard fort flaps, frayed companions, and persistent woven shortcuts.
    /// </summary>
    public sealed class SeamStitchSocket : SeamWorldSocketBase
    {
        [Header("Stitch Parameters")]
        [Min(0.2f)]
        [SerializeField] private float tearLength = 1.60f;

        [Range(2, 24)]
        [SerializeField] private int stitchCount = 6;

        [Tooltip("Optional scene visual toggled active once this seam is permanently stitched.")]
        [SerializeField] private GameObject linkedPersistentVisual;

        public float TearLength => tearLength;
        public int StitchCount => stitchCount;
        public GameObject LinkedPersistentVisual => linkedPersistentVisual;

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
