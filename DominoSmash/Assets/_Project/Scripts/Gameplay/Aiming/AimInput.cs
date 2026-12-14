using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DominoSmash.Gameplay
{
    /// <summary>How a shot is fired on touch screens.</summary>
    public enum FireControl
    {
        /// <summary>Tap a block to shoot. A deliberate drag can still aim a precision shot.</summary>
        Release = 0,

        /// <summary>Drag to aim, fire with the on-screen FIRE button.</summary>
        Button = 1
    }

    /// <summary>
    /// Taps select a physical target. For precision shots dragging outside interactive UI turns the cannon (horizontal = yaw, vertical =
    /// pitch), so the finger never covers the cannon or the target. With <see cref="FireControl.Release"/> lifting
    /// the finger fires, guarded against accidents:
    /// <list type="bullet">
    /// <item>a short tap goes to target selection, small aborted drags do not fire a manual shot;</item>
    /// <item>the aim must have been steady for <see cref="SteadySeconds"/> before the finger lifts (a flick or a
    /// swipe that ends moving does not fire), and the shot uses the aim from just before lift-off, so the jitter of
    /// lifting a finger never moves the shot;</item>
    /// <item>dragging back into the circle where the drag began and lifting there cancels and restores the aim the
    /// drag started from.</item>
    /// </list>
    /// Keyboard and gamepad are supported for desktop testing and accessibility.
    /// </summary>
    public sealed class AimInput
    {
        /// <summary>How long the aim must hold still before a release fires.</summary>
        public const float SteadySeconds = 0.12f;

        /// <summary>Largest aim change (degrees, yaw plus pitch) that still counts as holding still.</summary>
        public const float SteadyDegrees = 0.3f;

        /// <summary>Shortest drag, as a share of the screen height, that can fire on release.</summary>
        public const float MinDragFraction = 0.035f;

        /// <summary>Radius of the cancel circle around the drag start, as a share of the screen height.</summary>
        public const float CancelFraction = 0.045f;

        /// <summary>Aim from this long before lift-off is what fires (drops the wobble of lifting a finger).</summary>
        private const float LiftOffLookback = 0.05f;

        /// <summary>Aim change during the lift-off window above which the release counts as a swipe.</summary>
        private const float MaxLiftOffDegrees = 1.5f;

        private const int HistorySize = 32;

        private readonly float[] _historyTime = new float[HistorySize];
        private readonly float[] _historyYaw = new float[HistorySize];
        private readonly float[] _historyPitch = new float[HistorySize];
        private int _historyCount;
        private int _historyHead;
        private Vector2 _last;
        private float _clock;
        private float _startYaw;
        private float _startPitch;
        private float _travel;

        /// <summary>Degrees per full screen-height drag.</summary>
        public float Sensitivity = 70f;

        /// <summary>Hold-to-fine-tune: slow drags are scaled down for precise final adjustments.</summary>
        public bool PrecisionAssist = true;

        public bool InvertPitch;

        public FireControl FireWith = FireControl.Release;

        public bool IsDragging { get; private set; }

        /// <summary>Screen position (Input System coordinates: origin bottom-left) where the current drag began.</summary>
        public Vector2 DragStart { get; private set; }

        public Vector2 DragPosition { get; private set; }

        /// <summary>The finger has been outside the cancel circle at least once during this drag.</summary>
        public bool LeftStart { get; private set; }

        /// <summary>The aim has held still long enough that lifting the finger now would fire.</summary>
        public bool IsSteady { get; private set; }

        /// <summary>Set for one frame when a release should fire the shot.</summary>
        public bool FireRequested { get; private set; }
        public bool TapRequested { get; private set; }
        private Pointer _owner;

        /// <summary>Set for one frame when a drag was cancelled by lifting inside the start circle.</summary>
        public bool CancelledThisFrame { get; private set; }

        /// <summary>Set for one frame when the finger lifted while the aim was still moving (no shot).</summary>
        public bool ReleasedWhileMoving { get; private set; }

        /// <summary>Running count of cancelled drags; UI compares it with the last value it saw to react exactly once.</summary>
        public int CancelCount { get; private set; }

        /// <summary>Running count of lifts that did not fire because the aim was still moving.</summary>
        public int EarlyReleaseCount { get; private set; }

        public static float CancelRadiusPixels => Mathf.Max(24f, Screen.height * CancelFraction);

        public static float MinDragPixels => Mathf.Max(16f, Screen.height * MinDragFraction);

        /// <summary>True while the finger is back inside the start circle after leaving it (lifting now cancels).</summary>
        public bool InCancelZone => IsDragging && LeftStart && (DragPosition - DragStart).magnitude <= CancelRadiusPixels;

        /// <summary>Lifting the finger now would fire.</summary>
        public bool ReadyToFire => IsDragging && FireWith == FireControl.Release && _travel >= MinDragPixels && !InCancelZone && IsSteady;

        /// <summary>Returns true while the player is actively adjusting the aim this frame.</summary>
        public bool Update(AimState aim, Func<Vector2, bool> isOverUi, float deltaTime)
        {
            TapRequested = false;
            FireRequested = false;
            CancelledThisFrame = false;
            ReleasedWhileMoving = false;
            _clock += deltaTime;
            bool changed = false;
            Pointer pointer = Pointer.current;
            if (pointer != null)
            {
                bool pressed = pointer.press.isPressed;
                Vector2 position = pointer.position.ReadValue();
                if (IsDragging && pointer != _owner) Cancel();
                if (!IsDragging && pointer.press.wasPressedThisFrame && !(isOverUi?.Invoke(position) ?? false))
                {
                    _owner = pointer;
                    Begin(aim, position);
                }
                if (pressed && IsDragging)
                {
                    changed = Drag(aim, position, deltaTime);
                }
                else if (!pressed && IsDragging)
                {
                    if (!pointer.press.wasReleasedThisFrame || (isOverUi?.Invoke(position) ?? false))
                        Cancel();
                    else if (Mathf.Max(_travel, Vector2.Distance(position, DragStart)) <= Mathf.Max(10f, Screen.height * 0.015f))
                    {
                        aim.Set(_startYaw, _startPitch, aim.Power);
                        Cancel();
                        TapRequested = true;
                    }
                    else Release(aim);
                }
            }

            if (IsDragging) Record(aim);
            changed |= KeyboardAndGamepad(aim, deltaTime);
            return changed;
        }

        private void Begin(AimState aim, Vector2 position)
        {
            IsDragging = true;
            DragStart = position;
            DragPosition = position;
            _last = position;
            _travel = 0f;
            LeftStart = false;
            IsSteady = false;
            _startYaw = aim.Yaw;
            _startPitch = aim.Pitch;
            _historyCount = 0;
            _historyHead = 0;
        }

        private bool Drag(AimState aim, Vector2 position, float deltaTime)
        {
            Vector2 delta = position - _last;
            _last = position;
            DragPosition = position;
            float fromStart = (position - DragStart).magnitude;
            _travel = Mathf.Max(_travel, fromStart);
            if (fromStart > CancelRadiusPixels) LeftStart = true;
            if (delta.sqrMagnitude <= 0.01f) return false;
            float scale = Sensitivity / Mathf.Max(320f, Screen.height);
            if (PrecisionAssist)
            {
                // Slow, deliberate movement gets finer control; quick swipes keep full speed.
                float speed = delta.magnitude / Mathf.Max(deltaTime, 1e-4f) / Mathf.Max(320f, Screen.height);
                scale *= Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(speed / 0.9f));
            }

            float pitchSign = InvertPitch ? -1f : 1f;
            aim.Nudge(delta.x * scale, delta.y * scale * pitchSign);
            return true;
        }

        private void Release(AimState aim)
        {
            IsDragging = false;
            bool inCancel = LeftStart && (DragPosition - DragStart).magnitude <= CancelRadiusPixels;
            if (inCancel)
            {
                aim.Set(_startYaw, _startPitch, aim.Power);
                CancelledThisFrame = true;
                CancelCount++;
                return;
            }

            if (FireWith != FireControl.Release || _travel < MinDragPixels) return;
            // Steady over the window that ends just before lift-off; fire with the aim from that moment. A big change
            // in the last instant is a swipe, not the wobble of a lifting finger, so it does not fire.
            float settled = _clock - LiftOffLookback;
            if (TryAimAt(settled, out float yaw, out float pitch) && IsStillOver(settled - SteadySeconds, settled, yaw, pitch) &&
                Mathf.Abs(aim.Yaw - yaw) + Mathf.Abs(aim.Pitch - pitch) <= MaxLiftOffDegrees)
            {
                aim.Set(yaw, pitch, aim.Power);
                FireRequested = true;
                return;
            }

            ReleasedWhileMoving = true;
            EarlyReleaseCount++;
        }

        private void Record(AimState aim)
        {
            _historyTime[_historyHead] = _clock;
            _historyYaw[_historyHead] = aim.Yaw;
            _historyPitch[_historyHead] = aim.Pitch;
            _historyHead = (_historyHead + 1) % HistorySize;
            if (_historyCount < HistorySize) _historyCount++;
            IsSteady = _clock - FirstSampleTime() >= SteadySeconds && IsStillOver(_clock - SteadySeconds, _clock, aim.Yaw, aim.Pitch);
        }

        private float FirstSampleTime()
        {
            int oldest = (_historyHead - _historyCount + HistorySize) % HistorySize;
            return _historyCount > 0 ? _historyTime[oldest] : _clock;
        }

        /// <summary>True when every recorded aim between <paramref name="from"/> and <paramref name="to"/> is within the steady tolerance of the given aim.</summary>
        private bool IsStillOver(float from, float to, float yaw, float pitch)
        {
            if (_historyCount == 0) return false;
            if (FirstSampleTime() > from + 0.0001f) return false;
            for (int i = 0; i < _historyCount; i++)
            {
                int index = (_historyHead - 1 - i + HistorySize) % HistorySize;
                float t = _historyTime[index];
                if (t > to) continue;
                if (t < from) break;
                if (Mathf.Abs(_historyYaw[index] - yaw) + Mathf.Abs(_historyPitch[index] - pitch) > SteadyDegrees) return false;
            }

            return true;
        }

        /// <summary>The recorded aim at (or just before) time <paramref name="time"/>.</summary>
        private bool TryAimAt(float time, out float yaw, out float pitch)
        {
            yaw = 0f;
            pitch = 0f;
            for (int i = 0; i < _historyCount; i++)
            {
                int index = (_historyHead - 1 - i + HistorySize) % HistorySize;
                if (_historyTime[index] > time) continue;
                yaw = _historyYaw[index];
                pitch = _historyPitch[index];
                return true;
            }

            return false;
        }

        private static bool KeyboardAndGamepad(AimState aim, float deltaTime)
        {
            bool changed = false;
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

        /// <summary>Ends any drag without firing (called when a shot is fired or the session changes).</summary>
        public void Cancel()
        {
            IsDragging = false;
            IsSteady = false;
            LeftStart = false;
            TapRequested = false;
            FireRequested = false;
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
