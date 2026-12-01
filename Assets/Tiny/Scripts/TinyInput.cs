using UnityEngine;
using UnityEngine.InputSystem;

namespace Tiny
{
    // One place that reads keyboard, gamepad and touch.
    // Touch: the on-screen buttons (TouchControls) when a level has them; otherwise
    // drag on the left half to move, tap the right half to jump.
    public static class TinyInput
    {
        public static bool Enabled = true;
        public static bool DepthMode = false;

        // Set by automated play-tests to drive the player; null/false in normal play.
        public static float? MoveOverride;
        public static float? DepthOverride;
        public static bool GrabHeldOverride;
        public static bool JumpPressedOverride;
        public static bool JumpHeldOverride;

        // Set every frame by the on-screen buttons (TouchControls).
        public static bool ButtonsActive;
        public static float ButtonMove;
        public static float ButtonDepth;
        public static bool ButtonGrabHeld;
        public static bool ButtonJumpPressed;
        public static bool ButtonJumpHeld;

        static int _touchMoveId = -1;
        static Vector2 _touchMoveStart;
        static float _touchMove, _touchDepth;
        static int _lastFrame = -1;
        static bool _touchJumpPressed;
        static bool _touchJumpHeld;

        const float TouchDeadZone = 12f;   // pixels
        const float TouchFullTilt = 90f;   // pixels of drag for full speed

        public static float Move
        {
            get
            {
                if (!Enabled) return 0f;
                if (MoveOverride.HasValue) return MoveOverride.Value;
                Poll();
                float x = 0f;
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                }
                var pad = Gamepad.current;
                if (pad != null)
                {
                    float s = pad.leftStick.x.ReadValue();
                    if (Mathf.Abs(s) > 0.2f) x = s;
                    if (pad.dpad.left.isPressed) x = -1f;
                    if (pad.dpad.right.isPressed) x = 1f;
                }
                if (Mathf.Abs(_touchMove) > 0f) x = _touchMove;
                if (ButtonsActive && Mathf.Abs(ButtonMove) > 0f) x = ButtonMove;
                return Mathf.Clamp(x, -1f, 1f);
            }
        }

        public static float Depth
        {
            get
            {
                if (!Enabled || !DepthMode) return 0f;
                if (DepthOverride.HasValue) return DepthOverride.Value;
                Poll();
                float z = 0f;
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) z -= 1f;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) z += 1f;
                }
                var pad = Gamepad.current;
                if (pad != null)
                {
                    float s = pad.leftStick.y.ReadValue();
                    if (Mathf.Abs(s) > 0.2f) z = s;
                    if (pad.dpad.down.isPressed) z = -1f;
                    if (pad.dpad.up.isPressed) z = 1f;
                }
                if (Mathf.Abs(_touchDepth) > 0f) z = _touchDepth;
                if (ButtonsActive && Mathf.Abs(ButtonDepth) > 0f) z = ButtonDepth;
                return Mathf.Clamp(z, -1f, 1f);
            }
        }

        public static bool SprintHeld
        {
            get
            {
                if (!Enabled) return false;
                var kb = Keyboard.current;
                var pad = Gamepad.current;
                return (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
                       || (pad != null && pad.leftTrigger.ReadValue() > 0.4f);
            }
        }

        public static bool GrabHeld
        {
            get
            {
                if (!Enabled) return false;
                if (GrabHeldOverride) return true;
                Poll();
                var kb = Keyboard.current;
                var pad = Gamepad.current;
                return (kb != null && (kb.fKey.isPressed || kb.leftCtrlKey.isPressed || kb.gKey.isPressed))
                       || (pad != null && pad.buttonWest.isPressed)
                       || (ButtonsActive && ButtonGrabHeld);
            }
        }

        public static bool CrouchHeld
        {
            get
            {
                if (!Enabled) return false;
                var kb = Keyboard.current;
                var pad = Gamepad.current;
                return (kb != null && (kb.cKey.isPressed || kb.leftAltKey.isPressed))
                       || (pad != null && pad.buttonEast.isPressed);
            }
        }

        public static bool JumpPressed
        {
            get
            {
                if (!Enabled) return false;
                if (JumpPressedOverride) return true;
                Poll();
                var kb = Keyboard.current;
                var pad = Gamepad.current;
                return (kb != null && (kb.spaceKey.wasPressedThisFrame
                                       || (!DepthMode && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))))
                       || (pad != null && pad.buttonSouth.wasPressedThisFrame)
                       || _touchJumpPressed || (ButtonsActive && ButtonJumpPressed);
            }
        }

        public static bool JumpHeld
        {
            get
            {
                if (!Enabled) return false;
                if (JumpHeldOverride) return true;
                Poll();
                var kb = Keyboard.current;
                var pad = Gamepad.current;
                return (kb != null && (kb.spaceKey.isPressed
                                       || (!DepthMode && (kb.wKey.isPressed || kb.upArrowKey.isPressed))))
                       || (pad != null && pad.buttonSouth.isPressed)
                       || _touchJumpHeld || (ButtonsActive && ButtonJumpHeld);
            }
        }

        // Touch state is gathered once per frame, whichever property asks first.
        static void Poll()
        {
            if (_lastFrame == Time.frameCount) return;
            _lastFrame = Time.frameCount;
            _touchJumpPressed = false;
            _touchJumpHeld = false;

            var ts = Touchscreen.current;
            // The buttons read touches themselves; the invisible half-screen zones are off then.
            if (ts == null || ButtonsActive) { _touchMove = _touchDepth = 0f; _touchMoveId = -1; return; }

            bool moveStillDown = false;
            float half = Screen.width * 0.5f;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed && !t.press.wasReleasedThisFrame) continue;
                int id = t.touchId.ReadValue();
                Vector2 pos = t.position.ReadValue();

                if (t.press.wasPressedThisFrame)
                {
                    if (pos.x < half && _touchMoveId < 0) { _touchMoveId = id; _touchMoveStart = pos; }
                    else if (pos.x >= half) _touchJumpPressed = true;
                }

                if (id == _touchMoveId && t.press.isPressed)
                {
                    moveStillDown = true;
                    float dx = pos.x - _touchMoveStart.x;
                    float dy = pos.y - _touchMoveStart.y;
                    _touchMove = Mathf.Abs(dx) < TouchDeadZone ? 0f : Mathf.Clamp(dx / TouchFullTilt, -1f, 1f);
                    _touchDepth = Mathf.Abs(dy) < TouchDeadZone ? 0f : Mathf.Clamp(dy / TouchFullTilt, -1f, 1f);
                }
                else if (t.press.isPressed && pos.x >= half) _touchJumpHeld = true;
            }
            if (!moveStillDown) { _touchMoveId = -1; _touchMove = _touchDepth = 0f; }
        }
    }
}
