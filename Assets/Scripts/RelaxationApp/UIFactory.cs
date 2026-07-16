using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MiraiRelaxation
{
    /// <summary>Helpers to build the whole UI from code (no prefabs, no scenes).</summary>
    public static class UIFactory
    {
        // OS fonts with Japanese glyph coverage, tried in order per platform.
        static readonly string[] JapaneseFontCandidates =
        {
            "Hiragino Sans",              // macOS
            "Hiragino Kaku Gothic ProN",  // macOS
            "Yu Gothic UI",               // Windows
            "Yu Gothic",                  // Windows
            "Meiryo",                     // Windows
            "MS Gothic",                  // Windows
            "Noto Sans CJK JP",           // Android / Quest
            "Noto Sans JP",
            "Droid Sans Japanese",
            "Droid Sans Fallback"
        };

        static Font font;
        public static Font DefaultFont
        {
            get
            {
                if (font != null) return font;

                // Optional override: drop any Japanese-capable .ttf into
                // Assets/Resources/ named "AppFont" and it takes priority.
                font = Resources.Load<Font>("AppFont");
                if (font != null) return font;

                var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
                foreach (var name in JapaneseFontCandidates)
                {
                    if (!installed.Contains(name)) continue;
                    font = Font.CreateDynamicFontFromOSFont(name, 40);
                    if (font != null) return font;
                }

                // Latin-only fallback (Japanese would show as boxes).
                Debug.LogWarning("[UIFactory] No Japanese-capable OS font found; using built-in font.");
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static Canvas CreateOverlayCanvas(string name)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static Canvas CreateWorldCanvas(string name, Transform parent,
            Vector3 localPos, Vector2 sizePixels, float scale)
        {
            var go = new GameObject(name, typeof(Canvas));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = canvas.transform as RectTransform;
            rt.sizeDelta = sizePixels;
            rt.localPosition = localPos;
            rt.localScale = Vector3.one * scale;
            return canvas;
        }

        public static RectTransform Panel(RectTransform parent,
            float xMin, float yMin, float xMax, float yMax, Color color, float padding = 0f)
        {
            var go = new GameObject("Panel", typeof(Image));
            var rt = go.transform as RectTransform;
            rt.SetParent(parent, false);
            SetAnchors(rt, xMin, yMin, xMax, yMax, padding);
            go.GetComponent<Image>().color = color;
            return rt;
        }

        public static Text Label(RectTransform parent,
            float xMin, float yMin, float xMax, float yMax,
            string text, int size, Color color, TextAnchor align, bool bold = false, float padding = 0f)
        {
            var go = new GameObject("Label", typeof(Text));
            var rt = go.transform as RectTransform;
            rt.SetParent(parent, false);
            SetAnchors(rt, xMin, yMin, xMax, yMax, padding);
            var t = go.GetComponent<Text>();
            t.font = DefaultFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static RawImage Raw(RectTransform parent,
            float xMin, float yMin, float xMax, float yMax, float padding = 0f)
        {
            var go = new GameObject("RawImage", typeof(RawImage));
            var rt = go.transform as RectTransform;
            rt.SetParent(parent, false);
            SetAnchors(rt, xMin, yMin, xMax, yMax, padding);
            return go.GetComponent<RawImage>();
        }

        public static Image Bar(RectTransform parent,
            float xMin, float yMin, float xMax, float yMax, Color color, float padding = 0f)
        {
            var go = new GameObject("Bar", typeof(Image));
            var rt = go.transform as RectTransform;
            rt.SetParent(parent, false);
            SetAnchors(rt, xMin, yMin, xMax, yMax, padding);
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        public static WaveformGraphic Waveform(RectTransform parent,
            float xMin, float yMin, float xMax, float yMax, Color color, float padding = 0f)
        {
            var go = new GameObject("Waveform", typeof(WaveformGraphic));
            var rt = go.transform as RectTransform;
            rt.SetParent(parent, false);
            SetAnchors(rt, xMin, yMin, xMax, yMax, padding);
            var w = go.GetComponent<WaveformGraphic>();
            w.color = color;
            return w;
        }

        static Sprite circleSprite;
        /// <summary>Small anti-aliased white circle (for dots / rounded indicators).</summary>
        public static Sprite CircleSprite
        {
            get
            {
                if (circleSprite != null) return circleSprite;
                const int S = 32;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
                float c = (S - 1) * 0.5f;
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                        float a = Mathf.Clamp01(c - d + 0.5f);
                        px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply(false);
                circleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
                return circleSprite;
            }
        }

        public static Image Dot(RectTransform parent,
            float xMin, float yMin, float xMax, float yMax, Color color)
        {
            var img = Bar(parent, xMin, yMin, xMax, yMax, color);
            img.sprite = CircleSprite;
            img.preserveAspect = true;
            return img;
        }

        public static void SetAnchors(RectTransform rt,
            float xMin, float yMin, float xMax, float yMax, float padding = 0f)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }
    }
}
