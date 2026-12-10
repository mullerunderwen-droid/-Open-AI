using UnityEngine;
using UnityEngine.UI;

namespace GothicRunner.UI
{
    public static class UiFontProvider
    {
        private static Font _cached;

        public static Font GetFont(int size = 16)
        {
            if (_cached == null)
            {
                _cached = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
                if (_cached == null && !Application.isMobilePlatform)
                    _cached = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei", "SimHei", "Segoe UI", "Arial" }, size);
                if (_cached == null)
                    _cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return _cached;
        }

        public static Text CreateText(Transform parent, string name, string content, int fontSize, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = GetFont(fontSize);
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = anchor;
            txt.text = content;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            return txt;
        }
    }
}
