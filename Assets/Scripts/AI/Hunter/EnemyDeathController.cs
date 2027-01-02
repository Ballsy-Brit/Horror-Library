using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using MyGame.AI;
using MyGame.Audio;
using MyGame.Core;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyDeathController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The main player object.")]
        public Transform player;
        [Tooltip("The player's main camera.")]
        public Transform playerCamera;
        [Tooltip("The Animator component on the enemy model/visuals.")]
        public Animator enemyAnimator;

        [Header("Death Sequence Settings")]
        [Tooltip("Distance at which the death sequence triggers.")]
        public float killDistance = 1.5f;
        [Tooltip("Largest height difference between enemy and player that still allows a kill.")]
        public float killHeightTolerance = 2f;

        [Tooltip("How far in front of the camera the enemy spawns during the jump scare.")]
        public float jumpScareDistance = 1.2f;
        [Tooltip("Vertical offset to align the enemy's face with the camera (Negative is lower, Positive is higher).")]
        public float verticalOffset = -1.0f;
        [Tooltip("Horizontal offset to center the enemy perfectly (Negative is Left, Positive is Right).")]
        public float horizontalOffset = 0f;

        [Tooltip("How long it takes for the camera to smoothly center on the enemy.")]
        public float cameraCenterDuration = 0.8f;
        [Tooltip("How long to wait before reloading the scene.")]
        public float delayBeforeGameOver = 2.5f;

        [Header("Optional Effects")]
        [Tooltip("A CanvasGroup to fade the screen to black.")]
        public CanvasGroup fadeUI;

        [Tooltip("Intensity of the camera shake.")]
        public float shakeIntensity = 0.1f;
        [Tooltip("How long the camera shakes during the scare.")]
        public float shakeDuration = 1.0f;

        [Tooltip("Sound to play perfectly synced with the jump scare animation.")]
        public FMODUnity.EventReference jumpScareAudio;
        [Tooltip("Time in seconds to skip at the start of the jump scare audio clip to sync the hit.")]
        [SerializeField, Range(0f, 10f)] public float jumpScareAudioOffset = 6f;

        [Tooltip("Volume of the jump scare audio clip.")]
        [SerializeField, Range(0f, 1f)] public float jumpScareVolume = 1f;

        [Header("Death Animation")]
        [Tooltip("Optional animation clip to play during the death cutscene. If not assigned, the enemy will be frozen.")]
        [SerializeField] private AnimationClip deathAnimationClip;

        // Debug helpers (editor-only aids)
        [Header("Debug")]
        [SerializeField] private bool enableDebugKeyTrigger = true;
        [SerializeField] private Color gizmoColor = new Color(1f, 0f, 0f, 0.25f);

        [SerializeField] private float debugLogInterval = 0.5f;

        // Kill position override (serializable)
        [Header("Kill Position Overrides")]
        [Tooltip("If true, use the customKillPosition relative to the player instead of camera-forward placement.")]
        [SerializeField] private bool useCustomKillPosition = false;
        [Tooltip("When using custom kill position, this offset is applied relative to the player's world position.")]
        [SerializeField] private Vector3 customKillPosition = new Vector3(0f, 0f, 1.0f);
        [Tooltip("When true, attempt to disable other enemy MonoBehaviours during the cutscene to prevent conflicting animations.")]
        [SerializeField] private bool stopOtherEnemyScriptsDuringCutscene = true;

        private bool isDead = false;
        private NavMeshAgent agent;
        private EnemyController enemyController;

        // Cache the animator driver at Start so the type is always resolved from
        // the AI assembly and never inferred as a weaker type by var.
        private AI.EnemyAnimatorDriver animDriver;

        private float _debugLogTimer = 0f;

        private void Start()
        {
            agent = GetComponent<NavMeshAgent>();
            enemyController = GetComponent<EnemyController>();
            if (GetComponent<StalkerAI>() != null)
                Debug.LogWarning("[EnemyDeathController] This object also has a StalkerAI. The two enemy systems should not share an object.", this);

            // Cache the driver once — avoids repeated GetComponent calls and fixes
            // the assembly-resolution issue that caused CS1061 on Stop/PlayDeathAnimation.
            animDriver = GetComponentInChildren<AI.EnemyAnimatorDriver>();

            Debug.Log($"[EnemyDeathController] Start: enabled={enabled} killDistance={killDistance} playerAssigned={(player != null)} debugKey={enableDebugKeyTrigger}");

            // 0. Auto-assign references if not manually set in the inspector
            if (player == null)
            {
                GameObject pObj = GameObject.FindGameObjectWithTag("Player");
                if (pObj != null) player = pObj.transform;
            }

            // Try again to find the player later if not assigned — useful in dynamic spawn setups
            if (player == null)
            {
                var pObj = GameObject.FindWithTag("Player");
                if (pObj != null) player = pObj.transform;
            }

            // Auto-assign camera if missing
            if (playerCamera == null)
            {
                if (Camera.main != null)
                {
                    playerCamera = Camera.main.transform;
                }
                else
                {
                    Camera anyCam = FindObjectOfType<Camera>();
                    if (anyCam != null) playerCamera = anyCam.transform;
                }
            }

            if (enemyAnimator == null)
            {
                enemyAnimator = GetComponentInChildren<Animator>();
            }

            if (player == null)
            {
                Debug.LogWarning("EnemyDeathController: Player reference not found in Start(). Death will not trigger until a Player with tag 'Player' is present or assigned.");
            }
        }

        private void Update()
        {
            // Don't do anything if we are already dead
            if (isDead) return;

            // Attempt to auto-find player if missing (handles dynamic player spawn order)
            if (player == null)
            {
                GameObject pObj = GameObject.FindGameObjectWithTag("Player");
                if (pObj != null)
                {
                    player = pObj.transform;
                    Debug.Log("EnemyDeathController: Auto-assigned Player reference in Update().");
                }
                else
                {
                    // Can't proceed without player
                    return;
                }
            }

            if (enemyController != null && enemyController.IsDormant) return;

            // Flat (ground) distance, so the height of the two pivots does not matter.
            Vector3 toPlayer = player.position - transform.position;
            float height = Mathf.Abs(toPlayer.y);
            toPlayer.y = 0f;
            float flat = toPlayer.magnitude;
            float reach = Mathf.Max(killDistance, ContactDistance());

            _debugLogTimer -= Time.deltaTime;
            if (_debugLogTimer <= 0f && flat <= reach + 2f)
            {
                _debugLogTimer = debugLogInterval;
                Debug.Log($"[EnemyDeathController] flat={flat:F2} reach={reach:F2} height={height:F2}/{killHeightTolerance}");
            }

            if (flat <= reach && height <= killHeightTolerance)
            {
                Debug.Log("EnemyDeathController: Kill distance reached. Starting death sequence.");
                TriggerDeath();
            }

    #if ENABLE_LEGACY_INPUT_MANAGER
            // Debug key to force death for testing
            if (enableDebugKeyTrigger && Application.isPlaying && Input.GetKeyDown(KeyCode.K))
            {
                Debug.Log("[EnemyDeathController] Debug: Key K pressed — forcing TriggerDeath()");
                TriggerDeath();
            }
    #endif
        }

        // How close the two bodies can physically get. A kill must never need them to overlap.
        private float ContactDistance()
        {
            float scale = Mathf.Abs(transform.lossyScale.x);
            float mine = agent != null ? agent.radius * scale : 0f;
            var capsule = GetComponent<CapsuleCollider>();
            if (capsule != null && !capsule.isTrigger) mine = Mathf.Max(mine, capsule.radius * scale);
            var body = player.GetComponent<CharacterController>();
            float theirs = body != null ? body.radius * Mathf.Abs(player.lossyScale.x) : 0f;
            return mine + theirs + 0.2f;
        }

        /// <summary>
        /// Public trigger to initiate the death/jump-scare sequence from external scripts.
        /// Safe to call multiple times; it will only run once.
        /// </summary>
        public void TriggerDeath()
        {
            if (!isDead)
            {
                StartCoroutine(DeathSequenceRoutine());
            }
        }

        private IEnumerator DeathSequenceRoutine()
        {
            isDead = true;

            // Immediately disable the AI state machine and controller to prevent any state from running
            // This is critical: ChaseState, InvestigateState, etc. must not run while the cutscene plays
            var controller = GetComponent<EnemyController>();
            if (controller != null) controller.enabled = false;

            var stateMachine = GetComponent<EnemyStateMachine>();
            if (stateMachine != null) stateMachine.enabled = false;

            // IMMEDIATELY stop all Playables animations before anything else happens
            if (animDriver != null)
            {
                Debug.Log("[EnemyDeathController] Stopping EnemyAnimatorDriver animations immediately.");
                animDriver.Stop();
            }

            if (agent != null)
            {
                agent.isStopped = true;
                agent.enabled = false;
            }

            // Resolve a camera transform to center on. Be defensive in case Camera.main is null.
            Transform activeCam = null;
            if (playerCamera != null)
            {
                activeCam = playerCamera;
            }
            else if (Camera.main != null)
            {
                activeCam = Camera.main.transform;
            }
            else
            {
                Camera anyCam = FindObjectOfType<Camera>();
                if (anyCam != null) activeCam = anyCam.transform;
            }

            if (activeCam == null)
            {
                Debug.LogWarning("EnemyDeathController: No camera found for the death sequence. Camera pan and shake will be skipped.");
            }

            // 1 & 2. Safely and completely disable player movement, input, and camera controls
            // Target scripts on the player body
            // Also stops interaction and equipment. Never released: the scene reloads.
            var controls = player.GetComponentInChildren<MyGame.Player.PlayerController>();
            if (controls != null) controls.Permissions.Block(MyGame.Player.PlayerCapability.All, "Death");

            MonoBehaviour[] scripts = player.GetComponentsInChildren<MonoBehaviour>();
            foreach (MonoBehaviour s in scripts)
            {
                string n = s.GetType().Name;
                if (n.Contains("PlayerController") || n.Contains("PlayerLocomotion") || n.Contains("PlayerCamera"))
                {
                    s.enabled = false;
                }
            }

            // If we have a camera, also disable camera scripts; otherwise skip
            if (activeCam != null)
            {
                MonoBehaviour[] camScripts = activeCam.GetComponents<MonoBehaviour>();
                foreach (MonoBehaviour s in camScripts)
                {
                    string n = s.GetType().Name;
                    if (n.Contains("PlayerCamera") || n.Contains("CinemachineBrain")) s.enabled = false;
                }
            }

            // --- CUT FOOTSTEPS ---
            foreach (var emitter in player.GetComponentsInChildren<FMODUnity.StudioEventEmitter>())
            {
                if (emitter.IsPlaying())
                {
                    emitter.Stop();
                }
            }

            // 3. Compute target position directly ahead of camera (where we want the enemy to arrive)
            Vector3 spawnDirection = Vector3.zero;
            Vector3 rightDirection = Vector3.zero;
            Vector3 targetPosition;

            if (activeCam != null)
            {
                spawnDirection = activeCam.forward;
                spawnDirection.y = 0f;
                if (spawnDirection == Vector3.zero) spawnDirection = player.forward; // fallback if looking straight down
                spawnDirection.Normalize();

                // Calculate offset (Push forward + Push right/left based on camera's right direction)
                rightDirection = activeCam.right;
                rightDirection.y = 0f;
                rightDirection.Normalize();

                targetPosition = activeCam.position + (spawnDirection * jumpScareDistance) + (rightDirection * horizontalOffset);
                targetPosition.y = activeCam.position.y + verticalOffset;

                // If we have a NavMeshAgent and it's usable, move the enemy into position like StalkerAI
                // Optionally use a custom kill position relative to the player
                if (useCustomKillPosition)
                {
                    targetPosition = player.position + customKillPosition;
                    transform.position = targetPosition;
                }
                else if (agent != null && agent.isOnNavMesh)
                {
                    agent.enabled = true;
                    agent.isStopped = false;
                    agent.SetDestination(targetPosition);

                    float moveTimeout = 3.0f; // seconds to give up if path blocked
                    float startTime = Time.time;
                    while (Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(targetPosition.x, targetPosition.z)) > 0.5f && Time.time - startTime < moveTimeout)
                    {
                        yield return null;
                    }

                    // Stop agent and snap precisely
                    agent.isStopped = true;
                    agent.velocity = Vector3.zero;
                    transform.position = targetPosition;
                }
                else
                {
                    // Fallback: teleport into position (instant jump-scare)
                    transform.position = targetPosition;
                }

                // 4. Rotate the enemy to face the player directly
                Vector3 lookDirection = activeCam.position - transform.position;
                lookDirection.y = 0f;
                if (lookDirection != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(lookDirection);
                }

                // 5. Separate the Camera Pan from the Animation/Shake
                // Let the camera lock ONTO the enemy smoothly FIRST before playing the death trigger
                float panElapsed = 0f;
                Quaternion startCamRot = activeCam.rotation;

                while (panElapsed < cameraCenterDuration)
                {
                    panElapsed += Time.deltaTime;

                    // Re-calculate face position dynamically in case the player is moving slightly
                    Vector3 enemyFacePosition = transform.position + Vector3.up * Mathf.Abs(verticalOffset) - (rightDirection * horizontalOffset);
                    Quaternion targetCamRot = Quaternion.LookRotation(enemyFacePosition - activeCam.position);

                    float panProgress = Mathf.Clamp01(panElapsed / cameraCenterDuration);
                    // Ease-in-out curve
                    panProgress = panProgress * panProgress * (3f - 2f * panProgress);

                    activeCam.rotation = Quaternion.Slerp(startCamRot, targetCamRot, panProgress);

                    yield return null;
                }

                // Ensure perfect alignment at the end of the pan
                Vector3 finalEnemyFacePos = transform.position + Vector3.up * Mathf.Abs(verticalOffset) - (rightDirection * horizontalOffset);
                activeCam.rotation = Quaternion.LookRotation(finalEnemyFacePos - activeCam.position);
            }
            else
            {
                // No camera available — fall back to a minimal placement near the player and skip camera effects.
                Vector3 fallbackPos = player.position - player.forward * 0.5f;
                fallbackPos.y = player.position.y + verticalOffset;
                transform.position = fallbackPos;
                transform.LookAt(new Vector3(player.position.x, transform.position.y, player.position.z));

                Debug.LogWarning("EnemyDeathController: Camera missing — skipping pan and shake, using fallback placement.");
                // Small frame delay to keep timing similar
                yield return null;
            }

            // 6. Trigger the Animator parameter ("Kill") NOW THAT THE CAMERA IS LOCKED
            // Optionally stop other enemy scripts so they don't fight our cutscene (animation or movement)
            if (stopOtherEnemyScriptsDuringCutscene)
            {
                var otherBehaviours = GetComponents<MonoBehaviour>();
                foreach (var b in otherBehaviours)
                {
                    string n = b.GetType().Name;
                    // Don't disable this controller or the nav agent handling
                    if (n == nameof(EnemyDeathController) || n == nameof(NavMeshAgent)) continue;
                    // Keep StalkerAI disabled as we explicitly stop it earlier
                    if (n.Contains("StalkerAI")) { b.enabled = false; continue; }
                    // Otherwise disable to avoid conflicting animations
                    b.enabled = false;
                }
            }

            // Play death animation clip if assigned
            if (deathAnimationClip != null && animDriver != null)
            {
                Debug.Log("[EnemyDeathController] Playing death animation clip.");
                animDriver.PlayDeathAnimation(deathAnimationClip);
            }
            else if (deathAnimationClip == null)
            {
                Debug.Log("[EnemyDeathController] No death animation clip assigned. Enemy will be frozen during cutscene.");
            }

            // --- PLAY JUMP SCARE AUDIO ---
            FMODUnity.EventReference soundToPlay = jumpScareAudio;
            float actualAudioOffset = jumpScareAudioOffset;

            if (!soundToPlay.IsNull)
            {
                FMOD.Studio.EventInstance jumpScareInst = FMODUnity.RuntimeManager.CreateInstance(soundToPlay);
                jumpScareInst.setVolume(jumpScareVolume);
                jumpScareInst.setTimelinePosition((int)(actualAudioOffset * 1000f)); // skip silent startup in ms
                jumpScareInst.start();
                jumpScareInst.release();
            }

            // 7. Execute the Shake and Fade sequence dynamically while locked
            float elapsed = 0f;
            if (activeCam == null)
            {
                yield return new WaitForSeconds(delayBeforeGameOver);
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                yield break;
            }
            Vector3 originalCamLocalPos = activeCam.localPosition;

            Camera cam = activeCam.GetComponent<Camera>();
            float originalFov = cam != null ? cam.fieldOfView : 60f;
            float targetFov = originalFov - 15f;

            while (elapsed < delayBeforeGameOver)
            {
                elapsed += Time.deltaTime;

                // --- CONSTANT TARGET LOCK ---
                // Even during the shake, continually force the rotation to stare at the face
                Vector3 currentFacePos = transform.position + Vector3.up * Mathf.Abs(verticalOffset) - (rightDirection * horizontalOffset);
                activeCam.rotation = Quaternion.LookRotation(currentFacePos - activeCam.position);

                // --- CAMERA SHAKE & FOV FX ---
                if (elapsed < shakeDuration)
                {
                    activeCam.localPosition = originalCamLocalPos + Random.insideUnitSphere * shakeIntensity;
                    if (cam != null) cam.fieldOfView = Mathf.Lerp(originalFov, targetFov, elapsed / shakeDuration);
                }
                else
                {
                    activeCam.localPosition = originalCamLocalPos;
                }

                // --- FADE OUT UI ---
                if (fadeUI != null)
                {
                    fadeUI.alpha = Mathf.Lerp(0f, 1f, elapsed / delayBeforeGameOver);
                }

                yield return null;
            }

            activeCam.localPosition = originalCamLocalPos; // ensure snap fix

            // Stop any persistent background audio before reloading scene so music does not survive reload unexpectedly
            var sm = UnityEngine.Object.FindObjectOfType<SoundManager>();
            if (sm != null)
            {
                sm.StopAllBGM();
            }

            // Also stop any remaining AudioSources to ensure a clean audio state on reload
            foreach (var emitter in UnityEngine.Object.FindObjectsOfType<FMODUnity.StudioEventEmitter>())
            {
                if (emitter != null) emitter.Stop();
            }

            // Ensure time scale and audio listener are reset in case something paused them
            PauseManager.Instance?.Resume();
            AudioListener.pause = false;

            // Reload the active scene asynchronously and wait for it to complete
            var asyncOp = SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex);
            while (asyncOp != null && !asyncOp.isDone)
                yield return null;
        }

        private void OnDrawGizmosSelected()
        {
            // draw kill distance sphere in editor for the enemy transform
            Gizmos.color = gizmoColor;
            Gizmos.DrawSphere(transform.position, killDistance);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, killDistance);
        }
    }
}
