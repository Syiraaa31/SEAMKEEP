using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Marks a valid Freeform Base-Building volume (e.g. Ajar-Drawer "MARKAS RAHASIA" Hideout
    /// and the Center Striped Rug expansion area).
    /// Supports 0 B/frame GC footprint & overlap validation and clean selection-only Scene View gizmos.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamBaseBuildZone : MonoBehaviour
    {
        [Header("Freeform Base Zone Identity")]
        [SerializeField] private string buildZoneId = "basezone.bedroom.hideout_drawer";
        [SerializeField] private string houseZoneId = "zone.bedroom";
        [SerializeField] private bool isPrimarySanctuary = true;

        [Header("Local Placement Volume (10x Toy Scale)")]
        [SerializeField] private Vector3 localCenterOffset = new Vector3(0f, 1.05f, 0f);
        [SerializeField] private Vector3 localSize = new Vector3(6.50f, 2.10f, 7.50f);
        [Range(1f, 30f)]
        [SerializeField] private float maxAllowedSurfaceSlopeDeg = 14f;

        private readonly Collider[] _overlapBuffer = new Collider[16];

        public string BuildZoneId => buildZoneId;
        public string HouseZoneId => houseZoneId;
        public bool IsPrimarySanctuary => isPrimarySanctuary;
        public Vector3 LocalCenterOffset => localCenterOffset;
        public Vector3 LocalSize => localSize;
        public float MaxAllowedSurfaceSlopeDeg => maxAllowedSurfaceSlopeDeg;

        public void ConfigureZone(string id, string houseZone, bool primary, Vector3 centerOffset, Vector3 size)
        {
            buildZoneId = id ?? string.Empty;
            houseZoneId = houseZone ?? "zone.bedroom";
            isPrimarySanctuary = primary;
            localCenterOffset = centerOffset;
            localSize = size;
        }

        public bool ContainsWorldPoint(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - localCenterOffset;
            Vector3 half = localSize * 0.5f;
            return Mathf.Abs(local.x) <= half.x
                && Mathf.Abs(local.y) <= half.y
                && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>
        /// Zero-GC freeform surface & footprint clearance check for placing rotated base furniture.
        /// </summary>
        public bool CanPlaceFootprint(
            Vector3 worldBasePos,
            float rotYDeg,
            Vector3 footprintSize,
            Vector3 surfaceNormal,
            LayerMask obstacleMask,
            Transform ignoreRoot = null)
        {
            if (Vector3.Angle(Vector3.up, surfaceNormal) > maxAllowedSurfaceSlopeDeg)
            {
                return false;
            }

            Quaternion rot = Quaternion.Euler(0f, rotYDeg, 0f);
            Vector3 halfExtents = footprintSize * 0.5f;

            // Verify all 4 base corners sit inside this build zone
            Vector3 c0 = worldBasePos + rot * new Vector3(-halfExtents.x, 0.05f, -halfExtents.z);
            Vector3 c1 = worldBasePos + rot * new Vector3( halfExtents.x, 0.05f, -halfExtents.z);
            Vector3 c2 = worldBasePos + rot * new Vector3( halfExtents.x, 0.05f,  halfExtents.z);
            Vector3 c3 = worldBasePos + rot * new Vector3(-halfExtents.x, 0.05f,  halfExtents.z);
            if (!ContainsWorldPoint(c0) || !ContainsWorldPoint(c1) || !ContainsWorldPoint(c2) || !ContainsWorldPoint(c3))
            {
                return false;
            }

            Vector3 boxCenter = worldBasePos + Vector3.up * (halfExtents.y + 0.04f);
            Vector3 probeHalf = new Vector3(
                Mathf.Max(0.05f, halfExtents.x - 0.03f),
                Mathf.Max(0.05f, halfExtents.y - 0.04f),
                Mathf.Max(0.05f, halfExtents.z - 0.03f));

            int count = Physics.OverlapBoxNonAlloc(
                boxCenter,
                probeHalf,
                _overlapBuffer,
                rot,
                obstacleMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null) continue;
                if (ignoreRoot != null && col.transform.IsChildOf(ignoreRoot)) continue;
                // Ignore the supporting floor/rug slab right underneath worldBasePos
                if (col.bounds.max.y <= worldBasePos.y + 0.06f) continue;
                return false;
            }

            return true;
        }

        private void OnDrawGizmosSelected()
        {
            Color col = isPrimarySanctuary
                ? new Color(1.00f, 0.72f, 0.32f, 0.92f)
                : new Color(0.42f, 0.86f, 0.64f, 0.92f);

            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(col.r, col.g, col.b, 0.14f);
            Gizmos.DrawCube(localCenterOffset, localSize);
            Gizmos.color = col;
            Gizmos.DrawWireCube(localCenterOffset, localSize);
            Gizmos.matrix = prev;
        }
    }
}
