using System;
using UnityEngine;

namespace BedroomDoll.Systems
{
    public enum NoiseSourceType
    {
        Footstep,
        Landing,
        PropImpact,
        Switch
    }

    /// <summary>
    /// Immutable payload describing a gameplay noise impulse in 10x-scale world space.
    /// </summary>
    public readonly struct NoiseEvent
    {
        public Vector3 Origin { get; }
        public float Radius { get; }
        public float Intensity { get; }
        public NoiseSourceType SourceType { get; }
        public GameObject Source { get; }
        public float Timestamp { get; }

        public NoiseEvent(
            Vector3 origin,
            float radius,
            float intensity,
            NoiseSourceType sourceType,
            GameObject source,
            float timestamp)
        {
            Origin = origin;
            Radius = radius;
            Intensity = intensity;
            SourceType = sourceType;
            Source = source;
            Timestamp = timestamp;
        }
    }

    /// <summary>
    /// Centralized static event bus for gameplay noise events.
    /// </summary>
    public static class NoiseSystem
    {
        public static event Action<NoiseEvent> NoiseEmitted;

        public static NoiseEvent? LastEvent { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            NoiseEmitted = null;
            LastEvent = null;
        }

        public static void Emit(
            Vector3 origin,
            float radius,
            float intensity,
            NoiseSourceType sourceType,
            GameObject source = null)
        {
            if (radius <= 0f || intensity <= 0f)
            {
                return;
            }

            NoiseEvent noiseEvent = new NoiseEvent(
                origin,
                radius,
                intensity,
                sourceType,
                source,
                Time.time);

            LastEvent = noiseEvent;
            NoiseEmitted?.Invoke(noiseEvent);
        }
    }
}
