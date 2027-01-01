using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MyGame.AI
{
    /// <summary>
    /// Playables-based animation driver — no Animator Controller required.
    /// </summary>
    public class EnemyAnimatorDriver : MonoBehaviour
    {
        public enum MovementMode
        {
            Idle = 0,
            Patrol = 1,
            Investigate = 2,
            Chase = 3,
            Search = 4
        }

        [Tooltip("Animator on the enemy model. Leave empty to auto-find in children.")]
        [SerializeField] private Animator animator;
        [SerializeField] private bool autoFindAnimator = true;

        [Header("Looping State Clips")]
        [SerializeField] private AnimationClip idleClip;
        [SerializeField] private AnimationClip patrolClip;
        [SerializeField] private AnimationClip searchClip;
        [SerializeField] private AnimationClip investigateClip;
        [SerializeField] private AnimationClip chaseClip;

        [Header("One-Shot Stop Clips")]
        [Tooltip("Played at each patrol waypoint, then returns to Patrol loop.")]
        [SerializeField] private AnimationClip patrolStopClip;
        [Tooltip("Played when enemy first hears a sound, then flows into Investigate loop.")]
        [SerializeField] private AnimationClip investigateStopClip;
        [Tooltip("Played just before Chase starts, then flows into Chase loop.")]
        [SerializeField] private AnimationClip preChaseStopClip;

        [Tooltip("Optional one-shot played when the enemy stops to turn around during Chase. " +
                  "If empty, the enemy just rotates and resumes without a clip.")]
        [SerializeField] private AnimationClip turnAroundClip;

        [Header("Named Transition Clips (optional)")]
        [SerializeField] private AnimationClip patrolToInvestigateClip;
        [SerializeField] private AnimationClip investigateToChaseClip;

        [Header("Playback Speeds")]
        [SerializeField, Range(0.1f, 5f)] private float patrolSpeed = 1f;
        [SerializeField, Range(0.1f, 5f)] private float searchSpeed = 1f;
        [SerializeField, Range(0.1f, 5f)] private float investigateSpeed = 1f;
        [SerializeField, Range(0.1f, 5f)] private float chaseSpeed = 1f;
        [SerializeField, Range(0.1f, 5f)] private float oneShotSpeed = 1f;

        [Header("Crossfade")]
        [SerializeField, Range(0f, 2f)] private float crossfadeDuration = 0.2f;

        [Header("Recovery & Debug")]
        [SerializeField] private bool enableAutoRecovery = true;
        [SerializeField, Range(0.1f, 10f)] private float recoveryTimeout = 1.5f;
        [SerializeField] private bool verboseLogging = false;

        // Playables
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClipPlayable[] slots = new AnimationClipPlayable[2];
        private double[] slotLengths = new double[2];
        private bool[] slotLoops = new bool[2];
        private int activeSlot = 0;

        // State
        private MovementMode currentMode = MovementMode.Idle;
        private MovementMode pendingMode = MovementMode.Idle;
        private bool initialized = false;
        private Coroutine activeRoutine = null;

        /// <summary>
        /// When true, the driver is playing a critical one-shot (investigate-stop,
        /// pre-chase-stop, named transition) that must not be interrupted by the
        /// behavior graph calling SetMovementMode mid-clip.
        /// SetMovementMode queues the request instead and applies it when the
        /// one-shot finishes.
        /// </summary>
        private bool criticalOneShotPlaying = false;
        private MovementMode queuedMode = MovementMode.Idle;
        private float queuedSpeed = -1f;
        private bool hasPendingQueue = false;

        // Recovery
        private double lastRecoveryCheckTime = 0.0;
        private float stuckTimer = 0f;
        private bool recoveryInProgress = false;

        // ─── Unity Messages ───────────────────────────────────────────────

        private void Awake()
        {
            if (animator == null && autoFindAnimator)
                animator = GetComponentInChildren<Animator>();

            if (animator == null)
            {
                Debug.LogWarning("[EnemyAnimatorDriver] No Animator found.");
                return;
            }

            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            BuildGraph();
        }

        private void Update()
        {
            if (!graph.IsValid() || !mixer.IsValid()) return;
            ManualLoopActiveSlot();
            TickRecovery();
        }

        private void OnDestroy() => DestroyGraph();

        // ─── Public API ───────────────────────────────────────────────────

        /// <summary>
        /// Request a movement mode transition.
        /// If a critical one-shot is currently playing, the request is queued and
        /// applied the moment the one-shot finishes — so the behavior graph can
        /// never cut a reaction animation short.
        /// </summary>
        public void SetMovementMode(MovementMode mode, float speed = -1f)
        {
            if (animator == null) return;

            float resolvedSpeed = speed > 0f ? speed : GetDefaultSpeed(mode);

            Log($"SetMovementMode → {mode} (speed={resolvedSpeed}) | current={currentMode} pending={pendingMode} critical={criticalOneShotPlaying}");

            if (!initialized)
            {
                AnimationClip clip = GetLoopClip(mode);
                if (clip != null) PlayInstant(mode, clip, resolvedSpeed);
                initialized = true;
                pendingMode = mode;
                return;
            }

            // Critical one-shot in progress — queue this request instead of interrupting.
            // The coroutine will drain the queue when it finishes.
            if (criticalOneShotPlaying)
            {
                // Only keep the highest-priority queued request.
                // Chase > Investigate > Search > Patrol > Idle
                if (!hasPendingQueue || GetModePriority(mode) > GetModePriority(queuedMode))
                {
                    queuedMode = mode;
                    queuedSpeed = resolvedSpeed;
                    hasPendingQueue = true;
                    Log($"  → queued (critical one-shot playing): {mode}");
                }
                return;
            }

            // Already there with nothing running — sync speed only.
            if (currentMode == mode && activeRoutine == null)
            {
                UpdateActiveSlotSpeed(resolvedSpeed);
                return;
            }

            // Already transitioning to this exact mode — don't interrupt.
            if (pendingMode == mode && activeRoutine != null)
            {
                Log($"  → already transitioning to {mode}, ignoring.");
                return;
            }

            // Different target — stop current routine and start fresh.
            StopActiveRoutine();
            pendingMode = mode;
            activeRoutine = StartCoroutine(TransitionTo(mode, resolvedSpeed));
        }

        /// <summary>
        /// Play the turn-around one-shot during Chase then return to the Chase loop.
        /// If no clip is assigned, does nothing — ChaseState handles rotation itself.
        /// </summary>
        public void PlayTurnAround()
        {
            if (turnAroundClip == null || !initialized) return;

            if (pendingMode == MovementMode.Chase && activeRoutine != null)
            {
                Log("PlayTurnAround: already in chase transition, ignoring.");
                return;
            }

            StopActiveRoutine();
            pendingMode = MovementMode.Chase;
            activeRoutine = StartCoroutine(OneShotThenReturn(turnAroundClip, MovementMode.Chase, critical: false));
        }

        /// <summary>
        /// Play the patrol-stop one-shot then return to the Patrol loop.
        /// This is NOT a critical one-shot — it can be interrupted by state changes.
        /// </summary>
        public void PlayPatrolStop()
        {
            if (patrolStopClip == null || !initialized) return;

            if (pendingMode == MovementMode.Patrol && activeRoutine != null)
            {
                Log("PlayPatrolStop: already returning to Patrol, ignoring.");
                return;
            }

            StopActiveRoutine();
            pendingMode = MovementMode.Patrol;
            activeRoutine = StartCoroutine(OneShotThenReturn(patrolStopClip, MovementMode.Patrol, critical: false));
        }

        /// <summary>
        /// Immediately stop the driver's graph and routines. Exposed so external controllers
        /// (e.g., cutscenes) can forcibly halt all Playable-driven animation.
        /// </summary>
        public void Stop()
        {
            StopActiveRoutine();
            criticalOneShotPlaying = false;
            hasPendingQueue = false;
            if (graph.IsValid()) DestroyGraph();
            initialized = false;
            Log("Stop: PlayableGraph destroyed and driver halted.");
        }

        /// <summary>
        /// Play a single non-looping death (or cutscene) animation clip via the driver.
        /// Leaves the driver in a halted state after the clip finishes so the final pose remains.
        /// </summary>
        public void PlayDeathAnimation(AnimationClip clip)
        {
            if (clip == null) return;
            if (animator == null) return;

            // Ensure graph exists
            if (!graph.IsValid()) BuildGraph();

            StopActiveRoutine();
            activeRoutine = StartCoroutine(PlayDeathRoutine(clip));
        }

        private IEnumerator PlayDeathRoutine(AnimationClip clip)
        {
            Log($"PlayDeathAnimation: {clip.name}");
            criticalOneShotPlaying = true;

            // Use internal PlayOneShotClip which will crossfade and play the clip
            yield return PlayOneShotClip(clip, oneShotSpeed);

            // After the clip finishes, keep the graph alive but prevent further transitions
            criticalOneShotPlaying = false;
            hasPendingQueue = false;
            activeRoutine = null;

            // Intentionally DO NOT restore a looping slot so the final frame of the clip remains
            Log("PlayDeathAnimation complete — driver left on final frame.");
        }

        // ─── Core Transition Coroutines ───────────────────────────────────

        private IEnumerator TransitionTo(MovementMode target, float targetSpeed)
        {
            Log($"TransitionTo: {currentMode} → {target}");

            // Pre-stop one-shot — CRITICAL: must finish before anything else runs
            AnimationClip preStop = GetPreStopClip(currentMode, target);
            if (preStop != null)
            {
                Log($"  Pre-stop (critical): {preStop.name}");
                criticalOneShotPlaying = true;
                yield return PlayOneShotClip(preStop, oneShotSpeed);
                criticalOneShotPlaying = false;

                // Check if a higher-priority mode was queued while we were locked
                if (hasPendingQueue)
                {
                    MovementMode nextMode = queuedMode;
                    float nextSpeed = queuedSpeed;
                    hasPendingQueue = false;
                    Log($"  Draining queue after pre-stop: {nextMode}");
                    // If the queued mode differs from our original target, redirect now
                    if (nextMode != target)
                    {
                        StopActiveRoutine();
                        pendingMode = nextMode;
                        activeRoutine = StartCoroutine(TransitionTo(nextMode, nextSpeed));
                        yield break;
                    }
                    // Otherwise fall through to the original target
                }
            }

            // Named transition clip — also CRITICAL
            AnimationClip named = GetNamedTransitionClip(currentMode, target);
            if (named != null)
            {
                Log($"  Named transition (critical): {named.name}");
                criticalOneShotPlaying = true;
                yield return PlayOneShotClip(named, oneShotSpeed);
                criticalOneShotPlaying = false;

                // Drain queue again after named transition
                if (hasPendingQueue)
                {
                    MovementMode nextMode = queuedMode;
                    float nextSpeed = queuedSpeed;
                    hasPendingQueue = false;
                    Log($"  Draining queue after named transition: {nextMode}");
                    if (nextMode != target)
                    {
                        StopActiveRoutine();
                        pendingMode = nextMode;
                        activeRoutine = StartCoroutine(TransitionTo(nextMode, nextSpeed));
                        yield break;
                    }
                }
            }

            // Target loop crossfade
            AnimationClip loop = GetLoopClip(target);
            if (loop != null)
            {
                Log($"  Crossfade to loop: {loop.name}");
                yield return CrossfadeToLoop(target, loop, targetSpeed);
            }
            else
            {
                Debug.LogWarning($"[EnemyAnimatorDriver] No loop clip for mode {target}!");
                currentMode = target;
            }

            activeRoutine = null;
        }

        /// <summary>
        /// Play a one-shot then crossfade back to the return loop.
        /// critical=false means SetMovementMode CAN interrupt this (used for patrol stop).
        /// </summary>
        private IEnumerator OneShotThenReturn(AnimationClip oneShot, MovementMode returnMode, bool critical)
        {
            Log($"OneShotThenReturn: {oneShot.name} → {returnMode} (critical={critical})");

            if (critical) criticalOneShotPlaying = true;
            yield return PlayOneShotClip(oneShot, oneShotSpeed);
            if (critical) criticalOneShotPlaying = false;

            // Drain queue if critical
            if (critical && hasPendingQueue)
            {
                MovementMode nextMode = queuedMode;
                float nextSpeed = queuedSpeed;
                hasPendingQueue = false;
                Log($"  Draining queue after OneShotThenReturn: {nextMode}");
                StopActiveRoutine();
                pendingMode = nextMode;
                activeRoutine = StartCoroutine(TransitionTo(nextMode, nextSpeed));
                yield break;
            }

            AnimationClip loop = GetLoopClip(returnMode);
            if (loop != null)
                yield return CrossfadeToLoop(returnMode, loop, GetDefaultSpeed(returnMode));

            activeRoutine = null;
            Log($"OneShotThenReturn complete → {currentMode}");
        }

        // ─── Low-level Playable Operations ───────────────────────────────

        private void PlayInstant(MovementMode mode, AnimationClip clip, float speed)
        {
            if (!graph.IsValid()) return;

            int next = 1 - activeSlot;
            ReplaceSlot(next, clip, speed, loop: true);
            mixer.SetInputWeight(activeSlot, 0f);
            mixer.SetInputWeight(next, 1f);
            DestroySlot(activeSlot);
            activeSlot = next;
            currentMode = mode;
            ResetRecoveryTrackers();
        }

        private IEnumerator PlayOneShotClip(AnimationClip clip, float speed)
        {
            if (clip == null || !graph.IsValid()) yield break;

            int next = 1 - activeSlot;
            ReplaceSlot(next, clip, speed, loop: false);

            float startTime = Time.time;
            yield return CrossfadeWeights(activeSlot, next, crossfadeDuration);

            DestroySlot(activeSlot);
            activeSlot = next;
            ResetRecoveryTrackers();

            float elapsed = Time.time - startTime;
            float clipLength = clip.length / Mathf.Max(0.0001f, speed);
            float remaining = Mathf.Max(0f, clipLength - elapsed);

            Log($"PlayOneShotClip: {clip.name} | total={clipLength:F3}s remaining={remaining:F3}s");
            yield return new WaitForSeconds(remaining);
        }

        private IEnumerator CrossfadeToLoop(MovementMode mode, AnimationClip clip, float speed)
        {
            if (clip == null || !graph.IsValid()) yield break;

            int next = 1 - activeSlot;
            ReplaceSlot(next, clip, speed, loop: true);

            yield return CrossfadeWeights(activeSlot, next, crossfadeDuration);

            DestroySlot(activeSlot);
            activeSlot = next;
            currentMode = mode;
            ResetRecoveryTrackers();
            Log($"CrossfadeToLoop done → mode={currentMode}");
        }

        private IEnumerator CrossfadeWeights(int fromSlot, int toSlot, float duration)
        {
            float elapsed = 0f;
            duration = Mathf.Max(0.01f, duration);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                mixer.SetInputWeight(fromSlot, 1f - t);
                mixer.SetInputWeight(toSlot, t);
                yield return null;
            }

            mixer.SetInputWeight(fromSlot, 0f);
            mixer.SetInputWeight(toSlot, 1f);
        }

        // ─── Slot Helpers ─────────────────────────────────────────────────

        private void ReplaceSlot(int index, AnimationClip clip, float speed, bool loop)
        {
            if (slots[index].IsValid())
            {
                mixer.DisconnectInput(index);
                slots[index].Destroy();
            }

            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetSpeed(speed);
            playable.SetTime(0.0);

            slots[index] = playable;
            slotLengths[index] = clip.length;
            slotLoops[index] = loop;

            mixer.ConnectInput(index, playable, 0);
            mixer.SetInputWeight(index, 0f);
        }

        private void DestroySlot(int index)
        {
            if (slots[index].IsValid())
            {
                mixer.DisconnectInput(index);
                slots[index].Destroy();
                slots[index] = new AnimationClipPlayable();
            }
            slotLengths[index] = 0.0;
            slotLoops[index] = false;
        }

        private void UpdateActiveSlotSpeed(float speed)
        {
            if (slots[activeSlot].IsValid())
                slots[activeSlot].SetSpeed(speed);
        }

        // ─── Manual Looping ───────────────────────────────────────────────

        private void ManualLoopActiveSlot()
        {
            if (!slots[activeSlot].IsValid()) return;
            if (!slotLoops[activeSlot]) return;

            double len = slotLengths[activeSlot];
            if (len <= 0.0) return;

            double t = slots[activeSlot].GetTime();
            if (t >= len - 0.0001)
                slots[activeSlot].SetTime(t % len);
        }

        // ─── Recovery ─────────────────────────────────────────────────────

        private void TickRecovery()
        {
            if (!enableAutoRecovery) return;
            if (recoveryInProgress) return;
            if (activeRoutine != null) return;
            if (!slots[activeSlot].IsValid()) return;

            double currentTime = slots[activeSlot].GetTime();
            if (Mathf.Approximately((float)currentTime, (float)lastRecoveryCheckTime))
                stuckTimer += Time.deltaTime;
            else
            {
                stuckTimer = 0f;
                lastRecoveryCheckTime = currentTime;
            }

            if (stuckTimer >= recoveryTimeout)
            {
                Debug.LogWarning($"[EnemyAnimatorDriver] Stalled for mode={currentMode}. Recovering…");
                StartCoroutine(RecoverGraph());
            }
        }

        private IEnumerator RecoverGraph()
        {
            recoveryInProgress = true;
            criticalOneShotPlaying = false;
            hasPendingQueue = false;
            StopActiveRoutine();
            DestroyGraph();
            BuildGraph();

            AnimationClip clip = GetLoopClip(currentMode);
            if (clip != null) PlayInstant(currentMode, clip, GetDefaultSpeed(currentMode));

            yield return null;
            yield return null;

            ResetRecoveryTrackers();
            recoveryInProgress = false;
        }

        private void ResetRecoveryTrackers()
        {
            stuckTimer = 0f;
            lastRecoveryCheckTime = slots[activeSlot].IsValid()
                ? slots[activeSlot].GetTime() : 0.0;
        }

        // ─── Graph Lifecycle ──────────────────────────────────────────────

        private void BuildGraph()
        {
            graph = PlayableGraph.Create("EnemyAnimatorDriver");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            var output = AnimationPlayableOutput.Create(graph, "Animation", animator);
            mixer = AnimationMixerPlayable.Create(graph, 2, true);
            output.SetSourcePlayable(mixer);
            output.SetWeight(1f);

            for (int i = 0; i < 2; i++)
            {
                slots[i] = new AnimationClipPlayable();
                slotLengths[i] = 0.0;
                slotLoops[i] = false;
                mixer.SetInputWeight(i, 0f);
            }

            graph.Play();
            Log("PlayableGraph built.");
        }

        private void DestroyGraph()
        {
            for (int i = 0; i < 2; i++) DestroySlot(i);
            if (mixer.IsValid()) mixer.Destroy();
            if (graph.IsValid()) graph.Destroy();
        }

        private void StopActiveRoutine()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
        }

        // ─── Priority ─────────────────────────────────────────────────────

        /// <summary>
        /// Higher number = higher priority. Chase always wins over Investigate
        /// when both are queued during a critical one-shot.
        /// </summary>
        private int GetModePriority(MovementMode mode) => mode switch
        {
            MovementMode.Chase => 5,
            MovementMode.Investigate => 4,
            MovementMode.Search => 3,
            MovementMode.Patrol => 2,
            MovementMode.Idle => 1,
            _ => 0
        };

        // ─── Lookup Tables ────────────────────────────────────────────────

        private AnimationClip GetLoopClip(MovementMode mode) => mode switch
        {
            MovementMode.Idle => idleClip,
            MovementMode.Patrol => patrolClip,
            MovementMode.Search => searchClip,
            MovementMode.Investigate => investigateClip,
            MovementMode.Chase => chaseClip,
            _ => null
        };

        private float GetDefaultSpeed(MovementMode mode) => mode switch
        {
            MovementMode.Patrol => patrolSpeed,
            MovementMode.Search => searchSpeed,
            MovementMode.Investigate => investigateSpeed,
            MovementMode.Chase => chaseSpeed,
            _ => 1f
        };

        private AnimationClip GetPreStopClip(MovementMode from, MovementMode to)
        {
            if (from == MovementMode.Patrol && to == MovementMode.Investigate) return investigateStopClip;
            if (from == MovementMode.Investigate && to == MovementMode.Chase) return preChaseStopClip;
            return null;
        }

        private AnimationClip GetNamedTransitionClip(MovementMode from, MovementMode to)
        {
            if (from == MovementMode.Patrol && to == MovementMode.Investigate) return patrolToInvestigateClip;
            if (from == MovementMode.Investigate && to == MovementMode.Chase) return investigateToChaseClip;
            return null;
        }

        private void Log(string msg)
        {
            if (verboseLogging) Debug.Log($"[EnemyAnimatorDriver] {msg}");
        }
    }
}