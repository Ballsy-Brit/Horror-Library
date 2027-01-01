using System.Collections.Generic;
using UnityEngine;

namespace MyGame.AI.Graph
{
    [CreateAssetMenu(fileName = "NewEnemyBehaviorGraph", menuName = "AI/Enemy Behavior Graph")]
    public class EnemyBehaviorGraph : ScriptableObject
    {
        public List<BehaviorNode> nodes = new List<BehaviorNode>();

        public BehaviorNode CreateNode(System.Type type)
        {
            BehaviorNode node = ScriptableObject.CreateInstance(type) as BehaviorNode;
            if (node != null)
            {
                node.name = type.Name;
                node.nodeTitle = type.Name;
                nodes.Add(node);
            }
            return node;
        }

        public void DeleteNode(BehaviorNode node)
        {
            if (nodes.Contains(node))
            {
                nodes.Remove(node);
            }
        }
    }
}
