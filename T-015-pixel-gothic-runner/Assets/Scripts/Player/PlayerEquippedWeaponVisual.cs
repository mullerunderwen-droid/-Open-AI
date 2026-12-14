using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.Progression;

namespace GothicRunner.Player
{
    /// <summary>
    /// Renders Claude Opus's authentic drawn weapon icon (EquipmentItemSO.icon) directly in the hero's hand,
    /// while swapping the hero's sprite sheet to Player_Sheet_Unarmed so the baked-in default sword NEVER overlaps!
    /// </summary>
    public class PlayerEquippedWeaponVisual : MonoBehaviour
    {
        [Header("Unarmed Hero Frames (No Baked-in Default Sword)")]
        public Sprite[] unarmedIdleFrames;
        public Sprite[] unarmedRunFrames;
        public Sprite[] unarmedJumpFrames;
        public Sprite[] unarmedFallFrames;
        public Sprite[] unarmedDashFrames;
        public Sprite[] unarmedHitFrames;
        public Sprite[] unarmedAttack1Frames;
        public Sprite[] unarmedAttack2Frames;
        public Sprite[] unarmedAttack3Frames;
        public Sprite[] unarmedHeavyAttackFrames;

        private InventoryEquipmentManager _inventory;
        private PlayerMotor2D _motor;
        private PlayerCombat _combat;
        private SpriteRenderer _heroSr;
        private Transform _mount;
        private SpriteRenderer _sr;

        private Sprite[] _defaultIdle, _defaultRun, _defaultJump, _defaultFall, _defaultDash, _defaultHit;
        private Sprite[] _defaultAtk1, _defaultAtk2, _defaultAtk3, _defaultHeavy;
        private bool _usingUnarmedBody;

        private string _currentWeaponId = "";
        private Color _weaponBaseTint = Color.white;
        private float _swingImpulse;
        private float _swingDuration = 0.18f;
        private int _swingStep = 1;
        private WeaponClass _currentClass = WeaponClass.Sword;

        public string CurrentEquippedWeaponId => _currentWeaponId;
        public Sprite CurrentWeaponSprite => _sr != null ? _sr.sprite : null;
        public bool IsUsingUnarmedBody => _usingUnarmedBody;

        private void Awake()
        {
            _inventory = GetComponent<InventoryEquipmentManager>();
            _motor = GetComponent<PlayerMotor2D>();
            _combat = GetComponent<PlayerCombat>();
            _heroSr = GetComponent<SpriteRenderer>();

            if (_motor != null)
            {
                _defaultIdle = _motor.idleFrames;
                _defaultRun = _motor.runFrames;
                _defaultJump = _motor.jumpFrames;
                _defaultFall = _motor.fallFrames;
                _defaultDash = _motor.dashFrames;
                _defaultHit = _motor.hitFrames;
            }
            if (_combat != null)
            {
                _defaultAtk1 = _combat.attack1Frames;
                _defaultAtk2 = _combat.attack2Frames;
                _defaultAtk3 = _combat.attack3Frames;
                _defaultHeavy = _combat.heavyAttackFrames;
            }

            var mountGo = new GameObject("EquippedWeaponMount");
            mountGo.transform.SetParent(transform, false);
            mountGo.transform.localPosition = new Vector3(0.32f, 0.66f, 0f);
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

        private void ApplyBodySheet(bool unarmed)
        {
            bool hasUnarmed = unarmedIdleFrames != null && unarmedIdleFrames.Length > 0 && unarmedIdleFrames[0] != null;
            bool targetUnarmed = unarmed && hasUnarmed;
            if (_usingUnarmedBody == targetUnarmed && !targetUnarmed) return;
            _usingUnarmedBody = targetUnarmed;

            if (_motor != null)
            {
                _motor.idleFrames = targetUnarmed ? unarmedIdleFrames : _defaultIdle;
                _motor.runFrames = targetUnarmed ? unarmedRunFrames : _defaultRun;
                _motor.jumpFrames = targetUnarmed ? unarmedJumpFrames : _defaultJump;
                _motor.fallFrames = targetUnarmed ? unarmedFallFrames : _defaultFall;
                _motor.dashFrames = targetUnarmed ? unarmedDashFrames : _defaultDash;
                _motor.hitFrames = targetUnarmed ? unarmedHitFrames : _defaultHit;
            }
            if (_combat != null)
            {
                _combat.attack1Frames = targetUnarmed ? unarmedAttack1Frames : _defaultAtk1;
                _combat.attack2Frames = targetUnarmed ? unarmedAttack2Frames : _defaultAtk2;
                _combat.attack3Frames = targetUnarmed ? unarmedAttack3Frames : _defaultAtk3;
                _combat.heavyAttackFrames = targetUnarmed ? unarmedHeavyAttackFrames : _defaultHeavy;
            }
            if (_heroSr != null && _motor != null && _motor.idleFrames != null && _motor.idleFrames.Length > 0 && _motor.idleFrames[0] != null)
            {
                _heroSr.sprite = _motor.idleFrames[0];
            }
        }

        public void RefreshWeaponSprite()
        {
            if (_inventory == null) _inventory = GetComponent<InventoryEquipmentManager>();
            var w = _inventory != null ? _inventory.GetEquipped(EquipSlot.Weapon) : null;
            _currentWeaponId = w != null ? w.itemId : "";
            _currentClass = PlayerCombat.ResolveWeaponClass(w);

            // Subtle rarity glaze only for tier-2/3 variants that share an Opus base icon
            _weaponBaseTint = _currentWeaponId switch
            {
                "Item_IronWoodAxe" => new Color(0.84f, 0.78f, 0.72f, 1f),
                "Item_ApprenticeStaff" => new Color(0.76f, 0.80f, 0.92f, 1f),
                "Item_TemplarSword" => new Color(0.88f, 0.92f, 1f, 1f),
                "Item_SteelCrossbow" => new Color(0.82f, 0.88f, 0.96f, 1f),
                "Item_VoidDagger" => new Color(0.78f, 0.58f, 1f, 1f),
                "Item_AstralKatana" => new Color(0.66f, 0.86f, 1f, 1f),
                "Item_FrostArchStaff" => new Color(0.56f, 0.90f, 1f, 1f),
                "Item_CrimsonKatana" => new Color(1f, 0.72f, 0.72f, 1f),
                "Item_PlagueCleaver" => new Color(0.76f, 1f, 0.80f, 1f),
                "Item_AbyssalStaff" => new Color(0.86f, 0.72f, 1f, 1f),
                "Item_EclipseGreatsword" => new Color(1f, 0.88f, 0.68f, 1f),
                "Item_FrostfangDagger" => new Color(0.68f, 0.94f, 1f, 1f),
                "Item_OssuaryRepeater" => new Color(0.74f, 0.90f, 1f, 1f),
                "Item_AshenHalberdAxe" => new Color(1f, 0.66f, 0.50f, 1f),
                "Item_SovereignFlameBlade" => new Color(1f, 0.84f, 0.45f, 1f),
                _ => Color.white
            };

            if (_sr == null) return;
            if (w != null && w.icon != null)
            {
                // Always use Claude Opus's exact bag weapon icon AND strip baked-in default sword from hero body!
                ApplyBodySheet(true);
                _sr.sprite = w.icon;
                _sr.color = _weaponBaseTint;
                _sr.enabled = true;
            }
            else
            {
                ApplyBodySheet(false);
                _sr.sprite = null;
                _sr.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (_mount == null || _sr == null || !_sr.enabled) return;

            float dt = Time.deltaTime;
            // All Opus Icons_Sheet weapons point +45° (bottom-left grip -> top-right tip).
            float baseX = _currentClass == WeaponClass.Crossbow ? 0.38f : (_currentClass == WeaponClass.Dagger ? 0.28f : 0.33f);
            float baseY = _currentClass == WeaponClass.Staff ? 0.74f : (_currentClass == WeaponClass.Dagger ? 0.60f : 0.66f);
            float baseAngle = _currentClass switch
            {
                WeaponClass.Crossbow => -45f, // Points straight forward horizontally!
                WeaponClass.Staff => -12f,
                WeaponClass.Dagger => -28f,
                WeaponClass.Katana => -18f,
                WeaponClass.Axe => -16f,
                _ => -20f
            };
            float scale = _currentClass switch
            {
                WeaponClass.Axe => 0.88f,
                WeaponClass.Staff => 0.90f,
                WeaponClass.Dagger => 0.62f,
                WeaponClass.Crossbow => 0.74f,
                WeaponClass.Katana => 0.84f,
                _ => (_currentWeaponId == "Item_EclipseGreatsword" || _currentWeaponId == "Item_SovereignFlameBlade") ? 0.92f : 0.78f
            };

            float charge = VirtualInput.AttackChargeProgress;
            float bobY = Mathf.Sin(Time.time * 5.2f) * 0.025f;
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
                        offsetX = -0.14f * (1f - p);
                        angle = baseAngle + 10f * (1f - p);
                        break;
                    case WeaponClass.Staff:
                        offsetX = 0.20f * Mathf.Sin(p * Mathf.PI);
                        offsetY += 0.14f * Mathf.Sin(p * Mathf.PI);
                        angle = baseAngle + Mathf.Lerp(20f, -26f, p);
                        break;
                    case WeaponClass.Dagger:
                        offsetX = 0.30f * Mathf.Sin(p * Mathf.PI * 2f);
                        angle = baseAngle + (_swingStep % 2 == 0 ? 1f : -1f) * Mathf.Lerp(55f, -95f, p);
                        break;
                    case WeaponClass.Katana:
                        offsetX = 0.34f * Mathf.Sin(p * Mathf.PI);
                        angle = baseAngle + (_swingStep == 2 ? Mathf.Lerp(-95f, 45f, p) : Mathf.Lerp(62f, -108f, p));
                        break;
                    case WeaponClass.Axe:
                        offsetX = 0.26f * Mathf.Sin(p * Mathf.PI);
                        angle = baseAngle + Mathf.Lerp(85f, -118f, p);
                        break;
                    default: // Sword
                        offsetX = (_swingStep == 3 ? 0.40f : 0.24f) * Mathf.Sin(p * Mathf.PI);
                        angle = _swingStep == 3 ? -45f : baseAngle + (_swingStep == 2 ? Mathf.Lerp(-85f, 42f, p) : Mathf.Lerp(65f, -105f, p));
                        break;
                }
                _sr.color = _weaponBaseTint;
            }
            else if (charge > 0.05f)
            {
                offsetX = -0.10f * charge;
                offsetY += 0.08f * charge;
                angle = baseAngle + 34f * charge;
                _sr.color = Color.Lerp(_weaponBaseTint, new Color(1f, 0.88f, 0.42f, 1f), charge);
            }
            else
            {
                _sr.color = _weaponBaseTint;
            }

            _mount.localPosition = new Vector3(baseX + offsetX, baseY + offsetY, 0f);
            _mount.localRotation = Quaternion.Euler(0f, 0f, angle);
            _mount.localScale = Vector3.one * scale;
        }
    }
}
