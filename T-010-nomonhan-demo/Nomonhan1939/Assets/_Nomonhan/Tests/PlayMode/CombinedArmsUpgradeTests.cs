using NUnit.Framework;
using UnityEngine;
using Nomonhan.Core;
using Nomonhan.Gameplay;
using Nomonhan.Data;
namespace Nomonhan.Tests.PlayMode
{
    public class CombinedArmsUpgradeTests
    {
        private NomonhanBattleManager battle;
        [SetUp] public void Setup()
        {
            if (NomonhanBattleManager.Instance != null) Object.DestroyImmediate(NomonhanBattleManager.Instance.gameObject);
            battle = new GameObject("UpgradeTests").AddComponent<NomonhanBattleManager>();
            battle.InitializeCampaign(FactionId.USSR); battle.enabled = false;
            battle.TerrainHeightSampler = p => 0f;
            battle.Projectiles.TerrainHeightSampler = p => 0f;
        }
        [TearDown] public void Cleanup() { if (battle != null) Object.DestroyImmediate(battle.gameObject); }
        [Test] public void SuppressionRemovedAndBothArmiesHaveFiveGuns()
        {
            int ija = 0, ussr = 0, infantry = 0;
            foreach (var unit in battle.GetAllEntities())
            {
                if (unit.Category == UnitCategory.FieldArtillery) { if (unit.Faction == FactionId.IJA) ija++; else ussr++; }
                if (unit is SoldierController soldier) { soldier.ApplySuppression(10f); Assert.AreEqual(0f, soldier.SuppressionLevel); infantry++; }
            }
            Assert.AreEqual(5, ija); Assert.AreEqual(5, ussr); Assert.GreaterOrEqual(infantry, 120);
        }
        [Test] public void GrenadeThrowConsumesInventoryAndProducesRealBlast()
        {
            SoldierController thrower = null, enemy = null;
            foreach (var unit in battle.GetAllEntities()) if (unit is SoldierController soldier)
            { if (soldier.Faction == FactionId.USSR && thrower == null) thrower = soldier; else if (soldier.Faction == FactionId.IJA && enemy == null) enemy = soldier; }
            thrower.transform.position = new Vector3(2000f, 0f, 2000f); enemy.transform.position = new Vector3(2000f, 0f, 2030f);
            Physics.SyncTransforms(); int grenades = thrower.GrenadesRemaining; int blasts = 0;
            battle.Projectiles.OnProjectileImpact += (p, type, pen, rico) => { if (type == AmmoShellType.MortarHE) blasts++; };
            Assert.IsTrue(thrower.ThrowGrenadeAt(enemy.transform.position + Vector3.up));
            Assert.AreEqual(grenades - 1, thrower.GrenadesRemaining);
            for (int i = 0; i < 240; i++) battle.Projectiles.StepSimulation(1f / 60f);
            Assert.Greater(blasts, 0); Assert.Less(enemy.Health, 100f);
        }
        [Test] public void SweptTankFootprintKillsEnemyAndAttributesDeathCamera()
        {
            var player = battle.GetActiveEntity() as SoldierController;
            MultiCrewGroundVehicle tank = null;
            foreach (var unit in battle.GetAllEntities()) if (unit is MultiCrewGroundVehicle v && v.Faction == FactionId.IJA) { tank = v; break; }
            tank.transform.rotation = Quaternion.identity; tank.transform.position = new Vector3(2000f, 0f, 2010f);
            player.transform.position = new Vector3(2000f, 0f, 2000f);
            tank.ResolveRunOver(new Vector3(2000f, 0f, 1990f), tank.transform.position);
            Assert.IsFalse(player.IsAlive);
            Assert.AreEqual(tank.transform, battle.CameraRig.DeathCameraKiller);
        }
        [TestCase(FactionId.USSR)] [TestCase(FactionId.IJA)]
        public void AirForceExecutesStrafingAndBombingRuns(FactionId faction)
        {
            FighterAircraftController aircraft = null; MultiCrewGroundVehicle target = null;
            foreach (var entity in battle.GetAllEntities())
            {
                if (entity is FighterAircraftController plane && plane.Faction == faction) aircraft = plane;
                if (entity is MultiCrewGroundVehicle tank && tank.Faction != faction) target = tank;
            }
            foreach (var entity in battle.GetAllEntities()) if (entity != aircraft && entity != target) { entity.ApplyDirectDamage(100000f, entity.EntityTransform.position, entity.Faction == FactionId.IJA ? FactionId.USSR : FactionId.IJA); entity.EntityTransform.gameObject.SetActive(false); }
            target.transform.position = new Vector3(600f, 0f, 600f);
            target.DamageController.ConfigureForVehicle(new VehicleDefinition { Name = "Air target", ArmorFrontMm = 80f, ArmorSideMm = 80f, ArmorRearMm = 80f, ArmorTopMm = 80f }, target.Faction, target.TurretPivot, 10000f);
            aircraft.transform.position = new Vector3(0f, 145f, 600f); aircraft.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Physics.SyncTransforms();
            for (int i = 0; i < 3600 && aircraft.IsAlive; i++) { aircraft.StepFlight(0.05f); battle.Projectiles.StepSimulation(0.05f); }
            Assert.IsTrue(aircraft.IsAlive, "AI must pull out above terrain");
            Assert.Greater(aircraft.AiStrafingBursts, 0, "Aircraft must fire during a ground attack");
            Assert.Greater(aircraft.AiBombsReleased, 0, "Aircraft must release actual bombs with forward lead");
        }
    }
}
