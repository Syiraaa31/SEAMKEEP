using System;
using UnityEngine;

namespace BedroomDoll.Systems
{
    /// <summary>
    /// Tracks child sleep agitation (0..100) driven by NoiseSystem events, with quiet-period decay
    /// and a wake-threshold event.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChildSleepSystem : MonoBehaviour
    {
        [Header("Sleep Meter")]
        [Min(1f)] [SerializeField] private float maxAgitation = 100f;
        [Min(1f)] [SerializeField] private float wakeThreshold = 100f;
        [Tooltip("Agitation level at or below which the awake state clears so wake events can re-arm.")]
        [Min(0f)] [SerializeField] private float rearmThreshold = 80f;
        [Min(0f)] [SerializeField] private float agitationPerIntensity = 1f;

        [Header("Calm-Down Decay")]
        [Tooltip("Seconds of quiet before agitation starts decaying.")]
        [Min(0f)] [SerializeField] private float calmDownDelay = 2f;
        [Tooltip("Agitation lost per second once quiet for longer than Calm Down Delay.")]
        [Min(0f)] [SerializeField] private float calmDownRate = 6f;

        [Header("Distance Attenuation (Optional)")]
        [Tooltip("Optional child bed/listener transform. When unassigned, all noises register globally at full intensity.")]
        [SerializeField] private Transform listenerOrigin;
        [SerializeField] private bool useDistanceAttenuation = true;

        private float m_Agitation;
        private float m_TimeSinceLastNoise;
        private bool m_IsAwake;

        public float Agitation => m_Agitation;
        public float MaxAgitation => maxAgitation;
        public float WakeThreshold => wakeThreshold;
        public float NormalizedAgitation => maxAgitation > 0f ? Mathf.Clamp01(m_Agitation / maxAgitation) : 0f;
        public bool IsAwake => m_IsAwake;

        public event Action<NoiseEvent> ChildWokeUp;
        public event Action ChildCalmedDown;
        public event Action<float> AgitationChanged;

        private void OnEnable()
        {
            NoiseSystem.NoiseEmitted += HandleNoiseEmitted;
        }

        private void OnDisable()
        {
            NoiseSystem.NoiseEmitted -= HandleNoiseEmitted;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            m_TimeSinceLastNoise += dt;

            if (m_Agitation <= 0f || m_TimeSinceLastNoise < calmDownDelay || calmDownRate <= 0f)
            {
                return;
            }

            float previous = m_Agitation;
            m_Agitation = Mathf.Max(0f, m_Agitation - calmDownRate * dt);

            if (!Mathf.Approximately(previous, m_Agitation))
            {
                AgitationChanged?.Invoke(m_Agitation);

                if (m_IsAwake && m_Agitation <= rearmThreshold)
                {
                    m_IsAwake = false;
                    ChildCalmedDown?.Invoke();
                }
            }
        }

        public void ResetSleepState()
        {
            bool wasAwake = m_IsAwake;
            m_Agitation = 0f;
            m_TimeSinceLastNoise = 0f;
            m_IsAwake = false;

            AgitationChanged?.Invoke(0f);
            if (wasAwake)
            {
                ChildCalmedDown?.Invoke();
            }
        }

        private void HandleNoiseEmitted(NoiseEvent noiseEvent)
        {
            float attenuation = 1f;
            if (useDistanceAttenuation && listenerOrigin != null)
            {
                float distance = Vector3.Distance(listenerOrigin.position, noiseEvent.Origin);
                if (distance >= noiseEvent.Radius)
                {
                    return;
                }

                attenuation = 1f - Mathf.Clamp01(distance / noiseEvent.Radius);
            }

            float agitationDelta = noiseEvent.Intensity * agitationPerIntensity * attenuation;
            if (agitationDelta <= 0f)
            {
                return;
            }

            m_TimeSinceLastNoise = 0f;
            float previous = m_Agitation;
            m_Agitation = Mathf.Clamp(m_Agitation + agitationDelta, 0f, maxAgitation);

            if (!Mathf.Approximately(previous, m_Agitation))
            {
                AgitationChanged?.Invoke(m_Agitation);
            }

            if (!m_IsAwake && m_Agitation >= wakeThreshold)
            {
                m_IsAwake = true;
                ChildWokeUp?.Invoke(noiseEvent);
            }
        }

        private void OnValidate()
        {
            maxAgitation = Mathf.Max(1f, maxAgitation);
            wakeThreshold = Mathf.Clamp(wakeThreshold, 1f, maxAgitation);
            rearmThreshold = Mathf.Clamp(rearmThreshold, 0f, wakeThreshold);
        }
    }
}
