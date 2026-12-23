using UnityEngine;

namespace BedroomDoll.AI
{
    /// <summary>
    /// Tunable 10x-scale AI parameters for the light-averse shadow entity.
    /// Baseline comparison against DollMovementConfig:
    /// Doll Crouch = 2.2, Walk = 4.5, Sprint = 7.0 u/s.
    /// </summary>
    [CreateAssetMenu(
        fileName = "EntityAIConfig",
        menuName = "Bedroom Doll/AI/Entity AI Config")]
    public sealed class EntityAIConfig : ScriptableObject
    {
        [Header("NavMesh Agent Dimensions (10x Scale)")]
        [Tooltip("Runtime NavMeshAgent cylinder height (~2.8u towers over the 1.4u doll and stays out of the 1.05u tunnel).")]
        [Min(0.5f)] public float AgentHeight = 2.8f;
        [Min(0.15f)] public float AgentRadius = 0.55f;
        [Min(30f)] public float AngularSpeed = 300f;
        [Min(1f)] public float Acceleration = 14f;
        [Min(0.05f)] public float StoppingDistance = 0.35f;

        [Header("Movement Speeds (10x Scale)")]
        [Min(0.1f)] public float PatrolSpeed = 2.6f;
        [Min(0.1f)] public float InvestigateSpeed = 3.8f;
        [Min(0.1f)] public float ChaseSpeed = 5.6f;
        [Min(0.1f)] public float RetreatSpeed = 7.2f;

        [Header("Patrol & Investigate")]
        [Tooltip("When true, patrols ping-pong along waypoints (0..N-1..0) to avoid shortcutting across lit zones.")]
        public bool PatrolPingPong = true;
        [Min(0f)] public float PatrolWaitTime = 0.75f;
        [Min(0.2f)] public float WaypointArriveDistance = 0.75f;
        [Min(0.5f)] public float InvestigateDuration = 3.5f;
        [Tooltip("Half-angle in degrees swept left/right while scanning at an investigation point.")]
        [Range(0f, 120f)] public float InvestigateScanHalfAngle = 55f;
        [Min(0.1f)] public float InvestigateScanSpeed = 1.6f;

        [Header("Vision & Verticality")]
        [Min(0.2f)] public float EyeHeight = 2.2f;
        [Min(0.1f)] public float PlayerStandingTargetHeight = 0.95f;
        [Min(0.1f)] public float PlayerCrouchedTargetHeight = 0.45f;
        [Min(1f)] public float SightRange = 16.0f;
        [Range(0.2f, 1f)] public float CrouchSightMultiplier = 0.55f;
        [Range(20f, 180f)] public float SightConeAngle = 100f;
        [Tooltip("Close-proximity 360-degree awareness radius (halved while doll is crouched; still requires LOS & shadow).")]
        [Min(0f)] public float CloseSenseRadius = 2.2f;
        [Min(0.2f)] public float LoseSightGraceTime = 3.0f;
        [Min(0.5f)] public float UnreachableGiveUpTime = 3.5f;
        [Min(0.2f)] public float UnreachableReacquireCooldown = 2.0f;
        public LayerMask VisionObstructionMask = ~0;

        [Header("Hearing (NoiseSystem)")]
        [Tooltip("Multiplier applied to NoiseEvent.Radius when checking if the entity hears a noise.")]
        [Min(0.1f)] public float HearingRangeMultiplier = 1.25f;
        [Min(1f)] public float MaxHearingDistance = 24.0f;
        [Min(0f)] public float MinHearingIntensity = 2.5f;

        [Header("Child Sleep Agitation Scaling")]
        [Tooltip("Speed multiplier for Investigate and Chase when ChildSleepSystem is at 100% agitation.")]
        [Range(1f, 1.5f)] public float MaxAgitationSpeedMultiplier = 1.12f;
        [Tooltip("Sight range multiplier when ChildSleepSystem is at 100% agitation.")]
        [Range(1f, 1.5f)] public float MaxAgitationSightMultiplier = 1.15f;
        [Tooltip("Hearing range multiplier when ChildSleepSystem is at 100% agitation.")]
        [Range(1f, 1.5f)] public float MaxAgitationHearingMultiplier = 1.20f;
        [Tooltip("Temporary extra speed multiplier while ChildWokeUp boost is active (kept under doll sprint 7.0 u/s).")]
        [Range(1f, 1.35f)] public float WakeSpeedBonusMultiplier = 1.08f;
        [Tooltip("Hard ceiling on chase speed so player sprint / light / tunnel escapes stay viable.")]
        [Min(1f)] public float MaxChaseSpeedCap = 6.75f;
        [Tooltip("Additional full sight-cone angle degrees granted while ChildWokeUp boost is active.")]
        [Range(0f, 60f)] public float WakeSightConeBonus = 20f;
        [Range(1f, 1.5f)] public float WakeSightRangeMultiplier = 1.15f;
        [Min(1f)] public float WakeBoostDuration = 12.0f;

        [Header("Light Repulsion (LightZoneRegistry)")]
        [Min(0.1f)] public float LightProbeHeight = 1.4f;
        [Min(0.1f)] public float PlayerLightProbeHeight = 0.7f;
        [Tooltip("Extra radius outside a lit ILightZone that immediately triggers LightRecoil if the entity enters it.")]
        [Min(0f)] public float LightRecoilTriggerMargin = 0.6f;
        [Tooltip("Buffer distance kept outside a lit ILightZone perimeter when stalking or avoiding light.")]
        [Min(0.2f)] public float LightPerimeterBuffer = 1.6f;
        [Tooltip("Extra distance beyond light radius targeted when fleeing during LightRecoil.")]
        [Min(1f)] public float LightRetreatExtraDistance = 5.5f;
        [Min(0.5f)] public float LightRecoilMinDuration = 2.2f;
        [Min(0.5f)] public float LightRecoilMaxDuration = 4.5f;
        [Tooltip("Seconds spent prowling outside a lit zone while the player shelters in light before returning to Patrol.")]
        [Min(0.5f)] public float LightStandoffDuration = 3.5f;
        [Tooltip("Lookahead distance along current steering direction used to detect and detour around lit pools.")]
        [Min(0.5f)] public float LightLookaheadDistance = 1.8f;

        [Header("Catch & Navigation Sampling")]
        [Min(0.3f)] public float CatchDistance = 1.35f;
        [Min(0.5f)] public float CatchVerticalTolerance = 2.0f;
        [Min(0.05f)] public float ChaseRepathInterval = 0.15f;
        [Min(0.5f)] public float NavSampleRadius = 3.5f;

        private void OnValidate()
        {
            AgentHeight = Mathf.Max(0.5f, AgentHeight);
            AgentRadius = Mathf.Max(0.15f, AgentRadius);
            InvestigateSpeed = Mathf.Max(PatrolSpeed, InvestigateSpeed);
            ChaseSpeed = Mathf.Max(InvestigateSpeed, ChaseSpeed);
            MaxChaseSpeedCap = Mathf.Max(ChaseSpeed, MaxChaseSpeedCap);
            LightRecoilMaxDuration = Mathf.Max(LightRecoilMinDuration, LightRecoilMaxDuration);
            LightPerimeterBuffer = Mathf.Max(LightRecoilTriggerMargin + 0.4f, LightPerimeterBuffer);
            PlayerCrouchedTargetHeight = Mathf.Min(PlayerCrouchedTargetHeight, PlayerStandingTargetHeight);
        }
    }
}
