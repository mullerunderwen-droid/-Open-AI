using System;

namespace Nomonhan.Core
{
    public struct ShellSpec
    {
        public string Id;
        public AmmoShellType ShellType;
        public float CaliberMm;
        public float MuzzleVelocityMs;
        public float PenAt100mMm;
        public float PenAt500mMm;
        public float PenAt1000mMm;
        public float BaseDamage;
        public float BlastRadiusMeters;
    }

    public struct PenetrationResult
    {
        public bool IsRicochet;
        public bool IsPenetrated;
        public float EffectiveArmorMm;
        public float PenetrationPowerMm;
        public float DamageDealt;
        public VehicleModule DamagedModule;
        public bool TriggeredAmmoDetonation;
    }

    public interface IArmorPenetrationModel
    {
        PenetrationResult EvaluateHit(
            ShellSpec shell,
            float distanceMeters,
            float nominalArmorMm,
            float impactAngleDegFromNormal,
            VehicleModule hitModule,
            float deterministicRoll01 = 0.5f);
    }

    public sealed class ArmorPenetrationModel : IArmorPenetrationModel
    {
        public const float ApAutoRicochetAngleDeg = 70.0f;
        public const float MinCosineClamp = 0.15f;
        public const float AmmoDetonationRollThreshold = 0.35f;

        public PenetrationResult EvaluateHit(
            ShellSpec shell,
            float distanceMeters,
            float nominalArmorMm,
            float impactAngleDegFromNormal,
            VehicleModule hitModule,
            float deterministicRoll01 = 0.5f)
        {
            float clampedNominalArmor = nominalArmorMm > 0f ? nominalArmorMm : 0f;
            float absAngleDeg = Math.Abs(impactAngleDegFromNormal);
            if (absAngleDeg > 89.9f)
            {
                absAngleDeg = 89.9f;
            }

            float rad = absAngleDeg * ((float)Math.PI / 180f);
            float cosFactor = Math.Max(MinCosineClamp, (float)Math.Cos(rad));
            float effectiveArmorMm = clampedNominalArmor / cosFactor;

            float baseDamage = shell.BaseDamage > 0f
                ? shell.BaseDamage
                : Math.Max(15f, shell.CaliberMm * 2.5f);

            bool isExplosiveShell =
                shell.ShellType == AmmoShellType.HE ||
                shell.ShellType == AmmoShellType.MortarHE ||
                shell.ShellType == AmmoShellType.AerialBomb;

            if (isExplosiveShell)
            {
                return EvaluateExplosiveHit(
                    shell,
                    clampedNominalArmor,
                    effectiveArmorMm,
                    baseDamage,
                    hitModule,
                    deterministicRoll01);
            }

            float penPowerMm = InterpolateKineticPenetrationMm(shell, distanceMeters);

            if (absAngleDeg >= ApAutoRicochetAngleDeg)
            {
                return new PenetrationResult
                {
                    IsRicochet = true,
                    IsPenetrated = false,
                    EffectiveArmorMm = effectiveArmorMm,
                    PenetrationPowerMm = penPowerMm,
                    DamageDealt = 0f,
                    DamagedModule = VehicleModule.None,
                    TriggeredAmmoDetonation = false
                };
            }

            bool penetrated = penPowerMm >= effectiveArmorMm;
            if (!penetrated)
            {
                return new PenetrationResult
                {
                    IsRicochet = false,
                    IsPenetrated = false,
                    EffectiveArmorMm = effectiveArmorMm,
                    PenetrationPowerMm = penPowerMm,
                    DamageDealt = 0f,
                    DamagedModule = VehicleModule.None,
                    TriggeredAmmoDetonation = false
                };
            }

            bool ammoDetonation =
                hitModule == VehicleModule.AmmoRack &&
                deterministicRoll01 < AmmoDetonationRollThreshold;

            float damageDealt = ammoDetonation
                ? Math.Max(baseDamage * 4.0f, 9999f)
                : baseDamage;

            return new PenetrationResult
            {
                IsRicochet = false,
                IsPenetrated = true,
                EffectiveArmorMm = effectiveArmorMm,
                PenetrationPowerMm = penPowerMm,
                DamageDealt = damageDealt,
                DamagedModule = hitModule,
                TriggeredAmmoDetonation = ammoDetonation
            };
        }

        public static float InterpolateKineticPenetrationMm(ShellSpec shell, float distanceMeters)
        {
            float d = distanceMeters < 0f ? 0f : distanceMeters;
            float p100 = Math.Max(0f, shell.PenAt100mMm);
            float p500 = shell.PenAt500mMm > 0f ? shell.PenAt500mMm : p100 * 0.80f;
            float p1000 = shell.PenAt1000mMm > 0f ? shell.PenAt1000mMm : p500 * 0.72f;

            if (d <= 100f)
            {
                float t = d / 100f;
                float p0 = p100 * 1.05f;
                return Lerp(p0, p100, t);
            }

            if (d <= 500f)
            {
                float t = (d - 100f) / 400f;
                return Lerp(p100, p500, t);
            }

            if (d <= 1000f)
            {
                float t = (d - 500f) / 500f;
                return Lerp(p500, p1000, t);
            }

            float extraMeters = d - 1000f;
            float falloff = 1f / (1f + extraMeters / 900f);
            return p1000 * falloff;
        }

        private static PenetrationResult EvaluateExplosiveHit(
            ShellSpec shell,
            float nominalArmorMm,
            float effectiveArmorMm,
            float baseDamage,
            VehicleModule hitModule,
            float deterministicRoll01)
        {
            float hePenMm = shell.PenAt100mMm > 0f
                ? shell.PenAt100mMm
                : Math.Max(4f, shell.CaliberMm * 0.12f + shell.BlastRadiusMeters * 1.1f);

            // Explosive shells never ricochet; thin plates breach directly while thicker armor takes concussive/splash damage
            bool thinPlateBreach = nominalArmorMm <= hePenMm || effectiveArmorMm <= hePenMm;
            if (thinPlateBreach)
            {
                bool ammoDetonation =
                    hitModule == VehicleModule.AmmoRack &&
                    deterministicRoll01 < AmmoDetonationRollThreshold;

                return new PenetrationResult
                {
                    IsRicochet = false,
                    IsPenetrated = true,
                    EffectiveArmorMm = effectiveArmorMm,
                    PenetrationPowerMm = hePenMm,
                    DamageDealt = ammoDetonation ? Math.Max(baseDamage * 4.0f, 9999f) : baseDamage,
                    DamagedModule = hitModule,
                    TriggeredAmmoDetonation = ammoDetonation
                };
            }

            float armorResistance = Math.Max(15f, shell.CaliberMm * 1.2f + shell.BlastRadiusMeters * 3.0f + 15f);
            float splashRatio = Math.Max(0.12f, 1f - (nominalArmorMm / (nominalArmorMm + armorResistance)));
            float splashDamage = Math.Max(1.0f, baseDamage * 0.35f * splashRatio);

            VehicleModule splashDamagedModule =
                (hitModule == VehicleModule.LeftTrackOrWheel || hitModule == VehicleModule.RightTrackOrWheel)
                    ? hitModule
                    : VehicleModule.None;

            return new PenetrationResult
            {
                IsRicochet = false,
                IsPenetrated = false,
                EffectiveArmorMm = effectiveArmorMm,
                PenetrationPowerMm = hePenMm,
                DamageDealt = splashDamage,
                DamagedModule = splashDamagedModule,
                TriggeredAmmoDetonation = false
            };
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }
    }
}
