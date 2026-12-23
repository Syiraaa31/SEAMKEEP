using BedroomDoll.Systems;
using UnityEngine;

namespace BedroomDoll.Interactions
{
    /// <summary>
    /// Physics prop that emits impact noise scaled by collision speed, with a startup settling
    /// grace period and per-prop cooldown. Compatible with Blender "PROP_Noisy_" naming.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NoisyProp : MonoBehaviour
    {
        [Header("Impact Noise Scaling (10x Scale)")]
        [Min(0f)] [SerializeField] private float minImpactSpeed = 1.8f;
        [Min(0.1f)] [SerializeField] private float maxImpactSpeed = 10f;
        [Min(0f)] [SerializeField] private float minNoiseRadius = 5f;
        [Min(0f)] [SerializeField] private float maxNoiseRadius = 16f;
        [Min(0f)] [SerializeField] private float minNoiseIntensity = 8f;
        [Min(0f)] [SerializeField] private float maxNoiseIntensity = 32f;

        [Header("Noise Spam Guards")]
        [Tooltip("Seconds after Awake/OnEnable during which initial settling collisions are ignored.")]
        [Min(0f)] [SerializeField] private float spawnGracePeriod = 0.75f;
        [Tooltip("Minimum seconds between noise emissions from this prop.")]
        [Min(0f)] [SerializeField] private float noiseCooldown = 0.45f;

        private float m_SpawnTime;
        private float m_LastNoiseTime = float.NegativeInfinity;

        private void Awake()
        {
            m_SpawnTime = Time.time;
        }

        private void OnEnable()
        {
            m_SpawnTime = Time.time;
        }

        private void OnCollisionEnter(Collision collision)
        {
            float now = Time.time;
            if (now - m_SpawnTime < spawnGracePeriod)
            {
                return;
            }

            if (now - m_LastNoiseTime < noiseCooldown)
            {
                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < minImpactSpeed)
            {
                return;
            }

            float t = maxImpactSpeed > minImpactSpeed
                ? Mathf.InverseLerp(minImpactSpeed, maxImpactSpeed, impactSpeed)
                : 1f;

            float radius = Mathf.Lerp(minNoiseRadius, maxNoiseRadius, t);
            float intensity = Mathf.Lerp(minNoiseIntensity, maxNoiseIntensity, t);
            Vector3 origin = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;

            m_LastNoiseTime = now;
            NoiseSystem.Emit(origin, radius, intensity, NoiseSourceType.PropImpact, gameObject);
        }

        private void OnValidate()
        {
            maxImpactSpeed = Mathf.Max(minImpactSpeed + 0.1f, maxImpactSpeed);
            maxNoiseRadius = Mathf.Max(minNoiseRadius, maxNoiseRadius);
            maxNoiseIntensity = Mathf.Max(minNoiseIntensity, maxNoiseIntensity);
        }
    }
}
