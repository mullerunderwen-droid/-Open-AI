using System;
using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.Progression;

namespace GothicRunner.Player
{
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] private int currentHp = 72;
        [SerializeField] private Vector3 checkpointPosition = new Vector3(4f, 2f, 0f);

        private PlayerMotor2D _motor;
        private PlayerCombat _combat;
        private PlayerProgression _progression;
        private SpriteRimAndFlash _rim;
        private Rigidbody2D _rb;
        private int _lastMaxHp = 72;

        public int CurrentHp => currentHp;
        public int MaxHp => _progression != null ? _progression.Stats.maxHp : 72;
        public Vector3 CheckpointPosition => checkpointPosition;

        public void ApplySavedState(int hp, Vector3 pos, Vector3 checkpoint)
        {
            _combat?.CancelAttackState();
            checkpointPosition = checkpoint;
            transform.position = pos;
            if (_rb != null) _rb.linearVelocity = Vector2.zero;
            _lastMaxHp = MaxHp;
            currentHp = Mathf.Clamp(hp, 1, _lastMaxHp);
            GameEvents.RaisePlayerHealthChanged(currentHp, _lastMaxHp);
        }

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor2D>();
            _combat = GetComponent<PlayerCombat>();
            _progression = GetComponent<PlayerProgression>();
            _rim = GetComponent<SpriteRimAndFlash>();
            _rb = GetComponent<Rigidbody2D>();
            checkpointPosition = transform.position;
        }

        private void OnEnable()
        {
            GameEvents.OnStatsChanged += HandleStatsChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnStatsChanged -= HandleStatsChanged;
        }

        private void Start()
        {
            _lastMaxHp = MaxHp;
            currentHp = _lastMaxHp;
            GameEvents.RaisePlayerHealthChanged(currentHp, _lastMaxHp);
        }

        public void SetCheckpoint(Vector3 pos)
        {
            checkpointPosition = pos;
        }

        public void Heal(int amount)
        {
            if (amount <= 0) return;
            currentHp = Mathf.Min(MaxHp, currentHp + amount);
            GameEvents.RaisePlayerHealthChanged(currentHp, MaxHp);
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (_combat != null && _combat.TryParryIncoming(info))
                return false;

            if (_motor != null && _motor.IsInvulnerable)
                return false;

            int def = _progression != null ? _progression.Stats.defense : 0;
            bool axeHyperArmor = _combat != null && _combat.HasAxeHyperArmor;
            float raw = Mathf.Max(5f, info.amount - def * 0.50f);
            if (axeHyperArmor) raw *= 0.65f; // Berserker hyper-armor: 35% DR + uninterruptible swing!
            int dmg = Mathf.RoundToInt(raw);

            currentHp = Mathf.Max(0, currentHp - dmg);
            if (!axeHyperArmor)
            {
                _combat?.CancelAttackState();
                _combat?.ResetCombo();
                _motor?.TriggerHitStagger(0.24f);
                if (_rb != null && info.knockback.sqrMagnitude > 0.01f)
                    _rb.linearVelocity = new Vector2(info.knockback.x, Mathf.Max(3.5f, info.knockback.y));
            }
            else
            {
                GameEvents.RaiseBannerMessage("重斧霸体硬扛！减伤 35%");
            }
            _motor?.GrantInvulnerability(0.50f);
            _rim?.TriggerHitFlash(0.11f);

            info.amount = dmg;
            GameEvents.RaiseDamageDealt(info, gameObject);
            GameEvents.RaisePlayerHealthChanged(currentHp, MaxHp);
            GameEvents.RaiseScreenShakeRequested(0.28f);
            GameEvents.RaiseHitstopRequested(0.045f);
            GameEvents.RaiseSfxRequested(SfxId.PlayerHurt);

            if (currentHp <= 0)
                RespawnAtCheckpoint();

            return true;
        }

        public void HandleAbyssFall(Vector3 safeGroundPos)
        {
            _combat?.CancelAttackState();
            currentHp = Mathf.Max(0, currentHp - 22);
            GameEvents.RaisePlayerHealthChanged(currentHp, MaxHp);
            GameEvents.RaiseSfxRequested(SfxId.PlayerHurt);
            if (currentHp <= 0)
            {
                RespawnAtCheckpoint();
                return;
            }
            transform.position = safeGroundPos + Vector3.up * 0.25f;
            if (_rb != null) _rb.linearVelocity = Vector2.zero;
            _motor?.GrantInvulnerability(0.8f);
            GameEvents.RaiseBannerMessage("失足坠落，已返回岸边");
        }

        public void RespawnAtCheckpoint()
        {
            _combat?.CancelAttackState();
            _motor?.ClearModalLocks();
            _combat?.ClearModalLocks();
            currentHp = MaxHp;
            transform.position = checkpointPosition;
            if (_rb != null)
                _rb.linearVelocity = Vector2.zero;
            _motor?.GrantInvulnerability(1.0f);
            GameEvents.RaisePlayerHealthChanged(currentHp, MaxHp);
            GameEvents.RaisePlayerRespawned();
            GameEvents.RaiseBannerMessage("已在圣坛重生");
        }

        private void HandleStatsChanged(RuntimeStats stats)
        {
            int delta = stats.maxHp - _lastMaxHp;
            _lastMaxHp = stats.maxHp;
            if (delta > 0)
                currentHp = Mathf.Min(stats.maxHp, currentHp + delta);
            else
                currentHp = Mathf.Min(stats.maxHp, currentHp);
            GameEvents.RaisePlayerHealthChanged(currentHp, stats.maxHp);
        }
    }
}
