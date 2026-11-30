using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Data;

namespace Nomonhan.UI
{
    /// <summary>
    /// Telemetry data collected from the currently possessed player unit or active state.
    /// Pure data transfer object consumed by CombatHudView and related overlays.
    /// </summary>
    public sealed class HudPlayerTelemetry
    {
        public bool HasAlivePlayerUnit;
        public bool IsDeathReplayPlaying;
        public int UnitId;
        public FactionId Faction;
        public UnitCategory Category;
        public string DeploymentHint = string.Empty;
        public string UnitDisplayName = string.Empty;
        public string WeaponOrShellName = string.Empty;
        public AmmoShellType ShellType;
        public int CurrentAmmo;
        public int MaxAmmo;
        public int BombsRemaining;
        public bool IsReloading;
        public float ReloadProgress01;
        public float Health;
        public float MaxHealth;
        public float Suppression01;
        public CrewSeatRole ActiveSeat;
        public SquadOrderType ActiveSquadOrder;
        public int SquadAliveCount;
        public float SpeedKmh;
        public float AltitudeMeters;
        public float TurretYawDeg;
        public float GunPitchDeg;
        public float IndirectRangeOrElev;
        public bool IsIndirectFireMode;
        public bool EngineDamaged;
        public bool MobilityDamaged;
        public bool TurretDamaged;
        public SquadMemberRole MemberRole;
        public bool IsSquadLeader;
        public int MedkitsRemaining;
        public int GrenadesRemaining;
    }

    /// <summary>
    /// Live squad member entry for the HUD squad roster & live switching.
    /// </summary>
    public struct HudSquadMemberInfo
    {
        public int UnitId;
        public SquadMemberRole Role;
        public string RoleLabel;
        public float Health01;
        public bool IsPlayer;
    }

    /// <summary>
    /// Minimap / tactical deployment map marker representing a unit in world space.
    /// </summary>
    public struct HudMapMarker
    {
        public int UnitId;
        public FactionId Faction;
        public UnitCategory Category;
        public Vec3 WorldPos;
        public bool IsPlayer;
        public bool IsSameSquad;

        public HudMapMarker(
            int unitId,
            FactionId faction,
            UnitCategory category,
            Vec3 worldPos,
            bool isPlayer = false,
            bool isSameSquad = false)
        {
            UnitId = unitId;
            Faction = faction;
            Category = category;
            WorldPos = worldPos;
            IsPlayer = isPlayer;
            IsSameSquad = isSameSquad;
        }
    }

    /// <summary>
    /// Screen-projected 3D-to-2D tactical overhead marker for friendlies and spotted enemies.
    /// </summary>
    public struct HudOverheadMarker
    {
        public int UnitId;
        public UnitCategory Category;
        public float ViewportX;
        public float ViewportY;
        public float DistanceMeters;
        public float Health01;
        public bool IsFriendly;
        public bool IsSameSquad;
        public string ShortTag;
    }

    /// <summary>
    /// Decoupled bridge interface between gameplay runtime and UI/HUD presentation layer.
    /// Allows Nomonhan.UI to compile and test with zero direct references to Nomonhan.Gameplay!
    /// </summary>
    public interface IBattleHudBridge
    {
        /// <summary>
        /// Player's chosen faction (IJA or USSR), or Neutral if not yet chosen.
        /// </summary>
        FactionId SelectedFaction { get; }
        BattleMapType SelectedMapType { get; set; }

        /// <summary>
        /// True if the faction has been chosen and the battle simulation has started.
        /// </summary>
        bool IsCampaignStarted { get; }

        /// <summary>
        /// Historical specifications database containing weapons, shells, vehicles, aircraft, and sectors.
        /// </summary>
        HistoricalDatabase Database { get; }

        /// <summary>
        /// Master battle director managing tickets, capture sector states, and victory conditions.
        /// </summary>
        BattleDirector Director { get; }

        /// <summary>
        /// Fetches the live telemetry snapshot for the active possessed player unit.
        /// </summary>
        HudPlayerTelemetry GetPlayerTelemetry();

        /// <summary>
        /// Fetches map marker representations of all active friendly units on the battlefield.
        /// </summary>
        List<HudMapMarker> GetFriendlyMapMarkers();

        /// <summary>
        /// Fetches map markers for spotted enemy units near friendly forces.
        /// </summary>
        List<HudMapMarker> GetEnemySpottedMapMarkers();

        /// <summary>
        /// Fetches viewport-projected overhead tactical markers for friendlies and spotted enemies.
        /// </summary>
        List<HudOverheadMarker> GetOverheadMarkers();

        /// <summary>
        /// Fetches alive members of the player's current infantry squad for live switching.
        /// </summary>
        List<HudSquadMemberInfo> GetPlayerSquadRoster();

        /// <summary>
        /// Fetches potential friendly unit candidates for seamless death takeover possession.
        /// </summary>
        List<RuntimeUnitRecord> GetDeathTakeoverCandidates();

        /// <summary>
        /// Selects the campaign faction (IJA or USSR) and launches the battle.
        /// </summary>
        void SelectFactionAndStart(FactionId faction);

        /// <summary>
        /// Requests spawning or deploying a unit of the given category and definition into a target sector.
        /// </summary>
        bool RequestDeployUnit(UnitCategory category, string definitionId, string sectorId);

        /// <summary>
        /// Requests possessing a specific active runtime unit by its unique runtimeUnitId.
        /// </summary>
        bool RequestPossessUnit(int runtimeUnitId);

        /// <summary>
        /// Requests taking over the nearest alive friendly unit immediately upon player death (0 tickets cost).
        /// </summary>
        bool RequestPossessNearestOnDeath();

        /// <summary>
        /// Issues a squad tactical order (FollowLeader, AttackTarget, HoldPosition) to the player's squad.
        /// </summary>
        void RequestSquadOrder(SquadOrderType order);

        /// <summary>
        /// Requests resetting or restarting the battle match.
        /// </summary>
        void RequestRestartBattle();
    }
}
