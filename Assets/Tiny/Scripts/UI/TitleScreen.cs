using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Tiny
{
    // The Rainlight title screen, over the live farm at the start of the intro.
    // The screen is night; a single warm light - a firefly - lights the world around it.
    // It follows the mouse or your finger, wanders on its own when left alone, flies to
    // sit beside the menu item you choose, and on New Game flies off into the farmhouse
    // window: the screen goes black and the intro begins. Lightning strikes from three
    // sides (right, centre, near/below) on their own rhythms, each with real thunder.
    public class TitleScreen : MonoBehaviour
    {
        public enum Stage { Press, Menu, Starting, Done }

        [Header("Scene")]
        public IntroDirector Director;
        public Camera Cam;
        public Vector3 HouseWindow;              // where the light goes on New Game (world)

        [Header("UI")]
        public Canvas Canvas;
        public CanvasGroup Root;
        public RectTransform SafeArea;
        public Image Night;                      // Tiny/UI/LightHole material
        public RectTransform Firefly;
        public CanvasGroup FireflyGroup;
        public Text RainWord;
        public Text LightWord;
        public Image LightGlow;
        public CanvasGroup Logo;
        public CanvasGroup MenuGroup;
        public Text[] Items;                     // Continue, New Game, Settings, Quit
        public CanvasGroup PressHint;
        public Text PressText;
        public CanvasGroup KeyHints;
        public CanvasGroup LineGroup;            // "A storm is coming…"

        [Header("Light")]
        public float LightSize = 300f;           // radius in reference units (1920×1080 canvas)

        [Header("Lightning: right, centre, near")]
        public Vector3[] StrikePoints = new Vector3[3];
        public float[] Periods = { 5.2f, 7.4f, 6.3f };
        public float[] FirstAt = { 1.4f, 3.1f, 4.6f };   // the first strikes come quickly
        public float[] Strength = { 0.6f, 0.75f, 1f };
        public float[] ThunderDelay = { 1.0f, 1.6f, 0.2f };

        public Stage Current { get; private set; } = Stage.Press;
        public static TitleScreen Instance { get; private set; }

        static readonly string[] Labels = { "Continue", "New Game", "Settings", "Quit" };
        static readonly Color Lit = new Color(1f, 0.949f, 0.863f), Dim = new Color(0.553f, 0.573f, 0.616f), Off = new Color(0.3f, 0.318f, 0.36f);
        static readonly Color RainFar = new Color(0.416f, 0.439f, 0.49f), RainNear = new Color(1f, 0.949f, 0.863f);

        Material _night;
        Vector2 _pos, _vel;                      // light position, canvas units from bottom-left
        Vector2? _goal, _pointer;
        Vector2 _lastPointerPx;
        float _t0, _openedAt, _radiusScale = 1f;
        float[] _next;
        int _sel = 1;
        bool[] _enabled;
        Rect _lastSafe;

        static readonly int CenterId = Shader.PropertyToID("_Center"), RadiusId = Shader.PropertyToID("_Radius"),
                            RevealId = Shader.PropertyToID("_Reveal"), BlackoutId = Shader.PropertyToID("_Blackout");

        void Awake()
        {
            Instance = this;
            Lightning.Hold = true;
            _night = Instantiate(Night.material);
            Night.material = _night;
            _enabled = new[] { HasSave(), true, false, true };   // no save or settings screen yet
            _sel = 1;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Lightning.Hold = false;
        }

        static bool HasSave() => PlayerPrefs.HasKey("rainlight.checkpoint");

        void Start()
        {
            _t0 = Time.time;
            _next = new float[Periods.Length];
            for (int i = 0; i < _next.Length; i++) _next[i] = FirstAt[i];
            var size = CanvasSize();
            _pos = new Vector2(size.x * 0.5f, size.y * 0.48f);
            MenuGroup.alpha = 0f; KeyHints.alpha = 0f; LineGroup.alpha = 0f;
            bool touch = Application.isMobilePlatform || (Touchscreen.current != null && Mouse.current == null);
            if (PressText) PressText.text = Spaced(touch ? "Tap to begin" : "Press any key");
            if (touch) KeyHints.gameObject.SetActive(false);
            for (int i = 0; i < Items.Length; i++) Items[i].text = Spaced(Labels[i]);
            StartCoroutine(FadeIn(Logo, 3f, 0.3f));
            Paint();
        }

        public static string Spaced(string s)
        {
            // Legacy UI text has no letter-spacing: wide caps are made with spaces.
            var sb = new System.Text.StringBuilder();
            foreach (char c in s.ToUpperInvariant()) { if (sb.Length > 0) sb.Append(c == ' ' ? "   " : " "); if (c != ' ') sb.Append(c); }
            return sb.ToString().Replace("    ", "   ");
        }

        Vector2 CanvasSize() => ((RectTransform)Canvas.transform).rect.size;

        void Update()
        {
            if (Current == Stage.Done) return;
            float t = Time.time - _t0;
            ApplySafeArea();
            ReadInput(t);
            MoveLight(t);
            Strikes(t);
            Paint();
        }

        // ---------- input: mouse, touch, keyboard, gamepad ----------
        void ReadInput(float t)
        {
            var pointer = Pointer.current;
            Vector2 px = pointer != null ? pointer.position.ReadValue() : Vector2.zero;
            bool moved = pointer != null && (px - _lastPointerPx).sqrMagnitude > 1f;
            bool pressed = pointer != null && pointer.press.wasPressedThisFrame;
            _lastPointerPx = px;
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (Current == Stage.Press)
            {
                if (moved || pressed) _pointer = px / Canvas.scaleFactor;
                bool any = pressed || (kb != null && kb.anyKey.wasPressedThisFrame) || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
                if (any && t > 0.6f) OpenMenu();
                return;
            }
            if (Current != Stage.Menu || Time.time - _openedAt < 0.35f) return;

            int hovered = -1;
            for (int i = 0; i < Items.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(Items[i].rectTransform, px, null)) hovered = i;
            if (hovered >= 0 && _enabled[hovered] && (moved || pressed)) Select(hovered);
            if (pressed && hovered >= 0 && _enabled[hovered]) { Pick(hovered); return; }

            bool down = (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) || (pad != null && pad.dpad.down.wasPressedThisFrame);
            bool up = (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) || (pad != null && pad.dpad.up.wasPressedThisFrame);
            bool ok = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (down) Step(1);
            if (up) Step(-1);
            if (ok) Pick(_sel);
        }

        void OpenMenu()
        {
            Current = Stage.Menu;
            _openedAt = Time.time;
            _pointer = null;
            StartCoroutine(FadeOut(PressHint, 0.5f));
            StartCoroutine(FadeIn(MenuGroup, 1.1f, 0.1f));
            StartCoroutine(FadeIn(KeyHints, 1.1f, 0.4f));
            Select(FirstEnabled());
        }

        int FirstEnabled() { for (int i = 0; i < _enabled.Length; i++) if (_enabled[i]) return i; return 0; }

        void Step(int d)
        {
            int i = _sel;
            for (int n = 0; n < Items.Length; n++) { i = (i + d + Items.Length) % Items.Length; if (_enabled[i]) break; }
            Select(i);
        }

        void Select(int i)
        {
            _sel = i;
            // The light flies over to sit just left of the item.
            var corners = new Vector3[4];
            Items[i].rectTransform.GetWorldCorners(corners);   // overlay canvas: world = screen px
            float left = corners[0].x, mid = (corners[0].y + corners[1].y) * 0.5f;
            _goal = new Vector2(left / Canvas.scaleFactor - 26f, mid / Canvas.scaleFactor);
        }

        void Pick(int i)
        {
            if (!_enabled[i]) return;
            switch (Labels[i])
            {
                case "Continue":
                case "New Game": StartCoroutine(Leave()); break;
                case "Quit":
                    Application.Quit();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#endif
                    break;
            }
        }

        // For automated play-tests.
        public void OpenMenuForTests() { if (Current == Stage.Press) OpenMenu(); }

        // For automated play-tests: straight into a new game.
        public void StartNewGameForTests()
        {
            if (Current == Stage.Press) OpenMenu();
            if (Current == Stage.Menu) Pick(1);
        }

        // ---------- the light ----------
        void MoveLight(float t)
        {
            var size = CanvasSize();
            Vector2 goal;
            float k;
            if (_goal.HasValue) { goal = _goal.Value; k = 0.075f; }
            else if (_pointer.HasValue) { goal = _pointer.Value; k = 0.14f; }
            else
            {
                // Wandering like a firefly: a slow loop around the title, never still.
                goal = new Vector2(size.x * 0.396f + Mathf.Sin(t * 0.37f) * size.x * 0.19f + Mathf.Sin(t * 1.3f) * 40f,
                                   size.y * 0.565f + Mathf.Sin(t * 0.53f + 1f) * 150f + Mathf.Cos(t * 1.7f) * 26f);
                k = 0.03f;
            }
            // Frame-rate independent version of "move k of the way each frame at 60 fps".
            float f = 1f - Mathf.Pow(1f - k, Time.deltaTime * 60f);
            _pos += (goal - _pos) * f;
        }

        // ---------- lightning from three sides ----------
        void Strikes(float t)
        {
            var lightning = Lightning.Instance;
            if (lightning == null || Current == Stage.Starting) return;
            for (int i = 0; i < _next.Length; i++)
            {
                if (t < _next[i]) continue;
                _next[i] += Periods[i];
                lightning.TitleStrike(StrikePoints[i], Strength[i], ThunderDelay[i]);
            }
        }

        // ---------- drawing ----------
        void Paint()
        {
            float scale = Canvas.scaleFactor;
            float t = Time.time - _t0;
            float r = LightSize * _radiusScale * (1f + Mathf.Sin(t * 7.3f) * 0.025f + Mathf.Sin(t * 2.1f) * 0.03f);
            _night.SetVector(CenterId, new Vector4(_pos.x * scale, _pos.y * scale, 0f, 0f));
            _night.SetFloat(RadiusId, r * scale);
            _night.SetFloat(RevealId, Mathf.Min(0.92f, Lightning.FlashLevel * 1.6f));

            Firefly.anchoredPosition = _pos;

            // "Rain" catches the light as the firefly passes; "light" glows by itself.
            var rc = RainWord.rectTransform;
            var corners = new Vector3[4];
            rc.GetWorldCorners(corners);
            Vector2 c = (corners[0] + corners[2]) * 0.5f / scale;
            float near = Mathf.Clamp01(1f - Vector2.Distance(c, _pos) / 560f);
            RainWord.color = Color.Lerp(RainFar, RainNear, near * near);
            if (LightGlow)
            {
                LightWord.rectTransform.GetWorldCorners(corners);
                LightGlow.rectTransform.position = (corners[0] + corners[2]) * 0.5f;
                var g = LightGlow.color; g.a = 0.32f + Mathf.Sin(t * 1.4f) * 0.1f; LightGlow.color = g;
            }

            for (int i = 0; i < Items.Length; i++)
            {
                bool on = Current == Stage.Menu && i == _sel && _enabled[i];
                Items[i].color = !_enabled[i] ? Off : (on ? Lit : Dim);
            }
            if (PressHint && Current == Stage.Press) PressHint.alpha = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(t * 1.85f));
        }

        void ApplySafeArea()
        {
            var safe = Screen.safeArea;
            if (safe == _lastSafe || Screen.width == 0) return;
            _lastSafe = safe;
            SafeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            SafeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        }

        // ---------- New Game: the light leaves you ----------
        IEnumerator Leave()
        {
            Current = Stage.Starting;
            var sp = Cam.WorldToScreenPoint(HouseWindow);
            _goal = sp.z > 0f ? (Vector2)sp / Canvas.scaleFactor : CanvasSize() * 0.5f;
            StartCoroutine(FadeOut(MenuGroup, 0.9f));
            StartCoroutine(FadeOut(KeyHints, 0.6f));
            StartCoroutine(FadeOut(Logo, 1.6f, 0.4f));
            // The light shrinks as it flies into the window, then the night closes in.
            for (float a = 0f; a < 2.8f; a += Time.deltaTime)
            {
                _radiusScale = Mathf.Max(0.05f, 1f - a * 0.35f);
                FireflyGroup.alpha = a < 0.9f ? 1f : Mathf.Clamp01(1f - (a - 0.9f) / 1.6f);
                _night.SetFloat(BlackoutId, Mathf.Clamp01((a - 1.3f) / 1.8f));
                yield return null;
            }
            _night.SetFloat(BlackoutId, 1f);
            yield return FadeIn(LineGroup, 1.4f, 0f);
            yield return new WaitForSeconds(1.4f);
            yield return FadeOut(LineGroup, 0.8f);
            Current = Stage.Done;
            Lightning.Hold = false;
            if (Director) Director.Begin();
            Root.alpha = 0f;
            gameObject.SetActive(false);
        }

        static IEnumerator FadeIn(CanvasGroup g, float seconds, float delay)
        {
            if (!g) yield break;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            float start = g.alpha;
            for (float a = 0f; a < seconds; a += Time.deltaTime) { g.alpha = Mathf.Lerp(start, 1f, Mathf.SmoothStep(0f, 1f, a / seconds)); yield return null; }
            g.alpha = 1f;
        }

        static IEnumerator FadeOut(CanvasGroup g, float seconds, float delay = 0f)
        {
            if (!g) yield break;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            float start = g.alpha;
            for (float a = 0f; a < seconds; a += Time.deltaTime) { g.alpha = Mathf.Lerp(start, 0f, a / seconds); yield return null; }
            g.alpha = 0f;
        }
    }
}
