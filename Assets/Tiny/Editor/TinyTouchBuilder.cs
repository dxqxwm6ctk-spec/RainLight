using UnityEngine;
using UnityEngine.UI;
using L = Tiny.EditorTools.TinyLevelBuilder;
using S = Tiny.EditorTools.TinyTitleBuilder;

namespace Tiny.EditorTools
{
    /// <summary>
    /// The on-screen phone controls for a level: two arrows bottom-left, a jump button
    /// bottom-right, in the title screen's style (thin pale rings with a soft dark fill,
    /// amber when pressed). Sized for thumbs on a 1920×1080 reference, scaled to any screen.
    /// </summary>
    public static class TinyTouchBuilder
    {
        public static Tiny.TouchControls Build(bool depthMode = false)
        {
            var canvasGo = new GameObject("TouchControls", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;                        // above the level; it hides itself while the game fades
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            var group = canvasGo.GetComponent<CanvasGroup>();
            group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;

            var safe = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(canvasGo.transform, false);
            L.Stretch(safe);

            var ring = S.Sprite("touch_ring", 256, d =>
            {
                float edge = Mathf.Clamp01(1f - Mathf.Abs(d - 0.93f) / 0.035f);      // thin bright ring
                float fill = d < 0.93f ? 0.16f : 0f;                                   // soft dark disc inside
                return Color.Lerp(new Color(0.03f, 0.04f, 0.06f, fill), new Color(1f, 1f, 1f, 1f), edge);
            });
            // A chevron pointing right: distance to two strokes.
            var chevron = S.Sprite("touch_chevron", 128, (x, y) =>
            {
                Vector2 p = new Vector2(x, y), a = new Vector2(0.36f, 0.78f), b = new Vector2(0.64f, 0.5f), c = new Vector2(0.36f, 0.22f);
                float dist = Mathf.Min(Seg(p, a, b), Seg(p, b, c));
                float alpha = Mathf.Clamp01((0.055f - dist) / 0.02f);
                return new Color(1f, 1f, 1f, alpha);
            });

            var tc = canvasGo.AddComponent<Tiny.TouchControls>();
            tc.Group = group;
            tc.SafeArea = safe;

            if (depthMode)
            {
                tc.Left = Button("Left", safe, ring, chevron, new Vector2(0, 0), new Vector2(205, 225), 148f, 180f, out tc.LeftRing);
                tc.Right = Button("Right", safe, ring, chevron, new Vector2(0, 0), new Vector2(465, 225), 148f, 0f, out tc.RightRing);
                tc.Up = Button("Up", safe, ring, chevron, new Vector2(0, 0), new Vector2(335, 345), 148f, 90f, out tc.UpRing);
                tc.Down = Button("Down", safe, ring, chevron, new Vector2(0, 0), new Vector2(335, 105), 148f, -90f, out tc.DownRing);
            }
            else
            {
                tc.Left = Button("Left", safe, ring, chevron, new Vector2(0, 0), new Vector2(230, 200), 190f, 180f, out tc.LeftRing);
                tc.Right = Button("Right", safe, ring, chevron, new Vector2(0, 0), new Vector2(470, 200), 190f, 0f, out tc.RightRing);
            }
            var grabIcon = S.Sprite("touch_grab", 128, (x, y) =>
            {
                // Two parallel vertical grip bars (clean minimalist Grab/Pull icon).
                float bar1 = Mathf.Max(Mathf.Abs(x - 0.37f) - 0.055f, Mathf.Abs(y - 0.5f) - 0.22f);
                float bar2 = Mathf.Max(Mathf.Abs(x - 0.63f) - 0.055f, Mathf.Abs(y - 0.5f) - 0.22f);
                float alpha = Mathf.Clamp01((-Mathf.Min(bar1, bar2)) / 0.025f);
                return new Color(1f, 1f, 1f, alpha);
            });
            tc.Grab = Button("Grab", safe, ring, grabIcon, new Vector2(1, 0), new Vector2(-470, 195), 165f, 0f, out tc.GrabRing);
            tc.Jump = Button("Jump", safe, ring, chevron, new Vector2(1, 0), new Vector2(-240, 220), 220f, 90f, out tc.JumpRing);
            return tc;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        static RectTransform Button(string name, RectTransform parent, Sprite ring, Sprite icon, Vector2 anchor, Vector2 pos, float size, float iconAngle, out Image ringImage)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            ringImage = go.GetComponent<Image>();
            ringImage.sprite = ring;
            ringImage.color = new Color(0.93f, 0.94f, 0.96f, 0.32f);
            ringImage.raycastTarget = false;

            var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            ic.transform.SetParent(go.transform, false);
            var irt = ic.GetComponent<RectTransform>();
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(size * 0.5f, size * 0.5f);
            irt.localRotation = Quaternion.Euler(0f, 0f, iconAngle);
            var img = ic.GetComponent<Image>();
            img.sprite = icon;
            img.color = new Color(0.93f, 0.94f, 0.96f, 0.6f);
            img.raycastTarget = false;
            return rt;
        }
    }
}
