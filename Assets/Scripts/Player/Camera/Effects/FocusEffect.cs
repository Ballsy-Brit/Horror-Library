using UnityEngine;

namespace MyGame.Player
{
    [CreateAssetMenu(menuName = "Player/Camera Effects/Focus Zoom")]
    public class FocusEffect : CameraEffect
    {
        [Tooltip("Degrees removed from the field of view while focused on someone. 0 = no zoom.")]
        public float zoom = 0f;
        public float blendSpeed = 4f;

        public override CameraEffectState CreateState() => new State { settings = this };

        private class State : CameraEffectState
        {
            public FocusEffect settings;
            private float amount;

            public override void Apply(in CameraContext c, ref CameraPose pose)
            {
                amount = Mathf.Lerp(amount, c.focusing ? settings.zoom : 0f, c.deltaTime * settings.blendSpeed);
                pose.fieldOfView -= amount;
            }
        }
    }
}
