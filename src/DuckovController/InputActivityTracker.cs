using UnityEngine;
using UnityEngine.InputSystem;

namespace DuckovController
{
    // Tracks which input device was used most recently (mouse vs. gamepad) so that
    // systems can implement Last-Input-Wins behaviour: when the player moves the mouse
    // the cursor stays visible and controller aim is suppressed, and vice versa.
    internal static class InputActivityTracker
    {
        // How long (seconds) a device stays "active" after its last detected input.
        private const float ActiveWindowSeconds = 2.0f;

        private static float _lastMouseActivity  = -10f;
        private static float _lastPadActivity    = -10f;

        // Call once per frame (from GridFocusController.Update or any reliable Update-time hook).
        // Uses Mouse.delta (physical sensor data) instead of Mouse.position so that
        // WarpCursorPosition calls from the aim/recoil drivers are not mistaken for user input.
        internal static void Tick()
        {
            if (Mouse.current != null)
            {
                var delta = Mouse.current.delta.ReadValue();
                if (delta.sqrMagnitude > 0.5f)
                {
                    _lastMouseActivity = Time.unscaledTime;
                }
            }
        }

        // Call when any gamepad button/stick activity is detected.
        internal static void NotifyGamepadActivity()
        {
            _lastPadActivity = Time.unscaledTime;
        }

        internal static bool IsMouseRecent  => Time.unscaledTime - _lastMouseActivity < ActiveWindowSeconds;
        internal static bool IsGamepadRecent => Time.unscaledTime - _lastPadActivity  < ActiveWindowSeconds;

        // True when the mouse was used MORE recently than the gamepad.
        internal static bool MouseDominant => _lastMouseActivity >= _lastPadActivity;
    }
}
