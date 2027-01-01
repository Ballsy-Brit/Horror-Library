using UnityEngine;
using UnityEngine.InputSystem;
using MyGame.Core;

namespace MyGame.Player
{
    /// <summary>
    /// Debug script to verify FlashlightSystem is working correctly.
    /// Attach to the same GameObject as FlashlightSystem.
    /// This will help diagnose issues during Play mode.
    /// </summary>
    public class FlashlightDebug : MonoBehaviour
    {
        private FlashlightSystem flashlightSystem;

        private void Start()
        {
            flashlightSystem = GetComponent<FlashlightSystem>();

            if (flashlightSystem == null)
            {
                Debug.LogError("[FlashlightDebug] FlashlightSystem component not found on this GameObject!");
                return;
            }

            Debug.Log("[FlashlightDebug] ✓ FlashlightSystem found!");
            Debug.Log("[FlashlightDebug] Press:");
            Debug.Log("  T = Toggle flashlight (normal)");
            Debug.Log("  F = Toggle flashlight (debug)");
            Debug.Log("  G = Print flashlight state");
            Debug.Log("  H = Run full diagnostics");
        }

        private void Update()
        {
            if (flashlightSystem == null) return;
            if (PauseManager.Instance != null && PauseManager.Instance.IsPaused) return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            // T = Normal toggle
            if (keyboard[Key.T].wasPressedThisFrame)
            {
                Debug.Log("[FlashlightDebug] T key pressed - Calling ToggleFlashlight");
                flashlightSystem.ToggleFlashlight();
            }

            // F = Force toggle
            if (keyboard[Key.F].wasPressedThisFrame)
            {
                Debug.Log("[FlashlightDebug] F key pressed - Force toggling");
                flashlightSystem.ToggleFlashlight();
            }

            // G = Print state
            if (keyboard[Key.G].wasPressedThisFrame)
            {
                Debug.Log($"[FlashlightDebug] Current state: IsFlashlightOn = {flashlightSystem.IsFlashlightOn}");
            }

            // H = Run diagnostics
            if (keyboard[Key.H].wasPressedThisFrame)
            {
                Debug.Log("[FlashlightDebug] Running diagnostics...");
                flashlightSystem.DiagnoseLight();
            }
        }
    }
}
