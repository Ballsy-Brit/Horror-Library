using FMODUnity;
using UnityEngine;

namespace MyGame.Player
{
    [CreateAssetMenu(menuName = "Player/Movement Profile")]
    public class MovementProfile : ScriptableObject
    {
        [Header("Speeds")]
        public float walkSpeed = 5f;
        public float sprintSpeed = 10f;
        public float crouchSpeed = 2.5f;

        [Header("Stairs")]
        public float stairSpeedMultiplier = 0.5f;
        public float stairDownForce = 8f;

        [Header("Crouch")]
        public float standingHeight = 2f;
        public float crouchHeight = 1f;

        [Header("Water")]
        public string waterTag = "Water";
        public float waterWalkSpeed = 2.5f;
        public float waterSprintSpeed = 4f;

        [Header("Step rhythm (also drives head bob)")]
        public float walkBobSpeed = 10f;
        public float sprintBobSpeed = 15f;
        public float crouchBobSpeed = 6f;
        public float stairWalkBobSpeed = 2f;
        public float stairSprintBobSpeed = 3f;
        public float stairCrouchBobSpeed = 1.5f;
        [Tooltip("Water strokes per second.")] public float waterBobSpeed = 0.3f;

        [Header("Footsteps (FMOD)")]
        public EventReference walkFootstepEvent;
        public EventReference sprintFootstepEvent;
        public EventReference crouchFootstepEvent;
        public EventReference waterWalkFootstepEvent;
        public EventReference waterSprintFootstepEvent;
        public EventReference stairWalkFootstepEvent;
        public EventReference stairSprintFootstepEvent;
        public EventReference stairCrouchFootstepEvent;
        public EventReference waterEntrySplashEvent;

        [Header("Footstep delay")]
        public float walkFootstepOffset;
        public float sprintFootstepOffset;
        public float crouchFootstepOffset;
        public float stairFootstepOffset;
        public float waterFootstepOffset;

        [Header("Noise heard by enemies")]
        public float walkNoiseLoudness = 0.4f;
        public float sprintNoiseLoudness = 0.8f;
        public float crouchNoiseLoudness = 0.15f;
    }
}
