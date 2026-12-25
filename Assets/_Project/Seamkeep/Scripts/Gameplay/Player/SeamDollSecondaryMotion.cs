using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// SEAMKEEP Phase 4R-2.8 — Zero-GC Secondary Cloth & Pom-Pom Motion Controller.
    /// Drives velocity-, turn-, jump-, and gentle-breeze-reactive 2nd-order damped springs on
    /// SK_SeamDoll's REAL skinned mesh bones: ScarfTail_L (206 verts), ScarfTail_R (150 verts),
    /// and Beanie_Pom (1206 verts) in LateUpdate (after Animator evaluation).
    /// Strictly 0 B/frame GC.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamDollSecondaryMotion : MonoBehaviour
    {
        [Header("References (Skinned Mesh Bones)")]
        [SerializeField] private SeamDollController controller;
        [SerializeField] private Transform scarfLeftBone;
        [SerializeField] private Transform scarfRightBone;
        [SerializeField] private Transform beaniePomBone;

        [Header("Scarf Spring Tuning")]
        [SerializeField] private float scarfStiffness = 58.0f;
        [SerializeField] private float scarfDamping = 7.8f;
        [SerializeField] private float scarfMaxTrailAngle = 52.0f;

        [Header("Beanie Pom-Pom Spring Tuning")]
        [SerializeField] private float pomStiffness = 78.0f;
        [SerializeField] private float pomDamping = 7.2f;
        [SerializeField] private float pomMaxBounceAngle = 28.0f;

        private Quaternion _scarfLeftRestLocalRot = Quaternion.identity;
        private Quaternion _scarfRightRestLocalRot = Quaternion.identity;
        private Quaternion _pomRestLocalRot = Quaternion.identity;
        private bool _cachedRestPose;

        private Vector3 _prevRootPos;
        private float _prevYawDeg;
        private float _prevVerticalVel;

        private float _scarfLPitch;
        private float _scarfLPitchVel;
        private float _scarfLRoll;
        private float _scarfLRollVel;

        private float _scarfRPitch;
        private float _scarfRPitchVel;
        private float _scarfRRoll;
        private float _scarfRRollVel;

        private float _pomPitch;
        private float _pomPitchVel;
        private float _pomRoll;
        private float _pomRollVel;

        public Transform ScarfLeftBone => scarfLeftBone;
        public Transform ScarfRightBone => scarfRightBone;
        public Transform BeaniePomBone => beaniePomBone;

        public float CurrentScarfLeftAngleDeg => Mathf.Sqrt(_scarfLPitch * _scarfLPitch + _scarfLRoll * _scarfLRoll);
        public float CurrentScarfRightAngleDeg => Mathf.Sqrt(_scarfRPitch * _scarfRPitch + _scarfRRoll * _scarfRRoll);
        public float CurrentScarfMaxAngleDeg => Mathf.Max(CurrentScarfLeftAngleDeg, CurrentScarfRightAngleDeg);
        public float CurrentScarfTrailAngle => _scarfLPitch;
        public float CurrentPomBounceAngle => _pomPitch;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<SeamDollController>();
            ResolveBones();
            CacheRestPose();
            _prevRootPos = transform.position;
            _prevYawDeg = transform.eulerAngles.y;
        }

        private void OnEnable()
        {
            ResolveBones();
            if (controller != null)
            {
                controller.OnLandImpact += HandleLandImpact;
                controller.OnBrakeStarted += HandleBrakeStarted;
            }

            _prevRootPos = transform.position;
            _prevYawDeg = transform.eulerAngles.y;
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
            _scarfLPitch = 0f;
            _scarfLPitchVel = 0f;
            _scarfLRoll = 0f;
            _scarfLRollVel = 0f;
            _scarfRPitch = 0f;
            _scarfRPitchVel = 0f;
            _scarfRRoll = 0f;
            _scarfRRollVel = 0f;
            _pomPitch = 0f;
            _pomPitchVel = 0f;
            _pomRoll = 0f;
            _pomRollVel = 0f;
            _prevVerticalVel = 0f;
        }

        public void ForceResolveBones()
        {
            scarfLeftBone = null;
            scarfRightBone = null;
            beaniePomBone = null;
            _cachedRestPose = false;
            ResolveBones();
            CacheRestPose();
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            if (scarfLeftBone == null || scarfRightBone == null || beaniePomBone == null)
            {
                ResolveBones();
            }

            if (!_cachedRestPose)
            {
                CacheRestPose();
            }

            Vector3 currPos = transform.position;
            Vector3 deltaPos = currPos - _prevRootPos;
            _prevRootPos = currPos;

            float currYaw = transform.eulerAngles.y;
            float yawRateDegPerSec = Mathf.DeltaAngle(_prevYawDeg, currYaw) / dt;
            _prevYawDeg = currYaw;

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
            float turnNorm = controller != null
                ? controller.NormalizedTurnRate
                : Mathf.Clamp(yawRateDegPerSec / 180f, -1.5f, 1.5f);
            float turnForce = Mathf.Clamp(yawRateDegPerSec * 0.12f + turnNorm * 16.0f, -28f, 28f);

            float vertAccel = Mathf.Clamp((vertVel - _prevVerticalVel) / dt, -40f, 40f);
            _prevVerticalVel = vertVel;

            // Gentle bedroom breeze even while standing still (~3.5-5 deg), scaling into expressive trail (>= 20-38 deg) when running/turning!
            float t = Time.time;
            float breezeL = Mathf.Sin(t * 1.85f) * 3.8f + Mathf.Sin(t * 3.4f) * 1.4f;
            float breezeR = Mathf.Sin(t * 1.85f + 0.95f) * 3.8f + Mathf.Sin(t * 3.1f + 0.6f) * 1.4f;
            float runFlutterL = Mathf.Sin(t * (7.2f + 6.5f * speedNorm)) * (1.2f + 6.8f * speedNorm);
            float runFlutterR = Mathf.Sin(t * (7.2f + 6.5f * speedNorm) + 1.15f) * (1.2f + 6.8f * speedNorm);
            float fallLift = !isGrounded ? Mathf.Clamp(-vertVel * 3.8f, -12f, 36f) : 0f;

            float targetLPitch = Mathf.Clamp(fwdSpeed * 8.2f + fallLift + breezeL + runFlutterL, -14f, scarfMaxTrailAngle);
            float targetLRoll = Mathf.Clamp(-rightSpeed * 5.8f - turnForce + breezeL * 0.65f, -30f, 30f);

            float targetRPitch = Mathf.Clamp(fwdSpeed * 7.6f + fallLift + breezeR + runFlutterR, -14f, scarfMaxTrailAngle);
            float targetRRoll = Mathf.Clamp(-rightSpeed * 5.2f - turnForce * 0.92f - breezeR * 0.65f, -30f, 30f);

            StepSpring(ref _scarfLPitch, ref _scarfLPitchVel, targetLPitch, scarfStiffness, scarfDamping, dt);
            StepSpring(ref _scarfLRoll, ref _scarfLRollVel, targetLRoll, scarfStiffness, scarfDamping, dt);
            StepSpring(ref _scarfRPitch, ref _scarfRPitchVel, targetRPitch, scarfStiffness * 0.92f, scarfDamping * 0.95f, dt);
            StepSpring(ref _scarfRRoll, ref _scarfRRollVel, targetRRoll, scarfStiffness * 0.92f, scarfDamping * 0.95f, dt);

            float pomBreeze = Mathf.Sin(t * 2.2f + 0.4f) * 2.2f;
            float targetPomPitch = Mathf.Clamp(
                -fwdSpeed * 3.8f - vertAccel * 0.46f + (!isGrounded ? -vertVel * 1.6f : 0f) + pomBreeze,
                -pomMaxBounceAngle,
                pomMaxBounceAngle);
            float targetPomRoll = Mathf.Clamp(rightSpeed * 3.6f + turnForce * 0.65f, -22f, 22f);
            StepSpring(ref _pomPitch, ref _pomPitchVel, targetPomPitch, pomStiffness, pomDamping, dt);
            StepSpring(ref _pomRoll, ref _pomRollVel, targetPomRoll, pomStiffness, pomDamping, dt);

            Vector3 axisRight = transform.right;
            Vector3 axisFwd = transform.forward;

            // Apply strictly AFTER Animator evaluates (LateUpdate) using cached rest pose so Animator never overwrites motion!
            if (scarfLeftBone != null)
            {
                scarfLeftBone.localRotation = _scarfLeftRestLocalRot;
                Quaternion deltaL = Quaternion.AngleAxis(_scarfLPitch, axisRight) * Quaternion.AngleAxis(_scarfLRoll, axisFwd);
                scarfLeftBone.rotation = deltaL * scarfLeftBone.rotation;
            }

            if (scarfRightBone != null)
            {
                scarfRightBone.localRotation = _scarfRightRestLocalRot;
                Quaternion deltaR = Quaternion.AngleAxis(_scarfRPitch, axisRight) * Quaternion.AngleAxis(_scarfRRoll, axisFwd);
                scarfRightBone.rotation = deltaR * scarfRightBone.rotation;
            }

            if (beaniePomBone != null)
            {
                beaniePomBone.localRotation = _pomRestLocalRot;
                Quaternion deltaPom = Quaternion.AngleAxis(_pomPitch, axisRight) * Quaternion.AngleAxis(_pomRoll, axisFwd);
                beaniePomBone.rotation = deltaPom * beaniePomBone.rotation;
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
            _pomPitchVel += 180f;
            _scarfLPitchVel += 115f;
            _scarfRPitchVel += 105f;
        }

        private void HandleBrakeStarted()
        {
            _pomPitchVel += 135f;
            _scarfLPitchVel += 125f;
            _scarfRPitchVel += 115f;
        }

        private void RestoreRestPose()
        {
            if (!_cachedRestPose) return;
            if (scarfLeftBone != null) scarfLeftBone.localRotation = _scarfLeftRestLocalRot;
            if (scarfRightBone != null) scarfRightBone.localRotation = _scarfRightRestLocalRot;
            if (beaniePomBone != null) beaniePomBone.localRotation = _pomRestLocalRot;
        }

        private void CacheRestPose()
        {
            if (scarfLeftBone != null) _scarfLeftRestLocalRot = scarfLeftBone.localRotation;
            if (scarfRightBone != null) _scarfRightRestLocalRot = scarfRightBone.localRotation;
            if (beaniePomBone != null) _pomRestLocalRot = beaniePomBone.localRotation;
            _cachedRestPose = (scarfLeftBone != null || scarfRightBone != null || beaniePomBone != null);
        }

        private void ResolveBones()
        {
            if (scarfLeftBone != null && scarfRightBone != null && beaniePomBone != null) return;
            Transform[] all = GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (scarfLeftBone == null && t.name == "ScarfTail_L") scarfLeftBone = t;
                else if (scarfRightBone == null && t.name == "ScarfTail_R") scarfRightBone = t;
                else if (beaniePomBone == null && t.name == "Beanie_Pom") beaniePomBone = t;
            }
        }
    }
}
