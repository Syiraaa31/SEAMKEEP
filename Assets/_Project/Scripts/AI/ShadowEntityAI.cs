using System;
using System.Collections.Generic;
using BedroomDoll.Player;
using BedroomDoll.Systems;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace BedroomDoll.AI
{
    public enum EntityAIState
    {
        Patrol,
        Investigate,
        Chase,
        LightRecoil,
        Caught
    }

    /// <summary>
    /// Stealth-and-light-reactive bedroom threat driven by NavMeshAgent.
    /// Reacts to NoiseSystem impulses, ChildSleepSystem agitation/wake events, crouch-aware vision,
    /// unreachable high ground, and retreats from lit ILightZone pools via LightZoneRegistry.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class ShadowEntityAI : MonoBehaviour
    {
        private const int RaycastBufferSize = 16;
        private static readonly float[] s_RetreatFanAngles =
        {
            0f, 30f, -30f, 60f, -60f, 95f, -95f, 130f, -130f, 180f
        };

        [Header("Configuration & Scene References")]
        [SerializeField] private EntityAIConfig config;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private DollMotor playerMotor;
        [SerializeField] private ChildSleepSystem sleepSystem;
        [SerializeField] private Transform[] patrolPoints = Array.Empty<Transform>();

        [Header("Optional World-Space State Visuals")]
        [SerializeField] private Renderer[] stateTintRenderers = Array.Empty<Renderer>();
        [SerializeField] private Material patrolMaterial;
        [SerializeField] private Material investigateMaterial;
        [SerializeField] private Material chaseMaterial;
        [SerializeField] private Material lightRecoilMaterial;
        [SerializeField] private Material caughtMaterial;

        private readonly RaycastHit[] m_RaycastBuffer = new RaycastHit[RaycastBufferSize];
        private readonly Vector3[] m_PathCornersBuffer = new Vector3[16];
        private NavMeshPath m_ValidationPath;

        private NavMeshAgent m_Agent;
        private EntityAIState m_State = EntityAIState.Patrol;
        private EntityAIState m_LastAppliedVisualState = (EntityAIState)(-1);

        private Vector3 m_EntitySpawnPosition;
        private Quaternion m_EntitySpawnRotation;
        private Vector3 m_PlayerSpawnPosition;
        private Quaternion m_PlayerSpawnRotation;
        private bool m_HasCapturedSpawns;

        private int m_PatrolIndex;
        private int m_PatrolDirection = 1;
        private float m_PatrolWaitTimer;

        private Vector3 m_InvestigateTarget;
        private bool m_ReachedInvestigatePoint;
        private float m_InvestigateTimer;
        private Quaternion m_InvestigateBaseRotation;

        private Vector3 m_LastKnownPlayerPosition;
        private float m_LoseSightTimer;
        private float m_NextChaseRepathTime;
        private float m_UnreachableTimer;
        private float m_UnreachableReacquireTimer;
        private float m_LightStandoffTimer;
        private float m_LightDisengageCooldown;
        private float m_StandoffOrbitSign = 1f;

        private float m_RecoilTimer;
        private float m_WakeBoostTimer;
        private float m_DetourCooldown;
        private bool m_IsDetouringLight;

        public EntityAIState CurrentState => m_State;
        public bool IsWakeBoostActive => m_WakeBoostTimer > 0f || (sleepSystem != null && sleepSystem.IsAwake);
        public float DistanceToPlayer => playerTransform != null
            ? Vector3.Distance(transform.position, playerTransform.position)
            : float.PositiveInfinity;

        public event Action<EntityAIState, EntityAIState> StateChanged;
        public event Action PlayerCaught;
        public event Action EncounterReset;

        private void Awake()
        {
            m_Agent = GetComponent<NavMeshAgent>();
            m_ValidationPath = new NavMeshPath();
            ResolveReferences();
            ApplyAgentConfig();
        }

        private void OnEnable()
        {
            ResolveReferences();
            NoiseSystem.NoiseEmitted += HandleNoiseEmitted;

            if (sleepSystem != null)
            {
                sleepSystem.ChildWokeUp += HandleChildWokeUp;
                sleepSystem.ChildCalmedDown += HandleChildCalmedDown;
            }
        }

        private void OnDisable()
        {
            NoiseSystem.NoiseEmitted -= HandleNoiseEmitted;

            if (sleepSystem != null)
            {
                sleepSystem.ChildWokeUp -= HandleChildWokeUp;
                sleepSystem.ChildCalmedDown -= HandleChildCalmedDown;
            }

            if (m_State == EntityAIState.Caught && playerMotor != null)
            {
                playerMotor.SetEncounterFrozen(false);
            }
        }

        private void Start()
        {
            CaptureInitialSpawns();
            ApplyAgentConfig();
            EnterState(EntityAIState.Patrol, forceVisualRefresh: true);
        }

        private void Update()
        {
            if (config == null || m_Agent == null)
            {
                return;
            }

            if (m_State == EntityAIState.Caught)
            {
                TickCaught();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            TickTimers(dt);

            if (!m_Agent.enabled || !m_Agent.isOnNavMesh)
            {
                return;
            }

            // Light repulsion always takes top priority, even while chasing or wake-boosted.
            if (m_State != EntityAIState.LightRecoil && IsEntityExposedToLight(out ILightZone exposureLight))
            {
                EnterLightRecoil(exposureLight);
            }

            switch (m_State)
            {
                case EntityAIState.Patrol:
                    TickPatrol(dt);
                    break;
                case EntityAIState.Investigate:
                    TickInvestigate(dt);
                    break;
                case EntityAIState.Chase:
                    TickChase(dt);
                    break;
                case EntityAIState.LightRecoil:
                    TickLightRecoil(dt);
                    break;
            }
        }

        /// <summary>
        /// Resets the encounter back to initial spawn poses, clears sleep agitation,
        /// unfreezes DollMotor, and returns the entity to Patrol.
        /// </summary>
        public void ResetEncounter()
        {
            if (!m_HasCapturedSpawns)
            {
                CaptureInitialSpawns();
            }

            m_PatrolIndex = 0;
            m_PatrolDirection = 1;
            m_PatrolWaitTimer = 0f;
            m_ReachedInvestigatePoint = false;
            m_InvestigateTimer = 0f;
            m_LoseSightTimer = 0f;
            m_NextChaseRepathTime = 0f;
            m_UnreachableTimer = 0f;
            m_UnreachableReacquireTimer = 0f;
            m_LightStandoffTimer = 0f;
            m_LightDisengageCooldown = 0f;
            m_RecoilTimer = 0f;
            m_WakeBoostTimer = 0f;
            m_DetourCooldown = 0f;
            m_IsDetouringLight = false;

            if (m_Agent != null && m_Agent.enabled)
            {
                m_Agent.isStopped = false;
                m_Agent.ResetPath();
                m_Agent.velocity = Vector3.zero;
                m_Agent.Warp(m_EntitySpawnPosition);
                transform.rotation = m_EntitySpawnRotation;
            }
            else
            {
                transform.SetPositionAndRotation(m_EntitySpawnPosition, m_EntitySpawnRotation);
            }

            if (playerMotor != null)
            {
                playerMotor.SetEncounterFrozen(false);
                playerMotor.ResetToPose(m_PlayerSpawnPosition, m_PlayerSpawnRotation);
            }
            else if (playerTransform != null)
            {
                playerTransform.SetPositionAndRotation(m_PlayerSpawnPosition, m_PlayerSpawnRotation);
            }

            if (sleepSystem != null)
            {
                sleepSystem.ResetSleepState();
            }

            EnterState(EntityAIState.Patrol, forceVisualRefresh: true);
            EncounterReset?.Invoke();
        }

        private void CaptureInitialSpawns()
        {
            if (m_HasCapturedSpawns)
            {
                return;
            }

            m_EntitySpawnPosition = transform.position;
            m_EntitySpawnRotation = transform.rotation;

            if (playerTransform != null)
            {
                m_PlayerSpawnPosition = playerTransform.position;
                m_PlayerSpawnRotation = playerTransform.rotation;
            }

            m_HasCapturedSpawns = true;
        }

        private void ResolveReferences()
        {
            if (playerMotor == null)
            {
                playerMotor = FindFirstObjectByType<DollMotor>();
            }

            if (playerTransform == null)
            {
                if (playerMotor != null)
                {
                    playerTransform = playerMotor.transform;
                }
                else
                {
                    GameObject playerGo = GameObject.FindWithTag("Player");
                    if (playerGo != null)
                    {
                        playerTransform = playerGo.transform;
                    }
                }
            }

            if (sleepSystem == null)
            {
                sleepSystem = FindFirstObjectByType<ChildSleepSystem>();
            }
        }

        private void ApplyAgentConfig()
        {
            if (m_Agent == null || config == null)
            {
                return;
            }

            m_Agent.height = config.AgentHeight;
            m_Agent.radius = config.AgentRadius;
            m_Agent.angularSpeed = config.AngularSpeed;
            m_Agent.acceleration = config.Acceleration;
            m_Agent.stoppingDistance = config.StoppingDistance;
            m_Agent.autoRepath = true;
        }

        private void TickTimers(float dt)
        {
            if (m_WakeBoostTimer > 0f)
            {
                m_WakeBoostTimer = Mathf.Max(0f, m_WakeBoostTimer - dt);
            }

            if (m_UnreachableReacquireTimer > 0f)
            {
                m_UnreachableReacquireTimer = Mathf.Max(0f, m_UnreachableReacquireTimer - dt);
            }

            if (m_LightDisengageCooldown > 0f)
            {
                m_LightDisengageCooldown = Mathf.Max(0f, m_LightDisengageCooldown - dt);
            }

            if (m_DetourCooldown > 0f)
            {
                m_DetourCooldown = Mathf.Max(0f, m_DetourCooldown - dt);
            }
        }

        private void EnterState(EntityAIState nextState, bool forceVisualRefresh = false)
        {
            EntityAIState previous = m_State;
            m_State = nextState;
            m_IsDetouringLight = false;

            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                switch (nextState)
                {
                    case EntityAIState.Patrol:
                        m_Agent.isStopped = false;
                        m_Agent.autoBraking = config.PatrolWaitTime > 0.01f;
                        m_Agent.stoppingDistance = config.StoppingDistance;
                        m_Agent.speed = config.PatrolSpeed;
                        m_PatrolWaitTimer = 0f;
                        MoveToCurrentPatrolPoint();
                        break;

                    case EntityAIState.Investigate:
                        m_Agent.isStopped = false;
                        m_Agent.autoBraking = true;
                        m_Agent.stoppingDistance = config.StoppingDistance;
                        m_Agent.speed = GetEffectiveInvestigateSpeed();
                        m_ReachedInvestigatePoint = false;
                        m_InvestigateTimer = 0f;
                        m_Agent.SetDestination(m_InvestigateTarget);
                        break;

                    case EntityAIState.Chase:
                        m_Agent.isStopped = false;
                        m_Agent.autoBraking = false;
                        m_Agent.stoppingDistance = Mathf.Min(config.StoppingDistance, 0.25f);
                        m_Agent.speed = GetEffectiveChaseSpeed();
                        m_LoseSightTimer = 0f;
                        m_UnreachableTimer = 0f;
                        m_LightStandoffTimer = 0f;
                        m_NextChaseRepathTime = 0f;
                        m_StandoffOrbitSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                        break;

                    case EntityAIState.LightRecoil:
                        m_Agent.isStopped = false;
                        m_Agent.autoBraking = true;
                        m_Agent.stoppingDistance = config.StoppingDistance;
                        m_Agent.speed = config.RetreatSpeed;
                        m_RecoilTimer = 0f;
                        break;

                    case EntityAIState.Caught:
                        m_Agent.isStopped = true;
                        m_Agent.ResetPath();
                        m_Agent.velocity = Vector3.zero;
                        if (playerMotor != null)
                        {
                            playerMotor.SetEncounterFrozen(true);
                        }
                        break;
                }
            }
            else if (nextState == EntityAIState.Caught && playerMotor != null)
            {
                playerMotor.SetEncounterFrozen(true);
            }

            ApplyStateVisual(nextState, forceVisualRefresh);

            if (previous != nextState)
            {
                StateChanged?.Invoke(previous, nextState);
            }

            if (nextState == EntityAIState.Caught && previous != EntityAIState.Caught)
            {
                PlayerCaught?.Invoke();
            }
        }

        private void TickPatrol(float dt)
        {
            m_Agent.speed = config.PatrolSpeed;

            if (TryDetectPlayerForChase(out bool playerInLight, out ILightZone _))
            {
                if (!playerInLight && m_UnreachableReacquireTimer <= 0f)
                {
                    m_LastKnownPlayerPosition = playerTransform.position;
                    EnterState(EntityAIState.Chase);
                    return;
                }

                if (playerInLight && m_LightDisengageCooldown <= 0f)
                {
                    m_LastKnownPlayerPosition = playerTransform.position;
                    EnterState(EntityAIState.Chase);
                    return;
                }
            }

            if (TrySteerAroundBlockingLight(GetCurrentPatrolTargetPosition()))
            {
                return;
            }

            if (patrolPoints == null || patrolPoints.Length == 0)
            {
                return;
            }

            if (m_Agent.pathPending)
            {
                return;
            }

            bool arrived = !m_Agent.hasPath || m_Agent.remainingDistance <= Mathf.Max(config.WaypointArriveDistance, m_Agent.stoppingDistance + 0.1f);
            if (!arrived)
            {
                return;
            }

            if (m_IsDetouringLight)
            {
                m_IsDetouringLight = false;
                MoveToCurrentPatrolPoint();
                return;
            }

            m_PatrolWaitTimer += dt;
            if (m_PatrolWaitTimer >= config.PatrolWaitTime)
            {
                m_PatrolWaitTimer = 0f;
                AdvancePatrolIndex();
                MoveToCurrentPatrolPoint();
            }
        }

        private void TickInvestigate(float dt)
        {
            m_Agent.speed = GetEffectiveInvestigateSpeed();

            if (TryDetectPlayerForChase(out bool playerInLight, out ILightZone _))
            {
                if ((!playerInLight && m_UnreachableReacquireTimer <= 0f)
                    || (playerInLight && m_LightDisengageCooldown <= 0f))
                {
                    m_LastKnownPlayerPosition = playerTransform.position;
                    EnterState(EntityAIState.Chase);
                    return;
                }
            }

            if (!m_ReachedInvestigatePoint)
            {
                if (TrySteerAroundBlockingLight(m_InvestigateTarget))
                {
                    return;
                }

                if (m_Agent.pathPending)
                {
                    return;
                }

                bool arrived = !m_Agent.hasPath
                    || m_Agent.remainingDistance <= Mathf.Max(config.WaypointArriveDistance, m_Agent.stoppingDistance + 0.15f)
                    || m_Agent.pathStatus == NavMeshPathStatus.PathInvalid;

                if (arrived)
                {
                    if (m_IsDetouringLight)
                    {
                        m_IsDetouringLight = false;
                        m_Agent.SetDestination(m_InvestigateTarget);
                        return;
                    }

                    m_ReachedInvestigatePoint = true;
                    m_InvestigateTimer = 0f;
                    m_InvestigateBaseRotation = transform.rotation;
                    m_Agent.ResetPath();
                }

                return;
            }

            // Sweep gaze smoothly left and right while listening/scanning.
            m_InvestigateTimer += dt;
            if (config.InvestigateScanHalfAngle > 0.5f)
            {
                float yawOffset = Mathf.Sin(m_InvestigateTimer * config.InvestigateScanSpeed) * config.InvestigateScanHalfAngle;
                Quaternion scanRotation = m_InvestigateBaseRotation * Quaternion.Euler(0f, yawOffset, 0f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, scanRotation, config.AngularSpeed * dt);
            }

            if (m_InvestigateTimer >= config.InvestigateDuration)
            {
                EnterState(EntityAIState.Patrol);
            }
        }

        private void TickChase(float dt)
        {
            if (playerTransform == null)
            {
                EnterState(EntityAIState.Patrol);
                return;
            }

            m_Agent.speed = GetEffectiveChaseSpeed();

            bool canSeePlayer = CanSeePlayer(out bool playerInLight, out ILightZone playerLitZone);
            if (canSeePlayer)
            {
                m_LastKnownPlayerPosition = playerTransform.position;
                m_LoseSightTimer = 0f;
            }
            else
            {
                m_LoseSightTimer += dt;
                playerInLight = IsPlayerInLitZone(out playerLitZone);
            }

            // Catch check: horizontal + vertical bounds, player in shadow, unobstructed LOS.
            if (!playerInLight && IsPlayerWithinCatchRange() && HasClearLineOfSightToPlayer())
            {
                FaceWorldPoint(playerTransform.position, dt);
                EnterState(EntityAIState.Caught);
                return;
            }

            // If player is sheltering inside a lit ILightZone, hold/prowl outside the perimeter instead of marching in.
            if (playerInLight && playerLitZone != null)
            {
                TickChaseLightStandoff(playerLitZone, dt);
                return;
            }

            m_LightStandoffTimer = Mathf.Max(0f, m_LightStandoffTimer - dt);

            // Handle broken sight memory.
            if (!canSeePlayer && m_LoseSightTimer >= config.LoseSightGraceTime)
            {
                if (TryResolveShadowedInvestigatePoint(m_LastKnownPlayerPosition, out Vector3 searchPoint))
                {
                    m_InvestigateTarget = searchPoint;
                    EnterState(EntityAIState.Investigate);
                }
                else
                {
                    EnterState(EntityAIState.Patrol);
                }

                return;
            }

            // Periodic repath toward player (or last known spot) with unreachable high-ground handling.
            Vector3 chaseGoal = canSeePlayer ? playerTransform.position : m_LastKnownPlayerPosition;
            if (Time.time >= m_NextChaseRepathTime)
            {
                m_NextChaseRepathTime = Time.time + config.ChaseRepathInterval;
                UpdateChaseDestination(chaseGoal, canSeePlayer, dt);
            }
            else if (m_UnreachableTimer > 0f && canSeePlayer)
            {
                // Keep facing the player on high ground while waiting out the give-up timer.
                FaceWorldPoint(playerTransform.position, dt);
            }

            // Prevent taking a shortcut straight through a lit pool while chasing a shadowed player.
            if (TrySteerAroundBlockingLight(chaseGoal))
            {
                return;
            }

            if (m_UnreachableTimer >= config.UnreachableGiveUpTime)
            {
                m_UnreachableReacquireTimer = config.UnreachableReacquireCooldown;
                EnterState(EntityAIState.Patrol);
                return;
            }

            // If we lost sight and reached the last known position, switch to Investigate scan.
            if (!canSeePlayer
                && !m_Agent.pathPending
                && (!m_Agent.hasPath || m_Agent.remainingDistance <= Mathf.Max(config.WaypointArriveDistance, m_Agent.stoppingDistance + 0.15f)))
            {
                m_InvestigateTarget = transform.position;
                EnterState(EntityAIState.Investigate);
                m_ReachedInvestigatePoint = true;
                m_InvestigateBaseRotation = transform.rotation;
            }
        }

        private void TickChaseLightStandoff(ILightZone playerLitZone, float dt)
        {
            m_LightStandoffTimer += dt;
            m_Agent.speed = Mathf.Min(GetEffectiveChaseSpeed(), config.InvestigateSpeed * 1.1f);

            if (Time.time >= m_NextChaseRepathTime)
            {
                m_NextChaseRepathTime = Time.time + 0.35f;
                if (TryFindPerimeterStandoffPoint(playerLitZone, out Vector3 standoffPoint))
                {
                    m_Agent.isStopped = false;
                    m_Agent.SetDestination(standoffPoint);
                }
                else
                {
                    m_Agent.ResetPath();
                }
            }

            if (!m_Agent.pathPending && m_Agent.remainingDistance <= config.WaypointArriveDistance + 0.3f)
            {
                FaceWorldPoint(playerTransform.position, dt);
            }

            if (m_LightStandoffTimer >= config.LightStandoffDuration)
            {
                m_LightDisengageCooldown = 2.5f;
                EnterState(EntityAIState.Patrol);
            }
        }

        private void UpdateChaseDestination(Vector3 chaseGoal, bool canSeePlayer, float dt)
        {
            bool hasDirectReachable = TrySampleReachablePoint(
                chaseGoal,
                config.NavSampleRadius,
                out Vector3 directNavPoint,
                requireShadow: true,
                shadowMargin: config.LightRecoilTriggerMargin);

            float verticalDelta = Mathf.Abs(chaseGoal.y - transform.position.y);
            bool targetIsVerticallyOutOfReach = verticalDelta > config.CatchVerticalTolerance;

            if (hasDirectReachable && !targetIsVerticallyOutOfReach)
            {
                float snapDx = directNavPoint.x - chaseGoal.x;
                float snapDz = directNavPoint.z - chaseGoal.z;
                float snapGapSq = snapDx * snapDx + snapDz * snapDz;
                float reachableCatchThreshold = config.CatchDistance * 0.9f;

                m_Agent.SetDestination(directNavPoint);

                // If NavMesh snapped outside a low overhang (e.g. 1.05u crouch tunnel), loom at the
                // entrance briefly and disengage cleanly rather than camping forever.
                if (snapGapSq > reachableCatchThreshold * reachableCatchThreshold)
                {
                    if (canSeePlayer)
                    {
                        m_UnreachableTimer += Mathf.Max(dt, config.ChaseRepathInterval);
                    }
                }
                else
                {
                    m_UnreachableTimer = 0f;
                }

                return;
            }

            // Target is unreachable (e.g. High_Shelf_Platform or 0.9u+ block):
            // move to the closest reachable shadowed floor position beneath/near the target.
            Vector3 floorProjection = new Vector3(chaseGoal.x, transform.position.y, chaseGoal.z);
            if (TrySampleReachablePoint(
                    floorProjection,
                    config.NavSampleRadius * 1.75f,
                    out Vector3 floorNavPoint,
                    requireShadow: true,
                    shadowMargin: config.LightPerimeterBuffer * 0.6f))
            {
                m_Agent.SetDestination(floorNavPoint);
            }
            else
            {
                m_Agent.ResetPath();
            }

            if (canSeePlayer || targetIsVerticallyOutOfReach)
            {
                m_UnreachableTimer += Mathf.Max(dt, config.ChaseRepathInterval);
            }
        }

        private void TickLightRecoil(float dt)
        {
            m_Agent.speed = config.RetreatSpeed;
            m_RecoilTimer += dt;

            bool stillExposed = IsEntityExposedToLight(out ILightZone exposureLight);
            if (stillExposed && (!m_Agent.hasPath || m_Agent.remainingDistance < 0.75f))
            {
                if (TryFindShadowedRetreatPoint(exposureLight, out Vector3 newRetreatPoint))
                {
                    m_Agent.SetDestination(newRetreatPoint);
                }
            }

            if (m_RecoilTimer < config.LightRecoilMinDuration)
            {
                return;
            }

            bool arrivedAtShadow = !m_Agent.pathPending
                && (!m_Agent.hasPath || m_Agent.remainingDistance <= config.WaypointArriveDistance + 0.25f);

            if (!stillExposed && (arrivedAtShadow || m_RecoilTimer >= config.LightRecoilMaxDuration))
            {
                m_LightDisengageCooldown = 1.5f;
                SelectNearestSafePatrolIndex();
                EnterState(EntityAIState.Patrol);
            }
            else if (m_RecoilTimer >= config.LightRecoilMaxDuration && stillExposed && exposureLight != null)
            {
                // Still exposed after max duration (e.g., player toggled another lamp): keep searching for shadow.
                if (TryFindShadowedRetreatPoint(exposureLight, out Vector3 fallbackPoint))
                {
                    m_Agent.SetDestination(fallbackPoint);
                    m_RecoilTimer = config.LightRecoilMinDuration * 0.5f;
                }
            }
        }

        private void TickCaught()
        {
            if (playerTransform != null)
            {
                FaceWorldPoint(playerTransform.position, Time.deltaTime);
            }

            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                ResetEncounter();
            }
        }

        private void EnterLightRecoil(ILightZone triggeringLight)
        {
            EnterState(EntityAIState.LightRecoil);

            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                if (TryFindShadowedRetreatPoint(triggeringLight, out Vector3 retreatPoint))
                {
                    m_Agent.SetDestination(retreatPoint);
                }
                else
                {
                    m_Agent.ResetPath();
                }
            }
        }

        private void HandleNoiseEmitted(NoiseEvent noiseEvent)
        {
            if (config == null || m_Agent == null || !m_Agent.enabled || !m_Agent.isOnNavMesh)
            {
                return;
            }

            if (m_State == EntityAIState.Caught || m_State == EntityAIState.LightRecoil)
            {
                return;
            }

            // Sync noise/light priority guard: if a lamp just flipped ON and emitted Switch noise
            // while the entity is inside or right next to that lit zone, bail immediately for LightRecoil.
            if (IsEntityExposedToLight(out ILightZone exposureLight))
            {
                EnterLightRecoil(exposureLight);
                return;
            }

            if (noiseEvent.Intensity < config.MinHearingIntensity)
            {
                return;
            }

            // Lower priority than active chase when we already have live LOS to the player.
            if (m_State == EntityAIState.Chase && m_LoseSightTimer < 0.25f)
            {
                return;
            }

            float hearingMult = config.HearingRangeMultiplier * GetAgitationHearingMultiplier();
            float effectiveRadius = Mathf.Min(noiseEvent.Radius * hearingMult, config.MaxHearingDistance);
            float distance = Vector3.Distance(transform.position, noiseEvent.Origin);
            if (distance > effectiveRadius)
            {
                return;
            }

            if (!TryResolveShadowedInvestigatePoint(noiseEvent.Origin, out Vector3 investigatePoint))
            {
                return;
            }

            m_InvestigateTarget = investigatePoint;
            if (m_State == EntityAIState.Investigate)
            {
                m_ReachedInvestigatePoint = false;
                m_InvestigateTimer = 0f;
                m_Agent.isStopped = false;
                m_Agent.speed = GetEffectiveInvestigateSpeed();
                m_Agent.SetDestination(m_InvestigateTarget);
            }
            else
            {
                EnterState(EntityAIState.Investigate);
            }
        }

        private void HandleChildWokeUp(NoiseEvent wakeNoise)
        {
            if (config == null || m_State == EntityAIState.Caught)
            {
                return;
            }

            m_WakeBoostTimer = Mathf.Max(m_WakeBoostTimer, config.WakeBoostDuration);

            // Light safety still overrides everything during ChildWokeUp.
            if (m_State == EntityAIState.LightRecoil || IsEntityExposedToLight(out _))
            {
                return;
            }

            if (m_State == EntityAIState.Patrol
                && m_Agent != null
                && m_Agent.enabled
                && m_Agent.isOnNavMesh
                && TryResolveShadowedInvestigatePoint(wakeNoise.Origin, out Vector3 wakeTarget))
            {
                m_InvestigateTarget = wakeTarget;
                EnterState(EntityAIState.Investigate);
            }
        }

        private void HandleChildCalmedDown()
        {
            if (m_WakeBoostTimer > 2f)
            {
                m_WakeBoostTimer = 2f;
            }
        }

        private bool TryDetectPlayerForChase(out bool playerInLight, out ILightZone playerLitZone)
        {
            return CanSeePlayer(out playerInLight, out playerLitZone);
        }

        private bool CanSeePlayer(out bool playerInLight, out ILightZone playerLitZone)
        {
            playerInLight = false;
            playerLitZone = null;

            if (playerTransform == null || config == null)
            {
                return false;
            }

            playerInLight = IsPlayerInLitZone(out playerLitZone);

            Vector3 eyeOrigin = GetEntityEyePosition();
            Vector3 targetPoint = GetPlayerVisionTargetPosition();
            Vector3 toPlayer = targetPoint - eyeOrigin;
            float distance = toPlayer.magnitude;

            bool isCrouching = playerMotor != null && playerMotor.IsCrouching;
            float effectiveSightRange = GetEffectiveSightRange(isCrouching);
            if (distance > effectiveSightRange)
            {
                return false;
            }

            float closeSense = isCrouching ? config.CloseSenseRadius * 0.5f : config.CloseSenseRadius;
            if (distance > closeSense)
            {
                Vector3 planarForward = transform.forward;
                planarForward.y = 0f;
                if (planarForward.sqrMagnitude < 0.0001f)
                {
                    planarForward = Vector3.forward;
                }
                planarForward.Normalize();

                Vector3 planarToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
                if (planarToPlayer.sqrMagnitude > 0.0001f)
                {
                    float halfCone = GetEffectiveSightConeAngle() * 0.5f;
                    float angle = Vector3.Angle(planarForward, planarToPlayer.normalized);
                    if (angle > halfCone)
                    {
                        return false;
                    }
                }
            }

            return HasClearLineOfSight(eyeOrigin, targetPoint);
        }

        private bool HasClearLineOfSightToPlayer()
        {
            if (playerTransform == null)
            {
                return false;
            }

            return HasClearLineOfSight(GetEntityEyePosition(), GetPlayerVisionTargetPosition());
        }

        private bool HasClearLineOfSight(Vector3 origin, Vector3 target)
        {
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance <= 0.05f)
            {
                return true;
            }

            int hitCount = Physics.RaycastNonAlloc(
                origin,
                delta / distance,
                m_RaycastBuffer,
                distance,
                config.VisionObstructionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = m_RaycastBuffer[i].collider;
                if (col == null)
                {
                    continue;
                }

                if (col.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (playerTransform != null && col.transform.IsChildOf(playerTransform))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        private bool IsPlayerWithinCatchRange()
        {
            if (playerTransform == null)
            {
                return false;
            }

            Vector3 delta = playerTransform.position - transform.position;
            float verticalDelta = Mathf.Abs(delta.y);
            if (verticalDelta > config.CatchVerticalTolerance)
            {
                return false;
            }

            float horizontalDistSq = delta.x * delta.x + delta.z * delta.z;
            return horizontalDistSq <= config.CatchDistance * config.CatchDistance;
        }

        private bool IsEntityExposedToLight(out ILightZone triggeringZone)
        {
            return IsPointInAnyLitZone(transform.position, config.LightRecoilTriggerMargin, out triggeringZone);
        }

        private bool IsPlayerInLitZone(out ILightZone litZone)
        {
            litZone = null;
            if (playerTransform == null)
            {
                return false;
            }

            Vector3 probe = playerTransform.position + Vector3.up * config.PlayerLightProbeHeight;
            return LightZoneRegistry.TryGetLitZoneAt(probe, out litZone);
        }

        private bool IsPointInAnyLitZone(Vector3 groundPosition, float extraMargin, out ILightZone hitZone)
        {
            hitZone = null;
            Vector3 probePoint = groundPosition + Vector3.up * config.LightProbeHeight;
            IReadOnlyList<ILightZone> zones = LightZoneRegistry.ActiveZones;
            float closestSqr = float.PositiveInfinity;

            for (int i = 0; i < zones.Count; i++)
            {
                ILightZone zone = zones[i];
                if (!IsZoneActiveAndLit(zone))
                {
                    continue;
                }

                float radius = zone.Radius + Mathf.Max(0f, extraMargin);
                float sqrDist = (probePoint - zone.Position).sqrMagnitude;
                bool inside = zone.ContainsPoint(probePoint) || sqrDist <= radius * radius;
                if (inside && sqrDist < closestSqr)
                {
                    closestSqr = sqrDist;
                    hitZone = zone;
                }
            }

            return hitZone != null;
        }

        private float GetMinClearanceFromAllLitZones(Vector3 groundPosition)
        {
            Vector3 probePoint = groundPosition + Vector3.up * config.LightProbeHeight;
            IReadOnlyList<ILightZone> zones = LightZoneRegistry.ActiveZones;
            float minClearance = float.PositiveInfinity;

            for (int i = 0; i < zones.Count; i++)
            {
                ILightZone zone = zones[i];
                if (!IsZoneActiveAndLit(zone))
                {
                    continue;
                }

                float clearance = Vector3.Distance(probePoint, zone.Position) - zone.Radius;
                if (clearance < minClearance)
                {
                    minClearance = clearance;
                }
            }

            return minClearance;
        }

        /// <summary>
        /// Multi-lamp safe retreat sampling with fan angles and PathComplete disconnected-island guard.
        /// Ensures candidate points lie outside ALL active lit zones plus perimeter buffer.
        /// </summary>
        private bool TryFindShadowedRetreatPoint(ILightZone primaryLight, out Vector3 bestPoint)
        {
            bestPoint = transform.position;
            Vector3 awayDir = ComputeCombinedAwayFromLightsDirection(primaryLight);
            float baseRadius = primaryLight != null ? primaryLight.Radius : 8f;
            float desiredDist = baseRadius + config.LightRetreatExtraDistance;
            float[] candidateDistances = { desiredDist, desiredDist * 0.75f, desiredDist + 3.5f };

            Vector3 anchorOrigin = primaryLight != null
                ? new Vector3(primaryLight.Position.x, transform.position.y, primaryLight.Position.z)
                : transform.position;

            bool found = false;
            float bestScore = float.NegativeInfinity;

            for (int d = 0; d < candidateDistances.Length; d++)
            {
                float dist = candidateDistances[d];
                for (int a = 0; a < s_RetreatFanAngles.Length; a++)
                {
                    Vector3 dir = Quaternion.Euler(0f, s_RetreatFanAngles[a], 0f) * awayDir;
                    Vector3 rawCandidate = anchorOrigin + dir * dist;

                    if (!TrySampleReachablePoint(
                            rawCandidate,
                            config.NavSampleRadius,
                            out Vector3 navCandidate,
                            requireShadow: true,
                            shadowMargin: config.LightPerimeterBuffer))
                    {
                        continue;
                    }

                    // Prefer points that are deep in shadow from ALL active lights and aligned away from the threat.
                    float minLightClearance = GetMinClearanceFromAllLitZones(navCandidate);
                    float alignment = Vector3.Dot((navCandidate - transform.position).normalized, awayDir);
                    float moveDist = Vector3.Distance(transform.position, navCandidate);
                    if (moveDist < 1.5f)
                    {
                        continue;
                    }

                    // Penalize retreat paths whose intermediate corners cut through a different lit lamp.
                    float pathPenalty = 0f;
                    int cornerCount = m_ValidationPath.GetCornersNonAlloc(m_PathCornersBuffer);
                    for (int c = 1; c < cornerCount - 1; c++)
                    {
                        if (IsPointInAnyLitZone(m_PathCornersBuffer[c], config.LightRecoilTriggerMargin, out ILightZone cornerLight)
                            && cornerLight != primaryLight)
                        {
                            pathPenalty += 12f;
                        }
                    }

                    float score = Mathf.Min(minLightClearance, 12f) * 2.0f
                        + alignment * 3.0f
                        - Mathf.Abs(s_RetreatFanAngles[a]) * 0.015f
                        - pathPenalty;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPoint = navCandidate;
                        found = true;
                    }
                }
            }

            if (found)
            {
                return true;
            }

            // Emergency fallback: flee toward the safest shadowed patrol waypoint.
            return TryFindSafestShadowedPatrolPoint(out bestPoint);
        }

        private Vector3 ComputeCombinedAwayFromLightsDirection(ILightZone primaryLight)
        {
            Vector3 probe = transform.position + Vector3.up * config.LightProbeHeight;
            Vector3 combined = Vector3.zero;
            IReadOnlyList<ILightZone> zones = LightZoneRegistry.ActiveZones;

            for (int i = 0; i < zones.Count; i++)
            {
                ILightZone zone = zones[i];
                if (!IsZoneActiveAndLit(zone))
                {
                    continue;
                }

                Vector3 away = probe - zone.Position;
                away.y = 0f;
                float dist = away.magnitude;
                float influenceRange = zone.Radius + config.LightRetreatExtraDistance;
                if (dist > influenceRange)
                {
                    continue;
                }

                if (dist < 0.05f)
                {
                    away = -transform.forward;
                    away.y = 0f;
                }

                float weight = 1f / Mathf.Max(0.5f, dist);
                combined += away.normalized * weight;
            }

            if (combined.sqrMagnitude < 0.0001f && primaryLight != null)
            {
                combined = transform.position - primaryLight.Position;
                combined.y = 0f;
            }

            if (combined.sqrMagnitude < 0.0001f)
            {
                combined = -transform.forward;
                combined.y = 0f;
            }

            return combined.sqrMagnitude > 0.0001f ? combined.normalized : Vector3.back;
        }

        private bool TryFindPerimeterStandoffPoint(ILightZone lightZone, out Vector3 standoffPoint)
        {
            standoffPoint = transform.position;
            Vector3 lightFloor = new Vector3(lightZone.Position.x, transform.position.y, lightZone.Position.z);
            Vector3 outward = transform.position - lightFloor;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f)
            {
                outward = -transform.forward;
                outward.y = 0f;
            }
            outward.Normalize();

            float standoffRadius = lightZone.Radius + config.LightPerimeterBuffer;
            float orbitAngle = 22f * m_StandoffOrbitSign;
            float[] angleCandidates = { orbitAngle, 0f, -orbitAngle, 55f * m_StandoffOrbitSign, -55f * m_StandoffOrbitSign };

            for (int i = 0; i < angleCandidates.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, angleCandidates[i], 0f) * outward;
                Vector3 candidate = lightFloor + dir * standoffRadius;
                if (TrySampleReachablePoint(
                        candidate,
                        config.NavSampleRadius,
                        out Vector3 navPoint,
                        requireShadow: true,
                        shadowMargin: config.LightPerimeterBuffer * 0.75f))
                {
                    standoffPoint = navPoint;
                    return true;
                }
            }

            return false;
        }

        private bool TrySteerAroundBlockingLight(Vector3 desiredGoal)
        {
            if (m_DetourCooldown > 0f || !m_Agent.hasPath || m_Agent.pathPending)
            {
                return false;
            }

            Vector3 steerDir = m_Agent.desiredVelocity;
            steerDir.y = 0f;
            if (steerDir.sqrMagnitude < 0.05f)
            {
                steerDir = m_Agent.steeringTarget - transform.position;
                steerDir.y = 0f;
            }

            if (steerDir.sqrMagnitude < 0.01f)
            {
                return false;
            }

            steerDir.Normalize();
            Vector3 lookahead = transform.position + steerDir * config.LightLookaheadDistance;
            if (!IsPointInAnyLitZone(lookahead, config.LightRecoilTriggerMargin * 0.5f, out ILightZone blockingLight))
            {
                return false;
            }

            Vector3 lightFloor = new Vector3(blockingLight.Position.x, transform.position.y, blockingLight.Position.z);
            Vector3 fromLight = transform.position - lightFloor;
            fromLight.y = 0f;
            if (fromLight.sqrMagnitude < 0.01f)
            {
                fromLight = -steerDir;
            }
            fromLight.Normalize();

            float safeRadius = blockingLight.Radius + config.LightPerimeterBuffer;
            Vector3 tangentLeft = Quaternion.Euler(0f, 65f, 0f) * fromLight;
            Vector3 tangentRight = Quaternion.Euler(0f, -65f, 0f) * fromLight;
            Vector3 leftPos = lightFloor + tangentLeft * safeRadius;
            Vector3 rightPos = lightFloor + tangentRight * safeRadius;

            // Try the tangent side closer to desiredGoal first.
            bool preferLeft = (leftPos - desiredGoal).sqrMagnitude <= (rightPos - desiredGoal).sqrMagnitude;
            Vector3 firstTry = preferLeft ? leftPos : rightPos;
            Vector3 secondTry = preferLeft ? rightPos : leftPos;

            if (TrySampleReachablePoint(firstTry, config.NavSampleRadius, out Vector3 detourPoint, requireShadow: true, shadowMargin: config.LightPerimeterBuffer * 0.75f)
                || TrySampleReachablePoint(secondTry, config.NavSampleRadius, out detourPoint, requireShadow: true, shadowMargin: config.LightPerimeterBuffer * 0.75f))
            {
                m_Agent.SetDestination(detourPoint);
                m_IsDetouringLight = true;
                m_DetourCooldown = 0.65f;
                return true;
            }

            // No clear shadow tangent: step back safely outside the light.
            if (m_State == EntityAIState.Patrol)
            {
                AdvancePatrolIndex();
                MoveToCurrentPatrolPoint();
                m_DetourCooldown = 0.75f;
                return true;
            }

            return false;
        }

        private bool TryResolveShadowedInvestigatePoint(Vector3 rawOrigin, out Vector3 resolvedPoint)
        {
            resolvedPoint = transform.position;

            // If the noise came from inside a lit zone, clamp target to the shadowed perimeter facing the entity.
            if (IsPointInAnyLitZone(rawOrigin, config.LightPerimeterBuffer * 0.5f, out ILightZone originLight))
            {
                Vector3 lightFloor = new Vector3(originLight.Position.x, transform.position.y, originLight.Position.z);
                Vector3 towardEntity = transform.position - lightFloor;
                towardEntity.y = 0f;
                if (towardEntity.sqrMagnitude < 0.01f)
                {
                    towardEntity = Vector3.back;
                }
                towardEntity.Normalize();

                float[] offsets = { 0f, 35f, -35f, 70f, -70f };
                float safeRadius = originLight.Radius + config.LightPerimeterBuffer;
                for (int i = 0; i < offsets.Length; i++)
                {
                    Vector3 candidate = lightFloor + (Quaternion.Euler(0f, offsets[i], 0f) * towardEntity) * safeRadius;
                    if (TrySampleReachablePoint(candidate, config.NavSampleRadius, out resolvedPoint, requireShadow: true, shadowMargin: config.LightPerimeterBuffer * 0.75f))
                    {
                        return true;
                    }
                }

                return false;
            }

            // Direct reachable check first.
            if (TrySampleReachablePoint(rawOrigin, config.NavSampleRadius, out resolvedPoint, requireShadow: true, shadowMargin: config.LightRecoilTriggerMargin))
            {
                return true;
            }

            // Fallback: project down to entity floor Y (handles noises originating on High_Shelf_Platform or tall blocks).
            Vector3 floorProjection = new Vector3(rawOrigin.x, transform.position.y, rawOrigin.z);
            return TrySampleReachablePoint(floorProjection, config.NavSampleRadius * 1.5f, out resolvedPoint, requireShadow: true, shadowMargin: config.LightRecoilTriggerMargin);
        }

        /// <summary>
        /// Disconnected-island & multi-lamp guard: samples onto the NavMesh, verifies NavMeshPathStatus.PathComplete
        /// from the entity's current position, and optionally ensures the point lies outside ALL lit zones.
        /// </summary>
        private bool TrySampleReachablePoint(
            Vector3 desiredPos,
            float sampleRadius,
            out Vector3 reachablePoint,
            bool requireShadow,
            float shadowMargin)
        {
            reachablePoint = Vector3.zero;
            if (m_Agent == null || !m_Agent.enabled || !m_Agent.isOnNavMesh)
            {
                return false;
            }

            if (!NavMesh.SamplePosition(desiredPos, out NavMeshHit hit, sampleRadius, m_Agent.areaMask))
            {
                return false;
            }

            if (requireShadow && IsPointInAnyLitZone(hit.position, shadowMargin, out _))
            {
                return false;
            }

            if (!m_Agent.CalculatePath(hit.position, m_ValidationPath)
                || m_ValidationPath.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            reachablePoint = hit.position;
            return true;
        }

        private void MoveToCurrentPatrolPoint()
        {
            if (patrolPoints == null || patrolPoints.Length == 0 || m_Agent == null || !m_Agent.isOnNavMesh)
            {
                return;
            }

            int count = patrolPoints.Length;
            for (int attempt = 0; attempt < count; attempt++)
            {
                int idx = Mathf.Clamp(m_PatrolIndex, 0, count - 1);
                Transform waypoint = patrolPoints[idx];
                if (waypoint != null
                    && TrySampleReachablePoint(
                        waypoint.position,
                        config.NavSampleRadius,
                        out Vector3 navPoint,
                        requireShadow: true,
                        shadowMargin: config.LightPerimeterBuffer * 0.75f))
                {
                    m_Agent.SetDestination(navPoint);
                    return;
                }

                AdvancePatrolIndex();
            }

            m_Agent.ResetPath();
        }

        private void AdvancePatrolIndex()
        {
            if (patrolPoints == null || patrolPoints.Length <= 1)
            {
                m_PatrolIndex = 0;
                return;
            }

            if (config != null && config.PatrolPingPong)
            {
                int next = m_PatrolIndex + m_PatrolDirection;
                if (next >= patrolPoints.Length)
                {
                    m_PatrolDirection = -1;
                    next = patrolPoints.Length - 2;
                }
                else if (next < 0)
                {
                    m_PatrolDirection = 1;
                    next = 1;
                }

                m_PatrolIndex = Mathf.Clamp(next, 0, patrolPoints.Length - 1);
            }
            else
            {
                m_PatrolIndex = (m_PatrolIndex + 1) % patrolPoints.Length;
            }
        }

        private void SelectNearestSafePatrolIndex()
        {
            if (patrolPoints == null || patrolPoints.Length == 0)
            {
                return;
            }

            int bestIdx = m_PatrolIndex;
            float bestDistSq = float.PositiveInfinity;

            for (int i = 0; i < patrolPoints.Length; i++)
            {
                Transform wp = patrolPoints[i];
                if (wp == null)
                {
                    continue;
                }

                if (!TrySampleReachablePoint(wp.position, config.NavSampleRadius, out Vector3 navPoint, requireShadow: true, shadowMargin: config.LightPerimeterBuffer * 0.75f))
                {
                    continue;
                }

                float sqrDist = (navPoint - transform.position).sqrMagnitude;
                if (sqrDist < bestDistSq)
                {
                    bestDistSq = sqrDist;
                    bestIdx = i;
                }
            }

            m_PatrolIndex = bestIdx;
        }

        private bool TryFindSafestShadowedPatrolPoint(out Vector3 bestPoint)
        {
            bestPoint = transform.position;
            if (patrolPoints == null || patrolPoints.Length == 0)
            {
                return false;
            }

            bool found = false;
            float bestClearance = float.NegativeInfinity;

            for (int i = 0; i < patrolPoints.Length; i++)
            {
                Transform wp = patrolPoints[i];
                if (wp == null)
                {
                    continue;
                }

                if (!TrySampleReachablePoint(wp.position, config.NavSampleRadius, out Vector3 navPoint, requireShadow: true, shadowMargin: config.LightPerimeterBuffer))
                {
                    continue;
                }

                float clearance = GetMinClearanceFromAllLitZones(navPoint);
                if (clearance > bestClearance)
                {
                    bestClearance = clearance;
                    bestPoint = navPoint;
                    found = true;
                }
            }

            return found;
        }

        private Vector3 GetCurrentPatrolTargetPosition()
        {
            if (patrolPoints != null && patrolPoints.Length > 0)
            {
                Transform wp = patrolPoints[Mathf.Clamp(m_PatrolIndex, 0, patrolPoints.Length - 1)];
                if (wp != null)
                {
                    return wp.position;
                }
            }

            return transform.position;
        }

        private float GetEffectiveInvestigateSpeed()
        {
            float mult = GetAgitationSpeedMultiplier();
            if (IsWakeBoostActive)
            {
                mult *= config.WakeSpeedBonusMultiplier;
            }

            return Mathf.Min(config.InvestigateSpeed * mult, config.MaxChaseSpeedCap);
        }

        private float GetEffectiveChaseSpeed()
        {
            float mult = GetAgitationSpeedMultiplier();
            if (IsWakeBoostActive)
            {
                mult *= config.WakeSpeedBonusMultiplier;
            }

            return Mathf.Min(config.ChaseSpeed * mult, config.MaxChaseSpeedCap);
        }

        private float GetEffectiveSightRange(bool isPlayerCrouching)
        {
            float range = config.SightRange * GetAgitationSightMultiplier();
            if (IsWakeBoostActive)
            {
                range *= config.WakeSightRangeMultiplier;
            }

            if (isPlayerCrouching)
            {
                range *= config.CrouchSightMultiplier;
            }

            return range;
        }

        private float GetEffectiveSightConeAngle()
        {
            float angle = config.SightConeAngle + (IsWakeBoostActive ? config.WakeSightConeBonus : 0f);
            return Mathf.Clamp(angle, 10f, 180f);
        }

        private float GetAgitationSpeedMultiplier()
        {
            float agitation = sleepSystem != null ? sleepSystem.NormalizedAgitation : 0f;
            return Mathf.Lerp(1f, config.MaxAgitationSpeedMultiplier, agitation);
        }

        private float GetAgitationSightMultiplier()
        {
            float agitation = sleepSystem != null ? sleepSystem.NormalizedAgitation : 0f;
            return Mathf.Lerp(1f, config.MaxAgitationSightMultiplier, agitation);
        }

        private float GetAgitationHearingMultiplier()
        {
            float agitation = sleepSystem != null ? sleepSystem.NormalizedAgitation : 0f;
            return Mathf.Lerp(1f, config.MaxAgitationHearingMultiplier, agitation);
        }

        private Vector3 GetEntityEyePosition()
        {
            return transform.position + Vector3.up * config.EyeHeight;
        }

        private Vector3 GetPlayerVisionTargetPosition()
        {
            bool isCrouching = playerMotor != null && playerMotor.IsCrouching;
            float height = isCrouching ? config.PlayerCrouchedTargetHeight : config.PlayerStandingTargetHeight;
            return playerTransform.position + Vector3.up * height;
        }

        private void FaceWorldPoint(Vector3 worldPoint, float dt)
        {
            Vector3 toTarget = worldPoint - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            float step = config != null ? config.AngularSpeed * dt : 360f * dt;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, step);
        }

        private void ApplyStateVisual(EntityAIState state, bool force)
        {
            if (!force && m_LastAppliedVisualState == state)
            {
                return;
            }

            m_LastAppliedVisualState = state;
            if (stateTintRenderers == null || stateTintRenderers.Length == 0)
            {
                return;
            }

            Material chosen = state switch
            {
                EntityAIState.Patrol => patrolMaterial,
                EntityAIState.Investigate => investigateMaterial,
                EntityAIState.Chase => chaseMaterial,
                EntityAIState.LightRecoil => lightRecoilMaterial,
                EntityAIState.Caught => caughtMaterial != null ? caughtMaterial : chaseMaterial,
                _ => patrolMaterial
            };

            if (chosen == null)
            {
                return;
            }

            for (int i = 0; i < stateTintRenderers.Length; i++)
            {
                Renderer r = stateTintRenderers[i];
                if (r != null)
                {
                    r.sharedMaterial = chosen;
                }
            }
        }

        private static bool IsZoneActiveAndLit(ILightZone zone)
        {
            if (zone == null || (zone is UnityEngine.Object unityObj && unityObj == null))
            {
                return false;
            }

            return zone.IsLit && zone.Radius > 0f;
        }

        private void OnDrawGizmosSelected()
        {
            if (config == null)
            {
                return;
            }

            Vector3 eyePos = transform.position + Vector3.up * config.EyeHeight;
            float sightRange = Application.isPlaying ? GetEffectiveSightRange(false) : config.SightRange;
            float halfCone = (Application.isPlaying ? GetEffectiveSightConeAngle() : config.SightConeAngle) * 0.5f;

            Gizmos.color = new Color(0.95f, 0.35f, 0.25f, 0.35f);
            Vector3 leftRay = Quaternion.Euler(0f, -halfCone, 0f) * transform.forward * sightRange;
            Vector3 rightRay = Quaternion.Euler(0f, halfCone, 0f) * transform.forward * sightRange;
            Gizmos.DrawLine(eyePos, eyePos + leftRay);
            Gizmos.DrawLine(eyePos, eyePos + rightRay);
            Gizmos.DrawWireSphere(transform.position, config.CatchDistance);

            if (patrolPoints != null && patrolPoints.Length > 1)
            {
                Gizmos.color = new Color(0.45f, 0.65f, 1f, 0.55f);
                for (int i = 0; i < patrolPoints.Length - 1; i++)
                {
                    if (patrolPoints[i] != null && patrolPoints[i + 1] != null)
                    {
                        Gizmos.DrawLine(patrolPoints[i].position + Vector3.up * 0.25f, patrolPoints[i + 1].position + Vector3.up * 0.25f);
                    }
                }
            }
        }
    }
}
