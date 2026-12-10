using UnityEngine;

namespace GothicRunner.Core
{
    /// <summary>
    /// Cross-platform virtual input state shared between MobileTouchControlsUI, RuntimeSmokeVerifier,
    /// and PlayerMotor2D / PlayerCombat / InventoryWindowUI.
    /// </summary>
    public static class VirtualInput
    {
        public static float HorizontalAxis { get; set; }
        public static bool DownHeld { get; set; }
        public static bool JumpPressed { get; set; }
        public static bool JumpReleased { get; set; }
        public static bool DropPressed { get; set; }
        public static bool DashPressed { get; set; }
        public static bool LightAttackPressed { get; set; }
        public static bool HeavyAttackPressed { get; set; }
        public static bool AttackPointerDown { get; set; }
        public static bool AttackPointerHeld { get; set; }
        public static bool AttackPointerUp { get; set; }
        public static float AttackChargeProgress { get; set; }
        public static float HeavyCooldownProgress { get; set; }
        public static bool ParryPressed { get; set; }
        public static bool PotionPressed { get; set; }
        public static bool InventoryPressed { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll()
        {
            HorizontalAxis = 0f;
            DownHeld = false;
            JumpPressed = false;
            JumpReleased = false;
            DropPressed = false;
            DashPressed = false;
            LightAttackPressed = false;
            HeavyAttackPressed = false;
            AttackPointerDown = false;
            AttackPointerHeld = false;
            AttackPointerUp = false;
            AttackChargeProgress = 0f;
            HeavyCooldownProgress = 0f;
            ParryPressed = false;
            PotionPressed = false;
            InventoryPressed = false;
        }

        public static bool ConsumeJumpPressed() { bool v = JumpPressed; JumpPressed = false; return v; }
        public static bool ConsumeJumpReleased() { bool v = JumpReleased; JumpReleased = false; return v; }
        public static bool ConsumeDropPressed() { bool v = DropPressed; DropPressed = false; return v; }
        public static bool ConsumeDashPressed() { bool v = DashPressed; DashPressed = false; return v; }
        public static bool ConsumeLightAttackPressed() { bool v = LightAttackPressed; LightAttackPressed = false; return v; }
        public static bool ConsumeHeavyAttackPressed() { bool v = HeavyAttackPressed; HeavyAttackPressed = false; return v; }
        public static bool ConsumeAttackPointerDown() { bool v = AttackPointerDown; AttackPointerDown = false; return v; }
        public static bool ConsumeAttackPointerUp() { bool v = AttackPointerUp; AttackPointerUp = false; return v; }
        public static bool ConsumeParryPressed() { bool v = ParryPressed; ParryPressed = false; return v; }
        public static bool ConsumePotionPressed() { bool v = PotionPressed; PotionPressed = false; return v; }
        public static bool ConsumeInventoryPressed() { bool v = InventoryPressed; InventoryPressed = false; return v; }
    }
}
