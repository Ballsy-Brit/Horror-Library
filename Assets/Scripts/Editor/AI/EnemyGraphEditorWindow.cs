#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor.Callbacks;
using MyGame.AI.Graph;

namespace MyGame.AI.EditorTools
{
    public class EnemyGraphEditorWindow : EditorWindow
    {
        private EnemyBehaviorGraphView graphView;
        private EnemyBehaviorGraph currentGraph;

        [MenuItem("Window/AI/Enemy Graph Editor")]
        public static void OpenWindow()
        {
            var window = GetWindow<EnemyGraphEditorWindow>();
            window.titleContent = new GUIContent(MyGame.UI.ProjectInfo.Title("Enemy Graph Editor"));
            window.Show();
        }

        [OnOpenAsset(1)]
        public static bool OnOpenAsset(int instanceID, int line)
        {
            var graphAsset = EditorUtility.InstanceIDToObject(instanceID) as EnemyBehaviorGraph;
            if (graphAsset != null)
            {
                OpenWindow();
                var window = GetWindow<EnemyGraphEditorWindow>();
                window.LoadGraph(graphAsset);
                return true;
            }
            return false;
        }

        private void OnEnable()
        {
            ConstructGraphView();
        }

        private void ConstructGraphView()
        {
            if (graphView != null)
            {
                rootVisualElement.Remove(graphView);
            }

            graphView = new EnemyBehaviorGraphView(this)
            {
                name = "Enemy Graph View"
            };

            graphView.StretchToParentSize();
            rootVisualElement.Add(graphView);
        }

        public void LoadGraph(EnemyBehaviorGraph graph)
        {
            currentGraph = graph;
            graphView?.PopulateView(currentGraph);
        }

        private void OnSelectionChange()
        {
            if (Selection.activeObject is EnemyBehaviorGraph graph)
            {
                LoadGraph(graph);
            }
        }
    }
}
#endif
