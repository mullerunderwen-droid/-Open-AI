using System.Collections.Generic;
using NUnit.Framework;
using Nomonhan.Core;
using Nomonhan.Data;
using Nomonhan.Gameplay;
using Nomonhan.TerrainArt;
using UnityEngine;

namespace Nomonhan.Tests.PlayMode
{
    public class CombatRegressionTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();
        private GameObject Make(string name) { var go = new GameObject(name); _objects.Add(go); return go; }
        private SoldierController Target(Vector3 pos, int id = 99)
        {
            var go = Make("Target"); go.transform.position = pos;
            var soldier = go.AddComponent<SoldierController>();
            soldier.Configure(id, FactionId.IJA, null, null, null, "Target"); soldier.enabled = false;
            return soldier;
        }
        private BallisticProjectileManager Projectiles()
        {
            var manager = Make("Projectiles").AddComponent<BallisticProjectileManager>(); manager.enabled = false; return manager;
        }
        [TearDown] public void Cleanup()
        {
            foreach (var go in _objects) if (go != null) Object.DestroyImmediate(go);
            _objects.Clear();
        }
        [TestCase(30f, 1f / 30f)] [TestCase(150f, 1f / 60f)] [TestCase(300f, 1f / 240f)] [TestCase(500f, 1f / 120f)]
        public void Rifle_CrosshairConvergenceHitsPhysicalTarget(float range, float dt)
        {
            var target = Target(new Vector3(2000f, 100f, 2000f + range));
            Vector3 eye = new Vector3(2000f, 101f, 2000f);
            Vector3 muzzle = eye + new Vector3(0.2f, -0.35f, 0.9f);
            Physics.SyncTransforms();
            Vector3 dir = CombatAim.Converge(eye, Vector3.forward, muzzle, 1, 750f);
            var manager = Projectiles();
            manager.SpawnWeaponBullet(null, muzzle, dir, FactionId.USSR, 1);
            for (int i = 0; i < 1200 && manager.ActiveProjectileCount > 0; i++) manager.StepSimulation(dt);
            Assert.Less(target.Health, 100f, "A physical projectile must hit the target selected by the sight ray");
        }
        [Test] public void Segment_IgnoresSourceAndTriggersButStillHitsEnemyInSameStep()
        {
            var source = Target(new Vector3(2000f, 100f, 2004f), 1);
            var target = Target(new Vector3(2000f, 100f, 2010f));
            var trigger = Make("CaptureTrigger"); trigger.transform.position = new Vector3(2000f, 101f, 2007f);
            trigger.AddComponent<BoxCollider>().isTrigger = true;
            Physics.SyncTransforms();
            var manager = Projectiles();
            manager.SpawnWeaponBullet(null, new Vector3(2000f, 101f, 2000f), Vector3.forward, FactionId.USSR, 1);
            manager.StepSimulation(0.025f);
            Assert.AreEqual(100f, source.Health);
            Assert.Less(target.Health, 100f);
            Assert.AreEqual(0, manager.ActiveProjectileCount);
            Assert.Greater(manager.VisibleTracerCount, 0, "Impact within one frame must retain the visible tracer");
            manager.StepSimulation(0.1f);
            Assert.AreEqual(0, manager.VisibleTracerCount);
        }
        [Test] public void AiVisibility_BlockedBySolidCoverButNotTrigger()
        {
            var target = Target(new Vector3(2000f, 100f, 2020f));
            var wall = Make("Cover"); wall.transform.position = new Vector3(2000f, 101f, 2010f);
            var box = wall.AddComponent<BoxCollider>(); box.size = new Vector3(4f, 4f, 1f);
            Physics.SyncTransforms();
            Assert.IsFalse(CombatAim.CanSee(new Vector3(2000f, 101f, 2000f), target, 1));
            box.isTrigger = true;
            Physics.SyncTransforms();
            Assert.IsTrue(CombatAim.CanSee(new Vector3(2000f, 101f, 2000f), target, 1));
        }
        [Test] public void Maxim_RequiresDeploymentAndSetupBeforeConsumingAmmo()
        {
            var go = ProceduralWarMeshFactory.CreateUssrSoldier("ussr_maxim_m1910"); _objects.Add(go);
            go.transform.position = new Vector3(2000f, 100f, 2000f);
            var gunner = go.AddComponent<SoldierController>();
            gunner.Configure(1, FactionId.USSR, null, new WeaponDefinition { Id = "ussr_maxim_m1910", MagazineCapacity = 250 }, null, "Gunner");
            gunner.enabled = false;
            Assert.IsTrue(gunner.RequiresDeployment);
            Assert.IsFalse(gunner.TryFireWeapon(Vector3.forward));
            Assert.AreEqual(250, gunner.CurrentAmmo);
            gunner.SetWeaponDeployed(true);
            Assert.IsTrue(gunner.IsWeaponDeployed);
            Assert.IsTrue(gunner.IsDeploying);
            Assert.IsFalse(gunner.TryFireWeapon(Vector3.forward));
            var mount = go.transform.Find("ussr_maxim_m1910");
            Assert.IsNotNull(mount, "The gun must be grounded under the unit root, outside the animated arms");
            Assert.AreEqual(0f, mount.localPosition.y, 0.001f);
            gunner.SetWeaponDeployed(false);
            Assert.IsFalse(gunner.IsWeaponDeployed);
            Assert.IsFalse(mount.gameObject.activeSelf);
        }
        [TestCase(CrewSeatRole.Commander)] [TestCase(CrewSeatRole.Gunner)]
        public void TankCannon_ActualCameraCrosshairHitsTarget(CrewSeatRole seat)
        {
            var bm = Make("AimBattle").AddComponent<NomonhanBattleManager>();
            bm.InitializeCampaign(FactionId.USSR);
            Assert.IsTrue(bm.DeployPlayerUnit(UnitCategory.Tank, "ussr_bt7_1937", BattleDirector.SectorBainTsaganId));
            var tank = bm.GetActiveEntity() as MultiCrewGroundVehicle;
            tank.transform.position = new Vector3(900f, 100f, 900f);
            tank.transform.rotation = Quaternion.identity;
            tank.SwitchSeat(seat);
            var rig = bm.CameraRig;
            object[] pose = { tank, 0f, Vector3.zero, Quaternion.identity, 60f };
            typeof(PlayerPossessionRig).GetMethod("ComputeDesiredCameraPose", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(rig, pose);
            Vector3 eye = (Vector3)pose[2]; Quaternion rotation = (Quaternion)pose[3];
            var target = Target(eye + rotation * Vector3.forward * 120f - Vector3.up);
            Physics.SyncTransforms();
            Assert.IsTrue(tank.TryFireMainCannon());
            for (int i = 0; i < 120 && bm.Projectiles.ActiveProjectileCount > 0; i++) bm.Projectiles.StepSimulation(1f / 120f);
            Assert.Less(target.Health, 100f, "A shell fired from the gun muzzle must hit the camera's crosshair target");
            int received = 0;
            bm.OnArmorHitFeedback += (text, pen, ricochet) => received++;
            var relay = typeof(NomonhanBattleManager).GetMethod("RelayArmorHitFeedback", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            relay.Invoke(bm, new object[] { tank.RuntimeUnitId + 1000, "AI hit", true, false });
            Assert.AreEqual(0, received, "Another unit's armor result must not reach this player's HUD");
            relay.Invoke(bm, new object[] { tank.RuntimeUnitId, "Player hit", true, false });
            Assert.AreEqual(1, received);
        }
        [Test] public void Shell_ArmorFeedbackRetainsSourceUnitId()
        {
            var go = Make("Armor"); go.transform.position = new Vector3(2000f, 100f, 2020f);
            var collider = go.AddComponent<BoxCollider>(); collider.center = Vector3.up; collider.size = new Vector3(3f, 2f, 3f);
            go.AddComponent<VehicleDamageController>().ConfigureForVehicle(new VehicleDefinition { Name = "Test tank", ArmorFrontMm = 5f }, FactionId.IJA, null);
            int source = -1; var manager = Projectiles();
            manager.OnArmorHitFeedback += (id, text, pen, ricochet) => source = id;
            Physics.SyncTransforms();
            manager.SpawnShell(null, new Vector3(2000f, 101f, 2000f), Vector3.forward, FactionId.USSR, 123);
            manager.StepSimulation(0.05f);
            Assert.AreEqual(123, source);
        }
    }
}
