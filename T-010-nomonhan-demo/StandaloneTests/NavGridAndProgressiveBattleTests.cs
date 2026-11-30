using System;
using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Gameplay;
using Nomonhan.TerrainArt;

namespace Nomonhan.Tests.Standalone
{
    public class NavGridAndProgressiveBattleTests
    {
        [NomonhanTest("NavGrid routes around deep river water through Khalkhin Ford")]
        public void TestNavGridRoutesThroughKhalkhinFord()
        {
            var nav = new TacticalNavGrid(1200f, 1200f, 5f);
            nav.BuildFromSampler((wx, wz) =>
            {
                float h = NomonhanHeightmapMath.SampleHeightMeters(wx, wz);
                if (h < NomonhanHeightmapMath.RiverWaterLevelMeters - 1.35f)
                {
                    return (TacticalNavGrid.FlagDeepWater, 10f);
                }
                float slope = NomonhanHeightmapMath.SampleSlopeDegrees(wx, wz, 2.5f);
                if (slope > 40f)
                {
                    return (TacticalNavGrid.FlagBlocked, 10f);
                }
                return (TacticalNavGrid.FlagWalkable, slope > 22f ? 1.5f : 1f);
            });

            var path = new List<Vec3>();
            bool found = nav.FindPath(new Vec3(240f, 0f, 350f), new Vec3(520f, 0f, 350f), path);
            Assert.IsTrue(found, "Expected valid path across Khalkhin Gol via ford");
            Assert.IsTrue(path.Count > 1, "Expected multi-waypoint path detouring via ford");

            bool crossedNearFord = false;
            for (int i = 0; i < path.Count; i++)
            {
                if (Math.Abs(path[i].X - NomonhanHeightmapMath.KhalkhinFordX) < 60f &&
                    Math.Abs(path[i].Z - NomonhanHeightmapMath.KhalkhinFordZ) < 110f)
                {
                    crossedNearFord = true;
                    break;
                }
            }
            Assert.IsTrue(crossedNearFord, "Expected path to route near Khalkhin Ford instead of crossing deep water at Z=350");
        }

        [NomonhanTest("NavGrid avoids building obstacles and replans on dynamic blockage")]
        public void TestNavGridAvoidsObstaclesAndReplans()
        {
            var nav = new TacticalNavGrid(200f, 200f, 5f);
            nav.MarkObstacleRect(80f, 60f, 110f, 140f, true);

            var path = new List<Vec3>();
            bool found = nav.FindPath(new Vec3(40f, 0f, 100f), new Vec3(160f, 0f, 100f), path);
            Assert.IsTrue(found, "Expected path around building obstacle");
            for (int i = 0; i < path.Count; i++)
            {
                bool insideWall = path[i].X > 82f && path[i].X < 108f && path[i].Z > 62f && path[i].Z < 138f;
                Assert.IsFalse(insideWall, "Waypoint must not pass through blocked building rect");
            }

            // Add dynamic penalty on upper gap and verify replanning still succeeds
            nav.AddDynamicBlockPenalty(95f, 150f, 20f);
            var replanned = new List<Vec3>();
            bool found2 = nav.FindPath(new Vec3(40f, 0f, 100f), new Vec3(160f, 0f, 100f), replanned);
            Assert.IsTrue(found2, "Expected replanned path after dynamic blockage");
        }

        [NomonhanTest("BattleDirector progressive stages gate future sectors until active stage is captured")]
        public void TestProgressiveStagesAdvanceSequentially()
        {
            var director = new BattleDirector(500, 500, 900f);
            director.ConfigureProgressiveStages(
                FactionId.USSR,
                new[]
                {
                    BattleDirector.SectorKhalkhinFordId,
                    BattleDirector.SectorBainTsaganId,
                    BattleDirector.SectorNomonhanDunesId
                });

            Assert.IsTrue(director.IsProgressiveMode);
            Assert.AreEqual(0, director.ActiveStageIndex);
            Assert.AreEqual(BattleDirector.SectorKhalkhinFordId, director.ActiveStageSectorId);

            // Try to push Stage 1 (Bain Tsagan) before Stage 0 is captured -> should stay IJA-owned
            var presence = new Dictionary<string, (int, int)>
            {
                { BattleDirector.SectorKhalkhinFordId, (0, 0) },
                { BattleDirector.SectorBainTsaganId, (0, 5) },
                { BattleDirector.SectorNomonhanDunesId, (0, 5) }
            };
            director.Tick(2f, presence);
            Assert.AreEqual(FactionId.IJA, director.GetSector(BattleDirector.SectorBainTsaganId).Owner);

            // Capture Stage 0 (Khalkhin Ford) for USSR -> advances to Stage 1
            presence[BattleDirector.SectorKhalkhinFordId] = (0, 6);
            for (int t = 0; t < 10; t++)
            {
                director.Tick(0.5f, presence);
            }
            Assert.AreEqual(FactionId.USSR, director.GetSector(BattleDirector.SectorKhalkhinFordId).Owner);
            Assert.AreEqual(1, director.ActiveStageIndex);
            Assert.AreEqual(BattleDirector.SectorBainTsaganId, director.ActiveStageSectorId);
        }

        [NomonhanTest("Urban map, SMGs, mortars, heavy tanks, AA guns, melee, and engineer emplacements work")]
        public void TestStage4UrbanMapAndNewEquipment()
        {
            var go = new UnityEngine.GameObject("Stage4TestMgr");
            var mgr = go.AddComponent<NomonhanBattleManager>();
            mgr.InitializeCampaign(FactionId.USSR, BattleMapType.HailarUrban);

            Assert.AreEqual(BattleMapType.HailarUrban, mgr.CurrentMapType);
            Assert.IsTrue(mgr.Database.Weapons.ContainsKey("ussr_ppd38_smg"), "Missing PPD-38 SMG");
            Assert.IsTrue(mgr.Database.Weapons.ContainsKey("ija_type100_smg"), "Missing Type 100 SMG");
            Assert.IsTrue(mgr.Database.Weapons.ContainsKey("ussr_rm38_50mm_mortar"), "Missing RM-38 50mm Mortar");
            Assert.IsTrue(mgr.Database.Weapons.ContainsKey("ija_type97_81mm_mortar"), "Missing Type 97 81mm Mortar");
            Assert.IsTrue(mgr.Database.Vehicles.ContainsKey("ussr_t35_heavy"), "Missing T-35 Heavy Tank");
            Assert.IsTrue(mgr.Database.Vehicles.ContainsKey("ija_type95_heavy"), "Missing Type 95 Heavy Tank");
            Assert.IsTrue(mgr.Database.Artillery.ContainsKey("ussr_61k_37mm_aa"), "Missing 61-K AA Gun");
            Assert.IsTrue(mgr.Database.Artillery.ContainsKey("ija_type98_20mm_aa"), "Missing Type 98 AA Gun");

            Assert.IsTrue(mgr.DeployPlayerUnit(UnitCategory.InfantrySquad, "ussr_engineer_battalion", "sector_urban_station"));
            var eng = mgr.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(eng, "Expected Engineer soldier");
            Assert.IsTrue(eng.CanBuildEmplacements, "Expected Engineer to be able to build emplacements");
            Assert.IsTrue(!string.IsNullOrEmpty(eng.MeleeWeaponName), "Every soldier must have a melee weapon");
            Assert.IsTrue(mgr.BuildEngineerEmplacement(eng, 0), "Engineer should build AT gun emplacement");
            Assert.IsTrue(mgr.BuildEngineerEmplacement(eng, 1), "Engineer should build AA gun emplacement");
            Assert.IsTrue(mgr.BuildEngineerEmplacement(eng, 2), "Engineer should build HMG nest emplacement");

            // Verify Hailar Fortress elevation hierarchy: Fortress > Plaza > Station
            float hStation = HailarUrbanHeightmapMath.SampleHeightMeters(HailarUrbanHeightmapMath.StationX, HailarUrbanHeightmapMath.StationZ);
            float hPlaza = HailarUrbanHeightmapMath.SampleHeightMeters(HailarUrbanHeightmapMath.PlazaX, HailarUrbanHeightmapMath.PlazaZ);
            float hFort = HailarUrbanHeightmapMath.SampleHeightMeters(HailarUrbanHeightmapMath.FortressX, HailarUrbanHeightmapMath.FortressZ);
            Assert.IsTrue(hFort > hPlaza + 15f && hPlaza > hStation + 4f, "Expected Hailar Fortress elevated above Plaza and Station");

            // Verify Motorized truck dismount & re-board
            Assert.IsTrue(mgr.DeployPlayerUnit(UnitCategory.InfantrySquad, "ussr_motorized_rifle_squad", "sector_urban_station"));
            var motLeader = mgr.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(motLeader);
            Assert.IsTrue(motLeader.IsMountedOnTruck && motLeader.MountedTruck != null, "Motorized leader must spawn mounted on truck");
            var truck = motLeader.MountedTruck;
            truck.DismountAll(false);
            Assert.IsFalse(motLeader.IsMountedOnTruck, "DismountAll must dismount leader");
            Assert.IsTrue(truck.BoardSoldier(motLeader, true), "Player must be able to re-board friendly truck");
            Assert.IsTrue(motLeader.IsMountedOnTruck && truck.HasPlayerOccupant, "Re-boarded player must be driver");

            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
