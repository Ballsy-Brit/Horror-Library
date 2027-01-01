using UnityEngine;
using MyGame.Interaction;
using MyGame.Player;

namespace MyGame.NPC
{
    /// <summary>
    /// Makes an NPC/object dialogue-interactable.
    /// Simple standalone component that plays dialogue.
    /// 
    /// Attach this to any GameObject on the Interactable layer
    /// to enable dialogue interaction through the standard player interaction flow.
    /// 
    /// Usage:
    /// 1. Add NPCInteractable component to NPC GameObject
    /// 2. Assign a DialogueSequence ScriptableObject
    /// 3. NPC appears on Interactable layer
    /// 4. Player can raycast and interact: E to talk
    /// 5. Dialogue begins automatically
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class NPCInteractable : MonoBehaviour, IInteractable
    {
        [Header("Dialogue Configuration")]
        [Tooltip("The dialogue sequence to play when interacted with.")]
        [SerializeField] private DialogueSequence dialogueSequence;

        [Tooltip("Custom prompt text. Leave empty for default '[E] Talk'.")]
        [SerializeField] private string customPromptText = "";

        [Header("NPC Reference")]
        [Tooltip("Transform of the NPC's head/face for camera to focus on. If empty, uses this GameObject's transform.")]
        [SerializeField] private Transform npcSpeaksFromTransform;

        [Header("Interaction Settings")]
        [Tooltip("Can this dialogue be interacted with multiple times, or only once?")]
        [SerializeField] private bool oneTimeOnly = false;

        [Tooltip("Prevent further interaction if already talking.")]
        [SerializeField] private bool preventWhenDialogueActive = true;

        private bool hasBeenUsed = false;

        private void OnValidate()
        {
            // Ensure this GameObject is on the Interactable layer
            if (gameObject.layer != LayerMask.NameToLayer("Interactable"))
            {
                Debug.LogWarning($"[NPCInteractable] '{gameObject.name}' is not on the 'Interactable' layer. Interaction may not work.");
            }
        }

        public string GetInteractPrompt()
        {
            if (!string.IsNullOrEmpty(customPromptText))
                return customPromptText;

            return "[E] Talk";
        }

        public bool OnInteract(PlayerInventory inventory)
        {
            // Check if already used
            if (oneTimeOnly && hasBeenUsed)
            {
                Debug.Log("[NPCInteractable] This dialogue has already been used.");
                return false;
            }

            // Check if dialogue is already active
            if (preventWhenDialogueActive && DialogueManager.Instance?.IsDialogueActive == true)
            {
                Debug.Log("[NPCInteractable] Dialogue is already active. Cannot start new dialogue.");
                return false;
            }

            // Validate sequence
            if (dialogueSequence == null)
            {
                Debug.LogError("[NPCInteractable] No DialogueSequence assigned!");
                return false;
            }

            // Get NPC speak location
            Transform npcTransform = npcSpeaksFromTransform != null ? npcSpeaksFromTransform : transform;

            // Start dialogue
            bool startSuccess = DialogueManager.Instance.StartDialogue(dialogueSequence);

            if (startSuccess)
            {
                // If a CameraFocusController is present in the scene, tell it directly which NPC
                // to focus on - DialogueManager's events don't carry this reference, so this is
                // the one place that needs to bridge the two systems. CameraFocusController itself
                // handles returning the camera to normal automatically via DialogueManager events.
                CameraFocusController.Instance?.FocusOnNPC(npcTransform);

                hasBeenUsed = true;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Reset this dialogue for re-interaction (useful for dev/testing).
        /// </summary>
        public void ResetDialogue()
        {
            hasBeenUsed = false;
        }

        /// <summary>
        /// Replaces this character's assigned dialogue sequence at runtime. Used by
        /// EventSequenceItem's ChangeDialogueSequence action so a ModularEventTrigger can make a
        /// character say something different after a story event fires.
        ///
        /// Safe to call even while this character's dialogue is currently playing - DialogueManager
        /// keeps its own snapshot of whichever sequence was active when StartDialogue() was called,
        /// so an in-progress conversation is unaffected. The new sequence only takes effect the next
        /// time the player interacts with this character.
        /// </summary>
        /// <param name="newSequence">The DialogueSequence to assign. Passing null is allowed (clears
        /// the assignment) but will make this character non-interactable until a new one is set,
        /// same as if none had been assigned in the Inspector.</param>
        /// <param name="resetUsedState">If true and this character is marked oneTimeOnly, also
        /// clears hasBeenUsed so they become interactable again with the new sequence. If false,
        /// a oneTimeOnly character that has already been talked to stays non-interactable even
        /// after the swap - useful when you want the swap to silently prep the NEXT playthrough
        /// state without immediately re-enabling interaction.</param>
        public void SetDialogueSequence(DialogueSequence newSequence, bool resetUsedState = false)
        {
            dialogueSequence = newSequence;

            if (resetUsedState)
            {
                hasBeenUsed = false;
            }
        }

        /// <summary>
        /// Gets the dialogue sequence currently assigned to this character.
        /// </summary>
        public DialogueSequence GetDialogueSequence() => dialogueSequence;
    }
}
