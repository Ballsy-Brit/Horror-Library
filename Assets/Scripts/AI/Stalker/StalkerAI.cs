using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class StalkerAI : MonoBehaviour
    {
        [Header("Behavior Settings")]
        [Tooltip("If true, the enemy waits until activated by a trigger to start hunting the player.")]
        [SerializeField] private bool triggerMode = false;

        [Header("Stalker Movement")]
        [Tooltip("How fast the stalker moves when not being watched.")]
        [SerializeField] private float moveSpeed = 10f;
        [Tooltip("High acceleration ensures the enemy doesn't slide or orbit past the player.")]
        [SerializeField] private float acceleration = 100f;
        [Tooltip("How close the enemy gets to the player before stopping (prevents circling).")]
        [SerializeField] private float stoppingDistance = 1.5f;

        [Header("Vision Mechanics")]
        [Tooltip("If the enemy is further than this distance, the player looking at them will NOT stop them.")]
        [SerializeField] private float maxStopDistance = 1000f; // Default maxed out so it always stops unless reduced
        [Tooltip("How often in seconds the AI checks if the player is looking (performance optimization).")]
        [SerializeField] private float visionCheckInterval = 0.1f;

        [Header("Vision Targeting Overrides")]
        [Tooltip("Optional: assign a child transform (like chest/head) to use for visibility checks instead of the root object.")]
        [SerializeField] private Transform visionAnchor;
        [Tooltip("Local offset applied from the chosen vision anchor for fine-tuning per enemy instance.")]
        [SerializeField] private Vector3 visionAnchorOffset = Vector3.zero;

        [Header("Animation")]
        [Tooltip("Reference to the enemy animator component.")]
        [SerializeField] private Animator animator;

        [Header("Audio (Footsteps)")]
        [SerializeField] private FMODUnity.EventReference footstepSound;
        [Tooltip("Time to skip at the start of the audio clip (in seconds).")]
        [SerializeField, Range(0f, 3f)] private float footstepAudioOffset = 0f;
        [Tooltip("How fast footstep sounds play while crawling.")]
        [SerializeField] private float footstepInterval = 0.5f;
        [Tooltip("Check if you want the sounds to naturally echo/fade out instead of hard-cutting when frozen.")]
        [SerializeField] private bool allowEchoDecay = true;
        [Tooltip("How fast the echo volume decays to zero when perfectly frozen (Only works if Allow Echo Decay is true).")]
        [SerializeField] private float echoDecaySpeed = 2.0f;
        [Tooltip("Base volume of the stalker footsteps.")]
        [SerializeField, Range(0.1f, 1f)] private float footstepVolume = 1.0f;

        [Header("Audio (Vocals)")]
        [Tooltip("FMOD Event Reference for playing vocals instead of a separate AudioSource.")]
        [SerializeField] private FMODUnity.EventReference growlSound;
        [Tooltip("Distance at which the enemy starts growling subtly.")]
        [SerializeField] private float growlTriggerDistance = 12f;
        [Tooltip("Maximum volume the growl will reach when right next to the player.")]
        [SerializeField, Range(0f, 1f)] private float maxGrowlVolume = 0.3f;

        [Tooltip("Prepared for the next task: Audio clip to play when the player is killed.")]
        [SerializeField] private FMODUnity.EventReference killSound;

        [Tooltip("Time in seconds to skip the beginning of the kill sound.")]
        [SerializeField, Range(0f, 10f)] private float killSoundOffset = 6f;

        [Header("Debug")]
        [Tooltip("Indicates if the stalker confirms it's out of sight (useful for debugging).")]
        [SerializeField] private bool isOutOfSight = true;

        private NavMeshAgent agent;
        private Camera playerCamera;
        private Transform playerTransform;

        private float lastVisionCheckTime;
        private bool isCurrentlyBeingWatched = false;
        private bool hasBeenSpotted = false;

        private float footstepTimer;

        private bool isTriggerModeActivated = false;

        // FMOD MIGRATION: Instead of AudioSource, use FMOD Event Instances
        private FMOD.Studio.EventInstance growlEventInstance;
        private FMOD.Studio.EventInstance currentFootstepInstance;
        private float currentFootstepEventVolume = 1.0f;

        private void Start()
        {
            agent = GetComponent<NavMeshAgent>();

            if (!growlSound.IsNull)
            {
                growlEventInstance = FMODUnity.RuntimeManager.CreateInstance(growlSound);
                FMODUnity.RuntimeManager.AttachInstanceToGameObject(growlEventInstance, transform, GetComponent<Rigidbody>());
            }

            agent.speed = moveSpeed;
            agent.acceleration = acceleration;
            agent.stoppingDistance = stoppingDistance;
            agent.angularSpeed = 800f; // Turn instantly to avoid moving in wide circles

            playerCamera = Camera.main;

            // Find the player automatically (Assumes player has the "Player" tag)
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
            }
            else
            {
                Debug.LogError("StalkerAI: Could not find Player. Make sure your Player is tagged 'Player'.");
            }
        }

        private void OnDestroy()
        {
            // Clean up FMOD events
            if (growlEventInstance.isValid())
            {
                growlEventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                growlEventInstance.release();
            }
            if (currentFootstepInstance.isValid())
            {
                currentFootstepInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                currentFootstepInstance.release();
            }
        }

        public FMODUnity.EventReference GetKillSound()
        {
            return killSound;
        }

        public float GetKillSoundOffset()
        {
            return killSoundOffset;
        }

        public void ActivateTriggerMode()
        {
            if (triggerMode && !isTriggerModeActivated)
            {
                isTriggerModeActivated = true;
                hasBeenSpotted = true; // Immediately begin hunt routine
            }
        }

        public void DeactivateTriggerMode()
        {
            if (triggerMode && isTriggerModeActivated)
            {
                isTriggerModeActivated = false;
                hasBeenSpotted = false;
            }
        }

        public bool IsActivated()
        {
            return !triggerMode || isTriggerModeActivated;
        }

        private void Update()
        {
            if (playerTransform == null || playerCamera == null || !agent.isOnNavMesh || !agent.isActiveAndEnabled) return;

            // FMOD MIGRATION: Update growl
            if (growlEventInstance.isValid())
            {
                FMOD.Studio.PLAYBACK_STATE growlPlaybackState;
                growlEventInstance.getPlaybackState(out growlPlaybackState);

                if (!hasBeenSpotted)
                {
                    if (growlPlaybackState != FMOD.Studio.PLAYBACK_STATE.STOPPED)
                    {
                        growlEventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                    }
                    growlEventInstance.setVolume(0f);
                }
                else
                {
                    if (growlPlaybackState == FMOD.Studio.PLAYBACK_STATE.STOPPED)
                    {
                        growlEventInstance.start();
                    }

                    float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);
                    if (distanceToPlayer <= growlTriggerDistance)
                    {
                        // Multiplier gets closer to 1 the closer the enemy gets to the player
                        float proximityFactor = 1f - (distanceToPlayer / growlTriggerDistance);
                        float targetVol = maxGrowlVolume * proximityFactor;

                        float currentVol;
                        growlEventInstance.getVolume(out currentVol);
                        growlEventInstance.setVolume(Mathf.Lerp(currentVol, targetVol, Time.deltaTime * 2f));
                    }
                    else
                    {
                        // Smoothly fade out to absolute zero if the player escapes proximity
                        float currentVol;
                        growlEventInstance.getVolume(out currentVol);
                        growlEventInstance.setVolume(Mathf.Lerp(currentVol, 0f, Time.deltaTime * 2f));
                    }
                }
            }

            // Limiting raycasts and matrix math to run only a few times a second prevents severe frame drops
            if (Time.time >= lastVisionCheckTime + visionCheckInterval)
            {
                isCurrentlyBeingWatched = IsPlayerLookingAtMe();
                isOutOfSight = !isCurrentlyBeingWatched; // Sync out of sight boolean
                lastVisionCheckTime = Time.time;
            }

            if (triggerMode && !isTriggerModeActivated)
            {
                // Do not activate or hunt if trigger mode is on but the trigger hasn't been hit yet
                agent.isStopped = true;
                agent.velocity = Vector3.zero;

                if (animator != null)
                {
                    animator.speed = 0f;
                }

                return;
            }

            if (!hasBeenSpotted)
            {
                if (!isOutOfSight)
                {
                    hasBeenSpotted = true; // The player has spotted the enemy, activate stalking
                }
                else
                {
                    // Enemy has never been seen, stay dormant
                    agent.isStopped = true;
                    agent.velocity = Vector3.zero;

                    if (animator != null)
                    {
                        animator.speed = 0f;
                    }

                    return;
                }
            }

            if (!isOutOfSight)
            {
                // Player is looking, stop in place
                agent.isStopped = true;
                agent.velocity = Vector3.zero; // Kill momentum instantly

                if (animator != null)
                {
                    animator.speed = 0f; // Pause the animation right where it is
                }

                // FMOD MIGRATION: Fade or stop footsteps
                if (currentFootstepInstance.isValid())
                {
                    FMOD.Studio.PLAYBACK_STATE pbState;
                    currentFootstepInstance.getPlaybackState(out pbState);
                    if (pbState != FMOD.Studio.PLAYBACK_STATE.STOPPED)
                    {
                        if (allowEchoDecay)
                        {
                            currentFootstepEventVolume = Mathf.MoveTowards(currentFootstepEventVolume, 0f, Time.deltaTime * echoDecaySpeed);
                            currentFootstepInstance.setVolume(currentFootstepEventVolume);
                            if (currentFootstepEventVolume <= 0f)
                            {
                                currentFootstepInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                                currentFootstepEventVolume = footstepVolume; // Reset for next time
                            }
                        }
                        else
                        {
                            currentFootstepInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                        }
                    }
                }
            }
            else
            {
                // Player is not looking, stalk them!
                agent.isStopped = false;
                agent.speed = moveSpeed;
                agent.acceleration = acceleration;

                // Only update destination if we are further than the stopping distance
                // This prevents the agent from endlessly trying to climb inside the player's collider
                if (Vector3.Distance(transform.position, playerTransform.position) > agent.stoppingDistance)
                {
                    agent.SetDestination(playerTransform.position);

                    if (animator != null)
                    {
                        animator.speed = 1f; // Resume the animation
                    }

                    // Play footsteps when moving
                    if (!footstepSound.IsNull)
                    {
                        footstepTimer -= Time.deltaTime;
                        if (footstepTimer <= 0f)
                        {
                            // Play FMOD Footstep Event 
                            // Note: Using PlayOneShot here means "allow echo decay" requires managing the instance manually.
                            // Since we just stop the ONE latest footstep instance when decaying, this replicates the single AudioSource.
                            currentFootstepEventVolume = footstepVolume;
                            currentFootstepInstance = FMODUnity.RuntimeManager.CreateInstance(footstepSound);
                            FMODUnity.RuntimeManager.AttachInstanceToGameObject(currentFootstepInstance, transform, GetComponent<Rigidbody>());
                            currentFootstepInstance.setVolume(currentFootstepEventVolume);
                            currentFootstepInstance.start();
                            currentFootstepInstance.release(); // Marks for deletion when stopped naturally

                            footstepTimer = footstepInterval;
                        }
                    }
                }
                else
                {
                    if (animator != null)
                    {
                        animator.speed = 0f; // Pause the animation if close enough to player
                    }

                    if (!allowEchoDecay && currentFootstepInstance.isValid())
                    {
                        currentFootstepInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                    }
                }
            }
        }

        private bool IsPlayerLookingAtMe()
        {
            Transform anchor = visionAnchor != null ? visionAnchor : transform;
            Vector3 anchorPosition = anchor.position + anchor.TransformVector(visionAnchorOffset);

            // Vector pointing from player/camera to the enemy
            Vector3 directionToEnemy = anchorPosition - playerCamera.transform.position;
            float distanceToEnemy = directionToEnemy.magnitude;

            // 1. DISTANCE LIMIT: If the enemy is too far, they are "out of sight" and the player can't stop them.
            if (distanceToEnemy > maxStopDistance)
            {
                return false;
            }

            // 2. MULTI-POINT SCREEN & LINE OF SIGHT CHECK
            // We check several points around the enemy to ensure that if even a tiny part is visible, it stops.
            float h = agent != null ? agent.height : 2.0f;
            float r = agent != null ? agent.radius : 0.5f;

            Vector3 center = anchorPosition + anchor.up * (h * 0.5f);
            Vector3 top = anchorPosition + anchor.up * h;
            Vector3 bottom = anchorPosition + anchor.up * 0.1f; // slightly above ground to avoid floor clipping
            Vector3 right = center + anchor.right * r;
            Vector3 left = center - anchor.right * r;

            Vector3[] checkPoints = { center, top, bottom, right, left };

            foreach (Vector3 pt in checkPoints)
            {
                Vector3 viewportPos = playerCamera.WorldToViewportPoint(pt);

                // Is this specific point on screen? 
                // We use a slight margin outside the 0-1 range to catch it right as it enters the camera's periphery.
                bool isOnScreen = viewportPos.x > -0.05f && viewportPos.x < 1.05f && 
                                  viewportPos.y > -0.05f && viewportPos.y < 1.05f && 
                                  viewportPos.z > 0f;

                if (isOnScreen)
                {
                    // Raycast to THIS specific point to see if it's currently unblocked
                    Vector3 rayStart = playerCamera.transform.position;
                    Vector3 rayDirection = (pt - rayStart).normalized;
                    float rayDistance = Vector3.Distance(rayStart, pt);

                    // We cast against everything but ignore triggers. 
                    if (Physics.Raycast(rayStart, rayDirection, out RaycastHit hit, rayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        // If the ray hits something that is NOT the stalker and NOT the player, it's an obstacle
                        if (hit.transform.root != this.transform.root && !hit.collider.CompareTag("Player"))
                        {
                            continue; // This specific point is blocked by an obstacle!
                        }
                    }

                    // We found at least one point that is on-screen AND not blocked by an obstacle!
                    return true;
                }
            }

            // None of the points were visible
            return false;
        }

        // Draw lines in the editor for debugging
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Transform anchor = visionAnchor != null ? visionAnchor : transform;
            Vector3 anchorPosition = anchor.position + anchor.TransformVector(visionAnchorOffset);
            Gizmos.DrawWireSphere(anchorPosition, maxStopDistance);
        }
    }
}
