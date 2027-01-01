using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace MyGame.World
{
    /// <summary>
    /// Animates position, rotation and scale between the starting pose ("closed") and an
    /// end pose ("open"), with separate curves for opening and closing.
    /// </summary>
    [AddComponentMenu("World/Transformer")]
    public class Transformer : MonoBehaviour
    {
        public enum PlayMode { Once, Loop, PingPong }
        public enum ValueMode { Offset, ExactValue }   // only used to upgrade the first version
        public enum SpaceMode { Local, World }

        [Serializable]
        public class Channel
        {
            public bool enabled;
            public Vector3 closedPose, openPose;
            [Tooltip("Rotation only: degrees turned from closed to open. 720 = two full turns.")]
            public Vector3 turn;
            public Vector3 extraTurns;                 // only used to upgrade older data
            public bool initialized, turnSet;
            [Tooltip("Position: distance moved. Scale: size multiplier.")]
            public Vector3 delta;
            public bool deltaSet, pending;             // pending: closed captured, waiting for open
            public Transform pendingParent;
            [Tooltip("Time (0-1) left to right. 0 = closed, 1 = open. Above 1 overshoots.")]
            public AnimationCurve openCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            [Tooltip("Time (0-1) left to right. 0 = still open, 1 = fully closed.")]
            public AnimationCurve closeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            public ValueMode mode = ValueMode.Offset;
            public Vector3 value;

            [NonSerialized] public float progress;     // 0 = closed, 1 = open
        }

        [SerializeField, Tooltip("What to move. Empty = this object.")] private Transform target;
        [SerializeField, Tooltip("Local: movement follows the object's own rotation. World: along the world axes.")] private SpaceMode space = SpaceMode.Local;
        [SerializeField, HideInInspector] private bool posesSet;

        [SerializeField] private Channel position = new Channel { enabled = true, value = new Vector3(0f, 2f, 0f) };
        [SerializeField] private Channel rotation = new Channel { value = new Vector3(0f, 90f, 0f) };
        [SerializeField] private Channel scale = new Channel();

        [SerializeField, Min(0.01f)] private float openDuration = 1f;
        [SerializeField, Min(0.01f)] private float closeDuration = 1f;
        [SerializeField, Min(0f), Tooltip("Wait before moving.")] private float startDelay = 0f;
        [SerializeField, Tooltip("Keep moving while the game is paused.")] private bool ignoreTimeScale = false;

        [SerializeField, Tooltip("Once: one move. Loop: closed to open, again and again. Ping Pong: there and back.")]
        private PlayMode playMode = PlayMode.Once;
        [SerializeField, Min(0), Tooltip("Loop and Ping Pong: how many cycles. 0 = forever.")] private int cycles = 0;
        [SerializeField, Min(0f), Tooltip("Loop and Ping Pong: rest between moves.")] private float pause = 0f;
        [SerializeField] private bool playOnStart = false;
        [SerializeField, Tooltip("Begin the scene in the open pose.")] private bool startOpen = false;

        [SerializeField] private UnityEvent onOpened = new UnityEvent();
        [SerializeField] private UnityEvent onClosed = new UnityEvent();

        private Coroutine running;
        private bool wantsOpen;
        private bool looping;

        public bool IsMoving => running != null;
        public bool IsLooping => running != null && looping;
        public Transform Target => target != null ? target : transform;

        private bool bound;
        private Vector3 fromPosition, toPosition, fromScale, toScale;
        private Quaternion fromRotation;

        private void Awake()
        {
            Bind();
            wantsOpen = startOpen;
            position.progress = rotation.progress = scale.progress = startOpen ? 1f : 0f;
            Apply();
        }

        private void Start()
        {
            if (playOnStart) Play();
        }

        // ───────────── Poses ─────────────
        // Only the CHANGE from closed to open is saved. Wherever the object is placed is "closed",
        // so it can be moved, re-parented or duplicated freely. 0 = position, 1 = rotation, 2 = scale.

        private Channel Get(int i) => i == 0 ? position : i == 1 ? rotation : scale;

        /// <summary>Converts earlier data to "change from closed". Returns true if something changed.</summary>
        public bool UpgradeData()
        {
            bool changed = false;
            for (int i = 0; i < 3; i++)
            {
                Channel c = Get(i);
                if (c.deltaSet) continue;
                bool hasPoses = c.initialized || posesSet;

                if (i == 0)
                {
                    c.delta = c.value;
                    if (hasPoses)
                    {
                        Vector3 move = c.openPose - c.closedPose;
                        Transform parent = Target.parent;
                        if (space == SpaceMode.Local)
                        {
                            if (parent != null) move = parent.TransformVector(move);
                            move = Quaternion.Inverse(Target.rotation) * move;
                        }
                        c.delta = move;
                    }
                }
                else if (i == 1)
                {
                    if (!c.turnSet)
                        c.turn = hasPoses ? Difference(c.closedPose, c.openPose) + c.extraTurns * 360f : c.value;
                    c.turnSet = true;
                }
                else c.delta = hasPoses ? Divide(c.openPose, c.closedPose) : Vector3.one;

                c.deltaSet = true;
                changed = true;
            }
            return changed;
        }

        /// <summary>Takes the current placement as closed and works out where open is.</summary>
        public void Bind()
        {
            UpgradeData();
            Transform tr = Target;
            fromPosition = toPosition = tr.localPosition;
            fromRotation = tr.localRotation;
            fromScale = tr.localScale;
            toScale = Vector3.Scale(fromScale, scale.delta);

            Vector3 move = space == SpaceMode.Local ? tr.rotation * position.delta : position.delta;
            Vector3 open = tr.position + move; // a real distance, whatever the parent's scale
            toPosition = tr.parent != null ? tr.parent.InverseTransformPoint(open) : open;
            bound = true;
        }

        public void CaptureClosed(int i)
        {
            UpgradeData();
            Channel c = Get(i);
            Transform tr = Target;
            c.closedPose = i == 0 ? tr.position : i == 1 ? tr.localEulerAngles : tr.localScale;
            // Position is remembered relative to the parent, in case the parent is moved meanwhile.
            if (i == 0 && tr.parent != null) c.closedPose = tr.localPosition;
            c.pendingParent = tr.parent;
            c.pending = true;
        }

        /// <summary>True between Capture Closed and Capture Open (and the parent has not changed).</summary>
        public bool CanCaptureOpen(int i) => Get(i).pending && Get(i).pendingParent == Target.parent;

        /// <summary>Saves the change since Capture Closed, then puts the object back to closed.</summary>
        public void CaptureOpen(int i)
        {
            if (!CanCaptureOpen(i)) return;
            Channel c = Get(i);
            Transform tr = Target;

            if (i == 0)
            {
                Vector3 closed = tr.parent != null ? tr.parent.TransformPoint(c.closedPose) : c.closedPose;
                Vector3 move = tr.position - closed;
                c.delta = space == SpaceMode.Local ? Quaternion.Inverse(tr.rotation) * move : move;
                tr.position = closed;
            }
            else if (i == 1)
            {
                c.turn = Difference(c.closedPose, tr.localEulerAngles);
                tr.localEulerAngles = c.closedPose;
            }
            else
            {
                c.delta = Divide(tr.localScale, c.closedPose);
                tr.localScale = c.closedPose;
            }
            c.pending = false;
        }

        /// <summary>The open pose becomes the closed one: the object moves there and the change reverses.</summary>
        public void SwapPoses(int i)
        {
            Bind();
            Channel c = Get(i);
            Transform tr = Target;
            if (i == 0)
            {
                tr.localPosition = toPosition;
                c.delta = -c.delta;
            }
            else if (i == 1)
            {
                tr.localRotation = fromRotation * Quaternion.Euler(c.turn);
                c.turn = -c.turn;
            }
            else
            {
                tr.localScale = toScale;
                c.delta = Divide(Vector3.one, c.delta);
            }
            c.pending = false;
        }

        // Per-axis ratio. A zero size cannot be multiplied back, so it stays as it is.
        private static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(
            Mathf.Abs(b.x) < 0.0001f ? 1f : a.x / b.x,
            Mathf.Abs(b.y) < 0.0001f ? 1f : a.y / b.y,
            Mathf.Abs(b.z) < 0.0001f ? 1f : a.z / b.z);

        // Shortest rotation from one pose to another, in the closed pose's own axes.
        private static Vector3 Difference(Vector3 from, Vector3 to)
        {
            Quaternion q = Quaternion.Inverse(Quaternion.Euler(from)) * Quaternion.Euler(to);
            q.ToAngleAxis(out float angle, out Vector3 axis);
            angle = Mathf.DeltaAngle(0f, angle);
            if (Mathf.Abs(angle) < 0.01f) return Vector3.zero;

            // A turn around one axis stays on that axis.
            for (int i = 0; i < 3; i++)
                if (Mathf.Abs(axis[i]) > 0.999f)
                {
                    Vector3 single = Vector3.zero;
                    single[i] = angle * Mathf.Sign(axis[i]);
                    return single;
                }

            Vector3 e = q.eulerAngles;
            return new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.y), Mathf.DeltaAngle(0f, e.z));
        }

        private void SetProgress(float positionK, float rotationK, float scaleK)
        {
            position.progress = positionK;
            rotation.progress = rotationK;
            scale.progress = scaleK;
            Apply();
        }

        /// <summary>Where the curves put each channel at time t (0-1), used by the preview. Call Bind first.</summary>
        public void Sample(float t, bool opening)
        {
            float K(Channel c) => opening ? c.openCurve.Evaluate(t) : 1f - c.closeCurve.Evaluate(t);
            SetProgress(K(position), K(rotation), K(scale));
        }

        private void Apply()
        {
            if (!bound) return;
            Transform tr = Target;
            if (position.enabled)
                tr.localPosition = Vector3.LerpUnclamped(fromPosition, toPosition, position.progress);
            // Multiplying the angle (not blending two orientations) allows any number of turns.
            if (rotation.enabled)
                tr.localRotation = fromRotation * Quaternion.Euler(rotation.turn * rotation.progress);
            if (scale.enabled)
                tr.localScale = Vector3.LerpUnclamped(fromScale, toScale, scale.progress);
        }

        // ───────────── Playback ─────────────

        /// <summary>Opens using the chosen Play Mode.</summary>
        public void Play() => Open();

        [ContextMenu("Open (Play Mode)")]
        public void Open() => Begin(true, playMode);

        /// <summary>Stops any loop and closes once.</summary>
        [ContextMenu("Close (Play Mode)")]
        public void Close() => Begin(false, PlayMode.Once);

        public void Toggle()
        {
            if (wantsOpen) Close();
            else Open();
        }

        /// <summary>Freezes where it is.</summary>
        public void Stop()
        {
            if (running != null) StopCoroutine(running);
            running = null;
        }

        private void OnDisable() => running = null;

        private void Begin(bool open, PlayMode mode)
        {
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            Stop();
            wantsOpen = open;
            looping = mode != PlayMode.Once;
            running = StartCoroutine(Run(open, mode));
        }

        private IEnumerator Run(bool open, PlayMode mode)
        {
            yield return null; // so IsMoving is correct even for an instant move
            if (startDelay > 0f) yield return Wait(startDelay);

            if (mode == PlayMode.Once)
            {
                yield return Move(open);
            }
            else
            {
                for (int i = 0; cycles == 0 || i < cycles; i++)
                {
                    // Loop: always closed -> open, jumping back between cycles.
                    if (mode == PlayMode.Loop)
                    {
                        if (i > 0 || AtOpen()) SetProgress(0f, 0f, 0f);
                        yield return Move(true);
                        if (pause > 0f) yield return Wait(pause);
                    }
                    // Ping Pong: there and back. If it starts open, the way back comes first.
                    else
                    {
                        bool first = !AtOpen();
                        yield return Move(first);
                        if (pause > 0f) yield return Wait(pause);
                        yield return Move(!first);
                        if (pause > 0f) yield return Wait(pause);
                    }
                }
            }
            running = null;
        }

        private bool AtOpen()
        {
            foreach (Channel c in new[] { position, rotation, scale })
                if (c.enabled && c.progress < 0.999f) return false;
            return true;
        }

        private IEnumerator Move(bool open)
        {
            float goal = open ? 1f : 0f;
            float p = position.progress, r = rotation.progress, s = scale.progress;

            // Reversing halfway takes only the time needed for the remaining distance.
            float Left(Channel c) => c.enabled ? Mathf.Clamp01(Mathf.Abs(goal - c.progress)) : 0f;
            float duration = (open ? openDuration : closeDuration) * Mathf.Max(Left(position), Left(rotation), Left(scale));

            float K(Channel c, float from, float t) =>
                Mathf.LerpUnclamped(from, goal, (open ? c.openCurve : c.closeCurve).Evaluate(t));

            if (duration <= 0f) yield return null; // never let a loop freeze the editor

            for (float time = 0f; time < duration; time += ignoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime)
            {
                float t = time / duration;
                SetProgress(K(position, p, t), K(rotation, r, t), K(scale, s, t));
                yield return null;
            }
            SetProgress(K(position, p, 1f), K(rotation, r, 1f), K(scale, s, 1f));
            (open ? onOpened : onClosed).Invoke();
        }

        // Always yields at least one frame, so a loop can never freeze the game.
        private IEnumerator Wait(float seconds)
        {
            if (seconds <= 0f) yield return null;
            else if (ignoreTimeScale) yield return new WaitForSecondsRealtime(seconds);
            else yield return new WaitForSeconds(seconds);
        }

        private void OnDrawGizmosSelected()
        {
            if (!position.enabled || !position.deltaSet) return;
            Transform tr = Target;
            Vector3 a = tr.position;
            if (Application.isPlaying && bound)
                a = tr.parent != null ? tr.parent.TransformPoint(fromPosition) : fromPosition;
            Vector3 b = a + (space == SpaceMode.Local ? tr.rotation * position.delta : position.delta);
            Gizmos.color = Color.gray;
            Gizmos.DrawWireSphere(a, 0.1f);
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(b, 0.1f);
            Gizmos.DrawLine(a, b);
        }
    }
}
