using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Nomonhan.UI
{
    /// <summary>
    /// Programmatic uGUI builder and styling utility.
    /// Eliminates all prefab/YAML dependencies by building crisp, historical-styled UI at runtime.
    /// </summary>
    public static class UiBuilder
    {
        private static Font s_cachedFont;
        private static Sprite s_whiteSprite;

        // Historical 1939 WWII Tactical Theme Color Palette
        public static readonly Color ColorDarkBg = new Color(0.06f, 0.07f, 0.06f, 0.84f);
        public static readonly Color ColorPanelBg = new Color(0.09f, 0.11f, 0.09f, 0.78f);
        public static readonly Color ColorCardBg = new Color(0.13f, 0.15f, 0.13f, 0.84f);
        public static readonly Color ColorCardHover = new Color(0.20f, 0.23f, 0.19f, 0.92f);

        // Faction Colors
        public static readonly Color ColorIjaGold = new Color(0.84f, 0.68f, 0.28f, 0.95f);
        public static readonly Color ColorIjaRed = new Color(0.76f, 0.24f, 0.20f, 0.95f);
        public static readonly Color ColorIjaMuted = new Color(0.55f, 0.45f, 0.26f, 0.92f);

        public static readonly Color ColorUssrRed = new Color(0.78f, 0.22f, 0.20f, 0.95f);
        public static readonly Color ColorUssrGold = new Color(0.88f, 0.76f, 0.30f, 0.95f);
        public static readonly Color ColorUssrCyan = new Color(0.32f, 0.68f, 0.78f, 0.95f);

        // Neutral / HUD Colors
        public static readonly Color ColorNeutral = new Color(0.62f, 0.61f, 0.56f, 0.92f);
        public static readonly Color ColorTextWhite = new Color(0.93f, 0.91f, 0.84f, 1f);
        public static readonly Color ColorTextMuted = new Color(0.66f, 0.65f, 0.58f, 0.95f);
        public static readonly Color ColorHealthGreen = new Color(0.36f, 0.58f, 0.34f, 0.95f);
        public static readonly Color ColorHealthLow = new Color(0.78f, 0.24f, 0.20f, 0.95f);
        public static readonly Color ColorSuppressionDark = new Color(0.04f, 0.04f, 0.03f, 0.88f);
        public static readonly Color ColorAccentGold = new Color(0.86f, 0.72f, 0.32f, 1f);
        public static readonly Color ColorWarningOrange = new Color(0.86f, 0.54f, 0.20f, 1f);
        public static readonly Color ColorDamageRed = new Color(0.82f, 0.20f, 0.18f, 1f);
        public static readonly Color ColorTacticalBorder = new Color(0.76f, 0.68f, 0.46f, 0.28f);

        /// <summary>
        /// Safely retrieves a built-in or fallback font suitable for Unity 6 uGUI Text.
        /// Uses LegacyRuntime.ttf with Arial / OS fallbacks.
        /// </summary>
        public static Font GetDefaultFont()
        {
            if (s_cachedFont != null)
            {
                return s_cachedFont;
            }

            try
            {
                s_cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch
            {
                s_cachedFont = null;
            }

            if (s_cachedFont == null)
            {
                try
                {
                    s_cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch
                {
                    s_cachedFont = null;
                }
            }

            if (s_cachedFont == null)
            {
                try
                {
                    s_cachedFont = Font.CreateDynamicFontFromOSFont("Arial", 14);
                }
                catch
                {
                    s_cachedFont = null;
                }
            }

            return s_cachedFont;
        }

        /// <summary>
        /// Retrieves a cached 1x1 white sprite for drawing solid tinted panels.
        /// </summary>
        public static Sprite GetWhiteSprite()
        {
            if (s_whiteSprite != null)
            {
                return s_whiteSprite;
            }

            Texture2D tex = Texture2D.whiteTexture;
            if (tex == null)
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white);
                tex.SetPixel(1, 0, Color.white);
                tex.SetPixel(0, 1, Color.white);
                tex.SetPixel(1, 1, Color.white);
                tex.Apply();
            }

            s_whiteSprite = Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f);

            return s_whiteSprite;
        }

        /// <summary>
        /// Creates a root uGUI Canvas configured with ScreenSpaceOverlay and CanvasScaler.
        /// </summary>
        public static Canvas CreateScreenCanvas(string name, int sortingOrder)
        {
            GameObject canvasGo = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
        }

        /// <summary>
        /// Creates a UI panel RectTransform with a solid tinted background image.
        /// </summary>
        public static RectTransform CreatePanel(
            Transform parent,
            string name,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = go.GetComponent<Image>();
            img.sprite = GetWhiteSprite();
            img.color = color;
            img.raycastTarget = true;

            if (color.a >= 0.45f)
            {
                Outline border = go.AddComponent<Outline>();
                border.effectColor = ColorTacticalBorder;
                border.effectDistance = new Vector2(1f, -1f);
            }

            return rt;
        }

        /// <summary>
        /// Creates a text component with standardized styling.
        /// </summary>
        public static Text CreateText(
            Transform parent,
            string name,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Text txt = go.GetComponent<Text>();
            txt.font = GetDefaultFont();
            txt.text = content ?? string.Empty;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            return txt;
        }

        /// <summary>
        /// Creates an interactive uGUI Button with styled label and color block.
        /// </summary>
        public static Button CreateButton(
            Transform parent,
            string name,
            string labelText,
            int fontSize,
            Color normalColor,
            Color textColor,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            UnityAction onClick = null)
        {
            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = GetWhiteSprite();
            img.color = normalColor;
            img.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = normalColor * 1.25f;
            colors.pressedColor = normalColor * 0.80f;
            colors.disabledColor = new Color(normalColor.r * 0.4f, normalColor.g * 0.4f, normalColor.b * 0.4f, 0.5f);
            colors.colorMultiplier = 1f;
            btn.colors = colors;

            if (onClick != null)
            {
                btn.onClick.AddListener(onClick);
            }

            CreateText(
                btnGo.transform,
                "Label",
                labelText,
                fontSize,
                textColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            return btn;
        }

        /// <summary>
        /// Creates a UI Image element.
        /// </summary>
        public static Image CreateImage(
            Transform parent,
            string name,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Sprite sprite = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite != null ? sprite : GetWhiteSprite();
            img.color = color;
            img.raycastTarget = false;

            return img;
        }

        /// <summary>
        /// Creates a UI RawImage element for displaying procedural or loaded textures.
        /// </summary>
        public static RawImage CreateRawImage(
            Transform parent,
            string name,
            Texture texture,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            RawImage raw = go.GetComponent<RawImage>();
            raw.texture = texture;
            raw.color = Color.white;
            raw.raycastTarget = false;

            return raw;
        }

        /// <summary>
        /// Creates a horizontal progress bar with background and fill image.
        /// </summary>
        public static RectTransform CreateProgressBar(
            Transform parent,
            string name,
            Color bgColor,
            Color fillColor,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            out Image fillImage)
        {
            RectTransform bgRt = CreatePanel(parent, name, bgColor, anchorMin, anchorMax, offsetMin, offsetMax);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(bgRt, false);

            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            fillImage = fillGo.GetComponent<Image>();
            fillImage.sprite = GetWhiteSprite();
            fillImage.color = fillColor;
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 1f;
            fillImage.raycastTarget = false;

            return bgRt;
        }

        /// <summary>
        /// Attaches and configures a VerticalLayoutGroup.
        /// </summary>
        public static VerticalLayoutGroup AddVerticalLayout(
            GameObject go,
            float spacing,
            RectOffset padding = null,
            TextAnchor childAlignment = TextAnchor.UpperLeft,
            bool childControlWidth = true,
            bool childControlHeight = false,
            bool childForceExpandWidth = true,
            bool childForceExpandHeight = false)
        {
            VerticalLayoutGroup vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = padding != null ? padding : new RectOffset(8, 8, 8, 8);
            vlg.childAlignment = childAlignment;
            vlg.childControlWidth = childControlWidth;
            vlg.childControlHeight = childControlHeight;
            vlg.childForceExpandWidth = childForceExpandWidth;
            vlg.childForceExpandHeight = childForceExpandHeight;
            return vlg;
        }

        /// <summary>
        /// Attaches and configures a HorizontalLayoutGroup.
        /// </summary>
        public static HorizontalLayoutGroup AddHorizontalLayout(
            GameObject go,
            float spacing,
            RectOffset padding = null,
            TextAnchor childAlignment = TextAnchor.MiddleLeft,
            bool childControlWidth = false,
            bool childControlHeight = true,
            bool childForceExpandWidth = false,
            bool childForceExpandHeight = true)
        {
            HorizontalLayoutGroup hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.padding = padding != null ? padding : new RectOffset(8, 8, 8, 8);
            hlg.childAlignment = childAlignment;
            hlg.childControlWidth = childControlWidth;
            hlg.childControlHeight = childControlHeight;
            hlg.childForceExpandWidth = childForceExpandWidth;
            hlg.childForceExpandHeight = childForceExpandHeight;
            return hlg;
        }
    }
}
