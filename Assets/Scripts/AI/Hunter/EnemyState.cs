using UnityEngine;

namespace MyGame.AI
{
    /// <summary>
    /// Base class for all states in the Finite State Machine.
    /// Handles the actual execution of behaviors chosen by the Utility system.
    /// </summary>
    public abstract class EnemyState : MonoBehaviour
    {
        protected EnemyController controller;
        protected EnemyBlackboard blackboard;
        protected EnemyStateMachine stateMachine;

        public virtual void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            this.controller = controller;
            this.blackboard = blackboard;
            this.stateMachine = stateMachine;
        }

        public virtual void Enter() { }
        public virtual void UpdateState() { }
        public virtual void FixedUpdateState() { }
        public virtual void Exit() { }
    }
}