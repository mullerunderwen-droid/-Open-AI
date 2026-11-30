using System;
using System.Collections.Generic;

namespace Nomonhan.Core
{
    public sealed class CaptureSectorState
    {
        public string SectorId;
        public string DisplayName;
        public Vec3 Center;
        public float RadiusMeters;
        public FactionId Owner;
        public float ControlValue; // +1f = IJA, -1f = USSR
    }

    public sealed class BattleEndSummary
    {
        public BattleOutcome Outcome;
        public string Reason;
        public int IjaRemainingTickets;
        public int UssrRemainingTickets;
        public int IjaInfantryLost;
        public int UssrInfantryLost;
        public int IjaVehiclesLost;
        public int UssrVehiclesLost;
        public int IjaSectorsHeld;
        public int UssrSectorsHeld;
        public float DurationSeconds;
    }

    public sealed class BattleDirector
    {
        public const string SectorKhalkhinFordId = "sector_khalkhin_ford";
        public const string SectorBainTsaganId = "sector_bain_tsagan";
        public const string SectorNomonhanDunesId = "sector_nomonhan_dunes";
        public const float SectorOwnershipThreshold = 0.80f;

        private readonly List<CaptureSectorState> _sectors;
        private readonly Dictionary<string, CaptureSectorState> _sectorById;
        private float _ijaBleedAccumulator;
        private float _ussrBleedAccumulator;

        public int IjaTickets { get; private set; }
        public int UssrTickets { get; private set; }
        public float RemainingTimeSeconds { get; private set; }
        public float ElapsedTimeSeconds { get; private set; }
        public BattleOutcome CurrentOutcome { get; private set; }
        public BattleEndSummary LastSummary { get; private set; }

        public int IjaInfantryLost { get; private set; }
        public int UssrInfantryLost { get; private set; }
        public int IjaVehiclesLost { get; private set; }
        public int UssrVehiclesLost { get; private set; }

        public IReadOnlyList<CaptureSectorState> Sectors
        {
            get { return _sectors; }
        }

        public bool IsProgressiveMode { get; private set; }
        public FactionId AttackingFaction { get; private set; } = FactionId.USSR;
        public int ActiveStageIndex { get; private set; }
        public IReadOnlyList<string> StageOrder => _stageOrder;
        private readonly List<string> _stageOrder = new List<string>(4);
        private readonly List<string> _stageTitles = new List<string>(4);

        public string ActiveStageSectorId
        {
            get
            {
                if (_stageOrder.Count == 0) return _sectors.Count > 0 ? _sectors[0].SectorId : string.Empty;
                int idx = Math.Max(0, Math.Min(ActiveStageIndex, _stageOrder.Count - 1));
                return _stageOrder[idx];
            }
        }

        public CaptureSectorState ActiveStageSector => GetSector(ActiveStageSectorId);

        public string ActiveStageTitle
        {
            get
            {
                if (_stageTitles.Count == 0) return "夺取战略据点";
                int idx = Math.Max(0, Math.Min(ActiveStageIndex, _stageTitles.Count - 1));
                return _stageTitles[idx];
            }
        }

        public string ActiveStageCondition
        {
            get
            {
                CaptureSectorState sec = ActiveStageSector;
                if (sec == null) return string.Empty;
                int pct = (int)Math.Round(Math.Abs(sec.ControlValue) * 100f);
                return string.Format("控制度达 {0}% 即可完成推进（当前 {1}%）", (int)(SectorOwnershipThreshold * 100f), pct);
            }
        }

        public event Action<int, string> OnStageAdvanced;
        public event Action<BattleEndSummary> OnBattleConcluded;

        public BattleDirector(
            int initialIjaTickets = 250,
            int initialUssrTickets = 250,
            float matchDurationSeconds = 900f,
            IEnumerable<CaptureSectorState> customSectors = null)
        {
            IjaTickets = initialIjaTickets < 0 ? 0 : initialIjaTickets;
            UssrTickets = initialUssrTickets < 0 ? 0 : initialUssrTickets;
            RemainingTimeSeconds = matchDurationSeconds > 0f ? matchDurationSeconds : 900f;
            ElapsedTimeSeconds = 0f;
            CurrentOutcome = BattleOutcome.Ongoing;

            _sectors = new List<CaptureSectorState>();
            _sectorById = new Dictionary<string, CaptureSectorState>(StringComparer.Ordinal);

            if (customSectors != null)
            {
                foreach (CaptureSectorState sector in customSectors)
                {
                    if (sector != null && !string.IsNullOrEmpty(sector.SectorId))
                    {
                        AddOrReplaceSector(sector);
                    }
                }
            }

            if (_sectors.Count == 0)
            {
                AddOrReplaceSector(new CaptureSectorState
                {
                    SectorId = SectorKhalkhinFordId,
                    DisplayName = "Khalkhin Gol Crossing",
                    Center = new Vec3(380f, 12f, 600f),
                    RadiusMeters = 65f,
                    Owner = FactionId.Neutral,
                    ControlValue = 0f
                });
                AddOrReplaceSector(new CaptureSectorState
                {
                    SectorId = SectorBainTsaganId,
                    DisplayName = "Bain Tsagan Heights",
                    Center = new Vec3(580f, 48f, 760f),
                    RadiusMeters = 75f,
                    Owner = FactionId.Neutral,
                    ControlValue = 0f
                });
                AddOrReplaceSector(new CaptureSectorState
                {
                    SectorId = SectorNomonhanDunesId,
                    DisplayName = "Nomonhan Dunes",
                    Center = new Vec3(840f, 34f, 540f),
                    RadiusMeters = 75f,
                    Owner = FactionId.Neutral,
                    ControlValue = 0f
                });
            }
        }

        public CaptureSectorState GetSector(string sectorId)
        {
            if (string.IsNullOrEmpty(sectorId))
            {
                return null;
            }
            CaptureSectorState state;
            return _sectorById.TryGetValue(sectorId, out state) ? state : null;
        }

        public void ConfigureProgressiveStages(
            FactionId attackingFaction,
            IList<string> orderedSectorIds,
            IList<string> stageTitles = null)
        {
            IsProgressiveMode = true;
            AttackingFaction = attackingFaction == FactionId.Neutral ? FactionId.USSR : attackingFaction;
            FactionId defender = AttackingFaction == FactionId.IJA ? FactionId.USSR : FactionId.IJA;
            ActiveStageIndex = 0;
            _stageOrder.Clear();
            _stageTitles.Clear();

            if (orderedSectorIds != null)
            {
                for (int i = 0; i < orderedSectorIds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(orderedSectorIds[i]))
                    {
                        _stageOrder.Add(orderedSectorIds[i]);
                    }
                }
            }

            if (stageTitles != null)
            {
                for (int i = 0; i < stageTitles.Count; i++)
                {
                    _stageTitles.Add(stageTitles[i]);
                }
            }
            if (_stageTitles.Count == 0)
            {
                _stageTitles.Add("第一阶段：夺取前沿观察点");
                _stageTitles.Add("第二阶段：突破炮兵阵地");
                _stageTitles.Add("第三阶段：占领指挥所");
            }

            for (int i = 0; i < _stageOrder.Count; i++)
            {
                CaptureSectorState sec = GetSector(_stageOrder[i]);
                if (sec == null) continue;
                if (i == 0)
                {
                    sec.Owner = FactionId.Neutral;
                    sec.ControlValue = 0f;
                }
                else
                {
                    sec.Owner = defender;
                    sec.ControlValue = defender == FactionId.IJA ? 0.85f : -0.85f;
                }
            }
        }

        public static int GetCategoryTicketCost(UnitCategory category)
        {
            switch (category)
            {
                case UnitCategory.InfantrySquad:
                    return 3;
                case UnitCategory.ArmoredCar:
                    return 6;
                case UnitCategory.FieldArtillery:
                    return 6;
                case UnitCategory.Tank:
                    return 10;
                case UnitCategory.Aircraft:
                    return 12;
                default:
                    return 3;
            }
        }

        public bool TrySpendTickets(FactionId faction, UnitCategory category)
        {
            return TrySpendTicketAmount(faction, GetCategoryTicketCost(category));
        }

        public bool TrySpendTicketAmount(FactionId faction, int cost)
        {
            if (CurrentOutcome != BattleOutcome.Ongoing || cost < 0)
            {
                return false;
            }

            if (faction == FactionId.IJA)
            {
                if (IjaTickets < cost)
                {
                    return false;
                }
                IjaTickets -= cost;
                return true;
            }

            if (faction == FactionId.USSR)
            {
                if (UssrTickets < cost)
                {
                    return false;
                }
                UssrTickets -= cost;
                return true;
            }

            return false;
        }

        public void RecordUnitKilled(FactionId victimFaction, UnitCategory category)
        {
            bool isInfantry = category == UnitCategory.InfantrySquad;
            if (victimFaction == FactionId.IJA)
            {
                if (isInfantry)
                {
                    IjaInfantryLost++;
                }
                else
                {
                    IjaVehiclesLost++;
                }
            }
            else if (victimFaction == FactionId.USSR)
            {
                if (isInfantry)
                {
                    UssrInfantryLost++;
                }
                else
                {
                    UssrVehiclesLost++;
                }
            }
        }

        public void Tick(float dt, IDictionary<string, (int ijaWeight, int ussrWeight)> sectorPresence)
        {
            if (CurrentOutcome != BattleOutcome.Ongoing || dt <= 0f)
            {
                return;
            }

            ElapsedTimeSeconds += dt;
            RemainingTimeSeconds = Math.Max(0f, RemainingTimeSeconds - dt);

            UpdateSectorCapture(dt, sectorPresence);

            int ijaHeld;
            int ussrHeld;
            CountHeldSectors(out ijaHeld, out ussrHeld);

            ApplyMajorityTicketBleed(dt, ijaHeld, ussrHeld);
            EvaluateBattleConclusion(ijaHeld, ussrHeld);
        }

        public void CountHeldSectors(out int ijaHeld, out int ussrHeld)
        {
            ijaHeld = 0;
            ussrHeld = 0;
            for (int i = 0; i < _sectors.Count; i++)
            {
                FactionId owner = _sectors[i].Owner;
                if (owner == FactionId.IJA)
                {
                    ijaHeld++;
                }
                else if (owner == FactionId.USSR)
                {
                    ussrHeld++;
                }
            }
        }

        private void AddOrReplaceSector(CaptureSectorState sector)
        {
            CaptureSectorState existing;
            if (_sectorById.TryGetValue(sector.SectorId, out existing))
            {
                int idx = _sectors.IndexOf(existing);
                if (idx >= 0)
                {
                    _sectors[idx] = sector;
                }
            }
            else
            {
                _sectors.Add(sector);
            }
            _sectorById[sector.SectorId] = sector;
        }

        private void UpdateSectorCapture(
            float dt,
            IDictionary<string, (int ijaWeight, int ussrWeight)> sectorPresence)
        {
            if (sectorPresence == null)
            {
                return;
            }

            for (int i = 0; i < _sectors.Count; i++)
            {
                CaptureSectorState sector = _sectors[i];
                if (IsProgressiveMode && _stageOrder.Count > 0)
                {
                    int stageIdx = _stageOrder.IndexOf(sector.SectorId);
                    if (stageIdx > ActiveStageIndex)
                    {
                        // Locked future stage cannot be captured until previous stage is secured
                        continue;
                    }
                }

                (int ijaWeight, int ussrWeight) weights;
                if (!sectorPresence.TryGetValue(sector.SectorId, out weights))
                {
                    continue;
                }

                int ijaW = weights.ijaWeight > 0 ? weights.ijaWeight : 0;
                int ussrW = weights.ussrWeight > 0 ? weights.ussrWeight : 0;
                int diff = ijaW - ussrW;
                if (diff == 0)
                {
                    continue;
                }

                int absDiff = Math.Abs(diff);
                float ratePerSecond = 0.25f + 0.05f * Math.Min(absDiff - 1, 6);
                float delta = (diff > 0 ? ratePerSecond : -ratePerSecond) * dt;
                float nextControl = Clamp(sector.ControlValue + delta, -1f, 1f);
                sector.ControlValue = nextControl;

                if (nextControl >= SectorOwnershipThreshold)
                {
                    sector.Owner = FactionId.IJA;
                }
                else if (nextControl <= -SectorOwnershipThreshold)
                {
                    sector.Owner = FactionId.USSR;
                }
                else if (sector.Owner == FactionId.IJA && nextControl <= 0f)
                {
                    sector.Owner = FactionId.Neutral;
                }
                else if (sector.Owner == FactionId.USSR && nextControl >= 0f)
                {
                    sector.Owner = FactionId.Neutral;
                }
            }

            if (IsProgressiveMode && ActiveStageIndex < _stageOrder.Count - 1)
            {
                CaptureSectorState currentStage = ActiveStageSector;
                if (currentStage != null && currentStage.Owner == AttackingFaction)
                {
                    ActiveStageIndex++;
                    OnStageAdvanced?.Invoke(ActiveStageIndex, ActiveStageSectorId);
                }
            }
        }

        private void ApplyMajorityTicketBleed(float dt, int ijaHeld, int ussrHeld)
        {
            if (IsProgressiveMode && _stageOrder.Count > 0)
            {
                ijaHeld = 0;
                ussrHeld = 0;
                int maxIdx = Math.Min(ActiveStageIndex, _stageOrder.Count - 1);
                for (int i = 0; i <= maxIdx; i++)
                {
                    CaptureSectorState sec = GetSector(_stageOrder[i]);
                    if (sec == null) continue;
                    if (sec.Owner == FactionId.IJA) ijaHeld++;
                    else if (sec.Owner == FactionId.USSR) ussrHeld++;
                }
            }

            if (ijaHeld == ussrHeld)
            {
                return;
            }

            int advantage = Math.Abs(ijaHeld - ussrHeld);
            float bleedPerSecond = advantage == 1
                ? 0.45f
                : (advantage == 2 ? 0.85f : 1.45f);

            if (ijaHeld > ussrHeld)
            {
                _ussrBleedAccumulator += bleedPerSecond * dt;
                if (_ussrBleedAccumulator >= 1f)
                {
                    int wholeTickets = (int)Math.Floor(_ussrBleedAccumulator);
                    _ussrBleedAccumulator -= wholeTickets;
                    UssrTickets = Math.Max(0, UssrTickets - wholeTickets);
                }
            }
            else
            {
                _ijaBleedAccumulator += bleedPerSecond * dt;
                if (_ijaBleedAccumulator >= 1f)
                {
                    int wholeTickets = (int)Math.Floor(_ijaBleedAccumulator);
                    _ijaBleedAccumulator -= wholeTickets;
                    IjaTickets = Math.Max(0, IjaTickets - wholeTickets);
                }
            }
        }

        private void EvaluateBattleConclusion(int ijaHeld, int ussrHeld)
        {
            BattleOutcome outcome = BattleOutcome.Ongoing;
            string reason = null;

            if (IjaTickets <= 0 && UssrTickets <= 0)
            {
                outcome = BattleOutcome.Draw;
                reason = "Mutual reinforcement exhaustion at Khalkhin Gol";
            }
            else if (IjaTickets <= 0)
            {
                outcome = BattleOutcome.USSRVictory;
                reason = "IJA reinforcements exhausted";
            }
            else if (UssrTickets <= 0)
            {
                outcome = BattleOutcome.IJAVictory;
                reason = "USSR reinforcements exhausted";
            }
            else if (RemainingTimeSeconds <= 0f)
            {
                if (ijaHeld > ussrHeld)
                {
                    outcome = BattleOutcome.IJAVictory;
                    reason = "Time limit reached with IJA tactical sector superiority";
                }
                else if (ussrHeld > ijaHeld)
                {
                    outcome = BattleOutcome.USSRVictory;
                    reason = "Time limit reached with USSR tactical sector superiority";
                }
                else if (IjaTickets > UssrTickets)
                {
                    outcome = BattleOutcome.IJAVictory;
                    reason = "Time limit reached with IJA reinforcement advantage";
                }
                else if (UssrTickets > IjaTickets)
                {
                    outcome = BattleOutcome.USSRVictory;
                    reason = "Time limit reached with USSR reinforcement advantage";
                }
                else
                {
                    outcome = BattleOutcome.Draw;
                    reason = "Time limit reached in tactical stalemate";
                }
            }

            if (outcome == BattleOutcome.Ongoing)
            {
                return;
            }

            CurrentOutcome = outcome;
            LastSummary = new BattleEndSummary
            {
                Outcome = outcome,
                Reason = reason,
                IjaRemainingTickets = IjaTickets,
                UssrRemainingTickets = UssrTickets,
                IjaInfantryLost = IjaInfantryLost,
                UssrInfantryLost = UssrInfantryLost,
                IjaVehiclesLost = IjaVehiclesLost,
                UssrVehiclesLost = UssrVehiclesLost,
                IjaSectorsHeld = ijaHeld,
                UssrSectorsHeld = ussrHeld,
                DurationSeconds = ElapsedTimeSeconds
            };

            Action<BattleEndSummary> handler = OnBattleConcluded;
            if (handler != null)
            {
                handler(LastSummary);
            }
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
