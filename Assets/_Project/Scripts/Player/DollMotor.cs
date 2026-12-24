using System;
using BedroomDoll.Systems;
using UnityEngine;

namespace BedroomDoll.Player
{
    /// <summary>
    /// Camera-relative third-person CharacterController locomotion for the 10x-scale cloth doll,
    /// including coyote time, jump buffering, post-jump ground lockout, and crouch/sneak with
    /// overhead clearance checks.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class DollMotor : MonoBehaviour
    {
        private const int OverlapBufferSize = 16;
        private const float CeilingCheckHorizontalInset = 0.02f;
        private const float CeilingCheckBottomClearance = 0.05f;

        [Header("References")]
        [SerializeField] private DollMovementConfig config;
        [SerializeField] private DollInputReader inputReader;
        [Tooltip("Optional sibling swing controller for kinematic pendulum thread swinging.")]
        [SerializeField] private DollSwingController swingController;
        [Tooltip("Placeholder visual child scaled on crouch while keeping its bottom planted at local Y = 0.")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("Scale visualRoot Y on crouch (true for simple capsule greybox; false when DollProceduralAnimator drives articulated crouch).")]
        [SerializeField] private bool scaleVisualRootOnCrouch = true;
        [Tooltip("Camera follow/look target whose local Y shifts smoothly on crouch without being scaled.")]
        [SerializeField] private Transform cameraTarget;
        [Tooltip("Optional override for camera-relative movement. Defaults to Camera.main.")]
        [SerializeField] private Transform cameraTransform;

        [Header("Noise Emission (10x Scale)")]
        [Min(0.1f)] [SerializeField] private float sprintNoiseMinSpeed = 5.5f;
        [Min(0.05f)] [SerializeField] private float sprintStepInterval = 0.34f;
        [Min(0f)] [SerializeField] private float sprintNoiseRadius = 10f;
        [Min(0f)] [SerializeField] private float sprintNoiseIntensity = 6f;
        [Min(0.1f)] [SerializeField] private float hardLandingSpeedThreshold = 14f;
        [Min(0.1f)] [SerializeField] private float maxLandingNoiseSpeed = 24f;
        [Min(0f)] [SerializeField] private float minLandingNoiseRadius = 8f;
        [Min(0f)] [SerializeField] private float maxLandingNoiseRadius = 18f;
        [Min(0f)] [SerializeField] private float minLandingNoiseIntensity = 10f;
        [Min(0f)] [SerializeField] private float maxLandingNoiseIntensity = 28f;

        [Header("Prop Interaction")]
        [Tooltip("Target horizontal prop speed relative to doll planar speed on contact.")]
        [Min(0f)] [SerializeField] private float propPushSpeedScale = 0.85f;
        [Tooltip("Maximum horizontal impulse applied per contact to non-kinematic Rigidbody props.")]
        [Min(0f)] [SerializeField] private float maxPropPushImpulse = 4.5f;

        private readonly Collider[] m_OverlapBuffer = new Collider[OverlapBufferSize];

        private CharacterController m_Controller;
        private Vector3 m_PlanarVelocity;
        private float m_VerticalVelocity;
        private float m_CurrentHeight;
        private float m_CoyoteTimer;
        private float m_JumpBufferTimer;
        private float m_GroundCheckLockoutTimer;
        private float m_SprintStepTimer;
        private float m_PeakDownwardSpeed;
        private bool m_IsGrounded;
        private bool m_WantsCrouch;
        private bool m_IsCrouching;
        private bool m_IsEncounterFrozen;

        private Vector3 m_InitialVisualScale = Vector3.one;
        private Vector3 m_InitialVisualLocalPosition = Vector3.zero;
        private Vector3 m_InitialCameraTargetLocalPosition = new Vector3(0f, 1.15f, 0f);

        public bool IsGrounded => m_IsGrounded;
        public bool IsCrouching => m_IsCrouching;
        public bool IsEncounterFrozen => m_IsEncounterFrozen;
        public bool IsSwinging => swingController != null && swingController.IsSwinging;
        public bool IsSprinting => m_IsGrounded
            && !m_IsCrouching
            && inputReader != null
            && inputReader.IsSprintHeld
            && m_PlanarVelocity.sqrMagnitude > 0.25f;
        public float PlanarSpeed => IsSwinging
            ? new Vector2(swingController.SwingVelocity.x, swingController.SwingVelocity.z).magnitude
            : m_PlanarVelocity.magnitude;
        public float VerticalVelocity => IsSwinging ? swingController.SwingVelocity.y : m_VerticalVelocity;
        public float CrouchBlend => config != null
            ? Mathf.InverseLerp(config.StandingHeight, config.CrouchedHeight, m_CurrentHeight)
            : (m_IsCrouching ? 1f : 0f);
        public float WalkSpeed => config != null ? config.WalkSpeed : 4.5f;
        public float SprintSpeed => config != null ? config.SprintSpeed : 7.0f;
        public Vector3 Velocity => IsSwinging
            ? swingController.SwingVelocity
            : (m_PlanarVelocity + Vector3.up * m_VerticalVelocity);

        public event Action Jumped;
        public event Action<float> Landed;

        private void Awake()
        {
            m_Controller = GetComponent<CharacterController>();

            if (inputReader == null)
            {
                inputReader = GetComponent<DollInputReader>();
            }

            if (swingController == null)
            {
                swingController = GetComponent<DollSwingController>();
            }

            if (visualRoot != null)
            {
                m_InitialVisualScale = visualRoot.localScale;
                m_InitialVisualLocalPosition = visualRoot.localPosition;
            }

            if (cameraTarget != null)
            {
                m_InitialCameraTargetLocalPosition = cameraTarget.localPosition;
            }

            if (config != null)
            {
                m_CurrentHeight = config.StandingHeight;
                ApplyControllerConfig();
            }
            else
            {
                m_CurrentHeight = m_Controller.height;
            }
        }

        private void OnEnable()
        {
            if (inputReader != null)
            {
                inputReader.JumpPressed += HandleJumpPressed;
                inputReader.JumpReleased += HandleJumpReleased;
                inputReader.CrouchToggled += HandleCrouchToggled;
                inputReader.SprintPressed += HandleSprintPressed;
            }
        }

        private void OnDisable()
        {
            if (inputReader != null)
            {
                inputReader.JumpPressed -= HandleJumpPressed;
                inputReader.JumpReleased -= HandleJumpReleased;
                inputReader.CrouchToggled -= HandleCrouchToggled;
                inputReader.SprintPressed -= HandleSprintPressed;
            }

            m_SprintStepTimer = 0f;
            m_PeakDownwardSpeed = 0f;
        }

        private void Update()
        {
            if (config == null || inputReader == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f || m_IsEncounterFrozen)
            {
                return;
            }

            UpdateTimers(dt);

            if (swingController != null)
            {
                swingController.TickPreMove(dt);
            }

            if (IsSwinging)
            {
                UpdatePosture(dt);
                swingController.StepSwing(dt);
                return;
            }

            UpdateGrounding(dt);
            UpdateCrouchState();
            UpdatePosture(dt);
            UpdatePlanarMovementAndRotation(dt);
            UpdateJumpAndGravity(dt);
            MoveController(dt);
            UpdateSprintFootstepNoise(dt);
        }

        public void NotifySwingEntered()
        {
            m_IsGrounded = false;
            m_CoyoteTimer = 0f;
            m_JumpBufferTimer = 0f;
            m_SprintStepTimer = 0f;
            m_PeakDownwardSpeed = 0f;
            if (m_Controller != null)
            {
                m_Controller.stepOffset = 0f;
            }
        }

        public bool TryExitCrouchForSwing()
        {
            if (!m_IsCrouching && !m_WantsCrouch)
            {
                return true;
            }

            if (CanStandUp())
            {
                m_WantsCrouch = false;
                m_IsCrouching = false;
                return true;
            }

            return false;
        }

        public void ApplyExternalLaunch(Vector3 launchVelocity, bool triggerGroundLockout)
        {
            m_PlanarVelocity = new Vector3(launchVelocity.x, 0f, launchVelocity.z);
            m_VerticalVelocity = launchVelocity.y;
            m_IsGrounded = false;
            m_CoyoteTimer = 0f;
            m_JumpBufferTimer = 0f;
            m_SprintStepTimer = 0f;
            m_PeakDownwardSpeed = launchVelocity.y < 0f ? -launchVelocity.y : 0f;

            if (m_Controller != null)
            {
                m_Controller.stepOffset = 0f;
            }

            if (triggerGroundLockout && config != null)
            {
                m_GroundCheckLockoutTimer = config.JumpGroundLockout;
            }
        }

        public void SetEncounterFrozen(bool frozen)
        {
            m_IsEncounterFrozen = frozen;
            if (!frozen)
            {
                return;
            }

            if (swingController != null)
            {
                swingController.CancelSwingImmediate();
            }

            m_PlanarVelocity = Vector3.zero;
            m_VerticalVelocity = 0f;
            m_CoyoteTimer = 0f;
            m_JumpBufferTimer = 0f;
            m_SprintStepTimer = 0f;
            m_PeakDownwardSpeed = 0f;
        }

        public void ResetToPose(Vector3 worldPosition, Quaternion worldRotation)
        {
            if (swingController != null)
            {
                swingController.CancelSwingImmediate();
            }

            m_IsEncounterFrozen = false;
            m_PlanarVelocity = Vector3.zero;
            m_VerticalVelocity = 0f;
            m_CoyoteTimer = 0f;
            m_JumpBufferTimer = 0f;
            m_GroundCheckLockoutTimer = 0f;
            m_SprintStepTimer = 0f;
            m_PeakDownwardSpeed = 0f;
            m_WantsCrouch = false;
            m_IsCrouching = false;

            if (config != null)
            {
                m_CurrentHeight = config.StandingHeight;
            }

            if (m_Controller != null)
            {
                bool wasEnabled = m_Controller.enabled;
                m_Controller.enabled = false;
                transform.SetPositionAndRotation(worldPosition, worldRotation);
                if (config != null)
                {
                    ApplyControllerConfig();
                }
                m_Controller.enabled = wasEnabled;
            }
            else
            {
                transform.SetPositionAndRotation(worldPosition, worldRotation);
            }

            if (visualRoot != null && scaleVisualRootOnCrouch)
            {
                visualRoot.localScale = m_InitialVisualScale;
                visualRoot.localPosition = m_InitialVisualLocalPosition;
            }

            if (cameraTarget != null)
            {
                float standingCameraY = config != null
                    ? config.StandingCameraTargetHeight
                    : m_InitialCameraTargetLocalPosition.y;
                cameraTarget.localPosition = new Vector3(
                    m_InitialCameraTargetLocalPosition.x,
                    standingCameraY,
                    m_InitialCameraTargetLocalPosition.z);
            }
        }

        private void ApplyControllerConfig()
        {
            m_Controller.radius = config.ControllerRadius;
            m_Controller.skinWidth = config.SkinWidth;
            m_Controller.slopeLimit = config.SlopeLimit;
            m_Controller.height = m_CurrentHeight;
            m_Controller.center = new Vector3(0f, m_CurrentHeight * 0.5f, 0f);
            m_Controller.stepOffset = GetSafeStepOffset(m_CurrentHeight);
        }

        private void UpdateTimers(float dt)
        {
            if (m_GroundCheckLockoutTimer > 0f)
            {
                m_GroundCheckLockoutTimer = Mathf.Max(0f, m_GroundCheckLockoutTimer - dt);
            }

            if (m_JumpBufferTimer > 0f)
            {
                m_JumpBufferTimer = Mathf.Max(0f, m_JumpBufferTimer - dt);
            }
        }

        private void UpdateGrounding(float dt)
        {
            bool wasGrounded = m_IsGrounded;

            if (m_GroundCheckLockoutTimer > 0f)
            {
                m_IsGrounded = false;
                m_CoyoteTimer = 0f;
                return;
            }

            if (!wasGrounded)
            {
                TrackAirborneDownwardSpeed();
            }

            bool sphereGrounded = CheckGroundedSphere();
            m_IsGrounded = (m_Controller.isGrounded || sphereGrounded) && m_VerticalVelocity <= 0.1f;

            if (m_IsGrounded)
            {
                if (!wasGrounded)
                {
                    float impactSpeed = m_PeakDownwardSpeed;
                    TryEmitHardLandingNoise(impactSpeed);
                    m_PeakDownwardSpeed = 0f;
                    Landed?.Invoke(impactSpeed);
                }

                m_CoyoteTimer = config.CoyoteTime;
                if (m_VerticalVelocity < 0f)
                {
                    m_VerticalVelocity = config.GroundedStickVelocity;
                }
            }
            else
            {
                m_CoyoteTimer = Mathf.Max(0f, m_CoyoteTimer - dt);
                TrackAirborneDownwardSpeed();
            }
        }

        private void UpdateCrouchState()
        {
            bool wantsToExitForSprint = inputReader.IsSprintHeld && CanStandUp();

            if (inputReader.CrouchToggle)
            {
                if (wantsToExitForSprint && (m_IsCrouching || m_WantsCrouch))
                {
                    m_WantsCrouch = false;
                    m_IsCrouching = false;
                }
                else if (m_WantsCrouch)
                {
                    m_IsCrouching = true;
                }
                else if (m_IsCrouching && CanStandUp())
                {
                    m_IsCrouching = false;
                }
            }
            else
            {
                if (wantsToExitForSprint)
                {
                    m_IsCrouching = false;
                }
                else if (inputReader.IsCrouchHeld)
                {
                    m_IsCrouching = true;
                }
                else if (m_IsCrouching && CanStandUp())
                {
                    m_IsCrouching = false;
                }
            }

            // Guard against expanding upward if the player re-enters a low overhang mid-stand.
            if (!m_IsCrouching && m_CurrentHeight < config.StandingHeight - 0.005f && !CanStandUp())
            {
                m_IsCrouching = true;
            }
        }

        private void UpdatePosture(float dt)
        {
            float targetHeight = m_IsCrouching ? config.CrouchedHeight : config.StandingHeight;
            float blend = 1f - Mathf.Exp(-config.CrouchTransitionSpeed * dt);
            m_CurrentHeight = Mathf.Lerp(m_CurrentHeight, targetHeight, blend);

            if (Mathf.Abs(m_CurrentHeight - targetHeight) < 0.001f)
            {
                m_CurrentHeight = targetHeight;
            }

            m_Controller.height = m_CurrentHeight;
            m_Controller.center = new Vector3(0f, m_CurrentHeight * 0.5f, 0f);
            m_Controller.stepOffset = m_IsGrounded ? GetSafeStepOffset(m_CurrentHeight) : 0f;

            if (visualRoot != null && scaleVisualRootOnCrouch)
            {
                float heightRatio = m_CurrentHeight / config.StandingHeight;
                visualRoot.localScale = new Vector3(
                    m_InitialVisualScale.x,
                    m_InitialVisualScale.y * heightRatio,
                    m_InitialVisualScale.z);
                visualRoot.localPosition = new Vector3(
                    m_InitialVisualLocalPosition.x,
                    m_InitialVisualLocalPosition.y * heightRatio,
                    m_InitialVisualLocalPosition.z);
            }

            if (cameraTarget != null)
            {
                float crouchT = Mathf.InverseLerp(config.StandingHeight, config.CrouchedHeight, m_CurrentHeight);
                float targetCameraY = Mathf.Lerp(
                    config.StandingCameraTargetHeight,
                    config.CrouchedCameraTargetHeight,
                    crouchT);
                cameraTarget.localPosition = new Vector3(
                    m_InitialCameraTargetLocalPosition.x,
                    targetCameraY,
                    m_InitialCameraTargetLocalPosition.z);
            }
        }

        private void UpdatePlanarMovementAndRotation(float dt)
        {
            Vector2 moveInput = Vector2.ClampMagnitude(inputReader.MoveInput, 1f);
            bool hasMoveInput = moveInput.sqrMagnitude > 0.0001f;

            Vector3 desiredDirection = Vector3.zero;
            if (hasMoveInput)
            {
                GetCameraPlanarAxes(out Vector3 camForward, out Vector3 camRight);
                desiredDirection = camForward * moveInput.y + camRight * moveInput.x;
                if (desiredDirection.sqrMagnitude > 1f)
                {
                    desiredDirection.Normalize();
                }
            }

            float targetSpeed = m_IsCrouching
                ? config.CrouchSpeed
                : (inputReader.IsSprintHeld ? config.SprintSpeed : config.WalkSpeed);

            if (m_IsGrounded)
            {
                Vector3 targetVelocity = desiredDirection * targetSpeed;
                float rate = hasMoveInput ? config.GroundAcceleration : config.GroundDeceleration;
                m_PlanarVelocity = Vector3.MoveTowards(m_PlanarVelocity, targetVelocity, rate * dt);
            }
            else
            {
                UpdateAirPlanarVelocity(desiredDirection, hasMoveInput, targetSpeed, dt);
            }

            if (hasMoveInput && desiredDirection.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(desiredDirection, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    config.RotationSpeedDegrees * dt);
            }
        }

        private void UpdateAirPlanarVelocity(Vector3 desiredDirection, bool hasMoveInput, float targetSpeed, float dt)
        {
            float currentSpeed = m_PlanarVelocity.magnitude;
            if (currentSpeed <= targetSpeed + 0.01f)
            {
                Vector3 targetVelocity = desiredDirection * targetSpeed;
                float rate = hasMoveInput ? config.AirAcceleration : config.AirDeceleration;
                m_PlanarVelocity = Vector3.MoveTowards(m_PlanarVelocity, targetVelocity, rate * dt);
                return;
            }

            // Preserve tangential launch momentum with light air drag rather than clamping back to walk/sprint speed.
            float postDragSpeed = currentSpeed * Mathf.Exp(-config.AirMomentumDrag * dt);
            Vector3 velDir = m_PlanarVelocity / currentSpeed;
            m_PlanarVelocity = velDir * postDragSpeed;

            if (!hasMoveInput)
            {
                return;
            }

            float inputAlignment = Vector3.Dot(desiredDirection, velDir);
            Vector3 lateralInput = desiredDirection - velDir * inputAlignment;

            if (lateralInput.sqrMagnitude > 0.0001f)
            {
                m_PlanarVelocity += lateralInput * (config.AirOverspeedSteerAcceleration * dt);
            }

            if (inputAlignment < -0.1f)
            {
                float brakeAmount = (-inputAlignment) * config.AirOverspeedBrakeDeceleration * dt;
                float nextSpeed = Mathf.Max(targetSpeed, m_PlanarVelocity.magnitude - brakeAmount);
                if (m_PlanarVelocity.sqrMagnitude > 0.0001f)
                {
                    m_PlanarVelocity = m_PlanarVelocity.normalized * nextSpeed;
                }
            }
            else
            {
                m_PlanarVelocity = Vector3.ClampMagnitude(m_PlanarVelocity, postDragSpeed);
            }
        }

        private void UpdateJumpAndGravity(float dt)
        {
            if (m_JumpBufferTimer > 0f && m_CoyoteTimer > 0f)
            {
                m_VerticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(config.Gravity) * config.JumpHeight);
                m_JumpBufferTimer = 0f;
                m_CoyoteTimer = 0f;
                m_GroundCheckLockoutTimer = config.JumpGroundLockout;
                m_IsGrounded = false;
                m_PeakDownwardSpeed = 0f;
                m_Controller.stepOffset = 0f;
                Jumped?.Invoke();
                return;
            }

            if (!m_IsGrounded)
            {
                float gravity = m_VerticalVelocity < 0f
                    ? config.Gravity * config.FallGravityMultiplier
                    : config.Gravity;
                m_VerticalVelocity = Mathf.Max(m_VerticalVelocity + gravity * dt, -config.MaxFallSpeed);
                TrackAirborneDownwardSpeed();
            }
        }

        private void TrackAirborneDownwardSpeed()
        {
            if (m_VerticalVelocity < 0f)
            {
                float downwardSpeed = -m_VerticalVelocity;
                if (downwardSpeed > m_PeakDownwardSpeed)
                {
                    m_PeakDownwardSpeed = downwardSpeed;
                }
            }
        }

        private void UpdateSprintFootstepNoise(float dt)
        {
            if (!m_IsGrounded
                || m_IsCrouching
                || !inputReader.IsSprintHeld
                || m_PlanarVelocity.magnitude < sprintNoiseMinSpeed)
            {
                m_SprintStepTimer = 0f;
                return;
            }

            m_SprintStepTimer += dt;
            if (m_SprintStepTimer >= sprintStepInterval)
            {
                m_SprintStepTimer -= sprintStepInterval;
                NoiseSystem.Emit(
                    GetFeetWorldPosition(),
                    sprintNoiseRadius,
                    sprintNoiseIntensity,
                    NoiseSourceType.Footstep,
                    gameObject);
            }
        }

        private void TryEmitHardLandingNoise(float impactSpeed)
        {
            if (m_IsCrouching || impactSpeed < hardLandingSpeedThreshold)
            {
                return;
            }

            float t = maxLandingNoiseSpeed > hardLandingSpeedThreshold
                ? Mathf.InverseLerp(hardLandingSpeedThreshold, maxLandingNoiseSpeed, impactSpeed)
                : 1f;

            float radius = Mathf.Lerp(minLandingNoiseRadius, maxLandingNoiseRadius, t);
            float intensity = Mathf.Lerp(minLandingNoiseIntensity, maxLandingNoiseIntensity, t);

            NoiseSystem.Emit(
                GetFeetWorldPosition(),
                radius,
                intensity,
                NoiseSourceType.Landing,
                gameObject);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (IsSwinging || m_IsCrouching || propPushSpeedScale <= 0f || maxPropPushImpulse <= 0f)
            {
                return;
            }

            if (hit.moveDirection.y < -0.3f)
            {
                return;
            }

            Rigidbody rb = hit.collider != null ? hit.collider.attachedRigidbody : null;
            if (rb == null || rb.isKinematic)
            {
                return;
            }

            float planarSpeed = m_PlanarVelocity.magnitude;
            if (planarSpeed < 0.25f)
            {
                return;
            }

            Vector3 pushDir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            if (pushDir.sqrMagnitude < 0.0001f)
            {
                return;
            }

            pushDir.Normalize();

            float targetSpeed = planarSpeed * propPushSpeedScale;
            float currentAlong = Vector3.Dot(rb.linearVelocity, pushDir);
            float neededDeltaSpeed = targetSpeed - currentAlong;
            if (neededDeltaSpeed <= 0.05f)
            {
                return;
            }

            float impulseMagnitude = Mathf.Min(neededDeltaSpeed * rb.mass, maxPropPushImpulse);
            if (impulseMagnitude > 0.001f)
            {
                rb.AddForce(pushDir * impulseMagnitude, ForceMode.Impulse);
            }
        }

        private void MoveController(float dt)
        {
            Vector3 velocity = m_PlanarVelocity + Vector3.up * m_VerticalVelocity;
            CollisionFlags flags = m_Controller.Move(velocity * dt);

            if ((flags & CollisionFlags.Above) != 0 && m_VerticalVelocity > 0f)
            {
                m_VerticalVelocity = 0f;
            }
        }

        private bool CheckGroundedSphere()
        {
            float checkRadius = m_Controller.radius * config.GroundCheckRadiusScale;
            Vector3 feetPos = GetFeetWorldPosition();
            Vector3 sphereCenter = feetPos + Vector3.up * (checkRadius - config.GroundCheckDistance);

            int hitCount = Physics.OverlapSphereNonAlloc(
                sphereCenter,
                checkRadius,
                m_OverlapBuffer,
                config.GroundMask,
                QueryTriggerInteraction.Ignore);

            return HasExternalCollider(hitCount);
        }

        private bool CanStandUp()
        {
            float checkRadius = Mathf.Max(0.05f, m_Controller.radius - CeilingCheckHorizontalInset);
            Vector3 feetPos = GetFeetWorldPosition();

            float bottomCenterOffset = checkRadius + CeilingCheckBottomClearance;
            float topCenterOffset = Mathf.Max(bottomCenterOffset, config.StandingHeight - checkRadius);

            Vector3 point0 = feetPos + Vector3.up * bottomCenterOffset;
            Vector3 point1 = feetPos + Vector3.up * topCenterOffset;

            int hitCount = Physics.OverlapCapsuleNonAlloc(
                point0,
                point1,
                checkRadius,
                m_OverlapBuffer,
                config.CeilingCheckMask,
                QueryTriggerInteraction.Ignore);

            return !HasExternalCollider(hitCount);
        }

        private bool HasExternalCollider(int hitCount)
        {
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = m_OverlapBuffer[i];
                if (hit == null || hit == m_Controller || hit.transform.IsChildOf(transform))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private Vector3 GetFeetWorldPosition()
        {
            return transform.position + Vector3.up * (m_Controller.center.y - m_Controller.height * 0.5f);
        }

        private float GetSafeStepOffset(float currentHeight)
        {
            float maxStep = Mathf.Max(0f, currentHeight - m_Controller.skinWidth);
            return Mathf.Clamp(config.StepOffset, 0f, maxStep);
        }

        private void GetCameraPlanarAxes(out Vector3 forward, out Vector3 right)
        {
            Transform activeCamera = cameraTransform;
            if (activeCamera == null && Camera.main != null)
            {
                activeCamera = Camera.main.transform;
            }

            if (activeCamera == null)
            {
                forward = Vector3.forward;
                right = Vector3.right;
                return;
            }

            forward = activeCamera.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = activeCamera.up;
                forward.y = 0f;
            }

            forward.Normalize();
            right = Vector3.Cross(Vector3.up, forward).normalized;
        }

        private void HandleJumpPressed()
        {
            if (m_IsEncounterFrozen)
            {
                return;
            }

            if (swingController != null && swingController.TryConsumeJumpForVault())
            {
                return;
            }

            if (config != null)
            {
                m_JumpBufferTimer = config.JumpBufferTime;
            }
        }

        private void HandleJumpReleased()
        {
            if (m_IsEncounterFrozen || IsSwinging)
            {
                return;
            }

            if (config != null && m_VerticalVelocity > 0f && config.JumpCutMultiplier < 1f)
            {
                m_VerticalVelocity *= config.JumpCutMultiplier;
            }
        }

        private void HandleCrouchToggled()
        {
            if (m_IsEncounterFrozen || IsSwinging)
            {
                return;
            }

            m_WantsCrouch = !m_WantsCrouch;
        }

        private void HandleSprintPressed()
        {
            if (m_IsEncounterFrozen)
            {
                return;
            }

            if (config != null && m_IsCrouching && CanStandUp())
            {
                m_WantsCrouch = false;
                m_IsCrouching = false;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (config == null)
            {
                return;
            }

            CharacterController cc = m_Controller != null ? m_Controller : GetComponent<CharacterController>();
            if (cc == null)
            {
                return;
            }

            Vector3 feetPos = transform.position + Vector3.up * (cc.center.y - cc.height * 0.5f);

            // Ground check sphere
            float groundRadius = cc.radius * config.GroundCheckRadiusScale;
            Vector3 groundCenter = feetPos + Vector3.up * (groundRadius - config.GroundCheckDistance);
            Gizmos.color = m_IsGrounded ? new Color(0.2f, 0.9f, 0.3f, 0.7f) : new Color(1f, 0.4f, 0.2f, 0.7f);
            Gizmos.DrawWireSphere(groundCenter, groundRadius);

            // Standing overhead clearance top sphere
            float ceilingRadius = Mathf.Max(0.05f, cc.radius - CeilingCheckHorizontalInset);
            Vector3 topCenter = feetPos + Vector3.up * Mathf.Max(ceilingRadius + CeilingCheckBottomClearance, config.StandingHeight - ceilingRadius);
            Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.65f);
            Gizmos.DrawWireSphere(topCenter, ceilingRadius);
        }
    }
}
