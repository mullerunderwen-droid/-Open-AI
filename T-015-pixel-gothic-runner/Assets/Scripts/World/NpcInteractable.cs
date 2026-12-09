using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Progression;

namespace GothicRunner.World
{
    public class NpcInteractable : MonoBehaviour
    {
        public string persistentId;
        public string npcName = "被困学者";
        public bool isBelltowerScholar;
        public EquipmentItemSO rewardWeapon;
        private bool _interacted;

        public bool IsUsed => _interacted;

        public void MarkUsedFromSave()
        {
            _interacted = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_interacted || !other.CompareTag("Player")) return;
            _interacted = true;

            if (isBelltowerScholar)
            {
                other.GetComponent<PlayerProgression>()?.GrantScholarBlessing();
                if (rewardWeapon != null)
                    other.GetComponent<InventoryEquipmentManager>()?.AddItem(rewardWeapon, 1);
                Object.FindFirstObjectByType<QuestManager>()?.MarkScholarRescued();
                GameEvents.RaiseSfxRequested(SfxId.LevelUp);
                GameEvents.RaiseBannerMessage($"解救了{npcName}！获得月影太刀与对 Boss 伤害 +15% 祝福");
            }
            else
            {
                GameEvents.RaiseBannerMessage($"{npcName}：前方庭院被亡灵占据，试试蹬墙跳登上钟楼！");
            }
        }
    }
}
