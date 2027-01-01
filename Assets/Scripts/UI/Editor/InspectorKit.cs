using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MyGame.UI.EditorTools
{
    /// <summary>Tiny helper used by the UIConfig / UI Style inspectors: collapsible sections that remember if they are open.</summary>
    internal static class InspectorKit
    {
        const string PrefPrefix = "Practice3D.UI.Foldout.";

        /// <summary>
        /// Draws a collapsible section with the given serialized fields, in order.
        /// An item starting with '#' is a small sub-heading instead of a field. Field names are added to 'used'.
        /// </summary>
        public static void Section(SerializedObject so, HashSet<string> used, string key, string title, params string[] items)
        {
            Section(so, used, key, title, null, items);
        }

        /// <summary>Same, plus a callback drawn at the end of the section (used for the per-screen text blocks).</summary>
        public static void Section(SerializedObject so, HashSet<string> used, string key, string title, Action extra, params string[] items)
        {
            foreach (var n in items)
                if (!n.StartsWith("#")) used.Add(n.Contains(".") ? n.Substring(0, n.IndexOf('.')) : n);

            bool open = EditorPrefs.GetBool(PrefPrefix + key, false);
            bool now = EditorGUILayout.Foldout(open, title, true);
            if (now != open) EditorPrefs.SetBool(PrefPrefix + key, now);
            if (now)
            {
                EditorGUI.indentLevel++;
                foreach (var n in items)
                {
                    if (n.StartsWith("#"))
                    {
                        EditorGUILayout.Space(4);
                        EditorGUILayout.LabelField(n.Substring(1).Trim(), EditorStyles.miniBoldLabel);
                        continue;
                    }
                    var p = so.FindProperty(n);
                    if (p == null) continue;
                    using (new EditorGUI.DisabledScope(IsDisabled(so, n)))
                        EditorGUILayout.PropertyField(p, true);
                }
                extra?.Invoke();
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(2);
            }
        }

        // A fixed height is greyed out while its "...HeightAuto" box is ticked; a per-screen button style is greyed out until "Enabled" is ticked.
        static bool IsDisabled(SerializedObject so, string path)
        {
            var auto = so.FindProperty(path + "Auto");
            if (auto != null && auto.propertyType == SerializedPropertyType.Boolean) return auto.boolValue;

            int i = path.IndexOf(".style.");
            if (i > 0)
            {
                var en = so.FindProperty(path.Substring(0, i) + ".enabled");
                if (en != null && en.propertyType == SerializedPropertyType.Boolean) return !en.boolValue;
            }
            return false;
        }

        /// <summary>Draws every visible field that no Section claimed, so nothing ever disappears from the inspector.</summary>
        public static void Leftovers(SerializedObject so, HashSet<string> used, params string[] hidden)
        {
            var hide = new HashSet<string>(hidden) { "m_Script" };
            var leftovers = new List<SerializedProperty>();
            var it = so.GetIterator();
            for (bool enter = true; it.NextVisible(enter); enter = false)
            {
                if (hide.Contains(it.name) || used.Contains(it.name) || it.name.StartsWith("legacy_")) continue;
                leftovers.Add(it.Copy());
            }
            if (leftovers.Count == 0) return;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Other", EditorStyles.boldLabel);
            foreach (var p in leftovers) EditorGUILayout.PropertyField(p, true);
        }
    }
}
