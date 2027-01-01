using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace MyGame.UI
{
    /// <summary>Creates the persistent UIRoot before the first scene loads. No per-scene setup needed.</summary>
    public static class UIBootstrap
    {
        static Transform rootTransform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (UIRoot.Instance != null) return;

            var cfg = Resources.Load<UIConfig>("UIConfig");
            if (cfg == null)
            {
                Debug.LogError("[UI] UIConfig not found. Put the asset at Assets/Resources/UIConfig.asset (it must be named exactly 'UIConfig' and sit in a folder called 'Resources').");
                return;
            }

            var go = new GameObject("UIRoot");
            UnityEngine.Object.DontDestroyOnLoad(go);
            rootTransform = go.transform;
            var root = go.AddComponent<UIRoot>();

            var spawn = new GameObject("_spawn");
            spawn.SetActive(false);
            spawn.transform.SetParent(rootTransform, false);

            CreateEventSystem(rootTransform);
            UIManager.Init(cfg, root, rootTransform, spawn.transform);
            go.AddComponent<UIInput>().Init(cfg);

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void CreateEventSystem(Transform parent)
        {
            var go = new GameObject("EventSystem");
            go.transform.SetParent(parent, false);
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();   // built-in UI actions; independent from your Player map
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RemoveSceneEventSystems();                 // also for additive scenes
            if (mode != LoadSceneMode.Single) return;
            UIManager.WhenReady(() => UIManager.OnSceneLoaded(scene));
        }

        static void RemoveSceneEventSystems()
        {
            foreach (var es in Resources.FindObjectsOfTypeAll<EventSystem>())
            {
                if (es == null || !es.gameObject.scene.IsValid()) continue;      // skip prefab assets
                if (rootTransform != null && es.transform.IsChildOf(rootTransform)) continue;

                var go = es.gameObject;
                bool onlyEventSystem = true;
                foreach (var c in go.GetComponents<Component>())
                    if (!(c is Transform) && !(c is EventSystem) && !(c is BaseInputModule)) onlyEventSystem = false;

                if (onlyEventSystem) UnityEngine.Object.Destroy(go);
                else
                {
                    foreach (var m in go.GetComponents<BaseInputModule>()) m.enabled = false;
                    es.enabled = false;
                }
            }
        }
    }
}
