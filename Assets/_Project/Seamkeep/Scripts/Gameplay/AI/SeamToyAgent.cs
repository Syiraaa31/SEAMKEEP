using System;
using Seamkeep.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Seamkeep.Gameplay
{
    /// <summary>
    /// Zero-GC NavMesh-ready Autonomous Toy AI & 14 cm POV Field Squad Rally agent.
    /// Supports time-sliced daily Living Base routines (Rest, Wander, HaulScrap, WorkStation, ChatWithBulu, Guard)
    /// and instant OnRallyCommand(SeamRallyCommand, Vector3) override during Static incursions & Act V's Final Stitch.
    /// Obeys Single Root Controller + Socketed Modules (1 root collider + NavMeshAgent, 0 chained Rigidbody joints).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamToyAgent : MonoBehaviour
    {
        [Header("Toy Identity & Definition")]
        [SerializeField] private string toyId = "toy.custom.001";
        [SerializeField] private SeamToyDefinitionSO definition;
        [SerializeField] private NavMeshAgent navAgent;

        [Header("Home Routine & Time-Sliced AI (0 B/frame GC)")]
        [SerializeField] private SeamToyRole homeRoutineRole = SeamToyRole.Wander;
        [Min(0.15f)]
        [SerializeField] private float decisionTickIntervalSec = 0.35f;
        [Min(0.5f)]
        [SerializeField] private float wanderRadiusUu = 3.2f;

        private NavMeshPath _reusablePath;
        private Action<SeamSquadRallyEvent> _cachedRallyHandler;

        private SeamToyRole _activeRole;
        private Vector3 _homeAnchorWorld;
        private Vector3 _rallyTargetWorld;
        private bool _isInRallyOverride;
        private float _tickTimer;
        private float _idlePauseTimer;
        private uint _rngState = 0x9E3779B9u;

        public string ToyId => toyId;
        public SeamToyRole ActiveRole => _activeRole;
        public SeamToyRole HomeRoutineRole => homeRoutineRole;
        public bool IsInRallyOverride => _isInRallyOverride;
        public Vector3 RallyTargetWorld => _rallyTargetWorld;

        private void Awake()
        {
            if (navAgent == null)
            {
                navAgent = GetComponent<NavMeshAgent>();
            }

            _reusablePath = new NavMeshPath();
            _cachedRallyHandler = HandleSquadRallyEvent;
            _homeAnchorWorld = transform.position;
            _activeRole = definition != null ? definition.defaultRole : homeRoutineRole;
            _rngState ^= (uint)(Mathf.Abs(GetInstanceID()) + 17);

            if (definition != null)
            {
                if (!string.IsNullOrWhiteSpace(definition.toyId)) toyId = definition.toyId;
                homeRoutineRole = definition.defaultRole;
                if (navAgent != null)
                {
                    navAgent.speed = definition.moveSpeed;
                    navAgent.stoppingDistance = definition.stoppingDistance;
                }
            }
        }

        private void OnEnable()
        {
            if (_cachedRallyHandler == null) _cachedRallyHandler = HandleSquadRallyEvent;
            SeamEventBus.Subscribe(_cachedRallyHandler);
        }

        private void OnDisable()
        {
            if (_cachedRallyHandler != null)
            {
                SeamEventBus.Unsubscribe(_cachedRallyHandler);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _tickTimer += dt;
            if (_tickTimer < decisionTickIntervalSec)
            {
                return;
            }

            float stepDt = _tickTimer;
            _tickTimer = 0f;
            TickStateMachine(stepDt);
        }

        /// <summary>
        /// Immediately snaps this toy into a 14 cm POV Field Squad Rally formation order
        /// (or releases it peacefully back to its Living Base routine on Dismiss).
        /// </summary>
        public void OnRallyCommand(SeamRallyCommand command, Vector3 targetWorldPoint)
        {
            if (command == SeamRallyCommand.Dismiss)
            {
                _isInRallyOverride = false;
                _activeRole = homeRoutineRole;
                TryIssueNavDestination(_homeAnchorWorld);
                return;
            }

            _isInRallyOverride = true;
            _rallyTargetWorld = targetWorldPoint;

            switch (command)
            {
                case SeamRallyCommand.Follow:
                    _activeRole = SeamToyRole.RallyFollow;
                    break;
                case SeamRallyCommand.Charge:
                    _activeRole = SeamToyRole.RallyCharge;
                    break;
                case SeamRallyCommand.Defend:
                    _activeRole = SeamToyRole.RallyDefend;
                    break;
                case SeamRallyCommand.Repair:
                    _activeRole = SeamToyRole.Repair;
                    break;
            }

            TryIssueNavDestination(_rallyTargetWorld);
        }

        public void SetHomeRoutine(SeamToyRole routineRole, Vector3 homeAnchor)
        {
            homeRoutineRole = routineRole;
            _homeAnchorWorld = homeAnchor;
            if (!_isInRallyOverride)
            {
                _activeRole = routineRole;
            }
        }

        private void HandleSquadRallyEvent(SeamSquadRallyEvent evt)
        {
            OnRallyCommand(evt.command, evt.targetWorldPoint);
        }

        private void TickStateMachine(float stepDt)
        {
            if (_isInRallyOverride)
            {
                if (HasActiveNavAgent() && !navAgent.pathPending && navAgent.remainingDistance > navAgent.stoppingDistance + 0.15f)
                {
                    TryIssueNavDestination(_rallyTargetWorld);
                }
                return;
            }

            switch (_activeRole)
            {
                case SeamToyRole.Idle:
                case SeamToyRole.Rest:
                case SeamToyRole.WorkStation:
                case SeamToyRole.ChatWithBulu:
                    break;

                case SeamToyRole.Wander:
                case SeamToyRole.HaulScrap:
                case SeamToyRole.Guard:
                    TickAutonomousPatrol(stepDt);
                    break;
            }
        }

        private void TickAutonomousPatrol(float stepDt)
        {
            if (!HasActiveNavAgent()) return;

            if (!navAgent.pathPending && navAgent.remainingDistance <= navAgent.stoppingDistance + 0.08f)
            {
                _idlePauseTimer -= stepDt;
                if (_idlePauseTimer <= 0f)
                {
                    _idlePauseTimer = 1.6f + NextUnitFloat() * 2.4f;
                    float angle = NextUnitFloat() * (Mathf.PI * 2f);
                    float radius = (0.35f + NextUnitFloat() * 0.65f) * wanderRadiusUu;
                    Vector3 candidate = _homeAnchorWorld + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                    {
                        TryIssueNavDestination(hit.position);
                    }
                }
            }
        }

        private bool HasActiveNavAgent()
        {
            return navAgent != null && navAgent.isActiveAndEnabled && navAgent.isOnNavMesh;
        }

        private bool TryIssueNavDestination(Vector3 targetPos)
        {
            if (!HasActiveNavAgent() || _reusablePath == null) return false;
            if (navAgent.CalculatePath(targetPos, _reusablePath) && _reusablePath.status != NavMeshPathStatus.PathInvalid)
            {
                return navAgent.SetPath(_reusablePath);
            }
            return false;
        }

        private float NextUnitFloat()
        {
            // Zero-GC deterministic xorshift32
            uint x = _rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _rngState = x;
            return (x & 0x00FFFFFFu) / 16777216.0f;
        }
    }
}
