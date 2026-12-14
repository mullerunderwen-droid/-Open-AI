using UnityEngine;
using GothicRunner.Core;
using GothicRunner.AI;
using GothicRunner.Progression;

namespace GothicRunner.World
{
    public class LootChestInteractable : MonoBehaviour
    {
        public string persistentId;
        public EquipmentItemSO rewardItem;
        public bool isHiddenBelfryChest;

        [Header("Guarded Trial Lock (Harder Weapon Acquisition)")]
        public bool requireClearGuardians;
        public float guardianCheckRadius = 15f;

        private bool _opened;
        private bool _wasSealed;
        private float _checkTimer;
        private float _lockedMsgCooldown;
        private SpriteRenderer _sr;

        public bool IsUsed => _opened;
        public bool IsSealedByGuardians => requireClearGuardians && !_opened && CountLivingGuardians() > 0;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        private void Start()
        {
            if (requireClearGuardians && !_opened && CountLivingGuardians() > 0)
            {
                _wasSealed = true;
                ApplySealedVisual(true);
            }
        }

        private void Update()
        {
            if (_opened || !requireClearGuardians) return;
            _checkTimer -= Time.deltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = 0.25f;

            int alive = CountLivingGuardians();
            if (alive > 0)
            {
                _wasSealed = true;
                ApplySealedVisual(true);
            }
            else if (_wasSealed)
            {
                _wasSealed = false;
                ApplySealedVisual(false);
                GameEvents.RaiseSfxRequested(SfxId.LevelUp);
                GameEvents.RaiseBannerMessage("★ 附近守卫已肃清，封印秘宝宝箱已解锁！");
            }
        }

        private int CountLivingGuardians()
        {
            int count = 0;
            float rSq = guardianCheckRadius * guardianCheckRadius;
            Vector3 myPos = transform.position;
            foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (e == null || e.IsDeadState || !e.gameObject.activeInHierarchy) continue;
                Vector3 d = e.transform.position - myPos;
                if (d.x * d.x + d.y * d.y <= rSq)
                    count++;
            }
            return count;
        }

        private void ApplySealedVisual(bool sealedState)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) return;
            if (sealedState)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 4f);
                _sr.color = new Color(0.88f * pulse, 0.26f, 0.96f, 1f);
            }
            else
            {
                _sr.color = Color.white;
            }
        }

        public void MarkUsedFromSave()
        {
            _opened = true;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null)
                _sr.color = new Color(0.55f, 0.55f, 0.55f, 1f);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryInteract(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryInteract(other);
        }

        private void TryInteract(Collider2D other)
        {
            if (_opened || !other.CompareTag("Player")) return;

            if (requireClearGuardians)
            {
                int alive = CountLivingGuardians();
                if (alive > 0)
                {
                    if (Time.time >= _lockedMsgCooldown)
                    {
                        _lockedMsgCooldown = Time.time + 1.5f;
                        GameEvents.RaiseSfxRequested(SfxId.ParryClang);
                        GameEvents.RaiseBannerMessage($"【封印秘宝】附近仍有 {alive} 名守卫存活，全部击败后解封！");
                    }
                    return;
                }
            }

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

            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null)
                _sr.color = new Color(0.55f, 0.55f, 0.55f, 1f);

            GameEvents.RaiseSfxRequested(SfxId.ChestOpen);
            GameEvents.RaiseBannerMessage(rewardItem != null ? $"开启宝箱：【{rewardItem.itemName}】({rewardItem.GetCompactStatsText()})" : "开启宝箱！");
        }
    }
}
