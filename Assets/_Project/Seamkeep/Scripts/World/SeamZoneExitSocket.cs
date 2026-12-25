using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for Additive Room Streaming Portals (Phase 7A+):
    /// under-door gaps, air vents, curtain-rod skyways, and stairwell passages.
    /// </summary>
    public sealed class SeamZoneExitSocket : SeamWorldSocketBase
    {
        [Header("Additive Zone Transition")]
        [SerializeField] private string targetHouseZoneId = "zone.hallway";
        [SerializeField] private string targetEntrySocketId = "hallway.entry.bedroom_door";
        [SerializeField] private Vector3 clearanceSize = new Vector3(1.80f, 1.80f, 1.40f);

        public string TargetHouseZoneId => targetHouseZoneId;
        public string TargetEntrySocketId => targetEntrySocketId;
        public Vector3 ClearanceSize => clearanceSize;

        protected override Color GizmoColor => new Color(0.32f, 0.82f, 0.90f, 1f);
        protected override string GizmoShortLabel => "EXIT";

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Vector3 center = Vector3.up * (clearanceSize.y * 0.5f);
            Gizmos.DrawWireCube(center, clearanceSize);
            // Exit direction chevron
            Gizmos.DrawLine(center, center + Vector3.forward * 1.15f);
            Gizmos.DrawLine(center + Vector3.forward * 1.15f, center + Vector3.forward * 0.80f + Vector3.right * 0.28f);
            Gizmos.DrawLine(center + Vector3.forward * 1.15f, center + Vector3.forward * 0.80f - Vector3.right * 0.28f);
            Gizmos.matrix = prev;
        }
    }
}
