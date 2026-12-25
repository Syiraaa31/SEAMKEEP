using Seamkeep.Core;
using Seamkeep.World;
using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// SEAMKEEP Phase 4R-2.5 — Zero-GC Expressive Head Look-At Controller.
    /// Gently turns SK_SeamDoll's Head (and a subtle fraction of Neck) toward nearby living plush companions
    /// (such as Bulu), focused interactables, or the active camera gaze when standing/walking.
    /// Automatically yields during LedgeClimbing, Pushing, LowHopping, and BoredIdles so it never fights
    /// core traversal IK or animations. Strictly 0 B/frame GC in LateUpdate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamDollHeadLook : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SeamDollController controller;
        [SerializeField] private SeamDollAnimatorBridge animatorBridge;
        [SerializeField] private Transform headBone;
        [SerializeField] private Transform neckBone;

        [Header("Look-At Tuning")]
        [SerializeField] private float interestRadiusUu = 10.5f;
        [SerializeField] private float maxYawDegrees = 34.0f;
        [SerializeField] private float maxPitchDegrees = 18.0f;
        [SerializeField] private float neckShare = 0.28f;
        [SerializeField] private float smoothSpeed = 6.5f;
        [SerializeField] private float scanIntervalSec = 0.35f;

        private Transform _cachedBuluTransform;
        private Camera _cachedMainCamera;
        private float _scanTimer;
        private float _currentYaw;
        private float _currentPitch;
        private float _blendWeight;

        public float CurrentLookYaw => _currentYaw;
        public float CurrentLookPitch => _currentPitch;
        public float CurrentBlendWeight => _blendWeight;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<SeamDollController>();
            if (animatorBridge == null) animatorBridge = GetComponent<SeamDollAnimatorBridge>();
            ResolveBones();
            _cachedMainCamera = Camera.main;
        }

        private void Start()
        {
            RefreshInterestTarget();
        }

        private void LateUpdate()
        {
            if (headBone == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            _scanTimer -= dt;
            if (_scanTimer <= 0f)
            {
                _scanTimer = Mathf.Max(0.15f, scanIntervalSec);
                if (_cachedMainCamera == null) _cachedMainCamera = Camera.main;
                if (_cachedBuluTransform == null) RefreshInterestTarget();
            }

            bool allowLook = controller == null || (
                controller.State != SeamLocomotionState.LedgeClimbing
                && controller.State != SeamLocomotionState.Pushing
                && controller.State != SeamLocomotionState.LowHopping
                && (animatorBridge == null || !animatorBridge.IsPlayingBoredIdle));

            float targetWeight = allowLook ? 1f : 0f;
            _blendWeight = Mathf.MoveTowards(_blendWeight, targetWeight, 5.5f * dt);

            float targetYaw = 0f;
            float targetPitch = 0f;

            if (_blendWeight > 0.001f)
            {
                Vector3 headPos = headBone.position;
                bool hasTarget = false;
                Vector3 worldDir = Vector3.zero;

                // Priority 1: Nearby living plush companion (Bulu) within interestRadiusUu
                if (_cachedBuluTransform != null && _cachedBuluTransform.gameObject.activeInHierarchy)
                {
                    Vector3 toBulu = (_cachedBuluTransform.position + Vector3.up * 2.1f) - headPos;
                    float distSq = toBulu.sqrMagnitude;
                    if (distSq > 0.25f && distSq <= interestRadiusUu * interestRadiusUu)
                    {
                        Vector3 localToBulu = transform.InverseTransformDirection(toBulu.normalized);
                        if (localToBulu.z > 0.15f)
                        {
                            worldDir = toBulu.normalized;
                            hasTarget = true;
                        }
                    }
                }

                // Priority 2: Gentle camera-forward curiosity glance when idle or walking slowly
                if (!hasTarget && _cachedMainCamera != null && (controller == null || controller.HorizontalSpeed < 2.2f))
                {
                    Vector3 camFwd = _cachedMainCamera.transform.forward;
                    Vector3 localCam = transform.InverseTransformDirection(camFwd);
                    if (localCam.z > 0.35f)
                    {
                        worldDir = camFwd;
                        hasTarget = true;
                    }
                }

                if (hasTarget)
                {
                    Vector3 localDir = transform.InverseTransformDirection(worldDir);
                    float rawYaw = Mathf.Atan2(localDir.x, Mathf.Max(0.05f, localDir.z)) * Mathf.Rad2Deg;
                    float horizLen = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
                    float rawPitch = -Mathf.Atan2(localDir.y, Mathf.Max(0.05f, horizLen)) * Mathf.Rad2Deg;

                    targetYaw = Mathf.Clamp(rawYaw, -maxYawDegrees, maxYawDegrees);
                    targetPitch = Mathf.Clamp(rawPitch, -maxPitchDegrees, maxPitchDegrees);
                }
            }

            float alpha = 1f - Mathf.Exp(-smoothSpeed * dt);
            _currentYaw = Mathf.Lerp(_currentYaw, targetYaw, alpha);
            _currentPitch = Mathf.Lerp(_currentPitch, targetPitch, alpha);

            float appliedYaw = _currentYaw * _blendWeight;
            float appliedPitch = _currentPitch * _blendWeight;

            if (Mathf.Abs(appliedYaw) < 0.05f && Mathf.Abs(appliedPitch) < 0.05f)
            {
                return;
            }

            Vector3 upAxis = transform.up;
            Vector3 rightAxis = transform.right;

            if (neckBone != null && neckShare > 0.01f)
            {
                Quaternion neckDelta = Quaternion.AngleAxis(appliedYaw * neckShare, upAxis)
                    * Quaternion.AngleAxis(appliedPitch * neckShare, rightAxis);
                neckBone.rotation = neckDelta * neckBone.rotation;

                float headShare = 1f - neckShare;
                Quaternion headDelta = Quaternion.AngleAxis(appliedYaw * headShare, upAxis)
                    * Quaternion.AngleAxis(appliedPitch * headShare, rightAxis);
                headBone.rotation = headDelta * headBone.rotation;
            }
            else
            {
                Quaternion headDelta = Quaternion.AngleAxis(appliedYaw, upAxis)
                    * Quaternion.AngleAxis(appliedPitch, rightAxis);
                headBone.rotation = headDelta * headBone.rotation;
            }
        }

        private void RefreshInterestTarget()
        {
            SeamLivingPlushNpc plush = Object.FindFirstObjectByType<SeamLivingPlushNpc>();
            _cachedBuluTransform = plush != null ? plush.transform : null;
        }

        private void ResolveBones()
        {
            if (headBone != null && neckBone != null) return;
            Transform[] all = GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (headBone == null && t.name == "Head") headBone = t;
                else if (neckBone == null && t.name == "Neck") neckBone = t;
            }
        }
    }
}
