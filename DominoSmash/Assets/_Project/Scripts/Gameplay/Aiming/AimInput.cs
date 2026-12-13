using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// Relative-drag aiming: dragging anywhere outside interactive UI turns the cannon (horizontal = yaw,
    /// vertical = pitch). The finger never has to cover the cannon or the target. Keyboard and gamepad are
    /// supported for desktop testing and accessibility.
    /// </summary>
    public sealed class AimInput
    {
        private bool _dragging;
        private Vector2 _last;
        private int _dragFrames;

        /// <summary>Degrees per full screen-height drag.</summary>
        public float Sensitivity = 70f;

        /// <summary>Hold-to-fine-tune: slow drags are scaled down for precise final adjustments.</summary>
        public bool PrecisionAssist = true;

        public bool InvertPitch;

        public bool IsDragging => _dragging;

        /// <summary>Returns true while the player is actively adjusting the aim this frame.</summary>
        public bool Update(AimState aim, Func<Vector2, bool> isOverUi, float deltaTime)
        {
            bool changed = false;
            Pointer pointer = Pointer.current;
            if (pointer != null)
            {
                bool pressed = pointer.press.isPressed;
                Vector2 position = pointer.position.ReadValue();
                if (pressed && !_dragging && pointer.press.wasPressedThisFrame)
                {
                    if (isOverUi == null || !isOverUi(position))
                    {
                        _dragging = true;
                        _last = position;
                        _dragFrames = 0;
                    }
                }
                else if (pressed && _dragging)
                {
                    Vector2 delta = position - _last;
                    _last = position;
                    _dragFrames++;
                    if (delta.sqrMagnitude > 0.01f)
                    {
                        float scale = Sensitivity / Mathf.Max(320f, Screen.height);
                        if (PrecisionAssist)
                        {
                            // Slow, deliberate movement gets finer control; quick swipes keep full speed.
                            float speed = delta.magnitude / Mathf.Max(deltaTime, 1e-4f) / Mathf.Max(320f, Screen.height);
                            scale *= Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(speed / 0.9f));
                        }

                        float pitchSign = InvertPitch ? -1f : 1f;
                        aim.Nudge(delta.x * scale, delta.y * scale * pitchSign);
                        changed = true;
                    }
                }
                else if (!pressed)
                {
                    _dragging = false;
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                float rate = keyboard.shiftKey.isPressed ? 6f : 24f;
                float yaw = (keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed ? 1f : 0f);
                float pitch = (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed ? 1f : 0f);
                if (yaw != 0f || pitch != 0f)
                {
                    aim.Nudge(yaw * rate * deltaTime, pitch * rate * deltaTime);
                    changed = true;
                }
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null)
            {
                Vector2 stick = gamepad.leftStick.ReadValue();
                if (stick.sqrMagnitude > 0.02f)
                {
                    aim.Nudge(stick.x * 30f * deltaTime, stick.y * 30f * deltaTime);
                    changed = true;
                }
            }

            return changed;
        }

        public void Cancel()
        {
            _dragging = false;
        }

        public static bool FirePressedThisFrame()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)) return true;
            Gamepad gamepad = Gamepad.current;
            return gamepad != null && gamepad.buttonSouth.wasPressedThisFrame;
        }
    }
}
