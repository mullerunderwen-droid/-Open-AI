#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Nomonhan.Core;
using Nomonhan.Data;
using Nomonhan.TerrainArt;
using Nomonhan.Gameplay;
using Nomonhan.UI;

namespace Nomonhan.Tests.PlayMode
{
    [TestFixture]
    public class NomonhanPlayModeTests
    {
        private GameObject _battleManagerGo;
        private NomonhanBattleManager _battleManager;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (NomonhanBattleManager.Instance != null)
            {
                Object.DestroyImmediate(NomonhanBattleManager.Instance.gameObject);
            }

            _battleManagerGo = new GameObject("PlayMode_BattleManager");
            _battleManager = _battleManagerGo.AddComponent<NomonhanBattleManager>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_battleManagerGo != null)
            {
                Object.DestroyImmediate(_battleManagerGo);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayMode_Campaign_FullInitializationAndOob()
        {
            _battleManager.InitializeCampaign(FactionId.IJA);
            yield return null;

            Assert.IsTrue(_battleManager.IsCampaignStarted, "Campaign must be started");
            Assert.AreEqual(FactionId.IJA, _battleManager.PlayerFaction, "Player faction must be IJA");
            Assert.IsNotNull(_battleManager.Director, "Director must be active");
            Assert.AreEqual(BattleOutcome.Ongoing, _battleManager.Director.CurrentOutcome, "Outcome must be Ongoing");

            IPossessableEntity active = _battleManager.GetActiveEntity();
            Assert.IsNotNull(active, "Active player entity must exist");
            Assert.IsTrue(active.IsPlayerControlled, "Entity must be player controlled");
            Assert.AreEqual(FactionId.IJA, active.Faction, "Active entity must be IJA");

            List<IPossessableEntity> entities = _battleManager.GetAllEntities();
            Assert.GreaterOrEqual(entities.Count, 10, "Must spawn at least 10 historical units");
        }

        [UnityTest]
        public IEnumerator PlayMode_Terrain_ElevationAndSplatSampling()
        {
            float fordHeight = NomonhanHeightmapMath.SampleHeightMeters(380f, 600f);
            float steppeHeight = NomonhanHeightmapMath.SampleHeightMeters(160f, 600f);
            float dunesHeight = NomonhanHeightmapMath.SampleHeightMeters(840f, 540f);
            float heightsElevation = NomonhanHeightmapMath.SampleHeightMeters(580f, 760f);

            Assert.Less(fordHeight, steppeHeight, "Ford must be lower than steppe baseline");
            Assert.Less(steppeHeight, dunesHeight, "Steppe must be lower than dunes");
            Assert.Less(dunesHeight, heightsElevation, "Dunes must be lower than Bain Tsagan heights");

            var splat = NomonhanHeightmapMath.SampleSplatWeights(380f, 600f);
            Assert.AreEqual(1.0f, splat.Sum, 0.005f, "Splat weights must normalize to 1.0f");
            Assert.Greater(splat.RiverPebbles, 0.2f, "Ford must feature river pebble texture splatting");

            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayMode_Gameplay_UnitDeploymentAndTicketSpend()
        {
            _battleManager.InitializeCampaign(FactionId.IJA);
            yield return null;

            int initialTickets = _battleManager.Director.IjaTickets;
            bool deployed = _battleManager.DeployPlayerUnit(UnitCategory.Tank, "ija_type97_chiha", "sector_nomonhan_dunes");
            yield return null;

            Assert.IsTrue(deployed, "Deploying Type 97 Chi-Ha tank should succeed");
            int expectedCost = _battleManager.Database.Vehicles["ija_type97_chiha"].TicketCost;
            int cost = initialTickets - _battleManager.Director.IjaTickets;
            Assert.AreEqual(expectedCost, cost, "Deploying Chi-Ha must deduct configured VehicleDefinition.TicketCost");

            IPossessableEntity active = _battleManager.GetActiveEntity();
            Assert.IsNotNull(active, "Player should now possess newly deployed tank");
            Assert.AreEqual(UnitCategory.Tank, active.Category, "Category must be Tank");
        }

        [UnityTest]
        public IEnumerator PlayMode_Gameplay_EasyRed2DeathHotSwap()
        {
            _battleManager.InitializeCampaign(FactionId.IJA);
            yield return null;

            IPossessableEntity initial = _battleManager.GetActiveEntity();
            Assert.IsNotNull(initial, "Initial player soldier must exist");
            int initialId = initial.RuntimeUnitId;
            int ticketsBeforeDeath = _battleManager.Director.IjaTickets;

            bool diedCallbackReceived = false;
            _battleManager.OnPlayerUnitDied += victim => { diedCallbackReceived = true; };

            SoldierController initialSoldier = initial as SoldierController;
            Assert.IsNotNull(initialSoldier, "Initial possessed entity must be a SoldierController");
            initialSoldier.ApplyDirectDamage(250f, initialSoldier.transform.position, FactionId.USSR);
            yield return null;

            Assert.IsTrue(diedCallbackReceived, "OnPlayerUnitDied event must fire");

            bool swapped = _battleManager.PossessNearestFriendlyOnDeath();
            yield return null;

            Assert.IsTrue(swapped, "Hot-swap possession must succeed");
            IPossessableEntity current = _battleManager.GetActiveEntity();
            Assert.IsNotNull(current, "Current entity must not be null");
            Assert.IsTrue(current.IsAlive, "Current possessed unit must be alive");
            Assert.AreNotEqual(initialId, current.RuntimeUnitId, "Must have swapped to a new friendly soldier");
            Assert.AreEqual(ticketsBeforeDeath, _battleManager.Director.IjaTickets, "Hot-swap must cost 0 tickets");
        }

        [UnityTest]
        public IEnumerator PlayMode_Vehicles_MultiCrewSeatSwitchAndCannon()
        {
            _battleManager.InitializeCampaign(FactionId.IJA);
            yield return null;

            MultiCrewGroundVehicle tank = null;
            List<IPossessableEntity> entities = _battleManager.GetAllEntities();
            for (int i = 0; i < entities.Count; i++)
            {
                if (entities[i] is MultiCrewGroundVehicle && entities[i].Faction == FactionId.IJA)
                {
                    tank = entities[i] as MultiCrewGroundVehicle;
                    break;
                }
            }

            Assert.IsNotNull(tank, "IJA tank must exist");
            _battleManager.PossessExistingUnit(tank.RuntimeUnitId);
            yield return null;

            // Test seat switching
            tank.SwitchSeat(CrewSeatRole.Gunner);
            Assert.AreEqual(CrewSeatRole.Gunner, tank.ActiveSeat, "Seat must switch to Gunner");

            tank.SwitchSeat(CrewSeatRole.Commander);
            Assert.AreEqual(CrewSeatRole.Commander, tank.ActiveSeat, "Seat must switch to Commander");

            tank.SwitchSeat(CrewSeatRole.Driver);
            Assert.AreEqual(CrewSeatRole.Driver, tank.ActiveSeat, "Seat must switch to Driver");

            // Test shell cycling
            tank.SelectShellType(AmmoShellType.AP);
            Assert.AreEqual(AmmoShellType.AP, tank.ActiveShellType, "Active shell must be AP");

            tank.CycleShellType();
            Assert.AreEqual(AmmoShellType.HE, tank.ActiveShellType, "Shell cycling must toggle to HE");
        }
    }
}
#endif
