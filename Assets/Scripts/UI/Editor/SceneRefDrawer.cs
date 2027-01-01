using UnityEditor;
using UnityEngine;

namespace MyGame.UI.EditorTools
{
    /// <summary>Scene slot: drag a scene asset. Name/path/GUID are stored automatically.</summary>
    [CustomPropertyDrawer(typeof(SceneRef))]
    public class SceneRefDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            string guid = property.FindPropertyRelative("guid").stringValue;
            string storedName = property.FindPropertyRelative("name").stringValue;
            string path = string.IsNullOrEmpty(guid) ? "" : AssetDatabase.GUIDToAssetPath(guid);
            SceneAsset current = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);

            var lbl = new GUIContent(label);
            if (current != null && !SceneRefTools.IsInBuild(path))
            {
                lbl.text += " (!)";
                lbl.tooltip = "Not in Build Settings. Select the UIConfig and click 'Add scenes to Build Settings'.";
            }
            else if (current == null && !string.IsNullOrEmpty(storedName))
            {
                lbl.text += " (missing)";
                lbl.tooltip = $"Scene '{storedName}' no longer exists. Re-assign it.";
            }

            EditorGUI.BeginProperty(position, label, property);
            EditorGUI.BeginChangeCheck();
            var picked = (SceneAsset)EditorGUI.ObjectField(position, lbl, current, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck()) SceneRefTools.Assign(property, picked);
            EditorGUI.EndProperty();
        }
    }
}
