using System;
using UnityEngine;

namespace MyGame.Player
{
    public enum PlayerNoise { Step, Walk, Sprint, Crouch }

    /// <summary>
    /// The few things the player needs from the surrounding game. All optional: a new project
    /// works without setting any. This game fills them in Integration/PlayerGameBridge.
    /// </summary>
    public static class PlayerServices
    {
        public static Action<Vector3, float, PlayerNoise> Noise;
        public static Func<bool> ToggleCrouch;
        public static Func<float?> FieldOfView;

        /// <summary>Builds a profile from a component's current values, used when none is assigned.</summary>
        public static T FromComponent<T>(Component source) where T : ScriptableObject
        {
            // Copies every serialized value with a matching name, so tuned values carry over exactly.
            var profile = ScriptableObject.CreateInstance<T>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(source), profile);
            profile.name = source.GetType().Name + " (current values)";
            return profile;
        }
    }
}
