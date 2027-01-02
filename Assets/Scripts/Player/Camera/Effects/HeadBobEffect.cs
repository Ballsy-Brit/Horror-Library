using UnityEngine;

namespace MyGame.Player
{
    [CreateAssetMenu(menuName = "Player/Camera Effects/Head Bob")]
    public class HeadBobEffect : CameraEffect
    {
        public float bobSmoothing = 10f;
        public float walkBobAmount = 0.05f, sprintBobAmount = 0.1f, crouchBobAmount = 0.025f;
        public float stairWalkBobAmount = 0.04f, stairSprintBobAmount = 0.08f, stairCrouchBobAmount = 0.02f;
        public float stairDamping = 3f;
        public float waterBobAmount = 0.15f;

        public override CameraEffectState CreateState() => new State { settings = this };

        private class State : CameraEffectState
        {
            public HeadBobEffect settings;
            private float y;

            public override void Apply(in CameraContext c, ref CameraPose pose)
            {
                HeadBobEffect s = settings;
                if (c.inWater)
                    y = c.moving ? Mathf.Sin(c.waterPhase) * s.waterBobAmount : 0f;
                else if (c.moving)
                {
                    float amount = c.onStairs
                        ? (c.crouching ? s.stairCrouchBobAmount : c.sprinting ? s.stairSprintBobAmount : s.stairWalkBobAmount)
                        : (c.crouching ? s.crouchBobAmount : c.sprinting ? s.sprintBobAmount : s.walkBobAmount);
                    y = Mathf.Lerp(y, Mathf.Sin(c.stepPhase) * amount, c.deltaTime * (c.onStairs ? s.stairDamping : s.bobSmoothing));
                }
                else y = Mathf.Lerp(y, 0f, c.deltaTime * s.bobSmoothing);

                pose.offset.y += y;
            }
        }
    }
}
