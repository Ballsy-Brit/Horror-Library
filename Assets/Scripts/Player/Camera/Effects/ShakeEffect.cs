using UnityEngine;

namespace MyGame.Player
{
    [CreateAssetMenu(menuName = "Player/Camera Effects/Shake")]
    public class ShakeEffect : CameraEffect
    {
        public float positionAmount = 0.06f;
        public float angleAmount = 2f;
        public float frequency = 22f;

        public override CameraEffectState CreateState() => new State { settings = this };

        private class State : CameraEffectState
        {
            public ShakeEffect settings;
            private float time;

            public override void Apply(in CameraContext c, ref CameraPose pose)
            {
                if (c.shake <= 0f) return;
                time += c.deltaTime * settings.frequency;
                float strength = c.shake * c.shake;
                float Noise(float row) => Mathf.PerlinNoise(time, row) * 2f - 1f;
                pose.offset += new Vector3(Noise(1f), Noise(7f), 0f) * (settings.positionAmount * strength);
                pose.angles += new Vector3(Noise(13f), Noise(19f), Noise(23f)) * (settings.angleAmount * strength);
            }
        }
    }
}
