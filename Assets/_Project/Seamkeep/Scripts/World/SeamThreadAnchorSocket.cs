using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for Back-Spool Thread Swing & Line-Glide anchor points (Phase 4B-3+):
    /// curtain rods, lamp arms, corkboard pins, brass hooks, and clothespins.
    /// </summary>
    public sealed class SeamThreadAnchorSocket : SeamWorldSocketBase
    {
        [Header("Swing & Glide Parameters")]
        [Min(1.0f)]
        [SerializeField] private float swingRadius = 5.50f;

        [Min(0.5f)]
        [SerializeField] private float idealHangClearance = 2.20f;

        [SerializeField] private bool supportsLineGlide = true;

        public float SwingRadius => swingRadius;
        public float IdealHangClearance => idealHangClearance;
        public bool SupportsLineGlide => supportsLineGlide;

        protected override Color GizmoColor => new Color(1.00f, 0.84f, 0.36f, 1f);
        protected override string GizmoShortLabel => "THREAD";

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Vector3 p = transform.position;
            Gizmos.DrawWireSphere(p, 0.18f);

            // Hang clearance drop line & pendulum arc
            Vector3 hangBottom = p + Vector3.down * idealHangClearance;
            Gizmos.DrawLine(p, hangBottom);
            Gizmos.DrawWireSphere(hangBottom, 0.20f);

            if (selected)
            {
                Gizmos.DrawWireSphere(p, swingRadius);
            }
            else
            {
                // Draw clean lower pendulum arc in local forward plane
                Vector3 fwd = transform.forward;
                const int segs = 12;
                float r = Mathf.Min(swingRadius, idealHangClearance * 1.45f);
                Vector3 prev = p + (Vector3.down * Mathf.Cos(-0.75f) + fwd * Mathf.Sin(-0.75f)) * r;
                for (int i = 1; i <= segs; i++)
                {
                    float ang = Mathf.Lerp(-0.75f, 0.75f, i / (float)segs);
                    Vector3 cur = p + (Vector3.down * Mathf.Cos(ang) + fwd * Mathf.Sin(ang)) * r;
                    Gizmos.DrawLine(prev, cur);
                    prev = cur;
                }
            }
        }
    }
}
