using System;
using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Data;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class BallisticProjectileManager : MonoBehaviour
    {
        private sealed class ActiveProjectile
        {
            public int ProjectileId;
            public FactionId AttackerFaction;
            public int SourceUnitId;
            public Vector3 OriginPosition;
            public ProjectileState CoreState;
            public ShellSpec Spec;
            public HashSet<int> SuppressedSoldierIds = new HashSet<int>();
            public Transform VisualTransform;
        }

        private readonly IBallisticsSolver _solver = new BallisticsSolver();
        private readonly IArmorPenetrationModel _armorModel = new ArmorPenetrationModel();
        private readonly List<ActiveProjectile> _active = new List<ActiveProjectile>(256);
        private readonly Stack<Transform> _tracerPool = new Stack<Transform>(128);
        private sealed class FadingTracer { public Transform Visual; public float TimeLeft; }
        private readonly List<FadingTracer> _fading = new List<FadingTracer>();
        public int VisibleTracerCount => _active.Count + _fading.Count;
        private int _nextProjectileId = 1;
        private uint _deterministicSeed = 0x19390820u;

        public Func<Vector3, float> TerrainHeightSampler { get; set; }
        public bool SpawnVisualTracers { get; set; } = true;
        public int ActiveProjectileCount => _active.Count;

        public event Action<Vector3, AmmoShellType, bool, bool> OnProjectileImpact;
        public event Action<int, string, bool, bool> OnArmorHitFeedback;
        public event Action<int, Vector3, bool, bool, string> OnHitConfirmed;

        public void ClearAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                RecycleTracer(_active[i].VisualTransform);
            }
            _active.Clear();
            foreach (var fading in _fading) RecycleTracer(fading.Visual);
            _fading.Clear();
        }

        public void SpawnWeaponBullet(
            WeaponDefinition weapon,
            Vector3 muzzleWorldPos,
            Vector3 directionNormalized,
            FactionId attackerFaction,
            int sourceUnitId,
            float baseDamageOverride = 0f)
        {
            float caliber = weapon != null && weapon.CaliberMm > 0f ? weapon.CaliberMm : 7.62f;
            float speed = weapon != null && weapon.MuzzleVelocityMs > 0f ? weapon.MuzzleVelocityMs : 750f;
            bool isSmg = weapon != null && string.Equals(weapon.Category, "SMG", StringComparison.OrdinalIgnoreCase);
            float damage = baseDamageOverride > 0f
                ? baseDamageOverride
                : (isSmg ? 17f : (caliber >= 7.5f ? 44f : 38f));

            ShellSpec bulletSpec = new ShellSpec
            {
                Id = weapon != null ? weapon.Id : "bullet_generic",
                ShellType = AmmoShellType.Bullet,
                CaliberMm = caliber,
                MuzzleVelocityMs = speed,
                PenAt100mMm = isSmg ? 2f : (caliber >= 7.5f ? 8f : 6f),
                PenAt500mMm = isSmg ? 1f : 4f,
                PenAt1000mMm = isSmg ? 0.5f : 2f,
                BaseDamage = damage,
                BlastRadiusMeters = 0f
            };

            SpawnOrdnance(
                bulletSpec,
                muzzleWorldPos,
                directionNormalized.normalized * speed,
                attackerFaction,
                sourceUnitId,
                isSmg ? 0.0042f : 0.0012f);
        }

        public void SpawnShell(
            ShellDefinition shellDef,
            Vector3 muzzleWorldPos,
            Vector3 directionNormalized,
            FactionId attackerFaction,
            int sourceUnitId,
            float speedOverrideMs = 0f)
        {
            ShellSpec spec = ConvertShellDef(shellDef);
            float speed = speedOverrideMs > 0f
                ? speedOverrideMs
                : (spec.MuzzleVelocityMs > 0f ? spec.MuzzleVelocityMs : 650f);
            float drag = spec.ShellType == AmmoShellType.MortarHE ? 0.0022f : 0.0006f;

            SpawnOrdnance(
                spec,
                muzzleWorldPos,
                directionNormalized.normalized * speed,
                attackerFaction,
                sourceUnitId,
                drag);
        }

        public void SpawnAerialBomb(
            ShellDefinition bombDef,
            Vector3 dropWorldPos,
            Vector3 inheritedAircraftVelocity,
            FactionId attackerFaction,
            int sourceUnitId)
        {
            ShellSpec spec = ConvertShellDef(bombDef);
            spec.ShellType = AmmoShellType.AerialBomb;
            if (spec.BlastRadiusMeters <= 0f)
            {
                spec.BlastRadiusMeters = 14f;
            }
            if (spec.BaseDamage <= 0f)
            {
                spec.BaseDamage = 500f;
            }

            SpawnOrdnance(
                spec,
                dropWorldPos,
                inheritedAircraftVelocity + Vector3.down * 2.5f,
                attackerFaction,
                sourceUnitId,
                0.0008f);
        }

        public void SpawnOrdnance(
            ShellSpec spec,
            Vector3 originPos,
            Vector3 initialVelocity,
            FactionId attackerFaction,
            int sourceUnitId,
            float dragCoefficient = 0.001f)
        {
            ActiveProjectile proj = new ActiveProjectile
            {
                ProjectileId = _nextProjectileId++,
                AttackerFaction = attackerFaction,
                SourceUnitId = sourceUnitId,
                OriginPosition = originPos,
                Spec = spec,
                CoreState = new ProjectileState(
                    GameplayHierarchyUtil.ToCoreVec3(originPos),
                    GameplayHierarchyUtil.ToCoreVec3(initialVelocity),
                    dragCoefficient,
                    9.81f,
                    spec.CaliberMm > 0f ? spec.CaliberMm : 7.62f,
                    0f,
                    true)
            };

            // Prevent shooting through walls when muzzle is pressed inside a static building/bunker collider
            Collider muzzleWall;
            if (CombatAim.IsInsideStaticWall(originPos, 0.09f, out muzzleWall))
            {
                if (spec.BlastRadiusMeters > 0.5f && NomonhanAudioManager.Instance != null)
                {
                    NomonhanAudioManager.Instance.PlayProjectileImpact3D(originPos, spec.ShellType, spec.BlastRadiusMeters);
                }
                return;
            }

            if (SpawnVisualTracers)
            {
                proj.VisualTransform = RentTracer(spec.ShellType, originPos, initialVelocity);
            }

            _active.Add(proj);
        }

        public void StepSimulation(float dt)
        {
            for (int f = _fading.Count - 1; f >= 0; f--)
            {
                _fading[f].TimeLeft -= dt;
                if (_fading[f].TimeLeft <= 0f) { RecycleTracer(_fading[f].Visual); _fading.RemoveAt(f); }
            }
            if (dt <= 0f || _active.Count == 0)
            {
                return;
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveProjectile proj = _active[i];
                BallisticStepResult step = _solver.Step(proj.CoreState, dt);
                Vector3 prevPos = GameplayHierarchyUtil.ToUnityVector3(step.PreviousPosition);
                Vector3 nextPos = GameplayHierarchyUtil.ToUnityVector3(step.NewPosition);

                ApplyNearMissSuppressionAlongSegment(proj, prevPos, nextPos);

                bool impacted = false;
                Vector3 impactPoint = nextPos;
                Vector3 impactNormal = Vector3.up;
                Collider hitCollider = null;

                RaycastHit rayHit;
                Vector3 segDelta = nextPos - prevPos;
                float segDist = segDelta.magnitude;
                if (segDist > 1e-5f && CombatAim.Cast(prevPos, segDelta / segDist, segDist, proj.SourceUnitId, out rayHit))
                {
                    if (rayHit.collider != null && !IsSelfHit(rayHit.collider.transform, proj.SourceUnitId))
                    {
                        impacted = true;
                        impactPoint = rayHit.point;
                        impactNormal = rayHit.normal.sqrMagnitude > 0.001f ? rayHit.normal.normalized : Vector3.up;
                        hitCollider = rayHit.collider;
                    }
                }

                if (!impacted)
                {
                    Collider wallOverlap;
                    if (CombatAim.IsInsideStaticWall(nextPos, 0.05f, out wallOverlap))
                    {
                        impacted = true;
                        impactPoint = nextPos;
                        impactNormal = segDist > 1e-4f ? -(segDelta / segDist) : Vector3.up;
                        hitCollider = wallOverlap;
                    }
                }

                if (!impacted && TerrainHeightSampler != null)
                {
                    float groundY = TerrainHeightSampler(nextPos);
                    if (nextPos.y <= groundY)
                    {
                        impacted = true;
                        impactPoint = new Vector3(nextPos.x, groundY, nextPos.z);
                        impactNormal = Vector3.up;
                    }
                }

                if (impacted)
                {
                    ResolveImpact(proj, prevPos, impactPoint, impactNormal, hitCollider);
                    DrawTracerSegment(proj, prevPos, impactPoint);
                    if (proj.VisualTransform != null) _fading.Add(new FadingTracer { Visual = proj.VisualTransform, TimeLeft = 0.085f });
                    _active.RemoveAt(i);
                    continue;
                }

                proj.CoreState = step.NextState;
                if (!proj.CoreState.IsActive)
                {
                    RecycleTracer(proj.VisualTransform);
                    _active.RemoveAt(i);
                    continue;
                }

                DrawTracerSegment(proj, prevPos, nextPos);
            }
        }

        private static void DrawTracerSegment(ActiveProjectile proj, Vector3 from, Vector3 to)
        {
            if (proj.VisualTransform == null) return;
            Vector3 delta = to - from;
            float length = Mathf.Min(12f, delta.magnitude);
            float width = proj.Spec.ShellType == AmmoShellType.Bullet ? 0.055f : 0.10f;
            proj.VisualTransform.position = to - delta.normalized * length * 0.5f;
            if (delta.sqrMagnitude > 0.001f) proj.VisualTransform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            proj.VisualTransform.localScale = new Vector3(width, width, Mathf.Max(0.2f, length));
        }

        private void Update()
        {
            StepSimulation(Time.deltaTime);
        }

        private void ApplyNearMissSuppressionAlongSegment(ActiveProjectile proj, Vector3 segA, Vector3 segB)
        {
            IReadOnlyList<SoldierController> soldiers = SoldierController.ActiveSoldiers;
            if (soldiers.Count == 0)
            {
                return;
            }

            Vector3 ab = segB - segA;
            float abLenSq = ab.sqrMagnitude;

            for (int i = 0; i < soldiers.Count; i++)
            {
                SoldierController s = soldiers[i];
                if (s == null || !s.IsAlive || s.RuntimeUnitId == proj.SourceUnitId)
                {
                    continue;
                }
                if (s.Faction == proj.AttackerFaction)
                {
                    continue;
                }
                if (proj.SuppressedSoldierIds.Contains(s.RuntimeUnitId))
                {
                    continue;
                }

                Vector3 chestPos = s.EntityTransform.position + Vector3.up * 1.0f;
                float t = abLenSq > 1e-6f ? Mathf.Clamp01(Vector3.Dot(chestPos - segA, ab) / abLenSq) : 0f;
                Vector3 closest = segA + ab * t;
                float missDist = Vector3.Distance(chestPos, closest);

                if (proj.Spec.BlastRadiusMeters > 1f && missDist < 28f) s.NotifyBlastThreat(closest);
                if (missDist < BallisticsSolver.MaxSuppressionRadiusMeters)
                {
                    float delta = _solver.ComputeSuppressionDelta(missDist, proj.Spec.CaliberMm, s.IsInCover);
                    if (delta > 0f)
                    {
                        s.ApplySuppression(delta);
                        proj.SuppressedSoldierIds.Add(s.RuntimeUnitId);
                    }
                }
            }
        }

        private void ResolveImpact(
            ActiveProjectile proj,
            Vector3 prevPos,
            Vector3 impactPoint,
            Vector3 impactNormal,
            Collider hitCollider)
        {
            var battle = NomonhanBattleManager.Instance;
            var directVictim = hitCollider != null ? CombatAim.Owner(hitCollider.transform) : null;
            if (battle != null && directVictim != null) battle.RecordDamageSource(directVictim.RuntimeUnitId, proj.SourceUnitId);
            bool penetrated = false;
            bool ricocheted = false;
            Vector3 incomingDir = (impactPoint - prevPos);
            if (incomingDir.sqrMagnitude < 1e-6f)
            {
                incomingDir = GameplayHierarchyUtil.ToUnityVector3(proj.CoreState.Velocity);
            }
            incomingDir = incomingDir.sqrMagnitude > 1e-6f ? incomingDir.normalized : Vector3.forward;

            if (hitCollider != null)
            {
                VehicleDamageController vehicleDamage = GameplayHierarchyUtil.FindComponentInAncestors<VehicleDamageController>(hitCollider.transform);
                if (vehicleDamage != null && vehicleDamage.IsAlive)
                {
                    float distanceMeters = Vector3.Distance(proj.OriginPosition, impactPoint);
                    float roll01 = NextDeterministicRoll01();
                    PenetrationResult penResult = vehicleDamage.EvaluateAndApplyShellHit(
                        _armorModel,
                        proj.Spec,
                        impactPoint,
                        incomingDir,
                        impactNormal,
                        distanceMeters,
                        proj.AttackerFaction,
                        roll01,
                        out ArmorFace hitFace);

                    penetrated = penResult.IsPenetrated;
                    ricocheted = penResult.IsRicochet;
                    bool vehKilled = !vehicleDamage.IsAlive;
                    if (penetrated || vehKilled)
                    {
                        OnHitConfirmed?.Invoke(proj.SourceUnitId, impactPoint, vehKilled, true, vehicleDamage.DisplayName);
                    }

                    if (proj.Spec.ShellType != AmmoShellType.Bullet)
                    {
                        string feedback = BuildArmorFeedbackText(vehicleDamage.DisplayName, hitFace, penResult);
                        OnArmorHitFeedback?.Invoke(proj.SourceUnitId, feedback, penetrated, ricocheted);
                    }
                }
                else
                {
                    SoldierController soldier = GameplayHierarchyUtil.FindComponentInAncestors<SoldierController>(hitCollider.transform);
                    if (soldier != null && soldier.IsAlive && soldier.Faction != proj.AttackerFaction)
                    {
                        float dmg = proj.Spec.BaseDamage;
                        if (proj.Spec.Id != null && proj.Spec.Id.Contains("smg"))
                        {
                            float dist = Vector3.Distance(proj.OriginPosition, impactPoint);
                            float falloff = dist <= 35f ? 1f : (dist >= 120f ? 0.28f : Mathf.Lerp(1f, 0.28f, (dist - 35f) / 85f));
                            dmg *= falloff;
                        }
                        soldier.ApplyDirectDamage(dmg, impactPoint, proj.AttackerFaction);
                        penetrated = true;
                        OnHitConfirmed?.Invoke(proj.SourceUnitId, impactPoint, !soldier.IsAlive, false, soldier.DisplayName);
                    }
                    else
                    {
                        IPossessableEntity genericEntity = FindPossessableInAncestors(hitCollider.transform);
                        if (genericEntity != null && genericEntity.IsAlive && genericEntity.Faction != proj.AttackerFaction)
                        {
                            genericEntity.ApplyDirectDamage(proj.Spec.BaseDamage, impactPoint, proj.AttackerFaction);
                            penetrated = true;
                            OnHitConfirmed?.Invoke(proj.SourceUnitId, impactPoint, !genericEntity.IsAlive, true, genericEntity.DisplayName);
                        }
                    }
                }
            }

            if (proj.Spec.BlastRadiusMeters > 0.5f &&
                (proj.Spec.ShellType == AmmoShellType.HE ||
                 proj.Spec.ShellType == AmmoShellType.MortarHE ||
                 proj.Spec.ShellType == AmmoShellType.AerialBomb))
            {
                ApplyExplosiveSplashDamage(proj, impactPoint);
            }

            if (NomonhanAudioManager.Instance != null) NomonhanAudioManager.Instance.PlayProjectileImpact3D(impactPoint, proj.Spec.ShellType, proj.Spec.BlastRadiusMeters);
            OnProjectileImpact?.Invoke(impactPoint, proj.Spec.ShellType, penetrated, ricocheted);
        }

        private void ApplyExplosiveSplashDamage(ActiveProjectile proj, Vector3 center)
        {
            float radius = proj.Spec.BlastRadiusMeters;
            float baseDamage = proj.Spec.BaseDamage > 0f ? proj.Spec.BaseDamage : 100f;

            IReadOnlyList<SoldierController> soldiers = SoldierController.ActiveSoldiers;
            for (int i = soldiers.Count - 1; i >= 0; i--)
            {
                if (i >= soldiers.Count) continue;
                SoldierController s = soldiers[i];
                if (s == null || !s.IsAlive) continue;

                float dist = Vector3.Distance(center, s.EntityTransform.position);
                if (dist <= radius * 1.6f)
                {
                    float sup = _solver.ComputeSuppressionDelta(
                        Mathf.Min(7.5f, dist * 0.5f),
                        proj.Spec.CaliberMm,
                        s.IsInCover);
                    s.ApplySuppression(sup);
                }

                if (dist <= radius)
                {
                    float falloff = 1f - (dist / radius);
                    float coverFactor = s.IsInCover ? 0.55f : 1.0f;
                    float dmg = baseDamage * falloff * coverFactor;
                    if (dmg > 1f)
                    {
                        bool enemyTarget = s.Faction != proj.AttackerFaction;
                        if (NomonhanBattleManager.Instance != null) NomonhanBattleManager.Instance.RecordDamageSource(s.RuntimeUnitId, proj.SourceUnitId);
                        s.ApplyDirectDamage(dmg, center, proj.AttackerFaction);
                        if (enemyTarget)
                        {
                            OnHitConfirmed?.Invoke(proj.SourceUnitId, s.EntityTransform.position + Vector3.up, !s.IsAlive, false, s.DisplayName);
                        }
                    }
                }
            }

            IReadOnlyList<VehicleDamageController> vehicles = VehicleDamageController.ActiveVehicles;
            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                if (i >= vehicles.Count) continue;
                VehicleDamageController v = vehicles[i];
                if (v == null || !v.IsAlive) continue;

                float dist = Vector3.Distance(center, v.transform.position);
                if (dist <= radius && dist > 1.2f)
                {
                    float falloff = 1f - (dist / radius);
                    var owner = CombatAim.Owner(v.transform);
                    if (owner != null && NomonhanBattleManager.Instance != null) NomonhanBattleManager.Instance.RecordDamageSource(owner.RuntimeUnitId, proj.SourceUnitId);
                    v.ApplySplashBlastDamage(proj.Spec, dist, falloff, proj.AttackerFaction);
                }
            }

            if (NomonhanBattleManager.Instance != null)
            {
                List<IPossessableEntity> all = NomonhanBattleManager.Instance.GetAllEntities();
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    if (i >= all.Count) continue;
                    IPossessableEntity ent = all[i];
                    if (ent == null || !ent.IsAlive || ent.EntityTransform == null) continue;
                    if (ent.Category != UnitCategory.FieldArtillery && ent.Category != UnitCategory.Aircraft) continue;

                    float dist = Vector3.Distance(center, ent.EntityTransform.position);
                    if (dist <= radius)
                    {
                        float falloff = 1f - (dist / radius);
                        NomonhanBattleManager.Instance.RecordDamageSource(ent.RuntimeUnitId, proj.SourceUnitId);
                        ent.ApplyDirectDamage(baseDamage * 0.65f * falloff, center, proj.AttackerFaction);
                    }
                }
            }
        }

        public static ShellSpec ConvertShellDef(ShellDefinition def)
        {
            if (def == null)
            {
                return new ShellSpec
                {
                    Id = "shell_fallback_ap",
                    ShellType = AmmoShellType.AP,
                    CaliberMm = 37f,
                    MuzzleVelocityMs = 700f,
                    PenAt100mMm = 45f,
                    PenAt500mMm = 35f,
                    PenAt1000mMm = 25f,
                    BaseDamage = 75f,
                    BlastRadiusMeters = 0.5f
                };
            }

            return new ShellSpec
            {
                Id = def.Id,
                ShellType = GameplayHierarchyUtil.ParseShellType(def.ShellType),
                CaliberMm = def.CaliberMm,
                MuzzleVelocityMs = def.MuzzleVelocityMs,
                PenAt100mMm = def.PenAt100mMm,
                PenAt500mMm = def.PenAt500mMm,
                PenAt1000mMm = def.PenAt1000mMm,
                BaseDamage = def.BaseDamage,
                BlastRadiusMeters = def.BlastRadiusMeters
            };
        }

        private static string BuildArmorFeedbackText(string targetName, ArmorFace face, PenetrationResult res)
        {
            if (res.IsRicochet)
            {
                return string.Format("{0} [{1}] 跳弹! (等效 {2:F0}mm)", targetName, face, res.EffectiveArmorMm);
            }
            if (res.TriggeredAmmoDetonation)
            {
                return string.Format("{0} [{1}] 击穿弹药架殉爆!", targetName, face);
            }
            if (res.IsPenetrated)
            {
                string modText = res.DamagedModule != VehicleModule.None ? " -> " + res.DamagedModule : string.Empty;
                return string.Format("{0} [{1}] 装甲击穿! (-{2:F0}){3}", targetName, face, res.DamageDealt, modText);
            }
            if (res.DamageDealt > 0f)
            {
                return string.Format("{0} [{1}] 高爆震荡伤害 (-{2:F0})", targetName, face, res.DamageDealt);
            }
            return string.Format("{0} [{1}] 未击穿 ({2:F0}mm < {3:F0}mm)", targetName, face, res.PenetrationPowerMm, res.EffectiveArmorMm);
        }

        private static bool IsSelfHit(Transform hitTransform, int sourceUnitId)
        {
            if (sourceUnitId <= 0 || hitTransform == null)
            {
                return false;
            }

            IPossessableEntity entity = FindPossessableInAncestors(hitTransform);
            return entity != null && entity.RuntimeUnitId == sourceUnitId;
        }

        private static IPossessableEntity FindPossessableInAncestors(Transform start)
        {
            Transform cur = start;
            while (cur != null)
            {
                MonoBehaviour[] behaviours = cur.GetComponents<MonoBehaviour>();
                if (behaviours != null)
                {
                    for (int i = 0; i < behaviours.Length; i++)
                    {
                        if (behaviours[i] is IPossessableEntity p)
                        {
                            return p;
                        }
                    }
                }
                cur = cur.parent;
            }
            return null;
        }

        private float NextDeterministicRoll01()
        {
            _deterministicSeed ^= _deterministicSeed << 13;
            _deterministicSeed ^= _deterministicSeed >> 17;
            _deterministicSeed ^= _deterministicSeed << 5;
            return (_deterministicSeed & 0x00FFFFFFu) / (float)0x01000000u;
        }

        private Transform RentTracer(AmmoShellType shellType, Vector3 pos, Vector3 velocity)
        {
            Transform tr = null;
            while (_tracerPool.Count > 0 && tr == null)
            {
                tr = _tracerPool.Pop();
            }

            if (tr == null)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "BallisticTracer";
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    col.enabled = false;
                    Destroy(col);
                }
                Renderer rend = go.GetComponent<Renderer>();
                if (rend != null)
                {
                    Material template = Resources.Load<Material>("NomonhanMaterials/SpritesTemplate");
                    Material mat = template != null ? new Material(template) : GameplayHierarchyUtil.CreateColoredMaterial(new Color(1f, 0.85f, 0.35f));
                    if (mat != null) mat.color = new Color(1f, 0.87f, 0.38f);
                    if (mat != null)
                    {
                        rend.sharedMaterial = mat;
                    }
                }
                tr = go.transform;
                tr.SetParent(transform, false);
            }

            tr.gameObject.SetActive(true);
            tr.position = pos;
            if (velocity.sqrMagnitude > 0.01f)
            {
                tr.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
            }

            if (shellType == AmmoShellType.Bullet)
            {
                tr.localScale = new Vector3(0.035f, 0.035f, 0.85f);
            }
            else if (shellType == AmmoShellType.AerialBomb)
            {
                tr.localScale = new Vector3(0.24f, 0.24f, 0.70f);
            }
            else
            {
                tr.localScale = new Vector3(0.09f, 0.09f, 0.55f);
            }

            return tr;
        }

        private void RecycleTracer(Transform tr)
        {
            if (tr == null)
            {
                return;
            }
            tr.gameObject.SetActive(false);
            _tracerPool.Push(tr);
        }
    }
}
