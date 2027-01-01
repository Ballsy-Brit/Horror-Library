#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;
using MyGame.AI.Graph;

namespace MyGame.AI.EditorTools
{
    public class EnemyBehaviorGraphView : GraphView
    {
        private EnemyGraphEditorWindow window;
        private EnemyBehaviorGraph currentGraph;

        public EnemyBehaviorGraphView(EnemyGraphEditorWindow editorWindow)
        {
            window = editorWindow;

            SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);

            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());

            var grid = new GridBackground();
            Insert(0, grid);
            grid.StretchToParentSize();
        }

        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
        {
            var compatiblePorts = new List<Port>();
            ports.ForEach((port) =>
            {
                if (startPort != port && startPort.node != port.node && startPort.direction != port.direction)
                {
                    compatiblePorts.Add(port);
                }
            });
            return compatiblePorts;
        }

        public void PopulateView(EnemyBehaviorGraph graph)
        {
            currentGraph = graph;

            graphViewChanged -= OnGraphViewChanged;
            DeleteElements(graphElements);
            graphViewChanged += OnGraphViewChanged;

            if (graph.nodes == null)
            {
                graph.nodes = new List<BehaviorNode>();
            }

            // Create nodes
            foreach (var node in graph.nodes)
            {
                CreateNodeView(node);
            }

            // Connect nodes
            foreach (var node in graph.nodes)
            {
                var parentView = GetNodeByGuid(node.guid) as BehaviorNodeView;
                if (parentView != null)
                {
                    foreach (var childGuid in node.childrenGuids)
                    {
                        var childView = GetNodeByGuid(childGuid) as BehaviorNodeView;
                        if (childView != null)
                        {
                            var edge = parentView.outputPort.ConnectTo(childView.inputPort);
                            AddElement(edge);
                        }
                    }
                }
            }
        }

        private GraphViewChange OnGraphViewChanged(GraphViewChange graphViewChange)
        {
            if (graphViewChange.elementsToRemove != null)
            {
                foreach (var elem in graphViewChange.elementsToRemove)
                {
                    if (elem is BehaviorNodeView nodeView)
                    {
                        if (currentGraph != null)
                        {
                            currentGraph.DeleteNode(nodeView.nodeData);
                            AssetDatabase.RemoveObjectFromAsset(nodeView.nodeData);
                            AssetDatabase.SaveAssets();
                        }
                    }

                    if (elem is Edge edge)
                    {
                        var parentView = edge.output.node as BehaviorNodeView;
                        var childView = edge.input.node as BehaviorNodeView;

                        if (parentView != null && childView != null)
                        {
                            parentView.nodeData.childrenGuids.Remove(childView.nodeData.guid);
                            EditorUtility.SetDirty(parentView.nodeData);
                        }
                    }
                }
            }

            if (graphViewChange.edgesToCreate != null)
            {
                foreach (var edge in graphViewChange.edgesToCreate)
                {
                    var parentView = edge.output.node as BehaviorNodeView;
                    var childView = edge.input.node as BehaviorNodeView;

                    if (parentView != null && childView != null)
                    {
                        if (!parentView.nodeData.childrenGuids.Contains(childView.nodeData.guid))
                        {
                            parentView.nodeData.childrenGuids.Add(childView.nodeData.guid);
                            EditorUtility.SetDirty(parentView.nodeData);
                        }
                    }
                }
            }

            return graphViewChange;
        }

        public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
        {
            base.BuildContextualMenu(evt);

            if (currentGraph == null) return;

            var types = TypeCache.GetTypesDerivedFrom<BehaviorNode>();
            foreach (var type in types)
            {
                evt.menu.AppendAction($"Create Node/{type.Name}", (a) => CreateNode(type, evt.localMousePosition));
            }
        }

        private void CreateNode(Type type, Vector2 position)
        {
            if (currentGraph == null) return;

            BehaviorNode node = currentGraph.CreateNode(type);
            node.position = position;

            AssetDatabase.AddObjectToAsset(node, currentGraph);
            EditorUtility.SetDirty(currentGraph);
            AssetDatabase.SaveAssets();

            CreateNodeView(node);
        }

        private void CreateNodeView(BehaviorNode node)
        {
            var nodeView = new BehaviorNodeView(node);
            nodeView.SetPosition(new Rect(node.position, new Vector2(150, 100)));
            nodeView.onNodeMoved = () => 
            {
                EditorUtility.SetDirty(node);
            };
            AddElement(nodeView);
        }
    }

    public class BehaviorNodeView : Node
    {
        public BehaviorNode nodeData;
        public Port inputPort;
        public Port outputPort;
        public Action onNodeMoved;

        public BehaviorNodeView(BehaviorNode node)
        {
            this.nodeData = node;
            this.title = node.nodeTitle;
            this.viewDataKey = node.guid;

            style.left = node.position.x;
            style.top = node.position.y;

            CreateInputPort();
            CreateOutputPort();

            // Embed an inspector to draw the ScriptableObject's variables
            var editor = UnityEditor.Editor.CreateEditor(node);
            var inspectorElement = new UnityEditor.UIElements.InspectorElement(editor);

            var extensionContainer = this.extensionContainer;
            extensionContainer.Add(inspectorElement);
            RefreshExpandedState();

            // Note: Since we are embedding the Inspector, the generic textfield for title is redundant, 
            // as it will automatically be drawn by the inspector element.
        }

        private void CreateInputPort()
        {
            inputPort = InstantiatePort(Orientation.Vertical, Direction.Input, Port.Capacity.Multi, typeof(bool));
            inputPort.portName = "In";

            // To make vertical ports look correct, append them to the top block
            inputPort.style.alignItems = Align.Center;
            topContainer.Insert(0, inputPort);
        }

        private void CreateOutputPort()
        {
            outputPort = InstantiatePort(Orientation.Vertical, Direction.Output, Port.Capacity.Multi, typeof(bool));
            outputPort.portName = "Out";

            // Append to bottom block using the generic Node structure
            outputPort.style.alignItems = Align.Center;
            outputContainer.Add(outputPort);

            // Tweak the layout flex to ensure ports stay nicely vertical
            inputContainer.style.flexDirection = FlexDirection.Row;
            inputContainer.style.justifyContent = Justify.Center;

            outputContainer.style.flexDirection = FlexDirection.Row;
            outputContainer.style.justifyContent = Justify.Center;
        }

        public override void SetPosition(Rect newPos)
        {
            base.SetPosition(newPos);
            nodeData.position = new Vector2(newPos.xMin, newPos.yMin);
            onNodeMoved?.Invoke();
        }
    }
}
#endif
