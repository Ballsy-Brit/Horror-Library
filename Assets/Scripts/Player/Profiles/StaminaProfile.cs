using FMODUnity;
using UnityEngine;

namespace MyGame.Player
{
    [CreateAssetMenu(menuName = "Player/Stamina Profile")]
    public class StaminaProfile : ScriptableObject
    {
        public float maxStamina = 5f;
        public float staminaDrainRate = 1f;
        public float staminaRecoveryRate = 1.5f;
        public float staminaRecoveryDelay = 2f;
        [Tooltip("FMOD event to play when stamina is fully drained.")]
        public EventReference staminaDepletedEvent;
    }
}
