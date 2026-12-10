using UnityEngine;
using UnityEngine.UI;

namespace GothicRunner.Core
{
    public class HitstopAndShakeManager : MonoBehaviour
    {
        private float _hitstopRemaining;
        private Font _popupFont;

        private void OnEnable()
        {
            GameEvents.OnHitstopRequested += TriggerHitstop;
            GameEvents.OnDamageDealt += SpawnDamagePopup;
        }

        private void OnDisable()
        {
            GameEvents.OnHitstopRequested -= TriggerHitstop;
            GameEvents.OnDamageDealt -= SpawnDamagePopup;
            if (_hitstopRemaining > 0f)
                Time.timeScale = 1f;
            _hitstopRemaining = 0f;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        public void TriggerHitstop(float duration)
        {
            if (duration <= 0f)
                return;
            _hitstopRemaining = Mathf.Max(_hitstopRemaining, duration);
            Time.timeScale = 0.03f;
        }

        private void Update()
        {
            if (_hitstopRemaining > 0f)
            {
                _hitstopRemaining -= Time.unscaledDeltaTime;
                if (_hitstopRemaining <= 0f)
                {
                    _hitstopRemaining = 0f;
                    Time.timeScale = 1f;
                }
            }
        }

        private void SpawnDamagePopup(DamageInfo info, GameObject target)
        {
            if (target == null)
                return;

            if (_popupFont == null)
            {
                _popupFont = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
                if (_popupFont == null && !Application.isMobilePlatform)
                    _popupFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Segoe UI", "Arial" }, 22);
                if (_popupFont == null)
                    _popupFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            var go = new GameObject("DmgPopup");
            go.transform.position = new Vector3(info.hitPoint.x, info.hitPoint.y + 0.7f, 0f);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = "Foreground";
            canvas.sortingOrder = 50;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(120f, 40f);
            rt.localScale = Vector3.one * 0.025f;

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.font = _popupFont;
            txt.fontSize = info.isCrit || info.isHeavy ? 28 : 22;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = info.isCrit ? $"{Mathf.RoundToInt(info.amount)}!" : Mathf.RoundToInt(info.amount).ToString();
            bool isPlayerTarget = target.CompareTag("Player");
            txt.color = isPlayerTarget
                ? new Color(1f, 0.28f, 0.28f, 1f)
                : (info.isCrit ? new Color(1f, 0.85f, 0.25f, 1f) : Color.white);

            var outline = txtGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            go.AddComponent<FloatingPopupBehaviour>();
        }
    }

    public class FloatingPopupBehaviour : MonoBehaviour
    {
        private float _age;
        private const float Lifetime = 0.65f;

        private void Update()
        {
            _age += Time.unscaledDeltaTime;
            transform.position += new Vector3(0f, 1.4f * Time.unscaledDeltaTime, 0f);
            if (_age >= Lifetime)
                Destroy(gameObject);
        }
    }
}
