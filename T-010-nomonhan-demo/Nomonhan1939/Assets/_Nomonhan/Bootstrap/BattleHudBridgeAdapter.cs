using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Data;
using Nomonhan.Gameplay;
using Nomonhan.UI;
using UnityEngine;

namespace Nomonhan.Bootstrap
{
    /// <summary>
    /// Decoupled bridge adapter implementing IBattleHudBridge between Nomonhan.Gameplay and Nomonhan.UI.
    /// Provides live player telemetry (25 fields), friendly map markers, death takeover candidates,
    /// tactical squad order dispatch, unit deployment, and match restarts.
    /// </summary>
    public sealed class BattleHudBridgeAdapter : IBattleHudBridge
    {
        public FactionId SelectedFaction
        {
            get
            {
                var bm = NomonhanBattleManager.Instance;
                return bm != null ? bm.PlayerFaction : FactionId.Neutral;
            }
        }

        public bool IsCampaignStarted
        {
            get
            {
                var bm = NomonhanBattleManager.Instance;
                return bm != null && bm.IsCampaignStarted;
            }
        }

        public HistoricalDatabase Database
        {
            get
            {
                var bm = NomonhanBattleManager.Instance;
                return bm != null ? bm.Database : null;
            }
        }

        public BattleDirector Director
        {
            get
            {
                var bm = NomonhanBattleManager.Instance;
                return bm != null ? bm.Director : null;
            }
        }

        public HudPlayerTelemetry GetPlayerTelemetry()
        {
            var bm = NomonhanBattleManager.Instance;
            if (bm == null)
            {
                return new HudPlayerTelemetry
                {
                    HasAlivePlayerUnit = false,
                    Faction = FactionId.Neutral,
                    UnitDisplayName = string.Empty,
                    WeaponOrShellName = string.Empty
                };
            }

            IPossessableEntity active = bm.GetActiveEntity();
            if (active == null || !active.IsAlive)
            {
                return new HudPlayerTelemetry
                {
                    HasAlivePlayerUnit = false,
                    IsDeathReplayPlaying = bm.CameraRig != null && bm.CameraRig.IsDeathReplayPlaying,
                    Faction = bm.PlayerFaction,
                    UnitDisplayName = string.Empty,
                    WeaponOrShellName = string.Empty
                };
            }

            SoldierController activeSoldier = active as SoldierController;
            return new HudPlayerTelemetry
            {
                HasAlivePlayerUnit = active.IsAlive,
                UnitId = active.RuntimeUnitId,
                Faction = active.Faction,
                Category = active.Category,
                DeploymentHint = activeSoldier != null ? activeSoldier.DeploymentHint : "",
                UnitDisplayName = active.DisplayName ?? string.Empty,
                WeaponOrShellName = active.ActiveWeaponOrShellName ?? string.Empty,
                ShellType = active.ActiveShellType,
                CurrentAmmo = active.CurrentAmmo,
                MaxAmmo = active.MaxAmmo,
                BombsRemaining = active.BombsRemaining,
                IsReloading = active.IsReloading,
                ReloadProgress01 = active.ReloadProgress01,
                Health = active.Health,
                MaxHealth = active.MaxHealth,
                Suppression01 = active.SuppressionLevel,
                ActiveSeat = active.ActiveSeat,
                ActiveSquadOrder = active.ActiveSquadOrder,
                SquadAliveCount = active.SquadAliveCount,
                SpeedKmh = active.SpeedKmh,
                AltitudeMeters = active.AltitudeMeters,
                TurretYawDeg = active.TurretYawDeg,
                GunPitchDeg = active.GunPitchDeg,
                IndirectRangeOrElev = active.IndirectRangeOrElevation,
                IsIndirectFireMode = active.IsIndirectFireMode,
                EngineDamaged = active.IsEngineDamaged,
                MobilityDamaged = active.IsMobilityDamaged,
                TurretDamaged = active.IsTurretDamaged,
                MemberRole = activeSoldier != null ? activeSoldier.MemberRole : SquadMemberRole.Rifleman,
                IsSquadLeader = activeSoldier != null && activeSoldier.IsSquadLeader,
                MedkitsRemaining = activeSoldier != null ? activeSoldier.MedkitsRemaining : 0,
                GrenadesRemaining = activeSoldier != null ? activeSoldier.GrenadesRemaining : 0
            };
        }

        public List<HudMapMarker> GetFriendlyMapMarkers()
        {
            var markers = new List<HudMapMarker>();
            var bm = NomonhanBattleManager.Instance;
            if (bm == null) return markers;

            FactionId playerFaction = bm.PlayerFaction;
            int? activeUnitId = bm.Possession != null ? bm.Possession.CurrentPossessedUnitId : null;
            IPossessableEntity activeEnt = bm.GetActiveEntity();
            int? playerSquadId = activeEnt != null ? activeEnt.SquadId : null;

            List<IPossessableEntity> entities = bm.GetAllEntities();
            if (entities == null) return markers;

            for (int i = 0; i < entities.Count; i++)
            {
                IPossessableEntity e = entities[i];
                if (e == null || !e.IsAlive) continue;
                if (playerFaction != FactionId.Neutral && e.Faction != playerFaction) continue;

                bool isPlayer = activeUnitId.HasValue && e.RuntimeUnitId == activeUnitId.Value;
                bool isSameSquad = playerSquadId.HasValue && e.SquadId.HasValue && e.SquadId.Value == playerSquadId.Value;
                Vector3 pos = e.EntityTransform != null ? e.EntityTransform.position : Vector3.zero;

                markers.Add(new HudMapMarker(
                    e.RuntimeUnitId,
                    e.Faction,
                    e.Category,
                    new Vec3(pos.x, pos.y, pos.z),
                    isPlayer,
                    isSameSquad));
            }

            return markers;
        }

        public List<HudMapMarker> GetEnemySpottedMapMarkers()
        {
            var markers = new List<HudMapMarker>();
            var bm = NomonhanBattleManager.Instance;
            if (bm == null || bm.PlayerFaction == FactionId.Neutral) return markers;

            List<IPossessableEntity> entities = bm.GetAllEntities();
            if (entities == null) return markers;

            for (int i = 0; i < entities.Count; i++)
            {
                IPossessableEntity enemy = entities[i];
                if (enemy == null || !enemy.IsAlive || enemy.Faction == bm.PlayerFaction || enemy.Faction == FactionId.Neutral) continue;
                if (enemy.EntityTransform == null) continue;

                Vector3 ePos = enemy.EntityTransform.position;
                bool spotted = enemy.Category != UnitCategory.InfantrySquad;
                if (!spotted)
                {
                    for (int j = 0; j < entities.Count; j++)
                    {
                        IPossessableEntity fr = entities[j];
                        if (fr == null || !fr.IsAlive || fr.Faction != bm.PlayerFaction || fr.EntityTransform == null) continue;
                        if ((fr.EntityTransform.position - ePos).sqrMagnitude <= 320f * 320f)
                        {
                            spotted = true;
                            break;
                        }
                    }
                }

                if (spotted)
                {
                    markers.Add(new HudMapMarker(
                        enemy.RuntimeUnitId,
                        enemy.Faction,
                        enemy.Category,
                        new Vec3(ePos.x, ePos.y, ePos.z),
                        false,
                        false));
                }
            }

            return markers;
        }

        public List<HudOverheadMarker> GetOverheadMarkers()
        {
            var result = new List<HudOverheadMarker>(28);
            var bm = NomonhanBattleManager.Instance;
            Camera cam = Camera.main;
            if (bm == null || cam == null || bm.PlayerFaction == FactionId.Neutral)
            {
                return result;
            }

            IPossessableEntity activeEnt = bm.GetActiveEntity();
            int activeId = activeEnt != null ? activeEnt.RuntimeUnitId : -1;
            int? playerSquadId = activeEnt != null ? activeEnt.SquadId : null;
            Vector3 camPos = cam.transform.position;

            List<IPossessableEntity> entities = bm.GetAllEntities();
            if (entities == null) return result;

            for (int i = 0; i < entities.Count; i++)
            {
                IPossessableEntity e = entities[i];
                if (e == null || !e.IsAlive || e.RuntimeUnitId == activeId || e.EntityTransform == null)
                {
                    continue;
                }

                bool isFriendly = e.Faction == bm.PlayerFaction;
                float heightOffset = e.Category == UnitCategory.InfantrySquad ? 2.15f : 2.65f;
                Vector3 worldAnchor = e.EntityTransform.position + Vector3.up * heightOffset;
                float dist = Vector3.Distance(camPos, worldAnchor);

                float maxDist = e.Category == UnitCategory.InfantrySquad
                    ? (isFriendly ? 240f : 220f)
                    : (isFriendly ? 460f : 420f);
                if (dist > maxDist || dist < 1.5f)
                {
                    continue;
                }

                Vector3 vp = cam.WorldToViewportPoint(worldAnchor);
                if (vp.z <= 0.5f || vp.x < 0.03f || vp.x > 0.97f || vp.y < 0.04f || vp.y > 0.95f)
                {
                    continue;
                }

                bool isSameSquad = isFriendly && playerSquadId.HasValue && e.SquadId.HasValue && e.SquadId.Value == playerSquadId.Value;
                string tag;
                switch (e.Category)
                {
                    case UnitCategory.Tank: tag = isFriendly ? "友军战车" : "敌战车"; break;
                    case UnitCategory.ArmoredCar: tag = isFriendly ? "友军装甲车" : "敌装甲车"; break;
                    case UnitCategory.FieldArtillery: tag = isFriendly ? "友军火炮" : "敌火炮"; break;
                    case UnitCategory.Aircraft: tag = isFriendly ? "友军战机" : "敌战机"; break;
                    default: tag = isSameSquad ? "班组" : (isFriendly ? "友军" : "敌兵"); break;
                }

                result.Add(new HudOverheadMarker
                {
                    UnitId = e.RuntimeUnitId,
                    Category = e.Category,
                    ViewportX = vp.x,
                    ViewportY = vp.y,
                    DistanceMeters = dist,
                    Health01 = e.MaxHealth > 0f ? Mathf.Clamp01(e.Health / e.MaxHealth) : 1f,
                    IsFriendly = isFriendly,
                    IsSameSquad = isSameSquad,
                    ShortTag = tag
                });
            }

            result.Sort((a, b) => a.DistanceMeters.CompareTo(b.DistanceMeters));
            if (result.Count > 28)
            {
                result.RemoveRange(28, result.Count - 28);
            }
            return result;
        }

        public List<HudSquadMemberInfo> GetPlayerSquadRoster()
        {
            var list = new List<HudSquadMemberInfo>(10);
            var bm = NomonhanBattleManager.Instance;
            if (bm == null) return list;

            SoldierController activeSoldier = bm.GetActiveEntity() as SoldierController;
            if (activeSoldier == null || activeSoldier.OwningSquad == null) return list;

            var members = activeSoldier.OwningSquad.Members;
            for (int i = 0; i < members.Count; i++)
            {
                SoldierController m = members[i];
                if (m == null || !m.IsAlive) continue;
                list.Add(new HudSquadMemberInfo
                {
                    UnitId = m.RuntimeUnitId,
                    Role = m.MemberRole,
                    RoleLabel = SquadController.GetRoleDisplayName(m.MemberRole),
                    Health01 = m.MaxHealth > 0f ? Mathf.Clamp01(m.Health / m.MaxHealth) : 1f,
                    IsPlayer = m == activeSoldier
                });
            }
            return list;
        }

        public List<RuntimeUnitRecord> GetDeathTakeoverCandidates()
        {
            var bm = NomonhanBattleManager.Instance;
            return bm != null ? bm.GetPlayerTakeoverCandidates() : new List<RuntimeUnitRecord>();
        }

        public BattleMapType SelectedMapType { get; set; } = BattleMapType.KhalkhinGolSteppe;

        public void SelectFactionAndStart(FactionId faction)
        {
            var bm = NomonhanBattleManager.Instance;
            if (bm != null)
            {
                var boot = NomonhanCampaignBootstrapper.Instance;
                if (SelectedMapType == BattleMapType.HailarUrban && boot != null && boot.TerrainGenerator != null)
                {
                    boot.TerrainGenerator.SwitchToUrbanBattlefield();
                    if (boot.UiRoot != null)
                    {
                        Texture2D urbanTex = boot.TerrainGenerator.UrbanTacticalMapTexture;
                        if (urbanTex != null)
                        {
                            if (boot.UiRoot.DeploymentMapScreen != null) boot.UiRoot.DeploymentMapScreen.SetMapTexture(urbanTex);
                            if (boot.UiRoot.CombatHudView != null) boot.UiRoot.CombatHudView.SetMinimapTexture(urbanTex);
                        }
                        if (boot.UiRoot.DeploymentMapScreen != null)
                        {
                            boot.UiRoot.DeploymentMapScreen.RefreshMapLandmarksForMap(BattleMapType.HailarUrban);
                        }
                    }
                }
                else if (boot != null && boot.UiRoot != null && boot.UiRoot.DeploymentMapScreen != null)
                {
                    boot.UiRoot.DeploymentMapScreen.RefreshMapLandmarksForMap(BattleMapType.KhalkhinGolSteppe);
                }
                bm.InitializeCampaign(faction, SelectedMapType);
            }
        }

        public bool RequestDeployUnit(UnitCategory category, string definitionId, string sectorId)
        {
            var bm = NomonhanBattleManager.Instance;
            return bm != null && bm.DeployPlayerUnit(category, definitionId, sectorId);
        }

        public bool RequestPossessUnit(int runtimeUnitId)
        {
            var bm = NomonhanBattleManager.Instance;
            return bm != null && bm.PossessExistingUnit(runtimeUnitId);
        }

        public bool RequestPossessNearestOnDeath()
        {
            var bm = NomonhanBattleManager.Instance;
            return bm != null && bm.PossessNearestFriendlyOnDeath();
        }

        public void RequestSquadOrder(SquadOrderType order)
        {
            var bm = NomonhanBattleManager.Instance;
            if (bm != null)
            {
                Vector3 targetPos = Vector3.zero;
                IPossessableEntity active = bm.GetActiveEntity();
                if (active != null && active.EntityTransform != null)
                {
                    targetPos = active.EntityTransform.position + active.EntityTransform.forward * 45f;
                }
                bm.IssuePlayerSquadOrder(order, targetPos);
            }
        }

        public void RequestRestartBattle()
        {
            var bm = NomonhanBattleManager.Instance;
            if (bm != null)
            {
                bm.RestartBattle();
            }
        }
    }
}
