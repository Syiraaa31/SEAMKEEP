using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket defining open diorama bounds for Phase 8 Wheeled-Toy Races
    /// and Phase 9 Commander's Thread View tactical overhead framing.
    /// </summary>
    public sealed class SeamPlayArenaSocket : SeamWorldSocketBase
    {
        [Header("Free-Play & Tactical Arena")]
        [SerializeField] private Vector3 arenaBoundsSize = new Vector3(12.0f, 4.5f, 10.0f);
        [SerializeField] private bool supportsPhase8Races = true;
        [SerializeField] private bool supportsPhase9CommanderView = true;
        [Min(4.0f)]
        [SerializeField] private float overheadCameraHeight = 14.0f;

        public Vector3 ArenaBoundsSize => arenaBoundsSize;
        public bool SupportsPhase8Races => supportsPhase8Races;
        public bool SupportsPhase9CommanderView => supportsPhase9CommanderView;
        public float OverheadCameraHeight => overheadCameraHeight;

        protected override Color GizmoColor => new Color(0.88f, 0.72f, 0.34f, 1f);
        protected override string GizmoShortLabel => "ARENA";

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.up * (arenaBoundsSize.y * 0.5f), arenaBoundsSize);

            if (supportsPhase9CommanderView)
            {
                Vector3 camTop = Vector3.up * overheadCameraHeight;
                Gizmos.DrawLine(Vector3.zero, camTop);
                Gizmos.DrawWireSphere(camTop, 0.35f);
            }

            Gizmos.matrix = prev;
        }
    }
}
