using System;
using System.Collections.Generic;

namespace Nomonhan.Core
{
    public sealed class RuntimeUnitRecord
    {
        public int UnitId;
        public FactionId Faction;
        public UnitCategory Category;
        public string DefinitionId;
        public int? SquadId;
        public Vec3 Position;
        public float Health = 100f;
        public float MaxHealth = 100f;
        public bool IsAlive
        {
            get { return Health > 0f; }
        }
        public bool IsPlayerControlled;

        public RuntimeUnitRecord()
        {
        }

        public RuntimeUnitRecord(
            int unitId,
            FactionId faction,
            UnitCategory category = UnitCategory.InfantrySquad,
            string definitionId = "",
            int? squadId = null,
            Vec3 position = default(Vec3),
            float health = 100f,
            float maxHealth = 100f,
            bool isPlayerControlled = false)
        {
            UnitId = unitId;
            Faction = faction;
            Category = category;
            DefinitionId = definitionId ?? string.Empty;
            SquadId = squadId;
            Position = position;
            Health = health;
            MaxHealth = maxHealth;
            IsPlayerControlled = isPlayerControlled;
        }
    }

    public sealed class PossessionManager
    {
        private readonly Dictionary<int, RuntimeUnitRecord> _units = new Dictionary<int, RuntimeUnitRecord>();

        public int? CurrentPossessedUnitId { get; private set; }

        public RuntimeUnitRecord CurrentPossessedUnit
        {
            get
            {
                if (CurrentPossessedUnitId.HasValue)
                {
                    RuntimeUnitRecord record;
                    if (_units.TryGetValue(CurrentPossessedUnitId.Value, out record))
                    {
                        return record;
                    }
                }
                return null;
            }
        }

        public int TicketCostPerTakeover
        {
            get { return 0; }
        }

        public IReadOnlyCollection<RuntimeUnitRecord> AllUnits
        {
            get { return _units.Values; }
        }

        public void RegisterUnit(RuntimeUnitRecord unit)
        {
            if (unit == null)
            {
                throw new ArgumentNullException("unit");
            }

            _units[unit.UnitId] = unit;
            if (unit.IsPlayerControlled && unit.IsAlive)
            {
                foreach (KeyValuePair<int, RuntimeUnitRecord> kv in _units)
                {
                    if (kv.Key != unit.UnitId)
                    {
                        kv.Value.IsPlayerControlled = false;
                    }
                }
                CurrentPossessedUnitId = unit.UnitId;
            }
        }

        public bool RemoveUnit(int unitId)
        {
            RuntimeUnitRecord existing;
            if (!_units.TryGetValue(unitId, out existing))
            {
                return false;
            }

            existing.IsPlayerControlled = false;
            _units.Remove(unitId);
            if (CurrentPossessedUnitId.HasValue && CurrentPossessedUnitId.Value == unitId)
            {
                CurrentPossessedUnitId = null;
            }
            return true;
        }

        public bool MarkDead(int unitId)
        {
            RuntimeUnitRecord existing;
            if (!_units.TryGetValue(unitId, out existing))
            {
                return false;
            }

            existing.Health = 0f;
            existing.IsPlayerControlled = false;
            if (CurrentPossessedUnitId.HasValue && CurrentPossessedUnitId.Value == unitId)
            {
                CurrentPossessedUnitId = null;
            }
            return true;
        }

        public RuntimeUnitRecord GetUnit(int unitId)
        {
            RuntimeUnitRecord existing;
            return _units.TryGetValue(unitId, out existing) ? existing : null;
        }

        public List<RuntimeUnitRecord> GetTakeoverCandidates(
            FactionId faction,
            int? preferredSquadId,
            Vec3 referencePos)
        {
            List<RuntimeUnitRecord> candidates = new List<RuntimeUnitRecord>();
            foreach (KeyValuePair<int, RuntimeUnitRecord> kv in _units)
            {
                RuntimeUnitRecord unit = kv.Value;
                if (unit == null || !unit.IsAlive || unit.Faction != faction || unit.IsPlayerControlled)
                {
                    continue;
                }
                candidates.Add(unit);
            }

            candidates.Sort(delegate(RuntimeUnitRecord a, RuntimeUnitRecord b)
            {
                bool aSameSquad = preferredSquadId.HasValue && a.SquadId.HasValue && a.SquadId.Value == preferredSquadId.Value;
                bool bSameSquad = preferredSquadId.HasValue && b.SquadId.HasValue && b.SquadId.Value == preferredSquadId.Value;

                if (aSameSquad != bSameSquad)
                {
                    return aSameSquad ? -1 : 1;
                }

                float distA = Vec3.Distance(a.Position, referencePos);
                float distB = Vec3.Distance(b.Position, referencePos);
                int distCmp = distA.CompareTo(distB);
                if (distCmp != 0)
                {
                    return distCmp;
                }

                return a.UnitId.CompareTo(b.UnitId);
            });

            return candidates;
        }

        public bool TryPossessUnit(int unitId)
        {
            RuntimeUnitRecord target;
            if (!_units.TryGetValue(unitId, out target) || target == null || !target.IsAlive)
            {
                return false;
            }

            foreach (KeyValuePair<int, RuntimeUnitRecord> kv in _units)
            {
                kv.Value.IsPlayerControlled = false;
            }

            target.IsPlayerControlled = true;
            CurrentPossessedUnitId = target.UnitId;
            return true;
        }

        public bool TryPossessBestCandidate(
            FactionId faction,
            int? preferredSquadId,
            Vec3 referencePos,
            out RuntimeUnitRecord possessed)
        {
            List<RuntimeUnitRecord> candidates = GetTakeoverCandidates(faction, preferredSquadId, referencePos);
            if (candidates.Count > 0 && TryPossessUnit(candidates[0].UnitId))
            {
                possessed = candidates[0];
                return true;
            }

            possessed = null;
            return false;
        }
    }
}
