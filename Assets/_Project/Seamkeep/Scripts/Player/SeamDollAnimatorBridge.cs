using Seamkeep.Core;
using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// Bridges SeamDollController state to SK_SeamDoll's Generic Rig AnimatorController
    /// (damped Idle/Walk/Run BlendTree, smooth CrossFadeInFixedTime transitions, playful
    /// Bored Idles with instant input cancel, and subtle additive torso-bank & head-look polish).
    /// Zero procedural leg overrides, 0 B/frame GC.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamDollAnimatorBridge : MonoBehaviour
    {
        private static readonly int ParamSpeed = Animator.StringToHash("Speed");
        private static readonly int ParamIsGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int ParamVerticalSpeed = Animator.StringToHash("VerticalSpeed");

        private static readonly int StateLocomotion = Animator.StringToHash("Locomotion");
        private static readonly int StateCrouchLocomotion = Animator.StringToHash("CrouchLocomotion");
        private static readonly int StateBrakeStop = Animator.StringToHash("BrakeStop");
        private static readonly int StateJumpStart = Animator.StringToHash("JumpStart");
        private static readonly int StateFall = Animator.StringToHash("Fall");
        private static readonly int StateLandSettle = Animator.StringToHash("LandSettle");
        private static readonly int StateLedgeClimb = Animator.StringToHash("LedgeClimb");
        private static readonly int StatePush = Animator.StringToHash("Push");
        private static readonly int StateIdleBoredA = Animator.StringToHash("IdleBoredA");
        private static readonly int StateIdleBoredB = Animator.StringToHash("IdleBoredB");

        [Header("Core References")]
        [SerializeField] private SeamDollController controller;
        [SerializeField] private Animator animator;

        [Header("Optional Subtle Polish Bones (Additive Only)")]
        [SerializeField] private Transform torsoBankBone;
        [SerializeField] private Transform headLookBone;

        [Header("Blend & Polish Tuning")]
        [SerializeField] private float speedDampTime = 0.08f;
        [SerializeField] private float maxTurnBankDegrees = 0.0f;
        [SerializeField] private float maxHeadYawDegrees = 10.0f;
        [SerializeField] private float polishSmoothSpeed = 10.0f;

        private int _lastTransitionSerial = -1;
        private bool _wasCrouching;
        private float _dampedSpeed;
        private float _currentBankAngle;
        private float _currentHeadYaw;
        private float _currentLedgeGlancePitch;
        private float _polishWeight = 1f;

        // Playful Bored-Idle timer state
        private float _idleStillTimer;
        private float _nextBoredIdleThreshold = 7.0f;
        private float _boredIdleRemaining;
        private bool _nextIsLookAround;

        public bool IsPlayingBoredIdle => _boredIdleRemaining > 0f;
        public int BoredIdleTriggerCount { get; private set; }
        public string LastBoredIdleName { get; private set; } = string.Empty;

        public void ResetTelemetry()
        {
            BoredIdleTriggerCount = 0;
            LastBoredIdleName = string.Empty;
            _idleStillTimer = 0f;
            _boredIdleRemaining = 0f;
            PickNextBoredIdleThreshold();
        }

        private void Awake()
        {
            if (controller == null) controller = GetComponent<SeamDollController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
            }

            ResolveOptionalBones();
            PickNextBoredIdleThreshold();
        }

        private void OnEnable()
        {
            if (animator != null)
            {
                animator.applyRootMotion = false;
            }
        }

        private void Update()
        {
            if (controller == null || animator == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            float targetSpeed = controller.State == SeamLocomotionState.Grounded ? controller.HorizontalSpeed : 0f;
            float blendFactor = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, speedDampTime));
            _dampedSpeed = Mathf.Lerp(_dampedSpeed, targetSpeed, blendFactor);

            animator.SetFloat(ParamSpeed, _dampedSpeed);
            animator.SetBool(ParamIsGrounded, controller.IsGrounded);
            animator.SetFloat(ParamVerticalSpeed, controller.VerticalVelocity);

            if (controller.StateTransitionSerial != _lastTransitionSerial)
            {
                _lastTransitionSerial = controller.StateTransitionSerial;
                _wasCrouching = controller.IsCrouching;
                CancelBoredIdleIfNeeded(crossfadeToLocomotion: false);
                CrossFadeToState(controller.State);
                return;
            }

            // Smooth crossfade between standing Locomotion and CrouchLocomotion while grounded
            if (controller.State == SeamLocomotionState.Grounded && controller.IsCrouching != _wasCrouching)
            {
                _wasCrouching = controller.IsCrouching;
                CancelBoredIdleIfNeeded(crossfadeToLocomotion: false);
                animator.CrossFadeInFixedTime(_wasCrouching ? StateCrouchLocomotion : StateLocomotion, 0.14f, 0);
                return;
            }

            UpdateBoredIdles(dt);
        }

        private void LateUpdate()
        {
            if (controller == null)
            {
                return;
            }

            float dt = Time.deltaTime;

            // Subtle upward glance toward ledge lip during 0.08s approach & early grab beat
            float targetGlancePitch = (controller.State == SeamLocomotionState.LedgeClimbing
                && (controller.IsInLedgeApproach || controller.LedgeClimbNormalizedTime < 0.22f))
                ? -8.5f
                : 0f;
            _currentLedgeGlancePitch = Mathf.Lerp(_currentLedgeGlancePitch, targetGlancePitch, 1f - Mathf.Exp(-14f * dt));
            if (headLookBone != null && Mathf.Abs(_currentLedgeGlancePitch) > 0.1f)
            {
                headLookBone.rotation = Quaternion.AngleAxis(_currentLedgeGlancePitch, transform.right) * headLookBone.rotation;
            }

            // Disable torso bank & head-look during LedgeClimb, Pushing, LowHop, and BoredIdles
            bool allowPolish = controller.State != SeamLocomotionState.LedgeClimbing
                && controller.State != SeamLocomotionState.Pushing
                && controller.State != SeamLocomotionState.LowHopping
                && !IsPlayingBoredIdle;

            float targetWeight = allowPolish ? 1f : 0f;
            _polishWeight = Mathf.MoveTowards(_polishWeight, targetWeight, 8f * dt);

            if (_polishWeight <= 0.001f)
            {
                _currentBankAngle = 0f;
                _currentHeadYaw = 0f;
                return;
            }

            float speedRatio = controller.Config != null && controller.Config.RunSpeed > 0.1f
                ? Mathf.Clamp01(controller.HorizontalSpeed / controller.Config.RunSpeed)
                : 0f;

            // Disabled torso turn-bank by default (maxTurnBankDegrees == 0) so Hips/Spine/Chest stay 100% straight!
            float turnInput = (maxTurnBankDegrees > 0.05f && Mathf.Abs(controller.NormalizedTurnRate) >= 0.08f)
                ? controller.NormalizedTurnRate
                : 0f;
            float targetBank = (controller.IsGrounded && speedRatio > 0.15f && turnInput != 0f)
                ? -turnInput * maxTurnBankDegrees * speedRatio
                : 0f;
            _currentBankAngle = Mathf.Lerp(_currentBankAngle, targetBank, 1f - Mathf.Exp(-polishSmoothSpeed * dt));

            if (torsoBankBone != null && maxTurnBankDegrees > 0.05f && Mathf.Abs(_currentBankAngle * _polishWeight) > 0.05f)
            {
                torsoBankBone.rotation = Quaternion.AngleAxis(_currentBankAngle * _polishWeight, transform.forward)
                    * torsoBankBone.rotation;
            }

            // Head look stays strictly 0 deg when standing or running straight; subtle glance only on active turns >= 8 deg!
            float targetHeadYaw = 0f;
            Vector3 lookHint = controller.DesiredMoveDirection;
            if (lookHint.sqrMagnitude > 0.01f && controller.HorizontalSpeed > 0.25f)
            {
                float signedAngle = Vector3.SignedAngle(transform.forward, lookHint.normalized, Vector3.up);
                if (Mathf.Abs(signedAngle) >= 8f && Mathf.Abs(signedAngle) < 65f)
                {
                    targetHeadYaw = Mathf.Clamp(signedAngle * 0.25f, -maxHeadYawDegrees, maxHeadYawDegrees);
                }
            }

            _currentHeadYaw = Mathf.Lerp(_currentHeadYaw, targetHeadYaw, 1f - Mathf.Exp(-(polishSmoothSpeed * 0.7f) * dt));
            if (headLookBone != null && Mathf.Abs(_currentHeadYaw * _polishWeight) > 0.05f)
            {
                headLookBone.rotation = Quaternion.AngleAxis(_currentHeadYaw * _polishWeight, Vector3.up)
                    * headLookBone.rotation;
            }
        }

        private void UpdateBoredIdles(float dt)
        {
            bool hasInput = controller.InputReader != null && controller.InputReader.HasAnyGameplayInput;
            bool isStandingStill = controller.State == SeamLocomotionState.Grounded
                && controller.IsGrounded
                && !controller.IsCrouching
                && controller.HorizontalSpeed < 0.08f
                && !hasInput;

            if (!isStandingStill)
            {
                CancelBoredIdleIfNeeded(crossfadeToLocomotion: controller.State == SeamLocomotionState.Grounded);
                _idleStillTimer = 0f;
                return;
            }

            if (_boredIdleRemaining > 0f)
            {
                _boredIdleRemaining -= dt;
                if (_boredIdleRemaining <= 0f)
                {
                    // AC_SeamDoll's built-in exit transition (exitTime 0.82, duration 0.28s) smoothly
                    // blends back to Locomotion — do NOT fire a competing CrossFade that causes a snap!
                    _boredIdleRemaining = 0f;
                    _idleStillTimer = 0f;
                    PickNextBoredIdleThreshold();
                }

                return;
            }

            _idleStillTimer += dt;
            if (_idleStillTimer >= _nextBoredIdleThreshold)
            {
                TriggerNextBoredIdle();
            }
        }

        private void TriggerNextBoredIdle()
        {
            _idleStillTimer = 0f;
            BoredIdleTriggerCount++;

            if (!_nextIsLookAround)
            {
                LastBoredIdleName = "Anim_Idle_BoredA";
                _boredIdleRemaining = 2.46f;
                animator.CrossFadeInFixedTime(StateIdleBoredA, 0.28f, 0, 0f);
            }
            else
            {
                LastBoredIdleName = "Anim_Idle_BoredB";
                _boredIdleRemaining = 2.86f;
                animator.CrossFadeInFixedTime(StateIdleBoredB, 0.28f, 0, 0f);
            }

            _nextIsLookAround = !_nextIsLookAround;
        }

        private void CancelBoredIdleIfNeeded(bool crossfadeToLocomotion)
        {
            if (_boredIdleRemaining <= 0f)
            {
                return;
            }

            _boredIdleRemaining = 0f;
            _idleStillTimer = 0f;
            PickNextBoredIdleThreshold();
            if (crossfadeToLocomotion && animator != null)
            {
                animator.CrossFadeInFixedTime(StateLocomotion, 0.22f, 0);
            }
        }

        private void PickNextBoredIdleThreshold()
        {
            float minW = controller != null && controller.Config != null ? controller.Config.BoredIdleMinWait : 6.0f;
            float maxW = controller != null && controller.Config != null ? controller.Config.BoredIdleMaxWait : 9.5f;
            _nextBoredIdleThreshold = Random.Range(minW, Mathf.Max(minW + 0.1f, maxW));
        }

        private void CrossFadeToState(SeamLocomotionState state)
        {
            switch (state)
            {
                case SeamLocomotionState.Grounded:
                    animator.CrossFadeInFixedTime(
                        controller.IsCrouching ? StateCrouchLocomotion : StateLocomotion,
                        0.15f,
                        0);
                    break;
                case SeamLocomotionState.Braking:
                    animator.CrossFadeInFixedTime(StateBrakeStop, 0.12f, 0, 0f);
                    break;
                case SeamLocomotionState.Jumping:
                case SeamLocomotionState.LowHopping:
                    animator.CrossFadeInFixedTime(StateJumpStart, 0.08f, 0, 0f);
                    break;
                case SeamLocomotionState.Falling:
                    animator.CrossFadeInFixedTime(StateFall, 0.16f, 0);
                    break;
                case SeamLocomotionState.Landing:
                    animator.CrossFadeInFixedTime(StateLandSettle, 0.08f, 0, 0f);
                    break;
                case SeamLocomotionState.LedgeClimbing:
                    animator.CrossFadeInFixedTime(StateLedgeClimb, 0.10f, 0, 0f);
                    break;
                case SeamLocomotionState.Pushing:
                    animator.CrossFadeInFixedTime(StatePush, 0.12f, 0);
                    break;
            }
        }

        private void ResolveOptionalBones()
        {
            if (animator == null) return;
            if (animator.isHuman)
            {
                if (torsoBankBone == null) torsoBankBone = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (headLookBone == null) headLookBone = animator.GetBoneTransform(HumanBodyBones.Head);
            }

            if (torsoBankBone != null && headLookBone != null)
            {
                return;
            }

            Transform[] children = animator.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform t = children[i];
                if (torsoBankBone == null && t.name == "Spine") torsoBankBone = t;
                else if (headLookBone == null && t.name == "Head") headLookBone = t;
            }
        }
    }
}
