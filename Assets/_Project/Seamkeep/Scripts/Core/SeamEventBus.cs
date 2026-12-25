using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seamkeep.Core
{
    // =========================================================================
    // SEAMKEEP Phase 4R-1.5B -> Phase 10 Core Strongly-Typed Struct Events
    // Zero boxing, zero heap allocations per Publish!
    // =========================================================================

    public readonly struct SeamInteractableFocusedEvent
    {
        public readonly string id;
        public readonly string promptLabel;
        public readonly string promptKey;
        public readonly Vector3 worldAnchor;
        public readonly bool isHold;
        public readonly float holdProgress;
        public readonly bool canInteract;

        public bool HasTarget => !string.IsNullOrEmpty(id);

        public SeamInteractableFocusedEvent(
            string id,
            string promptLabel,
            string promptKey,
            Vector3 worldAnchor,
            bool isHold,
            float holdProgress,
            bool canInteract)
        {
            this.id = id ?? string.Empty;
            this.promptLabel = promptLabel ?? string.Empty;
            this.promptKey = promptKey ?? string.Empty;
            this.worldAnchor = worldAnchor;
            this.isHold = isHold;
            this.holdProgress = Mathf.Clamp01(holdProgress);
            this.canInteract = canInteract;
        }

        public static readonly SeamInteractableFocusedEvent Empty = new SeamInteractableFocusedEvent(
            string.Empty, string.Empty, string.Empty, Vector3.zero, false, 0f, false);
    }

    public readonly struct SeamWorldFlagChangedEvent
    {
        public readonly string flagId;
        public readonly bool value;

        public SeamWorldFlagChangedEvent(string flagId, bool value)
        {
            this.flagId = flagId ?? string.Empty;
            this.value = value;
        }
    }

    public readonly struct SeamQuietModeChangedEvent
    {
        public readonly bool isResting;
        public readonly string perchId;

        public SeamQuietModeChangedEvent(bool isResting, string perchId)
        {
            this.isResting = isResting;
            this.perchId = perchId ?? string.Empty;
        }
    }

    public readonly struct SeamScrapCollectedEvent
    {
        public readonly string scrapId;
        public readonly int newTotal;

        public SeamScrapCollectedEvent(string scrapId, int newTotal)
        {
            this.scrapId = scrapId ?? string.Empty;
            this.newTotal = newTotal;
        }
    }

    public readonly struct SeamMoodChangedEvent
    {
        public readonly int moodIndex;
        public readonly string moodName;

        public SeamMoodChangedEvent(int moodIndex, string moodName)
        {
            this.moodIndex = moodIndex;
            this.moodName = moodName ?? string.Empty;
        }
    }

    public readonly struct SeamStoryChapterChangedEvent
    {
        public readonly int storyChapterIndex;
        public readonly string storyBeatId;

        public SeamStoryChapterChangedEvent(int storyChapterIndex, string storyBeatId)
        {
            this.storyChapterIndex = storyChapterIndex;
            this.storyBeatId = storyBeatId ?? string.Empty;
        }
    }

    public readonly struct SeamSquadRallyEvent
    {
        public readonly SeamRallyCommand command;
        public readonly Vector3 targetWorldPoint;
        public readonly Vector3 leaderForward;
        public readonly string zoneId;

        public SeamSquadRallyEvent(
            SeamRallyCommand command,
            Vector3 targetWorldPoint,
            Vector3 leaderForward,
            string zoneId)
        {
            this.command = command;
            this.targetWorldPoint = targetWorldPoint;
            this.leaderForward = leaderForward;
            this.zoneId = zoneId ?? string.Empty;
        }
    }

    public readonly struct SeamSettingsChangedEvent
    {
        public readonly SeamkeepFrameRateMode frameRateMode;
        public readonly SeamDofQualityMode dofMode;
        public readonly bool enableSubtleMotionBlur;
        public readonly float masterVolume;
        public readonly float musicVolume;
        public readonly float sfxVolume;

        public SeamSettingsChangedEvent(
            SeamkeepFrameRateMode frameRateMode,
            SeamDofQualityMode dofMode,
            bool enableSubtleMotionBlur,
            float masterVolume,
            float musicVolume,
            float sfxVolume)
        {
            this.frameRateMode = frameRateMode;
            this.dofMode = dofMode;
            this.enableSubtleMotionBlur = enableSubtleMotionBlur;
            this.masterVolume = masterVolume;
            this.musicVolume = musicVolume;
            this.sfxVolume = sfxVolume;
        }
    }

    /// <summary>
    /// Zero-GC strongly-typed struct EventBus for SEAMKEEP (Phase 4R-1.5B -> Phase 10).
    /// Uses generic static channels with flat arrays (zero boxing, zero enumerator allocations,
    /// re-entrancy safe, and clean Domain-Reload-Off reset via ClearAll()).
    /// </summary>
    public static class SeamEventBus
    {
        private static readonly List<Action> ResetCallbacks = new List<Action>(16);

        private static class Channel<T> where T : struct
        {
            private static Action<T>[] _handlers = new Action<T>[8];
            private static int _count;
            private static int _publishDepth;
            private static bool _needsCompact;
            private static bool _registeredForReset;

            public static int Count
            {
                get
                {
                    int active = 0;
                    for (int i = 0; i < _count; i++)
                    {
                        if (_handlers[i] != null) active++;
                    }
                    return active;
                }
            }

            public static void Subscribe(Action<T> handler)
            {
                if (handler == null) return;

                if (!_registeredForReset)
                {
                    _registeredForReset = true;
                    ResetCallbacks.Add(Clear);
                }

                // Prevent duplicate registration
                for (int i = 0; i < _count; i++)
                {
                    if (_handlers[i] == handler) return;
                }

                if (_count >= _handlers.Length)
                {
                    int newCap = _handlers.Length * 2;
                    Action<T>[] grown = new Action<T>[newCap];
                    Array.Copy(_handlers, grown, _count);
                    _handlers = grown;
                }

                _handlers[_count++] = handler;
            }

            public static void Unsubscribe(Action<T> handler)
            {
                if (handler == null) return;

                for (int i = 0; i < _count; i++)
                {
                    if (_handlers[i] == handler)
                    {
                        _handlers[i] = null;
                        if (_publishDepth > 0)
                        {
                            _needsCompact = true;
                        }
                        else
                        {
                            Compact();
                        }
                        return;
                    }
                }
            }

            public static void Publish(in T evt)
            {
                int snapshotCount = _count;
                if (snapshotCount == 0) return;

                _publishDepth++;
                try
                {
                    for (int i = 0; i < snapshotCount; i++)
                    {
                        Action<T> h = _handlers[i];
                        if (h != null)
                        {
                            h.Invoke(evt);
                        }
                    }
                }
                finally
                {
                    _publishDepth--;
                    if (_publishDepth == 0 && _needsCompact)
                    {
                        Compact();
                    }
                }
            }

            public static void Clear()
            {
                Array.Clear(_handlers, 0, _handlers.Length);
                _count = 0;
                _publishDepth = 0;
                _needsCompact = false;
            }

            private static void Compact()
            {
                int write = 0;
                for (int read = 0; read < _count; read++)
                {
                    Action<T> h = _handlers[read];
                    if (h != null)
                    {
                        _handlers[write++] = h;
                    }
                }

                for (int i = write; i < _count; i++)
                {
                    _handlers[i] = null;
                }

                _count = write;
                _needsCompact = false;
            }
        }

        public static void Subscribe<T>(Action<T> handler) where T : struct
        {
            Channel<T>.Subscribe(handler);
        }

        public static void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            Channel<T>.Unsubscribe(handler);
        }

        public static void Publish<T>(in T evt) where T : struct
        {
            Channel<T>.Publish(in evt);
        }

        public static int GetSubscriberCount<T>() where T : struct
        {
            return Channel<T>.Count;
        }

        public static void ClearAll()
        {
            for (int i = 0; i < ResetCallbacks.Count; i++)
            {
                ResetCallbacks[i]?.Invoke();
            }
        }
    }
}
