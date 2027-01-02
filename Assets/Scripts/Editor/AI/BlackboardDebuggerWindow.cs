#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using MyGame.AI;
using System.Collections.Generic;

namespace MyGame.AI.EditorTools
{
    public class BlackboardDebuggerWindow : EditorWindow
    {
        private Vector2 scrollPos;
        private bool showGlobal = true;
        private Dictionary<EnemyBlackboard, bool> enemyFoldouts = new Dictionary<EnemyBlackboard, bool>();

        [MenuItem("Window/AI/Blackboard Debugger")]
        public static void OpenWindow()
        {
            var window = GetWindow<BlackboardDebuggerWindow>();
            window.titleContent = new GUIContent(MyGame.UI.ProjectInfo.Title("Blackboard Debugger"));
            window.Show();
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying)
            {
                Repaint(); // Refresh live
            }
        }

        private void OnGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Blackboard data is only available during Play Mode.", MessageType.Info);
                return;
            }

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            DrawGlobalBlackboard();
            EditorGUILayout.Space(10);
            DrawLocalBlackboards();

            EditorGUILayout.EndScrollView();
        }

        private void DrawGlobalBlackboard()
        {
            DirectorAI director = FindObjectOfType<DirectorAI>();
            if (director != null && director.globalBlackboard != null)
            {
                showGlobal = EditorGUILayout.Foldout(showGlobal, "GLOBAL BLACKBOARD (Director)", true, EditorStyles.foldoutHeader);
                if (showGlobal)
                {
                    EditorGUI.indentLevel++;
                    GUI.enabled = false; // Read-only

                    EditorGUILayout.LabelField("Tension", director.globalBlackboard.GetData("Tension", 0f).ToString("F2"));
                    EditorGUILayout.LabelField("PlayerStress", director.globalBlackboard.GetData("PlayerStress", 0f).ToString("F2"));

                    // Specific direct values from Director if needed/requested
                    EditorGUILayout.LabelField("TimeSinceSafety", director.timeSinceSafety.ToString("F2"));
                    EditorGUILayout.LabelField("RecentChases", director.recentChases.ToString());

                    GUI.enabled = true;
                    EditorGUI.indentLevel--;
                }
            }
            else
            {
                EditorGUILayout.HelpBox("No DirectorAI with globalBlackboard found.", MessageType.Warning);
            }
        }

        private void DrawLocalBlackboards()
        {
            EnemyBlackboard[] localBoards = FindObjectsOfType<EnemyBlackboard>();

            foreach (var board in localBoards)
            {
                // Skip the global blackboard if it happens to be grabbed
                DirectorAI director = board.GetComponent<DirectorAI>();
                if (director != null) continue;

                if (!enemyFoldouts.ContainsKey(board))
                {
                    enemyFoldouts[board] = true;
                }

                enemyFoldouts[board] = EditorGUILayout.Foldout(enemyFoldouts[board], $"LOCAL: {board.gameObject.name}", true, EditorStyles.foldoutHeader);

                if (enemyFoldouts[board])
                {
                    EditorGUI.indentLevel++;
                    GUI.enabled = false;

                    // Standard AI keys we typically track
                    EditorGUILayout.LabelField("Suspicion", board.GetData("Suspicion", 0f).ToString("F2"));
                    EditorGUILayout.LabelField("SawPlayer", board.GetData("SawPlayer", false).ToString());
                    EditorGUILayout.LabelField("HeardNoise", board.GetData("HeardNoise", false).ToString());

                    Vector3 pos = board.GetData("LastKnownPlayerPosition", Vector3.zero);
                    EditorGUILayout.LabelField("LastKnownPlayerPos", pos.ToString());

                    EditorGUILayout.LabelField("CurrentState", board.GetData("CurrentState", "None"));
                    EditorGUILayout.LabelField("CurrentUtilityScore", board.GetData("CurrentUtilityScore", 0f).ToString("F2"));

                    GUI.enabled = true;
                    EditorGUI.indentLevel--;
                }
            }
        }
    }
}
#endif
