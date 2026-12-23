using UnityEngine;

namespace BedroomDoll.Player
{
    /// <summary>
    /// Tunable locomotion, jump, grounding, and crouch settings for the 10x-scale cloth doll (~1.4 units tall).
    /// </summary>
    [CreateAssetMenu(
        fileName = "DollMovementConfig",
        menuName = "Bedroom Doll/Player/Doll Movement Config")]
    public sealed class DollMovementConfig : ScriptableObject
    {
        [Header("Planar Movement (10x Scale)")]
        [Min(0.1f)] public float WalkSpeed = 4.5f;
        [Min(0.1f)] public float SprintSpeed = 7.0f;
        [Min(0.1f)] public float CrouchSpeed = 2.2f;
        [Min(1f)] public float GroundAcceleration = 35f;
        [Min(1f)] public float GroundDeceleration = 40f;
        [Min(0f)] public float AirAcceleration = 16f;
        [Min(0f)] public float AirDeceleration = 6f;
        [Tooltip("Light exponential air drag when airborne planar speed exceeds walk/sprint speed (e.g., post-swing launch).")]
        [Min(0f)] public float AirMomentumDrag = 0.35f;
        [Tooltip("Lateral steering acceleration while carrying overspeed airborne momentum.")]
        [Min(0f)] public float AirOverspeedSteerAcceleration = 12f;
        [Tooltip("Deliberate braking deceleration when pulling opposite to overspeed airborne momentum.")]
        [Min(0f)] public float AirOverspeedBrakeDeceleration = 14f;
        [Min(60f)] public float RotationSpeedDegrees = 720f;

        [Header("Jump & Gravity")]
        [Tooltip("Target jump apex height in Unity units (default 2.3 clears 2.1u greybox blocks).")]
        [Min(0.1f)] public float JumpHeight = 2.3f;
        [Tooltip("Downward acceleration applied while ascending (negative value).")]
        public float Gravity = -28f;
        [Tooltip("Extra gravity multiplier while falling for snappy platforming feel.")]
        [Min(1f)] public float FallGravityMultiplier = 1.35f;
        [Tooltip("Velocity multiplier when Jump is released early while rising (1 = full jump height on tap).")]
        [Range(0.2f, 1f)] public float JumpCutMultiplier = 1f;
        [Min(1f)] public float MaxFallSpeed = 32f;
        [Tooltip("Grace time after leaving a ledge where Jump still triggers.")]
        [Min(0f)] public float CoyoteTime = 0.12f;
        [Tooltip("Grace time before landing where an early Jump press is buffered.")]
        [Min(0f)] public float JumpBufferTime = 0.12f;
        [Tooltip("Brief lockout after jump takeoff so ground checks do not immediately re-snap to grounded.")]
        [Min(0f)] public float JumpGroundLockout = 0.1f;

        [Header("Grounding")]
        [Tooltip("Small downward velocity kept while grounded to stay planted on slopes and step-downs.")]
        public float GroundedStickVelocity = -2f;
        [Tooltip("How far below the capsule feet the ground sphere check extends (must exceed CharacterController skinWidth).")]
        [Min(0.01f)] public float GroundCheckDistance = 0.08f;
        [Tooltip("Fraction of CharacterController radius used for the foot sphere check.")]
        [Range(0.5f, 0.98f)] public float GroundCheckRadiusScale = 0.85f;
        public LayerMask GroundMask = ~0;

        [Header("Posture & Crouch")]
        [Min(0.5f)] public float StandingHeight = 1.4f;
        [Min(0.4f)] public float CrouchedHeight = 0.85f;
        [Min(0.1f)] public float ControllerRadius = 0.32f;
        [Min(0.01f)] public float SkinWidth = 0.04f;
        [Min(0f)] public float StepOffset = 0.35f;
        [Range(10f, 75f)] public float SlopeLimit = 45f;
        [Min(1f)] public float CrouchTransitionSpeed = 14f;
        [Tooltip("Local Y position of CameraTarget when standing.")]
        [Min(0.1f)] public float StandingCameraTargetHeight = 1.15f;
        [Tooltip("Local Y position of CameraTarget when crouched.")]
        [Min(0.1f)] public float CrouchedCameraTargetHeight = 0.68f;
        [Tooltip("Layer mask checked overhead before allowing uncrouch.")]
        public LayerMask CeilingCheckMask = ~0;

        private void OnValidate()
        {
            if (Gravity > -1f)
            {
                Gravity = -1f;
            }

            if (GroundedStickVelocity > -0.1f)
            {
                GroundedStickVelocity = -0.1f;
            }

            float minCapsuleHeight = ControllerRadius * 2f;
            StandingHeight = Mathf.Max(StandingHeight, minCapsuleHeight);
            CrouchedHeight = Mathf.Clamp(CrouchedHeight, minCapsuleHeight, StandingHeight);

            float maxValidStepOffset = Mathf.Max(0f, CrouchedHeight - SkinWidth);
            StepOffset = Mathf.Clamp(StepOffset, 0f, maxValidStepOffset);

            GroundCheckDistance = Mathf.Max(GroundCheckDistance, SkinWidth + 0.02f);
            SprintSpeed = Mathf.Max(SprintSpeed, WalkSpeed);
            CrouchSpeed = Mathf.Min(CrouchSpeed, WalkSpeed);
        }
    }
}
