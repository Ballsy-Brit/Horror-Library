using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MyGame.UI.EditorTools
{
    public class UIDebugWindow : EditorWindow
    {
        readonly List<string> stack = new List<string>();
        Vector2 scroll;

        [MenuItem("Tools/UI/Debug Window")]
        static void Open() { GetWindow<UIDebugWindow>(MyGame.UI.ProjectInfo.Title("UI Debug")); }

        void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }

        void OnGUI()
        {
            if (!Application.isPlaying) { EditorGUILayout.HelpBox("Enter Play mode.", MessageType.Info); return; }
            if (!UIManager.IsReady) { EditorGUILayout.HelpBox("UIManager is not ready. Is UIConfig in a Resources folder?", MessageType.Warning); return; }

            EditorGUILayout.LabelField("State", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("GameState.IsPaused", GameState.IsPaused.ToString());
            EditorGUILayout.LabelField("Time.timeScale", Time.timeScale.ToString("0.##"));
            EditorGUILayout.LabelField("AudioListener.pause", AudioListener.pause.ToString());
            EditorGUILayout.LabelField("Menu scene", UIManager.IsMenuScene.ToString());
            EditorGUILayout.LabelField("Cursor", Cursor.lockState + (Cursor.visible ? " (visible)" : " (hidden)"));

            UIManager.CopyStack(stack);
            EditorGUILayout.LabelField("Stack (bottom > top)", stack.Count == 0 ? "(empty)" : string.Join("  >  ", stack));

            var cfg = UIManager.Config;
            if (cfg != null && cfg.themes != null && cfg.themes.Count > 0)
            {
                var names = cfg.themes.Select(t => t != null ? t.name : "(none)").ToArray();
                int t = EditorGUILayout.Popup("Theme", Mathf.Max(0, UIManager.CurrentTheme), names);
                if (t != UIManager.CurrentTheme) UIManager.SetTheme(t);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Screens", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var id in UIManager.ScreenIds.ToList())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool open = UIManager.IsOpen(id);
                    EditorGUILayout.LabelField((open ? "● " : "○ ") + id);
                    if (GUILayout.Button("Open", GUILayout.Width(60))) UIManager.Open(id);
                    if (GUILayout.Button("Close", GUILayout.Width(60))) UIManager.Close(id);
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            if (GUILayout.Button("Force resume (close all + reset pause)", GUILayout.Height(26)))
            {
                UIManager.CloseAll();
                GameState.ResetAll();
            }
        }
    }
}
