using UnityEngine;

namespace BedroomDoll.Player
{
    /// <summary>
    /// Tunable kinematic pendulum, targeting, floor-skim, and vault-release settings
    /// for 10x-scale cloth-doll thread swinging.
    /// </summary>
    [CreateAssetMenu(
        fileName = "DollSwingConfig",
        menuName = "Bedroom Doll/Player/Doll Swing Config")]
    public sealed class DollSwingConfig : ScriptableObject
    {
        [Header("Targeting (10x Scale)")]
        [Min(0.5f)] public float MinRange = 2.5f;
        [Min(1f)] public float MaxRange = 16.5f;
        [Tooltip("Anchor must sit at least this high above the doll capsule center to prevent floor-drag latches.")]
        public float MinAnchorHeightAboveCenter = 1.0f;
        [Tooltip("Half-angle in degrees of the camera-forward soft aim-assist cone.")]
        [Range(5f, 80f)] public float AimAssistConeAngle = 38f;
        [Tooltip("Blend between distance preference (0) and camera-center aim alignment (1).")]
        [Range(0f, 1f)] public float AimAlignmentWeight = 0.7f;
        [Tooltip("Preferred comfortable grapple distance inside [MinRange, MaxRange].")]
        [Min(1f)] public float IdealRange = 9.0f;
        [Tooltip("Small score bonus keeping the currently targeted anchor stable against flicker.")]
        [Range(0f, 0.25f)] public float TargetHysteresisBonus = 0.08f;
        [Tooltip("Endpoint margin subtracted from LOS raycasts so surfaces directly behind an anchor do not self-occlude.")]
        [Min(0f)] public float LineOfSightEndpointMargin = 0.15f;
        public LayerMask LineOfSightMask = ~0;

        [Header("Pendulum Physics")]
        [Tooltip("Downward gravitational acceleration applied while swinging (negative value).")]
        public float SwingGravity = -28f;
        [Tooltip("Directional pump acceleration applied tangent to the rope sphere from WASD input.")]
        [Min(0f)] public float SwingPumpAcceleration = 13f;
        [Tooltip("Light exponential air damping applied while swinging.")]
        [Min(0f)] public float SwingAirDrag = 0.08f;
        [Tooltip("Maximum speed allowed while attached to a thread.")]
        [Min(1f)] public float MaxSwingSpeed = 19f;
        [Tooltip("Minimum rope length allowed during floor-skim reel-in.")]
        [Min(0.5f)] public float MinRopeLength = 2.2f;
        [Tooltip("Exponential positional pullback rate folded into displacement (never velocity) to prevent snapping.")]
        [Min(1f)] public float RopePullbackRate = 22f;
        [Tooltip("Upper speed cap for positional pullback displacement.")]
        [Min(1f)] public float MaxPullbackSpeed = 14f;
        [Min(60f)] public float SwingRotationSpeedDegrees = 480f;

        [Header("Wall & Ceiling Deflection")]
        [Tooltip("Contact normals with Y <= this threshold are treated as walls or ceilings for velocity sliding.")]
        [Range(0.2f, 0.9f)] public float FloorNormalMinY = 0.65f;
        [Tooltip("Gentle tangential damping applied while sliding along a wall or ceiling mid-swing.")]
        [Min(0f)] public float WallSlideDamping = 2.0f;

        [Header("Bedroom Floor-Skim Assist")]
        [Tooltip("Target clearance maintained below the doll's feet while swinging near the floor.")]
        [Min(0.1f)] public float FloorSkimClearance = 1.15f;
        [Tooltip("Reel-in speed (units/sec) when approaching ground clearance so low swings glide cleanly over the floor.")]
        [Min(0.5f)] public float FloorSkimReelSpeed = 8.0f;
        [Tooltip("Downward velocity damping applied while feet are inside the floor-skim clearance zone.")]
        [Min(0f)] public float FloorSkimDownwardDamping = 10.0f;
        [Tooltip("Subtle upward lift applied when latching while grounded so feet unstick cleanly from the floor.")]
        [Min(0f)] public float GroundedLatchUpwardBoost = 3.0f;
        public LayerMask FloorSkimMask = ~0;

        [Header("Release, Vault & Timing")]
        [Tooltip("Grace window allowing a fresh RMB press slightly before range/cooldown is ready.")]
        [Min(0f)] public float GrabBufferTime = 0.10f;
        [Tooltip("Short cooldown after any swing release to prevent re-grab spam.")]
        [Min(0f)] public float SwingCooldown = 0.15f;
        [Tooltip("Forward planar speed boost added when pressing Space (Jump) mid-swing.")]
        [Min(0f)] public float VaultForwardBoost = 2.5f;
        [Tooltip("Upward speed boost added when pressing Space (Jump) mid-swing.")]
        [Min(0f)] public float VaultUpwardBoost = 5.5f;
        [Tooltip("Minimum upward velocity guaranteed on a mid-swing Space vault.")]
        [Min(1f)] public float MinVaultVerticalSpeed = 10.5f;
        [Tooltip("Maximum upward velocity cap on a mid-swing Space vault.")]
        [Min(1f)] public float MaxVaultVerticalSpeed = 15.0f;
        [Tooltip("Maximum planar launch speed after a swing release or vault.")]
        [Min(1f)] public float MaxLaunchPlanarSpeed = 20.0f;

        [Header("Thread Visual")]
        [Tooltip("Duration in seconds for the newly latched thread curve to settle taut.")]
        [Min(0.01f)] public float LatchSettleDuration = 0.14f;
        [Tooltip("Initial mid-thread whip/curve amplitude when latching.")]
        [Min(0f)] public float LatchInitialCurveAmplitude = 0.45f;
        [Tooltip("Visual sag scale applied whenever the rope is physically slack.")]
        [Min(0f)] public float SlackSagScale = 0.35f;

        private void OnValidate()
        {
            if (SwingGravity > -1f)
            {
                SwingGravity = -1f;
            }

            MaxRange = Mathf.Max(MaxRange, MinRange + 0.5f);
            MinRopeLength = Mathf.Clamp(MinRopeLength, 0.5f, MaxRange);
            IdealRange = Mathf.Clamp(IdealRange, MinRange, MaxRange);
            MaxVaultVerticalSpeed = Mathf.Max(MaxVaultVerticalSpeed, MinVaultVerticalSpeed);
            MaxLaunchPlanarSpeed = Mathf.Max(MaxLaunchPlanarSpeed, MaxSwingSpeed);
        }
    }
}
