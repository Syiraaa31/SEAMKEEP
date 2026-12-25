using System;
using Seamkeep.Core;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Seamkeep.World
{
    public enum SeamRoadmapPillar
    {
        CoreTraversal_4B3 = 0,
        DailyWorld_P5 = 1,
        WorkshopBase_P6 = 2,
        CoopWorld_P7 = 3,
        FreePlay_P8 = 4,
        CommanderView_P9 = 5
    }

    /// <summary>
    /// Base class for all Art-Agnostic ERD Semantic Sockets in SEAMKEEP.
    /// Lightweight, 0 B/frame GC (no Update loop), permanently keyed by human-readable
    /// socketId strings so artist environment packs can be swapped or rearranged in Scene View
    /// without ever breaking gameplay systems or Save/Load persistence.
    /// Automatically registers with SeamWorldStateRegistry and syncs persistent state via SeamSaveService.
    /// </summary>
    public abstract class SeamWorldSocketBase : MonoBehaviour
    {
        public const string ShowAllLabelsPrefKey = "Seamkeep_Sockets_ShowAllLabels";

        [Header("ERD Permanent Identity")]
        [Tooltip("Permanent human-readable Save/Load key (e.g. 'bedroom.stitch.fort_flap'). Must be unique in scene.")]
        [SerializeField] private string socketId = string.Empty;

        [Tooltip("Owning house zone ID (e.g. 'zone.bedroom', 'zone.hallway', 'zone.lookdev').")]
        [SerializeField] private string houseZoneId = "zone.bedroom";

        [SerializeField] private SeamRoadmapPillar pillarTag = SeamRoadmapPillar.CoreTraversal_4B3;

        [TextArea(1, 3)]
        [SerializeField] private string designerNote = string.Empty;

        [Header("Scene View Gizmo")]
        [SerializeField] private bool alwaysShowGizmo = true;

        private bool _isWorldFlagCompleted;

        public string SocketId => socketId;
        public string HouseZoneId => houseZoneId;
        public SeamRoadmapPillar PillarTag => pillarTag;
        public string DesignerNote => designerNote;
        public bool HasValidSocketId => !string.IsNullOrWhiteSpace(socketId);
        public bool IsWorldFlagCompleted => _isWorldFlagCompleted;

        protected abstract Color GizmoColor { get; }
        protected abstract string GizmoShortLabel { get; }

        public void ConfigureMetadata(string id, string zoneId, SeamRoadmapPillar pillar, string note)
        {
            socketId = id ?? string.Empty;
            houseZoneId = zoneId ?? "zone.bedroom";
            pillarTag = pillar;
            designerNote = note ?? string.Empty;
        }

        protected virtual void OnEnable()
        {
            if (!Application.isPlaying) return;

            if (HasValidSocketId)
            {
                SeamGameBootstrap.WorldState.RegisterSocket(socketId, this);
            }

            SeamEventBus.Subscribe<SeamWorldFlagChangedEvent>(HandleWorldFlagChanged);
            RefreshFromSaveState();
        }

        protected virtual void OnDisable()
        {
            if (!Application.isPlaying) return;

            SeamEventBus.Unsubscribe<SeamWorldFlagChangedEvent>(HandleWorldFlagChanged);
            if (HasValidSocketId && SeamGameBootstrap.IsInitialized)
            {
                SeamGameBootstrap.WorldState.UnregisterSocket(socketId, this);
            }
        }

        /// <summary>
        /// Queries SeamSaveService for this socket's permanent socketId and syncs local state.
        /// </summary>
        public void RefreshFromSaveState()
        {
            if (!Application.isPlaying || !HasValidSocketId) return;
            bool completed = SeamGameBootstrap.SaveService.HasFlag(socketId);
            _isWorldFlagCompleted = completed;
            OnWorldFlagSynced(completed);
        }

        private void HandleWorldFlagChanged(SeamWorldFlagChangedEvent evt)
        {
            if (!HasValidSocketId) return;
            if (!string.Equals(evt.flagId, socketId.Trim(), StringComparison.OrdinalIgnoreCase)) return;

            _isWorldFlagCompleted = evt.value;
            OnWorldFlagSynced(evt.value);
        }

        /// <summary>
        /// Override in concrete sockets to update persistent visuals/state when the matching save flag changes.
        /// </summary>
        protected virtual void OnWorldFlagSynced(bool completed) { }

        protected virtual void DrawSocketGizmoGeometry(bool selected)
        {
            Gizmos.DrawWireSphere(transform.position, selected ? 0.30f : 0.24f);
        }

        protected virtual Vector3 GetLabelOffset() => Vector3.up * 0.55f;

        private void OnDrawGizmos()
        {
            if (!alwaysShowGizmo) return;

            Color baseCol = GizmoColor;
            Vector3 pos = transform.position;

            // Clean minimal translucent dot & subtle wireframe marker when unselected (zero Scene View spam!)
            Gizmos.color = new Color(baseCol.r, baseCol.g, baseCol.b, 0.38f);
            Gizmos.DrawSphere(pos, 0.055f);
            Gizmos.color = new Color(baseCol.r, baseCol.g, baseCol.b, 0.26f);
            Gizmos.DrawWireSphere(pos, 0.14f);

#if UNITY_EDITOR
            if (EditorPrefs.GetBool(ShowAllLabelsPrefKey, false))
            {
                DrawSocketLabel(pos, baseCol, selected: false);
            }
#endif
        }

        private void OnDrawGizmosSelected()
        {
            Color baseCol = GizmoColor;
            Vector3 pos = transform.position;

            Gizmos.color = new Color(baseCol.r, baseCol.g, baseCol.b, 0.96f);
            Gizmos.DrawSphere(pos, 0.08f);
            Gizmos.DrawLine(pos, pos + transform.forward * 0.45f);
            DrawSocketGizmoGeometry(selected: true);

#if UNITY_EDITOR
            DrawSocketLabel(pos, baseCol, selected: true);
#endif
        }

#if UNITY_EDITOR
        private static GUIStyle _cachedLabelStyle;

        private void DrawSocketLabel(Vector3 pos, Color baseCol, bool selected)
        {
            string idLabel = HasValidSocketId ? socketId : "<UNASSIGNED socketId>";
            Vector3 labelPos = pos + GetLabelOffset();
            GUIStyle style = GetSceneLabelStyle(baseCol, selected);
            Handles.Label(labelPos, $"[{GizmoShortLabel}] {idLabel}", style);
        }

        private static GUIStyle GetSceneLabelStyle(Color accent, bool selected)
        {
            if (_cachedLabelStyle == null)
            {
                _cachedLabelStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 10,
                    alignment = TextAnchor.MiddleCenter
                };
            }

            _cachedLabelStyle.normal.textColor = selected
                ? Color.white
                : Color.Lerp(accent, Color.white, 0.35f);
            return _cachedLabelStyle;
        }
#endif
    }
}
