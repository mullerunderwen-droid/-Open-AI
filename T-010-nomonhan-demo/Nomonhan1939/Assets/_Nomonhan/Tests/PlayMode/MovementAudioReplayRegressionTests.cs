using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Nomonhan.Core;
using Nomonhan.Gameplay;
namespace Nomonhan.Tests.PlayMode
{
    public class MovementAudioReplayRegressionTests
    {
        private readonly List<Object> owned = new List<Object>();
        private GameObject Make(string name) { var go = new GameObject(name); owned.Add(go); return go; }
        [TearDown] public void Cleanup() { foreach (var obj in owned) if (obj != null) Object.DestroyImmediate(obj); owned.Clear(); }
        private SoldierController Soldier(int id, Vector3 position)
        {
            var go = Make("Walker"); go.transform.position = position;
            var soldier = go.AddComponent<SoldierController>();
            soldier.Configure(id, FactionId.USSR, null, null, null, "Walker"); soldier.enabled = false;
            return soldier;
        }
        [Test] public void HillIsWalkableInsteadOfBeingTreatedAsWall()
        {
            var data = new TerrainData { heightmapResolution = 33, size = new Vector3(100f, 80f, 100f) }; owned.Add(data);
            var heights = new float[33, 33];
            for (int z = 0; z < 33; z++) for (int x = 0; x < 33; x++) heights[z, x] = z / 32f;
            data.SetHeights(0, 0, heights);
            var terrain = Terrain.CreateTerrainGameObject(data); owned.Add(terrain);
            var soldier = Soldier(9001, new Vector3(25f, 16f, 20f));
            Physics.SyncTransforms();
            var move = typeof(SoldierController).GetMethod("MoveTowardWorldPoint", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < 160; i++)
            {
                move.Invoke(soldier, new object[] { new Vector3(25f, 64f, 80f), 3f, 0.1f });
                Vector3 position = soldier.transform.position; position.y = terrain.GetComponent<Terrain>().SampleHeight(position); soldier.transform.position = position;
            }
            Assert.Greater(soldier.transform.position.z, 65f);
            Assert.Greater(soldier.transform.position.y, 50f);
            Assert.Less(Mathf.Abs(soldier.transform.position.x - 25f), 2f);
        }
        [Test] public void SoldiersChooseDifferentStableRandomApproaches()
        {
            var choose = typeof(SoldierController).GetMethod("TacticalDestination", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Soldier(8101, new Vector3(25f, 0f, 25f));
            var b = Soldier(8102, new Vector3(25f, 0f, 25f));
            Vector3 objective = new Vector3(100f, 0f, 100f);
            Vector3 first = (Vector3)choose.Invoke(a, new object[] { objective, false });
            Vector3 second = (Vector3)choose.Invoke(b, new object[] { objective, false });
            Assert.Greater(Vector3.Distance(first, second), 4f);
            Assert.Less(Vector3.Distance(first, (Vector3)choose.Invoke(a, new object[] { objective, false })), 0.01f, "Random steering must remain stable between frames");
        }
        [Test] public void ImpactsAndAircraftHaveIndependentAudibleChannels()
        {
            if (NomonhanAudioManager.Instance != null) Object.DestroyImmediate(NomonhanAudioManager.Instance.gameObject);
            Camera camera = Camera.main;
            if (camera == null) { camera = Make("MainCamera").AddComponent<Camera>(); camera.tag = "MainCamera"; }
            Vector3 oldPosition = camera.transform.position; camera.transform.position = new Vector3(600f, 100f, 600f);
            var audio = Make("Audio").AddComponent<NomonhanAudioManager>();
            var manager = Make("Projectiles").AddComponent<BallisticProjectileManager>(); manager.enabled = false;
            manager.TerrainHeightSampler = pos => 0f;
            manager.SpawnShell(new Nomonhan.Data.ShellDefinition { ShellType = "HE", CaliberMm = 75f, BlastRadiusMeters = 7f }, new Vector3(1100f, 1f, 600f), Vector3.down, FactionId.USSR, 999);
            manager.StepSimulation(0.1f);
            // A storm of small-arms calls must not consume explosion/aircraft channels.
            for (int i = 0; i < 80; i++) audio.PlayWeaponShot3D(camera.transform.position, true, 7.62f, true);
            audio.PlayAircraftGuns3D(new Vector3(600f, 300f, 950f));
            var channels = (AudioSource[])typeof(NomonhanAudioManager).GetField("_pool3d", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(audio);
            Assert.AreEqual(1, audio.ExplosionPlayCount);
            Assert.AreEqual(1, audio.AircraftGunPlayCount);
            Assert.AreEqual(new Vector3(1100f, 0f, 600f), channels[24].transform.position);
            Assert.AreEqual(new Vector3(600f, 300f, 950f), channels[32].transform.position);
            Assert.AreEqual(AudioRolloffMode.Linear, channels[24].rolloffMode);
            Assert.GreaterOrEqual(channels[24].maxDistance, 1400f);
            var clip = (AudioClip)typeof(NomonhanAudioManager).GetField("_explosionClip", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(audio);
            var samples = new float[clip.samples * clip.channels]; clip.GetData(samples, 0);
            float energy = 0f; foreach (float sample in samples) energy += sample * sample;
            Assert.Greater(Mathf.Sqrt(energy / samples.Length), 0.03f, "Explosion source must contain a non-silent waveform");
            camera.transform.position = oldPosition;
        }
    }
}
