using System;
using System.Collections.Generic;
using UnityEngine;
using Nomonhan.Core;
using Nomonhan.Data;
using Nomonhan.Gameplay;
using Nomonhan.UI;

namespace Nomonhan.Tests.Standalone
{
    public class CampaignIntegrationTests
    {
        private static NomonhanBattleManager SetupBattleManager(FactionId playerFaction)
        {
            string dataDir = TestEnvironment.ResolveDataDirectory();

            // Clean up existing instances if any
            if (NomonhanBattleManager.Instance != null)
            {
                UnityEngine.Object.DestroyImmediate(NomonhanBattleManager.Instance.gameObject);
            }

            GameObject go = new GameObject("TestBattleManager_" + playerFaction);
            NomonhanBattleManager manager = go.AddComponent<NomonhanBattleManager>();
            manager.InitializeCampaign(playerFaction, dataDir);
            return manager;
        }

        [NomonhanTest("M3-M5: Verifies InitializeCampaign creates historical OOB entities for IJA and USSR")]
        public static void TestInitializeCampaignOobEntities()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);

            Assert.IsTrue(bm.IsCampaignStarted, "Campaign must be started");
            Assert.AreEqual(FactionId.IJA, bm.PlayerFaction, "Player faction should be IJA");
            Assert.IsNotNull(bm.Director, "Director must not be null");
            Assert.AreEqual(BattleOutcome.Ongoing, bm.Director.CurrentOutcome, "Outcome must be Ongoing");
            Assert.AreEqual(1000, bm.Director.IjaTickets, "Initial IJA tickets must be 1000");
            Assert.AreEqual(1000, bm.Director.UssrTickets, "Initial USSR tickets must be 1000");

            // Auto-possession of lead infantry squad leader
            IPossessableEntity active = bm.GetActiveEntity();
            Assert.IsNotNull(active, "Active possessed entity must not be null");
            Assert.IsTrue(active.IsPlayerControlled, "Active entity must be marked IsPlayerControlled");
            Assert.AreEqual(FactionId.IJA, active.Faction, "Active entity must belong to player faction (IJA)");

            // Check that entities exist for both USSR and IJA historical order of battle
            List<IPossessableEntity> entities = bm.GetAllEntities();
            Assert.IsTrue(entities.Count >= 10, "Battlefield must spawn at least 10 historical units");

            bool hasUssrSquad = false;
            bool hasUssrTank = false;
            bool hasUssrArmoredCar = false;
            bool hasUssrArtillery = false;
            bool hasUssrAircraft = false;

            bool hasIjaSquad = false;
            bool hasIjaTank = false;
            bool hasIjaArtillery = false;
            bool hasIjaAircraft = false;

            for (int i = 0; i < entities.Count; i++)
            {
                IPossessableEntity e = entities[i];
                if (e.Faction == FactionId.USSR)
                {
                    if (e.Category == UnitCategory.InfantrySquad) hasUssrSquad = true;
                    if (e.Category == UnitCategory.Tank) hasUssrTank = true;
                    if (e.Category == UnitCategory.ArmoredCar) hasUssrArmoredCar = true;
                    if (e.Category == UnitCategory.FieldArtillery) hasUssrArtillery = true;
                    if (e.Category == UnitCategory.Aircraft) hasUssrAircraft = true;
                }
                else if (e.Faction == FactionId.IJA)
                {
                    if (e.Category == UnitCategory.InfantrySquad) hasIjaSquad = true;
                    if (e.Category == UnitCategory.Tank) hasIjaTank = true;
                    if (e.Category == UnitCategory.FieldArtillery) hasIjaArtillery = true;
                    if (e.Category == UnitCategory.Aircraft) hasIjaAircraft = true;
                }
            }

            Assert.IsTrue(hasUssrSquad, "USSR historical infantry squad must be spawned");
            Assert.IsTrue(hasUssrTank, "USSR BT-7 tank must be spawned");
            Assert.IsTrue(hasUssrArmoredCar, "USSR BA-10 armored car must be spawned");
            Assert.IsTrue(hasUssrArtillery, "USSR field artillery must be spawned");
            Assert.IsTrue(hasUssrAircraft, "USSR I-16 aircraft must be spawned");

            Assert.IsTrue(hasIjaSquad, "IJA historical infantry squad must be spawned");
            Assert.IsTrue(hasIjaTank, "IJA Type 97 Chi-Ha tank must be spawned");
            Assert.IsTrue(hasIjaArtillery, "IJA field artillery must be spawned");
            Assert.IsTrue(hasIjaAircraft, "IJA Ki-27 aircraft must be spawned");

            // Also verify USSR campaign initialization
            NomonhanBattleManager bmUssr = SetupBattleManager(FactionId.USSR);
            Assert.AreEqual(FactionId.USSR, bmUssr.PlayerFaction, "Player faction should be USSR");
            IPossessableEntity activeUssr = bmUssr.GetActiveEntity();
            Assert.IsNotNull(activeUssr, "Active USSR entity must not be null");
            Assert.AreEqual(FactionId.USSR, activeUssr.Faction, "Active entity must belong to USSR");
        }

        [NomonhanTest("M3-M5: Verifies deploying all 5 unit categories deducts exact tickets via BattleDirector")]
        public static void TestDeployPlayerUnitsTicketDeduction()
        {
            // Test IJA deployments
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);

            // 1. Deploy InfantrySquad (ija_rifle_squad_23rd: 15 tickets)
            int expectedSquadCost = bm.Database.Squads["ija_rifle_squad_23rd"].TicketCost;
            int ticketsBefore = bm.Director.IjaTickets;
            bool depSquad = bm.DeployPlayerUnit(UnitCategory.InfantrySquad, "ija_rifle_squad_23rd", "sector_nomonhan_dunes");
            Assert.IsTrue(depSquad, "Deploying IJA rifle squad should succeed");
            int costSquad = ticketsBefore - bm.Director.IjaTickets;
            Assert.AreEqual(expectedSquadCost, costSquad, "IJA rifle squad deployment must deduct exact squad ticket cost");

            // 2. Deploy Tank (ija_type97_chiha: 50 tickets)
            int expectedTankCost = bm.Database.Vehicles["ija_type97_chiha"].TicketCost;
            ticketsBefore = bm.Director.IjaTickets;
            bool depTank = bm.DeployPlayerUnit(UnitCategory.Tank, "ija_type97_chiha", "sector_nomonhan_dunes");
            Assert.IsTrue(depTank, "Deploying IJA Type 97 Chi-Ha tank should succeed");
            int costTank = ticketsBefore - bm.Director.IjaTickets;
            Assert.AreEqual(expectedTankCost, costTank, "IJA Chi-Ha tank deployment must deduct exact vehicle ticket cost");

            // 3. Deploy FieldArtillery (ija_type90_75mm_field: 60 tickets)
            int expectedArtCost = bm.Database.Artillery["ija_type90_75mm_field"].TicketCost;
            ticketsBefore = bm.Director.IjaTickets;
            bool depArt = bm.DeployPlayerUnit(UnitCategory.FieldArtillery, "ija_type90_75mm_field", "sector_nomonhan_dunes");
            Assert.IsTrue(depArt, "Deploying IJA Type 90 75mm artillery should succeed");
            int costArt = ticketsBefore - bm.Director.IjaTickets;
            Assert.AreEqual(expectedArtCost, costArt, "IJA Type 90 75mm deployment must deduct exact artillery ticket cost");

            // 4. Deploy Aircraft (ija_ki27_nate: 50 tickets)
            int expectedAirCost = bm.Database.Aircraft["ija_ki27_nate"].TicketCost;
            ticketsBefore = bm.Director.IjaTickets;
            bool depAir = bm.DeployPlayerUnit(UnitCategory.Aircraft, "ija_ki27_nate", null);
            Assert.IsTrue(depAir, "Deploying IJA Ki-27 aircraft should succeed");
            int costAir = ticketsBefore - bm.Director.IjaTickets;
            Assert.AreEqual(expectedAirCost, costAir, "IJA Ki-27 deployment must deduct exact aircraft ticket cost");

            // 5. Deploy ArmoredCar on USSR faction (ussr_ba10_ac: 30 tickets)
            NomonhanBattleManager bmUssr = SetupBattleManager(FactionId.USSR);
            int expectedAcCost = bmUssr.Database.Vehicles["ussr_ba10_ac"].TicketCost;
            int ussrTicketsBefore = bmUssr.Director.UssrTickets;
            bool depAc = bmUssr.DeployPlayerUnit(UnitCategory.ArmoredCar, "ussr_ba10_ac", "sector_khalkhin_ford");
            Assert.IsTrue(depAc, "Deploying USSR BA-10 armored car should succeed");
            int costAc = ussrTicketsBefore - bmUssr.Director.UssrTickets;
            Assert.AreEqual(expectedAcCost, costAc, "USSR BA-10 armored car deployment must deduct exact armored car ticket cost");
        }

        [NomonhanTest("M3: Verifies SoldierController squad order propagation and Type 89 knee mortar dialing")]
        public static void TestSquadOrderPropagationAndKneeMortarDialing()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);

            SoldierController soldier = bm.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(soldier, "Active entity should be a SoldierController");
            Assert.IsNotNull(soldier.OwningSquad, "Soldier must belong to an OwningSquad");

            // 1. Propagate FollowLeader
            bm.IssuePlayerSquadOrder(SquadOrderType.FollowLeader, soldier.transform.position);
            Assert.AreEqual(SquadOrderType.FollowLeader, soldier.OwningSquad.ActiveOrder,
                "Squad active order must propagate to FollowLeader");

            // 2. Propagate AttackTarget
            Vector3 attackTarget = new Vector3(580f, 0f, 760f); // Bain Tsagan
            bm.IssuePlayerSquadOrder(SquadOrderType.AttackTarget, attackTarget);
            Assert.AreEqual(SquadOrderType.AttackTarget, soldier.OwningSquad.ActiveOrder,
                "Squad active order must propagate to AttackTarget");
            Assert.AreEqual(attackTarget.x, soldier.OwningSquad.OrderTargetWorldPos.x, 0.01f);
            Assert.AreEqual(attackTarget.z, soldier.OwningSquad.OrderTargetWorldPos.z, 0.01f);

            // 3. Propagate HoldPosition
            bm.IssuePlayerSquadOrder(SquadOrderType.HoldPosition, soldier.transform.position);
            Assert.AreEqual(SquadOrderType.HoldPosition, soldier.OwningSquad.ActiveOrder,
                "Squad active order must propagate to HoldPosition");

            // 4. Test rifle indirect range dialing (clamped to [50m, 500m])
            soldier.DialIndirectRange(50f);
            Assert.Greater(soldier.IndirectDialRangeMeters, 50f, "Dialing range should increase range");

            soldier.DialIndirectRange(-2000f);
            Assert.AreEqual(50f, soldier.IndirectDialRangeMeters, 0.01f, "Indirect range must clamp to minimum 50m");

            soldier.DialIndirectRange(2000f);
            Assert.AreEqual(500f, soldier.IndirectDialRangeMeters, 0.01f, "Rifle indirect range must clamp to weapon effective range 500m");

            // 5. Test Type 89 knee mortar soldier (grenade discharger clamped to [50m, 650m])
            SoldierController mortarSoldier = null;
            List<IPossessableEntity> entities = bm.GetAllEntities();
            for (int i = 0; i < entities.Count; i++)
            {
                if (entities[i] is SoldierController sc && sc.IsIndirectFireMode)
                {
                    mortarSoldier = sc;
                    break;
                }
            }

            Assert.IsNotNull(mortarSoldier, "Type 89 Knee Mortar soldier should exist in squad");
            mortarSoldier.DialIndirectRange(-2000f);
            Assert.AreEqual(50f, mortarSoldier.IndirectDialRangeMeters, 0.01f, "Knee mortar must clamp to 50m");
            mortarSoldier.DialIndirectRange(2000f);
            Assert.AreEqual(650f, mortarSoldier.IndirectDialRangeMeters, 0.01f, "Knee mortar must clamp to 650m");
        }

        [NomonhanTest("M3: Verifies Easy Red 2 death hot-swap possession transfers control at 0 ticket cost")]
        public static void TestEasyRed2DeathHotSwap()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);

            SoldierController originalSoldier = bm.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(originalSoldier, "Must have an initial active soldier");
            int originalId = originalSoldier.RuntimeUnitId;

            IPossessableEntity deathEventVictim = null;
            bm.OnPlayerUnitDied += victim => { deathEventVictim = victim; };

            int ticketsBeforeDeath = bm.Director.IjaTickets;

            // Kill player-controlled soldier using direct combat damage
            originalSoldier.ApplyDirectDamage(200f, originalSoldier.transform.position, FactionId.USSR);

            Assert.IsFalse(originalSoldier.IsAlive, "Original soldier must be killed");

            // Verify OnPlayerUnitDied event was raised
            Assert.IsNotNull(deathEventVictim, "OnPlayerUnitDied event must fire");
            Assert.AreEqual(originalId, deathEventVictim.RuntimeUnitId, "Victim ID must match killed unit");

            // Perform seamless hot-swap takeover
            bool swapped = bm.PossessNearestFriendlyOnDeath();
            Assert.IsTrue(swapped, "Hot-swap possession to surviving friendly must succeed");

            IPossessableEntity newActive = bm.GetActiveEntity();
            Assert.IsNotNull(newActive, "New active possessed entity must not be null");
            Assert.IsTrue(newActive.IsAlive, "New possessed entity must be alive");
            Assert.IsTrue(newActive.IsPlayerControlled, "New possessed entity must be player controlled");
            Assert.AreEqual(FactionId.IJA, newActive.Faction, "New entity must belong to player faction");
            Assert.AreNotEqual(originalId, newActive.RuntimeUnitId, "New entity ID must differ from dead original unit");

            // Hot-swap possession must be completely FREE (0 ticket cost)
            Assert.AreEqual(ticketsBeforeDeath, bm.Director.IjaTickets,
                "Easy Red 2 hot-swap possession on death must cost 0 tickets");
        }

        [NomonhanTest("M4: Verifies MultiCrewGroundVehicle seat switching, shell cycling, and module damage")]
        public static void TestMultiCrewGroundVehicleControlAndModuleDamage()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);

            MultiCrewGroundVehicle tank = null;
            List<IPossessableEntity> entities = bm.GetAllEntities();
            for (int i = 0; i < entities.Count; i++)
            {
                if (entities[i] is MultiCrewGroundVehicle && entities[i].Faction == FactionId.IJA)
                {
                    tank = entities[i] as MultiCrewGroundVehicle;
                    break;
                }
            }

            Assert.IsNotNull(tank, "An IJA MultiCrewGroundVehicle tank must exist on the battlefield");

            // Possess tank
            bool possessed = bm.PossessExistingUnit(tank.RuntimeUnitId);
            Assert.IsTrue(possessed, "Possessing tank should succeed");
            Assert.IsTrue(tank.IsPlayerControlled, "Tank must be player controlled");

            // 1. Seat switching
            tank.SwitchSeat(CrewSeatRole.Gunner);
            Assert.AreEqual(CrewSeatRole.Gunner, tank.ActiveSeat, "Seat must switch to Gunner");

            tank.SwitchSeat(CrewSeatRole.Commander);
            Assert.AreEqual(CrewSeatRole.Commander, tank.ActiveSeat, "Seat must switch to Commander");

            tank.SwitchSeat(CrewSeatRole.Driver);
            Assert.AreEqual(CrewSeatRole.Driver, tank.ActiveSeat, "Seat must switch to Driver");

            // 2. Shell cycling
            tank.SelectShellType(AmmoShellType.AP);
            Assert.AreEqual(AmmoShellType.AP, tank.ActiveShellType, "Active shell should be AP");

            tank.CycleShellType();
            Assert.AreEqual(AmmoShellType.HE, tank.ActiveShellType, "Shell cycling should switch to HE");

            // 3. Module impairment via VehicleDamageController
            VehicleDamageController damage = tank.GetComponent<VehicleDamageController>();
            Assert.IsNotNull(damage, "Tank must have a VehicleDamageController");

            IArmorPenetrationModel armorModel = new ArmorPenetrationModel();
            ShellSpec penetratingApShell = new ShellSpec
            {
                Id = "test_45mm_ap",
                CaliberMm = 45f,
                MuzzleVelocityMs = 760f,
                PenAt100mMm = 55f,
                PenAt500mMm = 48f,
                PenAt1000mMm = 38f,
                ShellType = AmmoShellType.AP,
                BaseDamage = 80f,
                BlastRadiusMeters = 0f
            };

            // Test Engine impairment (localPt.z < -0.70f)
            Vector3 engineHitPoint = tank.transform.position - tank.transform.forward * 1.2f + new Vector3(0f, 0.8f, 0f);
            damage.EvaluateAndApplyShellHit(
                armorModel,
                penetratingApShell,
                engineHitPoint,
                tank.transform.forward,
                -tank.transform.forward,
                100f,
                FactionId.USSR,
                0.80f, // No ammo rack detonation roll
                out ArmorFace hitFace);

            Assert.IsTrue(damage.IsEngineDestroyed, "Engine must be destroyed from rear engine compartment penetration");
            Assert.IsTrue(tank.IsEngineDamaged, "Tank IsEngineDamaged property must reflect destroyed engine");

            // Test Track / Mobility impairment (localPt.y < 0.68f && localPt.x > 0.72f)
            Vector3 trackHitPoint = tank.transform.position + tank.transform.right * 1.1f + new Vector3(0f, 0.4f, 0f);
            damage.EvaluateAndApplyShellHit(
                armorModel,
                penetratingApShell,
                trackHitPoint,
                -tank.transform.right,
                tank.transform.right,
                100f,
                FactionId.USSR,
                0.80f,
                out hitFace);

            Assert.IsTrue(damage.IsMobilityDestroyed, "Mobility must be destroyed from track penetration");
            Assert.IsTrue(tank.IsMobilityDamaged, "Tank IsMobilityDamaged property must reflect destroyed track");

            // Test Turret Ring Jam (localPt.y between 1.28f and 1.42f)
            Vector3 turretRingHitPoint = tank.transform.position + new Vector3(0f, 1.35f, 0.2f);
            damage.EvaluateAndApplyShellHit(
                armorModel,
                penetratingApShell,
                turretRingHitPoint,
                tank.transform.forward,
                -tank.transform.forward,
                100f,
                FactionId.USSR,
                0.80f,
                out hitFace);

            Assert.IsTrue(damage.IsTurretJammed, "Turret ring must be jammed from turret ring penetration");
            Assert.IsTrue(tank.IsTurretDamaged, "Tank IsTurretDamaged property must reflect jammed turret");

            // Test Ammo Rack Catastrophic Cook-off (deterministic roll < 0.35f)
            Vector3 ammoRackHitPoint = tank.transform.position + new Vector3(0f, 0.90f, 0.1f); // inside ammo rack box
            damage.EvaluateAndApplyShellHit(
                armorModel,
                penetratingApShell,
                ammoRackHitPoint,
                tank.transform.forward,
                -tank.transform.forward,
                100f,
                FactionId.USSR,
                0.10f, // Triggers Ammo Rack Detonation (< 0.35f)
                out hitFace);

            Assert.IsTrue(damage.WasAmmoDetonated, "Ammo rack cook-off must be triggered when roll < 0.35f");
            Assert.AreEqual(0f, damage.Health, 0.001f, "Catastrophic cook-off must reduce vehicle health to 0 immediately");
            Assert.IsFalse(damage.IsAlive, "Vehicle must no longer be alive after catastrophic cook-off");
        }

        [NomonhanTest("M4: Verifies FieldArtillery direct/indirect toggle and FighterAircraft bomb release")]
        public static void TestFieldArtilleryAndAircraftMechanics()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);

            FieldArtilleryController artillery = null;
            FighterAircraftController aircraft = null;

            List<IPossessableEntity> entities = bm.GetAllEntities();
            for (int i = 0; i < entities.Count; i++)
            {
                if (entities[i] is FieldArtilleryController fa && fa.Faction == FactionId.IJA)
                {
                    if (fa.DefinitionId == "ija_type90_75mm_field" || artillery == null)
                    {
                        artillery = fa;
                    }
                }
                if (aircraft == null && entities[i] is FighterAircraftController && entities[i].Faction == FactionId.IJA)
                {
                    aircraft = entities[i] as FighterAircraftController;
                }
            }

            if (artillery == null || !artillery.SupportsIndirectFire)
            {
                bm.DeployPlayerUnit(UnitCategory.FieldArtillery, "ija_type90_75mm_field", "sector_khalkhin_ford");
                artillery = bm.GetActiveEntity() as FieldArtilleryController;
            }

            Assert.IsNotNull(artillery, "IJA Field Artillery must exist");
            Assert.IsNotNull(aircraft, "IJA Fighter Aircraft must exist");

            // Field artillery fire mode toggle
            Assert.IsTrue(artillery.SupportsIndirectFire, "Type 90 75mm artillery should support indirect fire");
            Assert.IsFalse(artillery.IsIndirectFireMode, "Default fire mode should be direct");

            bool isIndirect = artillery.ToggleFireMode();
            Assert.IsTrue(isIndirect, "Toggling fire mode should activate indirect fire");
            Assert.IsTrue(artillery.IsIndirectFireMode, "Property must report indirect fire mode active");

            bool isDirectAgain = !artillery.ToggleFireMode();
            Assert.IsTrue(isDirectAgain, "Toggling again should return to direct fire mode");
            Assert.IsFalse(artillery.IsIndirectFireMode, "Property must report direct fire mode active");

            // Aircraft bomb release
            int initialBombs = aircraft.BombsRemaining;
            Assert.AreEqual(4, initialBombs, "Ki-27 aircraft should start with 4 aerial bombs (4x25kg)");

            for (int b = initialBombs - 1; b >= 0; b--)
            {
                bool dropped = aircraft.TryReleaseBomb();
                Assert.IsTrue(dropped, "Bomb drop should succeed while bombs remain");
                Assert.AreEqual(b, aircraft.BombsRemaining, "Bombs remaining must decrement accurately");
                aircraft.StepFlight(0.70f);
            }

            bool dropEmpty = aircraft.TryReleaseBomb();
            Assert.IsFalse(dropEmpty, "Dropping with 0 bombs remaining must fail");
            Assert.AreEqual(0, aircraft.BombsRemaining, "Bombs remaining must stay at 0");
        }

        [NomonhanTest("M5: Verifies BattleDirector 3-sector capture, majority ticket bleed, and BattleEndSummary outcome")]
        public static void TestBattleDirectorFullCaptureAndTicketBleedVictory()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);

            BattleEndSummary receivedSummary = null;
            bm.OnBattleEnded += summary => { receivedSummary = summary; };

            // Set all 3 sectors as fully captured by IJA
            int ijaOwnedCount = 0;
            for (int i = 0; i < bm.Director.Sectors.Count; i++)
            {
                CaptureSectorState s = bm.Director.Sectors[i];
                s.ControlValue = 1.0f;
                s.Owner = FactionId.IJA;
                if (s.Owner == FactionId.IJA) ijaOwnedCount++;
            }

            Assert.AreEqual(3, ijaOwnedCount, "IJA must own all 3 sectors");

            // Reduce USSR tickets close to 0 to accelerate simulation
            bm.Director.TrySpendTicketAmount(FactionId.USSR, 998);
            Assert.AreEqual(2, bm.Director.UssrTickets, "USSR tickets should be 2 before bleed");

            // Simulate majority ticket bleed ticks
            var emptyWeights = new Dictionary<string, (int ijaWeight, int ussrWeight)>();
            for (int i = 0; i < bm.Director.Sectors.Count; i++)
            {
                emptyWeights[bm.Director.Sectors[i].SectorId] = (1, 0);
            }

            int safetyIterations = 100;
            while (bm.Director.CurrentOutcome == BattleOutcome.Ongoing && safetyIterations-- > 0)
            {
                bm.Director.Tick(1.0f, emptyWeights);
            }

            Assert.AreNotEqual(BattleOutcome.Ongoing, bm.Director.CurrentOutcome, "Battle must conclude when tickets reach 0");
            Assert.AreEqual(BattleOutcome.IJAVictory, bm.Director.CurrentOutcome, "Outcome must be IJAVictory");
            Assert.IsNotNull(receivedSummary, "BattleEndSummary must have been delivered via OnBattleEnded");
            Assert.AreEqual(BattleOutcome.IJAVictory, receivedSummary.Outcome, "Summary outcome must match");
            Assert.AreEqual(0, receivedSummary.UssrRemainingTickets, "USSR remaining tickets must be 0");
        }

        [NomonhanTest("M5: Verifies NomonhanUiRoot binds cleanly to decoupled IBattleHudBridge and creates UI views")]
        public static void TestUiHudBridgeIntegration()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);

            // Construct concrete bridge connected to test battle manager
            TestBattleBridge bridge = new TestBattleBridge(bm);

            // Dynamically instantiate UI hierarchy
            NomonhanUiRoot uiRoot = NomonhanUiRoot.CreateAndBind(bridge);

            Assert.IsNotNull(uiRoot, "NomonhanUiRoot must be instantiated");
            Assert.IsNotNull(uiRoot.RootCanvas, "Root Canvas must be created");
            Assert.IsNotNull(uiRoot.CombatHudView, "CombatHudView must be created");
            Assert.IsNotNull(uiRoot.DeploymentMapScreen, "TacticalDeploymentMapScreen must be created");
            Assert.IsNotNull(uiRoot.DeathTakeoverPanel, "DeathTakeoverPanel must be created");
            Assert.IsNotNull(uiRoot.ScoreboardView, "BattleEndScoreboardView must be created");
            Assert.IsNotNull(uiRoot.FactionSelectScreen, "FactionSelectScreen must be created");

            // Test telemetry snapshot
            HudPlayerTelemetry telemetry = bridge.GetPlayerTelemetry();
            Assert.IsNotNull(telemetry, "Telemetry snapshot must not be null");
            Assert.IsTrue(telemetry.HasAlivePlayerUnit, "Telemetry must report alive player unit");
            Assert.AreEqual(FactionId.IJA, telemetry.Faction, "Telemetry faction must match IJA");

            // Test map markers
            List<HudMapMarker> markers = bridge.GetFriendlyMapMarkers();
            Assert.IsNotNull(markers, "Friendly markers list must not be null");
            Assert.IsTrue(markers.Count >= 1, "Must have friendly map markers");

            // Clean up UI root
            UnityEngine.Object.DestroyImmediate(uiRoot.gameObject);
        }

        [NomonhanTest("Audit Fix: Verifies SquadController builds full humanoid soldiers with SSh-36 / Type 90 helmets")]
        public static void TestHumanoidSoldierHierarchyAndHelmets()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.USSR);
            bm.ExternalVisualBuilder = (defId, fac) => Nomonhan.TerrainArt.ProceduralWarMeshFactory.CreateAssetById(defId);
            bm.InitializeCampaign(FactionId.USSR, TestEnvironment.ResolveDataDirectory());

            int ussrCount = 0;
            int ijaCount = 0;
            foreach (var ent in bm.GetAllEntities())
            {
                if (ent is SoldierController sc)
                {
                    Assert.IsNotNull(Nomonhan.TerrainArt.ProceduralWarMeshFactory.FindDeepChild(sc.transform, "Torso"),
                        "Soldier must contain humanoid Torso mesh");
                    Assert.IsNotNull(Nomonhan.TerrainArt.ProceduralWarMeshFactory.FindDeepChild(sc.transform, "LeftHipPivot"),
                        "Soldier must contain LeftHipPivot for locomotion");
                    if (sc.Faction == FactionId.USSR)
                    {
                        Assert.IsNotNull(Nomonhan.TerrainArt.ProceduralWarMeshFactory.FindDeepChild(sc.transform, "SSh36Dome"),
                            "USSR soldier must wear SSh-36 helmet");
                        ussrCount++;
                    }
                    else if (sc.Faction == FactionId.IJA)
                    {
                        Assert.IsNotNull(Nomonhan.TerrainArt.ProceduralWarMeshFactory.FindDeepChild(sc.transform, "Type90HelmetDome"),
                            "IJA soldier must wear Type 90 helmet");
                        ijaCount++;
                    }
                }
            }
            Assert.IsTrue(ussrCount >= 8 && ijaCount >= 8, "Both USSR and IJA squads must spawn full humanoid soldiers");
        }

        [NomonhanTest("Audit Fix: Verifies tactical sector deployment spawns on friendly approach outside river channel")]
        public static void TestTacticalSectorApproachSpawningOutsideRiver()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.USSR);
            bool ok = bm.DeployPlayerUnit(UnitCategory.InfantrySquad, "ussr_rifle_squad_1st", BattleDirector.SectorKhalkhinFordId);
            Assert.IsTrue(ok, "USSR Ford deployment must succeed");
            Vector3 p = bm.GetActiveEntity().EntityTransform.position;
            Assert.IsTrue(p.x <= 332f || p.x >= 428f, "Spawn X must remain safely outside deep river channel [332, 428]");
            Assert.IsTrue(Math.Abs(p.x - 380f) >= 150f && Math.Abs(p.x - 380f) <= 260f, "Spawn must provide a 150-260m approach instead of point-blank combat");
        }

        [NomonhanTest("Audit Fix: Verifies tank defaults to 3rd-person Commander seat on player possession")]
        public static void TestTankDefaultsToCommanderSeatOnPossession()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.IJA);
            bool ok = bm.DeployPlayerUnit(UnitCategory.Tank, "ija_type97_chiha", BattleDirector.SectorNomonhanDunesId);
            Assert.IsTrue(ok, "Chi-Ha deployment must succeed");
            MultiCrewGroundVehicle tank = bm.GetActiveEntity() as MultiCrewGroundVehicle;
            Assert.IsNotNull(tank, "Active entity must be MultiCrewGroundVehicle");
            Assert.AreEqual(CrewSeatRole.Commander, tank.ActiveSeat, "Newly possessed tank must default to Commander 3rd-person view");
        }

        [NomonhanTest("Squad Roles & Live Switching: Verifies SquadLeader command authority, specialist roles, medkit, grenade, and live T-switching")]
        public static void TestSquadRolesLeaderAuthorityConsumablesAndLiveSwitch()
        {
            NomonhanBattleManager bm = SetupBattleManager(FactionId.USSR);
            Assert.IsTrue(bm.Database.Squads.Count >= 8, "Both factions must have 4 selectable infantry squad loadouts (8 total)");

            SoldierController leader = bm.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(leader);
            Assert.IsTrue(leader.IsSquadLeader, "Initial member must be SquadLeader");
            Assert.IsTrue(bm.IssuePlayerSquadOrder(SquadOrderType.AttackTarget, new Vector3(580f, 30f, 760f)),
                "SquadLeader must have command authority");

            // Test Medkit heal
            leader.ApplyDirectDamage(60f, leader.transform.position, FactionId.IJA);
            Assert.AreEqual(40f, leader.Health, 0.1f);
            Assert.IsTrue(leader.UseMedkit(), "UseMedkit must heal injured soldier");
            Assert.AreEqual(95f, leader.Health, 0.1f);
            Assert.AreEqual(1, leader.MedkitsRemaining);

            // Test Grenade throw
            int projBefore = bm.Projectiles.ActiveProjectileCount;
            Assert.IsTrue(leader.ThrowGrenade(), "ThrowGrenade must spawn explosive grenade");
            Assert.AreEqual(1, leader.GrenadesRemaining);
            Assert.AreEqual(projBefore + 1, bm.Projectiles.ActiveProjectileCount);

            // Live switch while alive to Sniper & AntiTank -> non-leader cannot issue squad orders!
            Assert.IsTrue(bm.SwitchToSquadRole(SquadMemberRole.Sniper), "Must switch to alive Sniper while alive");
            SoldierController sniper = bm.GetActiveEntity() as SoldierController;
            Assert.IsNotNull(sniper);
            Assert.AreEqual(SquadMemberRole.Sniper, sniper.MemberRole);
            Assert.IsFalse(sniper.IsSquadLeader);
            Assert.IsFalse(bm.IssuePlayerSquadOrder(SquadOrderType.HoldPosition, sniper.transform.position),
                "Non-leader Sniper must NOT have squad command authority");

            Assert.IsTrue(bm.SwitchToSquadRole(SquadMemberRole.AntiTank), "Must switch to alive AntiTank specialist");
            Assert.IsTrue(bm.CycleSquadMember(), "CycleSquadMember (T) must switch to next alive squadmate");
        }

        private sealed class TestBattleBridge : IBattleHudBridge
        {
            private readonly NomonhanBattleManager _manager;

            public TestBattleBridge(NomonhanBattleManager manager)
            {
                _manager = manager;
            }

            public FactionId SelectedFaction => _manager.PlayerFaction;
            public BattleMapType SelectedMapType { get; set; } = BattleMapType.KhalkhinGolSteppe;
            public bool IsCampaignStarted => _manager.IsCampaignStarted;
            public HistoricalDatabase Database => _manager.Database;
            public BattleDirector Director => _manager.Director;

            public HudPlayerTelemetry GetPlayerTelemetry()
            {
                IPossessableEntity active = _manager.GetActiveEntity();
                HudPlayerTelemetry t = new HudPlayerTelemetry();
                if (active != null)
                {
                    t.HasAlivePlayerUnit = active.IsAlive;
                    t.UnitId = active.RuntimeUnitId;
                    t.Faction = active.Faction;
                    t.Category = active.Category;
                    t.UnitDisplayName = active.DisplayName;
                    t.Health = active.Health;
                    t.MaxHealth = active.MaxHealth;
                    t.CurrentAmmo = active.CurrentAmmo;
                    t.MaxAmmo = active.MaxAmmo;
                }
                return t;
            }

            public List<HudMapMarker> GetFriendlyMapMarkers()
            {
                List<HudMapMarker> list = new List<HudMapMarker>();
                List<IPossessableEntity> all = _manager.GetAllEntities();
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Faction == _manager.PlayerFaction)
                    {
                        Vector3 pos = all[i].EntityTransform != null ? all[i].EntityTransform.position : Vector3.zero;
                        list.Add(new HudMapMarker(all[i].RuntimeUnitId, all[i].Faction, all[i].Category,
                            new Vec3(pos.x, pos.y, pos.z), all[i].IsPlayerControlled));
                    }
                }
                return list;
            }

            public List<HudMapMarker> GetEnemySpottedMapMarkers()
            {
                return new List<HudMapMarker>();
            }

            public List<HudOverheadMarker> GetOverheadMarkers()
            {
                return new List<HudOverheadMarker>();
            }

            public List<HudSquadMemberInfo> GetPlayerSquadRoster()
            {
                return new List<HudSquadMemberInfo>();
            }

            public List<RuntimeUnitRecord> GetDeathTakeoverCandidates()
            {
                return _manager.GetPlayerTakeoverCandidates();
            }

            public void SelectFactionAndStart(FactionId faction)
            {
                _manager.InitializeCampaign(faction);
            }

            public bool RequestDeployUnit(UnitCategory category, string definitionId, string sectorId)
            {
                return _manager.DeployPlayerUnit(category, definitionId, sectorId);
            }

            public bool RequestPossessUnit(int runtimeUnitId)
            {
                return _manager.PossessExistingUnit(runtimeUnitId);
            }

            public bool RequestPossessNearestOnDeath()
            {
                return _manager.PossessNearestFriendlyOnDeath();
            }

            public void RequestSquadOrder(SquadOrderType order)
            {
                _manager.IssuePlayerSquadOrder(order, Vector3.zero);
            }

            public void RequestRestartBattle()
            {
                _manager.RestartBattle();
            }
        }
    }
}
