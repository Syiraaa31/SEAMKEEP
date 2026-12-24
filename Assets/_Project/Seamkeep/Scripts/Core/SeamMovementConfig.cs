using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Tunable locomotion, 3-tier height traversal, camera look, and Doll Soul Pack config
    /// for the 1.40 UU hero cloth doll (Walk 3.00 UU/s, Run 5.40 UU/s, Push 1.75 UU/s).
    /// </summary>
    [CreateAssetMenu(fileName = "SeamMovementConfig", menuName = "Seamkeep/Movement Config")]
    public sealed class SeamMovementConfig : ScriptableObject
    {
        [Header("Locomotion Speeds (Calibrated 1:1 with SK_SeamDoll Human Cadence)")]
        [SerializeField] private float walkSpeed = 2.10f;
        [SerializeField] private float runSpeed = 4.65f;
        [SerializeField] private float crouchSpeed = 1.25f;
        [SerializeField] private float groundAcceleration = 26.0f;
        [SerializeField] private float groundDeceleration = 22.0f;
        [SerializeField] private float airAcceleration = 14.0f;
        [SerializeField] private float airDrag = 1.6f;

        [Header("Braking & Turning Weight")]
        [SerializeField] private float brakeEntrySpeedThreshold = 3.65f;
        [SerializeField] private float brakeDeceleration = 18.0f;
        [SerializeField] private float brakeDuration = 0.36f;
        [SerializeField] private float groundTurnSmoothTime = 0.085f;
        [SerializeField] private float airTurnSmoothTime = 0.16f;

        [Header("Jump, Gravity & Fall Grace Gate")]
        [SerializeField] private float jumpHeight = 2.05f;
        [SerializeField] private float gravity = -24.0f;
        [SerializeField] private float fallGravityMultiplier = 1.35f;
        [SerializeField] private float jumpCutMultiplier = 0.48f;
        [SerializeField] private float maxFallSpeed = 24.0f;
        [SerializeField] private float coyoteTime = 0.12f;
        [SerializeField] private float jumpBufferTime = 0.14f;
        [SerializeField] private float landSettleDuration = 0.28f;
        [SerializeField] private float landImpactMinSpeed = 4.8f;
        [SerializeField] private float fallGraceDuration = 0.16f;
        [SerializeField] private float fallMinVerticalVelocity = -1.8f;
        [SerializeField] private float fallMinGroundClearance = 0.55f;

        [Header("Tier 1: CharacterController, Zero-Float Grounding & Smooth Stairs")]
        [SerializeField] private float controllerHeight = 1.40f;
        [SerializeField] private float crouchHeight = 0.88f;
        [SerializeField] private float crouchStepOffset = 0.10f;
        [SerializeField] private float controllerRadius = 0.25f;
        [SerializeField] private float skinWidth = 0.03f;
        [SerializeField] private float stepOffset = 0.46f;
        [SerializeField] private float slopeLimit = 45.0f;
        [SerializeField] private float groundProbeDistance = 0.14f;
        [SerializeField] private float groundedStickVelocity = -3.0f;
        [SerializeField] private float stairDownSnapDistance = 0.50f;
        [SerializeField] private float visualStepSmoothSpeed = 14.0f;
        [SerializeField] private bool toggleCrouch = false;
        [SerializeField] private float standingCameraTargetHeight = 1.15f;
        [SerializeField] private float crouchCameraTargetHeight = 0.74f;

        [Header("Tier 2: Agile Low-Hop / Quick Step-Up (0.46 - 1.05 UU)")]
        [SerializeField] private float lowHopMinHeight = 0.46f;
        [SerializeField] private float lowHopMaxHeight = 1.05f;
        [SerializeField] private float lowHopDuration = 0.30f;
        [SerializeField] private float lowHopArcClearance = 0.24f;

        [Header("Tier 3: Silky-Smooth Ledge Climb (1.10 - 2.60 UU)")]
        [SerializeField] private float ledgeGroundMinHeight = 1.06f;
        [SerializeField] private float ledgeAirMinHeight = 0.70f;
        [SerializeField] private float ledgeMaxReachHeight = 1.92f;
        [SerializeField] private float ledgeWallCheckDistance = 0.66f;
        [SerializeField] private float ledgeTopCheckForwardOffset = 0.34f;
        [SerializeField] private float ledgeMinSurfaceNormalY = 0.80f;
        [SerializeField] private float ledgeApproachDuration = 0.08f;
        [SerializeField] private float ledgeClimbDuration = 0.80f;
        [SerializeField] private float ledgeStandForwardInset = 0.38f;
        [SerializeField] private float ledgeStandClearanceRadius = 0.23f;
        [SerializeField] private float ledgeClimbStandoff = 0.22f;
        [SerializeField] private float ledgeHandEdgeInset = 0.025f;
        [SerializeField] private float ledgeHandSurfaceOffset = 0.032f;
        [SerializeField] private float ledgeFootWallOffset = 0.055f;
        [SerializeField] private float ledgeFootTopOffset = 0.055f;

        [Header("Box Push (Calibrated to Anim_Push Stride & Reach)")]
        [SerializeField] private float pushSpeed = 0.65f;
        [SerializeField] private float pushGraceDuration = 0.14f;
        [SerializeField] private float pushYawAlignSpeed = 14.0f;
        [SerializeField] private float pushProbeDistance = 0.64f;
        [SerializeField] private float pushStandoffDistance = 0.505f;
        [SerializeField] private float pushBraceInDuration = 0.16f;
        [SerializeField] private float pushDriveRampDuration = 0.10f;
        [SerializeField] private float pushPalmSurfaceOffset = 0.042f;

        [Header("Camera Look & Intimate Shoulder Framing (Cinemachine 3 — Live Tunable)")]
        [SerializeField] private float mouseLookSensitivityX = 0.34f;
        [SerializeField] private float mouseLookSensitivityY = 0.24f;
        [SerializeField] private float gamepadLookSpeedX = 185.0f;
        [SerializeField] private float gamepadLookSpeedY = 125.0f;
        [SerializeField] private bool invertLookY = false;
        [SerializeField] private float cameraBaseRadius = 3.85f;
        [SerializeField] private float cameraRunRadiusBoost = 0.30f;
        [SerializeField] private float cameraBaseFov = 52.0f;
        [SerializeField] private float cameraRunFovBoost = 2.0f;
        [SerializeField] private float cameraBreathSmoothSpeed = 4.5f;
        [SerializeField] private float cameraShoulderOffsetX = 0.0f;

        [Header("Doll Soul Pack (Blink & Bored Idles)")]
        [SerializeField] private float blinkMinInterval = 3.0f;
        [SerializeField] private float blinkMaxInterval = 6.0f;
        [SerializeField] private float blinkDuration = 0.12f;
        [SerializeField] private float doubleBlinkChance = 0.25f;
        [SerializeField] private float boredIdleMinWait = 6.0f;
        [SerializeField] private float boredIdleMaxWait = 9.5f;

        public float WalkSpeed => walkSpeed;
        public float RunSpeed => runSpeed;
        public float CrouchSpeed => crouchSpeed;
        public float GroundAcceleration => groundAcceleration;
        public float GroundDeceleration => groundDeceleration;
        public float AirAcceleration => airAcceleration;
        public float AirDrag => airDrag;

        public float BrakeEntrySpeedThreshold => brakeEntrySpeedThreshold;
        public float BrakeDeceleration => brakeDeceleration;
        public float BrakeDuration => brakeDuration;
        public float GroundTurnSmoothTime => groundTurnSmoothTime;
        public float AirTurnSmoothTime => airTurnSmoothTime;

        public float JumpHeight => jumpHeight;
        public float Gravity => gravity;
        public float FallGravityMultiplier => fallGravityMultiplier;
        public float JumpCutMultiplier => jumpCutMultiplier;
        public float MaxFallSpeed => maxFallSpeed;
        public float CoyoteTime => coyoteTime;
        public float JumpBufferTime => jumpBufferTime;
        public float LandSettleDuration => landSettleDuration;
        public float LandImpactMinSpeed => landImpactMinSpeed;
        public float FallGraceDuration => fallGraceDuration;
        public float FallMinVerticalVelocity => fallMinVerticalVelocity;
        public float FallMinGroundClearance => fallMinGroundClearance;

        public float ControllerHeight => controllerHeight;
        public float CrouchHeight => crouchHeight;
        public float CrouchStepOffset => crouchStepOffset;
        public float ControllerRadius => controllerRadius;
        public float SkinWidth => skinWidth;
        public float StepOffset => stepOffset;
        public float SlopeLimit => slopeLimit;
        public float GroundProbeDistance => groundProbeDistance;
        public float GroundedStickVelocity => groundedStickVelocity;
        public float StairDownSnapDistance => stairDownSnapDistance;
        public float VisualStepSmoothSpeed => visualStepSmoothSpeed;
        public bool ToggleCrouch => toggleCrouch;
        public float StandingCameraTargetHeight => standingCameraTargetHeight;
        public float CrouchCameraTargetHeight => crouchCameraTargetHeight;

        public float LowHopMinHeight => lowHopMinHeight;
        public float LowHopMaxHeight => lowHopMaxHeight;
        public float LowHopDuration => lowHopDuration;
        public float LowHopArcClearance => lowHopArcClearance;

        public float LedgeGroundMinHeight => ledgeGroundMinHeight;
        public float LedgeAirMinHeight => ledgeAirMinHeight;
        public float LedgeMaxReachHeight => ledgeMaxReachHeight;
        public float LedgeWallCheckDistance => ledgeWallCheckDistance;
        public float LedgeTopCheckForwardOffset => ledgeTopCheckForwardOffset;
        public float LedgeMinSurfaceNormalY => ledgeMinSurfaceNormalY;
        public float LedgeApproachDuration => ledgeApproachDuration;
        public float LedgeClimbDuration => ledgeClimbDuration;
        public float LedgeStandForwardInset => ledgeStandForwardInset;
        public float LedgeStandClearanceRadius => ledgeStandClearanceRadius;
        public float LedgeClimbStandoff => ledgeClimbStandoff;
        public float LedgeHandEdgeInset => ledgeHandEdgeInset;
        public float LedgeHandSurfaceOffset => ledgeHandSurfaceOffset;
        public float LedgeFootWallOffset => ledgeFootWallOffset;
        public float LedgeFootTopOffset => ledgeFootTopOffset;

        public float PushSpeed => pushSpeed;
        public float PushGraceDuration => pushGraceDuration;
        public float PushYawAlignSpeed => pushYawAlignSpeed;
        public float PushProbeDistance => pushProbeDistance;
        public float PushStandoffDistance => pushStandoffDistance;
        public float PushBraceInDuration => pushBraceInDuration;
        public float PushDriveRampDuration => pushDriveRampDuration;
        public float PushPalmSurfaceOffset => pushPalmSurfaceOffset;

        public float MouseLookSensitivityX => mouseLookSensitivityX;
        public float MouseLookSensitivityY => mouseLookSensitivityY;
        public float GamepadLookSpeedX => gamepadLookSpeedX;
        public float GamepadLookSpeedY => gamepadLookSpeedY;
        public bool InvertLookY => invertLookY;
        public float CameraBaseRadius => cameraBaseRadius;
        public float CameraRunRadiusBoost => cameraRunRadiusBoost;
        public float CameraBaseFov => cameraBaseFov;
        public float CameraRunFovBoost => cameraRunFovBoost;
        public float CameraBreathSmoothSpeed => cameraBreathSmoothSpeed;
        public float CameraShoulderOffsetX => cameraShoulderOffsetX;

        public float BlinkMinInterval => blinkMinInterval;
        public float BlinkMaxInterval => blinkMaxInterval;
        public float BlinkDuration => blinkDuration;
        public float DoubleBlinkChance => doubleBlinkChance;
        public float BoredIdleMinWait => boredIdleMinWait;
        public float BoredIdleMaxWait => boredIdleMaxWait;
    }
}
