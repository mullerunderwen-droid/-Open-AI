using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Nomonhan.Bootstrap;
using Nomonhan.Core;
using Nomonhan.Gameplay;
using Nomonhan.TerrainArt;

namespace Nomonhan.Tests.PlayMode
{
    public class UrbanAndFullMatchPlaytest
    {
        private static string OutputDir => Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", "..", "TestResults", "Stage4Playtest"));

        [UnityTest]
        public IEnumerator Playtest_SteppeAndUrban_CaptureScreenshotsAndMetrics()
        {
            Directory.CreateDirectory(OutputDir);

            // 1. Use auto-bootstrapped NomonhanCampaignBootstrapper & capture Faction+Map Selection screen
            yield return null;
            NomonhanCampaignBootstrapper boot = NomonhanCampaignBootstrapper.Instance;
            if (boot == null)
            {
                var bootGo = new GameObject("PlaytestBootstrapper");
                boot = bootGo.AddComponent<NomonhanCampaignBootstrapper>();
                yield return null;
            }
            Assert.IsNotNull(boot, "NomonhanCampaignBootstrapper.Instance must exist");
            Assert.IsNotNull(boot.BridgeAdapter, "BridgeAdapter must exist");

            CaptureFrame("01_map_and_faction_select.png");

            // 2. Start Khalkhin Gol Steppe (USSR) and run 3.0s live combat
            boot.BridgeAdapter.SelectedMapType = BattleMapType.KhalkhinGolSteppe;
            boot.BridgeAdapter.SelectFactionAndStart(FactionId.USSR);
            yield return null;
            if (boot.UiRoot != null) boot.UiRoot.ToggleDeploymentMap(false);

            float minFps = 999f;
            float sumFps = 0f;
            int frames = 0;
            for (int f = 0; f < 45; f++)
            {
                yield return null;
                float fps = 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
                if (fps < minFps) minFps = fps;
                sumFps += fps;
                frames++;
            }
            CaptureFrame("02_steppe_progressive_combat.png");

            // Open Tactical Map to verify roads, ford, deployment zones & yellow legend
            if (boot.UiRoot != null) boot.UiRoot.ToggleDeploymentMap(true);
            yield return null;
            CaptureFrame("03_tactical_map_landmarks.png");
            if (boot.UiRoot != null) boot.UiRoot.ToggleDeploymentMap(false);

            // 3. Switch to Hailar Urban Combat map and verify buildings, NavGrid, engineer emplacements & melee
            boot.BridgeAdapter.SelectedMapType = BattleMapType.HailarUrban;
            boot.BridgeAdapter.SelectFactionAndStart(FactionId.USSR);
            yield return null;
            if (boot.UiRoot != null) boot.UiRoot.ToggleDeploymentMap(false);

            Assert.AreEqual(BattleMapType.HailarUrban, boot.BattleManager.CurrentMapType);
            Assert.IsNotNull(boot.BattleManager.NavGrid);

            // Full Self-Audit 1: Verify NavGrid routes into Hailar Fortress Citadel from West, North, and South entrances!
            var pathBuf = new System.Collections.Generic.List<Vec3>();
            Assert.IsTrue(boot.BattleManager.NavGrid.FindPath(new Vec3(760f, 0f, 580f), new Vec3(925f, 0f, 580f), pathBuf),
                "NavGrid must find path from West entrance into Citadel interior");
            Assert.IsTrue(boot.BattleManager.NavGrid.FindPath(new Vec3(895f, 0f, 750f), new Vec3(925f, 0f, 580f), pathBuf),
                "NavGrid must find path from North flanking gate into Citadel interior");
            Assert.IsTrue(boot.BattleManager.NavGrid.FindPath(new Vec3(895f, 0f, 410f), new Vec3(925f, 0f, 580f), pathBuf),
                "NavGrid must find path from South flanking gate into Citadel interior");

            // Full Self-Audit 2: Verify ZERO ground units spawned trapped inside any static wall/building/citadel!
            int trappedCount = 0;
            int ijaCount = 0, ussrCount = 0;
            var urbanEntities = boot.BattleManager.GetAllEntities();
            for (int i = 0; i < urbanEntities.Count; i++)
            {
                var ent = urbanEntities[i];
                if (ent == null || !ent.IsAlive || ent.EntityTransform == null) continue;
                if (ent.Faction == FactionId.IJA) ijaCount++;
                else if (ent.Faction == FactionId.USSR) ussrCount++;
                if (ent.Category == UnitCategory.Aircraft) continue;
                if (CombatAim.IsInsideStaticWall(ent.EntityTransform.position + Vector3.up * 0.9f, 0.25f, out Collider wallCol, ent.EntityTransform))
                {
                    trappedCount++;
                    Debug.LogWarning("Trapped unit: " + ent.DisplayName + " inside " + (wallCol != null ? wallCol.name : "wall"));
                }
            }
            Assert.AreEqual(0, trappedCount, "Zero units may spawn trapped inside static walls/fortress");
            Assert.Greater(ijaCount, 40, "IJA must have balanced urban force");
            Assert.Greater(ussrCount, 40, "USSR must have balanced urban force");

            // Deploy Motorized Infantry Truck at HomeBase & verify it actually drives forward (not self-blocked!)
            bool deployedMot = boot.BattleManager.DeployPlayerUnit(UnitCategory.InfantrySquad, "ussr_motorized_rifle_squad", NomonhanBattleManager.HomeBaseSectorId);
            Assert.IsTrue(deployedMot, "Failed to deploy USSR Motorized Rifle Squad at Home Base");
            var motLeader = boot.BattleManager.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(motLeader);
            Assert.IsNotNull(motLeader.MountedTruck, "Motorized squad leader must start on truck");
            Vector3 truckStartPos = motLeader.MountedTruck.transform.position;
            yield return new WaitForSeconds(0.8f);
            float truckMoved = Vector3.Distance(truckStartPos, motLeader.MountedTruck.transform.position);
            Assert.Greater(truckMoved, 1.5f, "Motorized truck must drive forward instead of freezing on its own collider");

            bool deployedEng = boot.BattleManager.DeployPlayerUnit(UnitCategory.InfantrySquad, "ussr_engineer_battalion", "sector_urban_station");
            Assert.IsTrue(deployedEng, "Failed to deploy USSR Engineer Battalion in Urban map");
            var eng = boot.BattleManager.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(eng);
            Assert.IsTrue(boot.BattleManager.BuildEngineerEmplacement(eng, 0), "Failed to build AT Gun");
            Assert.IsTrue(boot.BattleManager.BuildEngineerEmplacement(eng, 1), "Failed to build AA Gun");
            Assert.IsTrue(boot.BattleManager.BuildEngineerEmplacement(eng, 2), "Failed to build HMG Nest");
            eng.TryMeleeAttack();

            for (int f = 0; f < 45; f++)
            {
                yield return null;
            }
            CaptureFrame("04_urban_combat_and_emplacements.png");

            // 4. Close-up verification of Hailar Fortress curtain wall, gatehouse, watchtowers & armored cupolas
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 fortViewPos = new Vector3(765f, HailarUrbanHeightmapMath.SampleHeightMeters(765f, 580f) + 12f, 560f);
                cam.transform.position = fortViewPos;
                cam.transform.LookAt(new Vector3(915f, HailarUrbanHeightmapMath.SampleHeightMeters(915f, 580f) + 6f, 580f));
                CaptureFrame("05_hailar_fortress_closeup.png");
            }

            // 5. Verify vehicles and bullets CANNOT pass through solid walls
            GameObject testWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            testWall.name = "CollisionTestWall";
            testWall.transform.position = new Vector3(100f, 22f, 100f);
            testWall.transform.localScale = new Vector3(1.5f, 8f, 12f);
            Physics.SyncTransforms();

            Vector3 blockedVehMove = CombatAim.SlideMoveAgainstWalls(new Vector3(96.5f, 20f, 100f), new Vector3(6f, 0f, 0f), 1.85f, 1.15f);
            Assert.Less(blockedVehMove.x, 1.0f, "Vehicle movement must be blocked by solid wall");

            RaycastHit bulletWallHit;
            bool bulletBlocked = CombatAim.Cast(new Vector3(95f, 22f, 100f), Vector3.right, 12f, -1, out bulletWallHit);
            Assert.IsTrue(bulletBlocked && bulletWallHit.collider == testWall.GetComponent<Collider>(), "Bullet raycast must hit solid wall");

            Collider muzzleInside;
            Assert.IsTrue(CombatAim.IsInsideStaticWall(new Vector3(100f, 22f, 100f), 0.09f, out muzzleInside), "Muzzle inside wall must be caught");
            Object.DestroyImmediate(testWall);

            float avgFps = frames > 0 ? (sumFps / frames) : 0f;
            Debug.Log(string.Format("[Stage4Playtest] AvgFPS={0:F1}, MinFPS={1:F1}, Entities={2}",
                avgFps, minFps, boot.BattleManager.GetAllEntities().Count));

            Assert.Greater(boot.BattleManager.GetAllEntities().Count, 20, "Expected combined-arms entities active in Urban battle");
        }

        private static void CaptureFrame(string filename)
        {
            string path = Path.Combine(OutputDir, filename);
            Camera cam = Camera.main;
            if (cam == null) return;
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
