using System;
using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Data;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class VehicleDamageController : MonoBehaviour
    {
        private static readonly List<VehicleDamageController> _activeVehicles = new List<VehicleDamageController>(32);
        public static IReadOnlyList<VehicleDamageController> ActiveVehicles => _activeVehicles;

        private Transform _turretPivot;
        private float _armorFrontMm = 15f;
        private float _armorSideMm = 12f;
        private float _armorRearMm = 10f;
        private float _armorTopMm = 6f;
        private float _armorTurretFrontMm = 15f;
        private float _armorTurretSideMm = 12f;
        private float _armorGunShieldMm = 10f;
        private bool _isArtilleryShieldOnly;

        public string DisplayName { get; private set; } = "Armored Vehicle";
        public FactionId Faction { get; private set; }
        public float Health { get; private set; } = 250f;
        public float MaxHealth { get; private set; } = 250f;
        public bool IsAlive => Health > 0f;

        public bool IsEngineDestroyed { get; private set; }
        public bool IsLeftMobilityDestroyed { get; private set; }
        public bool IsRightMobilityDestroyed { get; private set; }
        public bool IsMobilityDestroyed => IsLeftMobilityDestroyed || IsRightMobilityDestroyed;
        public bool IsTurretJammed { get; private set; }
        public bool WasAmmoDetonated { get; private set; }

        public event Action<FactionId, bool> OnVehicleDestroyed;

        public void ConfigureForVehicle(VehicleDefinition def, FactionId faction, Transform turretPivot, float maxHealth = 260f)
        {
            Faction = faction;
            _turretPivot = turretPivot;
            _isArtilleryShieldOnly = false;
            DisplayName = def != null ? def.Name : "Armored Vehicle";

            if (def != null)
            {
                _armorFrontMm = def.ArmorFrontMm;
                _armorSideMm = def.ArmorSideMm;
                _armorRearMm = def.ArmorRearMm;
                _armorTopMm = def.ArmorTopMm;
                _armorTurretFrontMm = def.ArmorTurretFrontMm;
                _armorTurretSideMm = def.ArmorTurretSideMm;
            }

            MaxHealth = maxHealth;
            Health = maxHealth;
            ResetModuleStates();
            RegisterActive();
        }

        public void ConfigureForArtillery(ArtilleryDefinition def, FactionId faction, Transform gunPivot, float maxHealth = 140f)
        {
            Faction = faction;
            _turretPivot = gunPivot;
            _isArtilleryShieldOnly = true;
            DisplayName = def != null ? def.Name : "Field Gun";
            _armorGunShieldMm = 8f;
            _armorFrontMm = 8f;
            _armorSideMm = 3f;
            _armorRearMm = 2f;
            _armorTopMm = 2f;

            MaxHealth = maxHealth;
            Health = maxHealth;
            ResetModuleStates();
            RegisterActive();
        }

        private void ResetModuleStates()
        {
            IsEngineDestroyed = false;
            IsLeftMobilityDestroyed = false;
            IsRightMobilityDestroyed = false;
            IsTurretJammed = false;
            WasAmmoDetonated = false;
        }

        private void RegisterActive()
        {
            if (!_activeVehicles.Contains(this))
            {
                _activeVehicles.Add(this);
            }
        }

        private void OnDisable()
        {
            _activeVehicles.Remove(this);
        }

        private void OnDestroy()
        {
            _activeVehicles.Remove(this);
        }

        public PenetrationResult EvaluateAndApplyShellHit(
            IArmorPenetrationModel armorModel,
            ShellSpec shell,
            Vector3 worldImpactPoint,
            Vector3 incomingDirNormalized,
            Vector3 colliderSurfaceNormal,
            float distanceMeters,
            FactionId attackerFaction,
            float deterministicRoll01,
            out ArmorFace hitFace)
        {
            VehicleModule candidateModule;
            Vector3 idealFaceOutwardNormal;
            ClassifyHitLocation(worldImpactPoint, incomingDirNormalized, out hitFace, out candidateModule, out idealFaceOutwardNormal);

            float nominalArmor = GetNominalArmorThicknessMm(hitFace);
            Vector3 normalForObliquity = colliderSurfaceNormal.sqrMagnitude > 0.01f
                ? Vector3.Lerp(idealFaceOutwardNormal, colliderSurfaceNormal.normalized, 0.5f).normalized
                : idealFaceOutwardNormal;

            float impactAngleDeg = Vector3.Angle(-incomingDirNormalized.normalized, normalForObliquity);
            impactAngleDeg = Mathf.Clamp(impactAngleDeg, 0f, 88f);

            PenetrationResult result = armorModel.EvaluateHit(
                shell,
                distanceMeters,
                nominalArmor,
                impactAngleDeg,
                candidateModule,
                deterministicRoll01);

            if (attackerFaction != Faction && IsAlive && result.DamageDealt > 0f)
            {
                ApplyModuleEffect(result.DamagedModule);
                if (result.TriggeredAmmoDetonation)
                {
                    WasAmmoDetonated = true;
                    Health = 0f;
                    NotifyDestroyed(attackerFaction, true);
                }
                else
                {
                    Health = Mathf.Max(0f, Health - result.DamageDealt);
                    if (Health <= 0f)
                    {
                        NotifyDestroyed(attackerFaction, false);
                    }
                }
            }

            return result;
        }

        public void ApplySplashBlastDamage(ShellSpec shell, float distanceMeters, float falloff01, FactionId attackerFaction)
        {
            if (!IsAlive || attackerFaction == Faction || falloff01 <= 0f)
            {
                return;
            }

            float thinArmor = Mathf.Min(_armorSideMm, _armorTopMm);
            float armorMitigation = Mathf.Clamp(18f / Mathf.Max(6f, thinArmor + 8f), 0.18f, 1.0f);
            float dmg = shell.BaseDamage * 0.42f * falloff01 * armorMitigation;

            if (falloff01 > 0.55f && shell.CaliberMm >= 70f)
            {
                IsLeftMobilityDestroyed = true;
            }

            ApplyRawDamage(dmg, attackerFaction);
        }

        public void ApplyRawDamage(float damage, FactionId attackerFaction)
        {
            if (!IsAlive || damage <= 0f)
            {
                return;
            }

            Health = Mathf.Max(0f, Health - damage);
            if (Health <= 0f)
            {
                NotifyDestroyed(attackerFaction, false);
            }
        }

        public float GetNominalArmorThicknessMm(ArmorFace face)
        {
            switch (face)
            {
                case ArmorFace.Front:
                    return _armorFrontMm;
                case ArmorFace.Side:
                    return _armorSideMm;
                case ArmorFace.Rear:
                    return _armorRearMm;
                case ArmorFace.Top:
                    return _armorTopMm;
                case ArmorFace.TurretFront:
                    return _armorTurretFrontMm;
                case ArmorFace.TurretSide:
                    return _armorTurretSideMm;
                case ArmorFace.GunShield:
                    return _armorGunShieldMm;
                default:
                    return _armorFrontMm;
            }
        }

        public void ClassifyHitLocation(
            Vector3 worldImpactPoint,
            Vector3 incomingDirNormalized,
            out ArmorFace face,
            out VehicleModule module,
            out Vector3 outwardNormal)
        {
            Vector3 localPt = transform.InverseTransformPoint(worldImpactPoint);
            Vector3 approachFromWorld = -incomingDirNormalized.normalized;

            if (_isArtilleryShieldOnly)
            {
                float forwardDot = Vector3.Dot(transform.forward, approachFromWorld);
                face = forwardDot >= 0.25f ? ArmorFace.GunShield : ArmorFace.Side;
                module = VehicleModule.CrewCompartment;
                outwardNormal = forwardDot >= 0.25f ? transform.forward : approachFromWorld;
                return;
            }

            // Steep plunging fire (aerial bombs / indirect mortar / high-angle artillery) hits roof plate
            if (approachFromWorld.y > 0.72f && localPt.y > 0.95f)
            {
                face = ArmorFace.Top;
                module = localPt.z < -0.45f ? VehicleModule.Engine : VehicleModule.AmmoRack;
                outwardNormal = transform.up;
                return;
            }

            // Hits on turret elevation band
            if (localPt.y >= 1.28f && !_isArtilleryShieldOnly)
            {
                Transform refTurret = _turretPivot != null ? _turretPivot : transform;
                float turretFrontDot = Vector3.Dot(refTurret.forward, approachFromWorld);
                if (turretFrontDot >= 0.45f)
                {
                    face = ArmorFace.TurretFront;
                    outwardNormal = refTurret.forward;
                }
                else
                {
                    face = ArmorFace.TurretSide;
                    outwardNormal = Vector3.Dot(refTurret.right, approachFromWorld) >= 0f
                        ? refTurret.right
                        : -refTurret.right;
                }

                module = localPt.y < 1.42f ? VehicleModule.TurretRing : VehicleModule.CrewCompartment;
                return;
            }

            // Hull classification by approach azimuth
            float hullForwardDot = Vector3.Dot(transform.forward, approachFromWorld);
            float hullRightDot = Vector3.Dot(transform.right, approachFromWorld);

            if (hullForwardDot >= 0.55f)
            {
                face = ArmorFace.Front;
                outwardNormal = transform.forward;
            }
            else if (hullForwardDot <= -0.55f)
            {
                face = ArmorFace.Rear;
                outwardNormal = -transform.forward;
            }
            else
            {
                face = ArmorFace.Side;
                outwardNormal = hullRightDot >= 0f ? transform.right : -transform.right;
            }

            // Internal module mapping in hull space
            if (localPt.y < 0.68f && Mathf.Abs(localPt.x) > 0.72f)
            {
                module = localPt.x < 0f ? VehicleModule.LeftTrackOrWheel : VehicleModule.RightTrackOrWheel;
            }
            else if (localPt.z < -0.70f)
            {
                module = VehicleModule.Engine;
            }
            else if (Mathf.Abs(localPt.z) <= 0.55f && localPt.y >= 0.65f && localPt.y <= 1.18f)
            {
                module = VehicleModule.AmmoRack;
            }
            else if (localPt.z > 0.55f)
            {
                module = VehicleModule.CrewCompartment;
            }
            else
            {
                module = VehicleModule.Hull;
            }
        }

        private void ApplyModuleEffect(VehicleModule damagedModule)
        {
            switch (damagedModule)
            {
                case VehicleModule.Engine:
                    IsEngineDestroyed = true;
                    break;
                case VehicleModule.LeftTrackOrWheel:
                    IsLeftMobilityDestroyed = true;
                    break;
                case VehicleModule.RightTrackOrWheel:
                    IsRightMobilityDestroyed = true;
                    break;
                case VehicleModule.TurretRing:
                    IsTurretJammed = true;
                    break;
            }
        }

        private void NotifyDestroyed(FactionId attackerFaction, bool ammoDetonated)
        {
            _activeVehicles.Remove(this);
            OnVehicleDestroyed?.Invoke(attackerFaction, ammoDetonated);
        }
    }
}
