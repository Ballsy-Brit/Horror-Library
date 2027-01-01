using System;
using System.Collections.Generic;
using UnityEngine;
using MyGame.UI;
using MyGame.Player;

namespace MyGame.Saving
{
    /// <summary>
    /// Settings for the save system. Put the asset at Assets/Resources/SaveConfig.asset
    /// (Create > Practice3D > Save Config). If it is missing, the defaults below are used.
    /// </summary>
    [CreateAssetMenu(menuName = "Practice3D/Save Config", fileName = "SaveConfig")]
    public class SaveConfig : ScriptableObject
    {
        [Header("Slots")]
        [Range(1, 30)] public int manualSlots = 10;
        [Tooltip("One extra slot that checkpoints overwrite. Shown in Load Game and used by Continue.")]
        public bool useAutosave = true;

        [Header("Files (Application.persistentDataPath/<Folder>)")]
        public string folderName = "Saves";
        public string fileExtension = ".sav";
        [Tooltip("Keep the previous good save as .bak. If the main file ever gets corrupted the game falls back to it.")]
        public bool keepBackup = true;

        [Header("UI screen ids (must match the UIConfig)")]
        public string saveLoadScreenId = "SaveLoad";
        public string confirmScreenId = "SaveConfirm";
        [Tooltip("Continue is greyed out on this screen while no save exists.")]
        public string mainMenuScreenId = "MainMenu";
        public string continueButtonName = "ContinueButton";

        [Header("Display")]
        [Tooltip("Friendly text per scene for the slot list (a Save Point / Checkpoint 'Location Name' overrides it).")]
        public List<SceneLabel> sceneLabels = new List<SceneLabel>();

        [Header("Items")]
        [Tooltip("Every ItemData asset that can be in the inventory. Needed to give loaded items their icon/description back. Use the 'Collect all ItemData' button.")]
        public List<ItemData> itemDatabase = new List<ItemData>();

        public ItemData FindItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName) || itemDatabase == null) return null;
            for (int i = 0; i < itemDatabase.Count; i++)
                if (itemDatabase[i] != null && string.Equals(itemDatabase[i].DisplayName, itemName, StringComparison.Ordinal)) return itemDatabase[i];
            return null;
        }

        public string GetSceneLabel(string sceneName, string scenePath)
        {
            if (sceneLabels != null)
                for (int i = 0; i < sceneLabels.Count; i++)
                {
                    var l = sceneLabels[i];
                    if (l != null && !string.IsNullOrWhiteSpace(l.label) && l.scene.Matches(sceneName, scenePath)) return l.label;
                }
            return sceneName;
        }
    }

    [Serializable]
    public class SceneLabel
    {
        public SceneRef scene;
        public string label;
    }
}
