using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Lightweight zero-GC runtime registry owned by SeamGameBootstrap tracking
    /// live ERD sockets by permanent socketId, active HouseZone ID, and Quiet Moment state.
    /// </summary>
    public sealed class SeamWorldStateRegistry
    {
        private readonly Dictionary<string, Component> _socketsById = new Dictionary<string, Component>(32, StringComparer.OrdinalIgnoreCase);

        public string ActiveZoneId { get; private set; } = "zone.bedroom";
        public bool IsInQuietMode { get; private set; }
        public string ActiveQuietPerchId { get; private set; } = string.Empty;
        public int RegisteredSocketCount => _socketsById.Count;

        public void SetActiveZone(string zoneId)
        {
            if (!string.IsNullOrWhiteSpace(zoneId))
            {
                ActiveZoneId = zoneId.Trim();
            }
        }

        public void RegisterSocket(string socketId, Component socketComponent)
        {
            if (string.IsNullOrWhiteSpace(socketId) || socketComponent == null) return;
            _socketsById[socketId.Trim()] = socketComponent;
        }

        public void UnregisterSocket(string socketId, Component socketComponent)
        {
            if (string.IsNullOrWhiteSpace(socketId)) return;
            string key = socketId.Trim();
            if (_socketsById.TryGetValue(key, out Component existing) && existing == socketComponent)
            {
                _socketsById.Remove(key);
            }
        }

        public bool TryGetSocket(string socketId, out Component socketComponent)
        {
            if (string.IsNullOrWhiteSpace(socketId))
            {
                socketComponent = null;
                return false;
            }
            return _socketsById.TryGetValue(socketId.Trim(), out socketComponent) && socketComponent != null;
        }

        public void SetQuietMode(bool resting, string perchId)
        {
            string normalizedPerch = resting && !string.IsNullOrWhiteSpace(perchId) ? perchId.Trim() : string.Empty;
            if (IsInQuietMode == resting && string.Equals(ActiveQuietPerchId, normalizedPerch, StringComparison.Ordinal))
            {
                return;
            }

            IsInQuietMode = resting;
            ActiveQuietPerchId = normalizedPerch;
            SeamEventBus.Publish(new SeamQuietModeChangedEvent(IsInQuietMode, ActiveQuietPerchId));
        }

        public void Reset()
        {
            _socketsById.Clear();
            ActiveZoneId = "zone.bedroom";
            IsInQuietMode = false;
            ActiveQuietPerchId = string.Empty;
        }
    }
}
