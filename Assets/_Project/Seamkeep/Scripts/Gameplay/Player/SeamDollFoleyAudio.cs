using Seamkeep.Core;
using Seamkeep.World;
using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// 0 B/frame GC Tactile Foley Audio controller for SK_SeamDoll:
    /// - Surface-matched footsteps (Wood, Rug, Cardboard, Cloth, Paper) synced cleanly
    ///   to physical planted LeftFoot / RightFoot contacts with speed & pitch variation.
    /// - Cozy cloth jump puff, grounded landing thump, ledge-grab cloth rustle.
    /// - Warm wooden push-block scrape loop active strictly while block velocity > 0.05 UU/s.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamDollFoleyAudio : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private SeamDollController controller;
        [SerializeField] private Animator animator;
        [SerializeField] private AudioSource oneShotSource;
        [SerializeField] private AudioSource pushScrapeSource;

        [Header("Surface-Matched Footstep Pools")]
        [SerializeField] private AudioClip[] woodSteps;
        [SerializeField] private AudioClip[] rugSteps;
        [SerializeField] private AudioClip[] cardboardSteps;
        [SerializeField] private AudioClip[] clothSteps;
        [SerializeField] private AudioClip[] paperSteps;

        [Header("Action Foley Clips")]
        [SerializeField] private AudioClip jumpPuffClip;
        [SerializeField] private AudioClip landThumpClip;
        [SerializeField] private AudioClip ledgeRustleClip;
        [SerializeField] private AudioClip pushWoodScrapeLoop;

        [Header("Mixing & Cadence Tuning")]
        [SerializeField] private float footstepBaseVolume = 0.42f;
        [SerializeField] private float actionBaseVolume = 0.56f;
        [SerializeField] private float pushScrapeMaxVolume = 0.34f;
        [SerializeField] private float footPlantHeight = 0.085f;
        [SerializeField] private float footLiftHeight = 0.115f;
        [SerializeField] private float minStepInterval = 0.16f;

        private readonly RaycastHit[] _surfaceHits = new RaycastHit[4];
        private Transform _leftFoot;
        private Transform _rightFoot;
        private bool _leftWasPlanted = true;
        private bool _rightWasPlanted = true;
        private float _lastStepTime = -1f;
        private int _lastTransitionSerial = -1;
        private float _pushScrapeVolume;
        private int _variantCursor;

        public int FootstepPlayCount { get; private set; }
        public SeamSurfaceKind LastSurfaceKind { get; private set; } = SeamSurfaceKind.Wood;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<SeamDollController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();

            if (animator != null && animator.isHuman)
            {
                _leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }

            ConfigureAudioSources();
        }

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.OnLandImpact += HandleLandImpact;
            }
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.OnLandImpact -= HandleLandImpact;
            }

            if (pushScrapeSource != null && pushScrapeSource.isPlaying)
            {
                pushScrapeSource.Stop();
            }
        }

        private void LateUpdate()
        {
            if (controller == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            UpdateStateTransitionFoley();
            UpdateFootstepContacts();
            UpdatePushScrapeLoop(dt);
        }

        private void ConfigureAudioSources()
        {
            if (oneShotSource != null)
            {
                oneShotSource.playOnAwake = false;
                oneShotSource.loop = false;
                oneShotSource.spatialBlend = 0.35f;
            }

            if (pushScrapeSource != null)
            {
                pushScrapeSource.playOnAwake = false;
                pushScrapeSource.loop = true;
                pushScrapeSource.spatialBlend = 0.45f;
                pushScrapeSource.volume = 0f;
                if (pushWoodScrapeLoop != null)
                {
                    pushScrapeSource.clip = pushWoodScrapeLoop;
                }
            }
        }

        private void UpdateStateTransitionFoley()
        {
            if (controller.StateTransitionSerial == _lastTransitionSerial)
            {
                return;
            }

            _lastTransitionSerial = controller.StateTransitionSerial;
            SeamLocomotionState st = controller.State;
            if (st == SeamLocomotionState.Jumping || st == SeamLocomotionState.LowHopping)
            {
                PlayOneShot(jumpPuffClip, actionBaseVolume * 0.82f, 0.96f, 1.06f);
            }
            else if (st == SeamLocomotionState.LedgeClimbing)
            {
                PlayOneShot(ledgeRustleClip, actionBaseVolume * 0.90f, 0.95f, 1.05f);
            }
        }

        private void HandleLandImpact()
        {
            PlayOneShot(landThumpClip, actionBaseVolume, 0.92f, 1.05f);
        }

        private void UpdateFootstepContacts()
        {
            bool movingGrounded = controller.IsGrounded
                && (controller.State == SeamLocomotionState.Grounded || controller.State == SeamLocomotionState.Pushing)
                && controller.HorizontalSpeed >= 0.30f;

            if (!movingGrounded)
            {
                _leftWasPlanted = true;
                _rightWasPlanted = true;
                return;
            }

            float feetY = controller.CurrentFeetY;
            if (_leftFoot != null)
            {
                SampleFoot(_leftFoot.position, feetY, ref _leftWasPlanted);
            }

            if (_rightFoot != null)
            {
                SampleFoot(_rightFoot.position, feetY, ref _rightWasPlanted);
            }
        }

        private void SampleFoot(Vector3 footPos, float groundY, ref bool wasPlanted)
        {
            float relY = footPos.y - groundY;
            if (wasPlanted)
            {
                if (relY > footLiftHeight)
                {
                    wasPlanted = false;
                }

                return;
            }

            if (relY <= footPlantHeight)
            {
                wasPlanted = true;
                float now = Time.time;
                if (now - _lastStepTime < minStepInterval)
                {
                    return;
                }

                _lastStepTime = now;
                SeamSurfaceKind surf = ResolveSurfaceBelow(footPos);
                LastSurfaceKind = surf;

                AudioClip clip = PickSurfaceClip(surf);
                float runSpeed = controller.Config != null ? Mathf.Max(1f, controller.Config.RunSpeed) : 4.65f;
                float speedNorm = Mathf.Clamp01(controller.HorizontalSpeed / runSpeed);
                float vol = footstepBaseVolume * Mathf.Lerp(0.55f, 1.05f, speedNorm);
                if (controller.IsCrouching) vol *= 0.65f;

                PlayOneShot(clip, vol, 0.93f, 1.07f);
                FootstepPlayCount++;
            }
        }

        private void UpdatePushScrapeLoop(float dt)
        {
            if (pushScrapeSource == null || pushWoodScrapeLoop == null)
            {
                return;
            }

            float targetVol = 0f;
            float targetPitch = 0.95f;
            PushableProp activeProp = controller.ActivePushProp;
            if (controller.IsPushing && !controller.IsPushBracing && activeProp != null)
            {
                float speed = activeProp.HorizontalVelocity.magnitude;
                if (speed > 0.05f)
                {
                    float norm = Mathf.Clamp01(speed / 0.85f);
                    targetVol = pushScrapeMaxVolume * norm;
                    targetPitch = Mathf.Lerp(0.88f, 1.08f, norm);
                }
            }

            float smooth = 1f - Mathf.Exp(-14f * dt);
            _pushScrapeVolume = Mathf.Lerp(_pushScrapeVolume, targetVol, smooth);

            if (_pushScrapeVolume > 0.005f)
            {
                if (pushScrapeSource.clip != pushWoodScrapeLoop)
                {
                    pushScrapeSource.clip = pushWoodScrapeLoop;
                }

                if (!pushScrapeSource.isPlaying)
                {
                    pushScrapeSource.Play();
                }

                pushScrapeSource.volume = _pushScrapeVolume;
                pushScrapeSource.pitch = targetPitch;
            }
            else if (pushScrapeSource.isPlaying)
            {
                pushScrapeSource.volume = 0f;
                pushScrapeSource.Stop();
            }
        }

        private SeamSurfaceKind ResolveSurfaceBelow(Vector3 footPos)
        {
            Vector3 origin = new Vector3(footPos.x, footPos.y + 0.25f, footPos.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, _surfaceHits, 0.65f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            Collider bestCol = null;
            for (int i = 0; i < count; i++)
            {
                Collider col = _surfaceHits[i].collider;
                if (col == null || col.transform.IsChildOf(transform)) continue;
                if (_surfaceHits[i].distance < bestDist)
                {
                    bestDist = _surfaceHits[i].distance;
                    bestCol = col;
                }
            }

            if (bestCol != null)
            {
                SeamSurfaceTag tag = bestCol.GetComponentInParent<SeamSurfaceTag>();
                if (tag != null)
                {
                    return tag.SurfaceKind;
                }
            }

            return SeamSurfaceKind.Wood;
        }

        private AudioClip PickSurfaceClip(SeamSurfaceKind surface)
        {
            AudioClip[] pool;
            switch (surface)
            {
                case SeamSurfaceKind.Rug: pool = rugSteps; break;
                case SeamSurfaceKind.Cardboard: pool = cardboardSteps; break;
                case SeamSurfaceKind.Cloth: pool = clothSteps; break;
                case SeamSurfaceKind.Paper: pool = paperSteps; break;
                default: pool = woodSteps; break;
            }

            if (pool == null || pool.Length == 0)
            {
                pool = woodSteps;
            }

            if (pool == null || pool.Length == 0)
            {
                return null;
            }

            _variantCursor = (_variantCursor + 1) % pool.Length;
            return pool[_variantCursor];
        }

        private void PlayOneShot(AudioClip clip, float volume, float minPitch, float maxPitch)
        {
            if (clip == null || oneShotSource == null)
            {
                return;
            }

            oneShotSource.pitch = Random.Range(minPitch, maxPitch);
            oneShotSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }
}
