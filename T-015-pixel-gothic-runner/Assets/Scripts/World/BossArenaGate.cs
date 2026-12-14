using System.Collections.Generic;
using UnityEngine;
using GothicRunner.Core;
using GothicRunner.AI;
using GothicRunner.UI;

namespace GothicRunner.World
{
    public class BossArenaGate : MonoBehaviour
    {
        public EnemyBase boss;
        public Collider2D leftLockWall;
        public Vector2 arenaCameraCenter = new Vector2(138f, 5.8f);

        [Header("Pre-Boss & Post-Boss Story Dialogues")]
        public string preBossDialogueId;
        public List<StoryDialogueLine> preBossDialogue = new List<StoryDialogueLine>();
        public string postBossDialogueId;
        public List<StoryDialogueLine> postBossDialogue = new List<StoryDialogueLine>();

        private bool _triggered;
        private bool _preDialoguePlayed;
        private bool _postDialoguePlayed;

        private void OnEnable()
        {
            GameEvents.OnBossDefeated += HandleBossDefeated;
            GameEvents.OnPlayerRespawned += HandlePlayerRespawned;
        }

        private void OnDisable()
        {
            GameEvents.OnBossDefeated -= HandleBossDefeated;
            GameEvents.OnPlayerRespawned -= HandlePlayerRespawned;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_triggered || !other.CompareTag("Player")) return;
            if (boss != null && boss.IsDeadState) return;
            _triggered = true;

            if (leftLockWall != null)
                leftLockWall.enabled = true;

            Camera.main?.GetComponent<CameraController2D>()?.LockToBossArena(arenaCameraCenter);

            var dlgUi = FindFirstObjectByType<StoryDialogueUI>();
            if (!_preDialoguePlayed && dlgUi != null && preBossDialogue != null && preBossDialogue.Count > 0)
            {
                _preDialoguePlayed = true;
                dlgUi.PlayDialogue(preBossDialogueId, preBossDialogue, true, () =>
                {
                    boss?.BeginEncounter();
                });
            }
            else
            {
                boss?.BeginEncounter();
            }
        }

        private void HandleBossDefeated()
        {
            if (leftLockWall != null)
                leftLockWall.enabled = false;
            Camera.main?.GetComponent<CameraController2D>()?.UnlockBossArena();

            var dlgUi = FindFirstObjectByType<StoryDialogueUI>();
            if (!_postDialoguePlayed && dlgUi != null && postBossDialogue != null && postBossDialogue.Count > 0)
            {
                _postDialoguePlayed = true;
                dlgUi.PlayDialogue(postBossDialogueId, postBossDialogue, false, null);
            }
        }

        private void HandlePlayerRespawned()
        {
            if (boss != null && boss.IsDeadState) return;
            _triggered = false;
            if (leftLockWall != null)
                leftLockWall.enabled = false;
            Camera.main?.GetComponent<CameraController2D>()?.UnlockBossArena();
            boss?.ResetEncounter();
        }
    }
}
