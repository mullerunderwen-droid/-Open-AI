using System;
using UnityEngine;
using UnityEngine.UI;
using Nomonhan.Core;

namespace Nomonhan.UI
{
    /// <summary>
    /// Master in-game tactical combat HUD view.
    /// Handles top strategic score/sector/timer bar, bottom-left health/suppression/squad orders,
    /// bottom-right ballistics/shells/reloading, center stadia optical sight & vehicle/aircraft overlays,
    /// and dynamic armor hit feedback toasts.
    /// </summary>
    public sealed class CombatHudView : MonoBehaviour
    {
        private IBattleHudBridge _bridge;

        // Top Strategic Bar
        private Text _ijaTicketText;
        private Image _ijaTicketBar;
        private Text _ussrTicketText;
        private Image _ussrTicketBar;
        private Text _timerText;
        private Image _sectorFordFill;
        private Text _sectorFordText;
        private Image _sectorBainFill;
        private Text _sectorBainText;
        private Image _sectorDunesFill;
        private Text _sectorDunesText;

        // Bottom-Left Status & Squad
        private Text _aimCrosshair;
        private Text _objectiveText;
        private Text _healthText;
        private Image _healthFill;
        private Image _suppressionVignette;
        private GameObject _pinnedDownAlert;
        private Text _squadCountText;
        private Text _squadRosterText;
        private Text _consumablesText;
        private Text _orderFollowText;
        private Text _orderAttackText;
        private Text _orderHoldText;
        private Image _orderFollowBg;
        private Image _orderAttackBg;
        private Image _orderHoldBg;

        // Bottom-Right Weapon & Ballistics
        private Text _unitNameText;
        private Text _weaponNameText;
        private RectTransform _shellBadgePanel;
        private Text _shellBadgeText;
        private Image _shellBadgeBg;
        private Text _ammoCounterText;
        private GameObject _reloadBarRoot;
        private Image _reloadFill;
        private Text _reloadText;
        private GameObject _indirectPanel;
        private Text _indirectInfoText;

        // Center / Gunner / Vehicle / Aircraft Overlay
        private GameObject _stadiaReticleRoot;
        private GameObject _vehicleOverlayRoot;
        private Text _turretAngleText;
        private Text _seatF1Text;
        private Text _seatF2Text;
        private Text _seatF3Text;
        private Image _seatF1Bg;
        private Image _seatF2Bg;
        private Image _seatF3Bg;
        private GameObject _engineDamageBadge;
        private GameObject _mobilityDamageBadge;
        private GameObject _turretDamageBadge;

        // Aircraft overlay
        private GameObject _aircraftOverlayRoot;
        private Text _airspeedText;
        private Text _altitudeText;
        private Text _aircraftBombsText;

        // Armor Hit Toast
        private RectTransform _hitToastPanel;
        private Text _hitToastText;
        private float _toastTimer;
        private const float ToastDurationSec = 2.5f;

        // Top-Right Live Tactical Minimap
        private RawImage _minimapRawImage;
        private RectTransform _minimapMarkerRoot;
        private readonly System.Collections.Generic.Dictionary<string, Image> _miniSectorDots = new System.Collections.Generic.Dictionary<string, Image>();
        private readonly System.Collections.Generic.Dictionary<int, RectTransform> _miniUnitDots = new System.Collections.Generic.Dictionary<int, RectTransform>();
        private readonly System.Collections.Generic.Dictionary<int, Image> _miniUnitImages = new System.Collections.Generic.Dictionary<int, Image>();
        private readonly System.Collections.Generic.List<int> _miniStaleIds = new System.Collections.Generic.List<int>(32);

        // Overhead 3D-to-2D Enemy & Friendly Tactical Markers
        private sealed class OverheadWidget
        {
            public RectTransform Root;
            public Text Label;
            public Image HpBg;
            public Image HpFill;
        }
        private RectTransform _overheadLayer;
        private readonly System.Collections.Generic.List<OverheadWidget> _overheadPool = new System.Collections.Generic.List<OverheadWidget>(28);

        // Crosshair Hitmarker & Killfeed
        private Text _hitmarkerText;
        private float _hitmarkerTimer;
        private Text _killfeedText;
        private readonly System.Collections.Generic.List<string> _killfeedLines = new System.Collections.Generic.List<string>(6);
        private float _killfeedClearTimer;

        // First-entry onboarding hint, stage banner & damage indicator
        private GameObject _onboardingPanel;
        private float _onboardingTimer = 14f;
        private GameObject _stageBannerPanel;
        private Text _stageBannerText;
        private float _stageBannerTimer;
        private Image _damageFlashImage;
        private float _damageFlashTimer;
        private float _lastObservedHealth = -1f;
        private int _lastObservedUnitId = -1;

        public static CombatHudView Create(Transform parent, IBattleHudBridge bridge)
        {
            GameObject rootGo = new GameObject("CombatHudView", typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);

            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            CombatHudView view = rootGo.AddComponent<CombatHudView>();
            view._bridge = bridge;
            view.BuildUi(rootRt);
            return view;
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }

        public void SetMinimapTexture(Texture2D mapTex)
        {
            if (_minimapRawImage != null && mapTex != null)
            {
                _minimapRawImage.texture = mapTex;
                _minimapRawImage.color = new Color(0.92f, 0.90f, 0.84f, 0.92f);
            }
        }

        public void NotifyArmorHit(string message, bool penetrated, bool ricochet)
        {
            if (_hitToastPanel == null || _hitToastText == null)
            {
                return;
            }

            _hitToastPanel.gameObject.SetActive(true);
            _toastTimer = ToastDurationSec;

            if (ricochet)
            {
                _hitToastText.color = UiBuilder.ColorWarningOrange;
                _hitToastText.text = string.Format("▲ 跳弹 / RICOCHET!\n{0}", message ?? string.Empty);
            }
            else if (penetrated)
            {
                _hitToastText.color = UiBuilder.ColorHealthGreen;
                _hitToastText.text = string.Format("★ 击穿敌装甲 / PENETRATED!\n{0}", message ?? string.Empty);
            }
            else
            {
                _hitToastText.color = UiBuilder.ColorDamageRed;
                _hitToastText.text = string.Format("✕ 未击穿 / NON-PENETRATION\n{0}", message ?? string.Empty);
            }
        }

        public void NotifyPlayerHit(bool isKill, string targetName)
        {
            if (_hitmarkerText == null) return;
            _hitmarkerText.gameObject.SetActive(true);
            _hitmarkerTimer = isKill ? 0.48f : 0.22f;
            if (isKill)
            {
                _hitmarkerText.color = new Color(1.0f, 0.20f, 0.16f, 1.0f);
                _hitmarkerText.fontSize = 34;
                _hitmarkerText.text = "✕";
            }
            else
            {
                _hitmarkerText.color = new Color(1.0f, 0.96f, 0.85f, 0.96f);
                _hitmarkerText.fontSize = 26;
                _hitmarkerText.text = "✕";
            }
        }

        public void NotifyKillFeed(string message, FactionId killerFaction)
        {
            if (string.IsNullOrEmpty(message) || _killfeedText == null) return;
            string prefix = killerFaction == FactionId.IJA ? "【关东军】" : (killerFaction == FactionId.USSR ? "【红军】" : "【战报】");
            _killfeedLines.Insert(0, prefix + message);
            if (_killfeedLines.Count > 4)
            {
                _killfeedLines.RemoveAt(_killfeedLines.Count - 1);
            }
            _killfeedText.text = string.Join("\n", _killfeedLines);
            _killfeedClearTimer = 6.5f;
        }

        public void Refresh(HudPlayerTelemetry telemetry)
        {
            if (_bridge == null)
            {
                return;
            }

            UpdateObjective(telemetry);
            // Update hit toast, hitmarker & killfeed timers
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f && _hitToastPanel != null)
                {
                    _hitToastPanel.gameObject.SetActive(false);
                }
            }

            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
                if (_hitmarkerTimer <= 0f && _hitmarkerText != null)
                {
                    _hitmarkerText.gameObject.SetActive(false);
                }
            }

            if (_killfeedClearTimer > 0f)
            {
                _killfeedClearTimer -= Time.deltaTime;
                if (_killfeedClearTimer <= 0f && _killfeedText != null)
                {
                    _killfeedLines.Clear();
                    _killfeedText.text = string.Empty;
                }
            }

            // Refresh Top Bar, Minimap & Overhead Markers
            UpdateTopBar();
            UpdateMinimap();
            UpdateOverheadMarkers();
            UpdateOnboardingAndFeedback(telemetry);

            if (telemetry == null || !telemetry.HasAlivePlayerUnit)
            {
                // Player dead or invalid; hide local combat reticles
                if (_stadiaReticleRoot != null) _stadiaReticleRoot.SetActive(false);
                if (_vehicleOverlayRoot != null) _vehicleOverlayRoot.SetActive(false);
                if (_aircraftOverlayRoot != null) _aircraftOverlayRoot.SetActive(false);
                return;
            }

            // Refresh Bottom-Left
            UpdateBottomLeft(telemetry);

            // Refresh Bottom-Right
            UpdateBottomRight(telemetry);

            // Refresh Center Overlays
            UpdateCenterOverlays(telemetry);
        }

        private void UpdateObjective(HudPlayerTelemetry telemetry)
        {
            if (_objectiveText == null || _bridge.Director == null) return;
            var markers = _bridge.GetFriendlyMapMarkers();
            Vec3 player = default(Vec3); bool found = false;
            foreach (var marker in markers) if (marker.IsPlayer) { player = marker.WorldPos; found = true; break; }
            if (!found) { _objectiveText.text = "在地图选择友军部署点 · M 战术地图"; return; }

            CaptureSectorState best = null;
            if (_bridge.Director.IsProgressiveMode && _bridge.Director.ActiveStageSector != null)
            {
                best = _bridge.Director.ActiveStageSector;
            }
            else
            {
                float bestDist = float.MaxValue;
                foreach (var sector in _bridge.Director.Sectors)
                {
                    if (sector.Owner == telemetry.Faction) continue;
                    float sdx = sector.Center.X - player.X, sdz = sector.Center.Z - player.Z;
                    float sd = Mathf.Sqrt(sdx * sdx + sdz * sdz);
                    if (sd < bestDist) { bestDist = sd; best = sector; }
                }
            }

            if (best == null) { _objectiveText.text = "守住已占据点，阻止敌军反攻 · M 查看战线"; return; }
            float x = best.Center.X - player.X, z = best.Center.Z - player.Z;
            float distance = Mathf.Sqrt(x * x + z * z);
            string direction = (Mathf.Abs(x) > Mathf.Abs(z)) ? (x > 0f ? "东 →" : "西 ←") : (z > 0f ? "北 ↑" : "南 ↓");
            string name = !string.IsNullOrEmpty(best.DisplayName) ? best.DisplayName : best.SectorId;
            if (_bridge.Director.IsProgressiveMode)
            {
                _objectiveText.text = string.Format(
                    "{0}：{1} · {2:0} m · {3}\n{4}  |  M 战术地图",
                    _bridge.Director.ActiveStageTitle,
                    name,
                    distance,
                    direction,
                    _bridge.Director.ActiveStageCondition);
            }
            else
            {
                _objectiveText.text = string.Format("进攻：{0} · {1:0} m · {2}\nM 查看地图与部署点", name, distance, direction);
            }
        }

        private void BuildUi(RectTransform root)
        {
            _objectiveText = UiBuilder.CreateText(root, "CurrentObjective", "", 19, UiBuilder.ColorAccentGold, TextAnchor.MiddleCenter,
                new Vector2(0.22f, 0.80f), new Vector2(0.78f, 0.87f), Vector2.zero, Vector2.zero);
            BuildOverheadMarkersLayer(root);
            BuildSuppressionVignette(root);
            BuildTopStrategicBar(root);
            BuildTopRightMinimap(root);
            BuildKillfeedAndHitmarker(root);
            BuildBottomLeftStatus(root);
            BuildBottomRightWeapon(root);
            BuildCenterOverlays(root);
            _aimCrosshair = UiBuilder.CreateText(root, "DirectFireCrosshair", "+", 24, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -14f), new Vector2(14f, 14f));
            Outline aimOutline = _aimCrosshair.gameObject.AddComponent<Outline>();
            aimOutline.effectColor = Color.black; aimOutline.effectDistance = new Vector2(1.5f, -1.5f);
            BuildHitToast(root);
            BuildOnboardingAndFeedbackUi(root);
        }

        private void BuildOverheadMarkersLayer(RectTransform root)
        {
            GameObject layerGo = new GameObject("OverheadMarkersLayer", typeof(RectTransform));
            layerGo.transform.SetParent(root, false);
            _overheadLayer = layerGo.GetComponent<RectTransform>();
            _overheadLayer.anchorMin = Vector2.zero;
            _overheadLayer.anchorMax = Vector2.one;
            _overheadLayer.offsetMin = Vector2.zero;
            _overheadLayer.offsetMax = Vector2.zero;
        }

        private void BuildKillfeedAndHitmarker(RectTransform root)
        {
            _hitmarkerText = UiBuilder.CreateText(
                root,
                "CrosshairHitmarker",
                "✕",
                28,
                Color.white,
                TextAnchor.MiddleCenter,
                new Vector2(0.47f, 0.46f),
                new Vector2(0.53f, 0.54f),
                Vector2.zero,
                Vector2.zero);
            _hitmarkerText.raycastTarget = false;
            _hitmarkerText.gameObject.SetActive(false);

            _killfeedText = UiBuilder.CreateText(
                root,
                "KillfeedText",
                string.Empty,
                13,
                new Color(0.96f, 0.94f, 0.86f, 0.94f),
                TextAnchor.UpperRight,
                new Vector2(0.68f, 0.50f),
                new Vector2(0.985f, 0.72f),
                Vector2.zero,
                Vector2.zero);
            _killfeedText.raycastTarget = false;
        }

        private void UpdateOverheadMarkers()
        {
            if (_overheadLayer == null || _bridge == null) return;

            var list = _bridge.GetOverheadMarkers();
            int rawCount = list != null ? list.Count : 0;
            int count = Mathf.Min(rawCount, 8);

            while (_overheadPool.Count < count)
            {
                GameObject go = new GameObject("OH_" + _overheadPool.Count, typeof(RectTransform));
                go.transform.SetParent(_overheadLayer, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(110f, 30f);
                rt.anchoredPosition = Vector2.zero;

                Text lbl = UiBuilder.CreateText(
                    rt,
                    "Tag",
                    "▼",
                    12,
                    Color.white,
                    TextAnchor.MiddleCenter,
                    new Vector2(0f, 0.25f),
                    new Vector2(1f, 1f),
                    Vector2.zero,
                    Vector2.zero);
                lbl.raycastTarget = false;

                Image hpFill;
                RectTransform barRt = UiBuilder.CreateProgressBar(
                    rt,
                    "Hp",
                    new Color(0.08f, 0.08f, 0.08f, 0.75f),
                    UiBuilder.ColorDamageRed,
                    new Vector2(0.24f, 0.04f),
                    new Vector2(0.76f, 0.20f),
                    Vector2.zero,
                    Vector2.zero,
                    out hpFill);
                Image hpBg = barRt.GetComponent<Image>();
                hpBg.raycastTarget = false;
                hpFill.raycastTarget = false;

                _overheadPool.Add(new OverheadWidget { Root = rt, Label = lbl, HpBg = hpBg, HpFill = hpFill });
            }

            for (int i = 0; i < _overheadPool.Count; i++)
            {
                OverheadWidget w = _overheadPool[i];
                if (i >= count)
                {
                    if (w.Root.gameObject.activeSelf) w.Root.gameObject.SetActive(false);
                    continue;
                }

                HudOverheadMarker m = list[i];
                if (!w.Root.gameObject.activeSelf) w.Root.gameObject.SetActive(true);
                w.Root.anchorMin = new Vector2(m.ViewportX, m.ViewportY);
                w.Root.anchorMax = new Vector2(m.ViewportX, m.ViewportY);

                if (m.IsFriendly)
                {
                    w.Label.color = m.IsSameSquad ? UiBuilder.ColorHealthGreen : UiBuilder.ColorUssrCyan;
                    string sym = m.IsSameSquad ? "◆" : "●";
                    w.Label.text = m.DistanceMeters > 70f && !m.IsSameSquad
                        ? sym
                        : string.Format("{0} {1} {2:F0}m", sym, m.ShortTag, m.DistanceMeters);
                    w.HpBg.gameObject.SetActive(false);
                }
                else
                {
                    w.Label.color = new Color(0.98f, 0.30f, 0.24f, 0.98f);
                    w.Label.text = string.Format("▼ {0} {1:F0}m", m.ShortTag, m.DistanceMeters);
                    w.HpBg.gameObject.SetActive(true);
                    w.HpFill.color = new Color(0.94f, 0.22f, 0.18f, 0.95f);
                    w.HpFill.fillAmount = Mathf.Clamp01(m.Health01);
                }
            }
        }

        private void BuildTopRightMinimap(RectTransform root)
        {
            RectTransform frame = UiBuilder.CreatePanel(
                root,
                "TopRightMinimap",
                UiBuilder.ColorPanelBg,
                new Vector2(0.855f, 0.745f),
                new Vector2(0.985f, 0.985f),
                Vector2.zero,
                Vector2.zero);
            frame.GetComponent<Image>().raycastTarget = false;

            _minimapRawImage = UiBuilder.CreateRawImage(
                frame,
                "MinimapTex",
                null,
                new Vector2(0.04f, 0.14f),
                new Vector2(0.96f, 0.96f),
                Vector2.zero,
                Vector2.zero);
            _minimapRawImage.color = new Color(0.28f, 0.30f, 0.25f, 0.92f);
            _minimapRawImage.raycastTarget = false;

            GameObject markersGo = new GameObject("MiniMarkers", typeof(RectTransform));
            markersGo.transform.SetParent(_minimapRawImage.transform, false);
            _minimapMarkerRoot = markersGo.GetComponent<RectTransform>();
            _minimapMarkerRoot.anchorMin = Vector2.zero;
            _minimapMarkerRoot.anchorMax = Vector2.one;
            _minimapMarkerRoot.offsetMin = Vector2.zero;
            _minimapMarkerRoot.offsetMax = Vector2.zero;

            Text cap = UiBuilder.CreateText(
                frame,
                "MinimapCaption",
                "诺门罕战区 [M] 部署/切单位",
                11,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleCenter,
                new Vector2(0.02f, 0.01f),
                new Vector2(0.98f, 0.13f),
                Vector2.zero,
                Vector2.zero);
            cap.raycastTarget = false;
        }

        private void UpdateMinimap()
        {
            if (_minimapMarkerRoot == null || _bridge == null)
            {
                return;
            }

            if (_bridge.Director != null)
            {
                foreach (var sec in _bridge.Director.Sectors)
                {
                    Color sc = sec.Owner == FactionId.IJA
                        ? UiBuilder.ColorIjaGold
                        : (sec.Owner == FactionId.USSR ? UiBuilder.ColorUssrRed : UiBuilder.ColorNeutral);
                    sc.a = 0.72f;

                    Image secImg;
                    if (!_miniSectorDots.TryGetValue(sec.SectorId, out secImg) || secImg == null)
                    {
                        float nx = Mathf.Clamp01(sec.Center.X / 1200f);
                        float ny = Mathf.Clamp01(sec.Center.Z / 1200f);
                        GameObject sGo = new GameObject("MiniSec_" + sec.SectorId, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        sGo.transform.SetParent(_minimapMarkerRoot, false);
                        RectTransform srt = sGo.GetComponent<RectTransform>();
                        srt.anchorMin = new Vector2(nx, ny);
                        srt.anchorMax = new Vector2(nx, ny);
                        srt.sizeDelta = new Vector2(12f, 12f);
                        srt.anchoredPosition = Vector2.zero;
                        secImg = sGo.GetComponent<Image>();
                        secImg.sprite = UiBuilder.GetWhiteSprite();
                        secImg.raycastTarget = false;
                        _miniSectorDots[sec.SectorId] = secImg;
                    }
                    secImg.color = sc;
                }
            }

            var markers = _bridge.GetFriendlyMapMarkers();
            var enemies = _bridge.GetEnemySpottedMapMarkers();
            var alive = new System.Collections.Generic.HashSet<int>();
            if (markers != null)
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    var m = markers[i];
                    alive.Add(m.UnitId);
                    float nx = Mathf.Clamp01(m.WorldPos.X / 1200f);
                    float ny = Mathf.Clamp01(m.WorldPos.Z / 1200f);
                    float sz = m.IsPlayer ? 7f : 4.5f;
                    Color dc = m.IsPlayer
                        ? UiBuilder.ColorAccentGold
                        : (m.IsSameSquad ? UiBuilder.ColorHealthGreen : UiBuilder.ColorUssrCyan);

                    UpsertMinimapDot(m.UnitId, nx, ny, sz, dc);
                }
            }
            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    alive.Add(e.UnitId);
                    float nx = Mathf.Clamp01(e.WorldPos.X / 1200f);
                    float ny = Mathf.Clamp01(e.WorldPos.Z / 1200f);
                    float sz = e.Category == UnitCategory.InfantrySquad ? 4.0f : 6.0f;
                    UpsertMinimapDot(e.UnitId, nx, ny, sz, new Color(0.95f, 0.22f, 0.18f, 0.92f));
                }
            }

            _miniStaleIds.Clear();
            foreach (var kv in _miniUnitDots)
            {
                if (!alive.Contains(kv.Key)) _miniStaleIds.Add(kv.Key);
            }
            for (int i = 0; i < _miniStaleIds.Count; i++)
            {
                int id = _miniStaleIds[i];
                if (_miniUnitDots[id] != null) Destroy(_miniUnitDots[id].gameObject);
                _miniUnitDots.Remove(id);
                _miniUnitImages.Remove(id);
            }
        }

        private void UpsertMinimapDot(int unitId, float nx, float ny, float sz, Color dc)
        {
            RectTransform drt;
            Image dimg;
            if (!_miniUnitDots.TryGetValue(unitId, out drt) || drt == null)
            {
                GameObject dGo = new GameObject("MiniDot_" + unitId, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                dGo.transform.SetParent(_minimapMarkerRoot, false);
                drt = dGo.GetComponent<RectTransform>();
                drt.anchoredPosition = Vector2.zero;
                dimg = dGo.GetComponent<Image>();
                dimg.sprite = UiBuilder.GetWhiteSprite();
                dimg.raycastTarget = false;
                _miniUnitDots[unitId] = drt;
                _miniUnitImages[unitId] = dimg;
            }
            else
            {
                dimg = _miniUnitImages[unitId];
            }

            drt.anchorMin = new Vector2(nx, ny);
            drt.anchorMax = new Vector2(nx, ny);
            drt.sizeDelta = new Vector2(sz, sz);
            if (dimg != null) dimg.color = dc;
        }

        private void BuildSuppressionVignette(RectTransform root)
        {
            // Dark border suppression vignette image (non-blocking)
            _suppressionVignette = UiBuilder.CreateImage(
                root,
                "SuppressionVignette",
                new Color(0f, 0f, 0f, 0f),
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
            _suppressionVignette.raycastTarget = false;

            // Subtle tactical crosshair (+) at screen center
            Text crosshair = UiBuilder.CreateText(
                root,
                "TacticalCrosshair",
                "+",
                22,
                new Color(0.95f, 0.93f, 0.82f, 0.78f),
                TextAnchor.MiddleCenter,
                new Vector2(0.48f, 0.47f),
                new Vector2(0.52f, 0.53f),
                Vector2.zero,
                Vector2.zero);
            crosshair.raycastTarget = false;

            // Bottom center compact controls legend
            Text hintBar = UiBuilder.CreateText(
                root,
                "ControlsHintBar",
                "[WASD] 移动  [鼠标] 瞄准射击  [T] 切同班战友  [F5-F8] 班长/机枪/狙击/反坦克  [H] 血包  [G] 手雷  [M] 地图  [1-3] 班长指令",
                12,
                new Color(0.92f, 0.90f, 0.80f, 0.85f),
                TextAnchor.MiddleCenter,
                new Vector2(0.18f, 0.006f),
                new Vector2(0.82f, 0.042f),
                Vector2.zero,
                Vector2.zero);
            hintBar.raycastTarget = false;

            // Pinned down warning banner
            _pinnedDownAlert = UiBuilder.CreatePanel(
                root,
                "PinnedAlert",
                new Color(0.85f, 0.15f, 0.15f, 0.85f),
                new Vector2(0.35f, 0.22f),
                new Vector2(0.65f, 0.27f),
                Vector2.zero,
                Vector2.zero).gameObject;

            UiBuilder.CreateText(
                _pinnedDownAlert.transform,
                "Text",
                "⚠ 遭密集火力压制 (PINNED DOWN) 无法移动！寻找掩体！",
                16,
                Color.white,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            _pinnedDownAlert.SetActive(false);
        }

        private void BuildTopStrategicBar(RectTransform root)
        {
            RectTransform bar = UiBuilder.CreatePanel(
                root,
                "TopStrategicBar",
                UiBuilder.ColorPanelBg,
                new Vector2(0.24f, 0.93f),
                new Vector2(0.76f, 0.99f),
                Vector2.zero,
                Vector2.zero);

            // Left: IJA Tickets
            UiBuilder.CreateProgressBar(
                bar,
                "IjaTicketsBar",
                new Color(0.2f, 0.2f, 0.2f, 0.8f),
                UiBuilder.ColorIjaGold,
                new Vector2(0.02f, 0.35f),
                new Vector2(0.32f, 0.70f),
                Vector2.zero,
                Vector2.zero,
                out _ijaTicketBar);

            _ijaTicketText = UiBuilder.CreateText(
                bar,
                "IjaTicketText",
                "关东军: 250",
                14,
                UiBuilder.ColorIjaGold,
                TextAnchor.MiddleLeft,
                new Vector2(0.02f, 0.05f),
                new Vector2(0.32f, 0.35f),
                Vector2.zero,
                Vector2.zero);

            // Center: 3 Sectors & Timer
            _timerText = UiBuilder.CreateText(
                bar,
                "TimerText",
                "15:00",
                18,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleCenter,
                new Vector2(0.44f, 0.45f),
                new Vector2(0.56f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            // 3 mini sector badges
            BuildMiniSectorBadge(bar, "SecFord", "渡口", new Vector2(0.34f, 0.10f), new Vector2(0.43f, 0.50f), out _sectorFordFill, out _sectorFordText);
            BuildMiniSectorBadge(bar, "SecBain", "巴音", new Vector2(0.455f, 0.10f), new Vector2(0.545f, 0.50f), out _sectorBainFill, out _sectorBainText);
            BuildMiniSectorBadge(bar, "SecDunes", "沙丘", new Vector2(0.57f, 0.10f), new Vector2(0.66f, 0.50f), out _sectorDunesFill, out _sectorDunesText);

            // Right: USSR Tickets
            UiBuilder.CreateProgressBar(
                bar,
                "UssrTicketsBar",
                new Color(0.2f, 0.2f, 0.2f, 0.8f),
                UiBuilder.ColorUssrRed,
                new Vector2(0.68f, 0.35f),
                new Vector2(0.98f, 0.70f),
                Vector2.zero,
                Vector2.zero,
                out _ussrTicketBar);

            _ussrTicketText = UiBuilder.CreateText(
                bar,
                "UssrTicketText",
                "苏联红军: 250",
                14,
                UiBuilder.ColorUssrRed,
                TextAnchor.MiddleRight,
                new Vector2(0.68f, 0.05f),
                new Vector2(0.98f, 0.35f),
                Vector2.zero,
                Vector2.zero);
        }

        private void BuildMiniSectorBadge(
            Transform parent,
            string name,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            out Image fillImage,
            out Text labelText)
        {
            RectTransform panel = UiBuilder.CreatePanel(parent, name, UiBuilder.ColorCardBg, anchorMin, anchorMax, Vector2.zero, Vector2.zero);

            UiBuilder.CreateProgressBar(
                panel,
                "Fill",
                new Color(0.2f, 0.2f, 0.2f, 0.5f),
                UiBuilder.ColorNeutral,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                out fillImage);

            labelText = UiBuilder.CreateText(
                panel,
                "Label",
                label,
                11,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
        }

        private void BuildBottomLeftStatus(RectTransform root)
        {
            RectTransform panel = UiBuilder.CreatePanel(
                root,
                "BottomLeftPanel",
                UiBuilder.ColorPanelBg,
                new Vector2(0.02f, 0.02f),
                new Vector2(0.28f, 0.18f),
                Vector2.zero,
                Vector2.zero);

            // Health Bar
            UiBuilder.CreateProgressBar(
                panel,
                "HealthBar",
                new Color(0.2f, 0.1f, 0.1f, 0.8f),
                UiBuilder.ColorHealthGreen,
                new Vector2(0.05f, 0.65f),
                new Vector2(0.95f, 0.88f),
                Vector2.zero,
                Vector2.zero,
                out _healthFill);

            _healthText = UiBuilder.CreateText(
                panel,
                "HealthText",
                "生命值: 100 / 100",
                14,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.65f),
                new Vector2(0.95f, 0.88f),
                Vector2.zero,
                Vector2.zero);

            // Squad Roster strip above bottom-left status panel
            RectTransform rosterPanel = UiBuilder.CreatePanel(
                root,
                "SquadRosterPanel",
                UiBuilder.ColorPanelBg,
                new Vector2(0.02f, 0.19f),
                new Vector2(0.28f, 0.28f),
                Vector2.zero,
                Vector2.zero);
            rosterPanel.GetComponent<Image>().raycastTarget = false;
            _squadRosterText = UiBuilder.CreateText(
                rosterPanel,
                "RosterText",
                "[T] 切换班组成员",
                11,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.06f),
                new Vector2(0.96f, 0.94f),
                Vector2.zero,
                Vector2.zero);
            _squadRosterText.raycastTarget = false;

            // Squad status label
            _squadCountText = UiBuilder.CreateText(
                panel,
                "SquadInfo",
                "班组兵力: 8人存活",
                13,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.42f),
                new Vector2(0.95f, 0.62f),
                Vector2.zero,
                Vector2.zero);

            // Tactical Squad Orders row: [1] 跟随, [2] 突击, [3] 坚守
            BuildOrderBadge(panel, "OrderFollow", "[1] 跟随", new Vector2(0.04f, 0.08f), new Vector2(0.33f, 0.38f), out _orderFollowBg, out _orderFollowText);
            BuildOrderBadge(panel, "OrderAttack", "[2] 突击", new Vector2(0.36f, 0.08f), new Vector2(0.65f, 0.38f), out _orderAttackBg, out _orderAttackText);
            BuildOrderBadge(panel, "OrderHold", "[3] 坚守", new Vector2(0.68f, 0.08f), new Vector2(0.97f, 0.38f), out _orderHoldBg, out _orderHoldText);
        }

        private void BuildOrderBadge(
            Transform parent,
            string name,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            out Image bgImage,
            out Text labelText)
        {
            RectTransform rt = UiBuilder.CreatePanel(parent, name, UiBuilder.ColorCardBg, anchorMin, anchorMax, Vector2.zero, Vector2.zero);
            bgImage = rt.GetComponent<Image>();

            labelText = UiBuilder.CreateText(
                rt,
                "Label",
                label,
                12,
                UiBuilder.ColorTextMuted,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
        }

        private void BuildBottomRightWeapon(RectTransform root)
        {
            RectTransform panel = UiBuilder.CreatePanel(
                root,
                "BottomRightPanel",
                UiBuilder.ColorPanelBg,
                new Vector2(0.70f, 0.02f),
                new Vector2(0.98f, 0.20f),
                Vector2.zero,
                Vector2.zero);

            // Unit Name
            _unitNameText = UiBuilder.CreateText(
                panel,
                "UnitName",
                "九七式中战车 Chi-Ha",
                16,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleRight,
                new Vector2(0.05f, 0.72f),
                new Vector2(0.95f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            // Weapon / Shell Name
            _weaponNameText = UiBuilder.CreateText(
                panel,
                "WeaponName",
                "九七式 57mm 战车炮",
                14,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleRight,
                new Vector2(0.05f, 0.48f),
                new Vector2(0.78f, 0.72f),
                Vector2.zero,
                Vector2.zero);

            // Ammo / Shell Badge (AP / HE / Bullet)
            _shellBadgePanel = UiBuilder.CreatePanel(
                panel,
                "ShellBadge",
                UiBuilder.ColorWarningOrange,
                new Vector2(0.80f, 0.48f),
                new Vector2(0.95f, 0.72f),
                Vector2.zero,
                Vector2.zero);
            _shellBadgeBg = _shellBadgePanel.GetComponent<Image>();

            _shellBadgeText = UiBuilder.CreateText(
                _shellBadgePanel,
                "Text",
                "AP",
                13,
                Color.black,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            // Ammo Counter
            _ammoCounterText = UiBuilder.CreateText(
                panel,
                "AmmoCount",
                "30 / 120",
                22,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleRight,
                new Vector2(0.40f, 0.20f),
                new Vector2(0.95f, 0.48f),
                Vector2.zero,
                Vector2.zero);

            // Reload Bar
            _reloadBarRoot = UiBuilder.CreateProgressBar(
                panel,
                "ReloadBar",
                new Color(0.2f, 0.2f, 0.2f, 0.6f),
                UiBuilder.ColorAccentGold,
                new Vector2(0.05f, 0.05f),
                new Vector2(0.95f, 0.18f),
                Vector2.zero,
                Vector2.zero,
                out _reloadFill).gameObject;

            _reloadText = UiBuilder.CreateText(
                _reloadBarRoot.transform,
                "ReloadLabel",
                "装填中... [Tab切换弹种]",
                11,
                Color.black,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            // Indirect fire readout / Infantry Medkit & Grenade readout
            _consumablesText = UiBuilder.CreateText(
                panel,
                "ConsumablesText",
                "急救包: 2 [H]  |  手雷: 2 [G]",
                12,
                UiBuilder.ColorHealthGreen,
                TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.22f),
                new Vector2(0.55f, 0.46f),
                Vector2.zero,
                Vector2.zero);

            _indirectPanel = UiBuilder.CreatePanel(
                panel,
                "IndirectPanel",
                UiBuilder.ColorCardBg,
                new Vector2(0.05f, 0.22f),
                new Vector2(0.45f, 0.46f),
                Vector2.zero,
                Vector2.zero).gameObject;

            _indirectInfoText = UiBuilder.CreateText(
                _indirectPanel.transform,
                "Text",
                "仰角: 45° | 350m",
                12,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            _indirectPanel.SetActive(false);
        }

        private void BuildCenterOverlays(RectTransform root)
        {
            // Optical Stadia Reticle
            _stadiaReticleRoot = new GameObject("StadiaReticle", typeof(RectTransform));
            _stadiaReticleRoot.transform.SetParent(root, false);
            RectTransform stadiaRt = _stadiaReticleRoot.GetComponent<RectTransform>();
            stadiaRt.anchorMin = new Vector2(0.5f, 0.5f);
            stadiaRt.anchorMax = new Vector2(0.5f, 0.5f);
            stadiaRt.sizeDelta = new Vector2(300f, 300f);
            stadiaRt.anchoredPosition = Vector2.zero;

            // Reticle cross lines
            UiBuilder.CreateImage(_stadiaReticleRoot.transform, "HLine", UiBuilder.ColorAccentGold, new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.5f), new Vector2(0f, -1f), new Vector2(0f, 1f));
            UiBuilder.CreateImage(_stadiaReticleRoot.transform, "VLine", UiBuilder.ColorAccentGold, new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.9f), new Vector2(-1f, 0f), new Vector2(1f, 0f));
            // Range stadia ticks
            UiBuilder.CreateText(_stadiaReticleRoot.transform, "T100", "— 100 —", 11, UiBuilder.ColorAccentGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.45f), new Vector2(-30f, -8f), new Vector2(30f, 8f));
            UiBuilder.CreateText(_stadiaReticleRoot.transform, "T300", "— 300 —", 11, UiBuilder.ColorAccentGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.38f), new Vector2(-30f, -8f), new Vector2(30f, 8f));
            UiBuilder.CreateText(_stadiaReticleRoot.transform, "T500", "— 500 —", 11, UiBuilder.ColorAccentGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.30f), new Vector2(0.5f, 0.30f), new Vector2(-30f, -8f), new Vector2(30f, 8f));
            UiBuilder.CreateText(_stadiaReticleRoot.transform, "T800", "— 800 —", 11, UiBuilder.ColorAccentGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.20f), new Vector2(0.5f, 0.20f), new Vector2(-30f, -8f), new Vector2(30f, 8f));

            _stadiaReticleRoot.SetActive(false);

            // Vehicle Multi-Crew & Module Damage Overlay
            _vehicleOverlayRoot = new GameObject("VehicleOverlay", typeof(RectTransform));
            _vehicleOverlayRoot.transform.SetParent(root, false);
            RectTransform vehRt = _vehicleOverlayRoot.GetComponent<RectTransform>();
            vehRt.anchorMin = new Vector2(0.30f, 0.05f);
            vehRt.anchorMax = new Vector2(0.70f, 0.15f);
            vehRt.offsetMin = Vector2.zero;
            vehRt.offsetMax = Vector2.zero;

            // Turret angle dial readout
            _turretAngleText = UiBuilder.CreateText(
                _vehicleOverlayRoot.transform,
                "TurretAngle",
                "炮塔航向角: 0° | 仰角: 0°",
                14,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleCenter,
                new Vector2(0f, 0.60f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            // Seats row: [F1 Driver] [F2 Gunner] [F3 Commander]
            BuildSeatBadge(_vehicleOverlayRoot.transform, "SeatF1", "[F1] 驾驶员", new Vector2(0.08f, 0.05f), new Vector2(0.32f, 0.55f), out _seatF1Bg, out _seatF1Text);
            BuildSeatBadge(_vehicleOverlayRoot.transform, "SeatF2", "[F2] 炮手", new Vector2(0.38f, 0.05f), new Vector2(0.62f, 0.55f), out _seatF2Bg, out _seatF2Text);
            BuildSeatBadge(_vehicleOverlayRoot.transform, "SeatF3", "[F3] 车长", new Vector2(0.68f, 0.05f), new Vector2(0.92f, 0.55f), out _seatF3Bg, out _seatF3Text);

            // Module Damage Badges Container (top center of vehicle overlay)
            _engineDamageBadge = UiBuilder.CreatePanel(_vehicleOverlayRoot.transform, "DmgEngine", UiBuilder.ColorDamageRed, new Vector2(0.05f, 1.05f), new Vector2(0.32f, 1.45f), Vector2.zero, Vector2.zero).gameObject;
            UiBuilder.CreateText(_engineDamageBadge.transform, "T", "⚠ 发动机受损", 12, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _mobilityDamageBadge = UiBuilder.CreatePanel(_vehicleOverlayRoot.transform, "DmgTracks", UiBuilder.ColorDamageRed, new Vector2(0.37f, 1.05f), new Vector2(0.64f, 1.45f), Vector2.zero, Vector2.zero).gameObject;
            UiBuilder.CreateText(_mobilityDamageBadge.transform, "T", "⚠ 履带断裂", 12, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _turretDamageBadge = UiBuilder.CreatePanel(_vehicleOverlayRoot.transform, "DmgTurret", UiBuilder.ColorDamageRed, new Vector2(0.69f, 1.05f), new Vector2(0.96f, 1.45f), Vector2.zero, Vector2.zero).gameObject;
            UiBuilder.CreateText(_turretDamageBadge.transform, "T", "⚠ 炮塔卡死", 12, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _vehicleOverlayRoot.SetActive(false);

            // Aircraft HUD Telemetry Panel (bottom-center cockpit bar with high-contrast backing)
            RectTransform airPanel = UiBuilder.CreatePanel(
                root,
                "AircraftOverlay",
                UiBuilder.ColorPanelBg,
                new Vector2(0.34f, 0.055f),
                new Vector2(0.66f, 0.145f),
                Vector2.zero,
                Vector2.zero);
            airPanel.GetComponent<Image>().raycastTarget = false;
            _aircraftOverlayRoot = airPanel.gameObject;

            _airspeedText = UiBuilder.CreateText(_aircraftOverlayRoot.transform, "Airspeed", "空速: 320 km/h", 14, UiBuilder.ColorTextWhite, TextAnchor.MiddleLeft, new Vector2(0.05f, 0.52f), new Vector2(0.48f, 0.94f), Vector2.zero, Vector2.zero);
            _altitudeText = UiBuilder.CreateText(_aircraftOverlayRoot.transform, "Altitude", "高度: 550 m", 14, UiBuilder.ColorAccentGold, TextAnchor.MiddleRight, new Vector2(0.52f, 0.52f), new Vector2(0.95f, 0.94f), Vector2.zero, Vector2.zero);
            _aircraftBombsText = UiBuilder.CreateText(_aircraftOverlayRoot.transform, "Bombs", "炸弹: 2枚 [右键/B投弹]", 13, UiBuilder.ColorWarningOrange, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.50f), Vector2.zero, Vector2.zero);

            _aircraftOverlayRoot.SetActive(false);
        }

        private void BuildSeatBadge(
            Transform parent,
            string name,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            out Image bgImage,
            out Text labelText)
        {
            RectTransform rt = UiBuilder.CreatePanel(parent, name, UiBuilder.ColorCardBg, anchorMin, anchorMax, Vector2.zero, Vector2.zero);
            bgImage = rt.GetComponent<Image>();

            labelText = UiBuilder.CreateText(
                rt,
                "Label",
                label,
                13,
                UiBuilder.ColorTextMuted,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
        }

        private void BuildHitToast(RectTransform root)
        {
            _hitToastPanel = UiBuilder.CreatePanel(
                root,
                "HitToast",
                new Color(0.08f, 0.09f, 0.11f, 0.90f),
                new Vector2(0.38f, 0.68f),
                new Vector2(0.62f, 0.76f),
                Vector2.zero,
                Vector2.zero);

            _hitToastText = UiBuilder.CreateText(
                _hitToastPanel,
                "Text",
                "★ 击穿敌装甲!",
                18,
                UiBuilder.ColorHealthGreen,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            _hitToastPanel.gameObject.SetActive(false);
        }

        private void UpdateTopBar()
        {
            if (_bridge.Director == null)
            {
                return;
            }

            BattleDirector director = _bridge.Director;

            if (_ijaTicketText != null)
            {
                _ijaTicketText.text = string.Format("关东军: {0}", director.IjaTickets);
            }
            if (_ijaTicketBar != null)
            {
                _ijaTicketBar.fillAmount = Mathf.Clamp01(director.IjaTickets / 1000f);
            }

            if (_ussrTicketText != null)
            {
                _ussrTicketText.text = string.Format("苏联红军: {0}", director.UssrTickets);
            }
            if (_ussrTicketBar != null)
            {
                _ussrTicketBar.fillAmount = Mathf.Clamp01(director.UssrTickets / 1000f);
            }

            if (_timerText != null)
            {
                int min = Mathf.FloorToInt(director.RemainingTimeSeconds / 60f);
                int sec = Mathf.FloorToInt(director.RemainingTimeSeconds % 60f);
                _timerText.text = string.Format("{0:00}:{1:00}", min, sec);
            }

            // Update mini sector capture indicators
            UpdateMiniSector(BattleDirector.SectorKhalkhinFordId, _sectorFordFill, _sectorFordText);
            UpdateMiniSector(BattleDirector.SectorBainTsaganId, _sectorBainFill, _sectorBainText);
            UpdateMiniSector(BattleDirector.SectorNomonhanDunesId, _sectorDunesFill, _sectorDunesText);
        }

        private void UpdateMiniSector(string sectorId, Image fill, Text label)
        {
            if (fill == null || label == null || _bridge.Director == null)
            {
                return;
            }

            CaptureSectorState sec = _bridge.Director.GetSector(sectorId);
            if (sec == null)
            {
                return;
            }

            Color col = sec.Owner == FactionId.IJA ? UiBuilder.ColorIjaGold : (sec.Owner == FactionId.USSR ? UiBuilder.ColorUssrRed : UiBuilder.ColorNeutral);
            fill.color = col;
            fill.fillAmount = Mathf.Clamp01(Mathf.Abs(sec.ControlValue));
        }

        private void UpdateBottomLeft(HudPlayerTelemetry telemetry)
        {
            if (_healthText != null)
            {
                _healthText.text = string.Format("生命值: {0:F0} / {1:F0}", telemetry.Health, telemetry.MaxHealth);
            }

            if (_healthFill != null)
            {
                float pct = telemetry.MaxHealth > 0f ? Mathf.Clamp01(telemetry.Health / telemetry.MaxHealth) : 0f;
                _healthFill.fillAmount = pct;
                _healthFill.color = pct > 0.35f ? UiBuilder.ColorHealthGreen : UiBuilder.ColorHealthLow;
            }

            if (_suppressionVignette != null)
            {
                float supp = 0f;
                _suppressionVignette.color = new Color(0.05f, 0.05f, 0.05f, supp * 0.85f);
            }

            if (_pinnedDownAlert != null)
            {
                _pinnedDownAlert.SetActive(false);
            }

            if (_squadCountText != null)
            {
                string auth = telemetry.Category == UnitCategory.InfantrySquad
                    ? (telemetry.IsSquadLeader ? " | 【班长指挥权】" : " | [仅班长可1-3指挥]")
                    : string.Empty;
                _squadCountText.text = string.Format("班组兵力: {0}人存活{1}", telemetry.SquadAliveCount, auth);
            }

            if (_squadRosterText != null)
            {
                if (telemetry.Category == UnitCategory.InfantrySquad)
                {
                    var roster = _bridge.GetPlayerSquadRoster();
                    if (roster != null && roster.Count > 0)
                    {
                        var sb = new System.Text.StringBuilder(160);
                        sb.Append("【班内分工】[T]切人 [F5]班长 [F6]机枪 [F7]狙击 [F8]反坦\n");
                        int shown = Mathf.Min(roster.Count, 6);
                        for (int i = 0; i < shown; i++)
                        {
                            var m = roster[i];
                            sb.Append(m.IsPlayer ? "★" : "•");
                            sb.Append(m.RoleLabel);
                            if (i < shown - 1) sb.Append("  ");
                        }
                        _squadRosterText.text = sb.ToString();
                        _squadRosterText.transform.parent.gameObject.SetActive(true);
                    }
                    else
                    {
                        _squadRosterText.transform.parent.gameObject.SetActive(false);
                    }
                }
                else
                {
                    _squadRosterText.transform.parent.gameObject.SetActive(false);
                }
            }

            // Squad order highlights
            HighlightOrder(SquadOrderType.FollowLeader, telemetry.ActiveSquadOrder, _orderFollowBg, _orderFollowText);
            HighlightOrder(SquadOrderType.AttackTarget, telemetry.ActiveSquadOrder, _orderAttackBg, _orderAttackText);
            HighlightOrder(SquadOrderType.HoldPosition, telemetry.ActiveSquadOrder, _orderHoldBg, _orderHoldText);
        }

        private void HighlightOrder(SquadOrderType thisOrder, SquadOrderType activeOrder, Image bg, Text text)
        {
            if (bg == null || text == null) return;
            bool isActive = thisOrder == activeOrder;
            bg.color = isActive ? UiBuilder.ColorCardHover : UiBuilder.ColorCardBg;
            text.color = isActive ? UiBuilder.ColorAccentGold : UiBuilder.ColorTextMuted;
        }

        private void UpdateBottomRight(HudPlayerTelemetry telemetry)
        {
            if (_unitNameText != null)
            {
                _unitNameText.text = telemetry.UnitDisplayName;
            }

            if (_weaponNameText != null)
            {
                _weaponNameText.text = telemetry.WeaponOrShellName;
            }

            if (_shellBadgeText != null && _shellBadgeBg != null)
            {
                switch (telemetry.ShellType)
                {
                    case AmmoShellType.AP:
                        _shellBadgeText.text = "AP";
                        _shellBadgeBg.color = UiBuilder.ColorWarningOrange;
                        break;
                    case AmmoShellType.HE:
                        _shellBadgeText.text = "HE";
                        _shellBadgeBg.color = UiBuilder.ColorDamageRed;
                        break;
                    case AmmoShellType.MortarHE:
                        _shellBadgeText.text = "曲射";
                        _shellBadgeBg.color = UiBuilder.ColorAccentGold;
                        break;
                    case AmmoShellType.AerialBomb:
                        _shellBadgeText.text = "航弹";
                        _shellBadgeBg.color = UiBuilder.ColorUssrRed;
                        break;
                    default:
                        _shellBadgeText.text = "枪弹";
                        _shellBadgeBg.color = UiBuilder.ColorCardBg;
                        break;
                }
            }

            if (_ammoCounterText != null)
            {
                if (telemetry.Category == UnitCategory.Aircraft)
                {
                    _ammoCounterText.text = string.Format("{0} / {1} | 炸弹:{2}", telemetry.CurrentAmmo, telemetry.MaxAmmo, telemetry.BombsRemaining);
                }
                else
                {
                    _ammoCounterText.text = string.Format("{0} / {1}", telemetry.CurrentAmmo, telemetry.MaxAmmo);
                }
            }

            if (_reloadBarRoot != null && _reloadFill != null)
            {
                _reloadBarRoot.SetActive(telemetry.IsReloading);
                if (telemetry.IsReloading)
                {
                    _reloadFill.fillAmount = Mathf.Clamp01(telemetry.ReloadProgress01);
                }
            }

            if (_consumablesText != null)
            {
                bool showConsumables = telemetry.Category == UnitCategory.InfantrySquad;
                _consumablesText.gameObject.SetActive(showConsumables);
                if (showConsumables)
                {
                    _consumablesText.text = string.Format("急救包: {0} [H]  |  手雷: {1} [G]", telemetry.MedkitsRemaining, telemetry.GrenadesRemaining) + (string.IsNullOrEmpty(telemetry.DeploymentHint) ? "" : "\n" + telemetry.DeploymentHint);
                }
            }

            if (_indirectPanel != null && _indirectInfoText != null)
            {
                _indirectPanel.SetActive(telemetry.IsIndirectFireMode || telemetry.IndirectRangeOrElev > 0f);
                if (telemetry.IsIndirectFireMode || telemetry.IndirectRangeOrElev > 0f)
                {
                    _indirectInfoText.text = string.Format("标定射程: {0:F0}m", telemetry.IndirectRangeOrElev);
                }
            }
        }

        private void UpdateCenterOverlays(HudPlayerTelemetry telemetry)
        {
            bool isVehicle = telemetry.Category == UnitCategory.Tank || telemetry.Category == UnitCategory.ArmoredCar || telemetry.Category == UnitCategory.FieldArtillery;
            bool isAircraft = telemetry.Category == UnitCategory.Aircraft;
            if (_aimCrosshair != null) _aimCrosshair.gameObject.SetActive(telemetry.HasAlivePlayerUnit && !telemetry.IsIndirectFireMode &&
                (!isVehicle || telemetry.ActiveSeat == CrewSeatRole.Commander));

            // Optical Stadia Reticle: Tank or Artillery in Gunner seat
            if (_stadiaReticleRoot != null)
            {
                bool showReticle = (telemetry.Category == UnitCategory.Tank || telemetry.Category == UnitCategory.FieldArtillery) &&
                                   telemetry.ActiveSeat == CrewSeatRole.Gunner;
                _stadiaReticleRoot.SetActive(showReticle);
            }

            // Multi-crew vehicle overlay
            if (_vehicleOverlayRoot != null)
            {
                _vehicleOverlayRoot.SetActive(isVehicle);
                if (isVehicle)
                {
                    if (_turretAngleText != null)
                    {
                        _turretAngleText.text = string.Format("炮塔方位角: {0:F1}° | 俯仰角: {1:F1}° | 航速: {2:F0}km/h",
                            telemetry.TurretYawDeg, telemetry.GunPitchDeg, telemetry.SpeedKmh);
                    }

                    // Seat badges
                    HighlightSeat(CrewSeatRole.Driver, telemetry.ActiveSeat, _seatF1Bg, _seatF1Text);
                    HighlightSeat(CrewSeatRole.Gunner, telemetry.ActiveSeat, _seatF2Bg, _seatF2Text);
                    HighlightSeat(CrewSeatRole.Commander, telemetry.ActiveSeat, _seatF3Bg, _seatF3Text);

                    // Module damage badges
                    if (_engineDamageBadge != null) _engineDamageBadge.SetActive(telemetry.EngineDamaged);
                    if (_mobilityDamageBadge != null) _mobilityDamageBadge.SetActive(telemetry.MobilityDamaged);
                    if (_turretDamageBadge != null) _turretDamageBadge.SetActive(telemetry.TurretDamaged);
                }
            }

            // Aircraft overlay
            if (_aircraftOverlayRoot != null)
            {
                _aircraftOverlayRoot.SetActive(isAircraft);
                if (isAircraft)
                {
                    if (_airspeedText != null) _airspeedText.text = string.Format("空速: {0:F0} km/h", telemetry.SpeedKmh);
                    if (_altitudeText != null) _altitudeText.text = string.Format("高度: {0:F0} m", telemetry.AltitudeMeters);
                    if (_aircraftBombsText != null) _aircraftBombsText.text = string.Format("炸弹挂载: {0}枚 [右键投弹]", telemetry.BombsRemaining);
                }
            }
        }

        private void HighlightSeat(CrewSeatRole seat, CrewSeatRole activeSeat, Image bg, Text text)
        {
            if (bg == null || text == null) return;
            bool isActive = seat == activeSeat;
            bg.color = isActive ? UiBuilder.ColorHealthGreen : UiBuilder.ColorCardBg;
            text.color = isActive ? Color.black : UiBuilder.ColorTextMuted;
        }

        public void ShowStageAdvanceBanner(string stageTitle)
        {
            if (_stageBannerPanel == null || _stageBannerText == null) return;
            _stageBannerPanel.SetActive(true);
            _stageBannerTimer = 5.5f;
            _stageBannerText.text = string.Format("★ 目标达成！战线向前推进\n{0}", stageTitle ?? string.Empty);
        }

        private void BuildOnboardingAndFeedbackUi(RectTransform root)
        {
            // Brief first-entry controls hint card (auto-hides after 14s or on F1)
            RectTransform onbRt = UiBuilder.CreatePanel(
                root,
                "OnboardingHintPanel",
                new Color(0.05f, 0.06f, 0.08f, 0.84f),
                new Vector2(0.015f, 0.36f),
                new Vector2(0.30f, 0.56f),
                Vector2.zero,
                Vector2.zero);
            _onboardingPanel = onbRt.gameObject;
            Text onbText = UiBuilder.CreateText(
                onbRt,
                "HintText",
                "【操作速览】\nWASD 移动 · Shift 冲刺 · C/Z 蹲卧\n左键 射击 · 右键 瞄准 · R 装填 · G 手雷 · H 医疗包\n1 跟随 / 2 进攻 / 3 驻守 · T 切换班员 · B 架设重机枪\nM 打开战术地图与部署面板",
                12,
                Color.white,
                TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.05f),
                new Vector2(0.95f, 0.95f),
                Vector2.zero,
                Vector2.zero);
            onbText.raycastTarget = false;

            // Stage advance completion banner
            RectTransform bannerRt = UiBuilder.CreatePanel(
                root,
                "StageAdvanceBanner",
                new Color(0.10f, 0.22f, 0.12f, 0.90f),
                new Vector2(0.28f, 0.68f),
                new Vector2(0.72f, 0.78f),
                Vector2.zero,
                Vector2.zero);
            _stageBannerPanel = bannerRt.gameObject;
            _stageBannerText = UiBuilder.CreateText(
                bannerRt,
                "BannerText",
                "",
                18,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
            _stageBannerText.raycastTarget = false;
            _stageBannerPanel.SetActive(false);

            // Subtle non-gore damage directional flash border
            RectTransform dmgRt = UiBuilder.CreatePanel(
                root,
                "DamageFlashBorder",
                new Color(0.85f, 0.18f, 0.12f, 0f),
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
            _damageFlashImage = dmgRt.GetComponent<Image>();
            _damageFlashImage.raycastTarget = false;
            dmgRt.gameObject.SetActive(false);
        }

        private void UpdateOnboardingAndFeedback(HudPlayerTelemetry telemetry)
        {
            if (_onboardingPanel != null && _onboardingPanel.activeSelf)
            {
                _onboardingTimer -= Time.deltaTime;
                if (_onboardingTimer <= 0f || Input.GetKeyDown(KeyCode.F1))
                {
                    _onboardingPanel.SetActive(false);
                }
            }

            if (_stageBannerPanel != null && _stageBannerPanel.activeSelf)
            {
                _stageBannerTimer -= Time.deltaTime;
                if (_stageBannerTimer <= 0f)
                {
                    _stageBannerPanel.SetActive(false);
                }
            }

            if (telemetry != null && telemetry.HasAlivePlayerUnit)
            {
                if (_lastObservedUnitId != telemetry.UnitId)
                {
                    _lastObservedUnitId = telemetry.UnitId;
                    _lastObservedHealth = telemetry.Health;
                }
                else
                {
                    if (telemetry.Health < _lastObservedHealth - 1f && _damageFlashImage != null)
                    {
                        _damageFlashTimer = 0.45f;
                        _damageFlashImage.gameObject.SetActive(true);
                    }
                    _lastObservedHealth = telemetry.Health;
                }
            }

            if (_damageFlashImage != null && _damageFlashImage.gameObject.activeSelf)
            {
                _damageFlashTimer -= Time.deltaTime;
                if (_damageFlashTimer <= 0f)
                {
                    _damageFlashImage.gameObject.SetActive(false);
                }
                else
                {
                    float alpha = (_damageFlashTimer / 0.45f) * 0.22f;
                    _damageFlashImage.color = new Color(0.85f, 0.18f, 0.12f, alpha);
                }
            }
        }
    }
}
