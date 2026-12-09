using System;
using System.Collections;
using System.IO;
using UnityEngine;
using GothicRunner.Player;
using GothicRunner.Combat;
using GothicRunner.Progression;
using GothicRunner.AI;
using GothicRunner.Audio;
using GothicRunner.UI;

namespace GothicRunner.Core
{
    /// <summary>
    /// Strict 8-point live gameplay self-audit (--smoke-test only).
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
            public int playerLevel;
            public float playerStartY;
            public string desktopScreenshot;
            public string mobileScreenshot;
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

            // 1. Wait 1.0s of real gravity with zero input -> verify zero fall-through!
            yield return new WaitForSeconds(1.0f);

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) { WriteAndQuit(res, "Player not found"); yield break; }

            var motor = player.GetComponent<PlayerMotor2D>();
            var rb = player.GetComponent<Rigidbody2D>();
            var prog = player.GetComponent<PlayerProgression>();
            var health = player.GetComponent<PlayerHealth>();
            var audio = FindFirstObjectByType<AudioManager>();
            var touchUi = FindFirstObjectByType<MobileTouchControlsUI>();
            if (motor == null || rb == null || prog == null || health == null || audio == null)
            {
                WriteAndQuit(res, "Missing core components");
                yield break;
            }

            res.playerStartY = player.transform.position.y;
            res.groundedCheck = motor.IsGrounded && res.playerStartY >= 1.85f && res.playerStartY <= 2.30f;

            res.allEnemiesGrounded = true;
            foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (e.transform.position.y < 1.8f)
                {
                    res.allEnemiesGrounded = false;
                    break;
                }
            }

            // 2. Capture clean desktop screenshot (touch UI hidden)
            if (touchUi != null) touchUi.SetVisible(false);
            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            string shotDir = Path.Combine(projRoot, "Screenshots");
            Directory.CreateDirectory(shotDir);
            res.desktopScreenshot = Path.Combine(shotDir, "TrialRun_Desktop.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.desktopScreenshot);
            yield return new WaitForSeconds(0.15f);

            // 3. One-way platform stand & drop-through
            player.transform.position = new Vector3(38f, 5.35f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.55f);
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
            }

            // 6. Parry Negation
            int hpBeforeParry = health.CurrentHp;
            VirtualInput.ParryPressed = true;
            yield return new WaitForSeconds(0.03f);
            bool tookDmg = health.TakeDamage(new DamageInfo
            {
                amount = 20f,
                isParryable = true,
                attacker = ghoul != null ? ghoul.gameObject : null
            });
            res.parryNegationCheck = !tookDmg && health.CurrentHp == hpBeforeParry;

            // 7. Abyss Fall Safety Net
            player.transform.position = new Vector3(35.5f, -4.5f, 0f);
            yield return new WaitForSeconds(0.20f);
            res.abyssRecovery = player.transform.position.y >= 1.8f;

            // 8. Mobile Touch UI Screenshot
            player.transform.position = new Vector3(30f, 2.05f, 0f);
            rb.linearVelocity = Vector2.zero;
            prog.AddExp(120);
            res.playerLevel = prog.Level;
            if (touchUi != null) touchUi.SetVisible(true);
            res.mobileScreenshot = Path.Combine(shotDir, "TrialRun_Gameplay.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.mobileScreenshot);
            yield return new WaitForSeconds(0.35f);

            res.passed = res.groundedCheck && res.allEnemiesGrounded && res.oneWayStandAndDrop &&
                         res.doubleJumpCheck && res.observedDash && res.observedEnemyDamage &&
                         res.parryNegationCheck && res.abyssRecovery && res.playerLevel >= 2;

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
