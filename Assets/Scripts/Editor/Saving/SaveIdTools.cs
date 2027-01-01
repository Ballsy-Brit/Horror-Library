#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MyGame.Saving;
using MyGame.Interaction;

namespace MyGame.Saving.EditorTools
{
    public static class SaveIdTools
    {
        [MenuItem("Tools/Saving/Add SaveId to pickups, targets and checkpoints (open scenes)")]
        static void AddToOpenScenes()
        {
            int added = 0;
            foreach (var c in Object.FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) added += Ensure(c.gameObject);
            foreach (var c in Object.FindObjectsByType<InteractableToolTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None)) added += Ensure(c.gameObject);
            foreach (var c in Object.FindObjectsByType<Checkpoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)) added += Ensure(c.gameObject);
            foreach (var c in Object.FindObjectsByType<PersistentFlag>(FindObjectsInactive.Include, FindObjectsSortMode.None)) added += Ensure(c.gameObject);

            // Duplicated objects share an id: give every duplicate after the first a fresh one.
            int fixedDupes = 0;
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var sid in Object.FindObjectsByType<SaveId>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (string.IsNullOrEmpty(sid.RawId) || !seen.Add(sid.RawId))
                {
                    Undo.RecordObject(sid, "Regenerate SaveId");
                    sid.Regenerate();
                    seen.Add(sid.RawId);
                    fixedDupes++;
                }
            }

            if (added > 0 || fixedDupes > 0) EditorSceneManager.MarkAllScenesDirty();
            Debug.Log($"[Save] Added {added} SaveId component(s), fixed {fixedDupes} duplicate/empty id(s). Remember to save the scene(s).");
        }

        static int Ensure(GameObject go)
        {
            if (go.GetComponent<SaveId>() != null) return 0;
            Undo.AddComponent<SaveId>(go);
            return 1;
        }
    }
}
#endif
