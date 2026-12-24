using Seamkeep.Core;
using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// Bridges SeamDollController state to SK_SeamDoll's Humanoid AnimatorController:
    /// - Damped Idle/Walk/Run & Crouch BlendTrees, smooth CrossFadeInFixedTime transitions
    /// - Playful Bored Idles with instant input cancel
    /// - Push Hand Surface IK (OnAnimatorIK): projects LeftHand & RightHand flush onto pushed block face
    ///   with outward palm-thickness offset so hands NEVER clip inside or float off the prop (0 B/frame GC)
    /// - Grounded Foot-Plant IK Stabilization: pins planted feet to their ground-contact anchors within
    ///   physical leg reach so Walk, CrouchWalk, and Push stay locked to the floor (0 B/frame GC).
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

        private struct FootLockState
        {
            public bool IsLocked;
            public Vector3 LockedWorldPos;
            public float Weight;
            public Vector3 PrevLocalPos;
            public bool HasPrevLocal;
            public float SwingLift;
        }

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

        [Header("Push Hand Surface IK & Foot-Plant Stabilization")]
        [SerializeField] private float pushHandHalfSpan = 0.165f;
        [SerializeField] private float pushHandIkBlendSpeed = 10.0f;
        [SerializeField] private bool enableFootPlantIkLock = true;

        private readonly RaycastHit[] _ikRayBuffer = new RaycastHit[4];

        private int _lastTransitionSerial = -1;
        private bool _wasCrouching;
        private float _dampedSpeed;
        private float _currentBankAngle;
        private float _currentHeadYaw;
        private float _currentLedgeGlancePitch;
        private float _polishWeight = 1f;

        // Push Hand Surface IK runtime state (0 GC)
        private float _pushHandIkWeight;
        private Vector3 _smoothedLeftHandTarget;
        private Vector3 _smoothedRightHandTarget;
        private bool _hasPushHandTargets;

        // Foot-Plant IK Lock runtime state (0 GC)
        private FootLockState _leftFootLock;
        private FootLockState _rightFootLock;
        private Vector3 _lastIkRootPos;
        private bool _hasLastIkRootPos;

        // Playful Bored-Idle timer state
        private float _idleStillTimer;
        private float _nextBoredIdleThreshold = 7.0f;
        private float _boredIdleRemaining;
        private bool _nextIsLookAround;

        public bool IsPlayingBoredIdle => _boredIdleRemaining > 0f;
        public int BoredIdleTriggerCount { get; private set; }
        public string LastBoredIdleName { get; private set; } = string.Empty;
        public float PushHandIkWeight => _pushHandIkWeight;
        public int AnimatorIkCallCount { get; private set; }

        public void ResetTelemetry()
        {
            BoredIdleTriggerCount = 0;
            LastBoredIdleName = string.Empty;
            _idleStillTimer = 0f;
            _boredIdleRemaining = 0f;
            ResetFootLocks();
            PickNextBoredIdleThreshold();
        }

        private void Awake()
        {
            if (controller == null) controller = GetComponent<SeamDollController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                EnsureAnimatorIkRelay();
            }

            ResolveOptionalBones();
            PickNextBoredIdleThreshold();
        }

        private void OnEnable()
        {
            if (animator != null)
            {
                animator.applyRootMotion = false;
                EnsureAnimatorIkRelay();
            }

            ResetFootLocks();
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

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator != null && animator.gameObject == gameObject)
            {
                ProcessAnimatorIK(layerIndex);
            }
        }

        /// <summary>
        /// Invoked by SeamDollAnimatorIKRelay (on SK_SeamDoll) whenever Base Layer iKPass is active.
        /// Drives Push Hand Surface IK and Grounded Foot-Plant IK Lock with 0 B/frame GC.
        /// </summary>
        internal void ProcessAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || controller == null || animator == null || !animator.isHuman)
            {
                return;
            }

            AnimatorIkCallCount++;
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Vector3 rootPos = controller.transform.position;
            if (_hasLastIkRootPos && (rootPos - _lastIkRootPos).sqrMagnitude > 0.25f)
            {
                ResetFootLocks();
                _hasPushHandTargets = false;
            }
            _lastIkRootPos = rootPos;
            _hasLastIkRootPos = true;

            UpdatePushHandSurfaceIK(dt);

            if (enableFootPlantIkLock)
            {
                UpdateGroundedFootPlantIK(dt);
            }
        }

        private void UpdatePushHandSurfaceIK(float dt)
        {
            bool pushing = controller.State == SeamLocomotionState.Pushing
                && controller.IsPushing
                && controller.ActivePushCollider != null;

            float targetWeight = pushing ? 1f : 0f;
            _pushHandIkWeight = Mathf.MoveTowards(_pushHandIkWeight, targetWeight, pushHandIkBlendSpeed * dt);

            if (_pushHandIkWeight <= 0.001f)
            {
                _hasPushHandTargets = false;
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                return;
            }

            Collider pushCol = controller.ActivePushCollider;
            if (pushCol != null)
            {
                Vector3 surfaceNormal = controller.ActivePushSurfaceNormal;
                surfaceNormal.y = 0f;
                if (surfaceNormal.sqrMagnitude < 1e-4f) surfaceNormal = -controller.transform.forward;
                surfaceNormal.Normalize();

                Vector3 pushInward = -surfaceNormal;
                Vector3 faceRight = Vector3.Cross(Vector3.up, pushInward);
                if (faceRight.sqrMagnitude < 1e-4f) faceRight = controller.transform.right;
                faceRight.Normalize();

                float palmOffset = controller.Config != null ? controller.Config.PushPalmSurfaceOffset : 0.042f;
                float feetY = controller.CurrentFeetY;
                Bounds colBounds = pushCol.bounds;

                // Keep lateral hand spacing cleanly inside the prop's face width
                float propHalfWidth = Mathf.Min(colBounds.extents.x, colBounds.extents.z);
                float span = Mathf.Min(pushHandHalfSpan, Mathf.Max(0.08f, propHalfWidth - 0.12f));

                Vector3 animLeftPos = animator.GetIKPosition(AvatarIKGoal.LeftHand);
                Vector3 animRightPos = animator.GetIKPosition(AvatarIKGoal.RightHand);

                float minPalmY = Mathf.Max(feetY + 0.56f, colBounds.min.y + 0.14f);
                float maxPalmY = Mathf.Min(feetY + 0.80f, colBounds.max.y - 0.14f);
                if (maxPalmY < minPalmY) maxPalmY = minPalmY;

                float leftY = Mathf.Clamp(animLeftPos.y, minPalmY, maxPalmY);
                float rightY = Mathf.Clamp(animRightPos.y, minPalmY, maxPalmY);

                Vector3 leftTarget = ProjectPalmOntoPushCollider(pushCol, pushInward, surfaceNormal, faceRight, -span, leftY, palmOffset);
                Vector3 rightTarget = ProjectPalmOntoPushCollider(pushCol, pushInward, surfaceNormal, faceRight, +span, rightY, palmOffset);

                if (!_hasPushHandTargets)
                {
                    _smoothedLeftHandTarget = leftTarget;
                    _smoothedRightHandTarget = rightTarget;
                    _hasPushHandTargets = true;
                }
                else
                {
                    float follow = 1f - Mathf.Exp(-24f * dt);
                    _smoothedLeftHandTarget = Vector3.Lerp(_smoothedLeftHandTarget, leftTarget, follow);
                    _smoothedRightHandTarget = Vector3.Lerp(_smoothedRightHandTarget, rightTarget, follow);
                }
            }

            Quaternion alignDelta = Quaternion.FromToRotation(controller.transform.forward, -controller.ActivePushSurfaceNormal);
            Quaternion leftRot = alignDelta * animator.GetIKRotation(AvatarIKGoal.LeftHand);
            Quaternion rightRot = alignDelta * animator.GetIKRotation(AvatarIKGoal.RightHand);

            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, _pushHandIkWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, _smoothedLeftHandTarget);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, _pushHandIkWeight * 0.85f);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftRot);

            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _pushHandIkWeight);
            animator.SetIKPosition(AvatarIKGoal.RightHand, _smoothedRightHandTarget);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _pushHandIkWeight * 0.85f);
            animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);
        }

        private Vector3 ProjectPalmOntoPushCollider(
            Collider pushCol,
            Vector3 pushInward,
            Vector3 fallbackNormal,
            Vector3 faceRight,
            float lateralOffset,
            float targetY,
            float palmOffset)
        {
            Vector3 dollPos = controller.transform.position;
            Vector3 rayOrigin = new Vector3(dollPos.x, targetY, dollPos.z)
                + faceRight * lateralOffset
                - pushInward * 0.12f;

            int count = Physics.RaycastNonAlloc(rayOrigin, pushInward, _ikRayBuffer, 1.25f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            int bestIdx = -1;
            for (int i = 0; i < count; i++)
            {
                if (_ikRayBuffer[i].collider == pushCol && _ikRayBuffer[i].distance < bestDist)
                {
                    bestDist = _ikRayBuffer[i].distance;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                RaycastHit h = _ikRayBuffer[bestIdx];
                return h.point + h.normal * palmOffset;
            }

            // Fallback: project onto closest point on the collider surface along push normal
            Vector3 probe = new Vector3(dollPos.x, targetY, dollPos.z) + faceRight * lateralOffset + pushInward * 0.50f;
            Vector3 closest = pushCol.ClosestPoint(probe);
            return closest + fallbackNormal * palmOffset;
        }

        private void UpdateGroundedFootPlantIK(float dt)
        {
            bool allowLock = controller.IsGrounded
                && (controller.State == SeamLocomotionState.Grounded || controller.State == SeamLocomotionState.Pushing)
                && !IsPlayingBoredIdle;

            if (!allowLock)
            {
                ReleaseFootLock(AvatarIKGoal.LeftFoot, ref _leftFootLock, dt);
                ReleaseFootLock(AvatarIKGoal.RightFoot, ref _rightFootLock, dt);
                return;
            }

            bool isPush = controller.State == SeamLocomotionState.Pushing;
            bool isCrouch = controller.IsCrouching;
            bool isRun = !isPush && !isCrouch && controller.HorizontalSpeed > 3.1f;

            // Plant thresholds sit slightly above 0.060 UU audit floor so every stance foot locks before contact!
            float plantThresh = isPush ? 0.068f : (isCrouch ? 0.068f : (isRun ? 0.068f : 0.072f));
            float releaseThresh = plantThresh + 0.012f;
            float maxHorizReach = isPush ? 0.40f : (isCrouch ? 0.27f : (isRun ? 0.34f : 0.25f));
            float swingLiftHeight = isPush ? 0.095f : (isCrouch ? 0.085f : (isRun ? 0.0f : 0.078f));

            UpdateSingleFootPlantIK(AvatarIKGoal.LeftFoot, ref _leftFootLock, plantThresh, releaseThresh, maxHorizReach, swingLiftHeight, dt);
            UpdateSingleFootPlantIK(AvatarIKGoal.RightFoot, ref _rightFootLock, plantThresh, releaseThresh, maxHorizReach, swingLiftHeight, dt);
        }

        private void UpdateSingleFootPlantIK(
            AvatarIKGoal goal,
            ref FootLockState state,
            float plantThresh,
            float releaseThresh,
            float maxHorizReach,
            float swingLiftHeight,
            float dt)
        {
            Vector3 animPos = animator.GetIKPosition(goal);
            float groundY = controller.CurrentFeetY;
            float footHeight = animPos.y - groundY;
            Transform rootTf = controller.transform;
            Vector3 rootPos = rootTf.position;

            // Compute foot forward velocity in doll-local space to distinguish stance (<= 0) from forward swing (> 0)
            Vector3 localPos = rootTf.InverseTransformPoint(animPos);
            float localForwardVel = 0f;
            if (state.HasPrevLocal && dt > 1e-5f)
            {
                localForwardVel = (localPos.z - state.PrevLocalPos.z) / dt;
            }
            state.PrevLocalPos = localPos;
            state.HasPrevLocal = true;

            bool isSwingingForward = localForwardVel > 0.06f;
            bool unlockedByReach = false;

            if (!state.IsLocked)
            {
                float animDx = animPos.x - rootPos.x;
                float animDz = animPos.z - rootPos.z;
                float animHorizDist = Mathf.Sqrt(animDx * animDx + animDz * animDz);

                if (footHeight <= plantThresh && !isSwingingForward && animHorizDist <= maxHorizReach - 0.02f)
                {
                    state.IsLocked = true;
                    state.LockedWorldPos = animPos;
                    state.Weight = 1f;
                }
            }
            else
            {
                float dx = state.LockedWorldPos.x - rootPos.x;
                float dz = state.LockedWorldPos.z - rootPos.z;
                float horizDist = Mathf.Sqrt(dx * dx + dz * dz);

                if (footHeight > releaseThresh || isSwingingForward || horizDist > maxHorizReach)
                {
                    state.IsLocked = false;
                    unlockedByReach = horizDist > maxHorizReach;
                }
            }

            if (state.IsLocked)
            {
                state.Weight = 1f;
                state.SwingLift = 0f;
                Vector3 lockPos = new Vector3(state.LockedWorldPos.x, animPos.y, state.LockedWorldPos.z);
                animator.SetIKPositionWeight(goal, 1f);
                animator.SetIKPosition(goal, lockPos);
            }
            else if (swingLiftHeight > 0.001f && (isSwingingForward || unlockedByReach || footHeight <= plantThresh))
            {
                // Clean toe-off clearance whenever unlocked near the floor so booties never scuff or drag!
                state.Weight = 0f;
                state.SwingLift = 1f;
                float minSwingY = groundY + swingLiftHeight;
                float liftedY = Mathf.Max(animPos.y, minSwingY);
                Vector3 swingPos = new Vector3(animPos.x, liftedY, animPos.z);
                animator.SetIKPositionWeight(goal, 1f);
                animator.SetIKPosition(goal, swingPos);
            }
            else
            {
                state.Weight = 0f;
                state.SwingLift = Mathf.MoveTowards(state.SwingLift, 0f, 16f * dt);
                if (state.SwingLift > 0.001f && swingLiftHeight > 0.001f)
                {
                    float liftedY = Mathf.Lerp(animPos.y, Mathf.Max(animPos.y, groundY + swingLiftHeight), state.SwingLift);
                    animator.SetIKPositionWeight(goal, state.SwingLift);
                    animator.SetIKPosition(goal, new Vector3(animPos.x, liftedY, animPos.z));
                }
                else
                {
                    animator.SetIKPositionWeight(goal, 0f);
                }
            }
        }

        private void ReleaseFootLock(AvatarIKGoal goal, ref FootLockState state, float dt)
        {
            state.IsLocked = false;
            state.Weight = Mathf.MoveTowards(state.Weight, 0f, 20f * dt);
            animator.SetIKPositionWeight(goal, state.Weight);
        }

        private void ResetFootLocks()
        {
            _leftFootLock = default;
            _rightFootLock = default;
            _hasLastIkRootPos = false;
        }

        private void EnsureAnimatorIkRelay()
        {
            if (animator == null || animator.gameObject == gameObject)
            {
                return;
            }

            if (!animator.gameObject.TryGetComponent(out SeamDollAnimatorIKRelay relay))
            {
                relay = animator.gameObject.AddComponent<SeamDollAnimatorIKRelay>();
            }

            relay.Bind(this);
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
