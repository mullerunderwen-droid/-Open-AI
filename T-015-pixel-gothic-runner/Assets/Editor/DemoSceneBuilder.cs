using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Combat;
using GothicRunner.Progression;
using GothicRunner.AI;
using GothicRunner.World;
using GothicRunner.Audio;
using GothicRunner.UI;

namespace GothicRunner.EditorTools
{
    public static class DemoSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/DemoScene.unity";
        private const string TilesDir = "Assets/ScriptableObjects/Tiles";

        public static void BuildSceneAndPrefabs()
        {
            ConfigureTagsAndLayers();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var items = ItemDatabaseCreator.CreateAllItems();
            var tiles = CreateTileAssets();
            Material litMat = FindOrCreateLitMaterial();
            Material rimMat = FindOrCreateRimMaterial();

            // 1. Camera + AudioListener + PostProcess Volume + Global Light 2D
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7.0f;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.09f, 1f);
            cam.transform.position = new Vector3(10f, 4.5f, -10f);
            camGo.AddComponent<AudioListener>();
            var uac = camGo.AddComponent<UniversalAdditionalCameraData>();
            uac.renderPostProcessing = true;
            var camCtrl = camGo.AddComponent<CameraController2D>();
            camCtrl.SetWorldBounds(new Vector2(8f, 3.5f), new Vector2(148f, 16f));

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = Urp2DSetupUtility.EnsurePostProcessProfile();

            var gLightGo = new GameObject("Global Light 2D");
            var gLight = gLightGo.AddComponent<Light2D>();
            gLight.lightType = Light2D.LightType.Global;
            gLight.color = new Color(0.55f, 0.64f, 0.86f, 1f);
            gLight.intensity = 0.64f;

            // 2. Parallax 3-Layer Backgrounds
            var bgRoot = new GameObject("ParallaxBackgroundRoot");
            AddParallaxLayer(bgRoot.transform, "BG_Far", camGo.transform, "BG_Far.png", 0.15f, 0.03f, "BackgroundFar", 0, new Color(0.85f, 0.88f, 0.96f, 1f), 7.5f);
            AddParallaxLayer(bgRoot.transform, "BG_Mid", camGo.transform, "BG_Mid.png", 0.45f, 0.08f, "BackgroundMid", 0, new Color(0.76f, 0.80f, 0.90f, 0.95f), 7.0f);
            AddParallaxLayer(bgRoot.transform, "BG_Near", camGo.transform, "BG_Near.png", 1.18f, 0.14f, "ParallaxNear", 0, new Color(0.9f, 0.9f, 0.95f, 0.55f), 6.2f);

            // 3. Tilemap Visuals + Exact Primitive BoxCollider2Ds (batchmode-safe)
            var gridGo = new GameObject("Grid");
            gridGo.AddComponent<Grid>();

            var groundGo = new GameObject("GroundTilemap");
            groundGo.transform.SetParent(gridGo.transform, false);
            groundGo.layer = LayerMask.NameToLayer("Ground");
            var groundTm = groundGo.AddComponent<Tilemap>();
            var groundTr = groundGo.AddComponent<TilemapRenderer>();
            groundTr.sortingLayerName = "World";
            groundTr.sortingOrder = 0;
            if (litMat != null) groundTr.sharedMaterial = litMat;

            var platGo = new GameObject("PlatformTilemap");
            platGo.transform.SetParent(gridGo.transform, false);
            platGo.layer = LayerMask.NameToLayer("OneWayPlatform");
            var platTm = platGo.AddComponent<Tilemap>();
            var platTr = platGo.AddComponent<TilemapRenderer>();
            platTr.sortingLayerName = "World";
            platTr.sortingOrder = 1;
            if (litMat != null) platTr.sharedMaterial = litMat;

            var collidersRoot = new GameObject("LevelColliders");
            var zeroFriction = new PhysicsMaterial2D("ZeroFriction") { friction = 0f, bounciness = 0f };
            SculptLevel(groundTm, platTm, collidersRoot.transform, zeroFriction, tiles);

            // 4. Prefabs & Actors
            var playerGo = BuildPlayerPrefab(items, litMat, rimMat);
            playerGo.transform.position = new Vector3(4f, 2.2f, 0f);
            camCtrl.SetTarget(playerGo.transform);

            var meleePrefab = BuildMeleeEnemyPrefab(items["ShadowDagger"], litMat, rimMat);
            var rangedPrefab = BuildRangedEnemyPrefab(items["HealthPotion"], litMat, rimMat);
            var bossPrefab = BuildBossPrefab(items["ExecutionerAxe"], litMat, rimMat);

            // Place Courtyard & Catacomb Enemies
            Object.Instantiate(meleePrefab, new Vector3(32f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(meleePrefab, new Vector3(47f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(meleePrefab, new Vector3(68f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(meleePrefab, new Vector3(95f, 2.2f, 0f), Quaternion.identity);

            Object.Instantiate(rangedPrefab, new Vector3(48f, 7.2f, 0f), Quaternion.identity);
            Object.Instantiate(rangedPrefab, new Vector3(74f, 6.2f, 0f), Quaternion.identity);
            Object.Instantiate(rangedPrefab, new Vector3(102f, 6.2f, 0f), Quaternion.identity);

            var bossInst = Object.Instantiate(bossPrefab, new Vector3(142f, 2.2f, 0f), Quaternion.identity);
            var bossAi = bossInst.GetComponent<ExecutionerBossAI>();

            // 5. Props, Lights, Zones, Quests, Interactables
            var worldRoot = new GameObject("WorldPropsAndTriggers");
            var tileSprites = OpusAssetImporter.LoadSpritesByName("Level_Tileset.png");

            // Torches with flickering warm PointLight2D
            int[] torchXs = { 4, 14, 24, 38, 56, 68, 86, 112, 126, 138, 149 };
            foreach (int tx in torchXs)
                CreateTorchWithLight(worldRoot.transform, new Vector3(tx, 3.2f, 0f), tileSprites.GetValueOrDefault("Prop_Torch"), litMat);
            CreateTorchWithLight(worldRoot.transform, new Vector3(68f, 16.5f, 0f), tileSprites.GetValueOrDefault("Prop_Torch"), litMat);

            // Zone Triggers
            CreateZoneTrigger(worldRoot.transform, "Zone_Camp", new Vector2(12f, 4f), new Vector2(22f, 12f), ZoneType.Camp, "营地圣坛", BgmTrack.CampTitle);
            CreateZoneTrigger(worldRoot.transform, "Zone_Courtyard", new Vector2(50f, 5f), new Vector2(52f, 14f), ZoneType.Courtyard, "荒废外庭", BgmTrack.Exploration);
            CreateZoneTrigger(worldRoot.transform, "Zone_Belltower", new Vector2(68f, 15.5f), new Vector2(26f, 8f), ZoneType.BelltowerBranch, "钟楼秘径（支线）", BgmTrack.Exploration);
            CreateZoneTrigger(worldRoot.transform, "Zone_Catacomb", new Vector2(98f, 5f), new Vector2(38f, 14f), ZoneType.Catacomb, "地下墓穴长桥", BgmTrack.Exploration);
            CreateZoneTrigger(worldRoot.transform, "Zone_BossArena", new Vector2(138f, 6f), new Vector2(34f, 14f), ZoneType.BossArena, "断罪大教堂", BgmTrack.Boss);

            // Camp Guide NPC + Belltower Rescued Scholar NPC
            CreateNpc(worldRoot.transform, "NPC_CampPilgrim", new Vector3(11f, 2.0f, 0f), tileSprites.GetValueOrDefault("Prop_NPC"), "巡礼向导", false, null, litMat);
            CreateNpc(worldRoot.transform, "NPC_BelltowerScholar", new Vector3(68f, 14.0f, 0f), tileSprites.GetValueOrDefault("Prop_NPC"), "被困学者", true, items["MoonlitKatana"], litMat);

            // Chests (Courtyard mid, Catacomb lower, Belltower Hidden Legendary)
            CreateChest(worldRoot.transform, "Chest_Courtyard", new Vector3(38f, 5.0f, 0f), tileSprites.GetValueOrDefault("Prop_Chest"), items["RubyRing"], false, litMat);
            CreateChest(worldRoot.transform, "Chest_Catacomb", new Vector3(92f, 2.0f, 0f), tileSprites.GetValueOrDefault("Prop_Chest"), items["InquisitorArmor"], false, litMat);
            CreateChest(worldRoot.transform, "Chest_HiddenBelfry", new Vector3(79f, 14.0f, 0f), tileSprites.GetValueOrDefault("Prop_Chest"), items["EmeraldAmulet"], true, litMat);

            // Checkpoint Shrine before Boss
            CreateCheckpoint(worldRoot.transform, new Vector3(112f, 2.0f, 0f), tileSprites.GetValueOrDefault("Prop_Pillar"), litMat);

            // Boss Arena Gate + Lock Wall
            var lockWallGo = new GameObject("BossArenaLeftLockWall");
            lockWallGo.transform.SetParent(worldRoot.transform, false);
            lockWallGo.layer = LayerMask.NameToLayer("Ground");
            lockWallGo.transform.position = new Vector3(120.5f, 7f, 0f);
            var lwCol = lockWallGo.AddComponent<BoxCollider2D>();
            lwCol.size = new Vector2(1f, 14f);
            lwCol.enabled = false;

            var gateGo = new GameObject("BossArenaGate");
            gateGo.transform.SetParent(worldRoot.transform, false);
            gateGo.transform.position = new Vector3(124f, 5f, 0f);
            var gateCol = gateGo.AddComponent<BoxCollider2D>();
            gateCol.isTrigger = true;
            gateCol.size = new Vector2(2f, 12f);
            var gate = gateGo.AddComponent<BossArenaGate>();
            gate.boss = bossAi;
            gate.leftLockWall = lwCol;
            StoryDialogueWiring.WirePreBossDialogue(gate, "Demo");

            // 6. Managers & Audio & SaveLoad
            var sysGo = new GameObject("GameSystems");
            sysGo.AddComponent<HitstopAndShakeManager>();
            Chapter1AssetImporter.WireDrawnVfx(sysGo.AddComponent<CombatVfxSpawner>());
            sysGo.AddComponent<QuestManager>();
            var saveMgr = sysGo.AddComponent<SaveLoadManager>();
            saveMgr.SetItemCatalog(new List<EquipmentItemSO>(items.Values));
            var audioMgr = sysGo.AddComponent<AudioManager>();
            WireAudioClips(audioMgr);

            // 7. Canvas HUD + Inventory + EventSystem
            BuildUiCanvas();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        private static void SculptLevel(Tilemap ground, Tilemap plat, Transform collidersRoot, PhysicsMaterial2D zeroFriction, Dictionary<string, Tile> t)
        {
            // Left & Right Arena Boundary Walls
            FillRectWithBox(ground, collidersRoot, zeroFriction, t["Wall_Stone"], -2, 0, -1, 18);
            FillRectWithBox(ground, collidersRoot, zeroFriction, t["Wall_Stone"], 156, 0, 158, 18);

            // Zone 1 Camp (0..23)
            FillGroundSurface(ground, collidersRoot, zeroFriction, t, 0, 23, 0, 1);

            // Zone 2 Courtyard (24..77): pit gap at 35..36, continuous floor 37..77 under Belltower
            FillGroundSurface(ground, collidersRoot, zeroFriction, t, 24, 34, 0, 1);
            FillGroundSurface(ground, collidersRoot, zeroFriction, t, 37, 77, 0, 1);

            // Courtyard One-Way Platforms (with starter stepping ledge before Chest_Courtyard)
            FillOneWay(plat, collidersRoot, t["Platform_Wood"], 30, 33, 2);
            FillOneWay(plat, collidersRoot, t["Platform_Stone"], 35, 41, 4);
            FillOneWay(plat, collidersRoot, t["Platform_Wood"], 45, 50, 6);
            FillOneWay(plat, collidersRoot, t["Platform_Stone"], 71, 76, 5);

            // Optional Branch: Belltower Wall-Jump Chimney (X=54 & X=60 walls, Y=4..13) + Roof (X=60..83, Y=12..13)
            FillOneWay(plat, collidersRoot, t["Platform_Wood"], 55, 59, 2);
            FillOneWay(plat, collidersRoot, t["Platform_Wood"], 55, 59, 4);
            FillRectWithBox(ground, collidersRoot, zeroFriction, t["Wall_Stone"], 54, 4, 54, 13);
            FillRectWithBox(ground, collidersRoot, zeroFriction, t["Wall_Stone"], 60, 5, 60, 13);
            FillGroundSurface(ground, collidersRoot, zeroFriction, t, 60, 83, 12, 13);

            // Zone 3 Catacomb Bridge (78..119)
            FillGroundSurface(ground, collidersRoot, zeroFriction, t, 78, 86, 0, 1);
            FillGroundSurface(ground, collidersRoot, zeroFriction, t, 89, 106, 0, 1);
            FillGroundSurface(ground, collidersRoot, zeroFriction, t, 108, 119, 0, 1);
            FillOneWay(plat, collidersRoot, t["Platform_Wood"], 98, 105, 5);

            // Zone 4 Cathedral Boss Arena (120..155)
            FillGroundSurface(ground, collidersRoot, zeroFriction, t, 120, 155, 0, 1);
        }

        private static void FillGroundSurface(Tilemap tm, Transform collidersRoot, PhysicsMaterial2D mat, Dictionary<string, Tile> t, int x0, int x1, int yBot, int yTop)
        {
            for (int x = x0; x <= x1; x++)
            {
                for (int y = yBot; y < yTop; y++)
                    tm.SetTile(new Vector3Int(x, y, 0), t["Wall_Stone"]);
                Tile topTile = x == x0 ? t["Ground_Left"] : (x == x1 ? t["Ground_Right"] : t["Ground_Mid"]);
                tm.SetTile(new Vector3Int(x, yTop, 0), topTile);
            }
            AddGroundBox(collidersRoot, mat, x0, yBot, x1, yTop);
        }

        private static void FillRectWithBox(Tilemap tm, Transform collidersRoot, PhysicsMaterial2D mat, Tile tile, int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    tm.SetTile(new Vector3Int(x, y, 0), tile);
            AddGroundBox(collidersRoot, mat, x0, y0, x1, y1);
        }

        private static void FillOneWay(Tilemap tm, Transform collidersRoot, Tile tile, int x0, int x1, int y)
        {
            for (int x = x0; x <= x1; x++)
                tm.SetTile(new Vector3Int(x, y, 0), tile);

            var go = new GameObject($"OneWay_{x0}_{x1}_Y{y}");
            go.transform.SetParent(collidersRoot, false);
            go.layer = LayerMask.NameToLayer("OneWayPlatform");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, y + 1f - 0.175f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(x1 - x0 + 1, 0.35f);
            col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
        }

        private static void AddGroundBox(Transform collidersRoot, PhysicsMaterial2D mat, int x0, int y0, int x1, int y1)
        {
            var go = new GameObject($"Ground_{x0}_{x1}_Y{y0}_{y1}");
            go.transform.SetParent(collidersRoot, false);
            go.layer = LayerMask.NameToLayer("Ground");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, (y0 + y1 + 1) * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(x1 - x0 + 1, y1 - y0 + 1);
            col.sharedMaterial = mat;
        }

        private static GameObject BuildPlayerPrefab(Dictionary<string, EquipmentItemSO> items, Material litMat, Material rimMat)
        {
            var go = new GameObject("Player");
            go.tag = "Player";
            go.layer = LayerMask.NameToLayer("Player");

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 10;
            if (litMat != null) sr.sharedMaterial = litMat;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.55f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            var zeroFriction = new PhysicsMaterial2D("ZeroFriction") { friction = 0f, bounciness = 0f };
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.72f, 1.48f);
            col.offset = new Vector2(0f, 0.74f);
            col.sharedMaterial = zeroFriction;

            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat);

            var inv = go.AddComponent<InventoryEquipmentManager>();
            inv.ConfigureStarters(items["StarterLongsword"], items["HealthPotion"]);
            go.AddComponent<PlayerProgression>();
            go.AddComponent<PlayerHealth>();

            var motor = go.AddComponent<PlayerMotor2D>();
            motor.idleFrames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Idle", 4);
            motor.runFrames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Run", 6);
            motor.jumpFrames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Jump", 2);
            motor.fallFrames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Fall", 2);
            motor.dashFrames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Dash", 3);
            motor.hitFrames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Hit", 2);
            sr.sprite = motor.idleFrames[0];

            var combat = go.AddComponent<PlayerCombat>();
            combat.attack1Frames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Attack1", 4);
            combat.attack2Frames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Attack2", 4);
            combat.attack3Frames = OpusAssetImporter.LoadRow("Player_Sheet.png", "Attack3", 4);
            combat.heavyAttackFrames = OpusAssetImporter.LoadRow("Player_Sheet.png", "HeavyAttack", 4);
            Chapter1AssetImporter.WireHeroWeaponVisual(go.AddComponent<PlayerEquippedWeaponVisual>());

            // Player subtle lantern light
            var plGo = new GameObject("PlayerLantern");
            plGo.transform.SetParent(go.transform, false);
            plGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var pl = plGo.AddComponent<Light2D>();
            pl.lightType = Light2D.LightType.Point;
            pl.color = new Color(1f, 0.85f, 0.65f, 1f);
            pl.intensity = 0.75f;
            pl.pointLightOuterRadius = 6.5f;

            PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Player.prefab");
            return go;
        }

        private static GameObject BuildMeleeEnemyPrefab(EquipmentItemSO drop, Material litMat, Material rimMat)
        {
            var go = new GameObject("Enemy_Melee");
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 8;
            if (litMat != null) sr.sharedMaterial = litMat;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.5f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.8f, 1.5f); col.offset = new Vector2(0f, 0.75f);

            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat);
            rim.SetDefaultRimColor(new Color(0.55f, 0.9f, 0.4f, 0.35f));

            var ai = go.AddComponent<MeleeGhoulAI>();
            ai.idleFrames = OpusAssetImporter.LoadRow("Enemy_Melee.png", "Idle", 4);
            ai.moveFrames = OpusAssetImporter.LoadRow("Enemy_Melee.png", "Move", 4);
            ai.attackFrames = OpusAssetImporter.LoadRow("Enemy_Melee.png", "Attack", 4);
            ai.hitFrames = OpusAssetImporter.LoadRow("Enemy_Melee.png", "Hit", 2);
            ai.deathFrames = OpusAssetImporter.LoadRow("Enemy_Melee.png", "Death", 4);
            ai.guaranteedDrop = drop;
            sr.sprite = ai.idleFrames[0];

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Enemy_Melee.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject BuildRangedEnemyPrefab(EquipmentItemSO drop, Material litMat, Material rimMat)
        {
            var go = new GameObject("Enemy_Ranged");
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 8;
            if (litMat != null) sr.sharedMaterial = litMat;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.5f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.75f, 1.5f); col.offset = new Vector2(0f, 0.75f);

            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat);
            rim.SetDefaultRimColor(new Color(0.72f, 0.42f, 1f, 0.42f));

            var ai = go.AddComponent<RangedCultistAI>();
            ai.idleFrames = OpusAssetImporter.LoadRow("Enemy_Ranged.png", "Idle", 4);
            ai.shootFrames = OpusAssetImporter.LoadRow("Enemy_Ranged.png", "Shoot", 4);
            ai.hitFrames = OpusAssetImporter.LoadRow("Enemy_Ranged.png", "Hit", 2);
            ai.deathFrames = OpusAssetImporter.LoadRow("Enemy_Ranged.png", "Death", 4);
            ai.projectileSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{OpusAssetImporter.ArtFolder}/Projectile.png");
            ai.guaranteedDrop = drop;
            sr.sprite = ai.idleFrames[0];

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Enemy_Ranged.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject BuildBossPrefab(EquipmentItemSO drop, Material litMat, Material rimMat)
        {
            var go = new GameObject("Boss_Elite");
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 9;
            if (litMat != null) sr.sharedMaterial = litMat;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.5f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.45f, 2.8f); col.offset = new Vector2(0f, 1.4f);

            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat);
            rim.SetDefaultRimColor(new Color(1f, 0.45f, 0.25f, 0.45f));

            var ai = go.AddComponent<ExecutionerBossAI>();
            ai.idleFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Idle", 4);
            ai.moveFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Move", 4);
            ai.attackAFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "AttackA", 4);
            ai.attackBFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "AttackB", 4);
            ai.hitFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Hit", 2);
            ai.deathFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Death", 4);
            ai.shockwaveSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{OpusAssetImporter.ArtFolder}/Projectile.png");
            ai.guaranteedDrop = drop;
            sr.sprite = ai.idleFrames[0];

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Boss_Elite.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static void AddParallaxLayer(Transform parent, string name, Transform cam, string fileName, float fx, float fy, string layer, int order, Color tint, float yPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{OpusAssetImporter.ArtFolder}/{fileName}");
            var ctrl = go.AddComponent<ParallaxLayerController>();
            ctrl.Configure(cam, sp, fx, fy, layer, order, tint, yPos);
        }

        private static void CreateTorchWithLight(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("Torch");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "World"; sr.sortingOrder = 2;
            if (litMat != null) sr.sharedMaterial = litMat;

            var lGo = new GameObject("TorchLight");
            lGo.transform.SetParent(go.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var l = lGo.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = new Color(1f, 0.56f, 0.24f, 1f);
            l.intensity = 1.25f;
            l.pointLightOuterRadius = 7.5f;
        }

        private static void CreateZoneTrigger(Transform parent, string name, Vector2 pos, Vector2 size, ZoneType zone, string displayName, BgmTrack bgm)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = size;
            var zt = go.AddComponent<ZoneTrigger2D>();
            zt.zoneType = zone; zt.zoneDisplayName = displayName; zt.defaultBgm = bgm;
        }

        private static void CreateNpc(Transform parent, string name, Vector3 pos, Sprite sprite, string npcName, bool isScholar, EquipmentItemSO reward, Material litMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(1.4f, 1.8f); col.offset = new Vector2(0f, 0.9f);
            var npc = go.AddComponent<NpcInteractable>();
            npc.persistentId = name;
            npc.npcName = npcName; npc.isBelltowerScholar = isScholar; npc.rewardWeapon = reward;
        }

        private static void CreateChest(Transform parent, string name, Vector3 pos, Sprite sprite, EquipmentItemSO reward, bool isBelfry, Material litMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(1.2f, 1.2f); col.offset = new Vector2(0f, 0.6f);
            var chest = go.AddComponent<LootChestInteractable>();
            chest.persistentId = name;
            chest.rewardItem = reward; chest.isHiddenBelfryChest = isBelfry;
        }

        private static void CreateCheckpoint(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("CheckpointShrine");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(1.6f, 2.2f); col.offset = new Vector2(0f, 1.1f);
            go.AddComponent<CheckpointShrine>();
        }

        private static void WireAudioClips(AudioManager mgr)
        {
            var bgms = new List<BgmEntry>
            {
                new BgmEntry { track = BgmTrack.CampTitle, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/BGM_CampTitle.wav") },
                new BgmEntry { track = BgmTrack.Exploration, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/BGM_Exploration.wav") },
                new BgmEntry { track = BgmTrack.Combat, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/BGM_Combat.wav") },
                new BgmEntry { track = BgmTrack.Boss, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/BGM_Boss.wav") }
            };
            var sfxs = new List<SfxEntry>
            {
                new SfxEntry { id = SfxId.Jump, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_Jump.wav") },
                new SfxEntry { id = SfxId.Dash, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_Dash.wav") },
                new SfxEntry { id = SfxId.SlashLight, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_SlashLight.wav") },
                new SfxEntry { id = SfxId.SlashHeavy, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_SlashHeavy.wav") },
                new SfxEntry { id = SfxId.HitEnemy, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_HitEnemy.wav") },
                new SfxEntry { id = SfxId.ParryClang, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_ParryClang.wav") },
                new SfxEntry { id = SfxId.PlayerHurt, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_PlayerHurt.wav") },
                new SfxEntry { id = SfxId.ProjectileCast, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_ProjectileCast.wav") },
                new SfxEntry { id = SfxId.LevelUp, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_LevelUp.wav") },
                new SfxEntry { id = SfxId.ChestOpen, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_ChestOpen.wav") },
                new SfxEntry { id = SfxId.ParrySuccess, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_ParrySuccess.wav") },
                new SfxEntry { id = SfxId.TrapTrigger, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_TrapTrigger.wav") }
            };
            mgr.SetLibrary(bgms, sfxs);
        }

        private static void BuildUiCanvas()
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            var canvasGo = new GameObject("HUDCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var uiSprites = OpusAssetImporter.LoadSpritesByName("UI_Frames.png");
            var hud = canvasGo.AddComponent<GameHudUI>();
            hud.uiBarFrameSprite = uiSprites.GetValueOrDefault("UI_BarFull");

            canvasGo.AddComponent<InventoryWindowUI>();
            canvasGo.AddComponent<MobileTouchControlsUI>();
            canvasGo.AddComponent<StartAndSaveMenuUI>();
            StoryDialogueWiring.AttachDialogueUi(canvasGo.transform, "Demo");
        }

        private static Dictionary<string, Tile> CreateTileAssets()
        {
            Directory.CreateDirectory(TilesDir);
            var sprites = OpusAssetImporter.LoadSpritesByName("Level_Tileset.png");
            var dict = new Dictionary<string, Tile>();
            string[] keys = { "Ground_Left", "Ground_Mid", "Ground_Right", "Wall_Stone", "Platform_Wood", "Platform_Stone" };
            foreach (var k in keys)
            {
                string path = $"{TilesDir}/Tile_{k}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    AssetDatabase.CreateAsset(tile, path);
                }
                tile.sprite = sprites.GetValueOrDefault(k);
                tile.colliderType = Tile.ColliderType.Grid;
                EditorUtility.SetDirty(tile);
                dict[k] = tile;
            }
            AssetDatabase.SaveAssets();
            return dict;
        }

        private static Material FindOrCreateLitMaterial()
        {
            const string path = "Assets/ScriptableObjects/Settings/Mat_SpriteLit.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (shader == null) return null;
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material FindOrCreateRimMaterial()
        {
            const string path = "Assets/ScriptableObjects/Settings/Mat_SpriteRim.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void ConfigureTagsAndLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            SetLayer(layers, 6, "Ground");
            SetLayer(layers, 7, "OneWayPlatform");
            SetLayer(layers, 8, "Player");
            SetLayer(layers, 9, "Enemy");
            SetLayer(layers, 10, "Projectile");

            var sortingLayers = tagManager.FindProperty("m_SortingLayers");
            string[] sNames = { "Default", "BackgroundFar", "BackgroundMid", "World", "Actors", "Foreground", "ParallaxNear" };
            sortingLayers.arraySize = sNames.Length;
            for (int i = 0; i < sNames.Length; i++)
            {
                var el = sortingLayers.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("name").stringValue = sNames[i];
                el.FindPropertyRelative("uniqueID").intValue = i == 0 ? 0 : 100 + i;
            }
            tagManager.ApplyModifiedProperties();

            // Physics2D: Player & Enemy don't collide with each other's solid bodies; Projectiles don't collide with Enemies
            Physics2D.IgnoreLayerCollision(8, 9, true);
            Physics2D.IgnoreLayerCollision(9, 9, true);
            Physics2D.IgnoreLayerCollision(9, 10, true);
            Physics2D.IgnoreLayerCollision(7, 10, true);
        }

        private static void SetLayer(SerializedProperty layers, int idx, string name)
        {
            var sp = layers.GetArrayElementAtIndex(idx);
            if (sp != null) sp.stringValue = name;
        }
    }
}
