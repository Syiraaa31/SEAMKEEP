using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Semantic socket for Quiet Moment Perches ("Duduk & Menikmati Suasana", Phase 4B-3+):
    /// window sills, bookstack overlooks, cozy base corners, and balcony rims.
    /// </summary>
    public sealed class SeamQuietPerchSocket : SeamWorldSocketBase
    {
        [Header("Quiet Perch Framing")]
        [SerializeField] private Transform seatTransform;
        [SerializeField] private Transform cameraFramingTransform;
        [SerializeField] private string ambientCueId = "audio.quiet.afternoon_breeze";

        public Transform SeatTransform => seatTransform != null ? seatTransform : transform;
        public Transform CameraFramingTransform => cameraFramingTransform;
        public string AmbientCueId => ambientCueId;

        protected override Color GizmoColor => new Color(0.56f, 0.76f, 0.96f, 1f);
        protected override string GizmoShortLabel => "PERCH";

        public void SetChildAnchors(Transform seat, Transform camFrame, string cueId)
        {
            seatTransform = seat;
            cameraFramingTransform = camFrame;
            if (!string.IsNullOrEmpty(cueId)) ambientCueId = cueId;
        }

        protected override void DrawSocketGizmoGeometry(bool selected)
        {
            Transform seat = SeatTransform;
            Vector3 sp = seat.position;
            Gizmos.DrawWireCube(sp + Vector3.up * 0.12f, new Vector3(0.55f, 0.24f, 0.55f));
            Gizmos.DrawLine(sp + Vector3.up * 0.15f, sp + Vector3.up * 0.15f + seat.forward * 0.75f);

            if (cameraFramingTransform != null)
            {
                Vector3 cp = cameraFramingTransform.position;
                Gizmos.DrawLine(sp + Vector3.up * 0.35f, cp);
                Gizmos.DrawWireCube(cp, new Vector3(0.28f, 0.20f, 0.36f));
            }
        }
    }
}
