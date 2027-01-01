using System.Collections.Generic;
using UnityEngine;

namespace MyGame.NPC
{
    /// <summary>
    /// Reusable, scene-independent data for one character: identity, default prompt, and their full
    /// authored set of dialogue entries across the whole story.
    ///
    /// Create via: Create > Game > Dialogue > Character Profile
    /// Author every conversation this person will ever have in ONE asset, gate each with conditions or
    /// 'startsEnabled = false', and the scene only needs a single NPCCharacter component pointing here.
    /// </summary>
    [CreateAssetMenu(fileName = "Character_New", menuName = "Game/NPC/NPC Profile", order = 0)]
    public class NPCProfile : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable unique ID (e.g. 'night_manager'). Used by events and saves - don't change after shipping saves.")]
        [SerializeField] private string characterId;
        [SerializeField] private string displayName = "Character";

        [Header("Interaction")]
        [SerializeField] private string defaultPrompt = "[E] Talk";

        [Header("Dialogue Entries")]
        [SerializeField] private List<NPCEntry> entries = new List<NPCEntry>();

        [Header("Barks (lines said when the player walks past - see NPCBarker)")]
        [SerializeField] private List<BarkEntry> barkEntries = new List<BarkEntry>();

        public string CharacterId => characterId;
        public string DisplayName => displayName;
        public string DefaultPrompt => defaultPrompt;
        public IReadOnlyList<NPCEntry> Entries => entries;
        public IReadOnlyList<BarkEntry> BarkEntries => barkEntries;

    #if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(characterId))
                characterId = name.Replace(" ", "_").ToLowerInvariant();

            foreach (var e in entries)
                e?.EnsureId();
            foreach (var b in barkEntries)
                b?.EnsureId();
        }
    #endif
    }
}
