using BedroomDoll.Interactions;
using UnityEngine;

namespace BedroomDoll.Player
{
    /// <summary>
    /// Detects the nearest in-range IInteractable around the player cloth doll (ignoring self)
    /// and invokes Interact(gameObject) when Player/Interact is pressed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        private const int OverlapBufferSize = 24;

        [Header("References")]
        [SerializeField] private DollInputReader inputReader;
        [Tooltip("Optional override for the overlap sphere origin. Defaults to transform.position + Probe Height Offset.")]
        [SerializeField] private Transform probeOrigin;

        [Header("Detection (10x Scale)")]
        [Min(0.2f)] [SerializeField] private float interactRadius = 2.4f;
        [Min(0f)] [SerializeField] private float probeHeightOffset = 0.8f;
        [SerializeField] private LayerMask interactMask = ~0;

        private readonly Collider[] m_OverlapBuffer = new Collider[OverlapBufferSize];

        private IInteractable m_CurrentTarget;

        public IInteractable CurrentTarget => IsTargetValid(m_CurrentTarget) ? m_CurrentTarget : null;
        public string CurrentPrompt => IsTargetValid(m_CurrentTarget) ? m_CurrentTarget.GetPrompt() : string.Empty;

        private void Awake()
        {
            if (inputReader == null)
            {
                inputReader = GetComponent<DollInputReader>();
            }
        }

        private void OnEnable()
        {
            if (inputReader != null)
            {
                inputReader.InteractPressed += HandleInteractPressed;
            }
        }

        private void OnDisable()
        {
            if (inputReader != null)
            {
                inputReader.InteractPressed -= HandleInteractPressed;
            }

            m_CurrentTarget = null;
        }

        private void Update()
        {
            RefreshTarget();
        }

        private void RefreshTarget()
        {
            Vector3 origin = GetProbeOrigin();
            int hitCount = Physics.OverlapSphereNonAlloc(
                origin,
                interactRadius,
                m_OverlapBuffer,
                interactMask,
                QueryTriggerInteraction.Collide);

            IInteractable nearest = null;
            float nearestSqrDist = float.PositiveInfinity;

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = m_OverlapBuffer[i];
                if (hit == null || hit.transform.IsChildOf(transform))
                {
                    continue;
                }

                IInteractable candidate = hit.GetComponentInParent<IInteractable>();
                if (!IsTargetValid(candidate))
                {
                    continue;
                }

                Vector3 closestPoint = GetSafeClosestPoint(hit, origin);
                float sqrDist = (closestPoint - origin).sqrMagnitude;
                if (sqrDist < nearestSqrDist)
                {
                    nearestSqrDist = sqrDist;
                    nearest = candidate;
                }
            }

            m_CurrentTarget = nearest;
        }

        private void HandleInteractPressed()
        {
            RefreshTarget();

            if (!IsTargetValid(m_CurrentTarget))
            {
                return;
            }

            m_CurrentTarget.Interact(gameObject);
        }

        private Vector3 GetProbeOrigin()
        {
            return probeOrigin != null
                ? probeOrigin.position
                : transform.position + Vector3.up * probeHeightOffset;
        }

        private static Vector3 GetSafeClosestPoint(Collider collider, Vector3 point)
        {
            if (collider is BoxCollider
                || collider is SphereCollider
                || collider is CapsuleCollider
                || (collider is MeshCollider meshCollider && meshCollider.convex))
            {
                return collider.ClosestPoint(point);
            }

            return collider.bounds.ClosestPoint(point);
        }

        private static bool IsTargetValid(IInteractable target)
        {
            if (target == null)
            {
                return false;
            }

            if (target is Object unityObj && unityObj == null)
            {
                return false;
            }

            return target.CanInteract;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.45f);
            Gizmos.DrawWireSphere(GetProbeOrigin(), interactRadius);
        }
    }
}
