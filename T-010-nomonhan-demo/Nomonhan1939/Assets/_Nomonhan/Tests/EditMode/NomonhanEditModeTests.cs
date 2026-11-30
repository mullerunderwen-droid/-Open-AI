#if UNITY_INCLUDE_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Nomonhan.Core;
using Nomonhan.Data;

namespace Nomonhan.Tests.EditMode
{
    [TestFixture]
    public class NomonhanEditModeTests
    {
        [Test]
        public void EditMode_Ballistics_GravityDropAndDrag()
        {
            var solver = new BallisticsSolver();
            var state = new ProjectileState
            {
                Position = new Vec3(0f, 100f, 0f),
                Velocity = new Vec3(800f, 0f, 0f),
                DragCoefficient = 0.002f,
                Gravity = 9.81f,
                CaliberMm = 7.62f,
                ElapsedTime = 0f,
                IsActive = true
            };

            BallisticStepResult result = solver.Step(state, 0.2f);

            Assert.Less(result.NewPosition.Y, result.PreviousPosition.Y, "New position Y must be lower than previous due to gravity");
            Assert.Greater(result.DropMeters, 0f, "Drop meters must be positive");
            Assert.Less(result.SpeedMs, 800f, "Speed must decrease due to air drag");
            Assert.IsTrue(result.NextState.IsActive, "Projectile should remain active");
        }

        [Test]
        public void EditMode_Ballistics_SuppressionOpenVsCover()
        {
            var solver = new BallisticsSolver();
            float suppOpen = solver.ComputeSuppressionDelta(2.5f, 7.62f, inCover: false);
            float suppCover = solver.ComputeSuppressionDelta(2.5f, 7.62f, inCover: true);

            Assert.Greater(suppOpen, 0f);
            Assert.Greater(suppCover, 0f);
            Assert.Greater(suppOpen, suppCover, "Suppression in the open must exceed suppression in cover");

            float suppFar = solver.ComputeSuppressionDelta(10.0f, 7.62f, false);
            Assert.AreEqual(0f, suppFar, 0.0001f, "Suppression beyond 8m must be zero");

            float decayed = solver.DecaySuppression(0.8f, 1.0f, underFire: false);
            Assert.Less(decayed, 0.8f, "Suppression should decay when not under fire");
        }

        [Test]
        public void EditMode_Armor_ApAutoRicochet()
        {
            var model = new ArmorPenetrationModel();
            var apShell = new ShellSpec
            {
                Id = "shell_test_45mm_ap",
                ShellType = AmmoShellType.AP,
                CaliberMm = 45f,
                MuzzleVelocityMs = 760f,
                PenAt100mMm = 50f,
                PenAt500mMm = 40f,
                PenAt1000mMm = 30f,
                BaseDamage = 100f
            };

            PenetrationResult res70 = model.EvaluateHit(apShell, 100f, 15f, 70f, VehicleModule.Hull, 0.5f);
            Assert.IsTrue(res70.IsRicochet, "AP at 70 degrees must auto-ricochet");
            Assert.IsFalse(res70.IsPenetrated);

            PenetrationResult res65 = model.EvaluateHit(apShell, 100f, 15f, 65f, VehicleModule.Hull, 0.5f);
            Assert.IsFalse(res65.IsRicochet, "AP at 65 degrees should not auto-ricochet");
        }

        [Test]
        public void EditMode_Armor_EffectiveArmorObliquity()
        {
            var model = new ArmorPenetrationModel();
            var apShell = new ShellSpec
            {
                Id = "shell_test_37mm_ap",
                ShellType = AmmoShellType.AP,
                CaliberMm = 37f,
                MuzzleVelocityMs = 700f,
                PenAt100mMm = 45f,
                PenAt500mMm = 35f,
                PenAt1000mMm = 25f,
                BaseDamage = 80f
            };

            PenetrationResult res = model.EvaluateHit(apShell, 100f, 20f, 60f, VehicleModule.Hull, 0.5f);
            Assert.AreEqual(40f, res.EffectiveArmorMm, 1.0f, "Effective armor at 60 deg obliquity must double nominal armor");
        }

        [Test]
        public void EditMode_Armor_DistanceFalloffAndAmmoDetonation()
        {
            var model = new ArmorPenetrationModel();
            var ija37Ap = new ShellSpec
            {
                Id = "shell_ija_37mm_ap",
                ShellType = AmmoShellType.AP,
                CaliberMm = 37f,
                MuzzleVelocityMs = 700f,
                PenAt100mMm = 36f,
                PenAt500mMm = 28f,
                PenAt1000mMm = 20f,
                BaseDamage = 75f
            };

            // 100m penetrates Ha-Go 12mm
            var resHaGo = model.EvaluateHit(ija37Ap, 100f, 12f, 0f, VehicleModule.Hull, 0.5f);
            Assert.IsTrue(resHaGo.IsPenetrated);

            // 1000m fails against angled heavy plate (e.g. 30mm at 35 deg)
            var resAngled = model.EvaluateHit(ija37Ap, 1000f, 30f, 35f, VehicleModule.Hull, 0.5f);
            Assert.IsFalse(resAngled.IsPenetrated);

            // AmmoRack roll < 0.35f detonates
            var resDetonate = model.EvaluateHit(ija37Ap, 100f, 10f, 0f, VehicleModule.AmmoRack, 0.20f);
            Assert.IsTrue(resDetonate.TriggeredAmmoDetonation, "AmmoRack roll < 0.35f must trigger detonation");

            var resNoDetonate = model.EvaluateHit(ija37Ap, 100f, 10f, 0f, VehicleModule.AmmoRack, 0.50f);
            Assert.IsFalse(resNoDetonate.TriggeredAmmoDetonation, "AmmoRack roll >= 0.35f must not trigger detonation");
        }

        [Test]
        public void EditMode_SquadAi_SuppressionPinnedDownAndOrders()
        {
            var fsm = new SquadAiStateMachine();

            var ctxPinned = new SquadContext
            {
                ActiveOrder = SquadOrderType.AttackTarget,
                SuppressionLevel = 0.75f
            };
            Assert.AreEqual(SquadAiState.Advancing, fsm.Evaluate(ctxPinned));

            var ctxFollow = new SquadContext
            {
                ActiveOrder = SquadOrderType.FollowLeader,
                LeaderPosition = new Vec3(50f, 0f, 50f),
                CurrentPosition = new Vec3(0f, 0f, 0f),
                SuppressionLevel = 0.1f
            };
            Assert.AreEqual(SquadAiState.Following, fsm.Evaluate(ctxFollow));

            var ctxCover = new SquadContext
            {
                ActiveOrder = SquadOrderType.HoldPosition,
                HasNearbyCover = true,
                SuppressionLevel = 0.2f
            };
            Assert.AreEqual(SquadAiState.HoldingCover, fsm.Evaluate(ctxCover));
        }

        [Test]
        public void EditMode_BattleFlow_PossessionSameSquadPriority()
        {
            var manager = new PossessionManager();

            var u1 = new RuntimeUnitRecord { UnitId = 1, Faction = FactionId.IJA, SquadId = 1, Position = new Vec3(10f, 0f, 10f), Health = 0f, MaxHealth = 100f };
            var u2 = new RuntimeUnitRecord { UnitId = 2, Faction = FactionId.IJA, SquadId = 1, Position = new Vec3(15f, 0f, 10f), Health = 100f, MaxHealth = 100f };
            var u3 = new RuntimeUnitRecord { UnitId = 3, Faction = FactionId.IJA, SquadId = 2, Position = new Vec3(12f, 0f, 10f), Health = 100f, MaxHealth = 100f };

            manager.RegisterUnit(u1);
            manager.RegisterUnit(u2);
            manager.RegisterUnit(u3);
            manager.MarkDead(1);

            var candidates = manager.GetTakeoverCandidates(FactionId.IJA, preferredSquadId: 1, referencePos: new Vec3(10f, 0f, 10f));
            Assert.GreaterOrEqual(candidates.Count, 2);
            Assert.AreEqual(2, candidates[0].UnitId, "Same-squad unit 2 must be prioritized over unit 3");

            bool possessed = manager.TryPossessUnit(2);
            Assert.IsTrue(possessed);
            Assert.IsTrue(u2.IsPlayerControlled);
        }

        [Test]
        public void EditMode_BattleFlow_ThreeSectorsAndOutcome()
        {
            var director = new BattleDirector(initialIjaTickets: 200, initialUssrTickets: 5);
            Assert.AreEqual(3, director.Sectors.Count);

            bool fordFound = false;
            foreach (var s in director.Sectors)
            {
                if (s.SectorId == "sector_khalkhin_ford") fordFound = true;
            }
            Assert.IsTrue(fordFound);

            foreach (var s in director.Sectors)
            {
                s.Owner = FactionId.IJA;
                s.ControlValue = 1.0f;
            }

            var presence = new Dictionary<string, (int ijaWeight, int ussrWeight)>();
            for (int i = 0; i < 25; i++)
            {
                if (director.CurrentOutcome != BattleOutcome.Ongoing) break;
                director.Tick(1.0f, presence);
            }

            Assert.AreEqual(BattleOutcome.IJAVictory, director.CurrentOutcome);
        }

        [Test]
        public void EditMode_Data_LoadAndValidateHistoricalDatabase()
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "NomonhanData");
            if (!Directory.Exists(dataDir))
            {
                // Fallback for editor tests running from project root
                dataDir = Path.GetFullPath("Assets/StreamingAssets/NomonhanData");
            }

            if (Directory.Exists(dataDir))
            {
                HistoricalDatabase db = HistoricalDatabase.LoadFromDirectory(dataDir);
                Assert.IsNotNull(db);
                var errors = db.Validate();
                Assert.AreEqual(0, errors.Count, "Historical database validation should report 0 errors");
                Assert.IsTrue(db.Weapons.ContainsKey("ija_type38_rifle"));
                Assert.IsTrue(db.Vehicles.ContainsKey("ija_type95_hago"));
                Assert.IsTrue(db.Vehicles.ContainsKey("ussr_bt7_1937"));
                Assert.IsTrue(db.Sectors.ContainsKey("sector_khalkhin_ford"));
            }
            else
            {
                Debug.LogWarning("StreamingAssets/NomonhanData directory not found in EditMode environment: " + dataDir);
            }
        }
    }
}
#endif
