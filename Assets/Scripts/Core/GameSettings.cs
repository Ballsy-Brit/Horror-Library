using UnityEngine;

namespace MyGame.Core
{
    [ExecuteAlways]
    public class GameSettings : MonoBehaviour
    {
        public static GameSettings Instance { get; private set; }

        [Tooltip("Reference a persistent GameSettingsData asset. The asset is the single source of truth for settings.")]
        public GameSettingsData settings;

        // Backward-compatible accessors. These forward to SettingsManager when available.
        public GameSettingsData.FPSLimit targetFPS => SettingsManager.Instance != null ? (GameSettingsData.FPSLimit)SettingsManager.Instance.TargetFrameRate : (settings != null ? settings.targetFPS : GameSettingsData.FPSLimit.FPS_60);
        public bool useVSync => SettingsManager.Instance != null ? SettingsManager.Instance.UseVSync : (settings != null ? settings.useVSync : false);
        public GameSettingsData.VSyncCount vSyncCount => settings != null ? settings.vSyncCount : GameSettingsData.VSyncCount.EveryVBlank;
        public bool toggleCrouch => SettingsManager.Instance != null ? SettingsManager.Instance.ToggleCrouch : (settings != null ? settings.toggleCrouch : true);
        public float sensitivityX => SettingsManager.Instance != null ? SettingsManager.Instance.MouseSensitivity : (settings != null ? settings.sensitivityX : 0.5f);
        public float sensitivityY => SettingsManager.Instance != null ? SettingsManager.Instance.MouseSensitivity : (settings != null ? settings.sensitivityY : 0.5f);
        public float fieldOfView => SettingsManager.Instance != null ? SettingsManager.Instance.FieldOfView : (settings != null ? settings.fieldOfView : 90f);

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                if (Instance != this) Destroy(gameObject);
            }

            // DontDestroyOnLoad is only valid in play mode
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            ApplySettings();
        }

        private void Start()
        {
            ApplySettings();
        }

        private void OnValidate()
        {
            // Keep editor-visible immediate changes applied
            ApplySettings();
        }

        /// <summary>
        /// Apply performance-related settings (VSync and target frame rate) from the ScriptableObject.
        /// This does not duplicate state: the ScriptableObject is the single source of truth.
        /// </summary>
        public void ApplySettings()
        {
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.ApplyAllSettings();
                return;
            }

            if (settings == null)
            {
                return;
            }

            QualitySettings.vSyncCount = settings.useVSync ? (int)settings.vSyncCount : 0;

            if (settings.useVSync)
            {
                if (settings.forceExclusiveFullscreenWhenVSync && Application.isPlaying)
                {
                    try
                    {
                        Screen.fullScreenMode = FullScreenMode.ExclusiveFullScreen;
                    }
                    catch { }
                }

                int refresh = Screen.currentResolution.refreshRate;
                if (refresh > 0)
                {
                    Application.targetFrameRate = refresh;
                }
                else
                {
                    Application.targetFrameRate = -1;
                }
            }
            else
            {
                Application.targetFrameRate = (int)settings.targetFPS;
            }

            if (settings.debugApplyLogging)
            {
                Debug.Log($"[GameSettings] Applied: useVSync={settings.useVSync}, vSyncCount={QualitySettings.vSyncCount}, targetFrameRate={Application.targetFrameRate}, fullscreenMode={Screen.fullScreenMode}, displayRefresh={Screen.currentResolution.refreshRate}");
            }
        }
    }
}
