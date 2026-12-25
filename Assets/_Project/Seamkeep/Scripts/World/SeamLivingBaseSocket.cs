using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for the Under-Bed Living Base & Room Supply Outposts (Phase 6D/6E+):
    /// defines safe cozy sanctuary radius and Emergent Toy Community idle spots.
    /// </summary>
    public sealed class SeamLivingBaseSocket : SeamWorldSocketBase
    {
        [Header("Living Base Sanctuary")]
        [Min(1.0f)]
        [SerializeField] private float homeRadius = 4.50f;

        [SerializeField] private Transform[] toyIdleSpots;

        public float HomeRadius => homeRadius;
        public Transform[] ToyIdleSpots => toyIdleSpots;

        protected override Color GizmoColor => new Color(0.96f, 0.66f, 0.28f, 1f);
        protected override string GizmoShortLabel => "BASE";

        public void SetIdleSpots(Transform[] spots)
        {
            toyIdleSpots = spots;
        }

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Vector3 c = transform.position + Vector3.up * 0.05f;
            const int segs = 24;
            Vector3 prev = c + new Vector3(homeRadius, 0f, 0f);
            for (int i = 1; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                Vector3 next = c + new Vector3(Mathf.Cos(a) * homeRadius, 0f, Mathf.Sin(a) * homeRadius);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }

            if (toyIdleSpots != null)
            {
                for (int i = 0; i < toyIdleSpots.Length; i++)
                {
                    if (toyIdleSpots[i] == null) continue;
                    Vector3 sp = toyIdleSpots[i].position;
                    Gizmos.DrawWireSphere(sp + Vector3.up * 0.22f, 0.22f);
                    Gizmos.DrawLine(c, sp + Vector3.up * 0.05f);
                }
            }
        }
    }
}
