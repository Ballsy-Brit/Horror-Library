using UnityEngine;

namespace MyGame.AI
{
    /// <summary>
    /// Represents a sound event in the world that enemies can hear.
    /// Loudness examples (relative to typical hearing radii):
    /// 0.2f = Walking
    /// 0.5f = Running
    /// 0.8f = Door Slam
    /// 1.0f = Explosion / Thrown Object Impact
    /// </summary>
    public struct NoiseEvent
    {
        public enum NoiseType
        {
            Generic = 0,
            Crouch,
            Walk,
            Sprint,
            Door,
            Unlock,
            Impact
        }

        public Vector3 Position;
        public float Loudness;
        public float Timestamp;
        public NoiseType Type;

        public NoiseEvent(Vector3 position, float loudness, float timestamp, NoiseType type = NoiseType.Generic)
        {
            Position = position;
            Loudness = loudness;
            Timestamp = timestamp;
            Type = type;
        }
    }
}