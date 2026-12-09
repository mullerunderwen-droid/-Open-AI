using UnityEngine;
using UnityEngine.UI;
using GothicRunner.Core;

namespace GothicRunner.UI
{
    /// <summary>
    /// World-space floating damage numbers subscribed to GameEvents.OnDamageDealt.
    /// </summary>
    public class FloatingDamagePopup : MonoBehaviour
    {
        private float _timer = 0.65f;
        private Text _txt;

        private void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = "Foreground";
            canvas.sortingOrder = 30;
            var rt = GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(140f, 44f);
            rt.localScale = Vector3.one * 0.022f;
        }

        public static void EnsureListenerOn(GameObject host)
        {
            if (host != null && host.GetComponent<DamagePopupSpawner>() == null)
                host.AddComponent<DamagePopupSpawner>();
        }

        public void Init(float amount, bool isCrit, bool isPlayerTarget)
        {
            int val = Mathf.Max(1, Mathf.RoundToInt(amount));
            string label = isPlayerTarget ? $"-{val}" : (isCrit ? $"暴击 -{val}!" : $"-{val}");
            Color c = isPlayerTarget
                ? new Color(1f, 0.30f, 0.30f, 1f)
                : (isCrit ? new Color(1f, 0.86f, 0.24f, 1f) : Color.white);
            _txt = UiFontProvider.CreateText(transform, "Txt", label, isCrit ? 30 : 24, c, TextAnchor.MiddleCenter);
            _txt.fontStyle = FontStyle.Bold;
            var tRt = _txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
        }

        private void Update()
        {
            transform.position += Vector3.up * (Time.deltaTime * 1.45f);
            _timer -= Time.deltaTime;
            if (_txt != null)
            {
                var col = _txt.color;
                col.a = Mathf.Clamp01(_timer / 0.35f);
                _txt.color = col;
            }
            if (_timer <= 0f)
                Destroy(gameObject);
        }
    }

    public class DamagePopupSpawner : MonoBehaviour
    {
        private void OnEnable() => GameEvents.OnDamageDealt += HandleDamage;
        private void OnDisable() => GameEvents.OnDamageDealt -= HandleDamage;

        private static void HandleDamage(DamageInfo info, GameObject target)
        {
            if (target == null) return;
            var go = new GameObject("DmgPopup");
            Vector3 pos = info.hitPoint.sqrMagnitude > 0.01f
                ? (Vector3)info.hitPoint + new Vector3(Random.Range(-0.25f, 0.25f), 0.55f, 0f)
                : target.transform.position + new Vector3(Random.Range(-0.25f, 0.25f), 1.6f, 0f);
            go.transform.position = pos;
            var pop = go.AddComponent<FloatingDamagePopup>();
            pop.Init(info.amount, info.isCrit, target.CompareTag("Player"));
        }
    }
}
