using System;
using System.Collections.Generic;
using UnityEngine.Events;

namespace UnityEngine
{
    public enum HorizontalWrapMode { Wrap = 0, Overflow = 1 }
    public enum VerticalWrapMode { Truncate = 0, Overflow = 1 }

    public class Canvas : Behaviour
    {
        public RenderMode renderMode { get; set; } = RenderMode.ScreenSpaceOverlay;
        public Camera worldCamera { get; set; }
        public float scaleFactor { get; set; } = 1.0f;
        public float referencePixelsPerUnit { get; set; } = 100f;
        public int sortingOrder { get; set; } = 0;
        public bool isRootCanvas => transform.parent == null || transform.parent.GetComponentInParent<Canvas>() == null;
    }

    public class CanvasRenderer : Component
    {
        public void SetColor(Color color) { }
        public void Clear() { }
    }

    public class RectTransform : Transform
    {
        public enum Axis { Horizontal = 0, Vertical = 1 }
        public enum Edge { Left = 0, Right = 1, Top = 2, Bottom = 3 }

        public Vector2 anchorMin { get; set; } = new Vector2(0.5f, 0.5f);
        public Vector2 anchorMax { get; set; } = new Vector2(0.5f, 0.5f);
        public Vector2 anchoredPosition { get; set; } = Vector2.zero;
        public Vector3 anchoredPosition3D { get => new Vector3(anchoredPosition.x, anchoredPosition.y, 0f); set => anchoredPosition = new Vector2(value.x, value.y); }
        public Vector2 sizeDelta { get; set; } = new Vector2(100f, 100f);
        public Vector2 pivot { get; set; } = new Vector2(0.5f, 0.5f);
        public Vector2 offsetMin { get; set; } = Vector2.zero;
        public Vector2 offsetMax { get; set; } = Vector2.zero;

        public Rect rect => new Rect(-pivot.x * sizeDelta.x, -pivot.y * sizeDelta.y, sizeDelta.x, sizeDelta.y);

        public void SetSizeWithCurrentAnchors(Axis axis, float size)
        {
            Vector2 sd = sizeDelta;
            if (axis == Axis.Horizontal) sd.x = size;
            else sd.y = size;
            sizeDelta = sd;
        }

        public void SetInsetAndSizeFromParentEdge(Edge edge, float inset, float size)
        {
            SetSizeWithCurrentAnchors((edge == Edge.Left || edge == Edge.Right) ? Axis.Horizontal : Axis.Vertical, size);
        }
    }
}

namespace UnityEngine.EventSystems
{
    public class UIBehaviour : MonoBehaviour
    {
        public virtual bool IsActive() => isActiveAndEnabled;
    }

    public class EventSystem : UIBehaviour
    {
        private static EventSystem _current;
        public static EventSystem current
        {
            get
            {
                if (_current == null)
                {
                    var go = new GameObject("EventSystem");
                    _current = go.AddComponent<EventSystem>();
                }
                return _current;
            }
            set => _current = value;
        }

        public void SetSelectedGameObject(GameObject selected) { }
        public void RaycastAll(PointerEventData eventData, List<RaycastResult> raycastResults) { }
    }

    public class StandaloneInputModule : UIBehaviour { }

    public struct RaycastResult
    {
        public GameObject gameObject { get; set; }
        public int depth { get; set; }
    }

    public class PointerEventData
    {
        public Vector2 position { get; set; }
        public Vector2 delta { get; set; }
        public int clickCount { get; set; }
        public int pointerId { get; set; }
        public GameObject pointerPress { get; set; }
        public GameObject pointerEnter { get; set; }
    }

    public interface IPointerClickHandler
    {
        void OnPointerClick(PointerEventData eventData);
    }
}

namespace UnityEngine.UI
{
    using UnityEngine.EventSystems;

    public class CanvasScaler : UIBehaviour
    {
        public enum ScaleMode { ConstantPixelSize = 0, ScaleWithScreenSize = 1, ConstantPhysicalSize = 2 }
        public enum ScreenMatchMode { MatchWidthOrHeight = 0, Expand = 1, Shrink = 2 }

        public ScaleMode uiScaleMode { get; set; } = ScaleMode.ConstantPixelSize;
        public Vector2 referenceResolution { get; set; } = new Vector2(1920f, 1080f);
        public ScreenMatchMode screenMatchMode { get; set; } = ScreenMatchMode.MatchWidthOrHeight;
        public float matchWidthOrHeight { get; set; } = 0.5f;
    }

    public class GraphicRaycaster : UIBehaviour
    {
        public bool ignoreReversedGraphics { get; set; } = true;
    }

    public abstract class Graphic : UIBehaviour
    {
        public virtual Color color { get; set; } = Color.white;
        public virtual bool raycastTarget { get; set; } = true;
        public virtual Material material { get; set; }
        public CanvasRenderer canvasRenderer => GetComponent<CanvasRenderer>() ?? gameObject.AddComponent<CanvasRenderer>();
        public RectTransform rectTransform => transform as RectTransform;

        public virtual void SetVerticesDirty() { }
        public virtual void SetMaterialDirty() { }
    }

    public abstract class MaskableGraphic : Graphic { }

    public class Image : MaskableGraphic
    {
        public enum Type { Simple = 0, Sliced = 1, Tiled = 2, Filled = 3 }
        public enum FillMethod { Horizontal = 0, Vertical = 1, Radial90 = 2, Radial180 = 3, Radial360 = 4 }
        public enum OriginHorizontal { Left = 0, Right = 1 }
        public enum OriginVertical { Bottom = 0, Top = 1 }
        public enum Origin90 { BottomLeft = 0, TopLeft = 1, TopRight = 2, BottomRight = 3 }
        public enum Origin180 { Bottom = 0, Left = 1, Top = 2, Right = 3 }
        public enum Origin360 { Bottom = 0, Right = 1, Top = 2, Left = 3 }

        public Sprite sprite { get; set; }
        public Type type { get; set; } = Type.Simple;
        public FillMethod fillMethod { get; set; } = FillMethod.Horizontal;
        public float fillAmount { get; set; } = 1.0f;
        public int fillOrigin { get; set; } = 0;
        public bool preserveAspect { get; set; } = false;
    }

    public class RawImage : MaskableGraphic
    {
        public Texture texture { get; set; }
        public Rect uvRect { get; set; } = new Rect(0, 0, 1, 1);
    }

    public enum TextAnchor
    {
        UpperLeft = 0, UpperCenter = 1, UpperRight = 2,
        MiddleLeft = 3, MiddleCenter = 4, MiddleRight = 5,
        LowerLeft = 6, LowerCenter = 7, LowerRight = 8
    }

    public enum FontStyle { Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3 }

    public class Font : Object
    {
        public int fontSize { get; set; } = 14;
        public static Font CreateDynamicFontFromOSFont(string fontname, int size) => new Font { name = fontname, fontSize = size };
    }

    public class Text : MaskableGraphic
    {
        public string text { get; set; } = string.Empty;
        public Font font { get; set; }
        public int fontSize { get; set; } = 14;
        public float lineSpacing { get; set; } = 1.0f;
        public TextAnchor alignment { get; set; } = TextAnchor.UpperLeft;
        public FontStyle fontStyle { get; set; } = FontStyle.Normal;
        public HorizontalWrapMode horizontalOverflow { get; set; } = HorizontalWrapMode.Wrap;
        public VerticalWrapMode verticalOverflow { get; set; } = VerticalWrapMode.Truncate;
        public bool resizeTextForBestFit { get; set; } = false;
        public int resizeTextMinSize { get; set; } = 10;
        public int resizeTextMaxSize { get; set; } = 40;
        public bool supportRichText { get; set; } = true;
    }

    [Serializable]
    public struct ColorBlock : IEquatable<ColorBlock>
    {
        public Color normalColor { get; set; }
        public Color highlightedColor { get; set; }
        public Color pressedColor { get; set; }
        public Color selectedColor { get; set; }
        public Color disabledColor { get; set; }
        public float colorMultiplier { get; set; }
        public float fadeDuration { get; set; }

        public static ColorBlock defaultColorBlock => new ColorBlock
        {
            normalColor = Color.white,
            highlightedColor = new Color(0.96f, 0.96f, 0.96f, 1f),
            pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f),
            selectedColor = new Color(0.96f, 0.96f, 0.96f, 1f),
            disabledColor = new Color(0.78f, 0.78f, 0.78f, 0.5f),
            colorMultiplier = 1f,
            fadeDuration = 0.1f
        };

        public bool Equals(ColorBlock other) => normalColor == other.normalColor && highlightedColor == other.highlightedColor;
        public override bool Equals(object obj) => obj is ColorBlock cb && Equals(cb);
        public override int GetHashCode() => normalColor.GetHashCode();
    }

    public class Selectable : UIBehaviour
    {
        public bool interactable { get; set; } = true;
        public Image image => targetGraphic as Image;
        public Graphic targetGraphic { get; set; }
        public ColorBlock colors { get; set; } = ColorBlock.defaultColorBlock;
    }

    public class Button : Selectable, IPointerClickHandler
    {
        public class ButtonClickedEvent : UnityEvent { }
        public ButtonClickedEvent onClick { get; set; } = new ButtonClickedEvent();

        public virtual void OnPointerClick(PointerEventData eventData)
        {
            if (interactable) onClick?.Invoke();
        }
    }

    public class Toggle : Selectable
    {
        public class ToggleEvent : UnityEvent<bool> { }
        public bool isOn { get; set; }
        public ToggleEvent onValueChanged { get; set; } = new ToggleEvent();
        public Graphic graphic { get; set; }
    }

    public class Slider : Selectable
    {
        public class SliderEvent : UnityEvent<float> { }
        public float minValue { get; set; } = 0f;
        public float maxValue { get; set; } = 1f;
        public float value { get; set; } = 0f;
        public bool wholeNumbers { get; set; } = false;
        public SliderEvent onValueChanged { get; set; } = new SliderEvent();
    }

    public class ScrollRect : UIBehaviour
    {
        public RectTransform content { get; set; }
        public RectTransform viewport { get; set; }
        public bool horizontal { get; set; } = true;
        public bool vertical { get; set; } = true;
        public Vector2 normalizedPosition { get; set; } = Vector2.zero;
        public float horizontalNormalizedPosition { get; set; } = 0f;
        public float verticalNormalizedPosition { get; set; } = 0f;
    }

    public class BaseMeshEffect : UIBehaviour { }

    public class Shadow : BaseMeshEffect
    {
        public Color effectColor { get; set; } = new Color(0f, 0f, 0f, 0.5f);
        public Vector2 effectDistance { get; set; } = new Vector2(1f, -1f);
        public bool useGraphicAlpha { get; set; } = true;
    }

    public class Outline : Shadow { }

    public abstract class LayoutGroup : UIBehaviour
    {
        public RectOffset padding { get; set; } = new RectOffset();
        public TextAnchor childAlignment { get; set; } = TextAnchor.UpperLeft;
    }

    public class RectOffset
    {
        public int left { get; set; }
        public int right { get; set; }
        public int top { get; set; }
        public int bottom { get; set; }

        public RectOffset() { }
        public RectOffset(int left, int right, int top, int bottom)
        {
            this.left = left; this.right = right; this.top = top; this.bottom = bottom;
        }
    }

    public class HorizontalLayoutGroup : LayoutGroup
    {
        public float spacing { get; set; } = 0f;
        public bool childForceExpandWidth { get; set; } = true;
        public bool childForceExpandHeight { get; set; } = true;
        public bool childControlWidth { get; set; } = false;
        public bool childControlHeight { get; set; } = false;
    }

    public class VerticalLayoutGroup : LayoutGroup
    {
        public float spacing { get; set; } = 0f;
        public bool childForceExpandWidth { get; set; } = true;
        public bool childForceExpandHeight { get; set; } = true;
        public bool childControlWidth { get; set; } = false;
        public bool childControlHeight { get; set; } = false;
    }

    public class GridLayoutGroup : LayoutGroup
    {
        public enum Corner { UpperLeft = 0, UpperRight = 1, LowerLeft = 2, LowerRight = 3 }
        public enum Axis { Horizontal = 0, Vertical = 1 }
        public enum Constraint { Flexible = 0, FixedColumnCount = 1, FixedRowCount = 2 }

        public Vector2 cellSize { get; set; } = new Vector2(100f, 100f);
        public Vector2 spacing { get; set; } = Vector2.zero;
        public Corner startCorner { get; set; } = Corner.UpperLeft;
        public Axis startAxis { get; set; } = Axis.Horizontal;
        public Constraint constraint { get; set; } = Constraint.Flexible;
        public int constraintCount { get; set; } = 2;
    }

    public class ContentSizeFitter : UIBehaviour
    {
        public enum FitMode { Unconstrained = 0, MinSize = 1, PreferredSize = 2 }
        public FitMode horizontalFit { get; set; } = FitMode.Unconstrained;
        public FitMode verticalFit { get; set; } = FitMode.Unconstrained;
    }

    public class LayoutElement : UIBehaviour
    {
        public bool ignoreLayout { get; set; } = false;
        public float minWidth { get; set; } = -1f;
        public float minHeight { get; set; } = -1f;
        public float preferredWidth { get; set; } = -1f;
        public float preferredHeight { get; set; } = -1f;
        public float flexibleWidth { get; set; } = -1f;
        public float flexibleHeight { get; set; } = -1f;
    }

    public class Mask : UIBehaviour
    {
        public bool showMaskGraphic { get; set; } = true;
    }

    public class RectMask2D : UIBehaviour { }
}
