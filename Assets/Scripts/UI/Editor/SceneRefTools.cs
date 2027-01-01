using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MyGame.UI.EditorTools
{
    public static class SceneRefTools
    {
        /// <summary>Visits (and may replace) every SceneRef in the config: main menu, game, order, rules, additive, button overrides.</summary>
        static void Visit(UIConfig c, Func<SceneRef, SceneRef> f)
        {
            c.mainMenuScene = f(c.mainMenuScene);
            c.gameScene = f(c.gameScene);

            if (c.sceneOrder != null)
                for (int i = 0; i < c.sceneOrder.Count; i++) c.sceneOrder[i] = f(c.sceneOrder[i]);

            if (c.sceneRules != null)
                foreach (var r in c.sceneRules)
                {
                    if (r == null) continue;
                    r.scene = f(r.scene);
                    if (r.additiveScenes != null)
                        for (int i = 0; i < r.additiveScenes.Count; i++) r.additiveScenes[i] = f(r.additiveScenes[i]);
                }

            if (c.screens != null)
                foreach (var s in c.screens)
                {
                    if (s == null || s.buttons == null) continue;
                    foreach (var b in s.buttons) if (b != null) b.scene = f(b.scene);
                }
        }

        public static void Assign(SerializedProperty p, SceneAsset asset)
        {
            string path = asset != null ? AssetDatabase.GetAssetPath(asset) : "";
            p.FindPropertyRelative("guid").stringValue = asset != null ? AssetDatabase.AssetPathToGUID(path) : "";
            p.FindPropertyRelative("path").stringValue = path;
            p.FindPropertyRelative("name").stringValue = asset != null ? Path.GetFileNameWithoutExtension(path) : "";
        }

        public static SceneRef RefFromPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return default;
            return new SceneRef { guid = AssetDatabase.AssetPathToGUID(path), path = path, name = Path.GetFileNameWithoutExtension(path) };
        }

        static SceneRef Synced(SceneRef r)
        {
            if (string.IsNullOrEmpty(r.guid)) return r;
            string path = AssetDatabase.GUIDToAssetPath(r.guid);
            if (string.IsNullOrEmpty(path)) return r;
            r.path = path;
            r.name = Path.GetFileNameWithoutExtension(path);
            return r;
        }

        /// <summary>Refresh name/path from the GUID (handles renamed or moved scenes).</summary>
        public static void SyncAll(UIConfig c)
        {
            if (c == null) return;
            bool changed = false;
            Visit(c, r =>
            {
                var n = Synced(r);
                if (n.path != r.path || n.name != r.name) changed = true;
                return r;   // dry run: nothing is modified yet
            });
            if (!changed) return;

            Undo.RecordObject(c, "Sync scene references");
            Visit(c, Synced);
            EditorUtility.SetDirty(c);
        }

        public static bool IsInBuild(string path)
        {
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path == path && s.enabled) return true;
            return false;
        }

        static List<string> CollectGuids(UIConfig c)
        {
            var guids = new List<string>();
            if (c.sceneOrder != null)   // flow first, so its first scene becomes build index 0
                foreach (var r in c.sceneOrder)
                    if (!string.IsNullOrEmpty(r.guid) && !guids.Contains(r.guid)) guids.Add(r.guid);
            Visit(c, r =>
            {
                if (!string.IsNullOrEmpty(r.guid) && !guids.Contains(r.guid)) guids.Add(r.guid);
                return r;
            });
            return guids;
        }

        /// <summary>Names of assigned scenes that are not (enabled) in Build Settings.</summary>
        public static List<string> FindMissingInBuild(UIConfig c)
        {
            var missing = new List<string>();
            if (c == null) return missing;
            foreach (var g in CollectGuids(c))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (string.IsNullOrEmpty(path)) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                if (!IsInBuild(path) && !missing.Contains(name)) missing.Add(name);
            }
            return missing;
        }

        /// <summary>Adds every assigned scene to Build Settings. Returns how many were added/enabled.</summary>
        public static int AddToBuildSettings(UIConfig c)
        {
            if (c == null) return 0;
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int changed = 0;
            foreach (var g in CollectGuids(c))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (string.IsNullOrEmpty(path)) continue;
                int i = scenes.FindIndex(s => s.path == path);
                if (i < 0) { scenes.Add(new EditorBuildSettingsScene(path, true)); changed++; }
                else if (!scenes[i].enabled) { scenes[i].enabled = true; changed++; }
            }
            if (changed > 0) EditorBuildSettings.scenes = scenes.ToArray();
            return changed;
        }
    }

    /// <summary>Fails the build with a clear message instead of a runtime error later.</summary>
    class SceneRefBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var c = Resources.Load<UIConfig>("UIConfig");
            if (c == null) return;
            SceneRefTools.SyncAll(c);
            var missing = SceneRefTools.FindMissingInBuild(c);
            if (missing.Count > 0)
                throw new BuildFailedException("UIConfig scenes missing from Build Settings: " + string.Join(", ", missing) +
                                               ". Select UIConfig and click 'Add scenes to Build Settings'.");
        }
    }
}
