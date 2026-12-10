using UnityEngine;

namespace GothicRunner.UI
{
    /// <summary>
    /// Procedural crisp Gothic UI sprites (circular medallions, radial charge/CD rings,
    /// 9-sliced obsidian+gold panels, and unobstructed health-bar frames) cached across scenes.
    /// </summary>
    public static class GothicUiTheme
    {
        private static Sprite _medallionSprite;
        private static Sprite _radialRingSprite;
        private static Sprite _panelSprite;
        private static Sprite _barFrameSprite;
        private static Sprite _solidWhiteSprite;

        public static Sprite GetSolidWhiteSprite()
        {
            if (_solidWhiteSprite != null) return _solidWhiteSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var cols = new Color[16];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _solidWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            return _solidWhiteSprite;
        }

        public static Sprite GetMedallionSprite()
        {
            if (_medallionSprite != null) return _medallionSprite;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float center = (size - 1) * 0.5f;
            float outerR = 61f;
            float rimInner = 54.5f;
            float bevelOuter = 52f;
            float bevelInner = 49.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);

                    if (d > outerR + 1.5f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float aa = Mathf.Clamp01(outerR + 1.0f - d);
                    float ny = (y - center) / outerR;

                    // Base dark metallic core with subtle vertical dome sheen (tints cleanly via Image.color)
                    float shade = Mathf.Lerp(0.72f, 1.0f, (ny + 1f) * 0.5f);
                    Color c = new Color(shade, shade, shade, 0.90f * aa);

                    // Outer burnished gold/iron ring
                    if (d >= rimInner)
                    {
                        float rimSheen = Mathf.Lerp(0.65f, 1.0f, (ny + 1f) * 0.5f);
                        c = new Color(0.92f * rimSheen, 0.78f * rimSheen, 0.46f * rimSheen, 0.98f * aa);
                    }
                    // Inner dark groove + subtle bevel
                    else if (d >= bevelOuter)
                    {
                        c = new Color(0.10f, 0.08f, 0.12f, 0.95f);
                    }
                    else if (d >= bevelInner)
                    {
                        c = new Color(0.82f, 0.72f, 0.48f, 0.55f);
                    }

                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            _medallionSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _medallionSprite;
        }

        public static Sprite GetRadialRingSprite()
        {
            if (_radialRingSprite != null) return _radialRingSprite;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float center = (size - 1) * 0.5f;
            float rMin = 53f;
            float rMax = 62f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alphaOuter = Mathf.Clamp01(rMax + 1f - d);
                    float alphaInner = Mathf.Clamp01(d - (rMin - 1f));
                    float a = Mathf.Min(alphaOuter, alphaInner);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            tex.Apply();
            _radialRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _radialRingSprite;
        }

        public static Sprite GetPanelSprite()
        {
            if (_panelSprite != null) return _panelSprite;

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color goldOuter = new Color(0.76f, 0.60f, 0.30f, 0.96f);
            Color darkTrim = new Color(0.06f, 0.05f, 0.09f, 0.96f);
            Color goldInner = new Color(0.45f, 0.36f, 0.22f, 0.65f);
            Color fill = new Color(1f, 1f, 1f, 0.94f); // white interior so Image.color tints cleanly

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                    if (edge == 0 || edge == 1)
                        tex.SetPixel(x, y, goldOuter);
                    else if (edge == 2)
                        tex.SetPixel(x, y, darkTrim);
                    else if (edge == 3)
                        tex.SetPixel(x, y, goldInner);
                    else
                        tex.SetPixel(x, y, fill);
                }
            }

            tex.Apply();
            _panelSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(6, 6, 6, 6));
            return _panelSprite;
        }

        public static Sprite GetBarFrameSprite()
        {
            if (_barFrameSprite != null) return _barFrameSprite;

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color goldRim = new Color(0.86f, 0.70f, 0.36f, 1f);
            Color shadowRim = new Color(0.08f, 0.05f, 0.09f, 0.95f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                    if (edge == 0 || edge == 1)
                        tex.SetPixel(x, y, goldRim);
                    else if (edge == 2)
                        tex.SetPixel(x, y, shadowRim);
                    else
                        tex.SetPixel(x, y, Color.clear); // completely transparent center so HP fill is 100% unobstructed!
                }
            }

            tex.Apply();
            _barFrameSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
            return _barFrameSprite;
        }
    }
}
