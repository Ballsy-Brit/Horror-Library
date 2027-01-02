using UnityEngine;

namespace MyGame.Player
{
    [CreateAssetMenu(menuName = "Player/Camera Effects/Sway")]
    public class SwayEffect : CameraEffect
    {
        [Header("Idle")]
        public float idleWobbleIntensity = 0.03f, idleWobbleSpeed = 0.4f;
        public float idleWobbleVerticalRatio = 0.5f, idleWobbleVerticalSpeedMultiplier = 1.3f;
        [Header("Walk")]
        public float walkWobbleIntensity = 0.06f, walkWobbleSpeed = 1.2f, walkWobbleRoll = 0.2f;
        [Header("Sprint")]
        public float sprintWobbleIntensity = 0.12f, sprintWobbleSpeed = 2f, sprintWobbleRoll = 0.4f;
        [Header("Crouch")]
        public float crouchWobbleIntensity = 0.02f, crouchWobbleSpeed = 0.7f, crouchWobbleRoll = 0.05f;
        [Header("Stairs")]
        public float stairWobbleIntensity = 0.1f, stairWobbleSpeedMultiplier = 0.6f, stairWobbleRoll = 0.3f;
        public float bobSmoothing = 10f;

        public override CameraEffectState CreateState() => new State { settings = this };

        private class State : CameraEffectState
        {
            public SwayEffect settings;
            private float timer, x, y, roll, xVelocity, yVelocity, rollVelocity;

            public override void Apply(in CameraContext c, ref CameraPose pose)
            {
                SwayEffect s = settings;
                float dt = c.deltaTime;

                if (c.inWater)
                {
                    float fade = dt * s.bobSmoothing;
                    x = Mathf.Lerp(x, 0f, fade);
                    y = Mathf.Lerp(y, 0f, fade);
                    roll = Mathf.Lerp(roll, 0f, fade);
                }
                else if (c.moving)
                {
                    float intensity = c.crouching ? s.crouchWobbleIntensity : c.sprinting ? s.sprintWobbleIntensity : s.walkWobbleIntensity;
                    float speed = c.crouching ? s.crouchWobbleSpeed : c.sprinting ? s.sprintWobbleSpeed : s.walkWobbleSpeed;
                    float tilt = c.crouching ? s.crouchWobbleRoll : c.sprinting ? s.sprintWobbleRoll : s.walkWobbleRoll;
                    if (c.onStairs)
                    {
                        intensity = s.stairWobbleIntensity;
                        speed *= s.stairWobbleSpeedMultiplier;
                        tilt = s.stairWobbleRoll;
                    }
                    timer += dt * speed * Mathf.PI * 2f;
                    x = Mathf.SmoothDamp(x, Mathf.Sin(timer) * intensity, ref xVelocity, 0.1f, Mathf.Infinity, dt);
                    y = Mathf.SmoothDamp(y, 0f, ref yVelocity, 0.1f, Mathf.Infinity, dt);
                    roll = Mathf.SmoothDamp(roll, Mathf.Sin(timer * 0.5f) * tilt * 0.3f, ref rollVelocity, 0.1f, Mathf.Infinity, dt);
                }
                else
                {
                    float intensity = s.idleWobbleIntensity;
                    timer += dt * s.idleWobbleSpeed * Mathf.PI * 2f;
                    float targetY = Mathf.Sin(timer * s.idleWobbleVerticalSpeedMultiplier + 1.2f) * intensity * s.idleWobbleVerticalRatio;
                    float targetRoll = intensity > 0f ? Mathf.Sin(timer * 0.5f) * 0.1f : 0f;
                    x = Mathf.SmoothDamp(x, Mathf.Sin(timer) * intensity, ref xVelocity, 0.15f, Mathf.Infinity, dt);
                    y = Mathf.SmoothDamp(y, targetY, ref yVelocity, 0.15f, Mathf.Infinity, dt);
                    roll = Mathf.SmoothDamp(roll, targetRoll, ref rollVelocity, 0.2f, Mathf.Infinity, dt);
                }

                pose.offset.x += x;
                pose.offset.y += y;
                pose.angles.z += roll;
            }
        }
    }
}
