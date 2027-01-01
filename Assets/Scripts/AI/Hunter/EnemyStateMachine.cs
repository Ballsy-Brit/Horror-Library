using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.AI
{
    /// <summary>
    /// Executes the current State and handles transitions between states.
    /// This is the muscle layer beneath the Utility brain.
    /// </summary>
    public class EnemyStateMachine : MonoBehaviour
    {
        private EnemyState currentState;
        private Dictionary<Type, EnemyState> states = new Dictionary<Type, EnemyState>();
        private EnemyBlackboard blackboard;

        public void Initialize(EnemyController controller, EnemyBlackboard blackboard)
        {
            this.blackboard = blackboard;

            // Gather existing states
            EnemyState[] foundStates = GetComponentsInChildren<EnemyState>();
            foreach (var state in foundStates)
            {
                state.Initialize(controller, blackboard, this);
                states[state.GetType()] = state;
            }

            // --- AUTO-INJECT MISSING STATES FROM GRAPH ---  
            if (controller.behaviorGraph != null && controller.behaviorGraph.nodes != null)
            {
                foreach (var node in controller.behaviorGraph.nodes)
                {
                    if (node == null) continue;

                    Type requiredType = node.StateToExecute;
                    if (requiredType != null && !states.ContainsKey(requiredType))
                    {
                        // Add the component physically at runtime
                        EnemyState newState = gameObject.AddComponent(requiredType) as EnemyState;
                        if (newState != null)
                        {
                            newState.Initialize(controller, blackboard, this);
                            states[requiredType] = newState;
                        }
                    }
                }
            }
        }

        public void ChangeState(Type newStateType)
        {
            if (newStateType == null) return;
            if (currentState != null && currentState.GetType() == newStateType) return;

            if (states.TryGetValue(newStateType, out EnemyState nextState))
            {
                if (currentState != null)
                {
                    currentState.Exit();
                }

                currentState = nextState;
                currentState.Enter();

                // Record the state change to the blackboard for debugging and UI
                if (blackboard != null)
                {
                    blackboard.SetData("CurrentState", newStateType.Name);
                }

                Debug.Log($"[EnemyStateMachine] Changed state to {newStateType.Name} on {gameObject.name}");
            }
            else
            {
                Debug.LogWarning($"[EnemyStateMachine] State {newStateType.Name} not found on {gameObject.name}.");
            }
        }

        public void UpdateStateMachine()
        {
            if (currentState != null)
            {
                currentState.UpdateState();
            }
        }

        public void FixedUpdateStateMachine()
        {
            if (currentState != null)
            {
                currentState.FixedUpdateState();
            }
        }

        public EnemyState CurrentState => currentState;
    }
}