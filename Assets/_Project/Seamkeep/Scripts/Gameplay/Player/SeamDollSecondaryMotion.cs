using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// SEAMKEEP Phase 4R-2.5 — Zero-GC Secondary Cloth & Pom-Pom Motion Controller.
    /// Drives velocity-, turn-, jump-, and gentle-breeze-reactive 2nd-order damped springs on
    /// SK_SeamDoll's Scarf_01 -> Scarf_02 chain and beanie PomPom in LateUpdate.
    /// Strictly 0 B/frame GC.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamDollSecondaryMotion : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SeamDollController controller;
        [SerializeField] private Transform scarfBone1;
        [SerializeField] private Transform scarfBone2;
        [SerializeField] private Transform pomPomBone;

        [Header("Scarf Spring Tuning")]
        [SerializeField] private float scarfStiffness = 56.0f;
        [SerializeField] private float scarfDamping = 9.2f;
        [SerializeField] private float scarfMaxTrailAngle = 48.0f;

        [Header("Pom-Pom Spring Tuning")]
        [SerializeField] private float pomStiffness = 76.0f;
        [SerializeField] private float pomDamping = 8.0f;
        [SerializeField] private float pomMaxBounceAngle = 26.0f;

        private Quaternion _scarf1BaseLocalRot = Quaternion.identity;
        private Quaternion _scarf2BaseLocalRot = Quaternion.identity;
        private Quaternion _pomBaseLocalRot = Quaternion.identity;
        private bool _cachedRestPose;

        private Vector3 _prevRootPos;
        private float _prevVerticalVel;

        private float _scarf1Pitch;
        private float _scarf1PitchVel;
        private float _scarf1Roll;
        private float _scarf1RollVel;

        private float _scarf2Pitch;
        private float _scarf2PitchVel;
        private float _scarf2Roll;
        private float _scarf2RollVel;

        private float _pomPitch;
        private float _pomPitchVel;
        private float _pomRoll;
        private float _pomRollVel;

        public float CurrentScarfTrailAngle => _scarf1Pitch;
        public float CurrentPomBounceAngle => _pomPitch;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<SeamDollController>();
            ResolveBones();
            CacheRestPose();
            _prevRootPos = transform.position;
        }

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.OnLandImpact += HandleLandImpact;
                controller.OnBrakeStarted += HandleBrakeStarted;
            }

            _prevRootPos = transform.position;
            ResetSprings();
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.OnLandImpact -= HandleLandImpact;
                controller.OnBrakeStarted -= HandleBrakeStarted;
            }

            RestoreRestPose();
        }

        public void ResetSprings()
        {
            _scarf1Pitch = 0f;
            _scarf1PitchVel = 0f;
            _scarf1Roll = 0f;
            _scarf1RollVel = 0f;
            _scarf2Pitch = 0f;
            _scarf2PitchVel = 0f;
            _scarf2Roll = 0f;
            _scarf2RollVel = 0f;
            _pomPitch = 0f;
            _pomPitchVel = 0f;
            _pomRoll = 0f;
            _pomRollVel = 0f;
            _prevVerticalVel = 0f;
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            if (!_cachedRestPose)
            {
                CacheRestPose();
            }

            Vector3 currPos = transform.position;
            Vector3 deltaPos = currPos - _prevRootPos;
            _prevRootPos = currPos;

            if (deltaPos.sqrMagnitude > 2.25f)
            {
                ResetSprings();
                RestoreRestPose();
                return;
            }

            Vector3 worldVel = deltaPos / dt;
            float fwdSpeed = Vector3.Dot(worldVel, transform.forward);
            float rightSpeed = Vector3.Dot(worldVel, transform.right);
            float vertVel = controller != null ? controller.VerticalVelocity : worldVel.y;
            bool isGrounded = controller == null || controller.IsGrounded;
            float runSpeed = controller != null && controller.Config != null ? Mathf.Max(1f, controller.Config.RunSpeed) : 4.65f;
            float speedNorm = Mathf.Clamp01(Mathf.Abs(fwdSpeed) / runSpeed);
            float turnRate = controller != null ? controller.NormalizedTurnRate : 0f;

            float vertAccel = Mathf.Clamp((vertVel - _prevVerticalVel) / dt, -40f, 40f);
            _prevVerticalVel = vertVel;

            // Subtle ambient bedroom breeze even while standing still, scaling up into lively trail while running
            float ambientBreeze = Mathf.Sin(Time.time * 2.1f) * 1.4f;
            float flutter = ambientBreeze + Mathf.Sin(Time.time * (7.5f + 8.5f * speedNorm)) * (0.9f + 5.2f * speedNorm);
            float fallLift = !isGrounded ? Mathf.Clamp(-vertVel * 3.2f, -12f, 32f) : 0f;

            float targetScarf1Pitch = Mathf.Clamp(fwdSpeed * 7.8f + fallLift + flutter, -10f, scarfMaxTrailAngle);
            float targetScarf1Roll = Mathf.Clamp(-rightSpeed * 5.0f - turnRate * 14.0f + flutter * 0.45f, -24f, 24f);

            StepSpring(ref _scarf1Pitch, ref _scarf1PitchVel, targetScarf1Pitch, scarfStiffness, scarfDamping, dt);
            StepSpring(ref _scarf1Roll, ref _scarf1RollVel, targetScarf1Roll, scarfStiffness, scarfDamping, dt);

            float targetScarf2Pitch = Mathf.Clamp(_scarf1Pitch * 0.58f + flutter * 1.15f, -14f, 38f);
            float targetScarf2Roll = Mathf.Clamp(_scarf1Roll * 0.68f - turnRate * 8.0f, -24f, 24f);
            StepSpring(ref _scarf2Pitch, ref _scarf2PitchVel, targetScarf2Pitch, scarfStiffness * 0.72f, scarfDamping * 0.85f, dt);
            StepSpring(ref _scarf2Roll, ref _scarf2RollVel, targetScarf2Roll, scarfStiffness * 0.72f, scarfDamping * 0.85f, dt);

            float targetPomPitch = Mathf.Clamp(
                -fwdSpeed * 3.4f - vertAccel * 0.42f + (!isGrounded ? -vertVel * 1.4f : 0f),
                -pomMaxBounceAngle,
                pomMaxBounceAngle);
            float targetPomRoll = Mathf.Clamp(rightSpeed * 3.2f + turnRate * 10.5f, -18f, 18f);
            StepSpring(ref _pomPitch, ref _pomPitchVel, targetPomPitch, pomStiffness, pomDamping, dt);
            StepSpring(ref _pomRoll, ref _pomRollVel, targetPomRoll, pomStiffness, pomDamping, dt);

            Vector3 axisRight = transform.right;
            Vector3 axisFwd = transform.forward;

            if (scarfBone1 != null)
            {
                scarfBone1.localRotation = _scarf1BaseLocalRot;
                Quaternion delta1 = Quaternion.AngleAxis(_scarf1Pitch, axisRight) * Quaternion.AngleAxis(_scarf1Roll, axisFwd);
                scarfBone1.rotation = delta1 * scarfBone1.rotation;
            }

            if (scarfBone2 != null)
            {
                scarfBone2.localRotation = _scarf2BaseLocalRot;
                Quaternion delta2 = Quaternion.AngleAxis(_scarf2Pitch, axisRight) * Quaternion.AngleAxis(_scarf2Roll, axisFwd);
                scarfBone2.rotation = delta2 * scarfBone2.rotation;
            }

            if (pomPomBone != null)
            {
                pomPomBone.localRotation = _pomBaseLocalRot;
                Quaternion deltaPom = Quaternion.AngleAxis(_pomPitch, axisRight) * Quaternion.AngleAxis(_pomRoll, axisFwd);
                pomPomBone.rotation = deltaPom * pomPomBone.rotation;
            }
        }

        private static void StepSpring(ref float value, ref float velocity, float target, float stiffness, float damping, float dt)
        {
            float force = (target - value) * stiffness - velocity * damping;
            velocity += force * dt;
            value += velocity * dt;
        }

        private void HandleLandImpact()
        {
            _pomPitchVel += 160f;
            _scarf1PitchVel += 95f;
        }

        private void HandleBrakeStarted()
        {
            _pomPitchVel += 120f;
            _scarf1PitchVel += 110f;
        }

        private void RestoreRestPose()
        {
            if (!_cachedRestPose) return;
            if (scarfBone1 != null) scarfBone1.localRotation = _scarf1BaseLocalRot;
            if (scarfBone2 != null) scarfBone2.localRotation = _scarf2BaseLocalRot;
            if (pomPomBone != null) pomPomBone.localRotation = _pomBaseLocalRot;
        }

        private void CacheRestPose()
        {
            if (scarfBone1 != null) _scarf1BaseLocalRot = scarfBone1.localRotation;
            if (scarfBone2 != null) _scarf2BaseLocalRot = scarfBone2.localRotation;
            if (pomPomBone != null) _pomBaseLocalRot = pomPomBone.localRotation;
            _cachedRestPose = true;
        }

        private void ResolveBones()
        {
            if (scarfBone1 != null && scarfBone2 != null && pomPomBone != null) return;
            Transform[] all = GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (scarfBone1 == null && t.name == "Scarf_01") scarfBone1 = t;
                else if (scarfBone2 == null && t.name == "Scarf_02") scarfBone2 = t;
                else if (pomPomBone == null && t.name == "PomPom") pomPomBone = t;
            }
        }
    }
}
