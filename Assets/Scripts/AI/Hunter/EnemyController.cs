using System;
using UnityEngine;
using MyGame.Audio;
using MyGame.Interaction;

namespace MyGame.AI
{
    /// <summary>
    /// The core hub for an individual enemy.
    /// Ties together the Blackboard, UtilitySelector, and StateMachine.
    /// </summary>
    [RequireComponent(typeof(EnemyStateMachine))]
    [RequireComponent(typeof(UtilitySelector))]
    public class EnemyController : MonoBehaviour
    {
        public enum MovementMode
        {
            Idle = 0,
            Patrol = 1,
            Investigate = 2,
            Chase = 3,
            Search = 4
        }

        [Tooltip("Local blackboard for this specific enemy (optional, can just use global via Director).")]
        public EnemyBlackboard localBlackboard;

        [Tooltip("How often (in seconds) the Utility brain evaluates actions. Helps performance.")]
        public float decisionTickRate = 0.25f;

        [Header("Suspicion Decay")]
        [Tooltip("How fast suspicion decreases per second when not actively hearing or seeing the player (0 = no decay).")]
        [Range(0f, 100f)]
        public float suspicionDecayRate = 10f;

        [Header("Brain Graph (The Logic Map)")]
        public AI.Graph.EnemyBehaviorGraph behaviorGraph;

        [Header("Scene Data (For Graph Nodes)")]
        [Tooltip("Waypoints for Patrol Nodes.")]
        public Transform[] patrolPoints;

        [Header("Door Interaction")]
        [Tooltip("If true, the enemy will automatically open interactive doors in its path.")]
        public bool canOpenDoors = false;
        [Tooltip("How far ahead the enemy looks to open a door.")]
        public float doorCheckRadius = 1.5f;

        [Header("Footstep Audio")]
        [Tooltip("AudioEvent component for playing footsteps purely for the player.")]
        public FMODUnity.EventReference baseFootstepClip;
        [Tooltip("Interval between steps (in seconds) when moving at the referenceMoveSpeed.")]
        public float baseFootstepInterval = 0.5f;
        [Tooltip("The designated 'Patrol' movement speed used as a baseline to scale the footstep interval.")]
        public float referenceMoveSpeed = 2f;
        [Tooltip("Random volume multiplier applied to each footstep.")]
        [Range(0.1f, 1f)] public float footstepVolume = 1f;

        [Header("Trigger Mode Settings")]
        [Tooltip("If true, the AI will remain entirely dormant until Activated by a trigger.")]
        public bool waitForTrigger = false;
        private bool isTriggerActivated = false;

        private UtilitySelector utilitySelector;
        private EnemyStateMachine stateMachine;
        private float lastDecisionTime;
        private bool decisionRequested = false;
        private AI.Graph.BehaviorNode currentActiveNode;
        private string lastActiveBGMTrackId = "";

        private bool lastHeardNoise = false;
        private float lastSuspicion = 0f;
        private bool isCommittedToInvestigation = false;

        // Footstep tracking
        private bool isCurrentlyMoving = false;
        private float currentMoveSpeed = 0f;
        private float footstepTimer = 0f;
        private MovementMode currentMovementMode = MovementMode.Idle;

        // FIX: cached reference — no more GetComponentInChildren every frame
        private EnemyAnimatorDriver animatorDriver;

        // Dedicated EventInstance for state-specific looping clips.
        private FMOD.Studio.EventInstance stateEventInstance;
        private AI.Graph.BehaviorNode lastAudioNode = null;

        private void Awake()
        {
            utilitySelector = GetComponent<UtilitySelector>();
            stateMachine = GetComponent<EnemyStateMachine>();

            if (localBlackboard == null)
                localBlackboard = gameObject.AddComponent<EnemyBlackboard>();

            animatorDriver = GetComponentInChildren<EnemyAnimatorDriver>();

            if (animatorDriver == null)
                Debug.LogWarning("[EnemyController] No EnemyAnimatorDriver found in children.");
        }

        private void OnDestroy()
        {
            if (stateEventInstance.isValid())
            {
                stateEventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                stateEventInstance.release();
            }
        }

        private void Start()
        {
            stateMachine.Initialize(this, localBlackboard);
        }

        private void Update()
        {
            if (waitForTrigger && !isTriggerActivated) return;

            ApplySuspicionDecay();

            bool reachedInvestigationPoint = localBlackboard.GetData<bool>("ReachedInvestigationPoint", false);
            if (isCommittedToInvestigation && reachedInvestigationPoint)
                isCommittedToInvestigation = false;

            bool shouldForceDecision = CheckForCriticalEvents();
            // A chase is committed: only ChaseState can ask to re-evaluate it (after losing the player).
            bool skipDecisionTick = CurrentStateType == typeof(ChaseState)
                ? !decisionRequested
                : isCommittedToInvestigation && !reachedInvestigationPoint;

            if (shouldForceDecision || (!skipDecisionTick && Time.time >= lastDecisionTime + decisionTickRate))
            {
                lastDecisionTime = Time.time;
                decisionRequested = false;
                MakeDecision();
            }

            stateMachine.UpdateStateMachine();
            HandleFootsteps();
            HandleDoors();
            HandleStateBGM();
            HandleStateAudio();
        }

        private void FixedUpdate()
        {
            if (waitForTrigger && !isTriggerActivated) return;
            stateMachine.FixedUpdateStateMachine();
        }

        // ─────────────────────────────────────────────────────────────────
        //  Public API
        // ─────────────────────────────────────────────────────────────────

        public void SetMovementMode(MovementMode mode, float speed, bool isMoving)
        {
            currentMovementMode = mode;
            isCurrentlyMoving = isMoving;
            currentMoveSpeed = speed;

            if (animatorDriver != null)
            {
                animatorDriver.SetMovementMode((EnemyAnimatorDriver.MovementMode)mode, speed);
            }
        }

        public void TriggerPatrolStop()
        {
            animatorDriver?.PlayPatrolStop();
        }

        public void TriggerTurnAround()
        {
            animatorDriver?.PlayTurnAround();
        }

        public void ForceDecision()
        {
            lastDecisionTime = 0f;
            decisionRequested = true;
        }

        public void ActivateTriggerMode()
        {
            if (waitForTrigger)
                isTriggerActivated = true;
        }

        public void DeactivateTriggerMode()
        {
            if (!waitForTrigger) return;

            isTriggerActivated = false;

            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }

            SetMovementMode(MovementMode.Idle, 0f, false);
        }

        public MovementMode CurrentMovementMode => currentMovementMode;
        /// <summary>True while waiting for a trigger to wake it.</summary>
        public bool IsDormant => waitForTrigger && !isTriggerActivated;
        public Type CurrentStateType => stateMachine?.CurrentState?.GetType();
        public string CurrentStateName => CurrentStateType?.Name ?? string.Empty;
        public AI.Graph.BehaviorNode GetCurrentActiveNode() => currentActiveNode;

        // ─────────────────────────────────────────────────────────────────
        //  Private helpers
        // ─────────────────────────────────────────────────────────────────

        private void HandleDoors()
        {
            if (!canOpenDoors) return;

            Vector3 checkPivot = transform.position + transform.forward * (doorCheckRadius * 0.5f) + Vector3.up;
            Collider[] hitColliders = Physics.OverlapSphere(checkPivot, doorCheckRadius);

            foreach (var hitCollider in hitColliders)
            {
                InteractiveDoor door = hitCollider.GetComponentInParent<InteractiveDoor>();
                if (door != null) door.ForceOpen();
            }
        }

        private void HandleFootsteps()
        {
            if (baseFootstepClip.IsNull) return;

            float effectiveSpeed = currentMoveSpeed > 0f ? currentMoveSpeed : referenceMoveSpeed;

            if (isCurrentlyMoving)
            {
                float speedMultiplier = referenceMoveSpeed > 0f ? (effectiveSpeed / referenceMoveSpeed) : 1f;
                footstepTimer -= Time.deltaTime * speedMultiplier;

                if (footstepTimer <= 0f)
                {
                    PlayFootstep();
                    footstepTimer = baseFootstepInterval;
                }
            }
            else
            {
                footstepTimer = baseFootstepInterval;
            }
        }

        private void PlayFootstep()
        {
            if (baseFootstepClip.IsNull) return;

            float pitch = currentActiveNode != null
                ? currentActiveNode.nodeAudioPitch
                : 1f;

            FMOD.Studio.EventInstance footstepInst = FMODUnity.RuntimeManager.CreateInstance(baseFootstepClip);
            FMODUnity.RuntimeManager.AttachInstanceToGameObject(footstepInst, transform, GetComponent<Rigidbody>());
            footstepInst.setVolume(footstepVolume);
            footstepInst.setPitch(pitch + UnityEngine.Random.Range(-0.05f, 0.05f));
            footstepInst.start();
            footstepInst.release();
        }

        private void HandleStateAudio()
        {
            FMODUnity.EventReference desiredClip = new FMODUnity.EventReference();
            float desiredPitch = 1f;

            if (currentActiveNode != null &&
                currentActiveNode.stateSpecificFMODEvents != null &&
                currentActiveNode.stateSpecificFMODEvents.Count > 0)
            {
                if (currentActiveNode != lastAudioNode)
                {
                    int idx = UnityEngine.Random.Range(0, currentActiveNode.stateSpecificFMODEvents.Count);
                    desiredClip = currentActiveNode.stateSpecificFMODEvents[idx];
                }
                else
                {
                    // If we are already playing a clip from this node, we just keep whatever is in `stateEventInstance` playing.
                    // We don't bother setting `desiredClip` here, we just rely on lastAudioNode logic.
                }

                desiredPitch = currentActiveNode.nodeAudioPitch;
            }

            if (currentActiveNode != lastAudioNode)
            {
                lastAudioNode = currentActiveNode;

                if (stateEventInstance.isValid())
                {
                    stateEventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                    stateEventInstance.release();
                }

                if (!desiredClip.IsNull)
                {
                    stateEventInstance = FMODUnity.RuntimeManager.CreateInstance(desiredClip);
                    FMODUnity.RuntimeManager.AttachInstanceToGameObject(stateEventInstance, transform, GetComponent<Rigidbody>());
                    stateEventInstance.setPitch(desiredPitch);

                    if (currentActiveNode != null)
                    {
                        float normalizedVolume = Mathf.Clamp01(currentActiveNode.nodeAudioVolume / 100f);
                        stateEventInstance.setVolume(normalizedVolume);
                    }
                    else
                    {
                        stateEventInstance.setVolume(Mathf.Clamp01(footstepVolume));
                    }

                    stateEventInstance.start();
                }

                return;
            }

            // If staying in the same node:
            if (!desiredClip.IsNull && stateEventInstance.isValid())
            {
                FMOD.Studio.PLAYBACK_STATE pbState;
                stateEventInstance.getPlaybackState(out pbState);
                if (pbState == FMOD.Studio.PLAYBACK_STATE.STOPPED)
                {
                    stateEventInstance.start();
                }
            }
        }

        private void HandleStateBGM()
        {
            if (SoundManager.Instance == null) return;

            string desiredTrackId = "";

            if (currentActiveNode != null && !string.IsNullOrEmpty(currentActiveNode.stateSpecificBGMTrackId))
            {
                if (currentActiveNode.stateSpecificBGMContainer != null)
                {
                    desiredTrackId = SoundManager.Instance.InjectAndGetTrackId(
                        currentActiveNode.stateSpecificBGMContainer,
                        currentActiveNode.stateSpecificBGMTrackId);
                }
                else
                {
                    desiredTrackId = currentActiveNode.stateSpecificBGMTrackId;
                }
            }

            if (desiredTrackId == lastActiveBGMTrackId) return;

            if (!string.IsNullOrEmpty(lastActiveBGMTrackId))
            {
                SoundManager.Instance.StopBGM(lastActiveBGMTrackId, 0.5f);
            }

            if (!string.IsNullOrEmpty(desiredTrackId))
            {
                SoundManager.Instance.PlayBGM(desiredTrackId);
            }

            lastActiveBGMTrackId = desiredTrackId;
        }

        private void ApplySuspicionDecay()
        {
            if (localBlackboard == null || suspicionDecayRate <= 0f) return;

            bool heardNoise = localBlackboard.GetData<bool>("HeardNoise", false);
            bool sawPlayer = localBlackboard.GetData<bool>("SawPlayer", false);
            bool reachedPoint = localBlackboard.GetData<bool>("ReachedInvestigationPoint", false);

            if (reachedPoint && !heardNoise && !sawPlayer)
            {
                float s = localBlackboard.GetData<float>("Suspicion", 0f);
                s = Mathf.Max(0f, s - suspicionDecayRate * Time.deltaTime);
                localBlackboard.SetData("Suspicion", s);
            }
        }

        private bool CheckForCriticalEvents()
        {
            if (localBlackboard == null) return false;

            bool currentHeardNoise = localBlackboard.GetData<bool>("HeardNoise", false);
            float currentSuspicion = localBlackboard.GetData<float>("Suspicion", 0f);

            if (currentMovementMode == MovementMode.Chase)
            {
                lastHeardNoise = currentHeardNoise;
                lastSuspicion = currentSuspicion;
                return false;
            }

            if (currentHeardNoise && !lastHeardNoise)
            {
                lastHeardNoise = currentHeardNoise;
                return true;
            }

            const float criticalThreshold = 90f;
            if (currentSuspicion >= criticalThreshold && lastSuspicion < criticalThreshold)
            {
                lastSuspicion = currentSuspicion;
                return true;
            }

            const float alertThreshold = 75f;
            if (currentSuspicion >= alertThreshold && lastSuspicion < alertThreshold)
            {
                lastSuspicion = currentSuspicion;
                return true;
            }

            lastHeardNoise = currentHeardNoise;
            lastSuspicion = currentSuspicion;
            return false;
        }

        private void MakeDecision()
        {
            System.Type bestState = utilitySelector.GetBestState(localBlackboard, this, out AI.Graph.BehaviorNode activeNode);
            currentActiveNode = activeNode;

            if (bestState != null)
            {
                stateMachine.ChangeState(bestState);

                if (bestState == typeof(InvestigateState) || bestState == typeof(ChaseState))
                    isCommittedToInvestigation = true;
                else
                    isCommittedToInvestigation = false;
            }
        }
    }
}