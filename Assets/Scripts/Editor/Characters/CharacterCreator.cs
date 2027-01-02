using System;
using MyGame.AI;
using MyGame.CameraCinemachine;
using MyGame.Interaction;
using MyGame.NPC;
using MyGame.Player;
using MyGame.Player.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace MyGame.Characters.EditorTools
{
    /// <summary>Tools > Create: ready-wired starting points. Assign art, sounds and assets afterwards.</summary>
    public static class CharacterCreator
    {
        const string Root = "Tools/Create/";

        [MenuItem(Root + "First Person Player")]
        static void Player()
        {
            var existing = Object.FindFirstObjectByType<PlayerController>();
            if (existing != null)
            {
                int choice = EditorUtility.DisplayDialogComplex("Create Player",
                    $"This scene already has a player ({existing.name}).", "Upgrade it", "Cancel", "Create another");
                if (choice == 0) PlayerUpgrader.Upgrade(existing);
                if (choice != 2) return;
            }
            Selection.activeGameObject = BuildPlayer();
        }

        /// <summary>A complete player where the Scene view is looking.</summary>
        public static GameObject BuildPlayer()
        {
            GameObject root = New("Player", Vector3.up);
            root.tag = "Player";
            var body = Add<CharacterController>(root);
            body.height = 2f;
            body.radius = 0.5f;

            var eyes = Child(root, "CameraTarget", new Vector3(0f, 0.6f, 0f));
            var controller = Add<PlayerController>(root); // also adds movement and camera
            Set(root.GetComponent<PlayerCamera>(), "cameraTarget", eyes.transform);
            Set(root.GetComponent<PlayerCamera>(), "playerBody", root.transform);

            Add<PlayerInventory>(root);
            var interaction = Add<PlayerInteraction>(root);
            var layer = new SerializedObject(interaction);
            layer.FindProperty("interactableLayer").intValue = 1 << Layer("Interactable");
            layer.ApplyModifiedProperties();

            var light = Child(root, "Flashlight", new Vector3(0.2f, 0.3f, 0.5f)).AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 30f;
            light.spotAngle = 45f;
            Set(Add<FlashlightSystem>(root), "flashlight", light);


            if (Camera.main == null)
            {
                var camera = New("Main Camera", new Vector3(0f, 1.6f, 0f));
                camera.tag = "MainCamera";
                Add<Camera>(camera);
                Add<FMODUnity.StudioListener>(camera);
            }
            PlayerControllerEditor.SetCompact(controller, true);
            return root;
        }

        [MenuItem(Root + "Upgrade Existing Player")]
        static void UpgradeExisting()
        {
            var player = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<PlayerController>() : null;
            if (player == null) player = Object.FindFirstObjectByType<PlayerController>();
            if (player == null) EditorUtility.DisplayDialog("Upgrade", "No player with a PlayerController in this scene.", "OK");
            else PlayerUpgrader.Upgrade(player);
        }

        [MenuItem(Root + "Add Cinemachine To Player")]
        static void Cinemachine()
        {
            var view = Object.FindFirstObjectByType<PlayerCamera>();
            if (view == null) { EditorUtility.DisplayDialog("Cinemachine", "No player in this scene.", "OK"); return; }
            if (Type.GetType("Unity.Cinemachine.CinemachineCamera, Unity.Cinemachine") == null)
            {
                EditorUtility.DisplayDialog("Cinemachine", "Install the Cinemachine 3 package first (Package Manager).", "OK");
                return;
            }
            var go = New("Player View (Cinemachine)", Vector3.zero);
            if (Camera.main != null) go.transform.SetPositionAndRotation(Camera.main.transform.position, Camera.main.transform.rotation);
            Set(view, "cameraOutput", go.transform);
            Add<CinemachinePlayerCamera>(go);
            Selection.activeGameObject = go;
        }

        [MenuItem(Root + "NPC")]
        public static void Npc()
        {
            GameObject root = Capsule("NPC");
            root.layer = Layer("Interactable");
            Add<NPCCharacter>(root);
            Debug.Log("NPC created. Assign an NPC Profile.", root);
        }

        [MenuItem(Root + "Enemy - Hunter (advanced)")]
        public static void Hunter()
        {
            GameObject root = Capsule("Hunter");
            Add<NavMeshAgent>(root);
            Add<EnemyController>(root);
            Add<EnemyVision>(root);
            Add<EnemyHearing>(root);
            foreach (Type state in TypeCache.GetTypesDerivedFrom<EnemyState>())
                if (!state.IsAbstract) Undo.AddComponent(root, state);
            Add<EnemyAnimatorDriver>(root);
            Add<EnemyDeathController>(root);

            if (Object.FindFirstObjectByType<DirectorAI>() == null) Add<DirectorAI>(New("Director AI", Vector3.zero));
            if (Object.FindFirstObjectByType<NoiseManager>() == null) Add<NoiseManager>(New("Noise Manager", Vector3.zero));
            Debug.Log("Hunter created. Assign a Behavior Graph and patrol points, and bake a NavMesh.", root);
        }

        [MenuItem(Root + "Enemy - Stalker")]
        public static void Stalker()
        {
            GameObject root = Capsule("Stalker");
            Add<NavMeshAgent>(root);
            Add<StalkerAI>(root);
            Add<StalkerAIDeathController>(root);
            Debug.Log("Stalker created. Assign sounds and a death clip, and bake a NavMesh.", root);
        }

        // ───────────── Helpers ─────────────

        // In front of the scene camera, on whatever is under it.
        static GameObject New(string name, Vector3 lift)
        {
            var go = new GameObject(name);
            Vector3 at = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
            if (Physics.Raycast(at + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f)) at = hit.point;
            go.transform.position = at + lift;
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            return go;
        }

        // Root at the feet (for navigation) with a placeholder body to replace with your model.
        static GameObject Capsule(string name)
        {
            GameObject root = New(name, Vector3.zero);
            var collider = Add<CapsuleCollider>(root);
            collider.center = Vector3.up;
            collider.height = 2f;
            var model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            model.name = "Model";
            Object.DestroyImmediate(model.GetComponent<Collider>());
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.up;
            Selection.activeGameObject = root;
            return root;
        }

        static GameObject Child(GameObject parent, string name, Vector3 local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = local;
            return go;
        }

        static T Add<T>(GameObject go) where T : Component =>
            go.TryGetComponent(out T existing) ? existing : Undo.AddComponent<T>(go);

        static void Set(Object component, string field, Object value)
        {
            var so = new SerializedObject(component);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedProperties();
        }

        // Returns the layer, creating it in an empty slot if needed.
        public static int Layer(string name)
        {
            int found = LayerMask.NameToLayer(name);
            if (found >= 0) return found;

            var manager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = manager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var slot = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(slot.stringValue)) continue;
                slot.stringValue = name;
                manager.ApplyModifiedProperties();
                return i;
            }
            Debug.LogWarning($"No free layer for '{name}'. Using Default.");
            return 0;
        }
    }
}
