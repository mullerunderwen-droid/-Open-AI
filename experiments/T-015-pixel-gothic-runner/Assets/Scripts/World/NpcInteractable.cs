using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Progression;
using GothicRunner.Player;

namespace GothicRunner.World
{
    public class NpcInteractable : MonoBehaviour
    {
        public string persistentId;
        public string npcName = "被困学者";
        public bool isBelltowerScholar;
        public bool isBlacksmith;
        public EquipmentItemSO rewardWeapon;
        public EquipmentItemSO bonusPotion;
        private bool _interacted;

        public bool IsUsed => _interacted;

        public void MarkUsedFromSave()
        {
            _interacted = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;

            if (isBlacksmith)
            {
                var ph = other.GetComponent<PlayerHealth>();
                var inv = other.GetComponent<InventoryEquipmentManager>();
                if (ph != null) ph.Heal(ph.MaxHp);
                if (!_interacted)
                {
                    _interacted = true;
                    if (rewardWeapon != null) inv?.AddItem(rewardWeapon, 1);
                    if (bonusPotion != null) inv?.AddItem(bonusPotion, 2);
                    GameEvents.RaiseSfxRequested(SfxId.LevelUp);
                    string gearMsg = rewardWeapon != null ? $"获赠【{rewardWeapon.itemName}】({rewardWeapon.GetCompactStatsText()})" : "装备已锻造";
                    GameEvents.RaiseBannerMessage($"{npcName}：{gearMsg}，已补满生命与秘药！");
                }
                else
                {
                    if (bonusPotion != null && inv != null && inv.GetPotionCount() < 3)
                        inv.AddItem(bonusPotion, 3 - inv.GetPotionCount());
                    GameEvents.RaiseBannerMessage($"{npcName}：炉火常燃！已为你补满生命与秘药");
                }
                return;
            }

            if (_interacted) return;
            _interacted = true;

            if (isBelltowerScholar)
            {
                other.GetComponent<PlayerProgression>()?.GrantScholarBlessing();
                if (rewardWeapon != null)
                    other.GetComponent<InventoryEquipmentManager>()?.AddItem(rewardWeapon, 1);
                Object.FindFirstObjectByType<QuestManager>()?.MarkScholarRescued();
                GameEvents.RaiseSfxRequested(SfxId.LevelUp);
                string rewardInfo = rewardWeapon != null ? $"{rewardWeapon.itemName}({rewardWeapon.GetCompactStatsText()})" : "月影太刀";
                GameEvents.RaiseBannerMessage($"解救了{npcName}！获得 {rewardInfo} 与对 Boss 伤害 +15%");
            }
            else
            {
                GameEvents.RaiseBannerMessage($"{npcName}：短按连击、长按释放重击剑气，冲刺躲避可触发极限闪避！");
            }
        }
    }
}
