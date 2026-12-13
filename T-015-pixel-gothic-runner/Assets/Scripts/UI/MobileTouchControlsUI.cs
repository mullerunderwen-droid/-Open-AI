using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Combat;

namespace GothicRunner.UI
{
    /// <summary>
    /// Preserves the left-hand draggable virtual joystick untouched, while presenting
    /// 4 ergonomic circular Gothic medallions on the right (including Short-Tap Light / Long-Hold Heavy).
    /// </summary>
    public class MobileTouchControlsUI : MonoBehaviour
    {
        private GameObject _controlsRoot;
        private bool _visible;

        private Image _attackChargeRing;
        private Image _heavyCdOverlay;
        private Image _dashCooldownFill;
        private Image _parryCooldownFill;
        private PlayerMotor2D _motor;
        private PlayerCombat _combat;

        public bool IsVisible => _visible;

        private void Awake()
        {
            BuildControls();
            _visible = Application.isMobilePlatform;
            if (_controlsRoot != null)
                _controlsRoot.SetActive(_visible);
        }

        private void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _motor = p.GetComponent<PlayerMotor2D>();
                _combat = p.GetComponent<PlayerCombat>();
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2))
                SetVisible(!_visible);

            if (!_visible) return;

            if (_attackChargeRing != null)
            {
                float p = VirtualInput.AttackChargeProgress;
                _attackChargeRing.fillAmount = p;
                _attackChargeRing.color = p > 0.72f
                    ? new Color(1f, 0.90f, 0.30f, 1f)
                    : new Color(1f, 0.68f, 0.18f, p > 0.02f ? 0.92f : 0f);
            }

            if (_heavyCdOverlay != null && _combat != null)
                _heavyCdOverlay.fillAmount = _combat.HeavyCooldownRatio * 0.45f;

            if (_dashCooldownFill != null && _motor != null)
                _dashCooldownFill.fillAmount = _motor.DashCooldownRatio;

            if (_parryCooldownFill != null && _combat != null)
                _parryCooldownFill.fillAmount = _combat.ParryCooldownRatio;
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_controlsRoot != null)
                _controlsRoot.SetActive(_visible);
            if (!visible)
            {
                VirtualInput.HorizontalAxis = 0f;
                VirtualInput.DownHeld = false;
                VirtualInput.AttackPointerHeld = false;
                VirtualInput.AttackChargeProgress = 0f;
            }
        }

        private void BuildControls()
        {
            _controlsRoot = new GameObject("MobileTouchControls");
            _controlsRoot.transform.SetParent(transform, false);
            var rootRt = _controlsRoot.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Left thumb: Smooth Draggable Virtual Joystick (UNTOUCHED per user preference)
            var joyGo = new GameObject("VirtualJoystickZone");
            joyGo.transform.SetParent(_controlsRoot.transform, false);
            var jRt = joyGo.AddComponent<RectTransform>();
            jRt.anchorMin = new Vector2(0f, 0f);
            jRt.anchorMax = new Vector2(0f, 0f);
            jRt.pivot = new Vector2(0f, 0f);
            jRt.anchoredPosition = new Vector2(64f, 48f);
            jRt.sizeDelta = new Vector2(240f, 240f);
            joyGo.AddComponent<Image>().color = new Color(0.10f, 0.11f, 0.18f, 0.45f);

            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(joyGo.transform, false);
            var rRt = ringGo.AddComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 0.5f); rRt.anchorMax = new Vector2(0.5f, 0.5f);
            rRt.sizeDelta = new Vector2(180f, 180f);
            ringGo.AddComponent<Image>().color = new Color(0.22f, 0.24f, 0.36f, 0.38f);

            var knobGo = new GameObject("ThumbKnob");
            knobGo.transform.SetParent(joyGo.transform, false);
            var kRt = knobGo.AddComponent<RectTransform>();
            kRt.anchorMin = new Vector2(0.5f, 0.5f); kRt.anchorMax = new Vector2(0.5f, 0.5f);
            kRt.sizeDelta = new Vector2(82f, 82f);
            knobGo.AddComponent<Image>().color = new Color(0.52f, 0.62f, 0.85f, 0.78f);

            var joy = joyGo.AddComponent<VirtualJoystickPad>();
            joy.Configure(jRt, kRt, 85f);

            // Dedicated quick drop-through pill above joystick
            CreateGothicPill(_controlsRoot.transform, "▼ 下落", new Vector2(0f, 0f), new Vector2(126f, 304f), new Vector2(116f, 52f),
                () => { VirtualInput.DownHeld = true; VirtualInput.DropPressed = true; },
                () => { VirtualInput.DownHeld = false; },
                new Color(0.14f, 0.16f, 0.26f, 0.86f), 19);

            // Right thumb: 4 Ergonomic Circular Gothic Medallions
            // 1. Primary Attack Medallion (Short-Press = Light Combo, Long-Press = Heavy Cleave)
            var atkGo = CreateMedallion(_controlsRoot.transform, "攻击", "短按轻·长按重", new Vector2(-198f, 44f), 146f,
                new Color(0.52f, 0.12f, 0.18f, 0.90f), 28, 12,
                () => { VirtualInput.AttackPointerDown = true; VirtualInput.AttackPointerHeld = true; },
                () => { if (VirtualInput.AttackPointerHeld) { VirtualInput.AttackPointerHeld = false; VirtualInput.AttackPointerUp = true; } });
            _attackChargeRing = AddRadialRing(atkGo.transform, new Color(1f, 0.75f, 0.20f, 0f), false);
            _heavyCdOverlay = AddRadialRing(atkGo.transform, new Color(0.04f, 0.04f, 0.08f, 0.55f), true);

            // 2. Jump Medallion (full-height responsive jump)
            CreateMedallion(_controlsRoot.transform, "跳跃", "二段 · 蹬墙", new Vector2(-48f, 114f), 130f,
                new Color(0.14f, 0.30f, 0.54f, 0.90f), 26, 12,
                () => VirtualInput.JumpPressed = true,
                () => VirtualInput.JumpReleased = true);

            // 3. Dash Medallion
            var dashGo = CreateMedallion(_controlsRoot.transform, "冲刺", "闪避", new Vector2(-86f, 258f), 102f,
                new Color(0.12f, 0.42f, 0.56f, 0.88f), 21, 11,
                () => VirtualInput.DashPressed = true, null);
            _dashCooldownFill = AddRadialRing(dashGo.transform, new Color(0.04f, 0.04f, 0.08f, 0.72f), true);

            // 4. Parry Medallion
            var parryGo = CreateMedallion(_controlsRoot.transform, "弹反", "格挡", new Vector2(-356f, 48f), 102f,
                new Color(0.54f, 0.42f, 0.12f, 0.88f), 21, 11,
                () => VirtualInput.ParryPressed = true, null);
            _parryCooldownFill = AddRadialRing(parryGo.transform, new Color(0.04f, 0.04f, 0.08f, 0.72f), true);
        }

        private static GameObject CreateMedallion(Transform parent, string title, string subLabel, Vector2 pos, float diameter,
            Color tint, int titleSize, int subSize, Action onDown, Action onUp)
        {
            var go = new GameObject($"Touch_{title}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(diameter, diameter);

            var img = go.AddComponent<Image>();
            img.sprite = GothicUiTheme.GetMedallionSprite();
            img.color = tint;

            var txt = UiFontProvider.CreateText(go.transform, "Label", title, titleSize, Color.white, TextAnchor.MiddleCenter);
            txt.fontStyle = FontStyle.Bold;
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0.30f); tRt.anchorMax = new Vector2(1f, 0.90f);
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;

            if (!string.IsNullOrEmpty(subLabel))
            {
                var sub = UiFontProvider.CreateText(go.transform, "Sub", subLabel, subSize, new Color(1f, 0.88f, 0.56f, 0.95f), TextAnchor.MiddleCenter);
                var sRt = sub.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 0.12f); sRt.anchorMax = new Vector2(1f, 0.42f);
                sRt.offsetMin = Vector2.zero; sRt.offsetMax = Vector2.zero;
            }

            go.AddComponent<TouchActionButton>().Configure(onDown, onUp);
            return go;
        }

        private static Image AddRadialRing(Transform parent, Color color, bool isCooldownOverlay)
        {
            var ring = new GameObject("RadialRing");
            ring.transform.SetParent(parent, false);
            var rt = ring.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-4f, -4f); rt.offsetMax = new Vector2(4f, 4f);

            var img = ring.AddComponent<Image>();
            img.sprite = isCooldownOverlay ? GothicUiTheme.GetMedallionSprite() : GothicUiTheme.GetRadialRingSprite();
            img.color = color;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = !isCooldownOverlay;
            img.fillAmount = 0f;
            img.raycastTarget = false;
            return img;
        }

        private static void CreateGothicPill(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size,
            Action onDown, Action onUp, Color bgColor, int fontSize)
        {
            var go = new GameObject($"Touch_{label}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = GothicUiTheme.GetPanelSprite();
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            var txt = UiFontProvider.CreateText(go.transform, "Label", label, fontSize, Color.white, TextAnchor.MiddleCenter);
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;

            go.AddComponent<TouchActionButton>().Configure(onDown, onUp);
        }
    }

    public class TouchActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Action _onDown;
        private Action _onUp;
        private bool _isPressed;

        public void Configure(Action onDown, Action onUp)
        {
            _onDown = onDown;
            _onUp = onUp;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            _onDown?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isPressed) return;
            _isPressed = false;
            _onUp?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isPressed) return;
            _isPressed = false;
            _onUp?.Invoke();
        }
    }

    public class VirtualJoystickPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform _zone;
        private RectTransform _knob;
        private float _radius = 85f;
        private bool _downFlickTriggered;

        public void Configure(RectTransform zone, RectTransform knob, float radius)
        {
            _zone = zone;
            _knob = knob;
            _radius = radius;
        }

        public void OnPointerDown(PointerEventData eventData) => UpdateJoystick(eventData);
        public void OnDrag(PointerEventData eventData) => UpdateJoystick(eventData);

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
            VirtualInput.HorizontalAxis = 0f;
            VirtualInput.DownHeld = false;
            _downFlickTriggered = false;
        }

        private void UpdateJoystick(PointerEventData eventData)
        {
            if (_zone == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_zone, eventData.position, eventData.pressEventCamera, out Vector2 local))
                return;

            Vector2 center = _zone.rect.center;
            Vector2 delta = local - center;
            Vector2 clamped = Vector2.ClampMagnitude(delta, _radius);
            if (_knob != null) _knob.anchoredPosition = clamped;

            float nx = clamped.x / _radius;
            float ny = clamped.y / _radius;
            VirtualInput.HorizontalAxis = Mathf.Abs(nx) > 0.18f ? Mathf.Sign(nx) : 0f;

            bool pullingDown = ny < -0.58f;
            VirtualInput.DownHeld = pullingDown;
            if (pullingDown && !_downFlickTriggered)
            {
                _downFlickTriggered = true;
                VirtualInput.DropPressed = true;
            }
            else if (!pullingDown)
            {
                _downFlickTriggered = false;
            }
        }
    }
}
