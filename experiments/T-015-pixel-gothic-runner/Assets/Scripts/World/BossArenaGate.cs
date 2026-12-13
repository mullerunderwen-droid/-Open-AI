using UnityEngine;
using GothicRunner.Core;
using GothicRunner.AI;

namespace GothicRunner.World
{
    public class BossArenaGate : MonoBehaviour
    {
        public EnemyBase boss;
        public Collider2D leftLockWall;
        public Vector2 arenaCameraCenter = new Vector2(138f, 5.8f);
        private bool _triggered;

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
            boss?.BeginEncounter();
        }

        private void HandleBossDefeated()
        {
            if (leftLockWall != null)
                leftLockWall.enabled = false;
            Camera.main?.GetComponent<CameraController2D>()?.UnlockBossArena();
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
