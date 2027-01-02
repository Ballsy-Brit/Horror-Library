using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyGame.AI;
using MyGame.AI.Graph;
using MyGame.Characters.EditorTools;
using MyGame.Events;
using MyGame.Interaction;
using MyGame.NPC;
using MyGame.Player;
using MyGame.Saving;
using MyGame.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MyGame.Toolkit.EditorTools
{
    /// <summary>Put this on a static parameterless method to add a demo to the Toolkit window.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public class DemoSceneAttribute : Attribute
    {
        public readonly string Title, Description;
        public DemoSceneAttribute(string title, string description)
        {
            Title = title;
            Description = description;
        }
    }

    public static class DemoScenes
    {
        const string Root = "Assets/Demos";
        const string Data = Root + "/Data";

        /// <summary>Creates a fresh scene with a floor, fills it and saves it in Assets/Demos.</summary>
        public static void Build(string title, Action fill)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string path = $"{Root}/{title}.unity";
            if (File.Exists(path) && !EditorUtility.DisplayDialog("Demo scene",
                    $"Rebuild '{title}'? Changes you made in that scene are replaced.", "Rebuild", "Cancel")) return;

            Directory.CreateDirectory(Data);
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (Camera.main != null && !Camera.main.TryGetComponent(out FMODUnity.StudioListener _))
                Camera.main.gameObject.AddComponent<FMODUnity.StudioListener>();

            Box("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f));
            Box("Wall North", new Vector3(0f, 1.5f, 15f), new Vector3(30f, 3f, 0.5f));
            Box("Wall South", new Vector3(0f, 1.5f, -15f), new Vector3(30f, 3f, 0.5f));
            Box("Wall East", new Vector3(15f, 1.5f, 0f), new Vector3(0.5f, 3f, 30f));
            Box("Wall West", new Vector3(-15f, 1.5f, 0f), new Vector3(0.5f, 3f, 30f));

            fill();

            EditorSceneManager.SaveScene(scene, path);
            // Reloading after death or loading a save needs the scene in the build list.
            var list = EditorBuildSettings.scenes.ToList();
            if (list.All(s => s.path != path))
            {
                list.Add(new EditorBuildSettingsScene(path, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
            AssetDatabase.SaveAssets();
        }

        // ───────────────────────────── Demos ─────────────────────────────

        [DemoScene("Player", "Movement, stairs, a low passage and water.")]
        static void PlayerDemo()
        {
            SpawnPlayer(new Vector3(0f, 1f, -8f));
            for (int i = 0; i < 8; i++)
                Box("Step " + i, new Vector3(-6f, 0.125f * (i + 1), i * 0.5f), new Vector3(3f, 0.25f * (i + 1), 0.5f));
            Box("Landing", new Vector3(-6f, 1f, 5.75f), new Vector3(3f, 2f, 4f));

            Box("Passage Roof", new Vector3(5f, 1.6f, 0f), new Vector3(3f, 0.3f, 6f));
            Box("Passage Left", new Vector3(3.4f, 0.75f, 0f), new Vector3(0.2f, 1.5f, 6f));
            Box("Passage Right", new Vector3(6.6f, 0.75f, 0f), new Vector3(0.2f, 1.5f, 6f));

            GameObject water = Box("Water Volume", new Vector3(0f, 0.25f, 7f), new Vector3(5f, 0.5f, 5f));
            water.GetComponent<Collider>().isTrigger = true;
            Object.DestroyImmediate(water.GetComponent<MeshRenderer>());
            water.tag = Tag("Water");
        }

        [DemoScene("Interaction", "Pick up a key, open a locked door and use an item on a target.")]
        static void InteractionDemo()
        {
            SpawnPlayer(new Vector3(0f, 1f, -8f));
            ItemData key = Asset<ItemData>("Demo Key");
            key.itemName = "Demo Key";
            ItemData fuse = Asset<ItemData>("Demo Fuse");
            fuse.itemName = "Demo Fuse";
            fuse.type = ItemType.Tool;
            EditorUtility.SetDirty(key);
            EditorUtility.SetDirty(fuse);

            Pickup(key, new Vector3(-2f, 0.9f, -4f));
            Pickup(fuse, new Vector3(2f, 0.9f, -4f));

            var hinge = new GameObject("Locked Door");
            hinge.transform.position = new Vector3(-1f, 0f, 0f);
            GameObject panel = Box("Panel", Vector3.zero, new Vector3(2f, 2.5f, 0.15f));
            panel.transform.SetParent(hinge.transform, false);
            panel.transform.localPosition = new Vector3(1f, 1.25f, 0f);
            panel.layer = Interactable;
            var door = hinge.AddComponent<InteractiveDoor>();
            Set(door, "doorPivot", p => p.objectReferenceValue = hinge.transform);
            Set(door, "isLocked", p => p.boolValue = true);
            Set(door, "requiredKey", p => p.stringValue = "Demo Key");

            GameObject box = Box("Fuse Box", new Vector3(5f, 1f, 0f), new Vector3(0.6f, 0.8f, 0.4f));
            box.layer = Interactable;
            var target = box.AddComponent<InteractableToolTarget>();
            Set(target, "targetName", p => p.stringValue = "Fuse Box");
            Set(target, "requiredItemData", p => p.objectReferenceValue = fuse);
            Set(target, "actionName", p => p.stringValue = "Insert fuse");
        }

        [DemoScene("Triggers and Transformer", "Step on the plate to raise a lift. A block spins by itself.")]
        static void TriggerDemo()
        {
            SpawnPlayer(new Vector3(0f, 1f, -8f));

            GameObject lift = Box("Lift", new Vector3(0f, 0.2f, 4f), new Vector3(3f, 0.4f, 3f));
            var raise = lift.AddComponent<Transformer>();
            Set(raise, "position.delta", p => p.vector3Value = new Vector3(0f, 3f, 0f));
            Set(raise, "position.deltaSet", p => p.boolValue = true);

            var plate = new GameObject("Pressure Plate");
            plate.transform.position = new Vector3(0f, 0f, -1f);
            var volume = plate.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.center = Vector3.up;
            volume.size = new Vector3(2f, 2f, 2f);
            GameObject pad = Box("Pad", new Vector3(0f, 0.03f, -1f), new Vector3(2f, 0.06f, 2f));
            Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.transform.SetParent(plate.transform, true);
            var trigger = plate.AddComponent<SimpleEventTrigger>();
            AddAction(trigger, "enterActions", raise, "M:Open()");
            AddAction(trigger, "exitActions", raise, "M:Close()");

            GameObject spinner = Box("Spinner", new Vector3(5f, 1.5f, 2f), new Vector3(2f, 0.3f, 0.3f));
            var spin = spinner.AddComponent<Transformer>();
            Set(spin, "position.enabled", p => p.boolValue = false);
            Set(spin, "rotation.enabled", p => p.boolValue = true);
            Set(spin, "rotation.turn", p => p.vector3Value = new Vector3(0f, 360f, 0f));
            Set(spin, "rotation.turnSet", p => p.boolValue = true);
            Set(spin, "rotation.deltaSet", p => p.boolValue = true);
            Set(spin, "rotation.openCurve", p => p.animationCurveValue = AnimationCurve.Linear(0f, 0f, 1f, 1f));
            Set(spin, "openDuration", p => p.floatValue = 3f);
            Set(spin, "playMode", p => p.enumValueIndex = (int)Transformer.PlayMode.Loop);
            Set(spin, "playOnStart", p => p.boolValue = true);
        }

        [DemoScene("Enemy Stalker", "The simple enemy that stops while you look at it.")]
        static void StalkerDemo()
        {
            Obstacles();
            BakeNavMesh("Stalker");
            SpawnPlayer(new Vector3(0f, 1f, -10f));
            CharacterCreator.Stalker();
            Place(Selection.activeGameObject, new Vector3(0f, 0f, 9f));
        }

        [DemoScene("Enemy Hunter", "The advanced enemy with director, patrol and chase.")]
        static void HunterDemo()
        {
            Obstacles();
            BakeNavMesh("Hunter");
            SpawnPlayer(new Vector3(0f, 1f, -12f));
            CharacterCreator.Hunter();
            GameObject hunter = Selection.activeGameObject;
            Place(hunter, new Vector3(0f, 0f, 10f));

            Vector3[] route = { new Vector3(-10f, 0f, 10f), new Vector3(10f, 0f, 10f), new Vector3(10f, 0f, -2f), new Vector3(-10f, 0f, -2f) };
            var brain = hunter.GetComponent<EnemyController>();
            brain.patrolPoints = route.Select((p, i) =>
            {
                var point = new GameObject("Patrol Point " + (i + 1));
                point.transform.position = p;
                return point.transform;
            }).ToArray();

            // Your own graph if the project has one, otherwise a basic one.
            var graph = FindAsset<EnemyBehaviorGraph>() ?? BasicGraph();
            brain.behaviorGraph = graph;
            EditorUtility.SetDirty(brain);
        }

        [DemoScene("Dialogue", "Talk to an NPC. Needs your dialogue UXML and a Panel Settings asset.")]
        static void DialogueDemo()
        {
            SpawnPlayer(new Vector3(0f, 1f, -5f));

            DialogueSequence talk = Asset<DialogueSequence>("Demo Dialogue");
            var so = new SerializedObject(talk);
            var lines = so.FindProperty("dialogueLines");
            lines.arraySize = 2;
            string[] text = { "You made it. This is the demo conversation.", "Press to continue, and you are done." };
            for (int i = 0; i < 2; i++)
            {
                lines.GetArrayElementAtIndex(i).FindPropertyRelative("speakerName").stringValue = "Stranger";
                lines.GetArrayElementAtIndex(i).FindPropertyRelative("dialogueText").stringValue = text[i];
            }
            so.ApplyModifiedProperties();

            NPCProfile profile = Asset<NPCProfile>("Demo NPC");
            var person = new SerializedObject(profile);
            var entries = person.FindProperty("entries");
            entries.arraySize = 1;
            var entry = entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("entryId").stringValue = "demo";
            entry.FindPropertyRelative("sequence").objectReferenceValue = talk;
            entry.FindPropertyRelative("startsEnabled").boolValue = true;
            person.ApplyModifiedProperties();

            CharacterCreator.Npc();
            GameObject npc = Selection.activeGameObject;
            Place(npc, Vector3.zero);
            Set(npc.GetComponent<NPCCharacter>(), "profile", p => p.objectReferenceValue = profile);

            var system = new GameObject("Dialogue System");
            system.AddComponent<DialogueManager>();
            system.AddComponent<DialogueInputHandler>();

            var document = new GameObject("Dialogue UI").AddComponent<UIDocument>();
            document.panelSettings = FindAsset<PanelSettings>();
            document.visualTreeAsset = AssetDatabase.FindAssets("t:VisualTreeAsset")
                .Select(id => AssetDatabase.GUIDToAssetPath(id))
                .Where(p => File.Exists(p) && File.ReadAllText(p).Contains("DialogueRoot"))
                .Select(p => AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(p)).FirstOrDefault();
            document.gameObject.AddComponent<DialogueUIPanel>();

            if (document.panelSettings == null || document.visualTreeAsset == null)
                Debug.LogWarning("Dialogue demo: assign Panel Settings and your dialogue UXML on 'Dialogue UI'.", document);
        }

        [DemoScene("Saving", "A save point, an autosave checkpoint and an item to keep.")]
        static void SavingDemo()
        {
            SpawnPlayer(new Vector3(0f, 1f, -8f));
            ItemData key = Asset<ItemData>("Demo Key");
            key.itemName = "Demo Key";
            EditorUtility.SetDirty(key);
            Pickup(key, new Vector3(-2f, 0.9f, -4f)).AddComponent<SaveId>();

            GameObject station = Box("Save Point", new Vector3(3f, 0.75f, -2f), new Vector3(0.8f, 1.5f, 0.8f));
            station.layer = Interactable;
            var save = station.AddComponent<SavePoint>();
            Set(save, "locationName", p => p.stringValue = "Demo Room");

            var area = new GameObject("Checkpoint");
            area.transform.position = new Vector3(0f, 1f, 3f);
            var volume = area.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.size = new Vector3(8f, 2f, 1f);
            var checkpoint = area.AddComponent<Checkpoint>();
            Set(checkpoint, "locationName", p => p.stringValue = "Demo Hall");
            area.AddComponent<SaveId>();
        }

        [DemoScene("Level Tools Sandbox", "Props to try duplicate, selection, vertex snap and vertex paint on.")]
        static void SandboxDemo()
        {
            for (int i = 0; i < 6; i++)
                Box("Crate " + i, new Vector3(-6f + i * 2.4f, 0.5f, 0f), Vector3.one);
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Paint Plane";
            plane.transform.position = new Vector3(0f, 0.02f, 7f);
        }

        // ───────────────────────────── Helpers ───────────────────────────

        static int Interactable => CharacterCreator.Layer("Interactable");

        static GameObject Box(string name, Vector3 position, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = size;
            return go;
        }

        static void Obstacles()
        {
            Box("Pillar A", new Vector3(-5f, 1.5f, 3f), new Vector3(2f, 3f, 2f));
            Box("Pillar B", new Vector3(5f, 1.5f, -3f), new Vector3(2f, 3f, 2f));
            Box("Wall Piece", new Vector3(0f, 1.5f, 1f), new Vector3(6f, 3f, 0.5f));
        }

        // Called before characters exist, so they are not baked in as obstacles.
        static void BakeNavMesh(string name)
        {
            Type type = Type.GetType("Unity.AI.Navigation.NavMeshSurface, Unity.AI.Navigation");
            if (type == null)
            {
                Debug.LogWarning("Install the AI Navigation package, then bake a NavMesh for this demo.");
                return;
            }
            Component surface = new GameObject("NavMesh").AddComponent(type);
            type.GetMethod("BuildNavMesh").Invoke(surface, null);
            var data = type.GetProperty("navMeshData").GetValue(surface) as Object;
            if (data == null) return;
            string path = $"{Data}/{name} NavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(data, path);
        }

        static void SpawnPlayer(Vector3 position)
        {
            // The new scene's camera becomes the player camera.
            Place(CharacterCreator.BuildPlayer(), position);
        }

        static void Place(GameObject go, Vector3 position) => go.transform.position = position;

        static GameObject Pickup(ItemData item, Vector3 position)
        {
            GameObject go = Box(item.name, position, Vector3.one * 0.25f);
            go.layer = Interactable;
            Set(go.AddComponent<CollectibleItem>(), "item", p => p.objectReferenceValue = item);
            return go;
        }

        static void Set(Object component, string path, Action<SerializedProperty> change)
        {
            var so = new SerializedObject(component);
            SerializedProperty property = so.FindProperty(path);
            if (property == null)
            {
                Debug.LogWarning($"Demo builder: '{path}' not found on {component.GetType().Name}.");
                return;
            }
            change(property);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddAction(SimpleEventTrigger trigger, string list, Object target, string member) =>
            Set(trigger, list, p =>
            {
                p.arraySize++;
                var action = p.GetArrayElementAtIndex(p.arraySize - 1);
                action.FindPropertyRelative("target").objectReferenceValue = target;
                action.FindPropertyRelative("member").stringValue = member;
            });

        // Demo data is reused on rebuild, so your edits to these assets stay.
        static T Asset<T>(string name) where T : ScriptableObject
        {
            string path = $"{Data}/{name}.asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static T FindAsset<T>() where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name)
                .Select(id => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id)))
                .FirstOrDefault(a => a != null);

        static EnemyBehaviorGraph BasicGraph()
        {
            var graph = Asset<EnemyBehaviorGraph>("Demo Hunter Graph");
            if (graph.nodes.Count > 0) return graph;
            foreach (Type type in new[] { typeof(PatrolNode), typeof(InvestigateNode), typeof(ChaseNode), typeof(SearchNode) })
                AssetDatabase.AddObjectToAsset(graph.CreateNode(type), graph);
            EditorUtility.SetDirty(graph);
            return graph;
        }

        static string Tag(string name)
        {
            var manager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tags = manager.FindProperty("tags");
            for (int i = 0; i < tags.arraySize; i++)
                if (tags.GetArrayElementAtIndex(i).stringValue == name) return name;
            tags.arraySize++;
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = name;
            manager.ApplyModifiedProperties();
            return name;
        }
    }
}
