using UnityEngine;

namespace MyGame.AI
{
    /// <summary>
    /// Utility class for smooth rotation behavior used across AI states.
    /// Provides helper methods to smoothly rotate toward targets without snapping.
    /// </summary>
    public static class RotationHelper
    {
        /// <summary>
        /// Smoothly rotates a transform to look at a target position using Slerp.
        /// Returns true when rotation is "close enough" to the target (within rotationThreshold).
        /// </summary>
        /// <param name="transform">The transform to rotate.</param>
        /// <param name="targetPosition">The world position to look at.</param>
        /// <param name="rotationSpeed">Rotation smoothness (0-1 per frame). Higher = faster.</param>
        /// <param name="rotationThreshold">Angle in degrees to consider "reached". Default 2 degrees.</param>
        /// <returns>True if rotation has reached the target within threshold.</returns>
        public static bool SmoothLookAt(Transform transform, Vector3 targetPosition, float rotationSpeed = 0.1f, float rotationThreshold = 2f)
        {
            if (transform == null) return false;

            Vector3 direction = targetPosition - transform.position;
            direction.y = 0f; // Flatten on XZ plane (no vertical component)

            if (direction.sqrMagnitude < 0.001f)
                return true; // Target is directly overhead or too close

            Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            Quaternion currentRotation = transform.rotation;

            // Smooth interpolation
            transform.rotation = Quaternion.Slerp(currentRotation, targetRotation, rotationSpeed);

            // Check if we're close enough to the target rotation
            float angleToTarget = Quaternion.Angle(transform.rotation, targetRotation);
            return angleToTarget <= rotationThreshold;
        }

        /// <summary>
        /// Instantly snaps to look at a target and returns immediately.
        /// Used when instant rotation is desired (e.g., during surprise/alert moments).
        /// </summary>
        public static void SnapLookAt(Transform transform, Vector3 targetPosition)
        {
            if (transform == null) return;

            Vector3 direction = targetPosition - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        /// <summary>
        /// Calculates the angle difference between current facing and a target direction.
        /// Useful for checking if rotation progress is sufficient.
        /// </summary>
        public static float GetAngleTo(Transform transform, Vector3 targetPosition)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.001f)
                return 0f;

            direction = direction.normalized;
            float angle = Vector3.Angle(transform.forward, direction);
            return angle;
        }
    }
}
