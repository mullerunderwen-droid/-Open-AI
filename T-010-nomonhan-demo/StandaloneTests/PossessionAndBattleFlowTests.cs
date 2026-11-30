using System;
using System.Collections.Generic;
using Nomonhan.Core;

namespace Nomonhan.Tests.Standalone
{
    public class PossessionAndBattleFlowTests
    {
        [NomonhanTest("Verifies PossessionManager prioritizes surviving same-squad soldier closest to death position with 0 ticket cost")]
        public void TestPossessionPrioritizesSameSquadSoldierClosestToDeath()
        {
            var manager = new PossessionManager();

            // Soldier 1 (Player, Squad 10, killed at position 10, 0, 10)
            var unit1 = new RuntimeUnitRecord
            {
                UnitId = 1,
                Faction = FactionId.IJA,
                Category = UnitCategory.InfantrySquad,
                DefinitionId = "ija_rifle_squad_23rd",
                SquadId = 10,
                Position = new Vec3(10f, 0f, 10f),
                Health = 0f,
                MaxHealth = 100f,
                IsPlayerControlled = true
            };
            manager.RegisterUnit(unit1);
            manager.MarkDead(1);

            // Soldier 2 (Same Squad 10, at 15, 0, 10 -> distance 5m from death)
            var unit2 = new RuntimeUnitRecord
            {
                UnitId = 2,
                Faction = FactionId.IJA,
                Category = UnitCategory.InfantrySquad,
                DefinitionId = "ija_rifle_squad_23rd",
                SquadId = 10,
                Position = new Vec3(15f, 0f, 10f),
                Health = 100f,
                MaxHealth = 100f,
                IsPlayerControlled = false
            };
            manager.RegisterUnit(unit2);

            // Soldier 3 (Same Squad 10, at 30, 0, 10 -> distance 20m from death)
            var unit3 = new RuntimeUnitRecord
            {
                UnitId = 3,
                Faction = FactionId.IJA,
                Category = UnitCategory.InfantrySquad,
                DefinitionId = "ija_rifle_squad_23rd",
                SquadId = 10,
                Position = new Vec3(30f, 0f, 10f),
                Health = 100f,
                MaxHealth = 100f,
                IsPlayerControlled = false
            };
            manager.RegisterUnit(unit3);

            // Soldier 4 (Different Squad 20, at 12, 0, 10 -> distance 2m from death, closer than unit2, but different squad)
            var unit4 = new RuntimeUnitRecord
            {
                UnitId = 4,
                Faction = FactionId.IJA,
                Category = UnitCategory.InfantrySquad,
                DefinitionId = "ija_hmg_section",
                SquadId = 20,
                Position = new Vec3(12f, 0f, 10f),
                Health = 100f,
                MaxHealth = 100f,
                IsPlayerControlled = false
            };
            manager.RegisterUnit(unit4);

            Vec3 deathPos = new Vec3(10f, 0f, 10f);
            List<RuntimeUnitRecord> candidates = manager.GetTakeoverCandidates(FactionId.IJA, preferredSquadId: 10, referencePos: deathPos);

            Assert.IsNotNull(candidates, "Takeover candidates list must not be null");
            Assert.GreaterOrEqual(candidates.Count, 3, "All 3 surviving friendly units must be in candidates list");

            // Priority 1: Same squad closest (Unit 2, dist 5m)
            Assert.AreEqual(2, candidates[0].UnitId, "First takeover candidate MUST be the closest surviving same-squad soldier (Unit 2)");

            // Priority 2: Same squad next closest (Unit 3, dist 20m)
            Assert.AreEqual(3, candidates[1].UnitId, "Second candidate MUST be the next surviving same-squad soldier (Unit 3)");

            // Priority 3: Fallback other friendly (Unit 4, Squad 20)
            Assert.AreEqual(4, candidates[2].UnitId, "Third candidate MUST be other surviving friendly unit (Unit 4)");
        }

        [NomonhanTest("Verifies PossessionManager falls back to nearest friendly unit when entire same-squad is wiped out")]
        public void TestPossessionFallsBackToNearestFriendlyWhenSquadWiped()
        {
            var manager = new PossessionManager();

            // Dead same-squad members
            var unit1 = new RuntimeUnitRecord { UnitId = 1, Faction = FactionId.IJA, SquadId = 5, Health = 0f, MaxHealth = 100f, Position = new Vec3(0f, 0f, 0f) };
            var unit2 = new RuntimeUnitRecord { UnitId = 2, Faction = FactionId.IJA, SquadId = 5, Health = 0f, MaxHealth = 100f, Position = new Vec3(5f, 0f, 0f) };
            manager.RegisterUnit(unit1);
            manager.RegisterUnit(unit2);
            manager.MarkDead(1);
            manager.MarkDead(2);

            // Surviving other friendly units
            var farFriendly = new RuntimeUnitRecord { UnitId = 10, Faction = FactionId.IJA, SquadId = 8, Health = 100f, MaxHealth = 100f, Position = new Vec3(100f, 0f, 0f) };
            var nearFriendly = new RuntimeUnitRecord { UnitId = 11, Faction = FactionId.IJA, SquadId = 9, Health = 100f, MaxHealth = 100f, Position = new Vec3(25f, 0f, 0f) };
            manager.RegisterUnit(farFriendly);
            manager.RegisterUnit(nearFriendly);

            // Enemy unit (must never be a candidate)
            var enemy = new RuntimeUnitRecord { UnitId = 99, Faction = FactionId.USSR, SquadId = 1, Health = 100f, MaxHealth = 100f, Position = new Vec3(10f, 0f, 0f) };
            manager.RegisterUnit(enemy);

            Vec3 deathPos = new Vec3(0f, 0f, 0f);
            List<RuntimeUnitRecord> candidates = manager.GetTakeoverCandidates(FactionId.IJA, preferredSquadId: 5, referencePos: deathPos);

            Assert.IsNotNull(candidates, "Candidates list must not be null");
            Assert.GreaterOrEqual(candidates.Count, 2, "Both surviving friendly units should be candidates");
            Assert.AreEqual(11, candidates[0].UnitId, "When same squad is dead, nearest friendly unit (Unit 11) must be first candidate");

            foreach (var c in candidates)
            {
                Assert.AreEqual(FactionId.IJA, c.Faction, "No enemy units must ever appear in takeover candidates");
                Assert.IsTrue(c.IsAlive, "No dead units must ever appear in takeover candidates");
            }
        }

        [NomonhanTest("Verifies PossessionManager.TryPossessUnit transfers IsPlayerControlled cleanly with zero ticket cost")]
        public void TestPossessionTransferUpdatesPlayerControl()
        {
            var manager = new PossessionManager();

            Assert.AreEqual(0, manager.TicketCostPerTakeover, "Takeover must have 0 ticket cost");

            var unitA = new RuntimeUnitRecord { UnitId = 101, Faction = FactionId.USSR, SquadId = 1, Health = 100f, MaxHealth = 100f, IsPlayerControlled = true };
            var unitB = new RuntimeUnitRecord { UnitId = 102, Faction = FactionId.USSR, SquadId = 1, Health = 100f, MaxHealth = 100f, IsPlayerControlled = false };

            manager.RegisterUnit(unitA);
            manager.RegisterUnit(unitB);

            // Transfer possession to unit B
            bool success = manager.TryPossessUnit(102);
            Assert.IsTrue(success, "TryPossessUnit must return true for alive friendly unit");
            Assert.IsTrue(unitB.IsPlayerControlled, "Target unit must have IsPlayerControlled set to true");
            Assert.IsFalse(unitA.IsPlayerControlled, "Previous unit must have IsPlayerControlled cleared to false");
        }

        [NomonhanTest("Verifies BattleDirector handles ticket deduction (TrySpendTickets and RecordUnitKilled)")]
        public void TestBattleDirectorTicketDeduction()
        {
            var director = new BattleDirector();

            int initialIjaTickets = director.IjaTickets;
            int initialUssrTickets = director.UssrTickets;

            Assert.Greater(initialIjaTickets, 0, "Initial IJA tickets must be > 0");
            Assert.Greater(initialUssrTickets, 0, "Initial USSR tickets must be > 0");

            // Spend tickets for spawning a tank for IJA
            bool spentIja = director.TrySpendTickets(FactionId.IJA, UnitCategory.Tank);
            Assert.IsTrue(spentIja, "TrySpendTickets should succeed when sufficient tickets exist");
            Assert.Less(director.IjaTickets, initialIjaTickets, "IJA tickets must decrease after vehicle spawn");

            // Spend tickets for spawning an aircraft for USSR
            bool spentUssr = director.TrySpendTickets(FactionId.USSR, UnitCategory.Aircraft);
            Assert.IsTrue(spentUssr, "TrySpendTickets should succeed for USSR when sufficient tickets exist");
            Assert.Less(director.UssrTickets, initialUssrTickets, "USSR tickets must decrease after aircraft spawn");

            // Record casualty for USSR
            director.RecordUnitKilled(FactionId.USSR, UnitCategory.InfantrySquad);
            Assert.Greater(director.UssrInfantryLost, 0, "UssrInfantryLost must increment");
        }

        [NomonhanTest("Verifies 3-sector capture progression (sector_khalkhin_ford, sector_bain_tsagan, sector_nomonhan_dunes)")]
        public void TestThreeSectorsCaptureProgression()
        {
            var director = new BattleDirector();

            Assert.IsNotNull(director.Sectors, "BattleDirector.Sectors must not be null");
            Assert.AreEqual(3, director.Sectors.Count, "BattleDirector must manage exactly 3 historical sectors");

            // Check sector IDs exist
            bool hasFord = false;
            bool hasHeights = false;
            bool hasDunes = false;

            foreach (var sector in director.Sectors)
            {
                if (sector.SectorId == "sector_khalkhin_ford") hasFord = true;
                if (sector.SectorId == "sector_bain_tsagan") hasHeights = true;
                if (sector.SectorId == "sector_nomonhan_dunes") hasDunes = true;
            }

            Assert.IsTrue(hasFord, "Must include sector_khalkhin_ford");
            Assert.IsTrue(hasHeights, "Must include sector_bain_tsagan");
            Assert.IsTrue(hasDunes, "Must include sector_nomonhan_dunes");

            // Simulate IJA dominating sector_khalkhin_ford (presence: 5 IJA, 0 USSR)
            var presence = new Dictionary<string, (int ijaWeight, int ussrWeight)>
            {
                { "sector_khalkhin_ford", (5, 0) },
                { "sector_bain_tsagan", (0, 0) },
                { "sector_nomonhan_dunes", (0, 0) }
            };

            float dt = 2.0f;
            director.Tick(dt, presence);

            CaptureSectorState fordSector = null;
            foreach (var s in director.Sectors)
            {
                if (s.SectorId == "sector_khalkhin_ford") { fordSector = s; break; }
            }

            Assert.IsNotNull(fordSector, "sector_khalkhin_ford should be found");
            Assert.Greater(fordSector.ControlValue, 0f, "ControlValue of ford sector should increase towards +1 (IJA) under IJA dominance");
        }

        [NomonhanTest("Verifies majority-sector ticket bleed and ticket-zero BattleEndSummary outcome")]
        public void TestMajoritySectorTicketBleedAndOutcome()
        {
            // Initialize director with low tickets for USSR to trigger victory condition quickly
            var director = new BattleDirector(initialIjaTickets: 200, initialUssrTickets: 10);

            BattleEndSummary recordedSummary = null;
            director.OnBattleConcluded += (summary) =>
            {
                recordedSummary = summary;
            };

            // Force capture all 3 sectors for IJA
            foreach (var s in director.Sectors)
            {
                s.Owner = FactionId.IJA;
                s.ControlValue = 1.0f;
            }

            // Tick with neutral presence, majority sector bleed will drain USSR tickets
            var presence = new Dictionary<string, (int ijaWeight, int ussrWeight)>();
            for (int i = 0; i < 30; i++)
            {
                if (director.CurrentOutcome != BattleOutcome.Ongoing)
                    break;
                director.Tick(1.0f, presence);
            }

            Assert.AreEqual(BattleOutcome.IJAVictory, director.CurrentOutcome, "USSR ticket exhaustion must lead to IJAVictory");
            Assert.IsNotNull(recordedSummary, "OnBattleConcluded event must fire when battle concludes");
            Assert.AreEqual(BattleOutcome.IJAVictory, recordedSummary.Outcome, "BattleEndSummary Outcome must match IJAVictory");
            Assert.AreEqual(0, recordedSummary.UssrRemainingTickets, "USSR remaining tickets must be 0 in summary");
        }
    }
}
