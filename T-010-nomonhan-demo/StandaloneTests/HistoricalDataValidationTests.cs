using System;
using System.Collections.Generic;
using System.IO;
using Nomonhan.Data;

namespace Nomonhan.Tests.Standalone
{
    public class HistoricalDataValidationTests
    {
        [NomonhanTest("Loads StreamingAssets/NomonhanData and asserts db.Validate() reports zero errors")]
        public void TestHistoricalDatabaseLoadsAndValidatesCleanly()
        {
            string dataDir = TestEnvironment.ResolveDataDirectory();
            Assert.IsTrue(Directory.Exists(dataDir), "StreamingAssets data directory must exist at: " + dataDir);

            HistoricalDatabase db = HistoricalDatabase.LoadFromDirectory(dataDir);
            Assert.IsNotNull(db, "HistoricalDatabase instance must not be null");

            List<string> errors = db.Validate();
            Assert.IsNotNull(errors, "Validation result list must not be null");

            string errorSummary = errors.Count > 0 ? string.Join("\n - ", errors.ToArray()) : string.Empty;
            Assert.AreEqual(0, errors.Count, "Historical database validation failed with errors:\n - " + errorSummary);
        }

        [NomonhanTest("Verifies all required 1939 Imperial Japanese Army (IJA) historical weapons, vehicles, artillery, and aircraft exist")]
        public void TestRequiredHistoricalIjaEntriesExist()
        {
            string dataDir = TestEnvironment.ResolveDataDirectory();
            HistoricalDatabase db = HistoricalDatabase.LoadFromDirectory(dataDir);

            // Required IJA Weapons
            string[] requiredWeapons = new string[]
            {
                "ija_type38_rifle",
                "ija_type96_lmg",
                "ija_type92_hmg",
                "ija_type89_discharger"
            };

            foreach (string weaponId in requiredWeapons)
            {
                Assert.IsTrue(db.Weapons.ContainsKey(weaponId),
                    string.Format("Required IJA weapon '{0}' was not found in HistoricalDatabase", weaponId));
                Assert.AreEqual("IJA", db.Weapons[weaponId].Faction,
                    string.Format("Weapon '{0}' must have Faction set to 'IJA'", weaponId));
                Assert.Greater(db.Weapons[weaponId].CaliberMm, 0f, "Caliber must be > 0");
            }

            // Required IJA Vehicles (Tanks)
            string[] requiredVehicles = new string[]
            {
                "ija_type95_hago",
                "ija_type97_chiha"
            };

            foreach (string vehicleId in requiredVehicles)
            {
                Assert.IsTrue(db.Vehicles.ContainsKey(vehicleId),
                    string.Format("Required IJA vehicle '{0}' was not found in HistoricalDatabase", vehicleId));
                Assert.AreEqual("IJA", db.Vehicles[vehicleId].Faction,
                    string.Format("Vehicle '{0}' must have Faction set to 'IJA'", vehicleId));
                Assert.Greater(db.Vehicles[vehicleId].ArmorFrontMm, 0f, "Front armor must be > 0");
            }

            // Required IJA Artillery
            string[] requiredArtillery = new string[]
            {
                "ija_type94_37mm_at",
                "ija_type90_75mm_field"
            };

            foreach (string artId in requiredArtillery)
            {
                Assert.IsTrue(db.Artillery.ContainsKey(artId),
                    string.Format("Required IJA artillery '{0}' was not found in HistoricalDatabase", artId));
                Assert.AreEqual("IJA", db.Artillery[artId].Faction,
                    string.Format("Artillery '{0}' must have Faction set to 'IJA'", artId));
            }

            // Required IJA Aircraft
            string aircraftId = "ija_ki27_nate";
            Assert.IsTrue(db.Aircraft.ContainsKey(aircraftId),
                string.Format("Required IJA aircraft '{0}' was not found in HistoricalDatabase", aircraftId));
            Assert.AreEqual("IJA", db.Aircraft[aircraftId].Faction,
                string.Format("Aircraft '{0}' must have Faction set to 'IJA'", aircraftId));
        }

        [NomonhanTest("Verifies all required 1939 Red Army (USSR) historical weapons, vehicles, artillery, and aircraft exist")]
        public void TestRequiredHistoricalUssrEntriesExist()
        {
            string dataDir = TestEnvironment.ResolveDataDirectory();
            HistoricalDatabase db = HistoricalDatabase.LoadFromDirectory(dataDir);

            // Required USSR Weapons
            string[] requiredWeapons = new string[]
            {
                "ussr_mosin_m9130",
                "ussr_dp27_lmg",
                "ussr_maxim_m1910"
            };

            foreach (string weaponId in requiredWeapons)
            {
                Assert.IsTrue(db.Weapons.ContainsKey(weaponId),
                    string.Format("Required USSR weapon '{0}' was not found in HistoricalDatabase", weaponId));
                Assert.AreEqual("USSR", db.Weapons[weaponId].Faction,
                    string.Format("Weapon '{0}' must have Faction set to 'USSR'", weaponId));
                Assert.Greater(db.Weapons[weaponId].CaliberMm, 0f, "Caliber must be > 0");
            }

            // Required USSR Vehicles (Tanks & Armored Cars)
            string[] requiredVehicles = new string[]
            {
                "ussr_bt7_1937",
                "ussr_t26_1933",
                "ussr_ba10_ac"
            };

            foreach (string vehicleId in requiredVehicles)
            {
                Assert.IsTrue(db.Vehicles.ContainsKey(vehicleId),
                    string.Format("Required USSR vehicle '{0}' was not found in HistoricalDatabase", vehicleId));
                Assert.AreEqual("USSR", db.Vehicles[vehicleId].Faction,
                    string.Format("Vehicle '{0}' must have Faction set to 'USSR'", vehicleId));
                Assert.Greater(db.Vehicles[vehicleId].ArmorFrontMm, 0f, "Front armor must be > 0");
            }

            // Required USSR Artillery
            string[] requiredArtillery = new string[]
            {
                "ussr_m1937_45mm_at",
                "ussr_m1936_76mm_f22"
            };

            foreach (string artId in requiredArtillery)
            {
                Assert.IsTrue(db.Artillery.ContainsKey(artId),
                    string.Format("Required USSR artillery '{0}' was not found in HistoricalDatabase", artId));
                Assert.AreEqual("USSR", db.Artillery[artId].Faction,
                    string.Format("Artillery '{0}' must have Faction set to 'USSR'", artId));
            }

            // Required USSR Aircraft
            string aircraftId = "ussr_i16_type10";
            Assert.IsTrue(db.Aircraft.ContainsKey(aircraftId),
                string.Format("Required USSR aircraft '{0}' was not found in HistoricalDatabase", aircraftId));
            Assert.AreEqual("USSR", db.Aircraft[aircraftId].Faction,
                string.Format("Aircraft '{0}' must have Faction set to 'USSR'", aircraftId));
        }

        [NomonhanTest("Verifies all 3 historical capture sectors exist (Khalkhin Ford, Bain Tsagan, Nomonhan Dunes)")]
        public void TestRequiredHistoricalSectorsExist()
        {
            string dataDir = TestEnvironment.ResolveDataDirectory();
            HistoricalDatabase db = HistoricalDatabase.LoadFromDirectory(dataDir);

            string[] requiredSectors = new string[]
            {
                "sector_khalkhin_ford",
                "sector_bain_tsagan",
                "sector_nomonhan_dunes"
            };

            foreach (string sectorId in requiredSectors)
            {
                Assert.IsTrue(db.Sectors.ContainsKey(sectorId),
                    string.Format("Required historical sector '{0}' was not found in HistoricalDatabase", sectorId));

                var sector = db.Sectors[sectorId];
                Assert.Greater(sector.Radius, 0f, "Sector radius must be > 0");
                Assert.Greater(sector.CaptureTimeSec, 0, "Sector capture time must be > 0");
                Assert.Greater(sector.TicketValue, 0, "Sector ticket value must be > 0");
            }
        }
    }
}
