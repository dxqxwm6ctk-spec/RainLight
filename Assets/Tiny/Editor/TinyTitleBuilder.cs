using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using L = Tiny.EditorTools.TinyLevelBuilder;

namespace Tiny.EditorTools
{
    /// <summary>
    /// Builds the Rainlight title screen into the farm intro scene: a night overlay with a
    /// hole of warm light (the firefly), the Rainlight wordmark, the menu and its hints. The
    /// intro waits behind it on its first wide shot until New Game is chosen.
    /// Layout follows the design (1920×1080 reference, scaled to any screen, inside the safe area).
    /// </summary>
    public static class TinyTitleBuilder
    {
        const string FontDir = "Assets/Tiny/Fonts";
        const string UiArt = "Assets/Tiny/Art/UI";

        static readonly Color Ink = new Color(0.933f, 0.941f, 0.957f);
        static readonly Color Ember = new Color(0.937f, 0.722f, 0.4f);
        static readonly Color Muted = new Color(0.718f, 0.698f, 0.659f);
        static readonly Color Faint = new Color(0.525f, 0.545f, 0.588f);

        public static Tiny.TitleScreen Build(Camera cam, Tiny.IntroDirector director, Vector3 houseWindow)
        {
            var playfair = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/PlayfairDisplay-Black.ttf");
            var cormorant = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/CormorantGaramond-LightItalic.ttf");
            var jost = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/Jost-Regular.ttf");
            var jostMedium = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/Jost-Medium.ttf") ?? jost;

            var canvasGo = new GameObject("TitleScreen", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;                         // over the intro's fade
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;                   // phones are wider: keep the height, add width
            var root = canvasGo.GetComponent<CanvasGroup>();
            root.blocksRaycasts = false; root.interactable = false;

            // Night with the hole of light.
            var night = Img("Night", canvasGo.transform, null, Color.white);
            L.Stretch(night.rectTransform);
            night.material = NightMaterial();

            // Everything readable sits inside the safe area (notches, rounded corners).
            var safe = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(canvasGo.transform, false);
            L.Stretch(safe);

            // Glow behind "light" (drawn before the wordmark so it sits behind it).
            var glow = Img("LightGlow", safe, Sprite("glow", 256, d => new Color(1f, 0.72f, 0.4f, Mathf.Pow(1f - d, 2.2f) * 0.9f)), new Color(1f, 1f, 1f, 0.35f));
            glow.rectTransform.sizeDelta = new Vector2(560, 300);

            // ---- logo ----
            var logo = Group("Logo", safe, new Vector2(0, 1), new Vector2(150, -300), new Vector2(1200, 220));
            var wordmark = new GameObject("Wordmark", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            wordmark.SetParent(logo.transform, false);
            wordmark.anchorMin = wordmark.anchorMax = wordmark.pivot = new Vector2(0, 1);
            wordmark.anchoredPosition = Vector2.zero;
            var hl = wordmark.GetComponent<HorizontalLayoutGroup>();
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false; hl.spacing = 2;
            var fit = wordmark.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize; fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var rain = Txt("Rain", wordmark, playfair, 160, Ink, TextAnchor.LowerLeft, "Rain");
            var light = Txt("light", wordmark, playfair, 160, Ember, TextAnchor.LowerLeft, "light");
            var tagline = Txt("Tagline", logo.transform, cormorant, 32, Muted, TextAnchor.UpperLeft, "One small light against the storm.");
            Place(tagline.rectTransform, new Vector2(0, 1), new Vector2(10, -176), new Vector2(1000, 50));

            // ---- menu ----
            var menu = Group("Menu", safe, new Vector2(0, 1), new Vector2(190, -600), new Vector2(700, 260));
            var items = new Text[4];
            string[] labels = { "Continue", "New Game", "Settings", "Quit" };
            for (int i = 0; i < 4; i++)
            {
                items[i] = Txt(labels[i], menu.transform, jost, 24, Faint, TextAnchor.MiddleLeft, Tiny.TitleScreen.Spaced(labels[i]));
                items[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(items[i].rectTransform, new Vector2(0, 1), new Vector2(0, -i * 62), new Vector2(420, 58));
            }

            // ---- "press any key" ----
            var press = Group("PressHint", safe, new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(900, 40));
            var pressText = Txt("Text", press.transform, jost, 18, new Color(0.66f, 0.64f, 0.61f), TextAnchor.MiddleCenter, Tiny.TitleScreen.Spaced("Press any key"));
            L.Stretch(pressText.rectTransform);
            press.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0);

            // ---- footer ----
            var studio = Txt("Studio", safe, jost, 14, Faint, TextAnchor.LowerLeft, Tiny.TitleScreen.Spaced("Alhasan Studio") + "   ·   V 0 . 1");
            Place(studio.rectTransform, new Vector2(0, 0), new Vector2(150, 60), new Vector2(700, 30));
            studio.rectTransform.pivot = new Vector2(0, 0);
            var hints = Group("KeyHints", safe, new Vector2(1, 0), new Vector2(-150, 60), new Vector2(900, 30));
            hints.GetComponent<RectTransform>().pivot = new Vector2(1, 0);
            var hintText = Txt("Text", hints.transform, jost, 14, Faint, TextAnchor.LowerRight,
                               Tiny.TitleScreen.Spaced("Up / Down") + "   " + Tiny.TitleScreen.Spaced("guide the light") + "          " + Tiny.TitleScreen.Spaced("Enter") + "   " + Tiny.TitleScreen.Spaced("follow it"));
            L.Stretch(hintText.rectTransform);

            // ---- the firefly ----
            var flyGroup = new GameObject("FireflyGroup", typeof(RectTransform), typeof(CanvasGroup));
            flyGroup.transform.SetParent(canvasGo.transform, false);
            L.Stretch(flyGroup.GetComponent<RectTransform>());
            var fly = Img("Firefly", flyGroup.transform, Sprite("firefly", 128, d =>
            {
                // Hot white core, amber halo.
                float core = Mathf.Clamp01(1f - d / 0.09f);
                float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 3.2f);
                var c = Color.Lerp(new Color(1f, 0.74f, 0.4f), new Color(1f, 0.96f, 0.86f), core);
                return new Color(c.r, c.g, c.b, Mathf.Clamp01(core + halo * 0.85f));
            }), Color.white);
            fly.rectTransform.anchorMin = fly.rectTransform.anchorMax = Vector2.zero;
            fly.rectTransform.sizeDelta = new Vector2(130, 130);

            // ---- "A storm is coming…" ----
            var line = Group("Line", canvasGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 80));
            var lineText = Txt("Text", line.transform, cormorant, 38, Muted, TextAnchor.MiddleCenter, "A storm is coming…");
            L.Stretch(lineText.rectTransform);

            // ---- logic ----
            var title = canvasGo.AddComponent<Tiny.TitleScreen>();
            title.Director = director;
            title.Cam = cam;
            title.HouseWindow = houseWindow;
            title.Canvas = canvas;
            title.Root = root;
            title.SafeArea = safe;
            title.Night = night;
            title.Firefly = fly.rectTransform;
            title.FireflyGroup = flyGroup.GetComponent<CanvasGroup>();
            title.RainWord = rain;
            title.LightWord = light;
            title.LightGlow = glow;
            title.Logo = logo;
            title.MenuGroup = menu;
            title.Items = items;
            title.PressHint = press;
            title.PressText = pressText;
            title.KeyHints = hints;
            title.LineGroup = line;

            // Strikes from three sides of the opening shot: right, centre (behind the farm), near/below.
            var t = cam.transform;
            var fwd = t.forward; fwd.y = 0f; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd);
            Vector3 Ground(float ahead, float side) { var p = t.position + fwd * ahead + right * side; p.y = 0f; return p; }
            title.StrikePoints = new[] { Ground(115f, 75f), Ground(165f, 4f), Ground(42f, -16f) };
            return title;
        }

        // ================= helpers =================

        static Material NightMaterial()
        {
            const string path = "Assets/Tiny/Materials/TitleNight.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Tiny/UI/LightHole");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            EditorUtility.SetDirty(m);
            return m;
        }

        // A radial sprite (d = 0 at the centre, 1 at the edge).
        internal static Sprite Sprite(string name, int size, System.Func<float, Color> shade) => Sprite(name, size, (x, y) => { float dx = x * 2f - 1f, dy = y * 2f - 1f; return shade(Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy))); });

        // A sprite generated once and kept as a PNG; shade gets the pixel position in 0..1.
        internal static Sprite Sprite(string name, int size, System.Func<float, float, Color> shade)
        {
            if (!AssetDatabase.IsValidFolder(UiArt)) { if (!AssetDatabase.IsValidFolder("Assets/Tiny/Art")) AssetDatabase.CreateFolder("Assets/Tiny", "Art"); AssetDatabase.CreateFolder("Assets/Tiny/Art", "UI"); }
            string path = $"{UiArt}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    tex.SetPixel(x, y, shade((x + 0.5f) / size, (y + 0.5f) / size));
                }
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;   // this project defaults to Multiple (sheets): no sprite without this
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning($"[Tiny] title: no sprite in {path}");
            return sprite;
        }

        static Image Img(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Text Txt(string name, Transform parent, Font font, int size, Color color, TextAnchor align, string text)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static CanvasGroup Group(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            Place(rt, anchor, pos, size);
            var g = go.GetComponent<CanvasGroup>();
            g.blocksRaycasts = false; g.interactable = false;
            return g;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
