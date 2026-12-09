using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GothicRunner.Core;

namespace GothicRunner.UI
{
    /// <summary>
    /// On-screen multi-touch controls for Android (auto-visible on mobile, F2-toggleable on PC).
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

            // Left thumb movement cluster
            CreateHoldButton(_controlsRoot.transform, "◀", new Vector2(0f, 0f), new Vector2(44f, 52f), new Vector2(105f, 105f),
                () => VirtualInput.HorizontalAxis = -1f,
                () => { if (VirtualInput.HorizontalAxis < 0f) VirtualInput.HorizontalAxis = 0f; });

            CreateHoldButton(_controlsRoot.transform, "▶", new Vector2(0f, 0f), new Vector2(168f, 52f), new Vector2(105f, 105f),
                () => VirtualInput.HorizontalAxis = 1f,
                () => { if (VirtualInput.HorizontalAxis > 0f) VirtualInput.HorizontalAxis = 0f; });

            CreateHoldButton(_controlsRoot.transform, "▼落", new Vector2(0f, 0f), new Vector2(106f, 170f), new Vector2(100f, 68f),
                () => { VirtualInput.DownHeld = true; VirtualInput.DropPressed = true; },
                () => VirtualInput.DownHeld = false);

            // Right thumb action cluster
            CreateHoldButton(_controlsRoot.transform, "跳跃", new Vector2(1f, 0f), new Vector2(-170f, 52f), new Vector2(115f, 100f),
                () => VirtualInput.JumpPressed = true,
                () => VirtualInput.JumpReleased = true,
                new Color(0.18f, 0.34f, 0.56f, 0.72f));

            CreateTapButton(_controlsRoot.transform, "轻斩", new Vector2(1f, 0f), new Vector2(-305f, 52f), new Vector2(110f, 100f),
                () => VirtualInput.LightAttackPressed = true,
                new Color(0.58f, 0.16f, 0.20f, 0.78f));

            CreateTapButton(_controlsRoot.transform, "重劈", new Vector2(1f, 0f), new Vector2(-305f, 168f), new Vector2(105f, 82f),
                () => VirtualInput.HeavyAttackPressed = true,
                new Color(0.65f, 0.28f, 0.12f, 0.78f));

            CreateTapButton(_controlsRoot.transform, "冲刺", new Vector2(1f, 0f), new Vector2(-170f, 168f), new Vector2(105f, 82f),
                () => VirtualInput.DashPressed = true,
                new Color(0.16f, 0.45f, 0.58f, 0.75f));

            CreateTapButton(_controlsRoot.transform, "弹反", new Vector2(1f, 0f), new Vector2(-430f, 52f), new Vector2(96f, 82f),
                () => VirtualInput.ParryPressed = true,
                new Color(0.62f, 0.50f, 0.14f, 0.78f));

            CreateTapButton(_controlsRoot.transform, "喝药", new Vector2(1f, 0f), new Vector2(-430f, 150f), new Vector2(96f, 72f),
                () => VirtualInput.PotionPressed = true,
                new Color(0.50f, 0.14f, 0.24f, 0.78f));

            CreateTapButton(_controlsRoot.transform, "背包", new Vector2(1f, 1f), new Vector2(-140f, -170f), new Vector2(110f, 44f),
                () => VirtualInput.InventoryPressed = true,
                new Color(0.16f, 0.14f, 0.22f, 0.80f));
        }

        private static GameObject CreateBaseButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color bgColor)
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

            var txt = UiFontProvider.CreateText(go.transform, "Label", label, 22, Color.white, TextAnchor.MiddleCenter);
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
            return go;
        }

        private static void CreateHoldButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Action onDown, Action onUp, Color? color = null)
        {
            var go = CreateBaseButton(parent, label, anchor, pos, size, color ?? new Color(0.14f, 0.14f, 0.22f, 0.68f));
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

        private static void CreateTapButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Action onDown, Color? color = null)
        {
            var go = CreateBaseButton(parent, label, anchor, pos, size, color ?? new Color(0.14f, 0.14f, 0.22f, 0.68f));
            var trigger = go.AddComponent<EventTrigger>();
            var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            downEntry.callback.AddListener(_ => onDown?.Invoke());
            trigger.triggers.Add(downEntry);
        }
    }
}
