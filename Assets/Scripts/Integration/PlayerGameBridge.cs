using MyGame.AI;
using MyGame.Core;
using MyGame.NPC;
using MyGame.Player;
using UnityEngine;

namespace MyGame.Integration
{
    /// <summary>
    /// Connects the player to this game's noise and settings. Runs by itself; nothing to add to a scene.
    /// Delete or replace this file when reusing the player in another project.
    /// </summary>
    internal static class PlayerGameBridge
    {
        // These used to be components you had to add by hand. An existing one is left alone.
        private static void AttachGameSystems(PlayerController player)
        {
            GameObject go = player.gameObject;
            if (!go.TryGetComponent(out PlayerControlAdapter _)) go.AddComponent<PlayerControlAdapter>();
            if (Object.FindFirstObjectByType<CameraFocusController>() == null) go.AddComponent<CameraFocusController>();
            if (!go.TryGetComponent(out PlayerTracker _) && Object.FindFirstObjectByType<DirectorAI>() != null)
                go.AddComponent<PlayerTracker>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Connect()
        {
            PlayerController.Spawned -= AttachGameSystems;
            PlayerController.Spawned += AttachGameSystems;

            PlayerServices.Noise = (position, loudness, kind) =>
            {
                if (NoiseManager.Instance == null) return;
                if (kind == PlayerNoise.Step) NoiseManager.Instance.EmitNoise(position, loudness);
                else NoiseManager.Instance.EmitNoise(position, loudness,
                    kind == PlayerNoise.Sprint ? NoiseEvent.NoiseType.Sprint :
                    kind == PlayerNoise.Crouch ? NoiseEvent.NoiseType.Crouch : NoiseEvent.NoiseType.Walk);
            };
            PlayerServices.ToggleCrouch = () => GameSettings.Instance != null && GameSettings.Instance.toggleCrouch;
            PlayerServices.FieldOfView = () => SettingsManager.Instance != null ? SettingsManager.Instance.FieldOfView : (float?)null;
        }
    }
}
