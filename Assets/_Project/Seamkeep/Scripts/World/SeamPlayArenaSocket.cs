using UnityEngine;

namespace Seamkeep.World
{
    public enum SeamRallyArenaRole
    {
        BaseExpansionAndRally = 0,
        SkirmishRallyOnly = 1,
        BaseExpansionOnly = 2
    }

    /// <summary>
    /// Semantic socket defining open floor/rug bounds for Freeform Base Expansion
    /// and 14 cm POV Field Squad Rally staging against Grey Screen / Static incursions.
    /// </summary>
    public sealed class SeamPlayArenaSocket : SeamWorldSocketBase
    {
        [Header("Base Expansion & Field Squad Rally")]
        [SerializeField] private SeamRallyArenaRole arenaRole = SeamRallyArenaRole.BaseExpansionAndRally;
        [SerializeField] private Vector3 arenaBoundsSize = new Vector3(14.0f, 4.5f, 12.0f);
        [Min(1)]
        [SerializeField] private int maxRallySquadCapacity = 8;
        [SerializeField] private bool allowFreeformBaseExpansion = true;

        public SeamRallyArenaRole ArenaRole => arenaRole;
        public Vector3 ArenaBoundsSize => arenaBoundsSize;
        public int MaxRallySquadCapacity => maxRallySquadCapacity;
        public bool AllowFreeformBaseExpansion => allowFreeformBaseExpansion;

        protected override Color GizmoColor => new Color(0.88f, 0.72f, 0.34f, 1f);
        protected override string GizmoShortLabel => "RALLY";

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.up * (arenaBoundsSize.y * 0.5f), arenaBoundsSize);
            Gizmos.DrawWireSphere(Vector3.up * 0.15f, 0.55f);
            Gizmos.matrix = prev;
        }
    }
}
