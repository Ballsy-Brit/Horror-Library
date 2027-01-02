using System.Collections.Generic;
using UnityEngine;

namespace MyGame.Player
{
    [CreateAssetMenu(menuName = "Player/Camera Profile")]
    public class CameraProfile : ScriptableObject
    {
        [Header("Look")]
        public float minVerticalAngle = -80f;
        public float maxVerticalAngle = 80f;
        public float sensitivityX = 0.5f;
        public float fieldOfView = 60f;
        public bool enableDamping = true;
        public float dampingTime = 0.05f;

        [Header("Vertical smoothing")]
        public float defaultVerticalDamping = 0.04f;
        public float stairVerticalSmoothing = 0.2f;

        [Header("Collision")]
        public bool enableCollisionProtection = true;
        public LayerMask collisionLayers = Physics.DefaultRaycastLayers;
        public float cameraNearClipPlaneOffset = 0.05f;

        [Header("Effects (add, remove or swap freely)")]
        public List<CameraEffect> effects = new List<CameraEffect>();
    }
}
