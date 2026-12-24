using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// Minimal, zero-GC, non-clipping control hint bar for the SEAMKEEP Sprint 1 Movement Gym.
    /// Uses built-in Texture2D.whiteTexture + cached GUIStyle/GUIContent (zero per-frame allocations).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamStudioHud : MonoBehaviour
    {
        [SerializeField] private SeamInputReader inputReader;

        private const string LockedHintText = "WASD Move  |  Shift Run  |  C / Ctrl Crouch  |  Space Jump / Climb  |  ESC Cursor";
        private const string UnlockedHintText = "Click View to Lock  |  WASD Move  |  Shift Run  |  C / Ctrl Crouch  |  Space Jump";

        private static readonly Color BarBgColor = new Color(0.11f, 0.10f, 0.09f, 0.78f);
        private static readonly Color BarBorderColor = new Color(0.92f, 0.84f, 0.70f, 0.25f);

        private GUIContent _lockedContent;
        private GUIContent _unlockedContent;
        private GUIStyle _labelStyle;

        private void Awake()
        {
            _lockedContent = new GUIContent(LockedHintText);
            _unlockedContent = new GUIContent(UnlockedHintText);
        }

        private void OnGUI()
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 14,
                    fontStyle = FontStyle.Normal,
                    wordWrap = false
                };
                _labelStyle.normal.textColor = new Color(0.96f, 0.93f, 0.86f, 1f);
            }

            bool locked = inputReader == null || inputReader.IsCursorLocked;
            GUIContent content = locked ? _lockedContent : _unlockedContent;

            float barWidth = Mathf.Min(Screen.width - 32f, 760f);
            float barHeight = 32f;
            float x = (Screen.width - barWidth) * 0.5f;
            float y = Screen.height - barHeight - 16f;
            Rect barRect = new Rect(x, y, barWidth, barHeight);
            Rect borderRect = new Rect(x - 1f, y - 1f, barWidth + 2f, barHeight + 2f);

            Color prevColor = GUI.color;
            GUI.color = BarBorderColor;
            GUI.DrawTexture(borderRect, Texture2D.whiteTexture);
            GUI.color = BarBgColor;
            GUI.DrawTexture(barRect, Texture2D.whiteTexture);
            GUI.color = prevColor;

            GUI.Label(barRect, content, _labelStyle);
        }
    }
}
