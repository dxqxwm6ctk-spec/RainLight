using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Tiny
{
    // On-screen buttons for phones and tablets: left / right bottom-left, jump bottom-right.
    // Several fingers at once (run and jump together); a finger can slide from one arrow to
    // the other. Each touch counts within a generous radius around its button, so a thumb
    // that lands a little off still works. Pressed buttons light up amber and sink slightly.
    // Shown only where there is a touchscreen; hidden while the game fades or is paused.
    public class TouchControls : MonoBehaviour
    {
        public CanvasGroup Group;
        public RectTransform SafeArea;
        public RectTransform Left, Right, Up, Down, Grab, Jump;
        public Image LeftRing, RightRing, UpRing, DownRing, GrabRing, JumpRing;
        public float HitScale = 1.35f;               // touch radius / visual radius
        public bool ShowInEditor;                    // preview on a desktop without a touchscreen

        static readonly Color Idle = new Color(0.93f, 0.94f, 0.96f, 0.32f);
        static readonly Color Pressed = new Color(1f, 0.76f, 0.42f, 0.95f);

        bool _jumpWasHeld;
        Rect _lastSafe;
        float _shown;

        void OnDisable()
        {
            TinyInput.ButtonsActive = false;
            TinyInput.ButtonMove = 0f;
            TinyInput.ButtonDepth = 0f;
            TinyInput.ButtonGrabHeld = false;
            TinyInput.ButtonJumpPressed = TinyInput.ButtonJumpHeld = false;
        }

        void Update()
        {
            ApplySafeArea();
            var ts = Touchscreen.current;
            bool show = ts != null || ShowInEditor;
            TinyInput.ButtonsActive = ts != null;
            float target = show && TinyInput.Enabled && (TinyGame.Instance == null || !TinyGame.Instance.Busy) ? 1f : 0f;
            _shown = Mathf.MoveTowards(_shown, target, Time.unscaledDeltaTime * 4f);
            Group.alpha = _shown;

            bool left = false, right = false, up = false, down = false, grabHeld = false, jumpHeld = false, jumpPressed = false;
            if (ts != null && target > 0f)
            {
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    Vector2 p = t.position.ReadValue();
                    if (Hit(Jump, p))
                    {
                        jumpHeld = true;
                        if (t.press.wasPressedThisFrame) jumpPressed = true;   // a new tap on jump
                    }
                    else if (Grab != null && Hit(Grab, p)) grabHeld = true;
                    else
                    {
                        if (Hit(Left, p)) left = true;
                        if (Hit(Right, p)) right = true;
                        if (Up != null && Hit(Up, p)) up = true;
                        if (Down != null && Hit(Down, p)) down = true;
                    }
                }
            }
            if (jumpHeld && !_jumpWasHeld) jumpPressed = true;               // a thumb slid onto jump

            TinyInput.ButtonMove = left == right ? 0f : (left ? -1f : 1f);
            TinyInput.ButtonDepth = up == down ? 0f : (up ? 1f : -1f);
            TinyInput.ButtonGrabHeld = grabHeld;
            TinyInput.ButtonJumpPressed = jumpPressed;
            TinyInput.ButtonJumpHeld = jumpHeld;
            _jumpWasHeld = jumpHeld;

            Paint(Left, LeftRing, left);
            Paint(Right, RightRing, right);
            if (Up != null) Paint(Up, UpRing, up);
            if (Down != null) Paint(Down, DownRing, down);
            if (Grab != null) Paint(Grab, GrabRing, grabHeld);
            Paint(Jump, JumpRing, jumpHeld);
        }

        bool Hit(RectTransform button, Vector2 screen)
        {
            if (button == null) return false;
            Vector2 c = RectTransformUtility.WorldToScreenPoint(null, button.position);
            float r = button.rect.width * 0.5f * button.lossyScale.x * HitScale;
            return (screen - c).sqrMagnitude <= r * r;
        }

        static void Paint(RectTransform button, Image ring, bool on)
        {
            float k = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            button.localScale = Vector3.Lerp(button.localScale, Vector3.one * (on ? 0.92f : 1f), k);
            if (ring) ring.color = Color.Lerp(ring.color, on ? Pressed : Idle, k);
            foreach (var g in button.GetComponentsInChildren<Graphic>())
                if (g != ring) g.color = Color.Lerp(g.color, on ? new Color(1f, 0.85f, 0.6f, 1f) : new Color(0.93f, 0.94f, 0.96f, 0.6f), k);
        }

        void ApplySafeArea()
        {
            var safe = Screen.safeArea;
            if (safe == _lastSafe || Screen.width == 0 || SafeArea == null) return;
            _lastSafe = safe;
            SafeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            SafeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        }

        // ---------- for automated play-tests ----------
        public Vector2 ScreenCenter(RectTransform button) => RectTransformUtility.WorldToScreenPoint(null, button.position);
    }
}
