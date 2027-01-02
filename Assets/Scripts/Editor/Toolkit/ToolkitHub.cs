using System;
using System.Linq;
using System.Reflection;
using MyGame.UI;
using UnityEditor;
using UnityEngine;

namespace MyGame.Toolkit.EditorTools
{
    /// <summary>Every tool and demo in one place, titled with the current project's name.</summary>
    public class ToolkitHub : EditorWindow
    {
        static readonly (string label, string menu)[] Tools =
        {
            ("Level Tools", "Tools/Level Tools"),
            ("Vertex Paint", "Tools/Vertex Paint Tool"),
            ("Create Player", "Tools/Create/First Person Player"),
            ("Upgrade Player", "Tools/Create/Upgrade Existing Player"),
            ("Create NPC", "Tools/Create/NPC"),
            ("Create Hunter", "Tools/Create/Enemy - Hunter (advanced)"),
            ("Create Stalker", "Tools/Create/Enemy - Stalker"),
            ("UI Setup Wizard", "Tools/UI/Setup Wizard"),
            ("Enemy Graph", "Window/AI/Enemy Graph Editor"),
            ("Quest Starter Assets", "Tools/Quests/Create Starter Assets")
        };

        Vector2 scroll;

        [MenuItem("Tools/Toolkit Hub")]
        static void Open() => GetWindow<ToolkitHub>(ProjectInfo.Title("Toolkit"));

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label(ProjectInfo.Name, new GUIStyle(EditorStyles.boldLabel) { fontSize = 18 });

            using (new EditorGUILayout.VerticalScope("box"))
            {
                GUILayout.Label("Tools", EditorStyles.boldLabel);
                foreach (var (label, menu) in Tools)
                    if (GUILayout.Button(label)) EditorApplication.ExecuteMenuItem(menu);
            }

            using (new EditorGUILayout.VerticalScope("box"))
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                GUILayout.Label("Demo scenes (Assets/Demos)", EditorStyles.boldLabel);
                foreach (MethodInfo method in TypeCache.GetMethodsWithAttribute<DemoSceneAttribute>().OrderBy(m => m.Name))
                {
                    var demo = method.GetCustomAttribute<DemoSceneAttribute>();
                    if (GUILayout.Button(new GUIContent(demo.Title, demo.Description)))
                    {
                        EditorApplication.delayCall += () =>
                            DemoScenes.Build(demo.Title, (Action)Delegate.CreateDelegate(typeof(Action), method));
                    }
                    GUILayout.Label(demo.Description, EditorStyles.wordWrappedMiniLabel);
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
