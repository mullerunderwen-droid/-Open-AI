using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GothicRunner.Core;

namespace GothicRunner.UI
{
    /// <summary>
    /// Smooth draggable virtual joystick + ergonomic right-hand action arc for mobile (F2-toggleable on PC).
    /// </summary>
    public class MobileTouchControlsUI : MonoBehaviour
    {
        private GameObject _controlsRoot;
        private bool _visible;

        public bool IsVisible => _visible;

        private void Awake()
        {
            BuildControls();
            _visible = Application.isMobilePlatform;
            if (_controlsRoot != null)
                _controlsRoot.SetActive(_visible);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2))
                SetVisible(!_visible);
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

            // Left thumb: Smooth Draggable Virtual Joystick (safe-area padded)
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

            // Dedicated quick drop-through button above joystick
            CreateTapButton(_controlsRoot.transform, "▼ 下落", new Vector2(0f, 0f), new Vector2(126f, 304f), new Vector2(116f, 64f),
                () => { VirtualInput.DownHeld = true; VirtualInput.DropPressed = true; },
                new Color(0.18f, 0.20f, 0.30f, 0.72f), 20);

            // Right thumb: Ergonomic Action Arc (safe-area 64px from right)
            CreateHoldButton(_controlsRoot.transform, "跳跃", new Vector2(1f, 0f), new Vector2(-194f, 52f), new Vector2(130f, 120f),
                () => VirtualInput.JumpPressed = true,
                () => VirtualInput.JumpReleased = true,
                new Color(0.18f, 0.36f, 0.60f, 0.78f), 26);

            CreateTapButton(_controlsRoot.transform, "轻斩", new Vector2(1f, 0f), new Vector2(-342f, 52f), new Vector2(130f, 120f),
                () => VirtualInput.LightAttackPressed = true,
                new Color(0.62f, 0.16f, 0.20f, 0.82f), 26);

            CreateTapButton(_controlsRoot.transform, "重劈", new Vector2(1f, 0f), new Vector2(-342f, 188f), new Vector2(112f, 92f),
                () => VirtualInput.HeavyAttackPressed = true,
                new Color(0.68f, 0.28f, 0.12f, 0.80f), 24);

            CreateTapButton(_controlsRoot.transform, "冲刺", new Vector2(1f, 0f), new Vector2(-194f, 188f), new Vector2(112f, 92f),
                () => VirtualInput.DashPressed = true,
                new Color(0.16f, 0.48f, 0.62f, 0.80f), 24);

            CreateTapButton(_controlsRoot.transform, "弹反", new Vector2(1f, 0f), new Vector2(-470f, 52f), new Vector2(106f, 90f),
                () => VirtualInput.ParryPressed = true,
                new Color(0.64f, 0.52f, 0.14f, 0.80f), 23);

            CreateTapButton(_controlsRoot.transform, "喝药", new Vector2(1f, 0f), new Vector2(-470f, 158f), new Vector2(106f, 82f),
                () => VirtualInput.PotionPressed = true,
                new Color(0.54f, 0.16f, 0.26f, 0.80f), 23);

            CreateTapButton(_controlsRoot.transform, "背包/加点", new Vector2(1f, 1f), new Vector2(-160f, -158f), new Vector2(136f, 52f),
                () => VirtualInput.InventoryPressed = true,
                new Color(0.18f, 0.16f, 0.26f, 0.86f), 20);
        }

        private static GameObject CreateBaseButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color bgColor, int fontSize)
        {
            var go = new GameObject($"Touch_{label}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = bgColor;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.22f);
            outline.effectDistance = new Vector2(2f, -2f);

            var txt = UiFontProvider.CreateText(go.transform, "Label", label, fontSize, Color.white, TextAnchor.MiddleCenter);
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
            return go;
        }

        private static void CreateHoldButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Action onDown, Action onUp, Color? color = null, int fontSize = 24)
        {
            var go = CreateBaseButton(parent, label, anchor, pos, size, color ?? new Color(0.14f, 0.14f, 0.22f, 0.72f), fontSize);
            var trigger = go.AddComponent<EventTrigger>();

            var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            downEntry.callback.AddListener(_ => onDown?.Invoke());
            trigger.triggers.Add(downEntry);

            var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            upEntry.callback.AddListener(_ => onUp?.Invoke());
            trigger.triggers.Add(upEntry);

            var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ => onUp?.Invoke());
            trigger.triggers.Add(exitEntry);
        }

        private static void CreateTapButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Action onDown, Color? color = null, int fontSize = 24)
        {
            var go = CreateBaseButton(parent, label, anchor, pos, size, color ?? new Color(0.14f, 0.14f, 0.22f, 0.72f), fontSize);
            var trigger = go.AddComponent<EventTrigger>();
            var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            downEntry.callback.AddListener(_ => onDown?.Invoke());
            trigger.triggers.Add(downEntry);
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
