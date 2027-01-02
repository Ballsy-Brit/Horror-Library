using UnityEngine;

namespace MyGame.Player
{
    /// <summary>What the player is doing this frame.</summary>
    public struct CameraContext
    {
        public float deltaTime;
        public bool moving, sprinting, crouching, onStairs, inWater, focusing;
        public float stepPhase, waterPhase; // the same clock that times the footsteps
        public float shake;                 // 0-1, requested through PlayerCamera.Shake
    }

    /// <summary>The sum of all effects, relative to the resting view.</summary>
    public struct CameraPose
    {
        public Vector3 offset;  // in the body's axes
        public Vector3 angles;  // pitch, yaw, roll
        public float fieldOfView;
    }

    /// <summary>Per-player memory of one effect.</summary>
    public abstract class CameraEffectState
    {
        public abstract void Apply(in CameraContext context, ref CameraPose pose);
    }

    /// <summary>
    /// One camera behaviour, saved as an asset and listed in a CameraProfile.
    /// To add your own, derive from this and from CameraEffectState.
    /// </summary>
    public abstract class CameraEffect : ScriptableObject
    {
        public bool active = true;
        public abstract CameraEffectState CreateState();
    }
}
