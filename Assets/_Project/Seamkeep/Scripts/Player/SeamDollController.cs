using System;
using Seamkeep.Core;
using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// Grounded, weighty 3D platformer controller with Smart 3-Tier Height Traversal (0 B/frame GC):
    ///   Tier 1 (<= 0.45 UU): Effortless stair walking with downward stair-snap, smooth visual step easing,
    ///                        and strict Fall Grace Gate (0 false Anim_Fall triggers on stairs!).
    ///   Tier 2 (0.46 - 1.05 UU): Agile Low-Hop quick step-up arc onto mid-height ledges.
    ///   Tier 3 (1.10 - 2.60 UU): Silky C1-smooth Cubic Bezier Ledge Climb with 0.08s approach alignment
    ///                        and seamless exit momentum preservation.
    /// Also drives calibrated Walk (3.00), Run (5.40), BrakeStop, and hand-planted Box Push (1.75).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class SeamDollController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SeamMovementConfig config;
        [SerializeField] private SeamInputReader inputReader;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform cameraTarget;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private SeamCameraRigController cameraRig;

        [Header("Collision Masks")]
        [SerializeField] private LayerMask groundLayers = ~0;
        [SerializeField] private LayerMask ledgeLayers = ~0;

        private static readonly float[] LedgeProbeHeights = { 0.48f, 0.90f, 1.38f };

        private CharacterController _cc;
        private readonly RaycastHit[] _rayBuffer = new RaycastHit[4];
        private readonly Collider[] _overlapBuffer = new Collider[4];
        private readonly Vector2[] _groundProbeOffsets = new Vector2[5];

        // Locomotion velocity & timers
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _yawVelocity;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _brakeTimer;
        private float _landTimer;
        private float _airborneTimer;
        private float _pushGraceTimer;
        private float _pushElapsed;
        private float _pushDriveFactor;
        private Vector3 _activePushNormal = Vector3.back;
        private Vector3 _activePushSurfacePoint;
        private PushableProp _activePushProp;
        private Collider _activePushCollider;
        private bool _isGrounded = true;
        private bool _wasGrounded = true;
        private bool _jumpedThisFrame;
        private float _lastAirVerticalVelocity;
        private bool _crouchToggleState;

        // Visual root vertical step-smoothing (prevents stair teleport jitter)
        private float _visualStepOffsetY;

        // Tier 2 Agile Low-Hop state
        private bool _isLowHopping;
        private float _lowHopElapsed;
        private Vector3 _lowHopStartPos;
        private Vector3 _lowHopEndPos;
        private Quaternion _lowHopStartRot;
        private Quaternion _lowHopTargetRot;

        // Tier 3 Geometry-Locked Up-Then-Over Ledge Climb state (0.08s approach + 0.80s L-shaped rise & mantle)
        private bool _isClimbingLedge;
        private float _ledgeElapsed;
        private Vector3 _ledgeEntryPos;
        private Vector3 _ledgeGripPos;
        private Vector3 _ledgeStandPos;
        private Vector3 _ledgeEdgeCenter;
        private Vector3 _ledgeWallNormal = Vector3.back;
        private Vector3 _ledgeWallInward = Vector3.forward;
        private float _ledgeTopY;
        private float _ledgeGripOffsetY;
        private float _ledgeClimbStandoff;
        private float _ledgeStandInset;
        private Collider _ledgeWallCollider;
        private Collider _ledgeTopCollider;
        private Quaternion _ledgeStartRot;
        private Quaternion _ledgeTargetRot;

        // Events for SeamDollSoulFX (dust puffs)
        public event Action OnLandImpact;
        public event Action OnBrakeStarted;

        // Public readouts for AnimatorBridge, SoulFX & Autonomous Playtester
        public SeamLocomotionState State { get; private set; } = SeamLocomotionState.Grounded;
        public int StateTransitionSerial { get; private set; }
        public float HorizontalSpeed { get; private set; }
        public float VerticalVelocity => _verticalVelocity;
        public bool IsGrounded => _isGrounded;
        public bool IsCrouching { get; private set; }
        public bool IsPushing => _pushGraceTimer > 0f && _isGrounded && !IsCrouching && !_isClimbingLedge && !_isLowHopping && _activePushProp != null;
        public bool IsPushBracing => IsPushing && config != null && _pushElapsed < config.PushBraceInDuration;
        public float PushElapsed => _pushElapsed;
        public float PushDriveFactor => _pushDriveFactor;
        public PushableProp ActivePushProp => IsPushing ? _activePushProp : null;
        public Collider ActivePushCollider => IsPushing ? _activePushCollider : null;
        public Vector3 ActivePushSurfaceNormal => _activePushNormal;
        public Vector3 ActivePushSurfacePoint => _activePushSurfacePoint;
        public float CurrentFeetY => transform.position.y - (config != null ? config.SkinWidth : 0.03f);
        public bool IsLedgeClimbing => _isClimbingLedge;
        public bool IsInLedgeApproach => _isClimbingLedge && config != null && _ledgeElapsed < config.LedgeApproachDuration;
        public float LedgeApproachNormalizedTime => (_isClimbingLedge && config != null && config.LedgeApproachDuration > 0.001f)
            ? Mathf.Clamp01(_ledgeElapsed / config.LedgeApproachDuration)
            : 0f;
        public float LedgeClimbNormalizedTime { get; private set; }
        public Vector3 LedgeEdgeCenter => _ledgeEdgeCenter;
        public Vector3 LedgeWallNormal => _ledgeWallNormal;
        public Vector3 LedgeWallInward => _ledgeWallInward;
        public float LedgeTopY => _ledgeTopY;
        public float LedgeStandInset => _ledgeStandInset;
        public Vector3 LedgeStandPos => _ledgeStandPos;
        public Collider LedgeWallCollider => _ledgeWallCollider;
        public Collider LedgeTopCollider => _ledgeTopCollider;
        public float NormalizedTurnRate { get; private set; }
        public Vector3 DesiredMoveDirection { get; private set; }
        public Transform CameraTransform => cameraTransform;
        public SeamCameraRigController CameraRig => cameraRig;
        public SeamMovementConfig Config => config;
        public SeamInputReader InputReader => inputReader;

        // Playtest telemetry counters (zero-cost ints/floats)
        public int FallStateTriggerCount { get; private set; }
        public int LedgeClimbCompleteCount { get; private set; }
        public float LastLedgeExitPopDistance { get; private set; }

        public void ResetTelemetry()
        {
            FallStateTriggerCount = 0;
            LedgeClimbCompleteCount = 0;
            LastLedgeExitPopDistance = 0f;
        }

        /// <summary>
        /// Cleanly teleports the doll for test/respawn positioning with zero step-smoothing snap.
        /// </summary>
        public void TeleportTo(Vector3 worldPos, Quaternion worldRot)
        {
            bool wasEnabled = _cc != null && _cc.enabled;
            if (_cc != null) _cc.enabled = false;

            transform.SetPositionAndRotation(worldPos, worldRot);
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            HorizontalSpeed = 0f;
            NormalizedTurnRate = 0f;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _brakeTimer = 0f;
            _landTimer = 0f;
            _airborneTimer = 0f;
            _pushGraceTimer = 0f;
            _pushElapsed = 0f;
            _pushDriveFactor = 0f;
            _activePushProp = null;
            _activePushCollider = null;
            _isClimbingLedge = false;
            _ledgeWallCollider = null;
            _ledgeTopCollider = null;
            LedgeClimbNormalizedTime = 0f;
            _isLowHopping = false;
            IsCrouching = false;
            _crouchToggleState = false;
            _isGrounded = true;
            _wasGrounded = true;
            _visualStepOffsetY = 0f;
            ApplyControllerDimensions();
            SetState(SeamLocomotionState.Grounded);

            if (_cc != null && wasEnabled) _cc.enabled = true;
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            ApplyControllerDimensions();
            CacheProbeOffsets();

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void OnValidate()
        {
            if (_cc == null)
            {
                _cc = GetComponent<CharacterController>();
            }

            ApplyControllerDimensions();
            CacheProbeOffsets();
        }

        private void Update()
        {
            if (config == null || inputReader == null || _cc == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _jumpedThisFrame = false;

            if (_isClimbingLedge)
            {
                UpdateLedgeClimb(dt);
                return;
            }

            if (_isLowHopping)
            {
                UpdateLowHop(dt);
                return;
            }

            UpdateTimers(dt);
            UpdateCrouchState(dt);
            Vector3 desiredDir = ComputeCameraRelativeMoveDirection(inputReader.MoveInput, out float inputMag);
            DesiredMoveDirection = desiredDir;

            UpdatePushProbe(desiredDir, inputMag, dt);

            // Tier 2 (Agile Low-Hop 0.46-1.05u) & Tier 3 (Silky Ledge Climb 1.06-2.60u) — disabled while crouching or pushing!
            if (!IsPushing && !IsCrouching)
            {
                if (_isGrounded && _jumpBufferTimer > 0f && inputMag > 0.15f)
                {
                    if (TryStartLowHopOrLedgeFromGround(desiredDir))
                    {
                        return;
                    }
                }
                else if (!_isGrounded && _verticalVelocity <= 7.5f)
                {
                    if (TryStartAirborneLedgeClimb(desiredDir, inputMag))
                    {
                        return;
                    }
                }
            }

            UpdateHorizontalMotion(desiredDir, inputMag, dt);
            UpdateJumpAndGravity(dt);

            float preMoveY = transform.position.y;
            Vector3 frameDisplacement = (_horizontalVelocity + Vector3.up * _verticalVelocity) * dt;
            CollisionFlags flags = _cc.Move(frameDisplacement);

            // Hard standoff clamp while pushing so CharacterController never tunnels inside palm reach!
            EnforcePushStandoffClamp();

            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }

            // Tier 1 Downward Stair/Slope Ground-Snap: keeps doll glued when walking DOWN 0.40u stairs!
            bool snappedDown = TryDownwardStairSnap(flags);

            EvaluateGrounding(flags, snappedDown, dt);
            UpdateVisualStepSmoothing(preMoveY, dt);
            UpdateStateMachine(inputMag);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (_isClimbingLedge || _isLowHopping || !_isGrounded || config == null)
            {
                return;
            }

            if (Mathf.Abs(hit.moveDirection.y) > 0.35f || Mathf.Abs(hit.normal.y) > 0.35f)
            {
                return;
            }

            PushableProp pushable = hit.collider.GetComponentInParent<PushableProp>();
            if (pushable == null)
            {
                return;
            }

            Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
            if (flatNormal.sqrMagnitude < 1e-4f)
            {
                return;
            }

            flatNormal.Normalize();
            if (DesiredMoveDirection.sqrMagnitude < 0.04f || Vector3.Dot(DesiredMoveDirection, -flatNormal) < 0.25f)
            {
                return;
            }

            if (_activePushProp != pushable)
            {
                _pushElapsed = 0f;
                _pushDriveFactor = 0f;
            }

            _activePushProp = pushable;
            _activePushCollider = hit.collider;
            _activePushNormal = flatNormal;
            _activePushSurfacePoint = hit.point;
            _pushGraceTimer = config.PushGraceDuration;

            // Do NOT push the block during static-friction brace-in; UpdateHorizontalMotion drives the push!
            if (IsPushBracing)
            {
                pushable.HoldStill();
            }
        }

        // =====================================================================
        // Tier 1: Smooth Stairs, Downward Snap, Visual Smoothing & Fall Grace
        // =====================================================================
        private bool TryDownwardStairSnap(CollisionFlags flags)
        {
            if (!_wasGrounded || _jumpedThisFrame || _verticalVelocity > 0.1f)
            {
                return false;
            }

            if ((flags & CollisionFlags.Below) != 0)
            {
                return false;
            }

            Vector3 rootPos = transform.position;
            float startOffset = 0.14f;
            float maxRay = startOffset + config.SkinWidth + config.StairDownSnapDistance;

            // Check center + forward edge so descending stairs catches cleanly right at step lip
            Vector3 centerOrigin = new Vector3(rootPos.x, rootPos.y + startOffset, rootPos.z);
            if (RaycastSkippingSelf(centerOrigin, Vector3.down, maxRay, groundLayers, out RaycastHit hit)
                && hit.normal.y >= 0.65f)
            {
                float targetRootY = hit.point.y + config.SkinWidth;
                float dropY = rootPos.y - targetRootY;
                if (dropY > 0.002f && dropY <= config.StairDownSnapDistance + 0.05f)
                {
                    _cc.Move(new Vector3(0f, -dropY, 0f));
                    return true;
                }
            }

            return false;
        }

        private void UpdateVisualStepSmoothing(float preMoveY, float dt)
        {
            float currentY = transform.position.y;
            float deltaY = currentY - preMoveY;

            // Only smooth crisp stair step-ups/step-downs while continuously grounded (not jumps or freefall!)
            if (_isGrounded && _wasGrounded && !_jumpedThisFrame
                && Mathf.Abs(deltaY) > 0.035f
                && Mathf.Abs(deltaY) <= config.StepOffset + 0.14f)
            {
                _visualStepOffsetY = Mathf.Clamp(_visualStepOffsetY - deltaY, -0.50f, 0.50f);
            }

            if (Mathf.Abs(_visualStepOffsetY) > 0.0005f)
            {
                float decay = 1f - Mathf.Exp(-config.VisualStepSmoothSpeed * dt);
                _visualStepOffsetY = Mathf.Lerp(_visualStepOffsetY, 0f, decay);
                if (Mathf.Abs(_visualStepOffsetY) <= 0.0005f)
                {
                    _visualStepOffsetY = 0f;
                }
            }

            ApplyVisualRootOffset();
        }

        private void ApplyVisualRootOffset()
        {
            if (visualRoot == null || config == null)
            {
                return;
            }

            float targetY = -config.SkinWidth + _visualStepOffsetY;
            Vector3 lp = visualRoot.localPosition;
            if (Mathf.Abs(lp.y - targetY) > 0.0001f)
            {
                visualRoot.localPosition = new Vector3(lp.x, targetY, lp.z);
            }
        }

        private void EvaluateGrounding(CollisionFlags flags, bool snappedDown, float dt)
        {
            _wasGrounded = _isGrounded;
            bool ccGrounded = snappedDown || (flags & CollisionFlags.Below) != 0 || _cc.isGrounded;

            if (_verticalVelocity > 0.15f)
            {
                _isGrounded = false;
                _airborneTimer += dt;
                return;
            }

            bool multiRayGrounded = CheckMultiRayGroundSupport();
            _isGrounded = ccGrounded || multiRayGrounded;

            if (_isGrounded)
            {
                if (!_wasGrounded && _airborneTimer >= config.FallGraceDuration && _lastAirVerticalVelocity <= -config.LandImpactMinSpeed)
                {
                    _landTimer = config.LandSettleDuration;
                    SetState(SeamLocomotionState.Landing);
                    OnLandImpact?.Invoke();
                }

                _airborneTimer = 0f;
                _verticalVelocity = config.GroundedStickVelocity;
                _lastAirVerticalVelocity = 0f;
            }
            else
            {
                _airborneTimer += dt;
            }
        }

        private float MeasureGroundClearance()
        {
            Vector3 rootPos = transform.position;
            float startOffset = 0.20f;
            Vector3 origin = new Vector3(rootPos.x, rootPos.y + startOffset, rootPos.z);
            if (RaycastSkippingSelf(origin, Vector3.down, 2.0f, groundLayers, out RaycastHit hit))
            {
                float feetY = rootPos.y - config.SkinWidth;
                return Mathf.Max(0f, feetY - hit.point.y);
            }

            return 2.0f;
        }

        // =====================================================================
        // Tier 2 (Low-Hop 0.46-1.05u) & Tier 3 (Silky Ledge Climb 1.06-2.60u)
        // =====================================================================
        private bool ProbeForwardLedgeGeometry(
            Vector3 approachDir,
            float minHeight,
            float maxHeight,
            out RaycastHit wallHit,
            out RaycastHit topHit,
            out Vector3 wallInward,
            out Vector3 standPos)
        {
            wallHit = default;
            topHit = default;
            wallInward = Vector3.zero;
            standPos = Vector3.zero;

            float feetY = transform.position.y - config.SkinWidth;

            // Cast 3 heights (shin/knee for Tier 2, chest & head for Tier 3) so every climbable face is caught cleanly
            bool foundWall = false;
            for (int p = 0; p < LedgeProbeHeights.Length; p++)
            {
                if (LedgeProbeHeights[p] > maxHeight + 0.15f)
                {
                    continue;
                }

                Vector3 origin = new Vector3(transform.position.x, feetY + LedgeProbeHeights[p], transform.position.z);
                if (RaycastSkippingSelf(origin, approachDir, config.LedgeWallCheckDistance, ledgeLayers, out RaycastHit h)
                    && Mathf.Abs(h.normal.y) < 0.35f)
                {
                    wallHit = h;
                    foundWall = true;
                    break;
                }
            }

            if (!foundWall || IsBlockedFromClimbing(wallHit.collider))
            {
                return false;
            }

            wallInward = new Vector3(-wallHit.normal.x, 0f, -wallHit.normal.z);
            if (wallInward.sqrMagnitude < 1e-4f)
            {
                return false;
            }

            wallInward.Normalize();
            if (Vector3.Dot(approachDir, wallInward) < 0.35f)
            {
                return false;
            }

            float probeTopY = feetY + maxHeight + 0.32f;
            float probeLen = (maxHeight - minHeight) + 0.50f;
            Vector3 topProbeOrigin = new Vector3(
                wallHit.point.x + wallInward.x * config.LedgeTopCheckForwardOffset,
                probeTopY,
                wallHit.point.z + wallInward.z * config.LedgeTopCheckForwardOffset);

            if (!RaycastSkippingSelf(topProbeOrigin, Vector3.down, probeLen, ledgeLayers, out topHit))
            {
                return false;
            }

            if (topHit.normal.y < config.LedgeMinSurfaceNormalY || IsBlockedFromClimbing(topHit.collider))
            {
                return false;
            }

            float ledgeDeltaY = topHit.point.y - feetY;
            if (ledgeDeltaY < minHeight || ledgeDeltaY > maxHeight)
            {
                return false;
            }

            standPos = new Vector3(
                wallHit.point.x + wallInward.x * config.LedgeStandForwardInset,
                topHit.point.y + config.SkinWidth,
                wallHit.point.z + wallInward.z * config.LedgeStandForwardInset);

            float clearR = config.LedgeStandClearanceRadius;
            // 1. Verify destination standing capsule headroom on top of the ledge
            Vector3 capBottom = new Vector3(standPos.x, topHit.point.y + clearR + 0.08f, standPos.z);
            Vector3 capTop = new Vector3(standPos.x, topHit.point.y + config.ControllerHeight - clearR, standPos.z);
            if (HasObstructionInCapsule(capBottom, capTop, clearR, ledgeLayers))
            {
                return false;
            }

            // 2. Verify vertical rise corridor right in front of the ledge lip (abort cleanly if low overhang blocks upward hoist!)
            float climbStandOff = Mathf.Max(0.18f, config.LedgeClimbStandoff);
            float corridorR = Mathf.Min(clearR * 0.78f, climbStandOff - 0.03f);
            Vector3 riseXZ = new Vector3(
                wallHit.point.x - wallInward.x * climbStandOff,
                0f,
                wallHit.point.z - wallInward.z * climbStandOff);
            Vector3 riseBottom = new Vector3(riseXZ.x, topHit.point.y + corridorR + 0.06f, riseXZ.z);
            Vector3 riseTop = new Vector3(riseXZ.x, topHit.point.y + config.ControllerHeight * 0.78f, riseXZ.z);
            if (HasObstructionInCapsule(riseBottom, riseTop, corridorR, ledgeLayers))
            {
                return false;
            }

            return true;
        }

        private bool HasObstructionInCapsule(Vector3 pBottom, Vector3 pTop, float radius, LayerMask mask)
        {
            if (pTop.y < pBottom.y) pTop.y = pBottom.y;
            int count = Physics.OverlapCapsuleNonAlloc(pBottom, pTop, radius, _overlapBuffer, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null || col == _cc || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private bool TryStartLowHopOrLedgeFromGround(Vector3 desiredDir)
        {
            Vector3 approachDir = desiredDir.sqrMagnitude > 1e-4f ? desiredDir : transform.forward;
            approachDir.y = 0f;
            if (approachDir.sqrMagnitude < 1e-4f)
            {
                return false;
            }

            approachDir.Normalize();

            // Check Tier 2 Low-Hop first (0.46 - 1.05 UU)
            if (ProbeForwardLedgeGeometry(
                approachDir,
                config.LowHopMinHeight,
                config.LowHopMaxHeight,
                out _,
                out _,
                out Vector3 hopInward,
                out Vector3 hopStandPos))
            {
                BeginLowHop(hopInward, hopStandPos);
                return true;
            }

            // Check Tier 3 Immediate Ground Ledge Climb (1.06 - 1.92 UU, e.g. 1.40u book stack)
            if (ProbeForwardLedgeGeometry(
                approachDir,
                config.LedgeGroundMinHeight,
                config.LedgeMaxReachHeight,
                out RaycastHit wallHit,
                out RaycastHit topHit,
                out Vector3 climbInward,
                out Vector3 climbStandPos))
            {
                BeginSilkyLedgeClimb(wallHit, topHit, climbInward, climbStandPos);
                return true;
            }

            return false;
        }

        private bool TryStartAirborneLedgeClimb(Vector3 desiredDir, float inputMag)
        {
            Vector3 approachDir = inputMag > 0.15f ? desiredDir : transform.forward;
            approachDir.y = 0f;
            if (approachDir.sqrMagnitude < 1e-4f)
            {
                return false;
            }

            approachDir.Normalize();

            if (!ProbeForwardLedgeGeometry(
                approachDir,
                config.LedgeAirMinHeight,
                config.LedgeMaxReachHeight,
                out RaycastHit wallHit,
                out RaycastHit topHit,
                out Vector3 climbInward,
                out Vector3 climbStandPos))
            {
                return false;
            }

            BeginSilkyLedgeClimb(wallHit, topHit, climbInward, climbStandPos);
            return true;
        }

        private void BeginLowHop(Vector3 inwardDir, Vector3 standPos)
        {
            _isLowHopping = true;
            _lowHopElapsed = 0f;
            _lowHopStartPos = transform.position;
            _lowHopEndPos = standPos;
            _lowHopStartRot = transform.rotation;
            _lowHopTargetRot = Quaternion.LookRotation(inwardDir, Vector3.up);

            _visualStepOffsetY = 0f;
            ApplyVisualRootOffset();
            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f;
            _brakeTimer = 0f;
            _landTimer = 0f;
            _airborneTimer = 0f;
            _isGrounded = false;
            _cc.enabled = false;

            SetState(SeamLocomotionState.LowHopping);
        }

        private void UpdateLowHop(float dt)
        {
            _lowHopElapsed += dt;
            float duration = Mathf.Max(0.14f, config.LowHopDuration);
            float u = Mathf.Clamp01(_lowHopElapsed / duration);
            float smoothU = Mathf.SmoothStep(0f, 1f, u);

            Vector3 pos = Vector3.Lerp(_lowHopStartPos, _lowHopEndPos, smoothU);
            pos.y += Mathf.Sin(Mathf.PI * u) * config.LowHopArcClearance;
            transform.position = pos;
            transform.rotation = Quaternion.Slerp(_lowHopStartRot, _lowHopTargetRot, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 2f)));

            if (u >= 1f)
            {
                transform.position = _lowHopEndPos;
                transform.rotation = _lowHopTargetRot;
                _cc.enabled = true;
                _isLowHopping = false;
                _isGrounded = true;
                _wasGrounded = true;
                _airborneTimer = 0f;
                _verticalVelocity = config.GroundedStickVelocity;
                PreserveForwardMomentumOnExit();
                SetState(SeamLocomotionState.Grounded);
            }
        }

        private void BeginSilkyLedgeClimb(
            RaycastHit wallHit,
            RaycastHit topHit,
            Vector3 wallInward,
            Vector3 standPos)
        {
            _isClimbingLedge = true;
            _ledgeElapsed = 0f;
            LedgeClimbNormalizedTime = 0f;

            _ledgeWallInward = wallInward;
            _ledgeWallNormal = -wallInward;
            _ledgeTopY = topHit.point.y;
            _ledgeEdgeCenter = new Vector3(wallHit.point.x, _ledgeTopY, wallHit.point.z);
            _ledgeWallCollider = wallHit.collider;
            _ledgeTopCollider = topHit.collider;

            _ledgeEntryPos = transform.position;
            _ledgeStandPos = standPos;
            _ledgeStandInset = config.LedgeStandForwardInset;
            _ledgeClimbStandoff = Mathf.Max(0.18f, config.LedgeClimbStandoff);

            // Query floor directly underneath grip column so short ledges never push grip below floor
            Vector3 gripCol = _ledgeEdgeCenter + _ledgeWallNormal * _ledgeClimbStandoff;
            float floorY = CurrentFeetY;
            if (RaycastSkippingSelf(
                new Vector3(gripCol.x, Mathf.Max(CurrentFeetY + 0.30f, _ledgeTopY - 0.10f), gripCol.z),
                Vector3.down,
                3.0f,
                groundLayers,
                out RaycastHit floorHit))
            {
                floorY = floorHit.point.y;
            }

            // Ideal hang feet height places shoulders at ~0.16 UU below ledge lip so hands reach the top edge effortlessly
            float idealGripFeetY = Mathf.Clamp(_ledgeTopY - 0.96f, floorY + 0.02f, _ledgeTopY - 0.50f);
            _ledgeGripOffsetY = idealGripFeetY - _ledgeTopY; // Normally -0.96 UU
            _ledgeGripPos = new Vector3(gripCol.x, idealGripFeetY + config.SkinWidth, gripCol.z);

            _ledgeStartRot = transform.rotation;
            _ledgeTargetRot = Quaternion.LookRotation(wallInward, Vector3.up);

            _visualStepOffsetY = 0f;
            ApplyVisualRootOffset();
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            HorizontalSpeed = 0f;
            NormalizedTurnRate = 0f;
            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f;
            _brakeTimer = 0f;
            _landTimer = 0f;
            _airborneTimer = 0f;
            _isGrounded = false;
            _cc.enabled = false;

            SetState(SeamLocomotionState.LedgeClimbing);
        }

        private void UpdateLedgeClimb(float dt)
        {
            _ledgeElapsed += dt;
            float approachDur = Mathf.Max(0.01f, config.LedgeApproachDuration);
            float climbDur = Mathf.Max(0.20f, config.LedgeClimbDuration);

            if (_ledgeElapsed < approachDur)
            {
                // 0.08s smooth approach alignment into exact wall-flush grip anchor (zero lateral snap!)
                float aU = Mathf.SmoothStep(0f, 1f, _ledgeElapsed / approachDur);
                transform.position = Vector3.Lerp(_ledgeEntryPos, _ledgeGripPos, aU);
                transform.rotation = Quaternion.Slerp(_ledgeStartRot, _ledgeTargetRot, aU);
                LedgeClimbNormalizedTime = 0f;
                return;
            }

            float climbTime = _ledgeElapsed - approachDur;
            float rawU = Mathf.Clamp01(climbTime / climbDur);
            LedgeClimbNormalizedTime = rawU;

            // L-shaped smoothed Up-Then-Over trajectory synced 1:1 with SK_SeamDoll's Anim_LedgeClimb skeleton:
            //   1. Rise vertically clear of the corner lip FIRST while keeping chest/head/pelvis outside wallNormal
            //   2. Once hips/chest clear ledgeTopY (u >= 0.35), sweep smoothly forward onto standPos!
            Vector3 nextPos = EvaluateLedgeUpThenOver(rawU);
            transform.position = nextPos;
            transform.rotation = _ledgeTargetRot;

            if (rawU >= 1f)
            {
                LastLedgeExitPopDistance = Vector3.Distance(transform.position, _ledgeStandPos);
                transform.position = _ledgeStandPos;
                transform.rotation = _ledgeTargetRot;
                _visualStepOffsetY = 0f;
                ApplyVisualRootOffset();

                _cc.enabled = true;
                _isClimbingLedge = false;
                _ledgeWallCollider = null;
                _ledgeTopCollider = null;
                LedgeClimbNormalizedTime = 0f;
                _isGrounded = true;
                _wasGrounded = true;
                _airborneTimer = 0f;
                _verticalVelocity = config.GroundedStickVelocity;
                LedgeClimbCompleteCount++;

                PreserveForwardMomentumOnExit();
                SetState(SeamLocomotionState.Grounded);
            }
        }

        private Vector3 EvaluateLedgeUpThenOver(float u)
        {
            // Normalized vertical rise profile calibrated to Anim_LedgeClimb's exact shoulder-height curve:
            //   u=0.00 -> 0.00 (gripFeetY = ledgeTopY - 0.96, Shoulder_anim=0.80 -> worldShoulder = -0.16)
            //   u=0.24 -> 0.14 (Shoulder_anim peaks at 1.05 -> worldShoulder = +0.22, reach 0.31 <= 0.334!)
            //   u=0.36 -> 0.34 (Head proudly clear above lip, both shoulders within 0.31 UU arm reach!)
            //   u=0.48 -> 0.50 (right shoulder stays within 0.31 UU arm reach through full pull!)
            //   u=0.64 -> 0.80 (hips/knees cleanly above ledgeTopY during step-up)
            //   u=0.86 -> 0.98 (standing onto top surface)
            //   u=1.00 -> 1.00 (exact ledgeTopY + skinWidth)
            float yFrac;
            if (u <= 0.24f)
            {
                yFrac = Mathf.Lerp(0.00f, 0.14f, Mathf.SmoothStep(0f, 1f, u / 0.24f));
            }
            else if (u <= 0.36f)
            {
                yFrac = Mathf.Lerp(0.14f, 0.34f, Mathf.SmoothStep(0f, 1f, (u - 0.24f) / 0.12f));
            }
            else if (u <= 0.48f)
            {
                yFrac = Mathf.Lerp(0.34f, 0.50f, Mathf.SmoothStep(0f, 1f, (u - 0.36f) / 0.12f));
            }
            else if (u <= 0.64f)
            {
                yFrac = Mathf.Lerp(0.50f, 0.80f, Mathf.SmoothStep(0f, 1f, (u - 0.48f) / 0.16f));
            }
            else if (u <= 0.86f)
            {
                yFrac = Mathf.Lerp(0.80f, 0.98f, Mathf.SmoothStep(0f, 1f, (u - 0.64f) / 0.22f));
            }
            else
            {
                yFrac = Mathf.Lerp(0.98f, 1.00f, Mathf.SmoothStep(0f, 1f, (u - 0.86f) / 0.14f));
            }

            // Horizontal outward offset (dOut > 0 = OUTSIDE wall, dOut < 0 = ON TOP past ledge lip):
            //   u=0.00..0.34 -> stay strictly OUTSIDE wall (+standoff) so zero body/head/knee corner clipping!
            //   u=0.34..0.88 -> sweep smoothly over the lip onto -standInset!
            float dOut;
            if (u <= 0.34f)
            {
                dOut = _ledgeClimbStandoff;
            }
            else if (u <= 0.88f)
            {
                float overT = Mathf.SmoothStep(0f, 1f, (u - 0.34f) / 0.54f);
                dOut = Mathf.Lerp(_ledgeClimbStandoff, -_ledgeStandInset, overT);
            }
            else
            {
                dOut = -_ledgeStandInset;
            }

            float feetY = _ledgeTopY + Mathf.Lerp(_ledgeGripOffsetY, 0f, yFrac);
            Vector3 xz = _ledgeEdgeCenter + _ledgeWallNormal * dOut;
            return new Vector3(xz.x, feetY + config.SkinWidth, xz.z);
        }

        private void PreserveForwardMomentumOnExit()
        {
            Vector3 desiredDir = ComputeCameraRelativeMoveDirection(inputReader.MoveInput, out float inputMag);
            DesiredMoveDirection = desiredDir;
            if (inputMag > 0.15f && desiredDir.sqrMagnitude > 1e-4f)
            {
                float exitSpeed = (inputReader.SprintHeld ? config.RunSpeed : config.WalkSpeed) * 0.65f * inputMag;
                _horizontalVelocity = desiredDir * exitSpeed;
                HorizontalSpeed = exitSpeed;
            }
            else
            {
                _horizontalVelocity = Vector3.zero;
                HorizontalSpeed = 0f;
            }
        }

        // Legacy Bezier helper removed — LedgeClimb now uses geometry-locked EvaluateLedgeUpThenOver.

        // =====================================================================
        // Core Locomotion, Pushing & Ground Probe Helpers
        // =====================================================================
        private void UpdateCrouchState(float dt)
        {
            if (config.ToggleCrouch)
            {
                if (inputReader.CrouchPressedThisFrame)
                {
                    _crouchToggleState = !_crouchToggleState;
                }
            }
            else
            {
                _crouchToggleState = inputReader.CrouchHeld;
            }

            bool wantsCrouch = _isGrounded && _crouchToggleState;
            if (wantsCrouch)
            {
                IsCrouching = true;
                _brakeTimer = 0f;
                _pushGraceTimer = 0f;
            }
            else if (IsCrouching)
            {
                // Overhead Ceiling Clearance Safety: stay smoothly crouched under low tunnels until full 1.40u headroom is clear!
                if (CanStandUp())
                {
                    IsCrouching = false;
                }
            }

            // Smoothly resize CharacterController capsule (keeping bottom planted strictly at local Y = 0!)
            // Also clamp stepOffset while crouched so PhysX's internal up-pass never collides with 1.08 UU tunnel roofs!
            float targetHeight = IsCrouching ? config.CrouchHeight : config.ControllerHeight;
            float nextHeight = Mathf.MoveTowards(_cc.height, targetHeight, 8.0f * dt);
            if (Mathf.Abs(_cc.height - nextHeight) > 0.0005f)
            {
                _cc.height = nextHeight;
                _cc.center = new Vector3(0f, nextHeight * 0.5f, 0f);
            }

            float targetStepOffset = IsCrouching
                ? Mathf.Min(config.CrouchStepOffset, _cc.height * 0.45f)
                : (_cc.height >= config.ControllerHeight - 0.02f ? config.StepOffset : Mathf.Min(config.CrouchStepOffset, _cc.height * 0.45f));
            if (Mathf.Abs(_cc.stepOffset - targetStepOffset) > 0.0005f)
            {
                _cc.stepOffset = targetStepOffset;
            }

            // Smoothly dip shoulder CameraTarget height while ducking under beds
            if (cameraTarget != null)
            {
                float targetCamY = IsCrouching ? config.CrouchCameraTargetHeight : config.StandingCameraTargetHeight;
                Vector3 lp = cameraTarget.localPosition;
                float nextCamY = Mathf.Lerp(lp.y, targetCamY, 1f - Mathf.Exp(-10f * dt));
                cameraTarget.localPosition = new Vector3(lp.x, nextCamY, lp.z);
            }
        }

        private bool CanStandUp()
        {
            float feetY = CurrentFeetY;
            float r = config.ControllerRadius * 0.88f;
            Vector3 pBottom = new Vector3(transform.position.x, feetY + r + 0.08f, transform.position.z);
            Vector3 pTop = new Vector3(transform.position.x, feetY + config.ControllerHeight - r, transform.position.z);

            int count = Physics.OverlapCapsuleNonAlloc(pBottom, pTop, r, _overlapBuffer, groundLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null || col == _cc || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        private void UpdatePushProbe(Vector3 desiredDir, float inputMag, float dt)
        {
            if (!_isGrounded || IsCrouching || inputMag < 0.15f)
            {
                ClearPushState();
                return;
            }

            if (_pushGraceTimer > 0f && Vector3.Dot(desiredDir, -_activePushNormal) < 0.25f)
            {
                ClearPushState();
                return;
            }

            float feetY = transform.position.y - config.SkinWidth;
            Vector3 probeOrigin = new Vector3(transform.position.x, feetY + 0.65f, transform.position.z);
            Vector3 probeDir = _pushGraceTimer > 0f ? -_activePushNormal : desiredDir;
            float probeDist = Mathf.Max(config.PushProbeDistance, config.PushStandoffDistance + 0.16f);

            bool foundPushHit = false;
            if (RaycastSkippingSelf(probeOrigin, probeDir, probeDist, groundLayers, out RaycastHit hit)
                && Mathf.Abs(hit.normal.y) < 0.35f)
            {
                PushableProp prop = hit.collider.GetComponentInParent<PushableProp>();
                if (prop != null)
                {
                    Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                    if (flatNormal.sqrMagnitude > 1e-4f)
                    {
                        flatNormal.Normalize();
                        if (Vector3.Dot(desiredDir, -flatNormal) >= 0.30f)
                        {
                            if (_activePushProp != prop || _pushGraceTimer <= 0f)
                            {
                                _pushElapsed = 0f;
                                _pushDriveFactor = 0f;
                                prop.HoldStill();
                            }

                            _activePushProp = prop;
                            _activePushCollider = hit.collider;
                            _activePushNormal = flatNormal;
                            _activePushSurfacePoint = hit.point;
                            _pushGraceTimer = config.PushGraceDuration;
                            foundPushHit = true;
                        }
                    }
                }
            }

            if (IsPushing)
            {
                _pushElapsed += dt;
                float braceDur = Mathf.Max(0f, config.PushBraceInDuration);
                if (_pushElapsed < braceDur)
                {
                    _pushDriveFactor = 0f;
                }
                else
                {
                    float rampDur = Mathf.Max(0.01f, config.PushDriveRampDuration);
                    _pushDriveFactor = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_pushElapsed - braceDur) / rampDur));
                }

                // Refresh surface point even during brief grace frames if prop moved
                if (!foundPushHit && _activePushCollider != null)
                {
                    Vector3 probe = new Vector3(transform.position.x, feetY + 0.65f, transform.position.z);
                    _activePushSurfacePoint = _activePushCollider.ClosestPoint(probe);
                }
            }
            else if (_pushGraceTimer <= 0f)
            {
                ClearPushState();
            }
        }

        private void ClearPushState()
        {
            _pushGraceTimer = 0f;
            _pushElapsed = 0f;
            _pushDriveFactor = 0f;
            _activePushProp = null;
            _activePushCollider = null;
        }

        private void EnforcePushStandoffClamp()
        {
            if (!IsPushing || _activePushCollider == null || config == null)
            {
                return;
            }

            Vector3 pushInward = -_activePushNormal;
            float feetY = transform.position.y - config.SkinWidth;
            Vector3 probeOrigin = new Vector3(transform.position.x, feetY + 0.65f, transform.position.z);
            Vector3 facePoint = _activePushSurfacePoint;

            if (RaycastSkippingSelf(probeOrigin, pushInward, config.PushStandoffDistance + 0.35f, groundLayers, out RaycastHit hit)
                && hit.collider == _activePushCollider)
            {
                facePoint = hit.point;
                _activePushSurfacePoint = facePoint;
            }
            else
            {
                facePoint = _activePushCollider.ClosestPoint(probeOrigin);
                _activePushSurfacePoint = facePoint;
            }

            Vector3 toFace = facePoint - transform.position;
            toFace.y = 0f;
            float distToFace = Vector3.Dot(toFace, pushInward);
            float minDist = config.PushStandoffDistance - 0.008f;

            if (distToFace < minDist)
            {
                float pushBack = minDist - distToFace;
                _cc.Move(_activePushNormal * pushBack);
            }
        }

        private void UpdateTimers(float dt)
        {
            if (inputReader.JumpPressedThisFrame)
            {
                _jumpBufferTimer = config.JumpBufferTime;
                inputReader.ConsumeJumpPress();
            }
            else if (_jumpBufferTimer > 0f)
            {
                _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - dt);
            }

            if (_isGrounded)
            {
                _coyoteTimer = config.CoyoteTime;
            }
            else if (_coyoteTimer > 0f)
            {
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);
            }

            if (_brakeTimer > 0f) _brakeTimer = Mathf.Max(0f, _brakeTimer - dt);
            if (_landTimer > 0f) _landTimer = Mathf.Max(0f, _landTimer - dt);
            if (_pushGraceTimer > 0f) _pushGraceTimer = Mathf.Max(0f, _pushGraceTimer - dt);
        }

        private Vector3 ComputeCameraRelativeMoveDirection(Vector2 rawInput, out float magnitude)
        {
            magnitude = Mathf.Clamp01(rawInput.magnitude);
            if (magnitude < 0.05f)
            {
                magnitude = 0f;
                return Vector3.zero;
            }

            Vector3 camForward;
            Vector3 camRight;
            if (cameraRig != null)
            {
                // Strictly parallel to orbital heading -> 0.00 deg lateral drift when pressing W!
                camForward = cameraRig.ParallelForward;
                camRight = cameraRig.ParallelRight;
            }
            else if (cameraTransform != null)
            {
                camForward = cameraTransform.forward;
                camForward.y = 0f;
                camForward = camForward.sqrMagnitude < 1e-5f ? Vector3.forward : camForward.normalized;
                camRight = cameraTransform.right;
                camRight.y = 0f;
                camRight.Normalize();
            }
            else
            {
                camForward = Vector3.forward;
                camRight = Vector3.right;
            }

            Vector3 dir = camForward * rawInput.y + camRight * rawInput.x;
            return dir.sqrMagnitude > 1e-5f ? dir.normalized : Vector3.zero;
        }

        private void UpdateHorizontalMotion(Vector3 desiredDir, float inputMag, float dt)
        {
            float currentSpeed = _horizontalVelocity.magnitude;
            if (IsPushing)
            {
                Vector3 pushInward = -_activePushNormal;
                float pushDot = Mathf.Clamp01(Vector3.Dot(desiredDir, pushInward));
                float desiredStandoff = config.PushStandoffDistance;

                // Measure signed horizontal distance from doll center to block front face
                Vector3 toFace = _activePushSurfacePoint - transform.position;
                toFace.y = 0f;
                float currentFaceDist = Vector3.Dot(toFace, pushInward);
                float standoffError = currentFaceDist - desiredStandoff; // >0 too far, <0 too close

                if (IsPushBracing)
                {
                    // Static-friction brace-in: block stays strictly stationary (velocity = 0),
                    // doll plants palms/feet cleanly at standoff distance!
                    _activePushProp.HoldStill();
                    float settleSpeed = Mathf.Clamp(standoffError * 6.0f, -1.2f, 0.35f);
                    if (Mathf.Abs(standoffError) < 0.012f) settleSpeed = 0f;
                    _horizontalVelocity = pushInward * settleSpeed;
                    HorizontalSpeed = Mathf.Abs(settleSpeed);
                }
                else
                {
                    // Active stride-matched push: block and doll advance together at identical velocity
                    float targetPushSpeed = config.PushSpeed * inputMag * pushDot * _pushDriveFactor;
                    _activePushProp.ApplyPush(pushInward, targetPushSpeed);

                    // Match block's real horizontal velocity along pushInward + gentle standoff lock
                    float blockForwardSpeed = Mathf.Max(0f, Vector3.Dot(_activePushProp.HorizontalVelocity, pushInward));
                    float syncedSpeed = Mathf.Lerp(targetPushSpeed, blockForwardSpeed, 0.5f);
                    float standoffCorrection = Mathf.Clamp(standoffError * 5.0f, -0.60f, 0.30f);
                    float finalSpeed = Mathf.Max(-0.5f, syncedSpeed + standoffCorrection);
                    if (currentFaceDist <= desiredStandoff - 0.005f && finalSpeed > blockForwardSpeed)
                    {
                        finalSpeed = blockForwardSpeed;
                    }

                    Vector3 pushTargetVel = pushInward * finalSpeed;
                    _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, pushTargetVel, config.GroundAcceleration * dt);
                    HorizontalSpeed = Mathf.Max(0f, Vector3.Dot(_horizontalVelocity, pushInward));
                }

                _brakeTimer = 0f;

                Quaternion targetFacing = Quaternion.LookRotation(pushInward, Vector3.up);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetFacing,
                    1f - Mathf.Exp(-config.PushYawAlignSpeed * dt));
                NormalizedTurnRate = 0f;
                return;
            }

            float maxMoveSpeed = IsCrouching
                ? config.CrouchSpeed
                : (inputReader.SprintHeld ? config.RunSpeed : config.WalkSpeed);
            Vector3 targetVelocity = desiredDir * (maxMoveSpeed * inputMag);

            bool sharpReversal = !IsCrouching && inputMag > 0.25f && currentSpeed >= config.BrakeEntrySpeedThreshold
                && Vector3.Dot(_horizontalVelocity.normalized, desiredDir) < -0.55f;
            bool releaseFromRun = !IsCrouching && inputMag < 0.05f && currentSpeed >= config.BrakeEntrySpeedThreshold;

            if (_isGrounded && _brakeTimer <= 0f && (releaseFromRun || sharpReversal))
            {
                _brakeTimer = config.BrakeDuration;
                SetState(SeamLocomotionState.Braking);
                OnBrakeStarted?.Invoke();
            }
            else if (_brakeTimer > 0f && inputMag > 0.25f && !sharpReversal)
            {
                _brakeTimer = 0f;
            }

            float accelRate;
            if (_isGrounded)
            {
                accelRate = _brakeTimer > 0f
                    ? config.BrakeDeceleration
                    : (inputMag > 0.05f ? config.GroundAcceleration : config.GroundDeceleration);
            }
            else
            {
                accelRate = inputMag > 0.05f ? config.AirAcceleration : config.AirDrag;
            }

            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, accelRate * dt);
            HorizontalSpeed = _horizontalVelocity.magnitude;

            if (inputMag > 0.05f && desiredDir.sqrMagnitude > 1e-4f)
            {
                float targetYaw = Mathf.Atan2(desiredDir.x, desiredDir.z) * Mathf.Rad2Deg;
                float currentYaw = transform.eulerAngles.y;
                float smoothTime = _isGrounded ? config.GroundTurnSmoothTime : config.AirTurnSmoothTime;
                float nextYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref _yawVelocity, smoothTime, 720f, dt);
                transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);

                float yawDeltaPerSec = Mathf.DeltaAngle(currentYaw, nextYaw) / dt;
                NormalizedTurnRate = Mathf.Clamp(yawDeltaPerSec / 320f, -1f, 1f);
            }
            else
            {
                _yawVelocity = Mathf.MoveTowards(_yawVelocity, 0f, 1080f * dt);
                NormalizedTurnRate = Mathf.MoveTowards(NormalizedTurnRate, 0f, 6f * dt);
            }
        }

        private void UpdateJumpAndGravity(float dt)
        {
            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f)
            {
                // If crouched under a low ceiling, do not jump into the roof; if clear, stand smoothly and jump
                if (IsCrouching)
                {
                    if (!CanStandUp())
                    {
                        _jumpBufferTimer = 0f;
                        return;
                    }

                    IsCrouching = false;
                    _crouchToggleState = false;
                    _cc.height = config.ControllerHeight;
                    _cc.center = new Vector3(0f, config.ControllerHeight * 0.5f, 0f);
                    _cc.stepOffset = config.StepOffset;
                }

                _verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(config.Gravity) * config.JumpHeight);
                _isGrounded = false;
                _jumpedThisFrame = true;
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
                _brakeTimer = 0f;
                _landTimer = 0f;
                _pushGraceTimer = 0f;
                _airborneTimer = 0f;
                _visualStepOffsetY = 0f;
                ApplyVisualRootOffset();
                SetState(SeamLocomotionState.Jumping);
            }

            if (inputReader.JumpReleasedThisFrame && _verticalVelocity > 0f)
            {
                _verticalVelocity *= config.JumpCutMultiplier;
            }

            if (_isGrounded && _verticalVelocity <= 0f)
            {
                _verticalVelocity = config.GroundedStickVelocity;
            }
            else
            {
                float gravityScale = _verticalVelocity < 0f ? config.FallGravityMultiplier : 1.0f;
                _verticalVelocity += config.Gravity * gravityScale * dt;
                if (_verticalVelocity < -config.MaxFallSpeed)
                {
                    _verticalVelocity = -config.MaxFallSpeed;
                }
            }

            if (!_isGrounded)
            {
                _lastAirVerticalVelocity = _verticalVelocity;
            }
        }

        private bool CheckMultiRayGroundSupport()
        {
            Vector3 rootPos = transform.position;
            float startYOffset = 0.24f;
            float rayDistance = startYOffset + config.SkinWidth + config.GroundProbeDistance;

            for (int i = 0; i < _groundProbeOffsets.Length; i++)
            {
                Vector2 off = _groundProbeOffsets[i];
                Vector3 origin = new Vector3(rootPos.x + off.x, rootPos.y + startYOffset, rootPos.z + off.y);
                if (RaycastSkippingSelf(origin, Vector3.down, rayDistance, groundLayers, out RaycastHit hit)
                    && hit.normal.y >= 0.65f)
                {
                    return true;
                }
            }

            return false;
        }

        private void UpdateStateMachine(float inputMag)
        {
            if (!_isGrounded)
            {
                // Strict Fall Grace Gate: NEVER trigger Anim_Fall on brief stair/step flickers!
                if (_airborneTimer >= config.FallGraceDuration)
                {
                    bool fallingFastEnough = _verticalVelocity < config.FallMinVerticalVelocity;
                    bool highAboveGround = MeasureGroundClearance() > config.FallMinGroundClearance;

                    if ((fallingFastEnough || highAboveGround) && State != SeamLocomotionState.Falling)
                    {
                        SetState(SeamLocomotionState.Falling);
                    }
                }

                return;
            }

            if (IsPushing)
            {
                if (State != SeamLocomotionState.Pushing) SetState(SeamLocomotionState.Pushing);
                return;
            }

            if (_brakeTimer > 0f && HorizontalSpeed > 0.35f)
            {
                if (State != SeamLocomotionState.Braking) SetState(SeamLocomotionState.Braking);
                return;
            }

            if (_landTimer > 0f && inputMag < 0.25f)
            {
                if (State != SeamLocomotionState.Landing) SetState(SeamLocomotionState.Landing);
                return;
            }

            if (State != SeamLocomotionState.Grounded)
            {
                SetState(SeamLocomotionState.Grounded);
            }
        }

        private static bool IsBlockedFromClimbing(Collider col)
        {
            if (col == null) return true;
            PushableProp pushable = col.GetComponentInParent<PushableProp>();
            return pushable != null && !pushable.AllowLedgeClimb;
        }

        private bool RaycastSkippingSelf(
            Vector3 origin,
            Vector3 direction,
            float maxDistance,
            LayerMask mask,
            out RaycastHit closestHit)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, _rayBuffer, maxDistance, mask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            int bestIdx = -1;

            for (int i = 0; i < count; i++)
            {
                Collider col = _rayBuffer[i].collider;
                if (col == null || col == _cc || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (_rayBuffer[i].distance < bestDist)
                {
                    bestDist = _rayBuffer[i].distance;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                closestHit = _rayBuffer[bestIdx];
                return true;
            }

            closestHit = default;
            return false;
        }

        private void SetState(SeamLocomotionState nextState)
        {
            if (nextState == SeamLocomotionState.Falling && State != SeamLocomotionState.Falling)
            {
                FallStateTriggerCount++;
            }

            State = nextState;
            StateTransitionSerial++;
        }

        private void ApplyControllerDimensions()
        {
            if (_cc == null || config == null)
            {
                return;
            }

            _cc.height = config.ControllerHeight;
            _cc.radius = config.ControllerRadius;
            _cc.skinWidth = config.SkinWidth;
            _cc.stepOffset = config.StepOffset;
            _cc.slopeLimit = config.SlopeLimit;
            _cc.center = new Vector3(0f, config.ControllerHeight * 0.5f, 0f);
            ApplyVisualRootOffset();
        }

        private void CacheProbeOffsets()
        {
            float r = config != null ? config.ControllerRadius * 0.72f : 0.18f;
            _groundProbeOffsets[0] = Vector2.zero;
            _groundProbeOffsets[1] = new Vector2(r, 0f);
            _groundProbeOffsets[2] = new Vector2(-r, 0f);
            _groundProbeOffsets[3] = new Vector2(0f, r);
            _groundProbeOffsets[4] = new Vector2(0f, -r);
        }
    }
}
