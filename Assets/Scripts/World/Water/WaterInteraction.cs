using UnityEngine;

namespace MyGame.World
{
    public class WaterInteraction : MonoBehaviour
    {
        [Header("Ripple Settings")]
        public float rippleRadius = 2.0f;
        public float rippleStrength = 0.5f;
        public float rippleFadeSpeed = 2.0f;

        [Header("Foam Settings")]
        public float foamRadius = 1.5f;

        private Vector4 playerData; // xyz = position, w = radius

        void Update()
        {
            // Pack player world position + radius into a Vector4
            playerData = new Vector4(
                transform.position.x,
                transform.position.y,
                transform.position.z,
                rippleRadius
            );

            // Send to ALL water materials globally
            Shader.SetGlobalVector("_PlayerPosition", playerData);
            Shader.SetGlobalFloat("_PlayerRippleStrength", rippleStrength);
            Shader.SetGlobalFloat("_PlayerFoamRadius", foamRadius);
        }
    }
}
