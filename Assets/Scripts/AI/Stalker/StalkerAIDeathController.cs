using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using MyGame.Audio;
using MyGame.Core;

namespace MyGame.AI
{
    /// <summary>
    /// Death sequence controller for StalkerAI.
    /// When the enemy reaches kill distance, freezes the player, teleports the enemy
    /// directly in front of the camera, pans the camera to face it, plays optional
    /// animation/audio, then reloads the scene.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class StalkerAIDeathController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The main player object. Auto-assigned via 'Player' tag if left empty.")]
        public Transform player;
        [Tooltip("The player's main camera. Auto-assigned via Camera.main if left empty.")]
        public Transform playerCamera;
        [Tooltip("The Animator on the enemy model. Auto-assigned from children if left empty.")]
        public Animator enemyAnimator;

        [Header("Kill Distance")]
        [Tooltip("How close the enemy must be to the player to trigger the death sequence.")]
        public float killDistance = 1.5f;

        [Header("Jump Scare Placement")]
        [Tooltip("How far in front of the camera the enemy spawns.")]
        public float jumpScareDistance = 1.2f;
        [Tooltip("Vertical offset. Negative moves the enemy down so its face aligns with the camera.")]
        public float verticalOffset = -1.0f;
        [Tooltip("Horizontal offset. 0 = perfectly centred.")]
        public float horizontalOffset = 0f;

        [Header("Camera Pan")]
        [Tooltip("How long the camera takes to smoothly centre on the enemy face.")]
        public float cameraCenterDuration = 0.8f;

        [Header("Timing")]
        [Tooltip("How long the death cutscene lasts before the scene reloads.")]
        public float delayBeforeGameOver = 2.5f;

        [Header("Camera Shake")]
        public float shakeIntensity = 0.1f;
        public float shakeDuration = 1.0f;

        [Header("Screen Fade")]
        [Tooltip("Optional CanvasGroup used to fade the screen to black.")]
        public CanvasGroup fadeUI;

        [Header("Audio")]
        [Tooltip("Sound played at the moment of the jump scare.")]
        public FMODUnity.EventReference jumpScareAudio;
        [Tooltip("Seconds to skip at the start of the clip (use to sync the hit moment).")]
        [SerializeField, Range(0f, 10f)] public float jumpScareAudioOffset = 0f;
        [SerializeField, Range(0f, 1f)] public float jumpScareVolume = 1f;

        [Header("Death Animation")]
        [Tooltip("Clip played on the enemy when the scare starts. No Animator Controller setup needed.")]
        [SerializeField] private AnimationClip deathAnimationClip;

        [Header("Debug")]
        [SerializeField] private bool enableDebugKeyTrigger = true;
        [SerializeField] private Color gizmoColor = new Color(1f, 0f, 0f, 0.25f);

        // ── private state ──────────────────────────────────────────────────────────
        private bool isDead = false;
        private NavMeshAgent agent;
        private StalkerAI stalkerAI;
        private PlayableGraph deathGraph;

        // ── Unity lifecycle ────────────────────────────────────────────────────────

        private void Start()
        {
            agent = GetComponent<NavMeshAgent>();
            stalkerAI = GetComponent<StalkerAI>();

            AutoAssignReferences();
        }

        private void Update()
        {
            if (isDead) return;

            // Keep trying to find the player if the reference is missing
            if (player == null)
            {
                AutoAssignReferences();
                if (player == null) return;
            }

            // Don't trigger while StalkerAI is still in trigger-mode waiting state
            if (stalkerAI != null && !stalkerAI.IsActivated()) return;

            // Kill distance check
            if (Vector3.Distance(transform.position, player.position) <= killDistance)
            {
                Debug.Log("[StalkerAIDeathController] Kill distance reached — starting death sequence.");
                TriggerDeath();
            }

    #if ENABLE_LEGACY_INPUT_MANAGER
            if (enableDebugKeyTrigger && Input.GetKeyDown(KeyCode.K))
            {
                Debug.Log("[StalkerAIDeathController] Debug key K — forcing death.");
                TriggerDeath();
            }
    #endif
        }

        // ── Public API ─────────────────────────────────────────────────────────────

        /// <summary>Call this from any external script to start the death cutscene.</summary>
        public void TriggerDeath()
        {
            if (!isDead)
                StartCoroutine(DeathSequenceRoutine());
        }

        // ── Core sequence ──────────────────────────────────────────────────────────

        private IEnumerator DeathSequenceRoutine()
        {
            isDead = true;

            // ── 1. Shut down AI immediately ──────────────────────────────────────
            if (stalkerAI != null) stalkerAI.enabled = false;
            if (agent != null)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                agent.enabled = false;
            }

            // ── 2. Resolve camera ────────────────────────────────────────────────
            Transform cam = ResolveCamera();
            if (cam == null)
            {
                Debug.LogWarning("[StalkerAIDeathController] No camera found — aborting death sequence.");
                yield break;
            }

            // ── 3. Freeze player movement & look ────────────────────────────────
            FreezePlayer(cam);

            // ── 4. Compute & snap enemy to jump-scare position ───────────────────
            //
            //  We deliberately skip NavMesh here and just teleport.
            //  NavMesh walking introduces a multi-frame delay and can fail
            //  if the spawn point is off the mesh (e.g. very close to the camera).
            //
            Vector3 forward = cam.forward;
            forward.y = 0f;
            if (forward == Vector3.zero) forward = player.forward;
            forward.Normalize();

            Vector3 right = cam.right;
            right.y = 0f;
            right.Normalize();

            // Spawn position: in front of camera, with horizontal & vertical offsets
            Vector3 spawnPos = cam.position
                               + forward * jumpScareDistance
                               + right * horizontalOffset;
            spawnPos.y = cam.position.y + verticalOffset;
            // Disable NavMeshAgent fully and wait a frame so it releases transform control
            // Calculate look direction up here so it's available for the teleport block
            Vector3 lookDir = cam.position - spawnPos;
            lookDir.y = 0f;
            if (lookDir == Vector3.zero) lookDir = -forward;

            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            if (agent != null) agent.enabled = false;

            // Disable Animator so it cannot fight the teleport
            Animator[] allAnimators = GetComponentsInChildren<Animator>();
            foreach (Animator a in allAnimators)
                a.enabled = false;

            yield return null;
            yield return null;

            transform.position = spawnPos;
            transform.rotation = Quaternion.LookRotation(lookDir); // make sure rotation applies too

            yield return null; // one more frame to let transform settle

            // Re-enable Animator for the death animation
            foreach (Animator a in allAnimators)
                a.enabled = true;

            // Enemy faces the camera (rotate around Y only)
            //Vector3 lookDir = cam.position - transform.position;
            lookDir.y = 0f;
            if (lookDir != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(lookDir);

            // ── 5. Smoothly pan camera onto enemy face ───────────────────────────
            //
            //  "Face height" = spawn position raised by the absolute vertical offset,
            //  giving us the approximate eye/face level of the enemy regardless of
            //  whether verticalOffset is positive or negative.
            //
            Vector3 FacePos() =>
                transform.position + Vector3.up * Mathf.Abs(verticalOffset);

            Quaternion startRot = cam.rotation;
            float elapsed = 0f;

            while (elapsed < cameraCenterDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / cameraCenterDuration);

                Vector3 target = FacePos();
                Quaternion targetRot = Quaternion.LookRotation(target - cam.position);
                cam.rotation = Quaternion.Slerp(startRot, targetRot, t);

                yield return null;
            }

            // Hard-lock after the pan completes
            cam.rotation = Quaternion.LookRotation(FacePos() - cam.position);

            // ── 6. Trigger death animation ───────────────────────────────────────
            PlayDeathClip();

            // ── 7. Play jump-scare audio ─────────────────────────────────────────
            PlayJumpScareAudio();

            // ── 8. Shake + fade + constant target-lock loop ──────────────────────
            Vector3 originalLocalPos = cam.localPosition;
            Camera camComp = cam.GetComponent<Camera>();
            float originalFov = camComp != null ? camComp.fieldOfView : 60f;
            float targetFov = originalFov - 15f;

            elapsed = 0f;
            while (elapsed < delayBeforeGameOver)
            {
                elapsed += Time.deltaTime;

                // Constant face lock
                Vector3 faceTarget = FacePos();
                if (faceTarget != cam.position)                         // safety: avoid LookRotation(zero)
                    cam.rotation = Quaternion.LookRotation(faceTarget - cam.position);

                // Shake & FOV
                if (elapsed < shakeDuration)
                {
                    cam.localPosition = originalLocalPos + Random.insideUnitSphere * shakeIntensity;
                    if (camComp != null)
                        camComp.fieldOfView = Mathf.Lerp(originalFov, targetFov, elapsed / shakeDuration);
                }
                else
                {
                    cam.localPosition = originalLocalPos;
                    if (camComp != null)
                        camComp.fieldOfView = targetFov;
                }

                // Fade to black
                if (fadeUI != null)
                    fadeUI.alpha = Mathf.Clamp01(elapsed / delayBeforeGameOver);

                yield return null;
            }

            // ── 9. Clean up and reload ───────────────────────────────────────────
            cam.localPosition = originalLocalPos;
            if (camComp != null) camComp.fieldOfView = originalFov;

            StopAllGameAudio();

            PauseManager.Instance?.Resume();
            AudioListener.pause = false;

            var load = SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex);
            while (load != null && !load.isDone)
                yield return null;
        }

        // ── Helpers ────────────────────────────────────────────────────────────────

        private void PlayDeathClip()
        {
            if (deathAnimationClip == null || enemyAnimator == null) return;

            enemyAnimator.enabled = true;
            enemyAnimator.speed = 1f;              // StalkerAI sets this to 0 while you look at it
            enemyAnimator.applyRootMotion = false; // keep the enemy where the camera is aiming
            AnimationPlayableUtilities.PlayClip(enemyAnimator, deathAnimationClip, out deathGraph);
        }

        private void OnDestroy()
        {
            if (deathGraph.IsValid()) deathGraph.Destroy();
        }

        private void AutoAssignReferences()
        {
            if (player == null)
            {
                GameObject pObj = GameObject.FindGameObjectWithTag("Player");
                if (pObj != null) player = pObj.transform;
            }

            if (playerCamera == null)
            {
                if (Camera.main != null)
                    playerCamera = Camera.main.transform;
                else
                {
                    Camera c = FindObjectOfType<Camera>();
                    if (c != null) playerCamera = c.transform;
                }
            }

            if (enemyAnimator == null)
                enemyAnimator = GetComponentInChildren<Animator>();
        }

        private Transform ResolveCamera()
        {
            if (playerCamera != null) return playerCamera;
            if (Camera.main != null) return Camera.main.transform;
            Camera c = FindObjectOfType<Camera>();
            return c != null ? c.transform : null;
        }

        /// <summary>
        /// Disables every MonoBehaviour whose type name contains any of the
        /// movement/camera keywords. Add your own script names to the array if needed.
        /// </summary>
        private void FreezePlayer(Transform cam)
        {
            string[] freezeKeywords = new[]
            {
                "PlayerController", "PlayerLocomotion", "PlayerMovement",
                "PlayerCamera",     "FirstPersonController", "CharacterController",
                "FPSController",    "PlayerLook",             "MouseLook",
                "CinemachineBrain", "WaterInteraction"
            };

            if (player != null)
            {
                // Also stops interaction and equipment. Never released: the scene reloads.
                var controls = player.GetComponentInChildren<MyGame.Player.PlayerController>();
                if (controls != null) controls.Permissions.Block(MyGame.Player.PlayerCapability.All, "Death");

                foreach (MonoBehaviour mb in player.GetComponentsInChildren<MonoBehaviour>())
                {
                    foreach (string kw in freezeKeywords)
                    {
                        if (mb.GetType().Name.Contains(kw))
                        {
                            mb.enabled = false;
                            break;
                        }
                    }
                }

                // FMOD MIGRATION: Stop all FMOD Emitters on player
                foreach (var emitter in player.GetComponentsInChildren<FMODUnity.StudioEventEmitter>())
                    if (emitter.IsPlaying()) emitter.Stop();
            }

            // Also freeze any camera scripts sitting on the camera GameObject itself
            if (cam != null)
            {
                foreach (MonoBehaviour mb in cam.GetComponents<MonoBehaviour>())
                {
                    foreach (string kw in freezeKeywords)
                    {
                        if (mb.GetType().Name.Contains(kw))
                        {
                            mb.enabled = false;
                            break;
                        }
                    }
                }
            }
        }

        private void PlayJumpScareAudio()
        {
            // Prefer the directly assigned clip; fall back to StalkerAI's kill sound
            FMODUnity.EventReference evRef = jumpScareAudio;
            float offset = jumpScareAudioOffset;

            if (evRef.IsNull && stalkerAI != null)
            {
                evRef = stalkerAI.GetKillSound();
                offset = stalkerAI.GetKillSoundOffset();
            }

            if (evRef.IsNull) return;

            FMOD.Studio.EventInstance jumpScareInst = FMODUnity.RuntimeManager.CreateInstance(evRef);
            jumpScareInst.setVolume(jumpScareVolume);

            // Note: Timeline offset is usually handled within FMOD events directly
            // but if absolutely needed we can set a parameter or timeline position:
            jumpScareInst.setTimelinePosition((int)(offset * 1000f)); // in milliseconds

            jumpScareInst.start();
            jumpScareInst.release();
        }

        private void StopAllGameAudio()
        {
            var sm = FindObjectOfType<SoundManager>();
            if (sm != null) sm.StopAllBGM();

            foreach (var emitter in FindObjectsOfType<FMODUnity.StudioEventEmitter>())
                if (emitter != null && emitter.IsPlaying()) emitter.Stop();
        }

        // ── Gizmos ─────────────────────────────────────────────────────────────────

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = gizmoColor;
            Gizmos.DrawSphere(transform.position, killDistance);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, killDistance);
        }
    }
}
