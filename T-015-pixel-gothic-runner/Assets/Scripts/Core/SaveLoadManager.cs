using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using GothicRunner.Player;
using GothicRunner.Progression;
using GothicRunner.World;
using GothicRunner.AI;

namespace GothicRunner.Core
{
    [Serializable]
    public class SavedInventoryEntry
    {
        public string itemId;
        public int count;
    }

    [Serializable]
    public class SaveSlotData
    {
        public bool hasData;
        public string sceneName;
        public string timestamp;
        public float playerX;
        public float playerY;
        public float checkpointX;
        public float checkpointY;
        public int currentHp;
        public int maxHp;
        public int level = 1;
        public int currentExp;
        public int skillPoints;
        public int mightPoints;
        public int vitalityPoints;
        public int agilityPoints;
        public bool scholarBlessing;
        public string weaponId;
        public string armorId;
        public string accessoryId;
        public List<SavedInventoryEntry> inventory = new List<SavedInventoryEntry>();
        public bool mainQuestCompleted;
        public bool scholarRescued;
        public bool hiddenChestOpened;
        public List<string> usedInteractableIds = new List<string>();
    }

    [Serializable]
    public class SaveFileContainer
    {
        public SaveSlotData[] slots = new SaveSlotData[3];
    }

    public class SaveLoadManager : MonoBehaviour
    {
        [SerializeField] private List<EquipmentItemSO> itemCatalog = new List<EquipmentItemSO>();

        public static bool BypassTitleOnNextLoad { get; set; }
        private static SaveSlotData _pendingLoadSlot;
        private static SaveSlotData _carryOverState;

        private SaveFileContainer _container = new SaveFileContainer();
        private readonly Dictionary<string, EquipmentItemSO> _catalogMap = new Dictionary<string, EquipmentItemSO>();

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "gothic_runner_saves_v1.json");

        public IReadOnlyList<EquipmentItemSO> ItemCatalog => itemCatalog;

        public void SetItemCatalog(List<EquipmentItemSO> items)
        {
            itemCatalog = items ?? new List<EquipmentItemSO>();
            RebuildCatalog();
        }

        private void Awake()
        {
            RebuildCatalog();
            LoadDiskContainer();
        }

        private void Start()
        {
            if (_pendingLoadSlot != null && _pendingLoadSlot.hasData)
            {
                var slot = _pendingLoadSlot;
                _pendingLoadSlot = null;
                StartCoroutine(ApplySlotAfterStart(slot));
            }
            else if (_carryOverState != null && _carryOverState.hasData)
            {
                var carry = _carryOverState;
                _carryOverState = null;
                StartCoroutine(ApplyCarryOverAfterStart(carry));
            }
            else
            {
                StartCoroutine(ApplyBaselineIfDirectChapterRoutine());
            }
        }

        private IEnumerator ApplyCarryOverAfterStart(SaveSlotData carry)
        {
            yield return null;
            ApplyCarryOverImmediate(carry);
            GameEvents.RaiseBannerMessage($"已继承 Lv.{carry.level} 等级与装备进入新章节！");
        }

        private IEnumerator ApplyBaselineIfDirectChapterRoutine()
        {
            yield return null;
            ApplyChapterBaselineLoadout(SceneManager.GetActiveScene().name);
        }

        private IEnumerator ApplySlotAfterStart(SaveSlotData slot)
        {
            yield return null;
            ApplySlotImmediate(slot);
            GameEvents.RaiseBannerMessage($"已读取存档 (Lv.{slot.level})");
        }

        private void RebuildCatalog()
        {
            _catalogMap.Clear();
            foreach (var it in itemCatalog)
                if (it != null && !string.IsNullOrEmpty(it.itemId))
                    _catalogMap[it.itemId] = it;
        }

        private void LoadDiskContainer()
        {
            try
            {
                if (File.Exists(SaveFilePath))
                {
                    string json = File.ReadAllText(SaveFilePath);
                    var loaded = JsonUtility.FromJson<SaveFileContainer>(json);
                    if (loaded != null && loaded.slots != null && loaded.slots.Length == 3)
                        _container = loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] Failed reading save file: {ex.Message}");
            }

            if (_container.slots == null || _container.slots.Length != 3)
                _container.slots = new SaveSlotData[3];
            for (int i = 0; i < 3; i++)
                if (_container.slots[i] == null)
                    _container.slots[i] = new SaveSlotData();
        }

        private void WriteDiskContainer()
        {
            try
            {
                File.WriteAllText(SaveFilePath, JsonUtility.ToJson(_container, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] Failed writing save file: {ex.Message}");
            }
        }

        public bool HasSlotData(int index)
        {
            return index >= 0 && index < 3 && _container.slots[index] != null && _container.slots[index].hasData;
        }

        public SaveSlotData GetSlotData(int index)
        {
            if (index < 0 || index >= 3) return null;
            return _container.slots[index];
        }

        public bool HasAnySave()
        {
            for (int i = 0; i < 3; i++)
                if (HasSlotData(i)) return true;
            return false;
        }

        public int GetLatestSlotIndex()
        {
            int best = -1;
            string bestTs = "";
            for (int i = 0; i < 3; i++)
            {
                if (!HasSlotData(i)) continue;
                string ts = _container.slots[i].timestamp ?? "";
                if (best < 0 || string.CompareOrdinal(ts, bestTs) >= 0)
                {
                    best = i;
                    bestTs = ts;
                }
            }
            return best;
        }

        public string GetSlotSummary(int index)
        {
            if (!HasSlotData(index)) return "空存档";
            var s = _container.slots[index];
            string prefix = s.sceneName switch
            {
                "Chapter1Scene" => "[第一章]",
                "Chapter2Scene" => "[第二章]",
                "Chapter3Scene" => "[第三章]",
                "Chapter4Scene" => "[第四章]",
                "Chapter5Scene" => "[第五章]",
                "DemoScene" => "[Demo]",
                _ => "[存档]"
            };
            return $"{prefix} Lv.{s.level} | HP {s.currentHp}/{s.maxHp} | {s.timestamp}";
        }

        public bool SaveToSlot(int index)
        {
            if (index < 0 || index >= 3) return false;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return false;

            var ph = player.GetComponent<PlayerHealth>();
            var prog = player.GetComponent<PlayerProgression>();
            var inv = player.GetComponent<InventoryEquipmentManager>();
            var qm = FindFirstObjectByType<QuestManager>();
            if (ph == null || prog == null || inv == null) return false;

            var qSnap = qm != null ? qm.GetSnapshot() : default;
            var data = new SaveSlotData
            {
                hasData = true,
                sceneName = SceneManager.GetActiveScene().name,
                timestamp = DateTime.Now.ToString("MM-dd HH:mm"),
                playerX = player.transform.position.x,
                playerY = player.transform.position.y,
                checkpointX = ph.CheckpointPosition.x,
                checkpointY = ph.CheckpointPosition.y,
                currentHp = ph.CurrentHp,
                maxHp = ph.MaxHp,
                level = prog.Level,
                currentExp = prog.CurrentExp,
                skillPoints = prog.SkillPoints,
                mightPoints = prog.MightPoints,
                vitalityPoints = prog.VitalityPoints,
                agilityPoints = prog.AgilityPoints,
                scholarBlessing = prog.HasScholarBlessing,
                weaponId = inv.GetEquipped(EquipSlot.Weapon)?.itemId ?? "",
                armorId = inv.GetEquipped(EquipSlot.Armor)?.itemId ?? "",
                accessoryId = inv.GetEquipped(EquipSlot.Accessory)?.itemId ?? "",
                mainQuestCompleted = qSnap.mainCompleted,
                scholarRescued = qSnap.scholarRescued,
                hiddenChestOpened = qSnap.hiddenChestOpened
            };

            foreach (var slot in inv.Slots)
            {
                if (slot != null && slot.item != null && slot.count > 0)
                    data.inventory.Add(new SavedInventoryEntry { itemId = slot.item.itemId, count = slot.count });
            }

            foreach (var chest in FindObjectsByType<LootChestInteractable>(FindObjectsSortMode.None))
                if (chest.IsUsed && !string.IsNullOrEmpty(chest.persistentId))
                    data.usedInteractableIds.Add(chest.persistentId);

            foreach (var npc in FindObjectsByType<NpcInteractable>(FindObjectsSortMode.None))
                if (npc.IsUsed && !string.IsNullOrEmpty(npc.persistentId))
                    data.usedInteractableIds.Add(npc.persistentId);

            _container.slots[index] = data;
            WriteDiskContainer();
            GameEvents.RaiseSfxRequested(SfxId.LevelUp);
            GameEvents.RaiseBannerMessage($"进度已保存至 存档位 {index + 1}");
            return true;
        }

        public bool LoadFromSlot(int index)
        {
            if (!HasSlotData(index)) return false;
            string json = JsonUtility.ToJson(_container.slots[index]);
            _pendingLoadSlot = JsonUtility.FromJson<SaveSlotData>(json);
            BypassTitleOnNextLoad = true;
            Time.timeScale = 1f;
            string targetScene = !string.IsNullOrEmpty(_pendingLoadSlot.sceneName)
                ? _pendingLoadSlot.sceneName
                : SceneManager.GetActiveScene().name;
            SceneManager.LoadScene(targetScene);
            return true;
        }

        public void TransitionToChapterWithCarryOver(string nextSceneName)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                var prog = player.GetComponent<PlayerProgression>();
                var inv = player.GetComponent<InventoryEquipmentManager>();
                var carry = new SaveSlotData
                {
                    hasData = true,
                    level = prog != null ? prog.Level : 1,
                    currentExp = prog != null ? prog.CurrentExp : 0,
                    skillPoints = prog != null ? prog.SkillPoints : 0,
                    mightPoints = prog != null ? prog.MightPoints : 0,
                    vitalityPoints = prog != null ? prog.VitalityPoints : 0,
                    agilityPoints = prog != null ? prog.AgilityPoints : 0,
                    scholarBlessing = prog != null && prog.HasScholarBlessing,
                    weaponId = inv != null ? inv.GetEquipped(EquipSlot.Weapon)?.itemId ?? "" : "",
                    armorId = inv != null ? inv.GetEquipped(EquipSlot.Armor)?.itemId ?? "" : "",
                    accessoryId = inv != null ? inv.GetEquipped(EquipSlot.Accessory)?.itemId ?? "" : ""
                };
                if (inv != null)
                {
                    foreach (var slot in inv.Slots)
                        if (slot != null && slot.item != null && slot.count > 0)
                            carry.inventory.Add(new SavedInventoryEntry { itemId = slot.item.itemId, count = slot.count });
                }
                _carryOverState = carry;
            }
            _pendingLoadSlot = null;
            BypassTitleOnNextLoad = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(nextSceneName);
        }

        private void ApplyCarryOverImmediate(SaveSlotData data)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null || data == null) return;
            var inv = player.GetComponent<InventoryEquipmentManager>();
            var prog = player.GetComponent<PlayerProgression>();
            var ph = player.GetComponent<PlayerHealth>();
            ApplyInventoryFromSave(inv, data);
            prog?.ApplySavedState(data.level, data.currentExp, data.skillPoints, data.mightPoints, data.vitalityPoints, data.agilityPoints, data.scholarBlessing);
            ph?.Heal(9999);
        }

        private void ApplyChapterBaselineLoadout(string sceneName)
        {
            if (sceneName != "Chapter2Scene" && sceneName != "Chapter3Scene" && sceneName != "Chapter4Scene" && sceneName != "Chapter5Scene") return;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;
            var prog = player.GetComponent<PlayerProgression>();
            var inv = player.GetComponent<InventoryEquipmentManager>();
            var ph = player.GetComponent<PlayerHealth>();
            if (prog == null || prog.Level > 1) return;

            if (sceneName == "Chapter2Scene")
            {
                prog.ApplySavedState(4, 0, 3, 2, 1, 0, false);
                if (inv != null)
                {
                    _catalogMap.TryGetValue("Item_Katana", out var w);
                    _catalogMap.TryGetValue("Item_IronHelmet", out var a);
                    _catalogMap.TryGetValue("Item_HealthPotion", out var pot);
                    var list = new List<InventorySlot>();
                    if (w != null) list.Add(new InventorySlot { item = w, count = 1 });
                    if (a != null) list.Add(new InventorySlot { item = a, count = 1 });
                    if (pot != null) list.Add(new InventorySlot { item = pot, count = 3 });
                    inv.ApplySavedState(w, a, null, list);
                }
            }
            else if (sceneName == "Chapter3Scene")
            {
                prog.ApplySavedState(8, 0, 6, 3, 2, 1, true);
                if (inv != null)
                {
                    _catalogMap.TryGetValue("Item_PlagueCleaver", out var w);
                    _catalogMap.TryGetValue("Item_WardenPlate", out var a);
                    _catalogMap.TryGetValue("Item_RubyRing", out var acc);
                    _catalogMap.TryGetValue("Item_EclipseElixir", out var pot);
                    var list = new List<InventorySlot>();
                    if (w != null) list.Add(new InventorySlot { item = w, count = 1 });
                    if (a != null) list.Add(new InventorySlot { item = a, count = 1 });
                    if (acc != null) list.Add(new InventorySlot { item = acc, count = 1 });
                    if (pot != null) list.Add(new InventorySlot { item = pot, count = 3 });
                    inv.ApplySavedState(w, a, acc, list);
                }
            }
            else if (sceneName == "Chapter4Scene")
            {
                prog.ApplySavedState(11, 0, 9, 4, 3, 2, true);
                if (inv != null)
                {
                    _catalogMap.TryGetValue("Item_AstralKatana", out var w);
                    _catalogMap.TryGetValue("Item_EclipseAegis", out var a);
                    _catalogMap.TryGetValue("Item_BloodchaliceRing", out var acc);
                    _catalogMap.TryGetValue("Item_EclipseElixir", out var pot);
                    var list = new List<InventorySlot>();
                    if (w != null) list.Add(new InventorySlot { item = w, count = 1 });
                    if (a != null) list.Add(new InventorySlot { item = a, count = 1 });
                    if (acc != null) list.Add(new InventorySlot { item = acc, count = 1 });
                    if (pot != null) list.Add(new InventorySlot { item = pot, count = 3 });
                    inv.ApplySavedState(w, a, acc, list);
                }
            }
            else if (sceneName == "Chapter5Scene")
            {
                prog.ApplySavedState(14, 0, 12, 5, 4, 3, true);
                if (inv != null)
                {
                    _catalogMap.TryGetValue("Item_BattleAxe", out var w);
                    _catalogMap.TryGetValue("Item_EclipseAegis", out var a);
                    _catalogMap.TryGetValue("Item_BloodchaliceRing", out var acc);
                    _catalogMap.TryGetValue("Item_EclipseElixir", out var pot);
                    var list = new List<InventorySlot>();
                    if (w != null) list.Add(new InventorySlot { item = w, count = 1 });
                    if (a != null) list.Add(new InventorySlot { item = a, count = 1 });
                    if (acc != null) list.Add(new InventorySlot { item = acc, count = 1 });
                    if (pot != null) list.Add(new InventorySlot { item = pot, count = 3 });
                    inv.ApplySavedState(w, a, acc, list);
                }
            }
            ph?.Heal(9999);
        }

        private void ApplyInventoryFromSave(InventoryEquipmentManager inv, SaveSlotData data)
        {
            if (inv == null) return;
            _catalogMap.TryGetValue(data.weaponId ?? "", out var w);
            _catalogMap.TryGetValue(data.armorId ?? "", out var a);
            _catalogMap.TryGetValue(data.accessoryId ?? "", out var acc);
            var list = new List<InventorySlot>();
            if (data.inventory != null)
            {
                foreach (var e in data.inventory)
                {
                    if (e != null && _catalogMap.TryGetValue(e.itemId ?? "", out var so))
                        list.Add(new InventorySlot { item = so, count = e.count });
                }
            }
            inv.ApplySavedState(w, a, acc, list);
        }

        public void SwitchModeScene(string targetScene)
        {
            _pendingLoadSlot = null;
            _carryOverState = null;
            BypassTitleOnNextLoad = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(targetScene);
        }

        public void StartNewGameFromBeginning()
        {
            _pendingLoadSlot = null;
            BypassTitleOnNextLoad = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void DeleteSlot(int index)
        {
            if (index < 0 || index >= 3) return;
            _container.slots[index] = new SaveSlotData();
            WriteDiskContainer();
        }

        public void ApplySlotImmediate(SaveSlotData data)
        {
            if (data == null || !data.hasData) return;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            var inv = player.GetComponent<InventoryEquipmentManager>();
            var prog = player.GetComponent<PlayerProgression>();
            var ph = player.GetComponent<PlayerHealth>();
            var qm = FindFirstObjectByType<QuestManager>();

            if (inv != null)
            {
                _catalogMap.TryGetValue(data.weaponId ?? "", out var w);
                _catalogMap.TryGetValue(data.armorId ?? "", out var a);
                _catalogMap.TryGetValue(data.accessoryId ?? "", out var acc);
                var list = new List<InventorySlot>();
                if (data.inventory != null)
                {
                    foreach (var e in data.inventory)
                    {
                        if (e != null && _catalogMap.TryGetValue(e.itemId ?? "", out var so))
                            list.Add(new InventorySlot { item = so, count = e.count });
                    }
                }
                inv.ApplySavedState(w, a, acc, list);
            }

            if (prog != null)
                prog.ApplySavedState(data.level, data.currentExp, data.skillPoints, data.mightPoints, data.vitalityPoints, data.agilityPoints, data.scholarBlessing);

            if (ph != null)
                ph.ApplySavedState(data.currentHp, new Vector3(data.playerX, data.playerY, 0f), new Vector3(data.checkpointX, data.checkpointY, 0f));

            if (qm != null)
                qm.ApplySavedState(data.mainQuestCompleted, data.scholarRescued, data.hiddenChestOpened);

            var usedSet = new HashSet<string>(data.usedInteractableIds ?? new List<string>());
            foreach (var chest in FindObjectsByType<LootChestInteractable>(FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(chest.persistentId) && usedSet.Contains(chest.persistentId))
                    chest.MarkUsedFromSave();

            foreach (var npc in FindObjectsByType<NpcInteractable>(FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(npc.persistentId) && usedSet.Contains(npc.persistentId))
                    npc.MarkUsedFromSave();

            if (data.mainQuestCompleted)
            {
                foreach (var b in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
                    if (b.isChapterFinalBoss) b.MarkDefeatedFromSave();
                foreach (var p in FindObjectsByType<ChapterTransitionPortal>(FindObjectsSortMode.None))
                    p.SetVisualState(true);
            }

            if (Camera.main != null)
                Camera.main.transform.position = new Vector3(data.playerX, Mathf.Max(3.5f, data.playerY + 1.8f), -10f);
        }
    }
}
