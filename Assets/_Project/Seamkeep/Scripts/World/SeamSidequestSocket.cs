using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for Broken-Toy Micro-Stories & Heavy Co-Op Interdependence Obstacles (Phase 6A/7/8).
    /// </summary>
    public sealed class SeamSidequestSocket : SeamWorldSocketBase
    {
        [Header("Sidequest / Co-Op Obstacle")]
        [SerializeField] private string sidequestId = "quest.bedroom.broken_toy";
        [SerializeField] private string requiredCoopCapability = "HeavyLift";
        [SerializeField] private Vector3 triggerBoundsSize = new Vector3(3.0f, 2.0f, 3.0f);

        public string SidequestId => sidequestId;
        public string RequiredCoopCapability => requiredCoopCapability;
        public Vector3 TriggerBoundsSize => triggerBoundsSize;

        protected override Color GizmoColor => new Color(0.45f, 0.80f, 0.56f, 1f);
        protected override string GizmoShortLabel => "SIDEQUEST";

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.up * (triggerBoundsSize.y * 0.5f), triggerBoundsSize);
            Gizmos.matrix = prev;
        }
    }
}
