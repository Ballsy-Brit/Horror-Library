#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using MyGame.Saving;

namespace MyGame.Saving.EditorTools
{
    public static class SaveFolderTools
    {
        static SaveConfig LoadConfig()
        {
            var cfg = Resources.Load<SaveConfig>("SaveConfig");
            return cfg != null ? cfg : ScriptableObject.CreateInstance<SaveConfig>();
        }

        [MenuItem("Tools/Saving/Open Save Folder")]
        static void OpenFolder()
        {
            string dir = SaveFileStore.EnsureFolder(LoadConfig());
            Debug.Log("[Save] Save folder: " + dir);
            EditorUtility.RevealInFinder(dir);
        }

        [MenuItem("Tools/Saving/Delete ALL Save Files...")]
        static void DeleteAll()
        {
            string dir = SaveFileStore.Folder(LoadConfig());
            if (!Directory.Exists(dir)) { Debug.Log("[Save] No save folder yet."); return; }
            if (!EditorUtility.DisplayDialog("Delete all saves?", "This deletes every save file (manual slots and autosave) in:\n\n" + dir, "Delete all", "Cancel")) return;

            int n = 0;
            foreach (string f in Directory.GetFiles(dir))
            {
                try { File.Delete(f); n++; } catch { /* skip locked files */ }
            }
            Debug.Log($"[Save] Deleted {n} file(s) from {dir}");
        }
    }
}
#endif
