using System.Collections.Generic;
using UnityEngine;

namespace BedroomDoll.Systems
{
    /// <summary>
    /// Contract for world-space light sources that illuminate an area for stealth and gameplay checks.
    /// </summary>
    public interface ILightZone
    {
        bool IsLit { get; }
        Vector3 Position { get; }
        float Radius { get; }
        float Intensity { get; }
        bool ContainsPoint(Vector3 point);
    }

    /// <summary>
    /// Centralized active registry for ILightZone instances (matching GrappleAnchor.ActiveAnchors).
    /// </summary>
    public static class LightZoneRegistry
    {
        private static readonly List<ILightZone> s_ActiveZones = new List<ILightZone>(16);

        public static IReadOnlyList<ILightZone> ActiveZones => s_ActiveZones;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_ActiveZones.Clear();
        }

        public static void Register(ILightZone zone)
        {
            if (zone == null || s_ActiveZones.Contains(zone))
            {
                return;
            }

            s_ActiveZones.Add(zone);
        }

        public static void Unregister(ILightZone zone)
        {
            if (zone == null)
            {
                return;
            }

            s_ActiveZones.Remove(zone);
        }

        public static bool IsPointLit(Vector3 point)
        {
            return TryGetLitZoneAt(point, out _);
        }

        public static bool TryGetLitZoneAt(Vector3 point, out ILightZone litZone)
        {
            for (int i = 0; i < s_ActiveZones.Count; i++)
            {
                ILightZone zone = s_ActiveZones[i];
                if (zone == null || (zone is Object unityObj && unityObj == null))
                {
                    continue;
                }

                if (zone.IsLit && zone.ContainsPoint(point))
                {
                    litZone = zone;
                    return true;
                }
            }

            litZone = null;
            return false;
        }
    }
}
