using System;
using UnityEngine;
using UnityEngine.EventSystems;
using Nomonhan.Core;
using Nomonhan.Data;
using Nomonhan.Gameplay;
using Nomonhan.TerrainArt;
using Nomonhan.UI;

namespace Nomonhan.Bootstrap
{
    /// <summary>
    /// Master Scene Bootstrapper for Nomonhan 1939.
    /// Automatically constructs the complete playable 1939 Battle of Khalkhin Gol battlefield:
    /// 1. Procedural 1200m x 1200m Steppe Terrain, winding Khalkhin Gol river, trenches and obstacles.
    /// 2. Mongolian summer atmosphere (crisp sunlight, horizon dust fog, ambient trilight, blowing sand particles).
    /// 3. NomonhanBattleManager with historical combined-arms Order of Battle, ballistic combat, and death possession.
    /// 4. Decoupled UI & Combat HUD canvas (Faction Selection, Tactical Map, Takeover, Scoreboard).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NomonhanCampaignBootstrapper : MonoBehaviour
    {
        public static NomonhanCampaignBootstrapper Instance { get; private set; }

        public NomonhanTerrainGenerator TerrainGenerator { get; private set; }
        public NomonhanAtmosphereController AtmosphereController { get; private set; }
        public NomonhanBattleManager BattleManager { get; private set; }
        public NomonhanUiRoot UiRoot { get; private set; }
        public BattleHudBridgeAdapter BridgeAdapter { get; private set; }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            if (NomonhanBattleManager.Instance == null)
            {
                BootstrapBattlefield();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void AutoBootstrap()
        {
            if (NomonhanBattleManager.Instance != null)
            {
                return;
            }

            GameObject bootstrapperGo = new GameObject("NomonhanCampaignBootstrapper");
            var bootstrapper = bootstrapperGo.AddComponent<NomonhanCampaignBootstrapper>();
            bootstrapper.BootstrapBattlefield();
        }

        public void BootstrapBattlefield()
        {
            if (NomonhanBattleManager.Instance != null)
            {
                return;
            }

            // 1. Ensure Camera.main exists
            EnsureMainCamera();

            // 2. Instantiate and generate Steppe Terrain + winding River (Awake auto-generates once)
            GameObject terrainGo = new GameObject("Nomonhan_TerrainGeneratorRoot");
            terrainGo.transform.SetParent(transform, false);
            TerrainGenerator = terrainGo.AddComponent<NomonhanTerrainGenerator>();
            if (TerrainGenerator.ActiveTerrain == null)
            {
                TerrainGenerator.GenerateBattlefield();
            }

            // 3. Instantiate Atmosphere Controller (Sunlight, Dust Fog, Ambient, Wind-sand)
            GameObject atmosphereGo = new GameObject("Nomonhan_AtmosphereRoot");
            atmosphereGo.transform.SetParent(transform, false);
            AtmosphereController = atmosphereGo.AddComponent<NomonhanAtmosphereController>();

            // 4. Instantiate Battle Manager Root & configure subsystem bindings
            GameObject battleGo = new GameObject("Nomonhan_BattleRoot");
            battleGo.transform.SetParent(transform, false);
            BattleManager = battleGo.AddComponent<NomonhanBattleManager>();

            BattleManager.TerrainHeightSampler = (worldPos) =>
            {
                if (TerrainGenerator != null)
                {
                    return TerrainGenerator.SampleWorldHeight(worldPos.x, worldPos.z);
                }
                return NomonhanHeightmapMath.SampleHeightMeters(worldPos.x, worldPos.z);
            };

            BattleManager.ExternalVisualBuilder = (definitionId, faction) =>
            {
                return ProceduralWarMeshFactory.CreateAssetById(definitionId);
            };

            // Bind ballistic projectile impact VFX & 3D spatial audio
            if (BattleManager.Projectiles != null)
            {
                BattleManager.Projectiles.OnProjectileImpact += (impactPoint, shellType, penetrated, ricocheted) =>
                {
                    if (ricocheted)
                    {
                        NomonhanAtmosphereController.SpawnArmorRicochetSparks(impactPoint, Vector3.up);
                        if (NomonhanAudioManager.Instance != null)
                        {
                            NomonhanAudioManager.Instance.PlayRicochet3D(impactPoint);
                        }
                    }
                    else
                    {
                        bool isBlast = shellType == AmmoShellType.AerialBomb || shellType == AmmoShellType.HE || shellType == AmmoShellType.MortarHE;
                        float scale = shellType == AmmoShellType.AerialBomb ? 3.5f : (isBlast ? 1.8f : 0.85f);
                        NomonhanAtmosphereController.SpawnSandImpactPlume(impactPoint, Vector3.up, scale);
                        if (isBlast && NomonhanAudioManager.Instance != null)
                        {
                            // Impact audio is owned by the projectile manager; VFX bindings cannot suppress it.
                        }
                    }
                };
            }

            // 5. Ensure EventSystem exists for uGUI interaction
            EnsureEventSystem();

            // 6. Instantiate Decoupled UI Root with 1939 Tactical Map & Faction Emblems
            BridgeAdapter = new BattleHudBridgeAdapter();
            Texture2D mapTex = NomonhanTerrainGenerator.LoadGeneratedTexture("map_khalkhin_gol_1939", true);
            Texture2D ijaEmblem = NomonhanTerrainGenerator.LoadGeneratedTexture("emblem_ija", true);
            Texture2D ussrEmblem = NomonhanTerrainGenerator.LoadGeneratedTexture("emblem_ussr", true);

            UiRoot = NomonhanUiRoot.CreateAndBind(BridgeAdapter, mapTex, ijaEmblem, ussrEmblem);
            UiRoot.OnGameplayInputBlockedChanged += blocked =>
            {
                NomonhanBattleManager.IsGameplayInputBlocked = blocked;
            };

            // Forward armor evaluation, player hitmarkers & killfeed to Combat HUD
            BattleManager.OnArmorHitFeedback += (message, penetrated, ricochet) =>
            {
                if (UiRoot != null)
                {
                    UiRoot.NotifyArmorHit(message, penetrated, ricochet);
                }
            };
            BattleManager.OnPlayerHitConfirmed += (isKill, targetName) =>
            {
                if (UiRoot != null)
                {
                    UiRoot.NotifyPlayerHit(isKill, targetName);
                }
            };
            BattleManager.OnKillFeedMessage += (feedMsg, killerFaction) =>
            {
                if (UiRoot != null)
                {
                    UiRoot.NotifyKillFeed(feedMsg, killerFaction);
                }
            };
            BattleManager.OnStageAdvancedNotice += (stageIdx, stageTitle) =>
            {
                if (UiRoot != null && UiRoot.CombatHudView != null)
                {
                    UiRoot.CombatHudView.ShowStageAdvanceBanner(stageTitle);
                }
                if (NomonhanAudioManager.Instance != null)
                {
                    NomonhanAudioManager.Instance.PlayHitConfirm2D(true);
                }
            };
        }

        private static void EnsureMainCamera()
        {
            if (Camera.main != null)
            {
                return;
            }

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2500f;
            cam.fieldOfView = 60f;
            camGo.transform.position = new Vector3(600f, 80f, 450f);
            camGo.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
            }
        }
    }
}
