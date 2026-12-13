using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Progression;

namespace GothicRunner.World
{
    public class LootChestInteractable : MonoBehaviour
    {
        public string persistentId;
        public EquipmentItemSO rewardItem;
        public bool isHiddenBelfryChest;
        private bool _opened;

        public bool IsUsed => _opened;

        public void MarkUsedFromSave()
        {
            _opened = true;
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null)
                sr.color = new Color(0.55f, 0.55f, 0.55f, 1f);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_opened || !other.CompareTag("Player")) return;
            OpenChest(other.gameObject);
        }

        private void OpenChest(GameObject player)
        {
            _opened = true;
            var inv = player.GetComponent<InventoryEquipmentManager>();
            if (inv != null && rewardItem != null)
                inv.AddItem(rewardItem, 1);

            if (isHiddenBelfryChest)
                Object.FindFirstObjectByType<QuestManager>()?.MarkHiddenChestOpened();

            var sr = GetComponent<SpriteRenderer>();
            if (sr != null)
                sr.color = new Color(0.55f, 0.55f, 0.55f, 1f);

            GameEvents.RaiseSfxRequested(SfxId.ChestOpen);
            GameEvents.RaiseBannerMessage(rewardItem != null ? $"开启宝箱：【{rewardItem.itemName}】({rewardItem.GetCompactStatsText()})" : "开启宝箱！");
        }
    }
}
