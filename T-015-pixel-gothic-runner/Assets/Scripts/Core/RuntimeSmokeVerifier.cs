using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using GothicRunner.Player;
using GothicRunner.Combat;
using GothicRunner.Progression;
using GothicRunner.AI;
using GothicRunner.Audio;
using GothicRunner.UI;

namespace GothicRunner.Core
{
    /// <summary>
    /// Strict 15-point live gameplay, audio, jump, combat recovery, & save/load self-audit (--smoke-test only).
    /// </summary>
    public class RuntimeSmokeVerifier : MonoBehaviour
    {
        [Serializable]
        private class SmokeResult
        {
            public bool passed;
            public string sceneName;
            public bool groundedCheck;
            public bool allEnemiesGrounded;
            public bool oneWayStandAndDrop;
            public bool doubleJumpCheck;
            public bool observedDash;
            public bool observedEnemyDamage;
            public bool parryNegationCheck;
            public bool abyssRecovery;
            public bool uiClickSafetyCheck;
            public bool saveAndLoadCheck;
            public bool startMenuPresentCheck;
            public bool bgmAudioPlayingCheck;
            public bool singleTapJumpClearsCourtyardChest;
            public bool postHitAttackRecoveryCheck;
            public bool shortTapLightLongHoldHeavyCheck;
            public float courtyardJumpPeakY;
            public int playerLevel;
            public float playerStartY;
            public string mobileScreenshot;
            public string inventoryScreenshot;
            public string saveMenuScreenshot;
            public string error;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckForSmokeTestFlag()
        {
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase))
                {
                    var go = new GameObject("RuntimeSmokeVerifier");
                    DontDestroyOnLoad(go);
                    go.AddComponent<RuntimeSmokeVerifier>();
                    return;
                }
            }
        }

        private IEnumerator Start()
        {
            var res = new SmokeResult
            {
                sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
            };

            yield return new WaitForSeconds(0.9f);

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) { WriteAndQuit(res, "Player not found"); yield break; }

            var motor = player.GetComponent<PlayerMotor2D>();
            var combat = player.GetComponent<PlayerCombat>();
            var rb = player.GetComponent<Rigidbody2D>();
            var prog = player.GetComponent<PlayerProgression>();
            var health = player.GetComponent<PlayerHealth>();
            var audio = FindFirstObjectByType<AudioManager>();
            var touchUi = FindFirstObjectByType<MobileTouchControlsUI>();
            var invUi = FindFirstObjectByType<InventoryWindowUI>();
            var saveMenuUi = FindFirstObjectByType<StartAndSaveMenuUI>();
            var saveMgr = FindFirstObjectByType<SaveLoadManager>();

            if (motor == null || combat == null || rb == null || prog == null || health == null || audio == null)
            {
                WriteAndQuit(res, "Missing core components");
                yield break;
            }

            // 1 & 2. Ground & enemy stability
            res.playerStartY = player.transform.position.y;
            res.groundedCheck = motor.IsGrounded && res.playerStartY >= 1.85f && res.playerStartY <= 2.30f;

            res.allEnemiesGrounded = true;
            foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (e.transform.position.y < 1.8f) { res.allEnemiesGrounded = false; break; }
            }

            // 12. BGM & AudioListener check
            var listener = FindFirstObjectByType<AudioListener>();
            res.bgmAudioPlayingCheck = listener != null && AudioListener.volume > 0.5f && audio.IsBgmPlaying;

            // 13. Single quick mobile-tap jump clears Stage 1 Chest_Courtyard (Y=5.0)
            player.transform.position = new Vector3(33.5f, 2.02f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.15f);
            VirtualInput.HorizontalAxis = 1f;
            VirtualInput.JumpPressed = true;
            yield return null;
            yield return null;
            VirtualInput.JumpReleased = true; // simulate instant thumb lift on mobile!
            float peakY = player.transform.position.y;
            for (int i = 0; i < 42; i++)
            {
                yield return new WaitForFixedUpdate();
                if (player.transform.position.y > peakY)
                    peakY = player.transform.position.y;
            }
            VirtualInput.HorizontalAxis = 0f;
            res.courtyardJumpPeakY = peakY;
            res.singleTapJumpClearsCourtyardChest = peakY >= 5.3f;

            // 3. One-way platform stand & drop-through
            player.transform.position = new Vector3(38f, 5.35f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.45f);
            bool stoodOnPlat = player.transform.position.y >= 4.85f && motor.IsGrounded;

            VirtualInput.DownHeld = true;
            VirtualInput.DropPressed = true;
            yield return new WaitForSeconds(0.65f);
            VirtualInput.DownHeld = false;
            bool droppedToGround = player.transform.position.y <= 2.4f && motor.IsGrounded;
            res.oneWayStandAndDrop = stoodOnPlat && droppedToGround;

            // 4. Double Jump & Dash
            VirtualInput.JumpPressed = true;
            yield return new WaitForSeconds(0.16f);
            VirtualInput.JumpPressed = true;
            yield return new WaitForSeconds(0.06f);
            res.doubleJumpCheck = rb.linearVelocity.y > 7.5f;

            VirtualInput.DashPressed = true;
            yield return new WaitForSeconds(0.04f);
            res.observedDash = motor.IsDashing || motor.IsInvulnerable;
            yield return new WaitForSeconds(0.35f);

            // 5. Combat Hit & Enemy HP Loss
            var ghoul = FindFirstObjectByType<MeleeGhoulAI>();
            if (ghoul != null)
            {
                int beforeHp = ghoul.CurrentHealth;
                player.transform.position = ghoul.transform.position + new Vector3(-1.1f, 0f, 0f);
                rb.linearVelocity = Vector2.zero;
                VirtualInput.HorizontalAxis = 1f;
                yield return new WaitForSeconds(0.08f);
                VirtualInput.HorizontalAxis = 0f;
                VirtualInput.LightAttackPressed = true;
                yield return new WaitForSeconds(0.35f);
                res.observedEnemyDamage = ghoul.CurrentHealth < beforeHp;

                // 14. Post-Hit Mid-Swing Attack Recovery Check (Issue 2 regression guard)
                VirtualInput.LightAttackPressed = true;
                yield return new WaitForSeconds(0.04f);
                health.TakeDamage(new DamageInfo { amount = 6f, isParryable = false, attacker = ghoul.gameObject });
                yield return new WaitForSeconds(0.38f);
                int hpBeforePostHit = ghoul.CurrentHealth;
                player.transform.position = ghoul.transform.position + new Vector3(-1.1f, 0f, 0f);
                rb.linearVelocity = Vector2.zero;
                VirtualInput.LightAttackPressed = true;
                yield return new WaitForSeconds(0.38f);
                res.postHitAttackRecoveryCheck = !combat.IsAttacking && ghoul.CurrentHealth < hpBeforePostHit;
            }

            // 15. Unified Short-Press Light & Long-Press Heavy Check
            VirtualInput.AttackPointerDown = true;
            VirtualInput.AttackPointerHeld = true;
            yield return new WaitForSeconds(0.06f);
            VirtualInput.AttackPointerHeld = false;
            VirtualInput.AttackPointerUp = true;
            yield return null;
            bool shortTriggeredLight = combat.IsAttacking && !combat.IsHeavyAttacking;
            yield return new WaitForSeconds(0.45f);

            VirtualInput.AttackPointerDown = true;
            VirtualInput.AttackPointerHeld = true;
            yield return new WaitForSeconds(0.34f);
            bool longTriggeredHeavy = combat.IsHeavyAttacking;
            VirtualInput.AttackPointerHeld = false;
            VirtualInput.AttackPointerUp = true;
            yield return new WaitForSeconds(0.45f);
            res.shortTapLightLongHoldHeavyCheck = shortTriggeredLight && longTriggeredHeavy;

            // 6. Parry Negation
            int hpBeforeParry = health.CurrentHp;
            VirtualInput.ParryPressed = true;
            yield return new WaitForSeconds(0.03f);
            bool tookDmg = health.TakeDamage(new DamageInfo { amount = 20f, isParryable = true, attacker = ghoul != null ? ghoul.gameObject : null });
            res.parryNegationCheck = !tookDmg && health.CurrentHp == hpBeforeParry;

            // 7. Abyss Fall Safety Net
            player.transform.position = new Vector3(35.5f, -4.5f, 0f);
            yield return new WaitForSeconds(0.20f);
            res.abyssRecovery = player.transform.position.y >= 1.8f;

            // 8. UI Click Safety (TouchActionButton + Inventory + SaveMenu)
            try
            {
                if (touchUi != null) touchUi.SetVisible(true);
                var ped = EventSystem.current != null ? new PointerEventData(EventSystem.current) : null;
                foreach (var btn in FindObjectsByType<TouchActionButton>(FindObjectsSortMode.None))
                {
                    if (ped != null) { btn.OnPointerDown(ped); btn.OnPointerUp(ped); }
                }
                VirtualInput.ResetAll();
                if (invUi != null) { invUi.Toggle(true); invUi.Toggle(false); }
                res.uiClickSafetyCheck = true;
            }
            catch { res.uiClickSafetyCheck = false; }

            // 9. Save & Load round-trip check
            player.transform.position = new Vector3(30f, 2.05f, 0f);
            rb.linearVelocity = Vector2.zero;
            prog.AddExp(120); // Level 2
            res.playerLevel = prog.Level;

            if (saveMgr != null)
            {
                saveMgr.SaveToSlot(2);
                player.transform.position = new Vector3(12f, 2.05f, 0f);
                prog.AddExp(220); // Level 3
                saveMgr.ApplySlotImmediate(saveMgr.GetSlotData(2));
                res.saveAndLoadCheck = prog.Level == 2 && Mathf.Abs(player.transform.position.x - 30f) < 0.5f;
                saveMgr.DeleteSlot(2);
            }

            // 10. StartMenu + NotoSansSC font check
            res.startMenuPresentCheck = saveMenuUi != null && saveMgr != null && Resources.Load<Font>("Fonts/NotoSansSC-Regular") != null;

            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            string shotDir = Path.Combine(projRoot, "Screenshots");
            Directory.CreateDirectory(shotDir);

            // Capture Gameplay screenshot with Mobile Touch Medallions near Courtyard Chest
            player.transform.position = new Vector3(33.5f, 2.05f, 0f);
            yield return new WaitForSeconds(0.15f);
            if (touchUi != null) touchUi.SetVisible(true);
            res.mobileScreenshot = Path.Combine(shotDir, "TrialRun_Gameplay.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.mobileScreenshot);
            yield return new WaitForSeconds(0.25f);

            // Capture Inventory screenshot
            if (invUi != null) invUi.Toggle(true);
            res.inventoryScreenshot = Path.Combine(shotDir, "TrialRun_Inventory.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.inventoryScreenshot);
            yield return new WaitForSeconds(0.25f);
            if (invUi != null) invUi.Toggle(false);

            // Capture Save/Start Menu screenshot (Inventory auto-closed)
            if (saveMenuUi != null) saveMenuUi.SetOpen(true);
            res.saveMenuScreenshot = Path.Combine(shotDir, "TrialRun_SaveMenu.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.saveMenuScreenshot);
            yield return new WaitForSecondsRealtime(0.25f);
            Time.timeScale = 1f;

            res.passed = res.groundedCheck && res.allEnemiesGrounded && res.oneWayStandAndDrop &&
                         res.doubleJumpCheck && res.observedDash && res.observedEnemyDamage &&
                         res.parryNegationCheck && res.abyssRecovery && res.uiClickSafetyCheck &&
                         res.saveAndLoadCheck && res.startMenuPresentCheck &&
                         res.bgmAudioPlayingCheck && res.singleTapJumpClearsCourtyardChest &&
                         res.postHitAttackRecoveryCheck && res.shortTapLightLongHoldHeavyCheck &&
                         res.playerLevel >= 2;

            WriteAndQuit(res, res.passed ? "" : "One or more smoke checks failed");
        }

        private static void WriteAndQuit(SmokeResult res, string err)
        {
            res.error = err;
            try
            {
                string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                File.WriteAllText(Path.Combine(outDir, "smoke_test_result.json"), JsonUtility.ToJson(res, true));
            }
            catch (Exception ex) { Debug.LogError(ex); }
            Application.Quit(res.passed ? 0 : 1);
        }
    }
}
