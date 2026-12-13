using System;
using UnityEngine;

namespace GothicRunner.Core
{
    public enum EquipSlot
    {
        Weapon = 0,
        Armor = 1,
        Accessory = 2,
        Consumable = 3
    }

    public enum ItemRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3
    }

    public enum WeaponClass
    {
        Sword = 0,
        Axe = 1,
        Katana = 2,
        Dagger = 3,
        Staff = 4,
        Crossbow = 5
    }

    public enum BgmTrack
    {
        CampTitle = 0,
        Exploration = 1,
        Combat = 2,
        Boss = 3
    }

    public enum SfxId
    {
        Jump = 0,
        Dash = 1,
        SlashLight = 2,
        SlashHeavy = 3,
        HitEnemy = 4,
        ParryClang = 5,
        PlayerHurt = 6,
        ProjectileCast = 7,
        LevelUp = 8,
        ChestOpen = 9,
        ParrySuccess = 10,
        TrapTrigger = 11
    }

    public enum ZoneType
    {
        Camp = 0,
        Courtyard = 1,
        BelltowerBranch = 2,
        Catacomb = 3,
        BossArena = 4
    }

    [Serializable]
    public struct DamageInfo
    {
        public float amount;
        public Vector2 knockback;
        public Vector2 hitPoint;
        public GameObject attacker;
        public bool isHeavy;
        public bool isParryable;
        public bool isCrit;
    }

    [Serializable]
    public struct RuntimeStats
    {
        public int maxHp;
        public int attack;
        public int defense;
        public float critChance;
        public float moveSpeed;
        public float heavyMultiplier;
        public int lifestealOnHit;
        public float bossDamageMultiplier;
    }

    [Serializable]
    public struct QuestStateSnapshot
    {
        public bool mainCompleted;
        public bool scholarRescued;
        public bool hiddenChestOpened;
        public string mainObjectiveText;
        public string branch1Text;
        public string branch2Text;
    }
}
