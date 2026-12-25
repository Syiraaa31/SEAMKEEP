using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for the 4-Slot Modular Toy Workshop bench (Phase 6B+):
    /// anchors Core + Chassis + Locomotion + Utility assembly and scrap tray framing.
    /// </summary>
    public sealed class SeamWorkshopSocket : SeamWorldSocketBase
    {
        [Header("4-Slot Modular Workshop Anchors")]
        [SerializeField] private Transform assemblyAnchor;
        [SerializeField] private Transform scrapTrayMarker;
        [Range(1, 6)]
        [SerializeField] private int assemblySlotCount = 4;

        public Transform AssemblyAnchor => assemblyAnchor != null ? assemblyAnchor : transform;
        public Transform ScrapTrayMarker => scrapTrayMarker;
        public int AssemblySlotCount => assemblySlotCount;

        protected override Color GizmoColor => new Color(0.88f, 0.48f, 0.30f, 1f);
        protected override string GizmoShortLabel => "WORKSHOP";

        public void SetChildAnchors(Transform assembly, Transform scrapTray)
        {
            assemblyAnchor = assembly;
            scrapTrayMarker = scrapTray;
        }

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Transform anchor = AssemblyAnchor;
            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(anchor.position, anchor.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.up * 0.45f, new Vector3(1.80f, 0.90f, 1.20f));

            // 4 modular slot pads (Core, Chassis, Locomotion, Utility)
            float spacing = 0.38f;
            float startX = -((assemblySlotCount - 1) * spacing) * 0.5f;
            for (int i = 0; i < assemblySlotCount; i++)
            {
                Gizmos.DrawWireCube(new Vector3(startX + i * spacing, 0.08f, 0f), new Vector3(0.26f, 0.14f, 0.26f));
            }
            Gizmos.matrix = prev;

            if (scrapTrayMarker != null)
            {
                Gizmos.DrawLine(anchor.position, scrapTrayMarker.position);
                Gizmos.DrawWireCube(scrapTrayMarker.position + Vector3.up * 0.15f, new Vector3(0.85f, 0.30f, 0.65f));
            }
        }
    }
}
