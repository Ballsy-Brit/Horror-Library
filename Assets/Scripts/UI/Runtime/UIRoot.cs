using UnityEngine;

namespace MyGame.UI
{
    /// <summary>Persistent host object. Created by UIBootstrap; owns all screen instances and the EventSystem.</summary>
    public sealed class UIRoot : MonoBehaviour
    {
        public static UIRoot Instance { get; private set; }

        void Awake() { Instance = this; }

        void Start()
        {
            UISettings.ApplyAll();
            UIManager.WhenReady(UIManager.EnsureSceneHandled);   // safety net for the first scene
        }   // AudioMixer is reliable from Start onwards

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            UIManager.Shutdown();
        }
    }
}
