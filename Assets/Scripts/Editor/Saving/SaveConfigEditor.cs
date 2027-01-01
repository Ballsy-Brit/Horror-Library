#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using MyGame.Saving;
using MyGame.Player;

namespace MyGame.Saving.EditorTools
{
    [CustomEditor(typeof(SaveConfig))]
    public class SaveConfigEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            if (GUILayout.Button("Collect all ItemData in the project"))
            {
                var cfg = (SaveConfig)target;
                Undo.RecordObject(cfg, "Collect ItemData");
                cfg.itemDatabase.Clear();
                foreach (var guid in AssetDatabase.FindAssets("t:ItemData"))
                {
                    var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                    if (item != null) cfg.itemDatabase.Add(item);
                }
                EditorUtility.SetDirty(cfg);
                Debug.Log($"[Save] Item database: {cfg.itemDatabase.Count} item(s).", cfg);
            }

            if (!AssetDatabase.GetAssetPath(target).Replace('\\', '/').Contains("/Resources/"))
                EditorGUILayout.HelpBox("Move this asset to a folder named 'Resources' (Assets/Resources/SaveConfig.asset). It is loaded by name at startup.", MessageType.Warning);
        }
    }
}
#endif
