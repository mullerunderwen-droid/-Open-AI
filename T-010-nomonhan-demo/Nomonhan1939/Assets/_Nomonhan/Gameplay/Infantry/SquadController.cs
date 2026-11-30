using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Data;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class SquadController : MonoBehaviour
    {
        private readonly List<SoldierController> _members = new List<SoldierController>(16);
        private float _aiDirectiveTimer;

        public int SquadRuntimeId { get; private set; }
        public FactionId Faction { get; private set; }
        public SquadLoadoutDefinition Definition { get; private set; }
        public SquadOrderType ActiveOrder { get; private set; } = SquadOrderType.FollowLeader;
        public Vector3 OrderTargetWorldPos { get; private set; }
        public SoldierController Leader { get; private set; }
        public int EmplacementsRemaining { get; set; } = 3;
        public bool IsEngineerSquad => Definition != null && !string.IsNullOrEmpty(Definition.Id) && Definition.Id.Contains("engineer");

        public IReadOnlyList<SoldierController> Members => _members;

        public int AliveMemberCount
        {
            get
            {
                int alive = 0;
                for (int i = 0; i < _members.Count; i++)
                {
                    if (_members[i] != null && _members[i].IsAlive)
                    {
                        alive++;
                    }
                }
                return alive;
            }
        }

        public bool HasPlayerMember
        {
            get
            {
                for (int i = 0; i < _members.Count; i++)
                {
                    if (_members[i] != null && _members[i].IsAlive && _members[i].IsPlayerControlled)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public SoldierController SpawnSquadMembers(
            int squadRuntimeId,
            FactionId faction,
            SquadLoadoutDefinition squadDef,
            HistoricalDatabase db,
            Vector3 spawnCenter,
            Quaternion facing,
            NomonhanBattleManager manager)
        {
            SquadRuntimeId = squadRuntimeId;
            Faction = faction;
            Definition = squadDef;
            OrderTargetWorldPos = spawnCenter;
            ActiveOrder = SquadOrderType.FollowLeader;

            int count = squadDef != null && squadDef.SquadSize > 0
                ? Mathf.Clamp(squadDef.SquadSize, 1, 10)
                : 6;

            ShellDefinition mortarShell = null;
            if (db != null)
            {
                db.Shells.TryGetValue("shell_ija_50mm_mortar", out mortarShell);
            }

            for (int i = 0; i < count; i++)
            {
                string weaponId = SelectMemberWeaponId(squadDef, i, count);
                WeaponDefinition weaponDef = null;
                if (db != null && !string.IsNullOrEmpty(weaponId))
                {
                    db.Weapons.TryGetValue(weaponId, out weaponDef);
                }

                Vector3 localOffset = ComputeWedgeOffset(i);
                Vector3 memberPos = spawnCenter + (facing * localOffset);
                if (manager != null && manager.TerrainHeightSampler != null)
                {
                    memberPos.y = manager.TerrainHeightSampler(memberPos);
                }
                if (CombatAim.IsInsideStaticWall(memberPos + Vector3.up * 0.9f, 0.55f, out _))
                {
                    memberPos = spawnCenter;
                }

                string soldierPrefix = faction == FactionId.IJA ? "ija_soldier" : "ussr_soldier";
                string visualKey = !string.IsNullOrEmpty(weaponId)
                    ? (soldierPrefix + ":" + weaponId)
                    : soldierPrefix;

                GameObject soldierGo = manager != null
                    ? manager.BuildEntityVisualObject(visualKey, faction, string.Format("{0}_Soldier_{1}", faction, i + 1))
                    : new GameObject(string.Format("{0}_Soldier_{1}", faction, i + 1));

                soldierGo.transform.SetParent(transform, true);
                soldierGo.transform.position = memberPos;
                soldierGo.transform.rotation = facing;

                SoldierController soldier = soldierGo.GetComponent<SoldierController>();
                if (soldier == null)
                {
                    soldier = soldierGo.AddComponent<SoldierController>();
                }

                int unitId = manager != null ? manager.AllocateRuntimeUnitId() : (squadRuntimeId * 100 + i + 1);
                SquadMemberRole role = DetermineMemberRole(i, weaponDef, squadDef);
                string roleLabel = GetRoleDisplayName(role);
                string soldierTitle = string.Format(
                    "{0} #{1} [{2}] ({3})",
                    squadDef != null ? squadDef.Name : faction.ToString(),
                    i + 1,
                    roleLabel,
                    weaponDef != null ? weaponDef.Name : weaponId);

                soldier.FormationLocalOffset = localOffset;
                soldier.Configure(unitId, faction, this, weaponDef, mortarShell, soldierTitle, role);
                _members.Add(soldier);

                if (i == 0)
                {
                    Leader = soldier;
                }

                if (manager != null)
                {
                    manager.RegisterSpawnedEntity(soldier);
                }
            }

            // AI squads immediately begin advancing toward contested sectors on spawn
            _aiDirectiveTimer = 0.2f;
            RefreshAutonomousSectorObjective();

            return Leader;
        }

        public void IssueOrder(SquadOrderType order, Vector3 targetWorldPos)
        {
            ActiveOrder = order;
            OrderTargetWorldPos = targetWorldPos;
        }

        public void NotifyMemberPossessed(SoldierController member)
        {
            if (member != null && member.IsAlive &&
                (Leader == null || !Leader.IsAlive || member.MemberRole == SquadMemberRole.SquadLeader))
            {
                Leader = member;
            }
        }

        public void NotifyMemberDied(SoldierController deadMember)
        {
            if (Leader == deadMember)
            {
                Leader = null;
                for (int i = 0; i < _members.Count; i++)
                {
                    if (_members[i] != null && _members[i].IsAlive)
                    {
                        Leader = _members[i];
                        break;
                    }
                }
            }
        }

        private void Update()
        {
            if (AliveMemberCount == 0)
            {
                return;
            }

            if (HasPlayerMember)
            {
                return;
            }

            _aiDirectiveTimer -= Time.deltaTime;
            if (_aiDirectiveTimer <= 0f)
            {
                _aiDirectiveTimer = 3.5f;
                RefreshAutonomousSectorObjective();
            }
        }

        private void RefreshAutonomousSectorObjective()
        {
            if (NomonhanBattleManager.Instance == null || NomonhanBattleManager.Instance.Director == null)
            {
                return;
            }

            Vector3 squadPos = Leader != null ? Leader.transform.position : transform.position;
            BattleDirector dir = NomonhanBattleManager.Instance.Director;
            IReadOnlyList<CaptureSectorState> sectors = dir.Sectors;
            CaptureSectorState chosen = null;

            if (dir.IsProgressiveMode && dir.ActiveStageSector != null)
            {
                // 75% of squads push/contest the active progressive stage; 25% guard already-held rear sectors
                if (SquadRuntimeId % 4 != 0 || dir.ActiveStageIndex == 0)
                {
                    chosen = dir.ActiveStageSector;
                }
            }

            if (chosen == null)
            {
                float bestScore = float.MaxValue;
                for (int i = 0; i < sectors.Count; i++)
                {
                    CaptureSectorState sec = sectors[i];
                    Vector3 secPos = GameplayHierarchyUtil.ToUnityVector3(sec.Center);
                    float dist = Vector3.Distance(squadPos, secPos);
                    float priorityBias = sec.Owner == Faction ? 320f : 0f;
                    // Spread AI squads across sectors based on SquadRuntimeId
                    float spreadBias = ((SquadRuntimeId + i) % sectors.Count) * 45f;
                    float score = dist + priorityBias + spreadBias;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        chosen = sec;
                    }
                }
            }

            if (chosen != null)
            {
                Vector3 center = GameplayHierarchyUtil.ToUnityVector3(chosen.Center);
                float distToCenter = Vector3.Distance(squadPos, center);
                if (chosen.Owner == Faction && distToCenter <= chosen.RadiusMeters * 0.55f)
                {
                    // Keep patrolling around the captured sector instead of freezing completely
                    float patrolAngle = (SquadRuntimeId * 1.7f + Time.time * 0.15f);
                    Vector3 patrolPt = center + new Vector3(Mathf.Cos(patrolAngle) * 26f, 0f, Mathf.Sin(patrolAngle) * 26f);
                    ActiveOrder = SquadOrderType.AttackTarget;
                    OrderTargetWorldPos = patrolPt;
                }
                else
                {
                    ActiveOrder = SquadOrderType.AttackTarget;
                    OrderTargetWorldPos = center;
                }
            }
        }

        public SoldierController GetSwitchableNextMember(SoldierController current)
        {
            if (_members.Count == 0) return null;
            int startIdx = current != null ? _members.IndexOf(current) : -1;
            for (int step = 1; step <= _members.Count; step++)
            {
                int idx = (startIdx + step) % _members.Count;
                SoldierController cand = _members[idx];
                if (cand != null && cand.IsAlive && cand != current)
                {
                    return cand;
                }
            }
            return null;
        }

        public SoldierController GetMemberByRole(SquadMemberRole role)
        {
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i] != null && _members[i].IsAlive && _members[i].MemberRole == role)
                {
                    return _members[i];
                }
            }
            return null;
        }

        public static string GetRoleDisplayName(SquadMemberRole role)
        {
            switch (role)
            {
                case SquadMemberRole.SquadLeader: return "班长";
                case SquadMemberRole.MachineGunner: return "机枪手";
                case SquadMemberRole.Sniper: return "狙击手";
                case SquadMemberRole.AntiTank: return "反坦克手";
                case SquadMemberRole.Mortarman: return "掷弹筒";
                case SquadMemberRole.Engineer: return "工兵";
                default: return "步枪手";
            }
        }

        private static SquadMemberRole DetermineMemberRole(int memberIndex, WeaponDefinition weaponDef, SquadLoadoutDefinition squadDef = null)
        {
            if (memberIndex == 0)
            {
                return SquadMemberRole.SquadLeader;
            }
            if (squadDef != null && !string.IsNullOrEmpty(squadDef.Id) && squadDef.Id.Contains("engineer"))
            {
                return SquadMemberRole.Engineer;
            }
            if (weaponDef != null && !string.IsNullOrEmpty(weaponDef.Category))
            {
                if (string.Equals(weaponDef.Category, "LMG", System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(weaponDef.Category, "HMG", System.StringComparison.OrdinalIgnoreCase))
                    return SquadMemberRole.MachineGunner;
                if (string.Equals(weaponDef.Category, "Sniper", System.StringComparison.OrdinalIgnoreCase))
                    return SquadMemberRole.Sniper;
                if (string.Equals(weaponDef.Category, "AntiTank", System.StringComparison.OrdinalIgnoreCase))
                    return SquadMemberRole.AntiTank;
                if (string.Equals(weaponDef.Category, "GrenadeDischarger", System.StringComparison.OrdinalIgnoreCase))
                    return SquadMemberRole.Mortarman;
            }
            return SquadMemberRole.Rifleman;
        }

        private static string SelectMemberWeaponId(SquadLoadoutDefinition squadDef, int memberIndex, int totalCount)
        {
            if (squadDef == null || squadDef.WeaponIds == null || squadDef.WeaponIds.Count == 0)
            {
                return squadDef != null && squadDef.Faction == "USSR" ? "ussr_mosin_m9130" : "ija_type38_rifle";
            }

            List<string> weapons = squadDef.WeaponIds;
            if (weapons.Count == 1)
            {
                return weapons[0];
            }

            // Member 0 = Squad Leader (primary rifle/HMG); Member 1..N-1 = specialists (LMG, Sniper, AT, Mortar) then riflemen
            if (memberIndex == 0)
            {
                return weapons[0];
            }
            if (memberIndex < weapons.Count)
            {
                return weapons[memberIndex];
            }
            if (weapons[0].Contains("hmg") || weapons[0].Contains("maxim"))
            {
                return memberIndex % 2 == 1 ? weapons[1] : weapons[0];
            }
            return weapons[0];
        }

        private static Vector3 ComputeWedgeOffset(int index)
        {
            if (index <= 0)
            {
                return Vector3.zero;
            }
            int pair = (index + 1) / 2;
            float side = (index % 2 == 1) ? -1f : 1f;
            return new Vector3(side * pair * 2.6f, 0f, -pair * 2.2f);
        }
    }
}
