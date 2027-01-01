#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using MyGame.Player;

namespace MyGame.Player.EditorTools
{
    /// <summary>Adds "Bake icon from preview prefab" to the ItemData inspector.</summary>
    [CustomEditor(typeof(ItemData))]
    public class ItemDataEditor : Editor
    {
        int size = 256;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var d = (ItemData)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Icon tools", EditorStyles.boldLabel);

            if (d.previewPrefab == null)
            {
                EditorGUILayout.HelpBox("Assign a Preview Prefab to bake an icon from it, or just assign your own Icon sprite.", MessageType.None);
                return;
            }

            size = EditorGUILayout.IntPopup("Icon size", size, new[] { "128", "256", "512" }, new[] { 128, 256, 512 });
            if (GUILayout.Button("Bake icon from preview prefab"))
                Bake(d);
        }

        void Bake(ItemData d)
        {
            using (var rig = new ItemPreviewRig(size))
            {
                if (!rig.SetItem(d))
                {
                    Debug.LogWarning("[Inventory] The preview prefab has no MeshFilter/MeshRenderer to bake.", d);
                    return;
                }
                rig.SetYaw(d.previewAngle.y);

                Texture2D tex = rig.Capture();
                string dir = "Assets/ItemIcons";
                Directory.CreateDirectory(dir);
                string path = $"{dir}/{d.name}_icon.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                DestroyImmediate(tex);

                AssetDatabase.ImportAsset(path);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }

                Undo.RecordObject(d, "Bake item icon");
                d.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                EditorUtility.SetDirty(d);
                Debug.Log($"[Inventory] Baked icon to {path}", d.icon);
            }
        }
    }
}
#endif
