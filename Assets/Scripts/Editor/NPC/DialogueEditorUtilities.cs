#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MyGame.NPC.EditorTools
{
    /// <summary>
    /// Editor utilities for the Dialogue System.
    /// Provides validation and ease-of-use features.
    /// </summary>
    public class DialogueEditorUtilities
    {
        /// <summary>
        /// Menu item to validate all dialogue sequences in the project.
        /// </summary>
        [MenuItem("Game/Dialogue/Validate All Dialogue Sequences")]
        public static void ValidateAllDialogueSequences()
        {
            string[] sequenceGUIDs = AssetDatabase.FindAssets("t:DialogueSequence");

            if (sequenceGUIDs.Length == 0)
            {
                EditorUtility.DisplayDialog("Dialogue Validation", "No DialogueSequence assets found in project.", "OK");
                return;
            }

            int validCount = 0;
            int invalidCount = 0;

            foreach (string guid in sequenceGUIDs)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                DialogueSequence sequence = AssetDatabase.LoadAssetAtPath<DialogueSequence>(path);

                if (sequence.ValidateSequence(out string error))
                {
                    validCount++;
                }
                else
                {
                    invalidCount++;
                    Debug.LogError($"[Dialogue Validation] {path}: {error}");
                }
            }

            string message = $"Validation Complete!\n\nValid: {validCount}\nInvalid: {invalidCount}";
            EditorUtility.DisplayDialog("Dialogue Validation", message, "OK");
        }

        /// <summary>
        /// Menu item to create a new empty DialogueSequence.
        /// </summary>
        [MenuItem("Game/Dialogue/Create New Dialogue Sequence")]
        public static void CreateNewDialogueSequence()
        {
            DialogueSequence sequence = ScriptableObject.CreateInstance<DialogueSequence>();

            string path = EditorUtility.SaveFilePanel(
                "Create Dialogue Sequence",
                "Assets/Resources/Dialogue",
                "Dialogue_New.asset",
                "asset"
            );

            if (string.IsNullOrEmpty(path))
                return;

            // Convert to relative path
            path = FileUtil.GetProjectRelativePath(path);

            AssetDatabase.CreateAsset(sequence, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog("Success", $"Dialogue sequence created at:\n{path}", "OK");
            Selection.activeObject = sequence;
        }
    }
}
#endif
