using System;
using UnityEngine;
using Nomonhan.Core;

namespace Nomonhan.UI
{
    /// <summary>
    /// Master UI Root coordinator for Nomonhan 1939.
    /// Manages the uGUI Canvas, screen life-cycles (Faction Selection, Deployment Map,
    /// In-game Combat HUD, Death Takeover Panel, Battle End Scoreboard),
    /// input hotkeys (M for map, Space for nearest death takeover, 1/2/3 for squad orders),
    /// and dispatches runtime feedback.
    /// </summary>
    public sealed class NomonhanUiRoot : MonoBehaviour
    {
        public static NomonhanUiRoot Instance { get; private set; }

        public IBattleHudBridge Bridge { get; private set; }

        public Canvas RootCanvas { get; private set; }
        public FactionSelectScreen FactionSelectScreen { get; private set; }
        public TacticalDeploymentMapScreen DeploymentMapScreen { get; private set; }
        public CombatHudView CombatHudView { get; private set; }
        public DeathTakeoverPanel DeathTakeoverPanel { get; private set; }
        public BattleEndScoreboardView ScoreboardView { get; private set; }

        public event Action<bool> OnGameplayInputBlockedChanged;

        /// <summary>
        /// Master factory method. Dynamically creates the Canvas and all 5 screens,
        /// binding them to the provided decoupled bridge. Zero prefab YAML dependencies!
        /// </summary>
        public static NomonhanUiRoot CreateAndBind(
            IBattleHudBridge bridge,
            Texture2D mapTex = null,
            Texture2D ijaEmblem = null,
            Texture2D ussrEmblem = null)
        {
            if (Instance != null)
            {
                Destroy(Instance.gameObject);
            }

            Canvas canvas = UiBuilder.CreateScreenCanvas("Nomonhan_UI_Canvas", 100);
            GameObject rootGo = canvas.gameObject;

            NomonhanUiRoot uiRoot = rootGo.AddComponent<NomonhanUiRoot>();
            uiRoot.RootCanvas = canvas;
            uiRoot.Bridge = bridge;

            // Instantiate screens in proper visual hierarchy order
            uiRoot.CombatHudView = CombatHudView.Create(rootGo.transform, bridge);
            uiRoot.DeploymentMapScreen = TacticalDeploymentMapScreen.Create(rootGo.transform, bridge);
            uiRoot.DeathTakeoverPanel = DeathTakeoverPanel.Create(
                rootGo.transform,
                bridge,
                () => uiRoot.ToggleDeploymentMap(true));
            uiRoot.ScoreboardView = BattleEndScoreboardView.Create(rootGo.transform, bridge);
            uiRoot.FactionSelectScreen = FactionSelectScreen.Create(rootGo.transform, bridge);

            // Apply optional textures if provided
            if (mapTex != null)
            {
                uiRoot.DeploymentMapScreen.SetMapTexture(mapTex);
                uiRoot.CombatHudView.SetMinimapTexture(mapTex);
            }

            if (ijaEmblem != null || ussrEmblem != null)
            {
                uiRoot.FactionSelectScreen.SetEmblems(ijaEmblem, ussrEmblem);
            }

            Instance = uiRoot;
            return uiRoot;
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
        }

        private void OnDestroy()
        {
            OnGameplayInputBlockedChanged?.Invoke(false);
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Toggles the tactical deployment map visibility.
        /// </summary>
        public void ToggleDeploymentMap(bool? forceState = null)
        {
            if (DeploymentMapScreen == null)
            {
                return;
            }

            if (Bridge != null && Bridge.GetPlayerTelemetry().IsDeathReplayPlaying) { DeploymentMapScreen.SetVisible(false); return; }
            bool newState = forceState.HasValue ? forceState.Value : !DeploymentMapScreen.IsVisible;
            DeploymentMapScreen.SetVisible(newState);
        }

        /// <summary>
        /// Forwards armor hit evaluation notifications to the Combat HUD toast system.
        /// </summary>
        public void NotifyArmorHit(string message, bool penetrated, bool ricochet)
        {
            if (CombatHudView != null)
            {
                CombatHudView.NotifyArmorHit(message, penetrated, ricochet);
            }
        }

        public void NotifyPlayerHit(bool isKill, string targetName)
        {
            if (CombatHudView != null)
            {
                CombatHudView.NotifyPlayerHit(isKill, targetName);
            }
        }

        public void NotifyKillFeed(string message, FactionId killerFaction)
        {
            if (CombatHudView != null)
            {
                CombatHudView.NotifyKillFeed(message, killerFaction);
            }
        }

        private bool _openedInitialDeployMap;
        private bool _cursorManuallyUnlocked;

        private void Update()
        {
            if (Bridge == null)
            {
                return;
            }

            PollKeyboardHotkeys();

            // Fetch live telemetry from bridge
            HudPlayerTelemetry telemetry = Bridge.GetPlayerTelemetry();

            bool replay = telemetry != null && telemetry.IsDeathReplayPlaying;
            if (replay && DeploymentMapScreen != null) DeploymentMapScreen.SetVisible(false);
            if (CombatHudView != null) CombatHudView.gameObject.SetActive(!replay);
            // Refresh active screens & auto-open Tactical Deployment Map once campaign starts
            if (!Bridge.IsCampaignStarted)
            {
                _openedInitialDeployMap = false;
            }
            else
            {
                if (FactionSelectScreen != null && FactionSelectScreen.gameObject.activeSelf)
                {
                    FactionSelectScreen.SetVisible(false);
                }
                if (!_openedInitialDeployMap && DeploymentMapScreen != null)
                {
                    _openedInitialDeployMap = true;
                    DeploymentMapScreen.SetVisible(true);
                }
            }

            if (CombatHudView != null && CombatHudView.gameObject.activeSelf)
            {
                CombatHudView.Refresh(telemetry);
            }

            if (DeploymentMapScreen != null && DeploymentMapScreen.IsVisible)
            {
                DeploymentMapScreen.Refresh(telemetry);
            }

            if (DeathTakeoverPanel != null)
            {
                DeathTakeoverPanel.Refresh(telemetry);
            }

            if (ScoreboardView != null)
            {
                ScoreboardView.Refresh(telemetry);
            }

            UpdateCursorAndImeLockState(telemetry);
        }

        private void UpdateCursorAndImeLockState(HudPlayerTelemetry telemetry)
        {
            if (telemetry != null && telemetry.IsDeathReplayPlaying)
            {
                OnGameplayInputBlockedChanged?.Invoke(true);
                Cursor.visible = false; Cursor.lockState = CursorLockMode.Locked;
                return;
            }
            bool modalOpen =
                (FactionSelectScreen != null && FactionSelectScreen.gameObject.activeSelf) ||
                (DeploymentMapScreen != null && DeploymentMapScreen.IsVisible) ||
                (DeathTakeoverPanel != null && DeathTakeoverPanel.gameObject.activeSelf) ||
                (ScoreboardView != null && ScoreboardView.gameObject.activeSelf) ||
                !Bridge.IsCampaignStarted ||
                telemetry == null ||
                !telemetry.HasAlivePlayerUnit;

            if (modalOpen)
            {
                _cursorManuallyUnlocked = false;
                OnGameplayInputBlockedChanged?.Invoke(true);
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _cursorManuallyUnlocked = !_cursorManuallyUnlocked;
            }

            if (Input.GetMouseButtonDown(0) && _cursorManuallyUnlocked)
            {
                _cursorManuallyUnlocked = false;
            }

            OnGameplayInputBlockedChanged?.Invoke(_cursorManuallyUnlocked);

            if (_cursorManuallyUnlocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                Input.imeCompositionMode = IMECompositionMode.Off;
            }
        }

        private void PollKeyboardHotkeys()
        {
            if (Bridge != null && Bridge.GetPlayerTelemetry().IsDeathReplayPlaying) return;
            // Fullscreen toggle with F11
            if (Input.GetKeyDown(KeyCode.F11))
            {
                bool toFull = !Screen.fullScreen;
                Screen.fullScreenMode = toFull ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                Screen.fullScreen = toFull;
            }

            // Toggle tactical map with 'M' key
            if (Input.GetKeyDown(KeyCode.M) && Bridge.IsCampaignStarted)
            {
                ToggleDeploymentMap();
            }

            // Quick takeover nearest friendly with 'Space' key when player is dead
            if (Input.GetKeyDown(KeyCode.Space))
            {
                HudPlayerTelemetry telemetry = Bridge.GetPlayerTelemetry();
                bool isDead = telemetry == null || !telemetry.HasAlivePlayerUnit;
                if (Bridge.IsCampaignStarted && isDead)
                {
                    bool success = Bridge.RequestPossessNearestOnDeath();
                    if (success && DeathTakeoverPanel != null)
                    {
                        DeathTakeoverPanel.SetVisible(false);
                    }
                }
            }

            // Squad tactical orders: 1 Follow, 2 Attack, 3 Hold
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                Bridge.RequestSquadOrder(SquadOrderType.FollowLeader);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                Bridge.RequestSquadOrder(SquadOrderType.AttackTarget);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3))
            {
                Bridge.RequestSquadOrder(SquadOrderType.HoldPosition);
            }
        }
    }
}
