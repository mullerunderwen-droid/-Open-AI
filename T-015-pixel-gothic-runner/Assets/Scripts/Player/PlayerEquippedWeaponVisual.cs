using System;
using System.Collections.Generic;
using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.Progression;

namespace GothicRunner.Player
{
    [Serializable]
    public struct WeaponVisualEntry
    {
        public string itemId;
        public Sprite sprite;
    }

    /// <summary>
    /// Renders the currently equipped weapon directly in the hero's hand, switching appearance
    /// immediately on equip and animating per-weapon-class swings, thrusts, casts, recoil & charge glow.
    /// </summary>
    public class PlayerEquippedWeaponVisual : MonoBehaviour
    {
        public List<WeaponVisualEntry> weaponVisuals = new List<WeaponVisualEntry>();

        private InventoryEquipmentManager _inventory;
        private PlayerMotor2D _motor;
        private PlayerCombat _combat;
        private Transform _mount;
        private SpriteRenderer _sr;
        private readonly Dictionary<string, Sprite> _spriteMap = new Dictionary<string, Sprite>();
        private string _currentWeaponId = "";
        private float _swingImpulse;
        private float _swingDuration = 0.18f;
        private int _swingStep = 1;
        private WeaponClass _currentClass = WeaponClass.Sword;

        public string CurrentEquippedWeaponId => _currentWeaponId;
        public Sprite CurrentWeaponSprite => _sr != null ? _sr.sprite : null;

        private void Awake()
        {
            _inventory = GetComponent<InventoryEquipmentManager>();
            _motor = GetComponent<PlayerMotor2D>();
            _combat = GetComponent<PlayerCombat>();

            foreach (var e in weaponVisuals)
                if (!string.IsNullOrEmpty(e.itemId) && e.sprite != null)
                    _spriteMap[e.itemId] = e.sprite;

            var mountGo = new GameObject("EquippedWeaponMount");
            mountGo.transform.SetParent(transform, false);
            mountGo.transform.localPosition = new Vector3(0.32f, 0.88f, 0f);
            _mount = mountGo.transform;

            _sr = mountGo.AddComponent<SpriteRenderer>();
            _sr.sortingLayerName = "Actors";
            _sr.sortingOrder = 12;
        }

        private void OnEnable()
        {
            GameEvents.OnEquipmentChanged += RefreshWeaponSprite;
        }

        private void OnDisable()
        {
            GameEvents.OnEquipmentChanged -= RefreshWeaponSprite;
        }

        private void Start()
        {
            RefreshWeaponSprite();
        }

        public void TriggerAttackMotion(WeaponClass cls, int step, bool isHeavy)
        {
            _currentClass = cls;
            _swingStep = step;
            _swingDuration = isHeavy ? 0.28f : (cls == WeaponClass.Dagger ? 0.12f : 0.19f);
            _swingImpulse = _swingDuration;
        }

        public void RefreshWeaponSprite()
        {
            if (_inventory == null) _inventory = GetComponent<InventoryEquipmentManager>();
            var w = _inventory != null ? _inventory.GetEquipped(EquipSlot.Weapon) : null;
            _currentWeaponId = w != null ? w.itemId : "";
            _currentClass = PlayerCombat.ResolveWeaponClass(w);

            if (_sr == null) return;
            if (w != null && _spriteMap.TryGetValue(w.itemId, out var customSp) && customSp != null)
            {
                _sr.sprite = customSp;
                _sr.enabled = true;
            }
            else if (w != null && w.icon != null)
            {
                _sr.sprite = w.icon;
                _sr.enabled = true;
            }
            else
            {
                _sr.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (_mount == null || _sr == null || !_sr.enabled) return;

            float dt = Time.deltaTime;
            float baseX = _currentClass == WeaponClass.Crossbow ? 0.34f : 0.22f;
            float baseY = _currentClass == WeaponClass.Staff ? 0.80f : 0.68f;
            float baseAngle = _currentClass switch
            {
                WeaponClass.Crossbow => 0f,
                WeaponClass.Staff => -12f,
                WeaponClass.Dagger => -38f,
                WeaponClass.Katana => -28f,
                WeaponClass.Axe => -22f,
                _ => -26f
            };
            float scale = _currentClass switch
            {
                WeaponClass.Axe => 1.02f,
                WeaponClass.Staff => 0.98f,
                WeaponClass.Dagger => 0.72f,
                WeaponClass.Crossbow => 0.84f,
                _ => 0.90f
            };

            float charge = VirtualInput.AttackChargeProgress;
            float bobY = Mathf.Sin(Time.time * 5.5f) * 0.03f;
            float offsetX = 0f;
            float offsetY = bobY;
            float angle = baseAngle;

            if (_swingImpulse > 0f)
            {
                _swingImpulse = Mathf.Max(0f, _swingImpulse - dt);
                float p = 1f - (_swingImpulse / Mathf.Max(0.05f, _swingDuration));
                switch (_currentClass)
                {
                    case WeaponClass.Crossbow:
                        offsetX = -0.18f * (1f - p);
                        angle = 12f * (1f - p);
                        break;
                    case WeaponClass.Staff:
                        offsetX = 0.24f * Mathf.Sin(p * Mathf.PI);
                        offsetY += 0.16f * Mathf.Sin(p * Mathf.PI);
                        angle = Mathf.Lerp(24f, -35f, p);
                        break;
                    case WeaponClass.Dagger:
                        offsetX = 0.36f * Mathf.Sin(p * Mathf.PI * 2f);
                        angle = (_swingStep % 2 == 0 ? 1f : -1f) * Mathf.Lerp(65f, -110f, p);
                        break;
                    case WeaponClass.Katana:
                        offsetX = 0.42f * Mathf.Sin(p * Mathf.PI);
                        angle = _swingStep == 2 ? Mathf.Lerp(-120f, 55f, p) : Mathf.Lerp(70f, -125f, p);
                        break;
                    case WeaponClass.Axe:
                        offsetX = 0.32f * Mathf.Sin(p * Mathf.PI);
                        angle = Mathf.Lerp(105f, -135f, p);
                        break;
                    default: // Sword
                        offsetX = (_swingStep == 3 ? 0.48f : 0.30f) * Mathf.Sin(p * Mathf.PI);
                        angle = _swingStep == 3 ? -88f : (_swingStep == 2 ? Mathf.Lerp(-110f, 48f, p) : Mathf.Lerp(78f, -122f, p));
                        break;
                }
                _sr.color = Color.white;
            }
            else if (charge > 0.05f)
            {
                offsetX = -0.14f * charge;
                offsetY += 0.10f * charge;
                angle = baseAngle + 42f * charge;
                _sr.color = Color.Lerp(Color.white, new Color(1f, 0.85f, 0.35f, 1f), charge);
            }
            else
            {
                _sr.color = Color.white;
            }

            _mount.localPosition = new Vector3(baseX + offsetX, baseY + offsetY, 0f);
            _mount.localRotation = Quaternion.Euler(0f, 0f, angle);
            _mount.localScale = Vector3.one * scale;
        }
    }
}
