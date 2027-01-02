using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyGame.Characters.EditorTools;
using MyGame.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MyGame.Player.EditorTools
{
    /// <summary>Shows the assigned profile inline and hides the component values it replaces.</summary>
    public abstract class ProfiledEditor : Editor
    {
        Editor profileEditor;
        protected virtual string ProfileField => "profile";
        protected virtual string[] AlwaysShown => new string[0];

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var profile = serializedObject.FindProperty(ProfileField);
            EditorGUILayout.PropertyField(profile);
            foreach (string field in AlwaysShown)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(field), true);

            if (profile.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox("No profile: the values below are used.", MessageType.None);
                DrawPropertiesExcluding(serializedObject, AlwaysShown.Concat(new[] { "m_Script", ProfileField }).ToArray());
                serializedObject.ApplyModifiedProperties();
                return;
            }

            serializedObject.ApplyModifiedProperties();
            using (new EditorGUILayout.VerticalScope("helpbox"))
            {
                CreateCachedEditor(profile.objectReferenceValue, null, ref profileEditor);
                profileEditor.OnInspectorGUI();
            }
        }

        void OnDisable()
        {
            if (profileEditor != null) DestroyImmediate(profileEditor);
        }
    }

    /// <summary>One inspector for the whole player.</summary>
    [CustomEditor(typeof(PlayerController))]
    public class PlayerControllerEditor : ProfiledEditor
    {
        protected override string ProfileField => "staminaProfile";
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        readonly Dictionary<Component, Editor> sections = new Dictionary<Component, Editor>();

        public override void OnInspectorGUI()
        {
            var player = (PlayerController)target;
            bool compact = IsCompact(player);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(compact ? "Show separate components" : "Use one compact inspector"))
                {
                    SetCompact(player, !compact);
                    GUIUtility.ExitGUI();
                }
                using (new EditorGUI.DisabledScope(Application.isPlaying))
                    if (GUILayout.Button("Upgrade / tidy this player"))
                    {
                        PlayerUpgrader.Upgrade(player);
                        GUIUtility.ExitGUI();
                    }
            }

            if (!compact)
            {
                base.OnInspectorGUI();
                ShowBlocks(player);
                return;
            }

            if (Section("Stamina", "stamina")) using (Box()) base.OnInspectorGUI();
            Module<PlayerLocomotion>(player, "Movement", false);
            Module<PlayerCamera>(player, "Camera", false);
            Module<PlayerInteraction>(player, "Interaction", true);
            Module<PlayerInventory>(player, "Inventory", true);
            Module<FlashlightSystem>(player, "Flashlight", true);
            ShowBlocks(player);
        }

        static bool Section(string title, string key)
        {
            key = "MyGame.player." + key;
            bool open = EditorGUILayout.BeginFoldoutHeaderGroup(SessionState.GetBool(key, false), title);
            EditorGUILayout.EndFoldoutHeaderGroup();
            SessionState.SetBool(key, open);
            return open;
        }

        static EditorGUILayout.VerticalScope Box() => new EditorGUILayout.VerticalScope("helpbox");

        void Module<T>(PlayerController player, string title, bool optional) where T : Component
        {
            T module = player.GetComponentInChildren<T>();
            if (module == null)
            {
                if (!optional) return;
                using (new EditorGUI.DisabledScope(Application.isPlaying))
                    if (GUILayout.Button("+ Add " + title))
                    {
                        T added = Undo.AddComponent<T>(player.gameObject);
                        added.hideFlags = HideFlags.HideInInspector;
                        GUIUtility.ExitGUI();
                    }
                return;
            }

            if (!Section(title, title)) return;
            using (Box())
            {
                sections.TryGetValue(module, out Editor editor);
                CreateCachedEditor(module, null, ref editor);
                sections[module] = editor;
                editor.OnInspectorGUI();

                // Interaction needs the inventory, so that one stays while interaction exists.
                bool needed = typeof(T) == typeof(PlayerInventory) && player.GetComponent<PlayerInteraction>() != null;
                if (!optional || needed || Application.isPlaying) return;
                if (GUILayout.Button("Remove " + title) &&
                    EditorUtility.DisplayDialog("Remove", $"Remove {title} from this player?", "Remove", "Cancel"))
                {
                    Undo.DestroyObjectImmediate(module);
                    GUIUtility.ExitGUI();
                }
            }
        }

        static IEnumerable<Component> Modules(PlayerController player) => new Component[]
        {
            player.GetComponent<PlayerLocomotion>(), player.GetComponent<PlayerCamera>(),
            player.GetComponent<PlayerInteraction>(), player.GetComponent<PlayerInventory>(),
            player.GetComponent<FlashlightSystem>()
        }.Where(c => c != null);

        static bool IsCompact(PlayerController player) =>
            Modules(player).Any(c => (c.hideFlags & HideFlags.HideInInspector) != 0);

        public static void SetCompact(PlayerController player, bool compact)
        {
            foreach (Component c in Modules(player))
            {
                c.hideFlags = compact ? HideFlags.HideInInspector : HideFlags.None;
                EditorUtility.SetDirty(c);
            }
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            ActiveEditorTracker.sharedTracker.ForceRebuild();
        }

        static void ShowBlocks(PlayerController player)
        {
            if (!Application.isPlaying) return;
            EditorGUILayout.LabelField("Active control blocks", EditorStyles.boldLabel);
            string[] blocks = player.Permissions.Describe().ToArray();
            foreach (string line in blocks) EditorGUILayout.LabelField(line);
            if (blocks.Length == 0) EditorGUILayout.LabelField("None");
        }

        void OnDestroy()
        {
            foreach (Editor e in sections.Values) if (e != null) DestroyImmediate(e);
        }
    }

    [CustomEditor(typeof(PlayerLocomotion))]
    public class PlayerLocomotionEditor : ProfiledEditor { }

    [CustomEditor(typeof(PlayerCamera))]
    public class PlayerCameraEditor : ProfiledEditor
    {
        protected override string[] AlwaysShown => new[] { "cameraOutput", "playerBody", "cameraTarget" };
    }

    [CustomEditor(typeof(PlayerInteraction))]
    public class PlayerInteractionEditor : ProfiledEditor
    {
        protected override string[] AlwaysShown => new[] { "promptText", "createPromptAutomatically" };
    }

    [CustomEditor(typeof(CameraProfile))]
    public class CameraProfileEditor : Editor
    {
        readonly Dictionary<Object, Editor> editors = new Dictionary<Object, Editor>();

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            foreach (CameraEffect effect in ((CameraProfile)target).effects)
            {
                if (effect == null) continue;
                string key = "MyGame.effect." + effect.GetType().Name;
                bool open = EditorGUILayout.Foldout(SessionState.GetBool(key, false), ObjectNames.NicifyVariableName(effect.GetType().Name), true);
                SessionState.SetBool(key, open);
                if (!open) continue;
                editors.TryGetValue(effect, out Editor editor);
                CreateCachedEditor(effect, null, ref editor);
                editors[effect] = editor;
                using (new EditorGUI.IndentLevelScope()) editor.OnInspectorGUI();
            }
        }

        void OnDisable()
        {
            foreach (Editor e in editors.Values) if (e != null) DestroyImmediate(e);
        }
    }

    /// <summary>Saves a player's current inspector values as profile assets and assigns them.</summary>
    public static class ProfileConverter
    {
        public static void Convert(PlayerController player)
        {
            string name = string.Join("_", player.name.Split(Path.GetInvalidFileNameChars()));
            Directory.CreateDirectory("Assets/PlayerProfiles/" + name);
            AssetDatabase.Refresh();
            string folder = "Assets/PlayerProfiles/" + name;

            T Save<T>(T asset, string file) where T : Object
            {
                asset.name = file;
                AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{file}.asset"));
                return asset;
            }

            void Assign(Object component, string field, Object asset)
            {
                var so = new SerializedObject(component);
                so.FindProperty(field).objectReferenceValue = asset;
                so.ApplyModifiedProperties();
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }

            bool Empty(Object component, string field) => new SerializedObject(component).FindProperty(field).objectReferenceValue == null;

            // Only fills empty slots, so converting twice never overwrites your profiles.
            if (Empty(player, "staminaProfile"))
                Assign(player, "staminaProfile", Save(PlayerServices.FromComponent<StaminaProfile>(player), "Stamina"));

            if (player.TryGetComponent(out PlayerLocomotion movement) && Empty(movement, "profile"))
                Assign(movement, "profile", Save(movement.FromCurrentValues(), "Movement"));

            if (player.TryGetComponent(out PlayerCamera view) && Empty(view, "profile"))
            {
                CameraProfile camera = view.FromCurrentValues();
                for (int i = 0; i < camera.effects.Count; i++)
                    camera.effects[i] = Save(camera.effects[i], camera.effects[i].GetType().Name);
                Assign(view, "profile", Save(camera, "Camera"));
            }

            if (player.TryGetComponent(out PlayerInteraction interaction) && Empty(interaction, "profile"))
                Assign(interaction, "profile", Save(PlayerServices.FromComponent<InteractionProfile>(interaction), "Interaction"));

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Debug.Log($"Player profiles are in {folder}. Save the scene.", player);
        }
    }
}
