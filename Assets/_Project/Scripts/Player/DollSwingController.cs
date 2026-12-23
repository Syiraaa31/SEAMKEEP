using System.Collections.Generic;
using BedroomDoll.Interactions;
using UnityEngine;

namespace BedroomDoll.Player
{
    /// <summary>
    /// Kinematic pendulum thread-swinging controller running directly on CharacterController.
    /// Driven by DollMotor so locomotion, posture, and momentum handoff share a single update flow.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class DollSwingController : MonoBehaviour
    {
        private const int RaycastBufferSize = 12;
        private const int MaxContactNormals = 6;
        private const float MinRadialDistance = 0.001f;
        private const float SkimCastStartOffset = 0.05f;
        private const float SkimLookaheadSeconds = 0.15f;

        [Header("References")]
        [SerializeField] private DollSwingConfig config;
        [SerializeField] private DollInputReader inputReader;
        [SerializeField] private DollMotor motor;
        [Tooltip("Optional override for camera-forward targeting and swing pump axes. Defaults to Camera.main.")]
        [SerializeField] private Transform cameraTransform;

        private readonly RaycastHit[] m_RaycastBuffer = new RaycastHit[RaycastBufferSize];
        private readonly Vector3[] m_ContactNormals = new Vector3[MaxContactNormals];

        private CharacterController m_Controller;
        private GrappleAnchor m_TargetedAnchor;
        private GrappleAnchor m_ActiveAnchor;
        private Vector3 m_SwingVelocity;
        private float m_RopeLength;
        private float m_SwingElapsed;
        private float m_CooldownTimer;
        private float m_GrabBufferTimer;
        private int m_ContactNormalCount;
        private bool m_IsSwinging;
        private bool m_RequireSwingReleaseBeforeRegrab;
        private bool m_IsCollectingContacts;

        public DollSwingConfig Config => config;
        public bool IsSwinging => m_IsSwinging;
        public GrappleAnchor ActiveAnchor => m_ActiveAnchor;
        public GrappleAnchor TargetedAnchor => m_TargetedAnchor;
        public Vector3 ActiveAnchorPosition => m_ActiveAnchor != null ? m_ActiveAnchor.AttachPosition : Vector3.zero;
        public float CurrentRopeLength => m_RopeLength;
        public float SwingElapsedTime => m_SwingElapsed;
        public Vector3 SwingVelocity => m_SwingVelocity;

        private void Awake()
        {
            m_Controller = GetComponent<CharacterController>();

            if (inputReader == null)
            {
                inputReader = GetComponent<DollInputReader>();
            }

            if (motor == null)
            {
                motor = GetComponent<DollMotor>();
            }
        }

        private void OnEnable()
        {
            if (inputReader != null)
            {
                inputReader.SwingPressed += HandleSwingPressed;
                inputReader.SwingReleased += HandleSwingReleased;
            }
        }

        private void OnDisable()
        {
            if (inputReader != null)
            {
                inputReader.SwingPressed -= HandleSwingPressed;
                inputReader.SwingReleased -= HandleSwingReleased;
            }

            if (m_IsSwinging)
            {
                m_IsSwinging = false;
                m_ActiveAnchor = null;
                m_SwingElapsed = 0f;
            }

            m_IsCollectingContacts = false;
            m_ContactNormalCount = 0;
            m_GrabBufferTimer = 0f;
            m_RequireSwingReleaseBeforeRegrab = false;
            SetTargetedAnchor(null);
        }

        /// <summary>
        /// Runs once per frame from DollMotor.Update before locomotion or swing stepping.
        /// Updates timers, anchor targeting, active-anchor validity, and fresh-press buffered latching.
        /// </summary>
        public void TickPreMove(float dt)
        {
            if (config == null || inputReader == null || motor == null)
            {
                SetTargetedAnchor(null);
                return;
            }

            if (m_CooldownTimer > 0f)
            {
                m_CooldownTimer = Mathf.Max(0f, m_CooldownTimer - dt);
            }

            if (m_GrabBufferTimer > 0f)
            {
                m_GrabBufferTimer = Mathf.Max(0f, m_GrabBufferTimer - dt);
            }

            if (m_IsSwinging)
            {
                if (m_ActiveAnchor == null
                    || !m_ActiveAnchor.IsAvailable
                    || !inputReader.IsCursorLocked
                    || !inputReader.IsSwingHeld)
                {
                    ReleaseSwing(withVaultBoost: false);
                }

                return;
            }

            UpdateTargeting();

            if (m_GrabBufferTimer > 0f
                && m_CooldownTimer <= 0f
                && !m_RequireSwingReleaseBeforeRegrab
                && inputReader.IsSwingHeld
                && inputReader.IsCursorLocked
                && m_TargetedAnchor != null)
            {
                TryBeginSwing(m_TargetedAnchor);
            }
        }

        /// <summary>
        /// Consumes Space (Jump) while swinging to release with an upward + forward vault boost.
        /// Returns true if the jump press was consumed by a swing vault.
        /// </summary>
        public bool TryConsumeJumpForVault()
        {
            if (!m_IsSwinging)
            {
                return false;
            }

            m_RequireSwingReleaseBeforeRegrab = true;
            ReleaseSwing(withVaultBoost: true);
            return true;
        }

        /// <summary>
        /// Immediately cancels any active swing and clears swing buffers without launching the player.
        /// Used when freezing or resetting an encounter.
        /// </summary>
        public void CancelSwingImmediate()
        {
            m_IsSwinging = false;
            m_ActiveAnchor = null;
            m_SwingVelocity = Vector3.zero;
            m_SwingElapsed = 0f;
            m_CooldownTimer = 0f;
            m_GrabBufferTimer = 0f;
            m_RequireSwingReleaseBeforeRegrab = false;
            m_IsCollectingContacts = false;
            m_ContactNormalCount = 0;
            SetTargetedAnchor(null);
        }

        /// <summary>
        /// Advances the kinematic pendulum by one frame directly on CharacterController.
        /// </summary>
        public void StepSwing(float dt)
        {
            if (!m_IsSwinging || m_ActiveAnchor == null || config == null)
            {
                return;
            }

            m_SwingElapsed += dt;

            if (motor.IsCrouching)
            {
                motor.TryExitCrouchForSwing();
            }

            Vector3 capsuleCenter = GetCapsuleCenter();
            Vector3 anchorPos = m_ActiveAnchor.AttachPosition;
            Vector3 radial = capsuleCenter - anchorPos;
            float distance = radial.magnitude;
            bool hasValidRadial = distance > MinRadialDistance;
            Vector3 rHat = hasValidRadial ? (radial / distance) : Vector3.down;

            ApplyFloorSkimAssist(rHat, dt);
            ApplySwingForces(rHat, dt);

            Vector3 pullbackDisplacement = Vector3.zero;
            if (hasValidRadial && distance >= m_RopeLength)
            {
                float radialSpeed = Vector3.Dot(m_SwingVelocity, rHat);
                if (radialSpeed > 0f)
                {
                    m_SwingVelocity -= rHat * radialSpeed;
                }

                float overshoot = distance - m_RopeLength;
                if (overshoot > 0.0001f)
                {
                    float smoothPull = overshoot * (1f - Mathf.Exp(-config.RopePullbackRate * dt));
                    float clampedPull = Mathf.Min(overshoot, Mathf.Min(smoothPull, config.MaxPullbackSpeed * dt));
                    pullbackDisplacement = -rHat * clampedPull;
                }
            }

            float maxSpeedSq = config.MaxSwingSpeed * config.MaxSwingSpeed;
            if (m_SwingVelocity.sqrMagnitude > maxSpeedSq)
            {
                m_SwingVelocity = Vector3.ClampMagnitude(m_SwingVelocity, config.MaxSwingSpeed);
            }

            Vector3 displacement = m_SwingVelocity * dt + pullbackDisplacement;

            // Clear collected contact normals immediately before Move, then process deflections right after.
            m_ContactNormalCount = 0;
            m_IsCollectingContacts = true;
            CollisionFlags flags = m_Controller.Move(displacement);
            m_IsCollectingContacts = false;

            ProcessSwingCollisions(flags, rHat, dt);
            UpdateSwingRotation(dt);
        }

        private void TryBeginSwing(GrappleAnchor anchor)
        {
            if (anchor == null || !anchor.IsAvailable)
            {
                return;
            }

            motor.TryExitCrouchForSwing();

            m_SwingVelocity = motor.Velocity;
            if (motor.IsGrounded)
            {
                m_SwingVelocity.y = Mathf.Max(m_SwingVelocity.y, 0f) + config.GroundedLatchUpwardBoost;
            }

            float initialDistance = Vector3.Distance(GetCapsuleCenter(), anchor.AttachPosition);
            m_RopeLength = Mathf.Clamp(initialDistance, config.MinRopeLength, config.MaxRange);

            m_ActiveAnchor = anchor;
            m_IsSwinging = true;
            m_SwingElapsed = 0f;
            m_GrabBufferTimer = 0f;

            SetTargetedAnchor(null);
            motor.NotifySwingEntered();
        }

        private void ReleaseSwing(bool withVaultBoost)
        {
            Vector3 exitVelocity = m_SwingVelocity;

            if (withVaultBoost)
            {
                Vector3 planarVel = new Vector3(exitVelocity.x, 0f, exitVelocity.z);
                Vector3 forwardDir = planarVel.sqrMagnitude > 1.0f
                    ? planarVel.normalized
                    : GetCameraPlanarForwardOrFallback();

                planarVel += forwardDir * config.VaultForwardBoost;
                planarVel = Vector3.ClampMagnitude(planarVel, config.MaxLaunchPlanarSpeed);

                float vaultedY = Mathf.Clamp(
                    exitVelocity.y + config.VaultUpwardBoost,
                    config.MinVaultVerticalSpeed,
                    config.MaxVaultVerticalSpeed);

                exitVelocity = new Vector3(planarVel.x, vaultedY, planarVel.z);
            }
            else
            {
                Vector3 planarVel = Vector3.ClampMagnitude(
                    new Vector3(exitVelocity.x, 0f, exitVelocity.z),
                    config.MaxLaunchPlanarSpeed);
                exitVelocity = new Vector3(planarVel.x, exitVelocity.y, planarVel.z);
            }

            m_IsSwinging = false;
            m_ActiveAnchor = null;
            m_SwingElapsed = 0f;
            m_CooldownTimer = config.SwingCooldown;
            m_IsCollectingContacts = false;
            m_ContactNormalCount = 0;

            bool triggerGroundLockout = withVaultBoost || exitVelocity.y > 0.5f;
            motor.ApplyExternalLaunch(exitVelocity, triggerGroundLockout);
        }

        private void ApplyFloorSkimAssist(Vector3 rHat, float dt)
        {
            if (rHat.y >= -0.15f)
            {
                return;
            }

            float castRadius = Mathf.Max(0.08f, m_Controller.radius * 0.85f);
            Vector3 feetPos = GetFeetWorldPosition();
            Vector3 castOrigin = feetPos + Vector3.up * (castRadius + SkimCastStartOffset);
            float lookaheadClearance = config.FloorSkimClearance
                + Mathf.Max(0f, -m_SwingVelocity.y) * SkimLookaheadSeconds;
            float castDistance = lookaheadClearance + SkimCastStartOffset;

            int hitCount = Physics.SphereCastNonAlloc(
                castOrigin,
                castRadius,
                Vector3.down,
                m_RaycastBuffer,
                castDistance,
                config.FloorSkimMask,
                QueryTriggerInteraction.Ignore);

            float closestDistance = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = m_RaycastBuffer[i];
                if (hit.collider == null || hit.collider == m_Controller || hit.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (hit.distance < closestDistance)
                {
                    closestDistance = hit.distance;
                }
            }

            if (closestDistance >= float.MaxValue)
            {
                return;
            }

            float actualClearance = Mathf.Max(0f, closestDistance - SkimCastStartOffset);
            if (actualClearance < lookaheadClearance)
            {
                m_RopeLength = Mathf.Max(config.MinRopeLength, m_RopeLength - config.FloorSkimReelSpeed * dt);
            }

            if (actualClearance < config.FloorSkimClearance && m_SwingVelocity.y < 0f)
            {
                float closeness = 1f - Mathf.Clamp01(actualClearance / config.FloorSkimClearance);
                float dampStrength = config.FloorSkimDownwardDamping * (0.35f + 0.65f * closeness);
                m_SwingVelocity.y *= Mathf.Exp(-dampStrength * dt);
            }
        }

        private void ApplySwingForces(Vector3 rHat, float dt)
        {
            m_SwingVelocity.y += config.SwingGravity * dt;

            Vector2 moveInput = Vector2.ClampMagnitude(inputReader.MoveInput, 1f);
            if (moveInput.sqrMagnitude > 0.0001f)
            {
                GetCameraPlanarAxes(out Vector3 camForward, out Vector3 camRight);
                Vector3 inputDir = camForward * moveInput.y + camRight * moveInput.x;
                float inputMagnitude = Mathf.Min(1f, inputDir.magnitude);

                if (inputMagnitude > 0.0001f)
                {
                    Vector3 tangentDir = Vector3.ProjectOnPlane(inputDir / inputMagnitude, rHat);
                    if (tangentDir.sqrMagnitude > 0.0001f)
                    {
                        tangentDir.Normalize();
                        float heightPumpScale = Mathf.Clamp01(-rHat.y * 1.5f + 0.35f);
                        m_SwingVelocity += tangentDir
                            * (config.SwingPumpAcceleration * heightPumpScale * inputMagnitude * dt);
                    }
                }
            }

            if (config.SwingAirDrag > 0f)
            {
                m_SwingVelocity *= Mathf.Exp(-config.SwingAirDrag * dt);
            }
        }

        private void ProcessSwingCollisions(CollisionFlags flags, Vector3 rHat, float dt)
        {
            bool handledCeiling = false;
            bool handledFloor = false;

            for (int i = 0; i < m_ContactNormalCount; i++)
            {
                Vector3 normal = m_ContactNormals[i];
                if (normal.y <= config.FloorNormalMinY)
                {
                    float intoSurface = Vector3.Dot(m_SwingVelocity, normal);
                    if (intoSurface < 0f)
                    {
                        m_SwingVelocity -= normal * intoSurface;
                        if (config.WallSlideDamping > 0f)
                        {
                            m_SwingVelocity *= Mathf.Exp(-config.WallSlideDamping * dt);
                        }
                    }

                    if (normal.y < -0.35f)
                    {
                        handledCeiling = true;
                    }
                }
                else
                {
                    handledFloor = true;
                    if (m_SwingVelocity.y < 0f)
                    {
                        m_SwingVelocity.y = 0f;
                    }

                    if (rHat.y < -0.15f)
                    {
                        m_RopeLength = Mathf.Max(config.MinRopeLength, m_RopeLength - config.FloorSkimReelSpeed * dt);
                    }
                }
            }

            if (!handledCeiling && (flags & CollisionFlags.Above) != 0 && m_SwingVelocity.y > 0f)
            {
                m_SwingVelocity.y = 0f;
            }

            if (!handledFloor && (flags & CollisionFlags.Below) != 0 && m_SwingVelocity.y < 0f)
            {
                m_SwingVelocity.y = 0f;
            }
        }

        private void UpdateSwingRotation(float dt)
        {
            Vector3 planarVel = new Vector3(m_SwingVelocity.x, 0f, m_SwingVelocity.z);
            Vector3 faceDir = planarVel.sqrMagnitude > 0.25f
                ? planarVel.normalized
                : GetCameraPlanarForwardOrFallback();

            if (faceDir.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(faceDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    config.SwingRotationSpeedDegrees * dt);
            }
        }

        private void UpdateTargeting()
        {
            if (!inputReader.IsCursorLocked)
            {
                SetTargetedAnchor(null);
                return;
            }

            Transform activeCamera = GetActiveCameraTransform();
            if (activeCamera == null)
            {
                SetTargetedAnchor(null);
                return;
            }

            IReadOnlyList<GrappleAnchor> anchors = GrappleAnchor.ActiveAnchors;
            if (anchors.Count == 0)
            {
                SetTargetedAnchor(null);
                return;
            }

            Vector3 camPos = activeCamera.position;
            Vector3 camForward = activeCamera.forward;
            Vector3 playerCenter = GetCapsuleCenter();
            float rangeSpan = Mathf.Max(0.5f, config.MaxRange - config.MinRange);

            GrappleAnchor bestAnchor = null;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < anchors.Count; i++)
            {
                GrappleAnchor candidate = anchors[i];
                if (candidate == null || !candidate.IsAvailable)
                {
                    continue;
                }

                Vector3 anchorPos = candidate.AttachPosition;
                if (anchorPos.y < playerCenter.y + config.MinAnchorHeightAboveCenter)
                {
                    continue;
                }

                float playerDist = Vector3.Distance(playerCenter, anchorPos);
                if (playerDist < config.MinRange || playerDist > config.MaxRange)
                {
                    continue;
                }

                Vector3 camToAnchor = anchorPos - camPos;
                if (camToAnchor.sqrMagnitude < 0.0001f)
                {
                    continue;
                }

                float aimAngle = Vector3.Angle(camForward, camToAnchor);
                if (aimAngle > config.AimAssistConeAngle)
                {
                    continue;
                }

                if (!HasLineOfSight(playerCenter, anchorPos, candidate))
                {
                    continue;
                }

                float aimScore = 1f - (aimAngle / Mathf.Max(1f, config.AimAssistConeAngle));
                float distScore = 1f - Mathf.Clamp01(Mathf.Abs(playerDist - config.IdealRange) / rangeSpan);
                float score = Mathf.Lerp(distScore, aimScore, config.AimAlignmentWeight);

                if (candidate == m_TargetedAnchor)
                {
                    score += config.TargetHysteresisBonus;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestAnchor = candidate;
                }
            }

            SetTargetedAnchor(bestAnchor);
        }

        private bool HasLineOfSight(Vector3 origin, Vector3 target, GrappleAnchor anchor)
        {
            Vector3 toTarget = target - origin;
            float distance = toTarget.magnitude;
            float castDistance = distance - config.LineOfSightEndpointMargin;
            if (castDistance <= 0.05f)
            {
                return true;
            }

            int hitCount = Physics.RaycastNonAlloc(
                origin,
                toTarget / distance,
                m_RaycastBuffer,
                castDistance,
                config.LineOfSightMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = m_RaycastBuffer[i].collider;
                if (hitCollider == null
                    || hitCollider == m_Controller
                    || hitCollider.transform.IsChildOf(transform)
                    || hitCollider.transform.IsChildOf(anchor.transform))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        private void SetTargetedAnchor(GrappleAnchor nextAnchor)
        {
            if (m_TargetedAnchor == nextAnchor)
            {
                return;
            }

            if (m_TargetedAnchor != null)
            {
                m_TargetedAnchor.SetTargeted(false);
            }

            m_TargetedAnchor = nextAnchor;

            if (m_TargetedAnchor != null)
            {
                m_TargetedAnchor.SetTargeted(true);
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!m_IsCollectingContacts || hit.collider == null || hit.collider.isTrigger)
            {
                return;
            }

            if (hit.transform.IsChildOf(transform) || m_ContactNormalCount >= MaxContactNormals)
            {
                return;
            }

            Vector3 normal = hit.normal;
            if (normal.sqrMagnitude < 0.0001f)
            {
                return;
            }

            normal.Normalize();

            for (int i = 0; i < m_ContactNormalCount; i++)
            {
                if (Vector3.Dot(m_ContactNormals[i], normal) > 0.98f)
                {
                    return;
                }
            }

            m_ContactNormals[m_ContactNormalCount++] = normal;
        }

        private void HandleSwingPressed()
        {
            if (config == null
                || inputReader == null
                || (motor != null && motor.IsEncounterFrozen)
                || !inputReader.IsCursorLocked
                || m_IsSwinging
                || m_RequireSwingReleaseBeforeRegrab)
            {
                return;
            }

            m_GrabBufferTimer = config.GrabBufferTime;
        }

        private void HandleSwingReleased()
        {
            m_RequireSwingReleaseBeforeRegrab = false;
            m_GrabBufferTimer = 0f;

            if (m_IsSwinging)
            {
                ReleaseSwing(withVaultBoost: false);
            }
        }

        private Vector3 GetCapsuleCenter()
        {
            return transform.position + Vector3.up * m_Controller.center.y;
        }

        private Vector3 GetFeetWorldPosition()
        {
            return transform.position + Vector3.up * (m_Controller.center.y - m_Controller.height * 0.5f);
        }

        private Transform GetActiveCameraTransform()
        {
            if (cameraTransform != null)
            {
                return cameraTransform;
            }

            return Camera.main != null ? Camera.main.transform : null;
        }

        private void GetCameraPlanarAxes(out Vector3 forward, out Vector3 right)
        {
            Transform activeCamera = GetActiveCameraTransform();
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

        private Vector3 GetCameraPlanarForwardOrFallback()
        {
            GetCameraPlanarAxes(out Vector3 camForward, out _);
            if (camForward.sqrMagnitude > 0.0001f)
            {
                return camForward;
            }

            Vector3 bodyForward = transform.forward;
            bodyForward.y = 0f;
            return bodyForward.sqrMagnitude > 0.0001f ? bodyForward.normalized : Vector3.forward;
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

            Vector3 center = transform.position + Vector3.up * cc.center.y;
            Gizmos.color = new Color(0.2f, 0.95f, 0.92f, 0.2f);
            Gizmos.DrawWireSphere(center, config.MaxRange);

            if (m_IsSwinging && m_ActiveAnchor != null)
            {
                Gizmos.color = new Color(1f, 0.92f, 0.35f, 0.9f);
                Gizmos.DrawLine(center, m_ActiveAnchor.AttachPosition);
            }
        }
    }
}
