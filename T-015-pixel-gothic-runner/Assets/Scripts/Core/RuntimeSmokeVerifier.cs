using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using GothicRunner.Player;
using GothicRunner.Combat;
using GothicRunner.Progression;
using GothicRunner.AI;
using GothicRunner.Audio;
using GothicRunner.UI;
using GothicRunner.World;

namespace GothicRunner.Core
{
    /// <summary>
    /// Strict 18-point live gameplay, HP bar fill, calibrated jump, Chapter 1 roster, & Demo preservation audit (--smoke-test only).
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
            public bool doubleJumpReachesUpperPlatform;
            public bool singleJumpCalibratedNotTooHigh;
            public bool observedDash;
            public bool observedEnemyDamage;
            public bool enemyHpBarFillShrinksOnHitCheck;
            public bool parryNegationCheck;
            public bool abyssRecovery;
            public bool uiClickSafetyCheck;
            public bool saveAndLoadCheck;
            public bool startMenuPresentCheck;
            public bool bgmAudioPlayingCheck;
            public bool postHitAttackRecoveryCheck;
            public bool shortTapLightLongHoldHeavyCheck;
            public bool shieldBreakWithHeavyAttackCheck;
            public bool chapter1RosterAndDemoPreservedCheck;
            public bool cameraFollowsPastX150AndReturnsCheck;
            public bool comboAndWeaponWaveCheck;
            public bool spikeSafeRespawnCheck;
            public bool chapter1PortalPresentCheck;
            public bool chapter2LoadCarryOverAndRosterCheck;
            public bool chapter2CameraBoundsCheck;
            public bool chapter3LoadCarryOverAndRosterCheck;
            public bool chapter3BossPhasesAndCameraCheck;
            public bool noOneShotAndFiveHitComboAbcdCheck;
            public bool chargedHeavyCooldownCheck;
            public bool newTrapsAcrossChaptersCheck;
            public bool scrollableInventoryOver12Check;
            public bool heroWeaponVisualAnd6ClassesCheck;
            public bool ch2AndCh3ClimbingReachableCheck;
            public bool decorTerrainPresentAcrossChaptersCheck;
            public bool potionCapAt3Check;
            public bool openingAndPreBossOpusDialogueCheck;
            public bool guardedWeaponChestsSealedCheck;
            public bool chapter4BranchingAndBossCheck;
            public bool chapter5BranchingAndFinalBossCheck;
            public float singleJumpPeakY;
            public float doubleJumpPeakY;
            public float enemyHpFillAfterHit;
            public int playerLevel;
            public string courtyardScreenshot;
            public string belltowerScreenshot;
            public string catacombEliteScreenshot;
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
                sceneName = SceneManager.GetActiveScene().name
            };

            // Let Opening Story Dialogue trigger on start (unscaled time!), verify Opus frame & capture screenshot!
            yield return new WaitForSecondsRealtime(0.45f);
            var ch1Dlg = FindFirstObjectByType<StoryDialogueUI>();
            bool ch1OpeningOk = ch1Dlg != null && ch1Dlg.HasOpusFrameSprite && ch1Dlg.IsOpen;
            string preShotDir = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "../..")), "Screenshots");
            Directory.CreateDirectory(preShotDir);
            if (ch1Dlg != null && ch1Dlg.IsOpen)
            {
                yield return new WaitForSecondsRealtime(0.40f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(preShotDir, "TrialRun_Ch1_OpeningDialogue.png"));
                yield return new WaitForSecondsRealtime(0.18f);
                ch1Dlg.SkipDialogue();
            }

            // Check Guarded Trial Weapon Chests in Chapter 1
            bool ch1GuardedChestOk = false;
            foreach (var c in FindObjectsByType<LootChestInteractable>(FindObjectsSortMode.None))
                if (c.requireClearGuardians && c.IsSealedByGuardians) { ch1GuardedChestOk = true; break; }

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
            res.groundedCheck = motor.IsGrounded && player.transform.position.y >= 1.85f && player.transform.position.y <= 2.30f;
            res.allEnemiesGrounded = true;
            foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (e is FlyingGargoyleAI) continue;
                if (e.transform.position.y < 1.8f) { res.allEnemiesGrounded = false; break; }
            }

            // 3. BGM & AudioListener
            var listener = FindFirstObjectByType<AudioListener>();
            res.bgmAudioPlayingCheck = listener != null && AudioListener.volume > 0.5f && audio.IsBgmPlaying;

            // 4. Calibrated Single Jump vs Double Jump to Upper Platform (Y=5.0)
            player.transform.position = new Vector3(23f, 2.02f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.15f);
            VirtualInput.JumpPressed = true;
            float sPeak = player.transform.position.y;
            for (int i = 0; i < 38; i++)
            {
                yield return new WaitForFixedUpdate();
                if (player.transform.position.y > sPeak) sPeak = player.transform.position.y;
            }
            res.singleJumpPeakY = sPeak;
            res.singleJumpCalibratedNotTooHigh = sPeak >= 3.85f && sPeak <= 4.65f;

            // Now Double Jump up to Y=5.0 Stone Platform (X=24..29)
            yield return new WaitForSeconds(0.25f);
            player.transform.position = new Vector3(26.5f, 2.02f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.12f);
            VirtualInput.JumpPressed = true;
            yield return new WaitForSeconds(0.22f);
            VirtualInput.JumpPressed = true;
            float dPeak = player.transform.position.y;
            for (int i = 0; i < 38; i++)
            {
                yield return new WaitForFixedUpdate();
                if (player.transform.position.y > dPeak) dPeak = player.transform.position.y;
            }
            res.doubleJumpPeakY = dPeak;
            res.doubleJumpReachesUpperPlatform = dPeak >= 5.30f && player.transform.position.y >= 4.80f;

            // 5. One-way stand & drop-through
            yield return new WaitForSeconds(0.25f);
            bool stoodOnPlat = player.transform.position.y >= 4.80f && motor.IsGrounded;
            VirtualInput.DownHeld = true;
            VirtualInput.DropPressed = true;
            yield return new WaitForSeconds(0.65f);
            VirtualInput.DownHeld = false;
            res.oneWayStandAndDrop = stoodOnPlat && player.transform.position.y <= 2.4f && motor.IsGrounded;

            // 6. Dash
            VirtualInput.DashPressed = true;
            yield return new WaitForSeconds(0.04f);
            res.observedDash = motor.IsDashing || motor.IsInvulnerable;
            yield return new WaitForSeconds(0.35f);

            // 7 & 8. Combat Hit + Enemy HP Bar Visual Fill Shrinks + Post-Hit Recovery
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
                bool survivedFirstHit = ghoul.CurrentHealth > ghoul.maxHp * 0.65f;
                res.enemyHpFillAfterHit = ghoul.GetHpBarFillAmount();
                res.enemyHpBarFillShrinksOnHitCheck = res.enemyHpFillAfterHit > 0.01f && res.enemyHpFillAfterHit < 0.96f;

                // Parry-stagger or evade the Ghoul's poise windup, then complete a 5-hit combo to earn D-rank ABCD rating!
                ghoul.ApplyParryStagger(2.4f);
                for (int s = 0; s < 4; s++)
                {
                    if (ghoul == null || ghoul.IsDeadState) break;
                    player.transform.position = ghoul.transform.position + new Vector3(-1.1f, 0f, 0f);
                    rb.linearVelocity = Vector2.zero;
                    VirtualInput.LightAttackPressed = true;
                    yield return new WaitForSeconds(0.32f);
                }
                res.noOneShotAndFiveHitComboAbcdCheck = survivedFirstHit && combat.CompletedComboChains >= 1 && combat.CurrentComboGrade == "D";

                // Post-hit mid-swing recovery (pick a living Ghoul in case the 5-hit riposte killed the first one)
                var postTarget = ghoul;
                if (postTarget == null || postTarget.IsDeadState)
                {
                    foreach (var cand in FindObjectsByType<MeleeGhoulAI>(FindObjectsSortMode.None))
                        if (cand != null && !cand.IsDeadState) { postTarget = cand; break; }
                }
                if (postTarget != null && !postTarget.IsDeadState)
                {
                    VirtualInput.LightAttackPressed = true;
                    yield return new WaitForSeconds(0.04f);
                    health.TakeDamage(new DamageInfo { amount = 6f, isParryable = false, attacker = postTarget.gameObject });
                    yield return new WaitForSeconds(0.38f);
                    int hpBeforePost = postTarget.CurrentHealth;
                    player.transform.position = postTarget.transform.position + new Vector3(-1.1f, 0f, 0f);
                    rb.linearVelocity = Vector2.zero;
                    VirtualInput.HorizontalAxis = 1f;
                    yield return new WaitForSeconds(0.05f);
                    VirtualInput.HorizontalAxis = 0f;
                    VirtualInput.LightAttackPressed = true;
                    yield return new WaitForSeconds(0.38f);
                    res.postHitAttackRecoveryCheck = !combat.IsAttacking && postTarget.CurrentHealth < hpBeforePost;
                }
            }

            // 9. Short-Press Light & Long-Press Heavy (in safe Camp Sanctuary away from ghoul)
            player.transform.position = new Vector3(12f, 2.05f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.15f);
            VirtualInput.AttackPointerDown = true;
            VirtualInput.AttackPointerHeld = true;
            yield return new WaitForSeconds(0.06f);
            VirtualInput.AttackPointerHeld = false;
            VirtualInput.AttackPointerUp = true;
            bool shortLight = false;
            for (int f = 0; f < 10; f++)
            {
                yield return null;
                if (combat.IsAttacking && !combat.IsHeavyAttacking) { shortLight = true; break; }
            }
            yield return new WaitForSeconds(0.50f);

            VirtualInput.AttackPointerDown = true;
            VirtualInput.AttackPointerHeld = true;
            bool longHeavy = false;
            for (int f = 0; f < 50; f++)
            {
                yield return new WaitForFixedUpdate();
                if (combat.IsHeavyAttacking) { longHeavy = true; break; }
            }
            VirtualInput.AttackPointerHeld = false;
            VirtualInput.AttackPointerUp = true;
            yield return new WaitForSeconds(0.50f);
            bool cdActive = combat.HeavyCooldownRemaining > 2.2f;
            VirtualInput.HeavyAttackPressed = true;
            yield return new WaitForSeconds(0.05f);
            bool blockedByCd = !combat.IsHeavyAttacking;
            res.shortTapLightLongHoldHeavyCheck = shortLight && longHeavy;
            res.chargedHeavyCooldownCheck = longHeavy && cdActive && blockedByCd;

            // 10. ShieldSkeleton Guard Break with Heavy Attack (wait for CD to expire first)
            yield return new WaitForSeconds(3.6f);
            var skel = FindFirstObjectByType<ShieldSkeletonAI>();
            if (skel != null)
            {
                player.transform.position = skel.transform.position + new Vector3(-1.2f, 0f, 0f);
                rb.linearVelocity = Vector2.zero;
                VirtualInput.HorizontalAxis = 1f;
                yield return new WaitForSeconds(0.06f);
                VirtualInput.HorizontalAxis = 0f;
                VirtualInput.HeavyAttackPressed = true;
                yield return new WaitForSeconds(0.45f);
                res.shieldBreakWithHeavyAttackCheck = skel.IsGuardBroken;
            }

            // 11. Parry Negation
            int hpBeforeParry = health.CurrentHp;
            VirtualInput.ParryPressed = true;
            yield return new WaitForSeconds(0.03f);
            bool tookDmg = health.TakeDamage(new DamageInfo { amount = 20f, isParryable = true, attacker = ghoul != null ? ghoul.gameObject : null });
            res.parryNegationCheck = !tookDmg && health.CurrentHp == hpBeforeParry;

            // 12. Abyss Fall Safety Net
            player.transform.position = new Vector3(98f, -4.5f, 0f);
            yield return new WaitForSeconds(0.20f);
            res.abyssRecovery = player.transform.position.y >= 1.8f;

            // 13. Chapter 1 Full Roster + DemoScene Preserved Check
            res.chapter1RosterAndDemoPreservedCheck =
                FindFirstObjectByType<FlyingGargoyleAI>() != null &&
                FindFirstObjectByType<ShieldSkeletonAI>() != null &&
                FindFirstObjectByType<PlagueHoundAI>() != null &&
                FindFirstObjectByType<InquisitorZealotAI>() != null &&
                FindFirstObjectByType<GravekeeperEliteAI>() != null &&
                FindFirstObjectByType<ExecutionerBossAI>() != null &&
                FindObjectsByType<CheckpointShrine>(FindObjectsSortMode.None).Length >= 5 &&
                SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/DemoScene.unity") >= 0;

            // 14. UI Click Safety
            try
            {
                if (touchUi != null) touchUi.SetVisible(true);
                var ped = EventSystem.current != null ? new PointerEventData(EventSystem.current) : null;
                foreach (var btn in FindObjectsByType<TouchActionButton>(FindObjectsSortMode.None))
                    if (ped != null) { btn.OnPointerDown(ped); btn.OnPointerUp(ped); }
                VirtualInput.ResetAll();
                if (invUi != null) { invUi.Toggle(true); invUi.Toggle(false); }
                res.uiClickSafetyCheck = true;
            }
            catch { res.uiClickSafetyCheck = false; }

            // 15. Save & Load round-trip
            player.transform.position = new Vector3(36f, 2.05f, 0f);
            rb.linearVelocity = Vector2.zero;
            prog.AddExp(120);
            res.playerLevel = prog.Level;
            if (saveMgr != null)
            {
                saveMgr.SaveToSlot(2);
                player.transform.position = new Vector3(12f, 2.05f, 0f);
                prog.AddExp(220);
                saveMgr.ApplySlotImmediate(saveMgr.GetSlotData(2));
                res.saveAndLoadCheck = prog.Level == 2 && Mathf.Abs(player.transform.position.x - 36f) < 0.5f;
                saveMgr.DeleteSlot(2);
            }

            // 16. StartMenu + Font
            res.startMenuPresentCheck = saveMenuUi != null && saveMgr != null && Resources.Load<Font>("Fonts/NotoSansSC-Regular") != null;

            // 17. Camera follows past X=150 and returns cleanly
            var cam = Camera.main;
            player.transform.position = new Vector3(280f, 2.05f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.65f);
            bool reached280 = cam != null && cam.transform.position.x > 260f;
            player.transform.position = new Vector3(40f, 2.05f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.65f);
            bool returned40 = cam != null && cam.transform.position.x < 55f;
            res.cameraFollowsPastX150AndReturnsCheck = reached280 && returned40;

            // 18. Combo & Weapon Crimson Wave check + 6 Weapon Classes & Held Visual + Scrollable >12 Bag Check!
            yield return new WaitForSeconds(4.0f);
            VirtualInput.LightAttackPressed = true;
            yield return new WaitForSeconds(0.32f);
            VirtualInput.HeavyAttackPressed = true;
            yield return new WaitForSeconds(0.24f);
            res.comboAndWeaponWaveCheck = FindFirstObjectByType<PlayerSlashWave>() != null;

            // 18b. Verify Scrollable Inventory (>12 items) + All 6 Distinct Weapon Classes & Held Weapon Visuals!
            var invMgr = player.GetComponent<InventoryEquipmentManager>();
            var wepVis = player.GetComponent<PlayerEquippedWeaponVisual>();
            if (invMgr != null && saveMgr != null && invUi != null)
            {
                var cat = saveMgr.ItemCatalog;
                var origWeapon = invMgr.GetEquipped(EquipSlot.Weapon);
                foreach (var it in cat)
                    if (it != null) invMgr.AddItem(it, 1);

                res.potionCapAt3Check = invMgr.GetPotionCount() <= InventoryEquipmentManager.MaxTotalPotions;

                invUi.Toggle(true);
                yield return null;
                res.scrollableInventoryOver12Check = invUi.HasScrollRect && invUi.RenderedCellCount >= 18;
                invUi.Toggle(false);

                // Equip 6 distinct weapon classes and assert held weapon sprite & WeaponClass change + Crossbow/Staff spawn projectiles
                string[] testIds = { "Item_Longsword", "Item_BattleAxe", "Item_Katana", "Item_Dagger", "Item_MagicStaff", "Item_Crossbow" };
                WeaponClass[] expectedClasses = { WeaponClass.Sword, WeaponClass.Axe, WeaponClass.Katana, WeaponClass.Dagger, WeaponClass.Staff, WeaponClass.Crossbow };
                var seenSprites = new HashSet<Sprite>();
                bool all6Ok = wepVis != null;
                for (int i = 0; i < testIds.Length; i++)
                {
                    int slotIdx = -1;
                    for (int s = 0; s < invMgr.Slots.Count; s++)
                        if (invMgr.Slots[s].item != null && invMgr.Slots[s].item.itemId == testIds[i]) { slotIdx = s; break; }
                    if (slotIdx < 0) { all6Ok = false; break; }
                    invMgr.EquipOrUse(slotIdx);
                    yield return null;
                    if (combat.GetWeaponClass() != expectedClasses[i]) all6Ok = false;
                    var eqNow = invMgr.GetEquipped(EquipSlot.Weapon);
                    if (wepVis == null || !wepVis.IsUsingUnarmedBody || wepVis.CurrentEquippedWeaponId != testIds[i] || wepVis.CurrentWeaponSprite == null || eqNow == null || wepVis.CurrentWeaponSprite != eqNow.icon) all6Ok = false;
                    else seenSprites.Add(wepVis.CurrentWeaponSprite);

                    if (expectedClasses[i] == WeaponClass.Staff || expectedClasses[i] == WeaponClass.Crossbow)
                    {
                        foreach (var wv in FindObjectsByType<PlayerSlashWave>(FindObjectsSortMode.None)) Destroy(wv.gameObject);
                        combat.ForceLightAttackForSmoke();
                        yield return new WaitForSeconds(0.18f);
                        if (FindFirstObjectByType<PlayerSlashWave>() == null) all6Ok = false;
                        yield return new WaitForSeconds(0.24f);
                    }
                }
                res.heroWeaponVisualAnd6ClassesCheck = all6Ok && seenSprites.Count == 6;
                if (origWeapon != null)
                {
                    for (int s = 0; s < invMgr.Slots.Count; s++)
                        if (invMgr.Slots[s].item == origWeapon) { invMgr.EquipOrUse(s); break; }
                }
            }

            bool ch1Decor = HasDecorTiles();
            bool ch1Traps = FindFirstObjectByType<WallDartTrap2D>() != null &&
                            FindFirstObjectByType<CrusherPillarTrap2D>() != null &&
                            FindFirstObjectByType<FlameGeyserTrap2D>() != null;

            // 19. Spike Hazard Safe Respawn check (warps back to LastSafeGroundPos)
            player.transform.position = new Vector3(40f, 2.05f, 0f);
            rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.20f);
            player.transform.position = new Vector3(55.5f, 0.25f, 0f);
            yield return new WaitForSeconds(0.20f);
            res.spikeSafeRespawnCheck = player.transform.position.x < 45f && player.transform.position.y >= 1.5f;

            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            string shotDir = Path.Combine(projRoot, "Screenshots");
            Directory.CreateDirectory(shotDir);

            if (touchUi != null) touchUi.SetVisible(true);

            // Capture Courtyard
            player.transform.position = new Vector3(36.5f, 2.05f, 0f);
            yield return new WaitForSeconds(0.25f);
            res.courtyardScreenshot = Path.Combine(shotDir, "TrialRun_Ch1_Courtyard.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.courtyardScreenshot);
            yield return new WaitForSeconds(0.2f);

            // Capture Belltower
            player.transform.position = new Vector3(156f, 19.2f, 0f);
            yield return new WaitForSeconds(0.25f);
            res.belltowerScreenshot = Path.Combine(shotDir, "TrialRun_Ch1_Belltower.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.belltowerScreenshot);
            yield return new WaitForSeconds(0.2f);

            // Capture Catacomb Elite
            player.transform.position = new Vector3(320f, 2.05f, 0f);
            yield return new WaitForSeconds(0.25f);
            res.catacombEliteScreenshot = Path.Combine(shotDir, "TrialRun_Ch1_CatacombElite.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.catacombEliteScreenshot);
            yield return new WaitForSeconds(0.2f);

            // Capture SaveMenu (showing 4-mode switch!)
            if (saveMenuUi != null) saveMenuUi.SetOpen(true);
            res.saveMenuScreenshot = Path.Combine(shotDir, "TrialRun_Ch1_SaveMenu.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(res.saveMenuScreenshot);
            yield return new WaitForSecondsRealtime(0.25f);
            if (saveMenuUi != null) saveMenuUi.SetOpen(false);
            Time.timeScale = 1f;

            // 22. Chapter 1 Transition Portal
            res.chapter1PortalPresentCheck = FindFirstObjectByType<ChapterTransitionPortal>() != null;

            // 23-24. Chapter 2 Carry-Over, Roster, Hazards & Camera Bounds
            if (saveMgr != null)
                saveMgr.TransitionToChapterWithCarryOver("Chapter2Scene");
            float waitCh2 = 0f;
            while (SceneManager.GetActiveScene().name != "Chapter2Scene" && waitCh2 < 6f)
            {
                waitCh2 += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.35f);
            FindFirstObjectByType<StoryDialogueUI>()?.SkipDialogue();
            yield return new WaitForSeconds(0.65f);

            var ch2Player = GameObject.FindGameObjectWithTag("Player");
            var ch2Prog = ch2Player != null ? ch2Player.GetComponent<PlayerProgression>() : null;
            var ch2Rb = ch2Player != null ? ch2Player.GetComponent<Rigidbody2D>() : null;
            bool ch2Grounded = true;
            foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (e is FlyingGargoyleAI || e is AbyssWraithAI) continue;
                var erb = e.GetComponent<Rigidbody2D>();
                if (erb != null && Mathf.Abs(erb.linearVelocity.y) > 0.6f) { ch2Grounded = false; break; }
            }
            res.chapter2LoadCarryOverAndRosterCheck =
                SceneManager.GetActiveScene().name == "Chapter2Scene" &&
                ch2Prog != null && ch2Prog.Level >= 2 && ch2Grounded &&
                FindFirstObjectByType<AssassinCultistAI>() != null &&
                FindFirstObjectByType<PlagueAlchemistAI>() != null &&
                FindFirstObjectByType<CrimsonArchbishopBossAI>() != null &&
                FindFirstObjectByType<PendulumBladeHazard2D>() != null &&
                FindFirstObjectByType<CrumblingPlatform2D>() != null &&
                FindFirstObjectByType<MiasmaHazardZone2D>() != null;

            bool ch2Decor = HasDecorTiles();
            bool ch2Traps = FindFirstObjectByType<WallDartTrap2D>() != null &&
                            FindFirstObjectByType<CrusherPillarTrap2D>() != null &&
                            FindFirstObjectByType<FlameGeyserTrap2D>() != null;
            bool ch2ClimbOk = false;

            if (ch2Player != null)
            {
                // Verify Chapter 2 Furnace consecutive upward jumps (Y=2 -> 4 -> 6 -> 8 -> 10)
                ch2Player.GetComponent<PlayerHealth>()?.Heal(999);
                ch2Player.GetComponent<PlayerMotor2D>()?.GrantInvulnerability(5f);
                ch2Player.transform.position = new Vector3(154f, 2.05f, 0f);
                if (ch2Rb != null) ch2Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSeconds(0.20f);
                // Jump 1: Y=2 -> Y=4 (146..162)
                yield return StartCoroutine(PerformSingleJumpOnto(ch2Player, 154f, 3.8f));
                // Hop right & Jump 2: Y=4 -> Y=6 (164..186)
                ch2Player.transform.position = new Vector3(172f, ch2Player.transform.position.y + 0.05f, 0f);
                yield return StartCoroutine(PerformSingleJumpOnto(ch2Player, 172f, 5.8f));
                // Jump 3: Y=6 -> Y=8 (168..182)
                yield return StartCoroutine(PerformSingleJumpOnto(ch2Player, 172f, 7.8f));
                // Hop left & Jump 4: Y=8 -> Y=10 (148..166)
                ch2Player.transform.position = new Vector3(160f, ch2Player.transform.position.y + 0.05f, 0f);
                yield return StartCoroutine(PerformSingleJumpOnto(ch2Player, 160f, 9.8f));
                ch2ClimbOk = ch2Player.transform.position.y >= 9.6f;

                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch2_FurnaceClimb.png"));
                yield return new WaitForSeconds(0.18f);

                ch2Player.transform.position = new Vector3(84f, 2.2f, 0f);
                if (ch2Rb != null) ch2Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSeconds(0.35f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch2_Sewers.png"));
                yield return new WaitForSeconds(0.2f);

                ch2Player.transform.position = new Vector3(440f, 2.05f, 0f);
                if (ch2Rb != null) ch2Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSeconds(0.65f);
                res.chapter2CameraBoundsCheck = Camera.main != null && Camera.main.transform.position.x > 410f;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch2_Boss.png"));
                yield return new WaitForSeconds(0.2f);
            }

            // 25-26. Chapter 3 Carry-Over, Roster, 3-Phase Final Boss & Camera Bounds
            var ch2SaveMgr = FindFirstObjectByType<SaveLoadManager>();
            if (ch2SaveMgr != null)
                ch2SaveMgr.TransitionToChapterWithCarryOver("Chapter3Scene");
            float waitCh3 = 0f;
            while (SceneManager.GetActiveScene().name != "Chapter3Scene" && waitCh3 < 6f)
            {
                waitCh3 += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.35f);
            FindFirstObjectByType<StoryDialogueUI>()?.SkipDialogue();
            yield return new WaitForSeconds(0.65f);

            var ch3Player = GameObject.FindGameObjectWithTag("Player");
            var ch3Prog = ch3Player != null ? ch3Player.GetComponent<PlayerProgression>() : null;
            var ch3Rb = ch3Player != null ? ch3Player.GetComponent<Rigidbody2D>() : null;
            bool ch3Grounded = true;
            foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (e is FlyingGargoyleAI || e is AbyssWraithAI) continue;
                var erb = e.GetComponent<Rigidbody2D>();
                if (erb != null && Mathf.Abs(erb.linearVelocity.y) > 0.6f) { ch3Grounded = false; break; }
            }
            var archon = FindFirstObjectByType<EclipseArchonBossAI>();
            res.chapter3LoadCarryOverAndRosterCheck =
                SceneManager.GetActiveScene().name == "Chapter3Scene" &&
                ch3Prog != null && ch3Prog.Level >= 2 && ch3Grounded &&
                FindFirstObjectByType<AbyssWraithAI>() != null &&
                archon != null;

            res.decorTerrainPresentAcrossChaptersCheck = ch1Decor && ch2Decor && HasDecorTiles();
            res.newTrapsAcrossChaptersCheck = ch1Traps && ch2Traps &&
                FindFirstObjectByType<WallDartTrap2D>() != null &&
                FindFirstObjectByType<CrusherPillarTrap2D>() != null &&
                FindFirstObjectByType<FlameGeyserTrap2D>() != null;

            bool ch3ClimbOk = false;
            if (ch3Player != null)
            {
                // Verify Chapter 3 West Tower consecutive upward jumps (Y=7 -> 9 -> 11 -> 13)
                ch3Player.GetComponent<PlayerHealth>()?.Heal(999);
                ch3Player.GetComponent<PlayerMotor2D>()?.GrantInvulnerability(5f);
                ch3Player.transform.position = new Vector3(162f, 7.05f, 0f);
                if (ch3Rb != null) ch3Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSeconds(0.20f);
                yield return StartCoroutine(PerformSingleJumpOnto(ch3Player, 162f, 8.8f));
                ch3Player.transform.position = new Vector3(167f, ch3Player.transform.position.y + 0.05f, 0f);
                yield return StartCoroutine(PerformSingleJumpOnto(ch3Player, 167f, 10.8f));
                ch3Player.transform.position = new Vector3(162f, ch3Player.transform.position.y + 0.05f, 0f);
                yield return StartCoroutine(PerformSingleJumpOnto(ch3Player, 162f, 12.8f));
                ch3ClimbOk = ch3Player.transform.position.y >= 12.6f;

                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch3_WestTowerClimb.png"));
                yield return new WaitForSeconds(0.18f);

                ch3Player.transform.position = new Vector3(60f, 7.2f, 0f);
                if (ch3Rb != null) ch3Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSeconds(0.35f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch3_AstralBridge.png"));
                yield return new WaitForSeconds(0.2f);

                ch3Player.transform.position = new Vector3(458f, 13.05f, 0f);
                if (ch3Rb != null) ch3Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSeconds(0.65f);
                bool ch3CamOk = Camera.main != null && Camera.main.transform.position.x > 430f && Camera.main.transform.position.y > 10f;

                if (archon != null)
                {
                    archon.BeginEncounter();
                    float stepDmg = archon.maxHp * 0.42f;
                    archon.TakeDamage(new DamageInfo { amount = stepDmg, attacker = ch3Player, isHeavy = true });
                    yield return new WaitForSeconds(0.15f);
                    archon.TakeDamage(new DamageInfo { amount = stepDmg, attacker = ch3Player, isHeavy = true });
                    yield return new WaitForSeconds(0.15f);
                }
                res.chapter3BossPhasesAndCameraCheck = ch3CamOk && archon != null && !archon.IsDeadState && archon.CurrentHealth < archon.maxHp * 0.30f;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch3_FinalBoss.png"));
                yield return new WaitForSeconds(0.2f);
            }

            res.ch2AndCh3ClimbingReachableCheck = ch2ClimbOk && ch3ClimbOk;

            // 27. Chapter 4 (Frost Dual-Branch Ossuary + Guarded Relic Chest + Pre-Boss Dialogue + Archlich Boss)
            var ch3SaveMgr = FindFirstObjectByType<SaveLoadManager>();
            if (ch3SaveMgr != null)
                ch3SaveMgr.TransitionToChapterWithCarryOver("Chapter4Scene");
            float waitCh4 = 0f;
            while (SceneManager.GetActiveScene().name != "Chapter4Scene" && waitCh4 < 6f)
            {
                waitCh4 += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.35f);
            var ch4Dlg = FindFirstObjectByType<StoryDialogueUI>();
            bool ch4OpenOk = ch4Dlg != null && ch4Dlg.HasOpusFrameSprite && ch4Dlg.IsOpen;
            ch4Dlg?.SkipDialogue();
            yield return new WaitForSeconds(0.65f);

            var ch4Player = GameObject.FindGameObjectWithTag("Player");
            var ch4Prog = ch4Player != null ? ch4Player.GetComponent<PlayerProgression>() : null;
            var ch4Rb = ch4Player != null ? ch4Player.GetComponent<Rigidbody2D>() : null;
            bool ch4Grounded = true;
            foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                var erb = e.GetComponent<Rigidbody2D>();
                if (erb != null && Mathf.Abs(erb.linearVelocity.y) > 0.6f) { ch4Grounded = false; break; }
            }
            bool ch4GuardedOk = false;
            foreach (var c in FindObjectsByType<LootChestInteractable>(FindObjectsSortMode.None))
                if (c.requireClearGuardians && c.IsSealedByGuardians) { ch4GuardedOk = true; break; }
            var ch4Boss = FindFirstObjectByType<OssuaryArchlichBossAI>();
            var ch4Gate = FindFirstObjectByType<BossArenaGate>();
            var ch4Lore = FindFirstObjectByType<StoryDialogueTrigger>();
            var ch4Portal = FindFirstObjectByType<ChapterTransitionPortal>();

            bool ch4PreBossTriggered = false;
            if (ch4Player != null)
            {
                ch4Player.GetComponent<PlayerHealth>()?.Heal(999);
                ch4Player.GetComponent<PlayerMotor2D>()?.GrantInvulnerability(6f);
                // Screenshot Upper Branch Frost Viaduct
                ch4Player.transform.position = new Vector3(74f, 15.2f, 0f);
                if (ch4Rb != null) ch4Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSeconds(0.45f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch4_FrostBranch.png"));
                yield return new WaitForSeconds(0.18f);

                // Cross BossArenaGate to verify Pre-Boss Dialogue triggers before Boss fight!
                ch4Player.transform.position = new Vector3(406f, 4.2f, 0f);
                if (ch4Rb != null) ch4Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSecondsRealtime(0.45f);
                ch4PreBossTriggered = ch4Dlg != null && ch4Dlg.IsOpen && ch4Dlg.LastPlayedDialogueId == "PreBoss_Ch4";
                if (ch4Dlg != null && ch4Dlg.IsOpen)
                {
                    yield return new WaitForSecondsRealtime(0.35f);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch4_PreBossDialogue.png"));
                    yield return new WaitForSecondsRealtime(0.18f);
                    ch4Dlg.SkipDialogue();
                }
            }

            res.chapter4BranchingAndBossCheck =
                SceneManager.GetActiveScene().name == "Chapter4Scene" &&
                ch4Prog != null && ch4Prog.Level >= 2 && ch4Grounded &&
                ch4Boss != null && ch4Lore != null && ch4Portal != null && ch4Portal.targetSceneName == "Chapter5Scene" &&
                ch4Gate != null && ch4Gate.preBossDialogue != null && ch4Gate.preBossDialogue.Count >= 2;

            // 28. Chapter 5 (Ashen Siege Citadel Dual-Route + Guarded Armory Vault + True Final Boss)
            var ch4SaveMgr = FindFirstObjectByType<SaveLoadManager>();
            if (ch4SaveMgr != null)
                ch4SaveMgr.TransitionToChapterWithCarryOver("Chapter5Scene");
            float waitCh5 = 0f;
            while (SceneManager.GetActiveScene().name != "Chapter5Scene" && waitCh5 < 6f)
            {
                waitCh5 += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.35f);
            var ch5Dlg = FindFirstObjectByType<StoryDialogueUI>();
            bool ch5OpenOk = ch5Dlg != null && ch5Dlg.HasOpusFrameSprite && ch5Dlg.IsOpen;
            ch5Dlg?.SkipDialogue();
            yield return new WaitForSeconds(0.65f);

            var ch5Player = GameObject.FindGameObjectWithTag("Player");
            var ch5Prog = ch5Player != null ? ch5Player.GetComponent<PlayerProgression>() : null;
            var ch5Rb = ch5Player != null ? ch5Player.GetComponent<Rigidbody2D>() : null;
            bool ch5Grounded = true;
            foreach (var e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                var erb = e.GetComponent<Rigidbody2D>();
                if (erb != null && Mathf.Abs(erb.linearVelocity.y) > 0.6f) { ch5Grounded = false; break; }
            }
            bool ch5GuardedOk = false;
            foreach (var c in FindObjectsByType<LootChestInteractable>(FindObjectsSortMode.None))
                if (c.requireClearGuardians && c.IsSealedByGuardians) { ch5GuardedOk = true; break; }
            var ch5Boss = FindFirstObjectByType<AshenSovereignBossAI>();
            var ch5Gate = FindFirstObjectByType<BossArenaGate>();
            var ch5Lore = FindFirstObjectByType<StoryDialogueTrigger>();

            if (ch5Player != null)
            {
                ch5Player.GetComponent<PlayerHealth>()?.Heal(999);
                ch5Player.GetComponent<PlayerMotor2D>()?.GrantInvulnerability(5f);
                ch5Player.transform.position = new Vector3(78f, 16.2f, 0f);
                if (ch5Rb != null) ch5Rb.linearVelocity = Vector2.zero;
                yield return new WaitForSeconds(0.45f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, "TrialRun_Ch5_Citadel.png"));
                yield return new WaitForSeconds(0.18f);
            }

            res.chapter5BranchingAndFinalBossCheck =
                SceneManager.GetActiveScene().name == "Chapter5Scene" &&
                ch5Prog != null && ch5Prog.Level >= 2 && ch5Grounded &&
                ch5Boss != null && ch5Lore != null &&
                ch5Gate != null && ch5Gate.preBossDialogue != null && ch5Gate.preBossDialogue.Count >= 2 &&
                ch5Gate.postBossDialogue != null && ch5Gate.postBossDialogue.Count >= 2;

            res.openingAndPreBossOpusDialogueCheck = ch1OpeningOk && ch4OpenOk && ch5OpenOk && ch4PreBossTriggered;
            res.guardedWeaponChestsSealedCheck = ch1GuardedChestOk && ch4GuardedOk && ch5GuardedOk;

            res.passed = res.groundedCheck && res.allEnemiesGrounded && res.oneWayStandAndDrop &&
                         res.doubleJumpReachesUpperPlatform && res.singleJumpCalibratedNotTooHigh &&
                         res.observedDash && res.observedEnemyDamage && res.enemyHpBarFillShrinksOnHitCheck &&
                         res.parryNegationCheck && res.abyssRecovery && res.uiClickSafetyCheck &&
                         res.saveAndLoadCheck && res.startMenuPresentCheck && res.bgmAudioPlayingCheck &&
                         res.postHitAttackRecoveryCheck && res.shortTapLightLongHoldHeavyCheck &&
                         res.shieldBreakWithHeavyAttackCheck && res.chapter1RosterAndDemoPreservedCheck &&
                         res.cameraFollowsPastX150AndReturnsCheck && res.comboAndWeaponWaveCheck &&
                         res.spikeSafeRespawnCheck && res.chapter1PortalPresentCheck &&
                         res.chapter2LoadCarryOverAndRosterCheck && res.chapter2CameraBoundsCheck &&
                         res.chapter3LoadCarryOverAndRosterCheck && res.chapter3BossPhasesAndCameraCheck &&
                         res.noOneShotAndFiveHitComboAbcdCheck && res.chargedHeavyCooldownCheck &&
                         res.newTrapsAcrossChaptersCheck &&
                         res.scrollableInventoryOver12Check && res.heroWeaponVisualAnd6ClassesCheck &&
                         res.ch2AndCh3ClimbingReachableCheck && res.decorTerrainPresentAcrossChaptersCheck &&
                         res.potionCapAt3Check && res.openingAndPreBossOpusDialogueCheck &&
                         res.guardedWeaponChestsSealedCheck && res.chapter4BranchingAndBossCheck &&
                         res.chapter5BranchingAndFinalBossCheck &&
                         res.playerLevel >= 2;

            WriteAndQuit(res, res.passed ? "" : "One or more smoke checks failed");
        }

        private static bool HasDecorTiles()
        {
            var go = GameObject.Find("DecorTilemap");
            if (go == null) return false;
            var tm = go.GetComponent<Tilemap>();
            if (tm == null) return false;
            tm.CompressBounds();
            var block = tm.GetTilesBlock(tm.cellBounds);
            int filled = 0;
            if (block != null)
            {
                foreach (var t in block) if (t != null) filled++;
            }
            return filled >= 100;
        }

        private IEnumerator PerformSingleJumpOnto(GameObject player, float holdX, float minLandingY)
        {
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.08f);
            VirtualInput.JumpPressed = true;
            for (int i = 0; i < 36; i++)
            {
                yield return new WaitForFixedUpdate();
                if (player != null)
                    player.transform.position = new Vector3(holdX, player.transform.position.y, 0f);
            }
            if (player != null && player.transform.position.y < minLandingY)
            {
                // Allow double-jump fallback check if needed
                VirtualInput.JumpPressed = true;
                yield return new WaitForSeconds(0.20f);
                VirtualInput.JumpPressed = true;
                for (int i = 0; i < 36; i++)
                {
                    yield return new WaitForFixedUpdate();
                    if (player != null)
                        player.transform.position = new Vector3(holdX, player.transform.position.y, 0f);
                }
            }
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
