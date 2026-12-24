using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Controlled, weighty pushable prop for SEAMKEEP platforming puzzles.
    /// Prevents chaotic Rigidbody impulses and marks the object as non-climbable during pushing.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PushableProp : MonoBehaviour
    {
        [SerializeField] private float resistance = 1.0f;
        [SerializeField] private float maxHorizontalSpeed = 2.4f;
        [SerializeField] private float stopDamping = 14.0f;
        [SerializeField] private bool allowLedgeClimb = false;

        private Rigidbody _rb;
        private Vector3 _pendingPushVelocity;
        private float _lastPushTime = -10f;

        public bool AllowLedgeClimb => allowLedgeClimb;
        public bool IsBeingPushed => (Time.time - _lastPushTime) < 0.08f;

        public Vector3 HorizontalVelocity
        {
            get
            {
                if (_rb == null) return Vector3.zero;
                Vector3 v = _rb.linearVelocity;
                return new Vector3(v.x, 0f, v.z);
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            ConfigureRigidbody();
        }

        private void OnValidate()
        {
            resistance = Mathf.Max(0.2f, resistance);
            maxHorizontalSpeed = Mathf.Max(0.25f, maxHorizontalSpeed);
            stopDamping = Mathf.Max(1.0f, stopDamping);
        }

        /// <summary>
        /// Applies a smooth, clamped horizontal push request from the doll controller (0 GC).
        /// </summary>
        public void ApplyPush(Vector3 horizontalDirection, float pushSpeed)
        {
            horizontalDirection.y = 0f;
            float sqrMag = horizontalDirection.sqrMagnitude;
            if (sqrMag < 1e-5f)
            {
                return;
            }

            Vector3 dir = horizontalDirection * (1f / Mathf.Sqrt(sqrMag));
            float targetSpeed = Mathf.Clamp(pushSpeed / resistance, 0f, maxHorizontalSpeed);
            _pendingPushVelocity = dir * targetSpeed;
            _lastPushTime = Time.time;
        }

        /// <summary>
        /// Immediately cancels pending horizontal push velocity (used during static-friction brace-in).
        /// </summary>
        public void HoldStill()
        {
            _pendingPushVelocity = Vector3.zero;
            _lastPushTime = -10f;
            if (_rb != null && !_rb.isKinematic)
            {
                Vector3 v = _rb.linearVelocity;
                _rb.linearVelocity = new Vector3(0f, v.y, 0f);
            }
        }

        private void FixedUpdate()
        {
            if (_rb == null || _rb.isKinematic)
            {
                return;
            }

            Vector3 currentVel = _rb.linearVelocity;
            Vector3 horizontalVel = new Vector3(currentVel.x, 0f, currentVel.z);

            if (IsBeingPushed)
            {
                horizontalVel = Vector3.MoveTowards(horizontalVel, _pendingPushVelocity, 24f * Time.fixedDeltaTime);
            }
            else
            {
                horizontalVel = Vector3.MoveTowards(horizontalVel, Vector3.zero, stopDamping * Time.fixedDeltaTime);
            }

            _rb.linearVelocity = new Vector3(horizontalVel.x, currentVel.y, horizontalVel.z);
        }

        private void ConfigureRigidbody()
        {
            if (_rb == null)
            {
                return;
            }

            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }
    }
}
