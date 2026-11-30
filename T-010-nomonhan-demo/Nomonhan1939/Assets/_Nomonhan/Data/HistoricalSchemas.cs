using System;
using System.Collections.Generic;

namespace Nomonhan.Data
{
    /// <summary>
    /// Historical schemas representing units, weapons, ordnance, and sectors for the 1939 Khalkhin Gol battle.
    /// Pure POCO classes without UnityEngine dependencies.
    /// Uses string Faction ("IJA" / "USSR") for clean decoupled schema compatibility.
    /// </summary>
    public sealed class WeaponDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Faction { get; set; } = string.Empty; // "IJA" or "USSR"
        public string Category { get; set; } = string.Empty; // "Rifle", "LMG", "HMG", "GrenadeDischarger"
        public float CaliberMm { get; set; }
        public float MuzzleVelocityMs { get; set; }
        public float FireRateRpm { get; set; }
        public int MagazineCapacity { get; set; }
        public float ReloadTimeSec { get; set; }
        public float EffectiveRangeMeters { get; set; }
        public string AmmoType { get; set; } = string.Empty;
        public bool IsIndirectFire { get; set; }
    }

    public sealed class ShellDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Faction { get; set; } = string.Empty; // "IJA" or "USSR"
        public string ShellType { get; set; } = string.Empty; // "AP", "HE", "MortarHE", "AerialBomb"
        public float CaliberMm { get; set; }
        public float MuzzleVelocityMs { get; set; }
        public float PenAt100mMm { get; set; }
        public float PenAt500mMm { get; set; }
        public float PenAt1000mMm { get; set; }
        public float BlastRadiusMeters { get; set; }
        public float BaseDamage { get; set; }
        public float ReloadTimeSec { get; set; }
    }

    public sealed class VehicleDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Faction { get; set; } = string.Empty; // "IJA" or "USSR"
        public string VehicleType { get; set; } = string.Empty; // "Tank", "ArmoredCar"
        public float ArmorFrontMm { get; set; }
        public float ArmorSideMm { get; set; }
        public float ArmorRearMm { get; set; }
        public float ArmorTopMm { get; set; }
        public float ArmorTurretFrontMm { get; set; }
        public float ArmorTurretSideMm { get; set; }
        public List<string> CrewSeats { get; set; } = new List<string>(); // "Driver", "Gunner", "Commander"
        public float TurretTraverseDegPerSec { get; set; }
        public float GunElevationMinDeg { get; set; }
        public float GunElevationMaxDeg { get; set; }
        public float ReloadSec { get; set; }
        public float TopSpeedKmh { get; set; }
        public List<string> MainShellIds { get; set; } = new List<string>();
        public string CoaxialMgId { get; set; } = string.Empty;
        public int TicketCost { get; set; }
    }

    public sealed class ArtilleryDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Faction { get; set; } = string.Empty; // "IJA" or "USSR"
        public string ArtilleryType { get; set; } = string.Empty; // "AntiTankGun", "FieldGun"
        public float CaliberMm { get; set; }
        public float MuzzleVelocityMs { get; set; }
        public float TraverseRangeDeg { get; set; }
        public float ElevationMinDeg { get; set; }
        public float ElevationMaxDeg { get; set; }
        public bool SupportsDirectFire { get; set; }
        public bool SupportsIndirectFire { get; set; }
        public float ReloadSec { get; set; }
        public List<string> CompatibleShellIds { get; set; } = new List<string>();
        public int TicketCost { get; set; }
    }

    public sealed class AircraftDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Faction { get; set; } = string.Empty; // "IJA" or "USSR"
        public string AircraftType { get; set; } = string.Empty; // "Fighter", "Bomber"
        public float MaxSpeedKmh { get; set; }
        public float TurnTimeSec { get; set; }
        public int GunCount { get; set; }
        public float GunCaliberMm { get; set; }
        public int BombCount { get; set; }
        public string BombShellId { get; set; } = string.Empty;
        public int TicketCost { get; set; }
    }

    public sealed class SquadLoadoutDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Faction { get; set; } = string.Empty; // "IJA" or "USSR"
        public int SquadSize { get; set; }
        public List<string> WeaponIds { get; set; } = new List<string>();
        public int TicketCost { get; set; }
    }

    public sealed class SectorDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public float CenterX { get; set; }
        public float CenterY { get; set; }
        public float CenterZ { get; set; }
        public float Radius { get; set; }
        public int CaptureTimeSec { get; set; }
        public int TicketValue { get; set; }
    }
}
