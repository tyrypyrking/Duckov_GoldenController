using UnityEngine.InputSystem;

namespace DuckovController
{
    // Tracks which input device was used most recently (mouse vs. gamepad).
    // Last-Input-Wins: switching to mouse mode requires physical mouse movement;
    // switching back to gamepad mode requires physical gamepad input.
    // There is no timeout — the mode persists until the other device is touched.
    internal static class InputActivityTracker
    {
        // true = mouse is the active device; false = gamepad is the active device.
        // Default false so the controller works immediately on first launch without
        // requiring the player to wiggle the mouse first.
        private static bool _mouseDominant = false;

        // Call once per frame (from GridFocusController.Update).
        // Uses Mouse.delta (physical sensor data) so WarpCursorPosition calls from
        // the aim/recoil drivers are not mistaken for user mouse movement.
        internal static void Tick()
        {
            if (Mouse.current != null)
            {
                var delta = Mouse.current.delta.ReadValue();
                if (delta.sqrMagnitude > 0.5f)
                    _mouseDominant = true;
            }
        }

        // Call when any gamepad button/stick activity is detected.
        internal static void NotifyGamepadActivity()
        {
            _mouseDominant = false;
        }

        // True while the mouse is the active device (stays true until gamepad is touched).
        internal static bool IsMouseRecent => _mouseDominant;
    }
}
