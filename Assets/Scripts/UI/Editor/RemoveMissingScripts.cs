using UnityEditor;
using UnityEngine;

namespace MyGame.UI.EditorTools
{
    public static class RemoveMissingScripts
    {
        [MenuItem("Tools/UI/Remove Missing Scripts From Screen Prefabs")]
        static void Run()
        {
            var cfg = Resources.Load<UIConfig>("UIConfig");
            if (cfg == null) { Debug.LogError("[UI] UIConfig not found in a Resources folder."); return; }

            int removed = 0;
            foreach (var e in cfg.screens)
            {
                if (e == null || e.prefab == null) continue;
                string path = AssetDatabase.GetAssetPath(e.prefab);
                var contents = PrefabUtility.LoadPrefabContents(path);
                int n = 0;
                foreach (var t in contents.GetComponentsInChildren<Transform>(true))
                    n += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                if (n > 0) PrefabUtility.SaveAsPrefabAsset(contents, path);
                PrefabUtility.UnloadPrefabContents(contents);
                removed += n;
            }
            Debug.Log($"[UI] Removed {removed} missing script component(s) from screen prefabs.");
        }
    }
}
