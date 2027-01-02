using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MyGame.Player
{
    /// <summary>The player's movement and look bindings, in one place.</summary>
    public sealed class PlayerInputReader : IDisposable
    {
        private readonly InputAction move, sprint, crouch, look;

        public PlayerInputReader()
        {
            move = new InputAction("Move");
            move.AddCompositeBinding("2DVector(mode=2)")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d")
                .With("Up", "<Gamepad>/leftStick/up").With("Down", "<Gamepad>/leftStick/down")
                .With("Left", "<Gamepad>/leftStick/left").With("Right", "<Gamepad>/leftStick/right");

            sprint = new InputAction("Sprint", binding: "<Keyboard>/leftShift");
            sprint.AddBinding("<Gamepad>/leftStickPress");

            crouch = new InputAction("Crouch", binding: "<Keyboard>/c");
            crouch.AddBinding("<Gamepad>/rightStickPress");

            look = new InputAction("Look", binding: "<Pointer>/delta");
            look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=150,y=150)");
        }

        public Vector2 Move => move.ReadValue<Vector2>();
        public Vector2 Look
        {
            get
            {
                Vector2 value = look.ReadValue<Vector2>();
                // A stick is a speed, not a distance: scale it so turning does not depend on frame rate.
                if (look.activeControl != null && look.activeControl.device is Gamepad)
                    value *= Time.unscaledDeltaTime * 60f;
                return value;
            }
        }
        public bool SprintHeld => sprint.IsPressed();
        public bool CrouchHeld => crouch.IsPressed();
        public bool CrouchPressed => crouch.WasPressedThisFrame();

        public void SetEnabled(bool on)
        {
            foreach (InputAction action in new[] { move, sprint, crouch, look })
            {
                if (on) action.Enable();
                else action.Disable();
            }
        }

        public void Dispose()
        {
            move.Dispose();
            sprint.Dispose();
            crouch.Dispose();
            look.Dispose();
        }
    }
}
