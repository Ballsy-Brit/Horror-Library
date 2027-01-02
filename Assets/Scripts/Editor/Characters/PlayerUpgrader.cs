using System.Collections.Generic;
using System.Linq;
using MyGame.AI;
using MyGame.NPC;
using MyGame.Player;
using MyGame.Player.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MyGame.Characters.EditorTools
{
    /// <summary>Brings a player from the old setup up to date, keeping its tuned values.</summary>
    public static class PlayerUpgrader
    {
        public static void Upgrade(PlayerController player)
        {
            if (!EditorUtility.DisplayDialog("Upgrade " + player.name,
                    "This will:\n\n• save your current values as profiles\n" +
                    "• remove helper components that are now added automatically\n" +
                    "• move screen canvases out of the player\n• show one compact inspector\n\nCommit your project first.",
                    "Upgrade", "Cancel")) return;

            var report = new List<string>();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Upgrade Player");

            ProfileConverter.Convert(player);
            report.Add("Profiles are in Assets/PlayerProfiles.");

            Remove(player.GetComponent<PlayerControlAdapter>(), report);
            Remove(player.GetComponent<FlashlightDebug>(), report);

            // Kept if you changed their settings, because automatic ones use the defaults.
            var tracker = player.GetComponent<PlayerTracker>();
            if (tracker != null && tracker.pathDropInterval == 1f && tracker.maxPathNodes == 15) Remove(tracker, report);
            else if (tracker != null) report.Add("Kept PlayerTracker (you changed its settings).");

            var focus = player.GetComponent<CameraFocusController>();
            if (focus != null)
            {
                var so = new SerializedObject(focus);
                bool standard = Mathf.Approximately(so.FindProperty("transitionDuration").floatValue, 0.6f)
                    && so.FindProperty("disableWhileFocusing").arraySize == 0
                    && so.FindProperty("transitionCurve").animationCurveValue.Equals(AnimationCurve.EaseInOut(0f, 0f, 1f, 1f));
                if (standard) Remove(focus, report);
                else report.Add("Kept CameraFocusController (you changed its settings).");
            }

            // A screen canvas inside the player makes the selection huge and hides the move gizmo.
            foreach (Canvas canvas in player.GetComponentsInChildren<Canvas>(true).ToArray())
            {
                if (canvas == null || canvas.transform == player.transform || canvas.renderMode == RenderMode.WorldSpace) continue;
                if (canvas.transform.parent.GetComponentInParent<Canvas>(true) != null) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(canvas) && !PrefabUtility.IsOutermostPrefabInstanceRoot(canvas.gameObject)
                    && !PrefabUtility.IsAddedGameObjectOverride(canvas.gameObject))
                {
                    report.Add($"'{canvas.name}' is inside a prefab: open the prefab and move it out by hand.");
                    continue;
                }
                Undo.SetTransformParent(canvas.transform, null, "Move canvas");
                report.Add($"Moved '{canvas.name}' to the scene root.");
            }

            PlayerControllerEditor.SetCompact(player, true);
            Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            EditorUtility.DisplayDialog("Upgrade finished", string.Join("\n", report) + "\n\nSave the scene.", "OK");
        }

        static void Remove(Component component, List<string> report)
        {
            if (component == null) return;
            report.Add("Removed " + component.GetType().Name + ".");
            Undo.DestroyObjectImmediate(component);
        }
    }
}
