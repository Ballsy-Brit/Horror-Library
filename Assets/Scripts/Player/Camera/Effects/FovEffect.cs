using UnityEngine;

namespace MyGame.Player
{
    [CreateAssetMenu(menuName = "Player/Camera Effects/Field Of View")]
    public class FovEffect : CameraEffect
    {
        [Tooltip("Degrees added while sprinting. 0 = no change.")]
        public float sprintAdd = 0f;
        public float underwaterAdd = 0f;
        public float blendSpeed = 6f;

        public override CameraEffectState CreateState() => new State { settings = this };

        private class State : CameraEffectState
        {
            public FovEffect settings;
            private float added;

            public override void Apply(in CameraContext c, ref CameraPose pose)
            {
                float goal = (c.sprinting && c.moving ? settings.sprintAdd : 0f) + (c.inWater ? settings.underwaterAdd : 0f);
                added = Mathf.Lerp(added, goal, c.deltaTime * settings.blendSpeed);
                pose.fieldOfView += added;
            }
        }
    }
}
