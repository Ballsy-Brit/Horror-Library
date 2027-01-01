using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyGame.AI
{
    /// <summary>
    /// Singleton manager that distributes NoiseEvents to registered listeners (enemies).
    /// Prevents every enemy from needing to check every object in the scene.
    /// </summary>
    public class NoiseManager : MonoBehaviour
    {
        private static NoiseManager instance;
        private static bool isShuttingDown = false; // Prevents "Ghost GameObjects" on exit

        public static NoiseManager Instance
        {
            get
            {
                if (isShuttingDown) return null;

                if (instance == null)
                {
                    instance = FindObjectOfType<NoiseManager>();
                    // Only create a new instance if we're not in the middle of scene unload
                    if (instance == null && !isShuttingDown)
                    {
                        GameObject go = new GameObject("NoiseManager");
                        instance = go.AddComponent<NoiseManager>();
                    }
                }
                return instance;
            }
        }

        private List<EnemyHearing> listeners = new List<EnemyHearing>();

        [Header("Noise Configuration")]
        [Tooltip("Optional ScriptableObject that stores global noise weights. If not assigned, built-in defaults are used.")]
        [SerializeField]
        private NoiseSettings noiseSettings;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this.gameObject);
                return;
            }
            instance = this;

            // Listen for scene events to prevent spawning during cleanup
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnApplicationQuit()
        {
            isShuttingDown = true;
        }

        private static void OnSceneUnloaded(Scene scene)
        {
            // Temporarily prevent re-creation during scene unload
            isShuttingDown = true;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Reset the shutdown flag once a new scene has loaded
            isShuttingDown = false;
        }

        private void OnDestroy()
        {
            // Clear instance so the manager can be recreated when the next scene loads.
            if (instance == this) instance = null;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        public void RegisterListener(EnemyHearing hearingComponent)
        {
            if (!listeners.Contains(hearingComponent))
            {
                listeners.Add(hearingComponent);
            }
        }

        public void UnregisterListener(EnemyHearing hearingComponent)
        {
            if (listeners.Contains(hearingComponent))
            {
                listeners.Remove(hearingComponent);
            }
        }

        /// <summary>
        /// Global method to emit a sound. Any scripts (player footsteps, breaking glass) call this.
        /// </summary>
        public void EmitNoise(Vector3 position, float loudness)
        {
            EmitNoise(position, loudness, NoiseEvent.NoiseType.Generic);
        }

        /// <summary>
        /// Emit a noise with an explicit noise type so hearing weightage can be applied.
        /// </summary>
        public void EmitNoise(Vector3 position, float loudness, NoiseEvent.NoiseType type)
        {
            NoiseEvent noise = new NoiseEvent(position, loudness, Time.time, type);

            // Notify all active listeners
            foreach (var listener in listeners)
            {
                if (listener != null)
                {
                    listener.OnNoiseHeard(noise);
                }
            }
        }

        public float GetNoiseWeight(NoiseEvent.NoiseType type)
        {
            // Use settings asset when available so designers can edit weights outside of play mode.
            if (noiseSettings != null)
            {
                switch (type)
                {
                    case NoiseEvent.NoiseType.Crouch: return noiseSettings.crouchWeight;
                    case NoiseEvent.NoiseType.Walk: return noiseSettings.walkWeight;
                    case NoiseEvent.NoiseType.Sprint: return noiseSettings.sprintWeight;
                    case NoiseEvent.NoiseType.Door: return noiseSettings.doorWeight;
                    case NoiseEvent.NoiseType.Unlock: return noiseSettings.unlockWeight;
                    case NoiseEvent.NoiseType.Impact: return noiseSettings.impactWeight;
                    case NoiseEvent.NoiseType.Generic:
                    default:
                        return noiseSettings.genericWeight;
                }
            }

            // Fallback defaults if no asset assigned
            switch (type)
            {
                case NoiseEvent.NoiseType.Crouch: return 0.6f;
                case NoiseEvent.NoiseType.Walk: return 0.8f;
                case NoiseEvent.NoiseType.Sprint: return 1.4f;
                case NoiseEvent.NoiseType.Door: return 1.0f;
                case NoiseEvent.NoiseType.Unlock: return 1.1f;
                case NoiseEvent.NoiseType.Impact: return 1.2f;
                case NoiseEvent.NoiseType.Generic:
                default:
                    return 1.0f;
            }
        }
    }
}