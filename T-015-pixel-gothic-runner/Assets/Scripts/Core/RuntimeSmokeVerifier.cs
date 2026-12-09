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
    /// Runs automated live gameplay smoke verification ONLY when --smoke-test is passed on CLI.
    /// Does nothing during normal player gameplay.
    /// </summary>
    public class RuntimeSmokeVerifier : MonoBehaviour
    {
        [Serializable]
        private class SmokeResult
        {
            public bool passed;
            public string sceneName;
            public int playerLevel;
            public int playerHp;
            public int playerMaxHp;
            public bool observedDash;
            public bool observedEnemyDamage;
            public string screenshotPath;
            public string error;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckForSmokeTestFlag()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool runSmoke = false;
            foreach (var a in args)
            {
                if (string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase))
                {
                    runSmoke = true;
                    break;
                }
            }
            if (!runSmoke) return;

            var go = new GameObject("RuntimeSmokeVerifier");
            DontDestroyOnLoad(go);
            go.AddComponent<RuntimeSmokeVerifier>();
        }

        private IEnumerator Start()
        {
            var result = new SmokeResult
            {
                sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
            };

            yield return new WaitForSeconds(0.55f);

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                WriteAndQuit(result, "Player not found");
                yield break;
            }

            var motor = player.GetComponent<PlayerMotor2D>();
            var prog = player.GetComponent<PlayerProgression>();
            var health = player.GetComponent<PlayerHealth>();
            var audio = FindFirstObjectByType<AudioManager>();
            if (motor == null || prog == null || health == null || audio == null)
            {
                WriteAndQuit(result, "Missing core player/audio components");
                yield break;
            }

            // 1. Parkour movement + jump + dash
            VirtualInput.HorizontalAxis = 1f;
            yield return new WaitForSeconds(0.35f);
            VirtualInput.JumpPressed = true;
            yield return new WaitForSeconds(0.20f);
            VirtualInput.DashPressed = true;
            yield return new WaitForSeconds(0.06f);
            result.observedDash = motor.IsDashing || motor.IsInvulnerable;
            VirtualInput.HorizontalAxis = 0f;
            yield return new WaitForSeconds(0.35f);

            // 2. Combat test near first MeleeGhoul
            var ghoul = FindFirstObjectByType<MeleeGhoulAI>();
            if (ghoul != null)
            {
                int beforeHp = ghoul.CurrentHealth;
                player.transform.position = ghoul.transform.position + new Vector3(-1.2f, 0f, 0f);
                VirtualInput.HorizontalAxis = 1f;
                yield return new WaitForSeconds(0.08f);
                VirtualInput.HorizontalAxis = 0f;
                VirtualInput.LightAttackPressed = true;
                yield return new WaitForSeconds(0.28f);
                result.observedEnemyDamage = ghoul.CurrentHealth < beforeHp;
            }

            // 3. Progression & Touch UI toggle
            prog.AddExp(120);
            result.playerLevel = prog.Level;
            result.playerHp = health.CurrentHp;
            result.playerMaxHp = health.MaxHp;

            var touchUi = FindFirstObjectByType<MobileTouchControlsUI>();
            if (touchUi != null) touchUi.SetVisible(true);

            // 4. Capture live rendered screenshot
            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            string shotDir = Path.Combine(projRoot, "Screenshots");
            Directory.CreateDirectory(shotDir);
            string shotPath = Path.Combine(shotDir, "TrialRun_Gameplay.png");
            result.screenshotPath = shotPath;

            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(shotPath);
            yield return new WaitForSeconds(0.45f);

            result.passed = result.playerLevel >= 2 && result.observedDash;
            WriteAndQuit(result, result.passed ? "" : "Smoke assertions failed");
        }

        private static void WriteAndQuit(SmokeResult res, string err)
        {
            res.error = err;
            try
            {
                string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                File.WriteAllText(Path.Combine(outDir, "smoke_test_result.json"), JsonUtility.ToJson(res, true));
            }
            catch (Exception ex)
            {
                Debug.LogError(ex);
            }
            Application.Quit(res.passed ? 0 : 1);
        }
    }
}
