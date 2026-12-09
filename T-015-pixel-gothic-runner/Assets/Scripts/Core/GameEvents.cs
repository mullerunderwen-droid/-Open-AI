using System;
using UnityEngine;

namespace GothicRunner.Core
{
    /// <summary>
    /// Decoupled C# EventBus connecting movement, combat, progression, world/quests, audio, and UI.
    /// </summary>
    public static class GameEvents
    {
        // Movement
        public static event Action OnPlayerJumped;
        public static event Action OnPlayerDashed;
        public static event Action OnPlayerLanded;
        public static event Action OnPlayerRespawned;

        // Combat & Juice
        public static event Action<DamageInfo, GameObject> OnDamageDealt;
        public static event Action<float> OnHitstopRequested;
        public static event Action<float> OnScreenShakeRequested;
        public static event Action<GameObject> OnParrySucceeded;
        public static event Action<GameObject, int> OnEntityKilled;
        public static event Action<int, string> OnComboChanged;

        // Health & Progression
        public static event Action<int, int> OnPlayerHealthChanged;
        public static event Action<int, int, int> OnExpGained;
        public static event Action<int, int> OnLevelUp;
        public static event Action<RuntimeStats> OnStatsChanged;
        public static event Action OnEquipmentChanged;
        public static event Action OnInventoryChanged;

        // World, Quests & Boss
        public static event Action<ZoneType, string> OnZoneEntered;
        public static event Action<QuestStateSnapshot> OnQuestUpdated;
        public static event Action<string> OnBannerMessage;
        public static event Action<string, int> OnBossEncounterStarted;
        public static event Action<int, int, bool> OnBossHealthChanged;
        public static event Action OnBossDefeated;
        public static event Action OnBossEncounterReset;

        // Audio
        public static event Action<BgmTrack> OnBgmRequested;
        public static event Action<SfxId> OnSfxRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ClearAll()
        {
            OnPlayerJumped = null;
            OnPlayerDashed = null;
            OnPlayerLanded = null;
            OnPlayerRespawned = null;
            OnDamageDealt = null;
            OnHitstopRequested = null;
            OnScreenShakeRequested = null;
            OnParrySucceeded = null;
            OnEntityKilled = null;
            OnComboChanged = null;
            OnPlayerHealthChanged = null;
            OnExpGained = null;
            OnLevelUp = null;
            OnStatsChanged = null;
            OnEquipmentChanged = null;
            OnInventoryChanged = null;
            OnZoneEntered = null;
            OnQuestUpdated = null;
            OnBannerMessage = null;
            OnBossEncounterStarted = null;
            OnBossHealthChanged = null;
            OnBossDefeated = null;
            OnBossEncounterReset = null;
            OnBgmRequested = null;
            OnSfxRequested = null;
        }

        public static void RaisePlayerJumped() => OnPlayerJumped?.Invoke();
        public static void RaisePlayerDashed() => OnPlayerDashed?.Invoke();
        public static void RaisePlayerLanded() => OnPlayerLanded?.Invoke();
        public static void RaisePlayerRespawned() => OnPlayerRespawned?.Invoke();
        public static void RaiseDamageDealt(DamageInfo info, GameObject target) => OnDamageDealt?.Invoke(info, target);
        public static void RaiseHitstopRequested(float duration) => OnHitstopRequested?.Invoke(duration);
        public static void RaiseScreenShakeRequested(float trauma) => OnScreenShakeRequested?.Invoke(trauma);
        public static void RaiseParrySucceeded(GameObject attacker) => OnParrySucceeded?.Invoke(attacker);
        public static void RaiseEntityKilled(GameObject entity, int expReward) => OnEntityKilled?.Invoke(entity, expReward);
        public static void RaiseComboChanged(int combo, string rank) => OnComboChanged?.Invoke(combo, rank);
        public static void RaisePlayerHealthChanged(int current, int max) => OnPlayerHealthChanged?.Invoke(current, max);
        public static void RaiseExpGained(int currentExp, int nextExp, int level) => OnExpGained?.Invoke(currentExp, nextExp, level);
        public static void RaiseLevelUp(int newLevel, int skillPoints) => OnLevelUp?.Invoke(newLevel, skillPoints);
        public static void RaiseStatsChanged(RuntimeStats stats) => OnStatsChanged?.Invoke(stats);
        public static void RaiseEquipmentChanged() => OnEquipmentChanged?.Invoke();
        public static void RaiseInventoryChanged() => OnInventoryChanged?.Invoke();
        public static void RaiseZoneEntered(ZoneType zone, string displayName) => OnZoneEntered?.Invoke(zone, displayName);
        public static void RaiseQuestUpdated(QuestStateSnapshot snapshot) => OnQuestUpdated?.Invoke(snapshot);
        public static void RaiseBannerMessage(string message) => OnBannerMessage?.Invoke(message);
        public static void RaiseBossEncounterStarted(string bossName, int maxHp) => OnBossEncounterStarted?.Invoke(bossName, maxHp);
        public static void RaiseBossHealthChanged(int currentHp, int maxHp, bool phase2) => OnBossHealthChanged?.Invoke(currentHp, maxHp, phase2);
        public static void RaiseBossDefeated() => OnBossDefeated?.Invoke();
        public static void RaiseBossEncounterReset() => OnBossEncounterReset?.Invoke();
        public static void RaiseBgmRequested(BgmTrack track) => OnBgmRequested?.Invoke(track);
        public static void RaiseSfxRequested(SfxId sfx) => OnSfxRequested?.Invoke(sfx);
    }
}
