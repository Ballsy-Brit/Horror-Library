#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MyGame.Quests.EditorTools
{
    /// <summary>
    /// One click = a working quest setup: Presentation Settings + the cards it needs, already wired together.
    /// Menu: Tools > Practice3D > Quests > Create Starter Assets.  Existing assets are never overwritten.
    /// </summary>
    public static class QuestStarterAssets
    {
        const string Folder = "Assets/QuestSystemStarter";

        [MenuItem("Tools/Practice3D/Quests/Create Starter Assets")]
        public static void Create()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "QuestSystemStarter");

            TitleCard started = GetOrCreate<TitleCard>("TitleCard_QuestStarted", c =>
            {
                c.layout = TitleLayout.Stacked;
                c.anchor = TitleAnchor.UpperThird;
                c.stackSpacing = 14f;
                c.totalDuration = 4.2f;   // title at 0s, description at 0.9s, both dock at 4.2s
                c.layers = new List<TitleLayer>
                {
                    new TitleLayer
                    {
                        text = "{quest.title}", fontSize = 64f, fontStyle = FontStyle.Bold, letterSpacing = 4f,
                        startDelay = 0f, fadeInDuration = 0.8f, enterTransition = TitleTransition.Fade,
                        dockToTracker = true, dockTarget = DockTarget.Title
                    },
                    new TitleLayer
                    {
                        text = "{quest.description}", fontSize = 28f, letterSpacing = 1f,
                        color = new Color(0.9f, 0.9f, 0.9f, 1f),
                        startDelay = 0.9f, fadeInDuration = 0.8f, enterTransition = TitleTransition.Fade,
                        dockToTracker = true, dockTarget = DockTarget.Description
                    }
                };
            });

            TitleCard completed = GetOrCreate<TitleCard>("TitleCard_QuestCompleted", c =>
            {
                c.layout = TitleLayout.Stacked;
                c.anchor = TitleAnchor.UpperThird;
                c.layers = new List<TitleLayer>
                {
                    new TitleLayer { text = "QUEST COMPLETE", fontSize = 32f, startDelay = 0f, fadeInDuration = 0.6f, holdDuration = 0f },
                    new TitleLayer { text = "{quest.title}", fontSize = 56f, fontStyle = FontStyle.Bold, startDelay = 0.4f, fadeInDuration = 0.8f }
                };
            });

            TitleCard failed = GetOrCreate<TitleCard>("TitleCard_QuestFailed", c =>
            {
                c.layout = TitleLayout.Stacked;
                c.anchor = TitleAnchor.UpperThird;
                c.layers = new List<TitleLayer>
                {
                    new TitleLayer { text = "QUEST FAILED", fontSize = 32f, color = new Color(0.85f, 0.2f, 0.2f, 1f), startDelay = 0f, fadeInDuration = 0.6f },
                    new TitleLayer { text = "{quest.title}", fontSize = 56f, fontStyle = FontStyle.Bold, startDelay = 0.4f, fadeInDuration = 0.8f }
                };
            });

            GetOrCreate<TitleCard>("TitleCard_AreaExample", c =>
            {
                c.layout = TitleLayout.Stacked;
                c.anchor = TitleAnchor.Center;
                c.totalDuration = 5f;
                c.layers = new List<TitleLayer>
                {
                    new TitleLayer
                    {
                        text = "CHAPTER 1", fontSize = 28f, startDelay = 0f, fadeInDuration = 1f,
                        shift = true, shiftBy = new Vector2(0f, -12f), shiftDelay = 1f, shiftDuration = 1f
                    },
                    new TitleLayer { text = "LOBBY", fontSize = 72f, startDelay = 1.2f, fadeInDuration = 1.2f, enterTransition = TitleTransition.SlideUp }
                };
            });

            QuestPresentationSettings settings = GetOrCreate<QuestPresentationSettings>("QuestPresentation", s =>
            {
                s.announcements.questStarted = started;
                s.announcements.questCompleted = completed;
                s.announcements.questFailed = failed;
                s.tracker.mode = TrackerMode.TrackedQuestOnly;
                s.tracker.objectives = TrackerObjectives.CurrentOnly;
                s.tracker.showDescription = false;
            });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
            Debug.Log("[Quests] Starter assets are in " + Folder + ". Drag 'QuestPresentation' into the QuestManager's Presentation Settings slot.");
        }

        static T GetOrCreate<T>(string name, System.Action<T> setup) where T : ScriptableObject
        {
            string path = Folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var asset = ScriptableObject.CreateInstance<T>();
            setup(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
#endif
