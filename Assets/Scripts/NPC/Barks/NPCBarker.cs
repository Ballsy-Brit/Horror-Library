using System.Collections;
using System.Collections.Generic;
using FMODUnity;
using TMPro;
using UnityEngine;
using MyGame.Player;

namespace MyGame.NPC
{
    /// <summary>
    /// Makes an NPC "bark": when the player walks near, they say one short line - FMOD voice (optional)
    /// plus a small camera-facing 3D text floating above them, no background panel.
    ///
    /// Works on its own or next to a NPCCharacter (it then reuses that character's profile, so ONE asset
    /// holds both the conversations and the barks). What gets barked depends on bark entries chosen by
    /// priority + conditions, exactly like dialogue entries - so it changes with progression.
    ///
    /// Barks never overlap, respect a cooldown, and are cut off the moment a dialogue starts.
    /// </summary>
    public class NPCBarker : MonoBehaviour
    {
        [Header("Content")]
        [Tooltip("Optional. If empty, uses the profile of a NPCCharacter on this same object.")]
        [SerializeField] private NPCProfile profile;
        [Tooltip("Only needed if there's no profile / NPCCharacter. Must match the ID used by event actions.")]
        [SerializeField] private string characterIdOverride;
        [Tooltip("Barks specific to this scene instance, added after the profile's.")]
        [SerializeField] private List<BarkEntry> sceneBarkEntries = new List<BarkEntry>();

        [Header("Proximity Trigger")]
        [Tooltip("Player closer than this triggers a bark.")]
        [SerializeField, Min(0.1f)] private float triggerRadius = 6f;
        [Tooltip("Player must go beyond this before the NPC can bark 'a new pass' again. Keep larger than the trigger radius.")]
        [SerializeField, Min(0.1f)] private float rearmRadius = 9f;
        [Tooltip("Minimum seconds between barks.")]
        [SerializeField, Min(0f)] private float cooldown = 8f;
        [Range(0f, 100f)]
        [SerializeField] private float barkChance = 100f;
        [Tooltip("If on, keeps barking (respecting cooldown) while the player stays nearby, not only on entering.")]
        [SerializeField] private bool repeatWhileNearby = false;
        [SerializeField] private bool suppressDuringDialogue = true;
        [Tooltip("Seconds between distance checks. 0.25 is plenty.")]
        [SerializeField, Min(0.05f)] private float checkInterval = 0.25f;

        [Header("Floating Text")]
        [Tooltip("Where the text floats. Empty = this transform.")]
        [SerializeField] private Transform textAnchor;
        [Tooltip("World-space offset above the anchor.")]
        [SerializeField] private Vector3 textOffset = new Vector3(0f, 2.2f, 0f);
        [SerializeField] private TMP_FontAsset fontAsset;
        [Tooltip("TextMeshPro 3D font size. Roughly 1 unit = 0.1 world metre; tweak to taste.")]
        [SerializeField, Min(0.1f)] private float fontSize = 3f;
        [SerializeField] private Color textColor = new Color(1f, 1f, 1f, 1f);
        [Tooltip("Width in world units before the text wraps.")]
        [SerializeField, Min(0.5f)] private float textWidth = 6f;
        [SerializeField, Min(0f)] private float fadeInTime = 0.2f;
        [SerializeField, Min(0f)] private float fadeOutTime = 0.5f;
        [Tooltip("Automatic display time is at least this long.")]
        [SerializeField, Min(0.1f)] private float minDisplayTime = 1.5f;
        [Tooltip("Reading speed used for automatic display time.")]
        [SerializeField, Min(1f)] private float charsPerSecond = 14f;

        [Header("Audio")]
        [Tooltip("Where the voice is attached in 3D. Empty = this transform.")]
        [SerializeField] private Transform audioAttach;

        // ---------- Runtime ----------

        private class RuntimeBark
        {
            public BarkEntry Def;
            public bool Enabled;
            public bool Consumed;
            public int PickState = -1;
            public RuntimeBark(BarkEntry def) { Def = def; Enabled = def.StartsEnabled; }
        }

        private readonly List<RuntimeBark> barks = new List<RuntimeBark>();
        private bool built;

        private Transform playerTransform;
        private float nextCheckTime;
        private bool playerInside;
        private float lastBarkTime = -9999f;

        private TextMeshPro tmp;
        private Coroutine barkRoutine;
        private FMOD.Studio.EventInstance voiceInstance;
        private bool voiceActive;
        private Camera cam;

        private static readonly Dictionary<string, NPCBarker> registry = new Dictionary<string, NPCBarker>();

        public static bool TryGet(string characterId, out NPCBarker barker)
            => registry.TryGetValue(characterId ?? string.Empty, out barker);

        /// <summary>Raised when a bark starts. Hook subtitles/logs here.</summary>
        public event System.Action<BarkLine> OnBarked;

        public bool IsBarking => barkRoutine != null;

        public string CharacterId
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(characterIdOverride)) return characterIdOverride;
                var dc = GetComponent<NPCCharacter>();
                if (dc != null) return dc.CharacterId;
                if (profile != null && !string.IsNullOrWhiteSpace(profile.CharacterId)) return profile.CharacterId;
                return gameObject.name;
            }
        }

        // ---------- Unity ----------

        private void Awake() => EnsureBuilt();

        private void OnEnable()
        {
            EnsureBuilt();
            registry[CharacterId] = this;
            playerInside = false;
        }

        private void OnDisable()
        {
            string id = CharacterId;
            if (registry.TryGetValue(id, out var existing) && existing == this) registry.Remove(id);
            StopBark();
        }

        private void OnDestroy()
        {
            if (tmp != null) Destroy(tmp.gameObject);
        }

        private void Update()
        {
            if (IsBarking && suppressDuringDialogue && DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive)
                StopBark();

            if (Time.time < nextCheckTime) return;
            nextCheckTime = Time.time + checkInterval;

            if (!ResolvePlayer()) return;

            float sqr = (playerTransform.position - transform.position).sqrMagnitude;

            if (playerInside)
            {
                if (sqr > rearmRadius * rearmRadius) playerInside = false;
                else if (repeatWhileNearby) TryProximityBark();
            }
            else if (sqr <= triggerRadius * triggerRadius)
            {
                playerInside = true;
                TryProximityBark();
            }
        }

        private void LateUpdate()
        {
            if (tmp == null || !tmp.gameObject.activeSelf) return;

            Transform anchor = textAnchor != null ? textAnchor : transform;
            tmp.transform.position = anchor.position + textOffset;

            if (cam == null) cam = Camera.main;
            if (cam != null) tmp.transform.rotation = cam.transform.rotation; // billboard
        }

        private bool ResolvePlayer()
        {
            if (playerTransform != null) return true;

            if (PlayerInventory.Instance != null)
            {
                playerTransform = PlayerInventory.Instance.transform;
            }
            else
            {
                GameObject go = GameObject.FindGameObjectWithTag("Player");
                if (go != null) playerTransform = go.transform;
            }
            return playerTransform != null;
        }

        // ---------- Triggering ----------

        private void TryProximityBark()
        {
            if (IsBarking) return;
            if (Time.time < lastBarkTime + cooldown) return;
            if (suppressDuringDialogue && DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return;
            if (barkChance < 100f && Random.Range(0f, 100f) > barkChance) return;

            BarkInternal(null);
        }

        /// <summary>
        /// Barks now, ignoring proximity, cooldown and chance (used by events). Interrupts a bark in progress.
        /// entryId = null picks the best eligible entry; otherwise that specific entry (still must be enabled
        /// and have its conditions met).
        /// </summary>
        public bool Bark(string entryId = null)
        {
            EnsureBuilt();
            if (suppressDuringDialogue && DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive)
                return false;
            return BarkInternal(entryId);
        }

        private bool BarkInternal(string entryId)
        {
            RuntimeBark entry = string.IsNullOrEmpty(entryId) ? SelectBest() : Find(entryId);
            if (entry == null || !IsEligible(entry)) return false;

            if (!entry.Def.BarkSet.TryPick(ref entry.PickState, out BarkLine line)) return false;
            if (string.IsNullOrWhiteSpace(line.Text) && line.VoiceEvent.IsNull) return false;

            if (entry.Def.Once) entry.Consumed = true;

            lastBarkTime = Time.time;
            Play(line);
            OnBarked?.Invoke(line);
            return true;
        }

        // ---------- Playback ----------

        private void Play(BarkLine line)
        {
            StopBark();
            EnsureText();

            tmp.text = line.Text ?? string.Empty;
            tmp.alpha = 0f;
            tmp.gameObject.SetActive(!string.IsNullOrWhiteSpace(line.Text));
            LateUpdate(); // position immediately so it doesn't pop in at the origin

            float voiceLength = StartVoice(line);

            float duration = line.DisplayDuration > 0f
                ? line.DisplayDuration
                : Mathf.Max(minDisplayTime, (line.Text?.Length ?? 0) / charsPerSecond);
            duration = Mathf.Max(duration, voiceLength);

            barkRoutine = StartCoroutine(BarkRoutine(duration));
        }

        private IEnumerator BarkRoutine(float duration)
        {
            float t = 0f;
            while (t < fadeInTime)
            {
                t += Time.deltaTime;
                tmp.alpha = fadeInTime > 0f ? Mathf.Clamp01(t / fadeInTime) : 1f;
                yield return null;
            }
            tmp.alpha = 1f;

            float hold = Mathf.Max(0f, duration - fadeInTime - fadeOutTime);
            yield return new WaitForSeconds(hold);

            t = 0f;
            while (t < fadeOutTime)
            {
                t += Time.deltaTime;
                tmp.alpha = 1f - Mathf.Clamp01(t / fadeOutTime);
                yield return null;
            }

            barkRoutine = null;
            HideText();
        }

        /// <summary>Stops the current bark (text and voice) immediately.</summary>
        public void StopBark()
        {
            if (barkRoutine != null)
            {
                StopCoroutine(barkRoutine);
                barkRoutine = null;
            }
            StopVoice();
            HideText();
        }

        private void HideText()
        {
            if (tmp != null) tmp.gameObject.SetActive(false);
        }

        private float StartVoice(BarkLine line)
        {
            if (line.VoiceEvent.IsNull) return 0f;

            float length = 0f;
            try
            {
                voiceInstance = RuntimeManager.CreateInstance(line.VoiceEvent);
                RuntimeManager.AttachInstanceToGameObject(voiceInstance, audioAttach != null ? audioAttach : transform);
                voiceInstance.start();
                voiceInstance.release(); // FMOD frees it when it finishes; the handle stays usable for stop()
                voiceActive = true;

                FMOD.Studio.EventDescription desc = RuntimeManager.GetEventDescription(line.VoiceEvent);
                if (desc.isValid() && desc.getLength(out int ms) == FMOD.RESULT.OK)
                    length = Mathf.Clamp(ms / 1000f, 0f, 15f);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[NPCBarker] '{name}' failed to play bark voice: {e.Message}", this);
            }
            return length;
        }

        private void StopVoice()
        {
            if (!voiceActive) return;
            voiceActive = false;

            if (voiceInstance.isValid())
                voiceInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        }

        private void EnsureText()
        {
            if (tmp != null) return;

            // Deliberately NOT parented to the NPC: avoids inheriting the NPC's scale/rotation and
            // keeps the text readable. LateUpdate follows the anchor.
            var go = new GameObject("[Bark] " + name);
            tmp = go.AddComponent<TextMeshPro>();
            if (fontAsset != null) tmp.font = fontAsset;
            tmp.fontSize = fontSize;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(textWidth, 2f);
    #pragma warning disable 618
            tmp.enableWordWrapping = true;
    #pragma warning restore 618
            go.SetActive(false);
        }

        // ---------- Selection ----------

        private RuntimeBark SelectBest()
        {
            RuntimeBark best = null;
            for (int i = 0; i < barks.Count; i++)
            {
                RuntimeBark e = barks[i];
                if (!IsEligible(e)) continue;
                if (best == null || e.Def.Priority >= best.Def.Priority) best = e;
            }
            return best;
        }

        private static bool IsEligible(RuntimeBark e)
        {
            if (!e.Enabled) return false;
            if (e.Def.BarkSet == null || e.Def.BarkSet.LineCount == 0) return false;
            if (e.Def.Once && e.Consumed) return false;
            return e.Def.ConditionsMet();
        }

        private RuntimeBark Find(string entryId)
        {
            for (int i = 0; i < barks.Count; i++)
                if (barks[i].Def.EntryId == entryId) return barks[i];
            return null;
        }

        private void EnsureBuilt()
        {
            if (built) return;
            built = true;

            NPCProfile source = profile;
            if (source == null)
            {
                var dc = GetComponent<NPCCharacter>();
                if (dc != null) source = dc.Profile;
            }

            barks.Clear();
            if (source != null)
                foreach (var def in source.BarkEntries)
                    if (def != null) barks.Add(new RuntimeBark(def));
            foreach (var def in sceneBarkEntries)
                if (def != null) barks.Add(new RuntimeBark(def));
        }

        // ---------- Runtime API ----------

        public bool HasEntry(string entryId) { EnsureBuilt(); return Find(entryId) != null; }

        public bool SetEntryEnabled(string entryId, bool enabled)
        {
            EnsureBuilt();
            RuntimeBark e = Find(entryId);
            if (e == null)
            {
                Debug.LogWarning($"[NPCBarker] '{name}': no bark entry '{entryId}'.", this);
                return false;
            }
            e.Enabled = enabled;
            return true;
        }

        public bool ResetEntry(string entryId)
        {
            EnsureBuilt();
            RuntimeBark e = Find(entryId);
            if (e == null) return false;
            e.Consumed = false;
            e.PickState = -1;
            return true;
        }

        // ---------- Save / load ----------

        [System.Serializable]
        public class BarkEntryState { public string entryId; public bool enabled; public bool consumed; }

        [System.Serializable]
        public class BarkerState
        {
            public string characterId;
            public List<BarkEntryState> entries = new List<BarkEntryState>();
        }

        public BarkerState CaptureState()
        {
            EnsureBuilt();
            var state = new BarkerState { characterId = CharacterId };
            foreach (var b in barks)
                state.entries.Add(new BarkEntryState { entryId = b.Def.EntryId, enabled = b.Enabled, consumed = b.Consumed });
            return state;
        }

        public void RestoreState(BarkerState state)
        {
            if (state == null) return;
            EnsureBuilt();
            foreach (var s in state.entries)
            {
                RuntimeBark e = Find(s.entryId);
                if (e == null) continue;
                e.Enabled = s.enabled;
                e.Consumed = s.consumed;
            }
        }

        // ---------- Editor ----------

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, triggerRadius);
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, rearmRadius);

            Transform anchor = textAnchor != null ? textAnchor : transform;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(anchor.position + textOffset, new Vector3(textWidth * 0.1f, 0.2f, 0.01f));
        }

    #if UNITY_EDITOR
        private void OnValidate()
        {
            if (rearmRadius < triggerRadius) rearmRadius = triggerRadius;
            foreach (var b in sceneBarkEntries) b?.EnsureId();
        }
    #endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => registry.Clear();
    }
}
