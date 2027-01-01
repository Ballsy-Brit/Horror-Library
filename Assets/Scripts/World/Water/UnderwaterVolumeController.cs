using UnityEngine;
using UnityEngine.Rendering;

namespace MyGame.World
{
    public class UnderwaterVolumeController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The camera whose position determines above/below water. Defaults to Camera.main if left empty.")]
        [SerializeField] private Camera targetCamera;

        [Tooltip("Global Volume used while the camera is above the water surface.")]
        [SerializeField] private Volume surfaceVolume;

        [Tooltip("Global Volume used while the camera is below the water surface.")]
        [SerializeField] private Volume underwaterVolume;

        [Header("Water Surface Reference")]
        [Tooltip("Transform of the water plane. Its world Y position is used as the waterline.")]
        [SerializeField] private Transform waterSurface;

        [Tooltip("Manual waterline height, used only if waterSurface is not assigned.")]
        [SerializeField] private float waterSurfaceY = 0f;

        [Tooltip("Small buffer (in world units) to avoid flickering when the camera sits exactly at the waterline.")]
        [SerializeField, Range(0f, 0.5f)] private float transitionBuffer = 0.05f;

        [Header("Clip Plane Threshold")]
        [Tooltip(
            "Fraction of the camera's near-clip distance to add to the waterline threshold. " +
            "At 1.0 the underwater volume kicks in exactly when the near clip plane touches the water. " +
            "Increase slightly above 1.0 if you still see a brief clip flash.")]
        [SerializeField, Range(0f, 3f)] private float nearClipMultiplier = 1.1f;

        [Header("Transition")]
        [Tooltip("How quickly weight fades between the two volumes (higher = snappier).")]
        [SerializeField] private float transitionSpeed = 4f;

        private bool isUnderwater = false;
        private float currentBlend = 0f;

        private void Start()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;

            float threshold = GetUnderwaterThreshold();
            isUnderwater = targetCamera != null && targetCamera.transform.position.y < threshold;
            currentBlend = isUnderwater ? 1f : 0f;
            ApplyWeights(currentBlend);
        }

        private void Update()
        {
            if (targetCamera == null) return;

            float threshold = GetUnderwaterThreshold();
            float camY = targetCamera.transform.position.y;

            if (isUnderwater)
            {
                if (camY > threshold + transitionBuffer)
                    isUnderwater = false;
            }
            else
            {
                if (camY < threshold - transitionBuffer)
                    isUnderwater = true;
            }

            float target = isUnderwater ? 1f : 0f;
            currentBlend = Mathf.MoveTowards(currentBlend, target, Time.deltaTime * transitionSpeed);
            ApplyWeights(currentBlend);
        }

        /// <summary>
        /// Returns the Y position below which the camera is considered "underwater".
        /// This accounts for the near clip plane so the underwater volume activates
        /// before the geometry visibly clips through the water surface.
        /// 
        /// The near clip plane's contribution is scaled by the camera's forward
        /// vector's Y component — when looking straight down, the clip plane is
        /// very close vertically to the camera origin, so the threshold rises to
        /// match. When looking horizontally the Y contribution is near zero,
        /// meaning the threshold stays close to the waterline.
        /// </summary>
        private float GetUnderwaterThreshold()
        {
            float baseY = waterSurface != null ? waterSurface.position.y : waterSurfaceY;

            if (targetCamera == null)
                return baseY;

            // How far below the camera origin the near clip plane reaches, vertically.
            // This is the dot of the forward vector with world-up, scaled by near clip.
            float forwardY = -targetCamera.transform.forward.y; // negative because looking down = positive forwardY magnitude below camera
            float verticalNearClipOffset = Mathf.Max(0f, forwardY) * targetCamera.nearClipPlane * nearClipMultiplier;

            // Raise the threshold by this amount so the volume kicks in earlier
            return baseY + verticalNearClipOffset;
        }

        private void ApplyWeights(float blend)
        {
            if (surfaceVolume != null)
                surfaceVolume.weight = 1f - blend;

            if (underwaterVolume != null)
                underwaterVolume.weight = blend;
        }

        public bool IsUnderwater => isUnderwater;
    }
}
