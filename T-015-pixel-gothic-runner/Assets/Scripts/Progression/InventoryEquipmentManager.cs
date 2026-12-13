using System;
using System.Collections.Generic;
using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Player;

namespace GothicRunner.Progression
{
    [Serializable]
    public class InventorySlot
    {
        public EquipmentItemSO item;
        public int count = 1;
    }

    public class InventoryEquipmentManager : MonoBehaviour
    {
        [SerializeField] private EquipmentItemSO starterWeapon;
        [SerializeField] private EquipmentItemSO starterPotion;
        [SerializeField] private List<InventorySlot> slots = new List<InventorySlot>();

        public const int MaxTotalPotions = 3;
        public const float PotionCooldownDuration = 2.0f;

        private readonly Dictionary<EquipSlot, EquipmentItemSO> _equipped = new Dictionary<EquipSlot, EquipmentItemSO>();
        private PlayerHealth _health;
        private float _potionCooldownTimer;

        public IReadOnlyList<InventorySlot> Slots => slots;
        public float PotionCooldownRemaining => Mathf.Max(0f, _potionCooldownTimer);
        public bool CanCarryMorePotions() => GetPotionCount() < MaxTotalPotions;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            if (starterWeapon != null && !_equipped.ContainsKey(EquipSlot.Weapon))
                _equipped[EquipSlot.Weapon] = starterWeapon;
            if (starterPotion != null && slots.Count == 0)
                slots.Add(new InventorySlot { item = starterPotion, count = 2 });
        }

        private void Start()
        {
            GameEvents.RaiseEquipmentChanged();
            GameEvents.RaiseInventoryChanged();
        }

        private void Update()
        {
            if (_potionCooldownTimer > 0f)
                _potionCooldownTimer = Mathf.Max(0f, _potionCooldownTimer - Time.deltaTime);
            if (Input.GetKeyDown(KeyCode.H) || VirtualInput.ConsumePotionPressed())
                UseQuickPotion();
        }

        public void ConfigureStarters(EquipmentItemSO weapon, EquipmentItemSO potion)
        {
            starterWeapon = weapon;
            starterPotion = potion;
            if (starterWeapon != null && !_equipped.ContainsKey(EquipSlot.Weapon))
                _equipped[EquipSlot.Weapon] = starterWeapon;
        }

        public EquipmentItemSO GetEquipped(EquipSlot slot)
        {
            return _equipped.TryGetValue(slot, out var item) ? item : null;
        }

        public void ApplySavedState(EquipmentItemSO weapon, EquipmentItemSO armor, EquipmentItemSO accessory, List<InventorySlot> newSlots)
        {
            _equipped.Clear();
            if (weapon != null) _equipped[EquipSlot.Weapon] = weapon;
            if (armor != null) _equipped[EquipSlot.Armor] = armor;
            if (accessory != null) _equipped[EquipSlot.Accessory] = accessory;

            slots.Clear();
            if (newSlots != null)
            {
                foreach (var s in newSlots)
                {
                    if (s != null && s.item != null && s.count > 0)
                        slots.Add(new InventorySlot { item = s.item, count = s.count });
                }
            }
            GameEvents.RaiseEquipmentChanged();
            GameEvents.RaiseInventoryChanged();
        }

        public IEnumerable<EquipmentItemSO> GetEquippedItems() => _equipped.Values;

        public int GetPotionCount()
        {
            int total = 0;
            foreach (var s in slots)
                if (s.item != null && s.item.slot == EquipSlot.Consumable)
                    total += s.count;
            return total;
        }

        public void AddItem(EquipmentItemSO item, int count = 1)
        {
            if (item == null || count <= 0) return;

            if (item.slot == EquipSlot.Consumable)
            {
                int room = MaxTotalPotions - GetPotionCount();
                if (room <= 0) return;
                count = Mathf.Min(count, room);
                foreach (var s in slots)
                {
                    if (s.item == item)
                    {
                        s.count += count;
                        GameEvents.RaiseInventoryChanged();
                        return;
                    }
                }
            }

            slots.Add(new InventorySlot { item = item, count = count });
            GameEvents.RaiseInventoryChanged();
        }

        public bool EquipOrUse(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= slots.Count)
                return false;

            var entry = slots[slotIndex];
            if (entry == null || entry.item == null)
                return false;

            EquipmentItemSO item = entry.item;
            if (item.slot == EquipSlot.Consumable)
            {
                if (_potionCooldownTimer > 0f)
                {
                    GameEvents.RaiseBannerMessage($"药水调息中 ({_potionCooldownTimer:0.1}s)");
                    return false;
                }
                _potionCooldownTimer = PotionCooldownDuration;
                _health?.Heal(item.healAmount);
                entry.count--;
                if (entry.count <= 0)
                    slots.RemoveAt(slotIndex);
                GameEvents.RaiseInventoryChanged();
                return true;
            }

            _equipped.TryGetValue(item.slot, out var previous);
            _equipped[item.slot] = item;
            slots.RemoveAt(slotIndex);
            if (previous != null)
                slots.Add(new InventorySlot { item = previous, count = 1 });

            GameEvents.RaiseEquipmentChanged();
            GameEvents.RaiseInventoryChanged();
            return true;
        }

        public bool UseQuickPotion()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].item != null && slots[i].item.slot == EquipSlot.Consumable)
                    return EquipOrUse(i);
            }
            return false;
        }
        public void RefillMinimumPotionAtShrine()
        {
            if (starterPotion != null && GetPotionCount() < 1)
                AddItem(starterPotion, 1);
        }
    }
}
