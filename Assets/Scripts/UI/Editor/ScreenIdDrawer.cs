using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MyGame.UI.EditorTools
{
    /// <summary>Shows a dropdown of the screen ids defined in the UIConfig instead of a free text field.</summary>
    [CustomPropertyDrawer(typeof(ScreenId))]
    public class ScreenIdDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var idProp = property.FindPropertyRelative("id");
            var cfg = property.serializedObject.targetObject as UIConfig;

            EditorGUI.BeginProperty(position, label, property);
            if (cfg == null)
            {
                EditorGUI.PropertyField(position, idProp, label);
                EditorGUI.EndProperty();
                return;
            }

            var ids = new List<string> { "(none)" };
            foreach (var e in cfg.screens)
                if (e != null && !string.IsNullOrEmpty(e.id) && !ids.Contains(e.id)) ids.Add(e.id);

            string current = idProp.stringValue;
            int index = string.IsNullOrEmpty(current) ? 0 : ids.IndexOf(current);
            if (index < 0) { ids.Add(current + " (missing)"); index = ids.Count - 1; }

            int picked = EditorGUI.Popup(position, label.text, index, ids.ToArray());
            if (picked != index) idProp.stringValue = picked == 0 ? "" : ids[picked];
            EditorGUI.EndProperty();
        }
    }
}
