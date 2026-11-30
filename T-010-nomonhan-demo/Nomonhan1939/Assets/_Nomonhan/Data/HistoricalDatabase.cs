using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

namespace Nomonhan.Data
{
    /// <summary>
    /// Pure C# historical database loader and validator for 1939 Khalkhin Gol data tables.
    /// Validates required vehicle/weapon/shell/artillery/aircraft/squad/sector IDs and verifies referential integrity.
    /// </summary>
    public sealed class HistoricalDatabase
    {
        public Dictionary<string, WeaponDefinition> Weapons { get; } = new Dictionary<string, WeaponDefinition>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, ShellDefinition> Shells { get; } = new Dictionary<string, ShellDefinition>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, VehicleDefinition> Vehicles { get; } = new Dictionary<string, VehicleDefinition>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, ArtilleryDefinition> Artillery { get; } = new Dictionary<string, ArtilleryDefinition>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, AircraftDefinition> Aircraft { get; } = new Dictionary<string, AircraftDefinition>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, SquadLoadoutDefinition> Squads { get; } = new Dictionary<string, SquadLoadoutDefinition>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, SectorDefinition> Sectors { get; } = new Dictionary<string, SectorDefinition>(StringComparer.OrdinalIgnoreCase);

        public static HistoricalDatabase LoadFromDirectory(string dataDir)
        {
            if (string.IsNullOrEmpty(dataDir))
                throw new ArgumentNullException(nameof(dataDir));

            if (!Directory.Exists(dataDir))
                throw new DirectoryNotFoundException("Historical data directory not found: " + dataDir);

            var db = new HistoricalDatabase();

            string weaponsPath = Path.Combine(dataDir, "weapons.json");
            if (File.Exists(weaponsPath))
                LoadWeapons(db, File.ReadAllText(weaponsPath));

            string shellsPath = Path.Combine(dataDir, "shells.json");
            if (File.Exists(shellsPath))
                LoadShells(db, File.ReadAllText(shellsPath));

            string vehiclesPath = Path.Combine(dataDir, "vehicles.json");
            if (File.Exists(vehiclesPath))
                LoadVehicles(db, File.ReadAllText(vehiclesPath));

            string artPath = Path.Combine(dataDir, "artillery.json");
            if (File.Exists(artPath))
                LoadArtillery(db, File.ReadAllText(artPath));

            string airPath = Path.Combine(dataDir, "aircraft.json");
            if (File.Exists(airPath))
                LoadAircraft(db, File.ReadAllText(airPath));

            string squadsPath = Path.Combine(dataDir, "squads.json");
            if (File.Exists(squadsPath))
                LoadSquads(db, File.ReadAllText(squadsPath));

            string sectorsPath = Path.Combine(dataDir, "sectors.json");
            if (File.Exists(sectorsPath))
                LoadSectors(db, File.ReadAllText(sectorsPath));

            return db;
        }

        private static void LoadWeapons(HistoricalDatabase db, string json)
        {
            var list = SimpleJson.ParseArray(json);
            if (list == null) return;

            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object> dict)) continue;
                var def = new WeaponDefinition
                {
                    Id = SimpleJson.GetString(dict, "id"),
                    Name = SimpleJson.GetString(dict, "name"),
                    Faction = SimpleJson.GetString(dict, "faction"),
                    Category = SimpleJson.GetString(dict, "category"),
                    CaliberMm = SimpleJson.GetFloat(dict, "caliberMm"),
                    MuzzleVelocityMs = SimpleJson.GetFloat(dict, "muzzleVelocityMs"),
                    FireRateRpm = SimpleJson.GetFloat(dict, "fireRateRpm"),
                    MagazineCapacity = SimpleJson.GetInt(dict, "magazineCapacity"),
                    ReloadTimeSec = SimpleJson.GetFloat(dict, "reloadTimeSec"),
                    EffectiveRangeMeters = SimpleJson.GetFloat(dict, "effectiveRangeMeters"),
                    AmmoType = SimpleJson.GetString(dict, "ammoType"),
                    IsIndirectFire = SimpleJson.GetBool(dict, "isIndirectFire")
                };
                if (!string.IsNullOrEmpty(def.Id))
                    db.Weapons[def.Id] = def;
            }
        }

        private static void LoadShells(HistoricalDatabase db, string json)
        {
            var list = SimpleJson.ParseArray(json);
            if (list == null) return;

            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object> dict)) continue;
                var def = new ShellDefinition
                {
                    Id = SimpleJson.GetString(dict, "id"),
                    Name = SimpleJson.GetString(dict, "name"),
                    Faction = SimpleJson.GetString(dict, "faction"),
                    ShellType = SimpleJson.GetString(dict, "shellType"),
                    CaliberMm = SimpleJson.GetFloat(dict, "caliberMm"),
                    MuzzleVelocityMs = SimpleJson.GetFloat(dict, "muzzleVelocityMs"),
                    PenAt100mMm = SimpleJson.GetFloat(dict, "penAt100mMm"),
                    PenAt500mMm = SimpleJson.GetFloat(dict, "penAt500mMm"),
                    PenAt1000mMm = SimpleJson.GetFloat(dict, "penAt1000mMm"),
                    BlastRadiusMeters = SimpleJson.GetFloat(dict, "blastRadiusMeters"),
                    BaseDamage = SimpleJson.GetFloat(dict, "baseDamage"),
                    ReloadTimeSec = SimpleJson.GetFloat(dict, "reloadTimeSec")
                };
                if (!string.IsNullOrEmpty(def.Id))
                    db.Shells[def.Id] = def;
            }
        }

        private static void LoadVehicles(HistoricalDatabase db, string json)
        {
            var list = SimpleJson.ParseArray(json);
            if (list == null) return;

            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object> dict)) continue;
                var def = new VehicleDefinition
                {
                    Id = SimpleJson.GetString(dict, "id"),
                    Name = SimpleJson.GetString(dict, "name"),
                    Faction = SimpleJson.GetString(dict, "faction"),
                    VehicleType = SimpleJson.GetString(dict, "vehicleType"),
                    ArmorFrontMm = SimpleJson.GetFloat(dict, "armorFrontMm"),
                    ArmorSideMm = SimpleJson.GetFloat(dict, "armorSideMm"),
                    ArmorRearMm = SimpleJson.GetFloat(dict, "armorRearMm"),
                    ArmorTopMm = SimpleJson.GetFloat(dict, "armorTopMm"),
                    ArmorTurretFrontMm = SimpleJson.GetFloat(dict, "armorTurretFrontMm"),
                    ArmorTurretSideMm = SimpleJson.GetFloat(dict, "armorTurretSideMm"),
                    CrewSeats = SimpleJson.GetStringList(dict, "crewSeats"),
                    TurretTraverseDegPerSec = SimpleJson.GetFloat(dict, "turretTraverseDegPerSec"),
                    GunElevationMinDeg = SimpleJson.GetFloat(dict, "gunElevationMinDeg"),
                    GunElevationMaxDeg = SimpleJson.GetFloat(dict, "gunElevationMaxDeg"),
                    ReloadSec = SimpleJson.GetFloat(dict, "reloadSec"),
                    TopSpeedKmh = SimpleJson.GetFloat(dict, "topSpeedKmh"),
                    MainShellIds = SimpleJson.GetStringList(dict, "mainShellIds"),
                    CoaxialMgId = SimpleJson.GetString(dict, "coaxialMgId"),
                    TicketCost = SimpleJson.GetInt(dict, "ticketCost")
                };
                if (!string.IsNullOrEmpty(def.Id))
                    db.Vehicles[def.Id] = def;
            }
        }

        private static void LoadArtillery(HistoricalDatabase db, string json)
        {
            var list = SimpleJson.ParseArray(json);
            if (list == null) return;

            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object> dict)) continue;
                var def = new ArtilleryDefinition
                {
                    Id = SimpleJson.GetString(dict, "id"),
                    Name = SimpleJson.GetString(dict, "name"),
                    Faction = SimpleJson.GetString(dict, "faction"),
                    ArtilleryType = SimpleJson.GetString(dict, "artilleryType"),
                    CaliberMm = SimpleJson.GetFloat(dict, "caliberMm"),
                    MuzzleVelocityMs = SimpleJson.GetFloat(dict, "muzzleVelocityMs"),
                    TraverseRangeDeg = SimpleJson.GetFloat(dict, "traverseRangeDeg"),
                    ElevationMinDeg = SimpleJson.GetFloat(dict, "elevationMinDeg"),
                    ElevationMaxDeg = SimpleJson.GetFloat(dict, "elevationMaxDeg"),
                    SupportsDirectFire = SimpleJson.GetBool(dict, "supportsDirectFire"),
                    SupportsIndirectFire = SimpleJson.GetBool(dict, "supportsIndirectFire"),
                    ReloadSec = SimpleJson.GetFloat(dict, "reloadSec"),
                    CompatibleShellIds = SimpleJson.GetStringList(dict, "compatibleShellIds"),
                    TicketCost = SimpleJson.GetInt(dict, "ticketCost")
                };
                if (!string.IsNullOrEmpty(def.Id))
                    db.Artillery[def.Id] = def;
            }
        }

        private static void LoadAircraft(HistoricalDatabase db, string json)
        {
            var list = SimpleJson.ParseArray(json);
            if (list == null) return;

            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object> dict)) continue;
                var def = new AircraftDefinition
                {
                    Id = SimpleJson.GetString(dict, "id"),
                    Name = SimpleJson.GetString(dict, "name"),
                    Faction = SimpleJson.GetString(dict, "faction"),
                    AircraftType = SimpleJson.GetString(dict, "aircraftType"),
                    MaxSpeedKmh = SimpleJson.GetFloat(dict, "maxSpeedKmh"),
                    TurnTimeSec = SimpleJson.GetFloat(dict, "turnTimeSec"),
                    GunCount = SimpleJson.GetInt(dict, "gunCount"),
                    GunCaliberMm = SimpleJson.GetFloat(dict, "gunCaliberMm"),
                    BombCount = SimpleJson.GetInt(dict, "bombCount"),
                    BombShellId = SimpleJson.GetString(dict, "bombShellId"),
                    TicketCost = SimpleJson.GetInt(dict, "ticketCost")
                };
                if (!string.IsNullOrEmpty(def.Id))
                    db.Aircraft[def.Id] = def;
            }
        }

        private static void LoadSquads(HistoricalDatabase db, string json)
        {
            var list = SimpleJson.ParseArray(json);
            if (list == null) return;

            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object> dict)) continue;
                var def = new SquadLoadoutDefinition
                {
                    Id = SimpleJson.GetString(dict, "id"),
                    Name = SimpleJson.GetString(dict, "name"),
                    Faction = SimpleJson.GetString(dict, "faction"),
                    SquadSize = SimpleJson.GetInt(dict, "squadSize"),
                    WeaponIds = SimpleJson.GetStringList(dict, "weaponIds"),
                    TicketCost = SimpleJson.GetInt(dict, "ticketCost")
                };
                if (!string.IsNullOrEmpty(def.Id))
                    db.Squads[def.Id] = def;
            }
        }

        private static void LoadSectors(HistoricalDatabase db, string json)
        {
            var list = SimpleJson.ParseArray(json);
            if (list == null) return;

            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object> dict)) continue;
                var def = new SectorDefinition
                {
                    Id = SimpleJson.GetString(dict, "id"),
                    Name = SimpleJson.GetString(dict, "name"),
                    CenterX = SimpleJson.GetFloat(dict, "centerX"),
                    CenterY = SimpleJson.GetFloat(dict, "centerY"),
                    CenterZ = SimpleJson.GetFloat(dict, "centerZ"),
                    Radius = SimpleJson.GetFloat(dict, "radius"),
                    CaptureTimeSec = SimpleJson.GetInt(dict, "captureTimeSec"),
                    TicketValue = SimpleJson.GetInt(dict, "ticketValue")
                };
                if (!string.IsNullOrEmpty(def.Id))
                    db.Sectors[def.Id] = def;
            }
        }

        /// <summary>
        /// Validates historical authenticity, completeness, and referential integrity of loaded data.
        /// Returns a list of validation error messages (empty if valid).
        /// </summary>
        public List<string> Validate()
        {
            var errors = new List<string>();

            // Required Weapons
            string[] requiredWeapons = new[]
            {
                "ija_type38_rifle", "ija_type96_lmg", "ija_type92_hmg", "ija_type89_discharger",
                "ussr_mosin_m9130", "ussr_dp27_lmg", "ussr_maxim_m1910"
            };
            foreach (var req in requiredWeapons)
            {
                if (!Weapons.ContainsKey(req))
                    errors.Add($"Missing required weapon: {req}");
            }

            // Required Shells
            string[] requiredShells = new[]
            {
                "shell_ija_37mm_ap", "shell_ija_37mm_he",
                "shell_ija_57mm_ap", "shell_ija_57mm_he",
                "shell_ija_75mm_ap", "shell_ija_75mm_he",
                "shell_ija_50mm_mortar", "bomb_ija_25kg",
                "shell_ussr_45mm_ap", "shell_ussr_45mm_he",
                "shell_ussr_76mm_ap", "shell_ussr_76mm_he",
                "bomb_ussr_50kg"
            };
            foreach (var req in requiredShells)
            {
                if (!Shells.ContainsKey(req))
                    errors.Add($"Missing required shell: {req}");
            }

            // Required Vehicles
            string[] requiredVehicles = new[]
            {
                "ija_type95_hago", "ija_type97_chiha",
                "ussr_bt7_1937", "ussr_t26_1933", "ussr_ba10_ac"
            };
            foreach (var req in requiredVehicles)
            {
                if (!Vehicles.ContainsKey(req))
                    errors.Add($"Missing required vehicle: {req}");
            }

            // Required Artillery
            string[] requiredArtillery = new[]
            {
                "ija_type94_37mm_at", "ija_type90_75mm_field",
                "ussr_m1937_45mm_at", "ussr_m1936_76mm_f22"
            };
            foreach (var req in requiredArtillery)
            {
                if (!Artillery.ContainsKey(req))
                    errors.Add($"Missing required artillery: {req}");
            }

            // Required Aircraft
            string[] requiredAircraft = new[]
            {
                "ija_ki27_nate", "ussr_i16_type10"
            };
            foreach (var req in requiredAircraft)
            {
                if (!Aircraft.ContainsKey(req))
                    errors.Add($"Missing required aircraft: {req}");
            }

            // Required Squads
            string[] requiredSquads = new[]
            {
                "ija_rifle_squad_23rd", "ija_hmg_section",
                "ussr_rifle_squad_1st", "ussr_maxim_section"
            };
            foreach (var req in requiredSquads)
            {
                if (!Squads.ContainsKey(req))
                    errors.Add($"Missing required squad: {req}");
            }

            // Required Sectors
            string[] requiredSectors = new[]
            {
                "sector_khalkhin_ford", "sector_bain_tsagan", "sector_nomonhan_dunes"
            };
            foreach (var req in requiredSectors)
            {
                if (!Sectors.ContainsKey(req))
                    errors.Add($"Missing required sector: {req}");
            }

            // Validate Weapon stats
            foreach (var kvp in Weapons)
            {
                var w = kvp.Value;
                if (w.CaliberMm <= 0) errors.Add($"Weapon {w.Id}: CaliberMm must be positive");
                if (w.MuzzleVelocityMs <= 0) errors.Add($"Weapon {w.Id}: MuzzleVelocityMs must be positive");
                if (w.FireRateRpm <= 0) errors.Add($"Weapon {w.Id}: FireRateRpm must be positive");
                if (w.MagazineCapacity <= 0) errors.Add($"Weapon {w.Id}: MagazineCapacity must be positive");
                if (w.ReloadTimeSec <= 0) errors.Add($"Weapon {w.Id}: ReloadTimeSec must be positive");
                if (w.EffectiveRangeMeters <= 0) errors.Add($"Weapon {w.Id}: EffectiveRangeMeters must be positive");
            }

            // Validate Shell stats
            foreach (var kvp in Shells)
            {
                var s = kvp.Value;
                if (s.CaliberMm <= 0) errors.Add($"Shell {s.Id}: CaliberMm must be positive");
                if (s.BaseDamage <= 0) errors.Add($"Shell {s.Id}: BaseDamage must be positive");
                if (s.ReloadTimeSec <= 0) errors.Add($"Shell {s.Id}: ReloadTimeSec must be positive");
            }

            // Validate Vehicles & cross-references
            foreach (var kvp in Vehicles)
            {
                var v = kvp.Value;
                if (v.ArmorFrontMm <= 0) errors.Add($"Vehicle {v.Id}: ArmorFrontMm must be positive");
                if (v.TopSpeedKmh <= 0) errors.Add($"Vehicle {v.Id}: TopSpeedKmh must be positive");
                if (v.TicketCost <= 0) errors.Add($"Vehicle {v.Id}: TicketCost must be positive");
                if (v.MainShellIds == null || v.MainShellIds.Count == 0)
                    errors.Add($"Vehicle {v.Id}: MainShellIds cannot be empty");
                else
                {
                    foreach (var shellId in v.MainShellIds)
                    {
                        if (!Shells.ContainsKey(shellId))
                            errors.Add($"Vehicle {v.Id} references unknown shell ID: {shellId}");
                    }
                }

                if (!string.IsNullOrEmpty(v.CoaxialMgId) && !Weapons.ContainsKey(v.CoaxialMgId))
                {
                    errors.Add($"Vehicle {v.Id} references unknown coaxial MG ID: {v.CoaxialMgId}");
                }
            }

            // Validate Artillery & cross-references
            foreach (var kvp in Artillery)
            {
                var a = kvp.Value;
                if (a.CaliberMm <= 0) errors.Add($"Artillery {a.Id}: CaliberMm must be positive");
                if (a.ReloadSec <= 0) errors.Add($"Artillery {a.Id}: ReloadSec must be positive");
                if (a.TicketCost <= 0) errors.Add($"Artillery {a.Id}: TicketCost must be positive");
                if (a.CompatibleShellIds == null || a.CompatibleShellIds.Count == 0)
                    errors.Add($"Artillery {a.Id}: CompatibleShellIds cannot be empty");
                else
                {
                    foreach (var shellId in a.CompatibleShellIds)
                    {
                        if (!Shells.ContainsKey(shellId))
                            errors.Add($"Artillery {a.Id} references unknown shell ID: {shellId}");
                    }
                }
            }

            // Validate Aircraft & cross-references
            foreach (var kvp in Aircraft)
            {
                var ac = kvp.Value;
                if (ac.MaxSpeedKmh <= 0) errors.Add($"Aircraft {ac.Id}: MaxSpeedKmh must be positive");
                if (ac.TicketCost <= 0) errors.Add($"Aircraft {ac.Id}: TicketCost must be positive");
                if (!string.IsNullOrEmpty(ac.BombShellId) && !Shells.ContainsKey(ac.BombShellId))
                    errors.Add($"Aircraft {ac.Id} references unknown bomb shell ID: {ac.BombShellId}");
            }

            // Validate Squads & cross-references
            foreach (var kvp in Squads)
            {
                var sq = kvp.Value;
                if (sq.SquadSize <= 0) errors.Add($"Squad {sq.Id}: SquadSize must be positive");
                if (sq.TicketCost <= 0) errors.Add($"Squad {sq.Id}: TicketCost must be positive");
                if (sq.WeaponIds == null || sq.WeaponIds.Count == 0)
                    errors.Add($"Squad {sq.Id}: WeaponIds cannot be empty");
                else
                {
                    foreach (var wId in sq.WeaponIds)
                    {
                        if (!Weapons.ContainsKey(wId))
                            errors.Add($"Squad {sq.Id} references unknown weapon ID: {wId}");
                    }
                }
            }

            // Validate Sectors
            foreach (var kvp in Sectors)
            {
                var sec = kvp.Value;
                if (sec.Radius <= 0) errors.Add($"Sector {sec.Id}: Radius must be positive");
                if (sec.CaptureTimeSec <= 0) errors.Add($"Sector {sec.Id}: CaptureTimeSec must be positive");
                if (sec.TicketValue <= 0) errors.Add($"Sector {sec.Id}: TicketValue must be positive");
            }

            return errors;
        }
    }
}
