using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MyGame.World
{
    /// <summary>
    /// A lightweight, modular controller to handle psychological horror environmental state changes.
    /// Define visual and audio state layers and toggle them seamlessly.
    /// </summary>
    public class RoomVariantController : MonoBehaviour
    {
        [Serializable]
        public class RoomVariant
        {
            [Tooltip("Name for inspector readability (e.g., '01_SubtleBlood', '02_FullCorruption')")]
            public string variantName = "New Variant";

            [Header("State Changes")]
            [Tooltip("Objects to turn ON when this variant activates (e.g. ghost spawns, bloody decals, red lights).")]
            public GameObject[] objectsToEnable;

            [Tooltip("Objects to turn OFF when this variant activates (e.g. normal lights, clean props).")]
            public GameObject[] objectsToDisable;

            [Header("Audio")]
            [Tooltip("Optional looping ambience to play when this variant is active.")]
            public FMODUnity.EventReference ambientTrack;

            [Tooltip("Optional one-shot sound to play exactly as the variant changes (e.g., a subtle thud or light flicker).")]
            public FMODUnity.EventReference transitionSound;

            [Header("Transitions")]
            [Tooltip("Delay in seconds before this variant activates. Useful for building tension. Ignored if applied instantly on start.")]
            public float transitionDelay = 0f;

            [Header("Events")]
            [Tooltip("Additional logic hooks when entering this variant.")]
            public UnityEvent onVariantEnter;
        }

        [Header("Configuration")]
        [Tooltip("The variant index to start with when the scene loads.")]
        [SerializeField] private int startingVariantIndex = 0;

        [Tooltip("Apply the starting variant immediately on Awake?")]
        [SerializeField] private bool applyOnStart = true;

        [Header("Variants")]
        [Tooltip("List of sequential or situational room states.")]
        [SerializeField] private List<RoomVariant> variants = new List<RoomVariant>();

        private int currentIndex = 0;
        private Coroutine transitionCoroutine;

        private FMOD.Studio.EventInstance ambienceEventInstance;

        /// <summary>
        /// Gets the current active variant index.
        /// </summary>
        public int CurrentIndex => currentIndex;

        private void Start()
        {
            if (applyOnStart && variants.Count > 0)
            {
                ApplyVariantWithDelay(startingVariantIndex, instantly: true);
            }
        }

        private void OnDestroy()
        {
            if (ambienceEventInstance.isValid())
            {
                ambienceEventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                ambienceEventInstance.release();
            }
        }

        /// <summary>
        /// Forcefully sets the room to a specific variant index.
        /// </summary>
        public void SetVariant(int index) => ApplyVariantWithDelay(index, false);

        /// <summary>
        /// Pushes the room to the next escalating variant state.
        /// </summary>
        public void NextVariant()
        {
            if (currentIndex + 1 < variants.Count) ApplyVariantWithDelay(currentIndex + 1, false);
            else Debug.LogWarning($"[RoomVariantController] {gameObject.name} is already at max variant.");
        }

        /// <summary>
        /// Reverts the room to the previous variant state.
        /// </summary>
        public void PreviousVariant()
        {
            if (currentIndex - 1 >= 0) ApplyVariantWithDelay(currentIndex - 1, false);
            else Debug.LogWarning($"[RoomVariantController] {gameObject.name} is already at base variant.");
        }

        private void ApplyVariantWithDelay(int index, bool instantly)
        {
            if (index < 0 || index >= variants.Count) return;

            if (transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
            }

            if (!instantly && variants[index].transitionDelay > 0f)
            {
                transitionCoroutine = StartCoroutine(ApplyVariantDelayed(index));
            }
            else
            {
                ApplyVariant(index, instantly);
            }
        }

        private IEnumerator ApplyVariantDelayed(int index)
        {
            yield return new WaitForSeconds(variants[index].transitionDelay);
            ApplyVariant(index, false);
        }

        private void ApplyVariant(int index, bool instantly)
        {
            if (index < 0 || index >= variants.Count) return;

            currentIndex = index;
            RoomVariant variant = variants[index];

            // Process Disables efficiently
            foreach (var obj in variant.objectsToDisable)
            {
                if (obj != null && obj.activeSelf) obj.SetActive(false);
            }

            // Process Enables efficiently
            foreach (var obj in variant.objectsToEnable)
            {
                if (obj != null && !obj.activeSelf) obj.SetActive(true);
            }

            // Handle Audio
            if (!instantly)
            {
                if (!variant.transitionSound.IsNull)
                    FMODUnity.RuntimeManager.PlayOneShotAttached(variant.transitionSound, gameObject);
            }

            if (!variant.ambientTrack.IsNull)
            {
                // If valid event, we want to play it if it's different from the current one
                // We can check by creating a new instance if needed. For simplicity, we just replace it.
                if (ambienceEventInstance.isValid())
                {
                    ambienceEventInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                    ambienceEventInstance.release();
                }
                ambienceEventInstance = FMODUnity.RuntimeManager.CreateInstance(variant.ambientTrack);
                FMODUnity.RuntimeManager.AttachInstanceToGameObject(ambienceEventInstance, transform, GetComponent<Rigidbody>());
                ambienceEventInstance.start();
            }
            else
            {
                if (ambienceEventInstance.isValid())
                {
                    ambienceEventInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                    ambienceEventInstance.release();
                    ambienceEventInstance.clearHandle();
                }
            }

            // Call UnityEvent Hook
            variant.onVariantEnter?.Invoke();
        }
    }
}
