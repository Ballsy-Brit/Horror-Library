using UnityEngine;

namespace MyGame.Interaction
{
    [CreateAssetMenu(menuName = "Player/Interaction Profile")]
    public class InteractionProfile : ScriptableObject
    {
        public float interactRange = 3f;
        public LayerMask interactableLayer;
    }
}
