using UnityEngine;

namespace MyGame.Core
{
    [CreateAssetMenu(fileName = "GameSettings", menuName = "Game/Game Settings", order = 0)]
    public class GameSettingsData : ScriptableObject
    {
        public enum FPSLimit
        {
            FPS_30 = 30,
            FPS_60 = 60,
            FPS_75 = 75,
            FPS_90 = 90,
            FPS_120 = 120,
            Unlimited = -1
        }

        public enum VSyncCount
        {
            DontSync = 0,
            EveryVBlank = 1,
            EverySecondVBlank = 2
        }

        [Header("Performance")]
        public FPSLimit targetFPS = FPSLimit.FPS_60;
        public bool useVSync = false;
        public VSyncCount vSyncCount = VSyncCount.EveryVBlank;
        [Tooltip("When VSync is enabled, attempt to switch to exclusive fullscreen (may improve VSync behavior on some platforms).")]
        public bool forceExclusiveFullscreenWhenVSync = false;
        [Tooltip("If true, log applied runtime display/frametiming settings to the console for debugging.")]
        public bool debugApplyLogging = false;

        [Header("Gameplay")]
        public bool toggleCrouch = true;

        [Header("Camera")]
        [Range(0.1f, 1f)] public float sensitivityX = 0.5f;
        [Range(0.1f, 1f)] public float sensitivityY = 0.5f;
        [Range(60f, 110f)] public float fieldOfView = 90f;
    }
}
