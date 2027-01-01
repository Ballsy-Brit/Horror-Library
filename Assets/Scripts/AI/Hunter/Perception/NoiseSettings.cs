using UnityEngine;

namespace MyGame.AI
{
    [CreateAssetMenu(menuName = "AI/NoiseSettings", fileName = "NoiseSettings")]
    public class NoiseSettings : ScriptableObject
    {
        [Header("Global Noise Weights")]
        public float genericWeight = 1.0f;
        public float crouchWeight = 0.6f;
        public float walkWeight = 0.8f;
        public float sprintWeight = 1.4f;
        public float doorWeight = 1.0f;
        public float unlockWeight = 1.1f;
        public float impactWeight = 1.2f;
    }
}
