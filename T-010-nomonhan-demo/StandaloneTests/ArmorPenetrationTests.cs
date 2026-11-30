using System;
using Nomonhan.Core;

namespace Nomonhan.Tests.Standalone
{
    public class ArmorPenetrationTests
    {
        [NomonhanTest("Verifies that ArmorPenetrationModel.EvaluateHit auto-ricochets AP rounds at impact angle >= 70 degrees from normal")]
        public void TestApAutoRicochetAt70DegreesOrMore()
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
                BaseDamage = 100f,
                BlastRadiusMeters = 0.5f
            };

            // Exactly 70 degrees
            PenetrationResult res70 = model.EvaluateHit(apShell, 100f, 15f, 70f, VehicleModule.Hull, 0.5f);
            Assert.IsTrue(res70.IsRicochet, "AP round at 70 degrees must auto-ricochet");
            Assert.IsFalse(res70.IsPenetrated, "Auto-ricochet round must not penetrate");
            Assert.AreEqual(0f, res70.DamageDealt, 0.001f, "Ricochet must deal zero damage to module");

            // 75 degrees
            PenetrationResult res75 = model.EvaluateHit(apShell, 100f, 15f, 75f, VehicleModule.Hull, 0.5f);
            Assert.IsTrue(res75.IsRicochet, "AP round at 75 degrees must auto-ricochet");
            Assert.IsFalse(res75.IsPenetrated, "Auto-ricochet round must not penetrate");

            // Under 70 degrees (e.g. 65 degrees), should not auto-ricochet
            PenetrationResult res65 = model.EvaluateHit(apShell, 100f, 15f, 65f, VehicleModule.Hull, 0.5f);
            Assert.IsFalse(res65.IsRicochet, "AP round at 65 degrees should not auto-ricochet");
        }

        [NomonhanTest("Verifies that 60 degree obliquity doubles effective armor thickness (effectiveArmorMm ≈ 2x nominal)")]
        public void TestObliquityDoublesEffectiveArmorAt60Degrees()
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
                BaseDamage = 80f,
                BlastRadiusMeters = 0.5f
            };

            float nominalArmor = 20f; // e.g. 20mm plate
            float impactAngleDeg = 60f; // Cos(60 deg) = 0.5 -> Effective armor = 20 / 0.5 = 40mm

            PenetrationResult res = model.EvaluateHit(apShell, 100f, nominalArmor, impactAngleDeg, VehicleModule.Hull, 0.5f);

            // Effective armor should be approximately 40mm (2x nominal 20mm)
            Assert.AreEqual(40f, res.EffectiveArmorMm, 1.0f, "Effective armor at 60 deg obliquity must be ~2x nominal armor");
        }

        [NomonhanTest("Verifies penetration vs distance falloff: 100m penetrates Ha-Go 12mm / Chi-Ha 25mm, 1000m fails against angled heavy plate")]
        public void TestPenetrationVsDistanceFalloff()
        {
            var model = new ArmorPenetrationModel();
            // Typical 1939 IJA Type 94 37mm gun shell
            var ija37Ap = new ShellSpec
            {
                Id = "shell_ija_37mm_ap",
                ShellType = AmmoShellType.AP,
                CaliberMm = 37f,
                MuzzleVelocityMs = 700f,
                PenAt100mMm = 36f,
                PenAt500mMm = 28f,
                PenAt1000mMm = 20f,
                BaseDamage = 75f,
                BlastRadiusMeters = 0.4f
            };

            // At 100m vs Type 95 Ha-Go side armor (12mm, normal impact)
            PenetrationResult resHaGo = model.EvaluateHit(ija37Ap, 100f, 12f, 0f, VehicleModule.Hull, 0.5f);
            Assert.IsTrue(resHaGo.IsPenetrated, "37mm AP at 100m must penetrate Type 95 Ha-Go 12mm armor");
            Assert.Greater(resHaGo.DamageDealt, 0f, "Penetrated hit must deal damage");

            // At 100m vs Type 97 Chi-Ha front hull (25mm, normal impact)
            PenetrationResult resChiHa = model.EvaluateHit(ija37Ap, 100f, 25f, 0f, VehicleModule.Hull, 0.5f);
            Assert.IsTrue(resChiHa.IsPenetrated, "37mm AP at 100m must penetrate Type 97 Chi-Ha 25mm frontal armor (pen 36mm > 25mm)");
            Assert.Greater(resChiHa.DamageDealt, 0f, "Penetrated hit must deal damage");

            // At 1000m vs heavy angled plate (e.g. 25mm at 50 deg obliquity -> effective ~38.9mm, or 35mm nominal)
            PenetrationResult res1000m = model.EvaluateHit(ija37Ap, 1000f, 30f, 35f, VehicleModule.Hull, 0.5f);
            Assert.IsFalse(res1000m.IsPenetrated, "37mm AP at 1000m (pen 20mm) must fail against angled heavy plate");
        }

        [NomonhanTest("Verifies AmmoRack penetration triggers catastrophic detonation when deterministicRoll01 < 0.35f")]
        public void TestAmmoRackDetonationOnDeterministicRoll()
        {
            var model = new ArmorPenetrationModel();
            var apShell = new ShellSpec
            {
                Id = "shell_ussr_45mm_ap",
                ShellType = AmmoShellType.AP,
                CaliberMm = 45f,
                MuzzleVelocityMs = 760f,
                PenAt100mMm = 50f,
                PenAt500mMm = 40f,
                PenAt1000mMm = 30f,
                BaseDamage = 110f,
                BlastRadiusMeters = 0.5f
            };

            // Penetration into AmmoRack with roll = 0.20f (< 0.35f threshold) -> Detonation
            PenetrationResult resDetonate = model.EvaluateHit(apShell, 100f, 15f, 0f, VehicleModule.AmmoRack, 0.20f);
            Assert.IsTrue(resDetonate.IsPenetrated, "Must penetrate thin ammo rack wall");
            Assert.IsTrue(resDetonate.TriggeredAmmoDetonation, "AmmoRack penetration with roll < 0.35f must trigger ammo rack detonation");
            Assert.AreEqual(VehicleModule.AmmoRack, resDetonate.DamagedModule, "Damaged module should be AmmoRack");

            // Penetration into AmmoRack with roll = 0.50f (>= 0.35f threshold) -> No detonation
            PenetrationResult resNoDetonate = model.EvaluateHit(apShell, 100f, 15f, 0f, VehicleModule.AmmoRack, 0.50f);
            Assert.IsTrue(resNoDetonate.IsPenetrated, "Must penetrate thin ammo rack wall");
            Assert.IsFalse(resNoDetonate.TriggeredAmmoDetonation, "AmmoRack penetration with roll >= 0.35f must not trigger detonation");
        }

        [NomonhanTest("Verifies High Explosive (HE) shells never ricochet even at high angles and deal splash/thin-plate damage")]
        public void TestHeNonRicochetAndSplashDamage()
        {
            var model = new ArmorPenetrationModel();
            var heShell = new ShellSpec
            {
                Id = "shell_ija_75mm_he",
                ShellType = AmmoShellType.HE,
                CaliberMm = 75f,
                MuzzleVelocityMs = 520f,
                PenAt100mMm = 18f,
                PenAt500mMm = 18f,
                PenAt1000mMm = 18f,
                BaseDamage = 250f,
                BlastRadiusMeters = 6.5f
            };

            // Hit at 80 degrees (extreme angle where AP would ricochet 100%)
            PenetrationResult resHe = model.EvaluateHit(heShell, 100f, 10f, 80f, VehicleModule.Hull, 0.5f);
            Assert.IsFalse(resHe.IsRicochet, "HE shells must never ricochet regardless of impact angle");
            Assert.Greater(resHe.DamageDealt, 0f, "HE blast/splash must inflict damage upon contact");
        }
    }
}
