#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;
using Nomonhan.Core;
using Nomonhan.Data;
using Nomonhan.TerrainArt;
using Nomonhan.Gameplay;
using Nomonhan.UI;
using Nomonhan.Bootstrap;

namespace Nomonhan.Tests.PlayMode
{
    /// <summary>
    /// Independent Multi-Angle Playability & GPU Visual Acceptance Suite for T-010 Nomonhan 1939.
    /// Verifies full scene bootstrap, UI modal transitions, high-FPS Button persistence,
    /// humanoid soldier meshes + 1939 helmets + hip stride animation, combined-arms controls,
    /// and renders real 1280x720 GPU frames (3D world + live uGUI Canvas) to disk.
    /// </summary>
    [TestFixture]
    public class NomonhanAcceptanceAuditPlayModeTests
    {
        private GameObject _bootstrapGo;
        private NomonhanCampaignBootstrapper _bootstrapper;
        private string _screenshotDir;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            CleanupSceneSingletons();
            NomonhanBattleManager.IsGameplayInputBlocked = false;

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string demoRoot = Directory.GetParent(projectRoot).FullName;
            _screenshotDir = Path.Combine(demoRoot, "TestResults", "AcceptanceScreenshots");
            Directory.CreateDirectory(_screenshotDir);

            _bootstrapGo = new GameObject("Acceptance_Bootstrapper");
            _bootstrapper = _bootstrapGo.AddComponent<NomonhanCampaignBootstrapper>();
            _bootstrapper.BootstrapBattlefield();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            NomonhanBattleManager.IsGameplayInputBlocked = false;
            CleanupSceneSingletons();
            yield return null;
        }

        private static void CleanupSceneSingletons()
        {
            if (NomonhanCampaignBootstrapper.Instance != null)
            {
                Object.DestroyImmediate(NomonhanCampaignBootstrapper.Instance.gameObject);
            }
            if (NomonhanUiRoot.Instance != null)
            {
                Object.DestroyImmediate(NomonhanUiRoot.Instance.gameObject);
            }
            if (NomonhanBattleManager.Instance != null)
            {
                Object.DestroyImmediate(NomonhanBattleManager.Instance.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Acceptance_01_UiFlow_AutoDeployMap_And_HighFpsButtonPersistence()
        {
            NomonhanUiRoot ui = _bootstrapper.UiRoot;
            NomonhanBattleManager bm = _bootstrapper.BattleManager;

            Assert.IsNotNull(ui, "NomonhanUiRoot must be initialized");
            Assert.IsNotNull(_bootstrapper.TerrainGenerator.ActiveTerrain, "1200m Terrain must exist");

            // Verify single Terrain & single Directional Light without overexposure
            Terrain[] terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
            Assert.AreEqual(1, terrains.Length, "Must have exactly 1 Terrain instance (no duplicate generation)");

            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            int dirLightCount = 0;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    dirLightCount++;
                    Assert.LessOrEqual(lights[i].intensity, 0.90f, "Sun intensity must not overexpose sand");
                }
            }
            Assert.AreEqual(1, dirLightCount, "Must have exactly 1 Directional Light");

            // Frame 1: Faction Select Screen visible, gameplay input blocked
            yield return null;
            Assert.IsTrue(ui.FactionSelectScreen.gameObject.activeSelf, "FactionSelectScreen must be open on launch");
            CaptureCompositeFrame("01_faction_select.png", ui);

            // Click USSR Deploy button via actual uGUI Button.onClick!
            Transform ussrBtnTr = ProceduralWarMeshFactory.FindDeepChild(ui.FactionSelectScreen.transform, "SelectUssrButton");
            Assert.IsNotNull(ussrBtnTr, "SelectUssrButton must exist");
            ussrBtnTr.GetComponent<Button>().onClick.Invoke();

            // Wait 2 Update frames: TacticalDeploymentMapScreen MUST auto-open & block background gameplay input!
            yield return null;
            yield return null;
            Assert.IsFalse(ui.FactionSelectScreen.gameObject.activeSelf, "FactionSelectScreen must close after click");
            Assert.IsTrue(ui.DeploymentMapScreen.IsVisible, "TacticalDeploymentMapScreen must auto-open after faction selection");
            Assert.IsTrue(NomonhanBattleManager.IsGameplayInputBlocked, "Gameplay input must be blocked while deployment map is open");

            CaptureCompositeFrame("02_tactical_deployment_map.png", ui);

            // Verify friendly unit marker Button instance IDs stay 100% persistent across 10 consecutive frames!
            Transform markerContainer = ProceduralWarMeshFactory.FindDeepChild(ui.DeploymentMapScreen.transform, "MarkerContainer");
            Assert.IsNotNull(markerContainer, "MarkerContainer must exist");

            Button targetDotBtn = null;
            for (int i = 0; i < markerContainer.childCount; i++)
            {
                Transform ch = markerContainer.GetChild(i);
                if (ch.name.StartsWith("UnitMarker_"))
                {
                    targetDotBtn = ch.GetComponent<Button>();
                    if (targetDotBtn != null) break;
                }
            }
            Assert.IsNotNull(targetDotBtn, "Friendly UnitMarker Button must exist on tactical map");
            int originalInstanceId = targetDotBtn.gameObject.GetInstanceID();

            for (int f = 0; f < 10; f++)
            {
                yield return null;
                Assert.IsTrue(targetDotBtn != null && targetDotBtn.gameObject != null,
                    "Friendly map marker Button must NOT be destroyed across Update frames");
                Assert.AreEqual(originalInstanceId, targetDotBtn.gameObject.GetInstanceID(),
                    "Button InstanceID must remain identical across high-FPS frames");
            }

            // Click the friendly unit dot Button -> must possess unit & close map & unblock gameplay input!
            targetDotBtn.onClick.Invoke();
            yield return null;
            Assert.IsFalse(ui.DeploymentMapScreen.IsVisible, "Clicking friendly dot must close deployment map");
            Assert.IsFalse(NomonhanBattleManager.IsGameplayInputBlocked, "Gameplay input must unblock once map closes");
            Assert.IsNotNull(bm.GetActiveEntity(), "Player must possess an active friendly unit");
        }

        [UnityTest]
        public IEnumerator Acceptance_02_HumanoidSoldiers_Helmets_StrideAnimation_And_FrontlineCombat()
        {
            NomonhanUiRoot ui = _bootstrapper.UiRoot;
            NomonhanBattleManager bm = _bootstrapper.BattleManager;

            // Start USSR campaign and close deployment map to enter 3rd-person infantry combat
            bm.InitializeCampaign(FactionId.USSR);
            yield return null;
            yield return null;
            ui.ToggleDeploymentMap(false);
            yield return null;

            List<IPossessableEntity> all = bm.GetAllEntities();
            int ussrSoldiersChecked = 0;
            int ijaSoldiersChecked = 0;

            for (int i = 0; i < all.Count; i++)
            {
                SoldierController sc = all[i] as SoldierController;
                if (sc == null || !sc.IsAlive) continue;

                Transform hull = ProceduralWarMeshFactory.FindDeepChild(sc.transform, "Hull");
                Transform torso = ProceduralWarMeshFactory.FindDeepChild(sc.transform, "Torso");
                Transform leftHip = ProceduralWarMeshFactory.FindDeepChild(sc.transform, "LeftHipPivot");
                Transform leftLeg = ProceduralWarMeshFactory.FindDeepChild(sc.transform, "LeftLeg");
                Transform weaponMount = ProceduralWarMeshFactory.FindDeepChild(sc.transform, "WeaponMount");

                Assert.IsNotNull(hull, "Soldier must have Hull hierarchy (not a disembodied rifle)");
                Assert.IsNotNull(torso, "Soldier must have Torso mesh");
                Assert.IsNotNull(leftHip, "Soldier must have LeftHipPivot for stride animation");
                Assert.IsNotNull(leftLeg, "Soldier must have LeftLeg mesh");
                Assert.IsNotNull(weaponMount, "Soldier must have WeaponMount with attached weapon");
                if (sc.RequiresDeployment)
                    Assert.IsNotNull(ProceduralWarMeshFactory.FindDeepChild(sc.transform, sc.DefinitionId), "Crew-served gun must remain in grounded/stowed unit hierarchy");
                else Assert.Greater(weaponMount.childCount, 0, "Hand-held weapon must be attached to WeaponMount");

                float groundY = bm.TerrainHeightSampler(sc.transform.position);
                Assert.AreEqual(groundY, sc.transform.position.y, 0.20f, "Soldier must stand cleanly on Terrain surface");

                if (sc.Faction == FactionId.USSR)
                {
                    Assert.IsNotNull(ProceduralWarMeshFactory.FindDeepChild(sc.transform, "SSh36Dome"),
                        "USSR soldier must wear SSh-36 steel helmet");
                    ussrSoldiersChecked++;
                }
                else if (sc.Faction == FactionId.IJA)
                {
                    Assert.IsNotNull(ProceduralWarMeshFactory.FindDeepChild(sc.transform, "Type90HelmetDome"),
                        "IJA soldier must wear Type 90 steel helmet");
                    ijaSoldiersChecked++;
                }
            }

            Assert.GreaterOrEqual(ussrSoldiersChecked, 30, "Battlefield must have dense USSR infantry (>=30 soldiers)");
            Assert.GreaterOrEqual(ijaSoldiersChecked, 30, "Battlefield must have dense IJA infantry (>=30 soldiers)");
            Assert.IsNotNull(NomonhanAudioManager.Instance, "Procedural AudioManager must be active");
            Assert.IsNotNull(Camera.main.GetComponent<AudioListener>(), "Main camera must have AudioListener");

            // Track an enemy IJA soldier to verify enemy AI actively moves toward contested sectors!
            SoldierController enemyAiSoldier = null;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] is SoldierController s && s.IsAlive && s.Faction == FactionId.IJA)
                {
                    enemyAiSoldier = s;
                    break;
                }
            }
            Assert.IsNotNull(enemyAiSoldier, "Enemy IJA soldier must exist");
            Vector3 enemyStartPos = enemyAiSoldier.transform.position;

            // Deploy USSR squad right at Khalkhin Gol Ford approach & issue Attack order toward Ford
            bool deployed = bm.DeployPlayerUnit(UnitCategory.InfantrySquad, "ussr_rifle_squad_1st", BattleDirector.SectorKhalkhinFordId);
            Assert.IsTrue(deployed, "Deploying USSR rifle squad at Khalkhin Ford must succeed");

            SoldierController playerSoldier = bm.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(playerSoldier, "Active unit must be player SoldierController");
            float approach = Vector3.Distance(playerSoldier.transform.position, new Vector3(380f, playerSoldier.transform.position.y, 600f));
            Assert.That(approach, Is.InRange(150f, 265f), "Deployment must leave space to approach under cover");

            bm.IssuePlayerSquadOrder(SquadOrderType.AttackTarget, new Vector3(380f, 12f, 600f));

            // Advance player forward & let AI squadmates sprint into position over 0.45s of real simulation time
            Vector3 startPos = playerSoldier.transform.position;
            SoldierController squadmate = playerSoldier.OwningSquad.Members.Count > 1
                ? playerSoldier.OwningSquad.Members[1]
                : null;
            Vector3 mateStartPos = squadmate != null ? squadmate.transform.position : Vector3.zero;

            Transform playerLeftHip = ProceduralWarMeshFactory.FindDeepChild(playerSoldier.transform, "LeftHipPivot");
            Assert.IsNotNull(playerLeftHip);
            float maxHipSwingDeg = 0f;

            float walkElapsed = 0f;
            while (walkElapsed < 0.45f)
            {
                float stepDt = Mathf.Max(Time.deltaTime, 0.002f);
                playerSoldier.transform.position += playerSoldier.transform.forward * (5.2f * stepDt);
                walkElapsed += stepDt;
                yield return null;
                float swing = Quaternion.Angle(playerLeftHip.localRotation, Quaternion.identity);
                if (swing > maxHipSwingDeg) maxHipSwingDeg = swing;
            }

            Assert.Greater(Vector3.Distance(playerSoldier.transform.position, startPos), 0.8f, "Player soldier must advance across terrain");
            if (squadmate != null)
            {
                Assert.Greater(Vector3.Distance(squadmate.transform.position, mateStartPos), 0.4f, "AI squadmate must actively move on Attack order");
            }
            if (enemyAiSoldier.IsAlive)
            {
                bool advanced = Vector3.Distance(enemyAiSoldier.transform.position, enemyStartPos) > 0.4f;
                Assert.IsTrue(advanced || enemyAiSoldier.CurrentAiState == SquadAiState.Engaging || enemyAiSoldier.CurrentAiState == SquadAiState.HoldingCover || enemyAiSoldier.CurrentAiState == SquadAiState.PinnedDown,
                    "Enemy must advance, engage from standoff, or respond to suppression");
            }

            Assert.Greater(maxHipSwingDeg, 8.0f,
                "Moving soldier LeftHipPivot must animate stride swing");

            // Test hitmarker & killfeed feedback when player damages an alive enemy soldier
            SoldierController hitTarget = null;
            foreach (var ent in bm.GetAllEntities())
            {
                if (ent is SoldierController es && es.IsAlive && es.Faction == FactionId.IJA)
                {
                    hitTarget = es;
                    break;
                }
            }
            Assert.IsNotNull(hitTarget, "Must have an alive enemy soldier to test hitmarker");
            bm.Projectiles.SpawnWeaponBullet(null, hitTarget.transform.position + Vector3.up * 1.0f - Vector3.forward * 0.55f, Vector3.forward, FactionId.USSR, playerSoldier.RuntimeUnitId, 55f);
            yield return null;
            yield return null;
            Transform hitmarkerTr = ProceduralWarMeshFactory.FindDeepChild(ui.CombatHudView.transform, "CrosshairHitmarker");
            Assert.IsNotNull(hitmarkerTr, "CrosshairHitmarker must exist on CombatHudView");
            Assert.IsTrue(hitmarkerTr.gameObject.activeSelf, "CrosshairHitmarker must activate on hitting enemy soldier");

            // Wait 0.55s for camera transition to settle cleanly behind 3rd-person USSR squad leader
            yield return new WaitForSeconds(0.55f);
            CaptureCompositeFrame("03_ussr_infantry_squad_combat.png", ui);
            Assert.IsTrue(bm.DeployPlayerUnit(UnitCategory.InfantrySquad, "ussr_maxim_section", BattleDirector.SectorBainTsaganId));
            bm.SwitchToSquadRole(SquadMemberRole.MachineGunner);
            var gunner = bm.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(gunner);
            Assert.IsTrue(gunner.RequiresDeployment);
            Assert.IsFalse(gunner.TryFireWeapon(gunner.transform.forward));
            gunner.SetWeaponDeployed(true);
            yield return new WaitForSeconds(1.65f);
            Assert.IsFalse(gunner.IsDeploying);
            int ammo = gunner.CurrentAmmo;
            Assert.IsTrue(gunner.TryFireWeapon(gunner.transform.forward), "Deployed machine gun must actually fire after setup");
            Assert.AreEqual(ammo - 1, gunner.CurrentAmmo);
            CaptureCompositeFrame("08_maxim_deployed.png", ui);
        }

        [UnityTest]
        public IEnumerator Acceptance_03_CombinedArms_Tank_Sight_Aircraft_And_DeathTakeoverClick()
        {
            NomonhanUiRoot ui = _bootstrapper.UiRoot;
            NomonhanBattleManager bm = _bootstrapper.BattleManager;

            bm.InitializeCampaign(FactionId.IJA);
            yield return null;
            yield return null;
            ui.ToggleDeploymentMap(false);
            yield return null;

            // Verify IJA Recon ArmoredCar category in TacticalDeploymentMapScreen has valid Ha-Go card (not broken 'default')
            ui.ToggleDeploymentMap(true);
            yield return null;
            Transform tabAc = ProceduralWarMeshFactory.FindDeepChild(ui.DeploymentMapScreen.transform, "TabAc");
            Assert.IsNotNull(tabAc, "TabAc must exist");
            tabAc.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Transform hagoReconCard = ProceduralWarMeshFactory.FindDeepChild(ui.DeploymentMapScreen.transform, "Card_ija_type95_hago");
            Assert.IsNotNull(hagoReconCard, "IJA Light Recon tab must list historical Type 95 Ha-Go instead of dummy card");
            ui.ToggleDeploymentMap(false);
            yield return null;

            // 1. Deploy Type 97 Chi-Ha tank at Nomonhan Dunes -> verify Commander 3rd-person default & cannon fire
            bool tankOk = bm.DeployPlayerUnit(UnitCategory.Tank, "ija_type97_chiha", BattleDirector.SectorNomonhanDunesId);
            Assert.IsTrue(tankOk, "Deploying Type 97 Chi-Ha must succeed");
            MultiCrewGroundVehicle chiha = bm.GetActiveEntity() as MultiCrewGroundVehicle;
            Assert.IsNotNull(chiha);
            Assert.AreEqual(CrewSeatRole.Commander, chiha.ActiveSeat, "Newly possessed tank must default to 3rd-person Commander view");

            int ammoBefore = chiha.CurrentAmmo;
            bool fired = chiha.TryFireMainCannon();
            Assert.IsTrue(fired, "Chi-Ha 57mm cannon must fire cleanly");
            Assert.AreEqual(ammoBefore - 1, chiha.CurrentAmmo, "Ammo must decrement on cannon fire");

            yield return new WaitForSeconds(0.70f);
            CaptureCompositeFrame("04_ija_chiha_tank_commander.png", ui);

            // 2. Switch to Gunner (F2) optical stadia sight -> capture optical sight frame
            chiha.SwitchSeat(CrewSeatRole.Gunner);
            yield return new WaitForSeconds(0.25f);
            CaptureCompositeFrame("05_tank_gunner_stadia_sight.png", ui);

            // 3. Deploy Ki-27 Fighter -> fly over Khalkhin Gol river & Bain Tsagan, drop aerial bomb, capture aerial frame
            bool airOk = bm.DeployPlayerUnit(UnitCategory.Aircraft, "ija_ki27_nate", BattleDirector.SectorKhalkhinFordId);
            Assert.IsTrue(airOk, "Deploying Ki-27 Nate fighter must succeed");
            FighterAircraftController ki27 = bm.GetActiveEntity() as FighterAircraftController;
            Assert.IsNotNull(ki27);
            ki27.transform.position = new Vector3(470f, 88f, 455f);
            ki27.transform.rotation = Quaternion.Euler(14f, -18f, 0f);
            bm.CameraRig.TransitionToEntity(ki27);
            bool dropped = ki27.TryReleaseBomb();
            Assert.IsTrue(dropped, "Ki-27 bomb drop must succeed");

            yield return new WaitForSeconds(0.70f);
            CaptureCompositeFrame("06_ki27_aerial_khalkhin_gol.png", ui);

            // 4. Possess ground soldier, trigger KIA death -> verify DeathTakeoverPanel button persistence & 0-ticket click takeover!
            SoldierController groundSoldier = null;
            foreach (var ent in bm.GetAllEntities())
            {
                if (ent is SoldierController s && s.IsAlive && s.Faction == FactionId.IJA)
                {
                    groundSoldier = s;
                    break;
                }
            }
            Assert.IsNotNull(groundSoldier);
            bm.PossessExistingUnit(groundSoldier.RuntimeUnitId);
            yield return null;

            int ticketsBeforeDeath = bm.Director.IjaTickets;
            groundSoldier.ApplyDirectDamage(250f, groundSoldier.transform.position, FactionId.USSR);
            yield return null;
            yield return null;

            Assert.IsFalse(ui.DeathTakeoverPanel.gameObject.activeSelf, "Takeover panel must remain hidden during death replay");
            Assert.IsTrue(bm.CameraRig.IsDeathReplayPlaying);
            Assert.IsFalse(ui.CombatHudView.gameObject.activeSelf);
            ui.ToggleDeploymentMap(true);
            Assert.IsFalse(ui.DeploymentMapScreen.IsVisible, "Map cannot cover the replay");
            yield return new WaitForSeconds(PlayerPossessionRig.DeathReplayDurationSeconds + 0.15f);
            Assert.IsTrue(ui.DeathTakeoverPanel.gameObject.activeSelf, "Takeover opens only after replay");
            CaptureCompositeFrame("07_death_takeover_panel.png", ui);

            Transform possessBtnTr = ProceduralWarMeshFactory.FindDeepChild(ui.DeathTakeoverPanel.transform, "PossessBtn");
            Assert.IsNotNull(possessBtnTr, "Candidate PossessBtn must exist on DeathTakeoverPanel");
            Button possessBtn = possessBtnTr.GetComponent<Button>();
            int candidateBtnId = possessBtn.gameObject.GetInstanceID();

            for (int f = 0; f < 8; f++)
            {
                yield return null;
                Assert.AreEqual(candidateBtnId, possessBtn.gameObject.GetInstanceID(),
                    "DeathTakeoverPanel candidate Button must NOT be destroyed across Update frames");
            }

            possessBtn.onClick.Invoke();
            yield return null;

            Assert.IsFalse(ui.DeathTakeoverPanel.gameObject.activeSelf, "DeathTakeoverPanel must close on candidate takeover click");
            Assert.IsNotNull(bm.GetActiveEntity(), "Player must immediately control new friendly unit");
            Assert.AreEqual(ticketsBeforeDeath, bm.Director.IjaTickets, "Takeover via candidate UI click must cost 0 tickets");
        }

        private void CaptureCompositeFrame(string fileName, NomonhanUiRoot ui)
        {
            Camera cam = Camera.main;
            Assert.IsNotNull(cam, "Camera.main must exist for GPU frame capture");

            const int width = 1280;
            const int height = 720;

            Canvas canvas = ui != null ? ui.RootCanvas : null;
            RenderMode prevMode = RenderMode.ScreenSpaceOverlay;
            Camera prevWorldCam = null;
            float prevPlaneDist = 100f;

            if (canvas != null)
            {
                prevMode = canvas.renderMode;
                prevWorldCam = canvas.worldCamera;
                prevPlaneDist = canvas.planeDistance;

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = Mathf.Max(cam.nearClipPlane + 0.25f, 0.55f);
                Canvas.ForceUpdateCanvases();
            }

            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                byte[] pngBytes = ImageConversion.EncodeToPNG(tex);
                Assert.IsNotNull(pngBytes, "Encoded PNG bytes must not be null");
                Assert.Greater(pngBytes.Length, 4096, "Rendered frame PNG must contain non-trivial image data");

                string fullPath = Path.Combine(_screenshotDir, fileName);
                File.WriteAllBytes(fullPath, pngBytes);
                Debug.Log("[AcceptanceCapture] Saved GPU frame: " + fullPath + " (" + pngBytes.Length + " bytes)");

                Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                Object.DestroyImmediate(rt);

                if (canvas != null)
                {
                    canvas.renderMode = prevMode;
                    canvas.worldCamera = prevWorldCam;
                    canvas.planeDistance = prevPlaneDist;
                }
            }
        }
    }
}
#endif
