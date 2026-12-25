using Seamkeep.Core;
using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// Pillar 3 & Sprint 1.9 — "Doll Soul Pack" (0 B/frame GC):
    /// 1. Stop-motion Button-Eye Squash-Blink driving dedicated Eye_L / Eye_R bone localScale.y
    ///    (1.0 -> 0.10 -> 1.0 over 0.12s) at randomized 3.0-6.0s intervals + 25% cute double-blink.
    /// 2. Velocity & jump-reactive damped spring physics in LateUpdate for Scarf_01 -> Scarf_02
    ///    and PomPom so cloth trails organically while running/jumping even on external Humanoid clips.
    /// 3. Pre-allocated warm floor micro-dust puffs on LandSettle, BrakeStop, and Box Pushing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamDollSoulFX : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SeamDollController controller;
        [SerializeField] private Transform eyeLeftBone;
        [SerializeField] private Transform eyeRightBone;
        [SerializeField] private Transform scarfBone1;
        [SerializeField] private Transform scarfBone2;
        [SerializeField] private Transform pomPomBone;
        [SerializeField] private ParticleSystem dustPuffs;

        [Header("Velocity & Jump Cloth Spring Tuning")]
        [SerializeField] private float scarfStiffness = 58.0f;
        [SerializeField] private float scarfDamping = 9.5f;
        [SerializeField] private float scarfMaxTrailAngle = 48.0f;
        [SerializeField] private float pomStiffness = 78.0f;
        [SerializeField] private float pomDamping = 8.2f;
        [SerializeField] private float pomMaxBounceAngle = 26.0f;

        private float _blinkCooldown;
        private float _blinkElapsed = -1f;
        private bool _pendingDoubleBlink;
        private bool _isSecondBlinkOfPair;
        private float _pushDustTimer;

        private Vector3 _eyeLeftBaseScale = Vector3.one;
        private Vector3 _eyeRightBaseScale = Vector3.one;
        private Quaternion _scarf1BaseLocalRot = Quaternion.identity;
        private Quaternion _scarf2BaseLocalRot = Quaternion.identity;
        private Quaternion _pomBaseLocalRot = Quaternion.identity;
        private bool _cachedRestPose;

        // 2nd-order damped spring state (0 GC scalars)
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
        private SeamDollSecondaryMotion _secondaryMotion;

        // Public readouts for Autonomous Playtester
        public bool IsBlinking => _blinkElapsed >= 0f;
        public float CurrentEyeScaleY { get; private set; } = 1f;
        public float MinEyeScaleYObserved { get; private set; } = 1f;
        public int BlinkCount { get; private set; }
        public int DustBurstCount { get; private set; }
        public float CurrentScarfTrailAngle => _secondaryMotion != null && _secondaryMotion.enabled ? _secondaryMotion.CurrentScarfTrailAngle : _scarf1Pitch;
        public float CurrentPomBounceAngle => _secondaryMotion != null && _secondaryMotion.enabled ? _secondaryMotion.CurrentPomBounceAngle : _pomPitch;

        public void ResetTelemetry()
        {
            BlinkCount = 0;
            DustBurstCount = 0;
            MinEyeScaleYObserved = 1f;
            _blinkElapsed = -1f;
            _pendingDoubleBlink = false;
            _isSecondBlinkOfPair = false;
            ResetSprings();
            ScheduleNextBlink();
        }

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<SeamDollController>();
            }

            _secondaryMotion = GetComponent<SeamDollSecondaryMotion>();
            ResolveSoulBones();
            CacheBaseTransforms();
            _prevRootPos = transform.position;
            ScheduleNextBlink();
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

            ApplyEyeScale(1f, 1f);
            RestoreSpringRestPose();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (controller != null && controller.IsPushing && controller.HorizontalSpeed > 0.35f)
            {
                _pushDustTimer += dt;
                if (_pushDustTimer >= 0.28f)
                {
                    _pushDustTimer = 0f;
                    EmitDust(2);
                }
            }
            else
            {
                _pushDustTimer = 0f;
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            UpdateButtonEyeBlink(dt);
            if (_secondaryMotion == null || !_secondaryMotion.enabled)
            {
                UpdateClothAndPomSprings(Mathf.Min(dt, 0.05f));
            }
        }

        private void UpdateButtonEyeBlink(float dt)
        {
            float blinkDur = controller != null && controller.Config != null ? controller.Config.BlinkDuration : 0.12f;

            if (_blinkElapsed >= 0f)
            {
                _blinkElapsed += dt;
                float u = Mathf.Clamp01(_blinkElapsed / Mathf.Max(0.04f, blinkDur));
                float squash = Mathf.Sin(Mathf.PI * u);
                float scaleY = Mathf.Lerp(1.0f, 0.10f, squash);
                float scaleX = Mathf.Lerp(1.0f, 1.10f, squash);

                CurrentEyeScaleY = scaleY;
                if (scaleY < MinEyeScaleYObserved)
                {
                    MinEyeScaleYObserved = scaleY;
                }

                ApplyEyeScale(scaleX, scaleY);

                if (u >= 1f)
                {
                    _blinkElapsed = -1f;
                    CurrentEyeScaleY = 1f;
                    ApplyEyeScale(1f, 1f);

                    if (_pendingDoubleBlink)
                    {
                        _pendingDoubleBlink = false;
                        _isSecondBlinkOfPair = true;
                        _blinkCooldown = 0.09f;
                    }
                    else
                    {
                        _isSecondBlinkOfPair = false;
                        ScheduleNextBlink();
                    }
                }
            }
            else
            {
                CurrentEyeScaleY = 1f;
                ApplyEyeScale(1f, 1f);

                _blinkCooldown -= dt;
                if (_blinkCooldown <= 0f)
                {
                    StartBlink();
                }
            }
        }

        private void UpdateClothAndPomSprings(float dt)
        {
            if (!_cachedRestPose)
            {
                CacheBaseTransforms();
            }

            Vector3 currPos = transform.position;
            Vector3 deltaPos = currPos - _prevRootPos;
            _prevRootPos = currPos;

            // Guard against teleports so scarf/pom-pom never snap violently
            if (deltaPos.sqrMagnitude > 2.25f)
            {
                ResetSprings();
                RestoreSpringRestPose();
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

            // Detect vertical acceleration impulse (jump takeoff / landing bounce)
            float vertAccel = Mathf.Clamp((vertVel - _prevVerticalVel) / dt, -40f, 40f);
            _prevVerticalVel = vertVel;

            float flutter = Mathf.Sin(Time.time * (7.5f + 8.5f * speedNorm)) * (1.2f + 5.5f * speedNorm);
            float fallLift = !isGrounded ? Mathf.Clamp(-vertVel * 3.2f, -12f, 32f) : 0f;

            // Scarf hangs downward (-Y) behind left shoulder: positive angle around transform.right trails BACKWARD (-Z) & UP!
            float targetScarf1Pitch = Mathf.Clamp(fwdSpeed * 7.8f + fallLift + flutter, -10f, scarfMaxTrailAngle);
            float targetScarf1Roll = Mathf.Clamp(-rightSpeed * 5.0f - turnRate * 14.0f + flutter * 0.45f, -24f, 24f);

            StepSpring(ref _scarf1Pitch, ref _scarf1PitchVel, targetScarf1Pitch, scarfStiffness, scarfDamping, dt);
            StepSpring(ref _scarf1Roll, ref _scarf1RollVel, targetScarf1Roll, scarfStiffness, scarfDamping, dt);

            // Second scarf segment trails first segment with slightly softer spring for whip follow-through
            float targetScarf2Pitch = Mathf.Clamp(_scarf1Pitch * 0.55f + flutter * 1.15f, -14f, 36f);
            float targetScarf2Roll = Mathf.Clamp(_scarf1Roll * 0.65f - turnRate * 8.0f, -24f, 24f);
            StepSpring(ref _scarf2Pitch, ref _scarf2PitchVel, targetScarf2Pitch, scarfStiffness * 0.72f, scarfDamping * 0.85f, dt);
            StepSpring(ref _scarf2Roll, ref _scarf2RollVel, targetScarf2Roll, scarfStiffness * 0.72f, scarfDamping * 0.85f, dt);

            // PomPom sits upward (+Y) on beanie: negative angle around transform.right lags BACKWARD (-Z)!
            float targetPomPitch = Mathf.Clamp(-fwdSpeed * 3.4f - vertAccel * 0.42f + (!isGrounded ? -vertVel * 1.4f : 0f), -pomMaxBounceAngle, pomMaxBounceAngle);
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

        private void ResetSprings()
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

        private void RestoreSpringRestPose()
        {
            if (!_cachedRestPose) return;
            if (scarfBone1 != null) scarfBone1.localRotation = _scarf1BaseLocalRot;
            if (scarfBone2 != null) scarfBone2.localRotation = _scarf2BaseLocalRot;
            if (pomPomBone != null) pomPomBone.localRotation = _pomBaseLocalRot;
        }

        private void CacheBaseTransforms()
        {
            if (eyeLeftBone != null) _eyeLeftBaseScale = eyeLeftBone.localScale;
            if (eyeRightBone != null) _eyeRightBaseScale = eyeRightBone.localScale;
            if (scarfBone1 != null) _scarf1BaseLocalRot = scarfBone1.localRotation;
            if (scarfBone2 != null) _scarf2BaseLocalRot = scarfBone2.localRotation;
            if (pomPomBone != null) _pomBaseLocalRot = pomPomBone.localRotation;
            _cachedRestPose = true;
        }

        private void StartBlink()
        {
            _blinkElapsed = 0f;
            BlinkCount++;

            float doubleChance = controller != null && controller.Config != null ? controller.Config.DoubleBlinkChance : 0.25f;
            if (!_isSecondBlinkOfPair && Random.value < doubleChance)
            {
                _pendingDoubleBlink = true;
            }
        }

        private void ScheduleNextBlink()
        {
            float minI = controller != null && controller.Config != null ? controller.Config.BlinkMinInterval : 3.0f;
            float maxI = controller != null && controller.Config != null ? controller.Config.BlinkMaxInterval : 6.0f;
            _blinkCooldown = Random.Range(minI, Mathf.Max(minI + 0.1f, maxI));
        }

        private void HandleLandImpact()
        {
            EmitDust(6);
            // Cute landing impact impulse on pom-pom & scarf!
            _pomPitchVel += 160f;
            _scarf1PitchVel += 95f;
        }

        private void HandleBrakeStarted()
        {
            EmitDust(4);
            _pomPitchVel += 120f;
            _scarf1PitchVel += 110f;
        }

        private void EmitDust(int count)
        {
            if (dustPuffs == null || count <= 0)
            {
                return;
            }

            dustPuffs.Emit(count);
            DustBurstCount++;
        }

        private void ApplyEyeScale(float sx, float sy)
        {
            if (eyeLeftBone != null)
            {
                eyeLeftBone.localScale = new Vector3(_eyeLeftBaseScale.x * sx, _eyeLeftBaseScale.y * sy, _eyeLeftBaseScale.z);
            }

            if (eyeRightBone != null)
            {
                eyeRightBone.localScale = new Vector3(_eyeRightBaseScale.x * sx, _eyeRightBaseScale.y * sy, _eyeRightBaseScale.z);
            }
        }

        private void ResolveSoulBones()
        {
            if (eyeLeftBone != null && eyeRightBone != null && scarfBone1 != null && scarfBone2 != null && pomPomBone != null)
            {
                return;
            }

            Transform[] all = GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (eyeLeftBone == null && t.name == "Eye_L") eyeLeftBone = t;
                else if (eyeRightBone == null && t.name == "Eye_R") eyeRightBone = t;
                else if (scarfBone1 == null && t.name == "Scarf_01") scarfBone1 = t;
                else if (scarfBone2 == null && t.name == "Scarf_02") scarfBone2 = t;
                else if (pomPomBone == null && t.name == "PomPom") pomPomBone = t;
            }
        }
    }
}
