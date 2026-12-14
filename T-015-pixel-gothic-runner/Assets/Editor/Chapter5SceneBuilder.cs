using System.Collections.Generic;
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
    /// <summary>
    /// Chapter 5: Ashen Citadel & Spire of the First Flame (100% Claude Opus Assets).
    /// Genuine Dual-Route Siege Fortress (X=62..352):
    ///   - Upper Siege Route (Y=15..24): Molten Ramparts with Flame Geysers, Pendulum Blades & Guarded [BloodchaliceRing]
    ///   - Lower Cloister Route (Y=2..9): Shadow Monastery Gauntlet & Guarded Armory Vault [AshenHalberdAxe]
    ///   - Convergence Grand Ascent (X=355..410) -> Throne Boss Arena (X=412..508, Y=12)
    ///   - True Final Boss: Ashen Sovereign Solaris (3-Phase Opus Boss_Elite Molten-Gold) -> [SovereignFlameBlade] + Epilogue!
    /// </summary>
    public static class Chapter5SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Chapter5Scene.unity";
        private const string OpusTilesDir = "Assets/ScriptableObjects/Tiles";

        public static void BuildChapter5Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var items = ItemDatabaseCreator.CreateAllItems();
            var opusTiles = LoadOrCreateOpusTiles();
            var opusSprites = OpusAssetImporter.LoadSpritesByName("Level_Tileset.png");

            Material litMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteLit.mat");
            Material rimMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteRim.mat");

            // 1. Camera + PostProcess + Burning Ember Global Light
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 7.2f;
            cam.backgroundColor = new Color(0.11f, 0.04f, 0.03f, 1f);
            cam.transform.position = new Vector3(10f, 5.5f, -10f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var camCtrl = camGo.AddComponent<CameraController2D>();
            camCtrl.SetWorldBounds(new Vector2(8f, -1f), new Vector2(502f, 34f));

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = Urp2DSetupUtility.EnsurePostProcessProfile();

            var gLightGo = new GameObject("Global Light 2D");
            var gLight = gLightGo.AddComponent<Light2D>();
            gLight.lightType = Light2D.LightType.Global;
            gLight.color = new Color(1.00f, 0.72f, 0.50f, 1f);
            gLight.intensity = 0.74f;

            // 2. Opus 3-Layer Parallax Backgrounds (Molten Ember Citadel Palette)
            var bgRoot = new GameObject("ParallaxBackgroundRoot");
            AddOpusParallax(bgRoot.transform, "BG_Far", camGo.transform, "BG_Far.png", 0.15f, 0.03f, "BackgroundFar", 0, new Color(1.00f, 0.60f, 0.42f, 1f), 7.5f);
            AddOpusParallax(bgRoot.transform, "BG_Mid", camGo.transform, "BG_Mid.png", 0.45f, 0.08f, "BackgroundMid", 0, new Color(0.92f, 0.58f, 0.44f, 0.94f), 7.0f);
            AddOpusParallax(bgRoot.transform, "BG_Near", camGo.transform, "BG_Near.png", 1.15f, 0.14f, "ParallaxNear", 0, new Color(1.00f, 0.76f, 0.54f, 0.52f), 6.2f);

            // 3. Opus Tilemap Grid (Molten Obsidian-Bronze Tint)
            var gridGo = new GameObject("Grid");
            gridGo.AddComponent<Grid>();
            var decorTm = GothicTerrainDecorator.CreateDecorLayer(gridGo.transform, litMat, new Color(0.68f, 0.44f, 0.36f, 1f));
            var groundTm = CreateTilemapLayer(gridGo.transform, "GroundTilemap", "Ground", 0, litMat, new Color(0.94f, 0.72f, 0.58f, 1f));
            var platTm = CreateTilemapLayer(gridGo.transform, "PlatformTilemap", "OneWayPlatform", 1, litMat, new Color(0.98f, 0.80f, 0.62f, 1f));
            var collidersRoot = new GameObject("LevelColliders");
            var zeroFriction = new PhysicsMaterial2D("ZeroFrictionCh5") { friction = 0f, bounciness = 0f };
            var worldRoot = new GameObject("WorldPropsAndTriggers");

            // 4. Sculpt Dual-Route Ashen Siege Citadel (510 units)
            SculptWorld(decorTm, groundTm, platTm, collidersRoot.transform, worldRoot.transform, zeroFriction, opusTiles, opusSprites, items, litMat);

            // 5. Player
            var playerGo = BuildPlayer(items, litMat, rimMat);
            playerGo.transform.position = new Vector3(6f, 2.2f, 0f);
            camCtrl.SetTarget(playerGo.transform);

            // 6. Enemies & Chapter 5 True Final Boss
            SpawnEnemiesAndBoss(worldRoot.transform, items, opusSprites, litMat, rimMat);

            // 7. Systems
            var sysGo = new GameObject("GameSystems");
            sysGo.AddComponent<HitstopAndShakeManager>();
            Chapter1AssetImporter.WireDrawnVfx(sysGo.AddComponent<CombatVfxSpawner>());
            sysGo.AddComponent<QuestManager>();
            var atmo = sysGo.AddComponent<ZoneAtmosphereController>();
            atmo.globalLight = gLight;
            var saveMgr = sysGo.AddComponent<SaveLoadManager>();
            saveMgr.SetItemCatalog(new List<EquipmentItemSO>(items.Values));
            var audioMgr = sysGo.AddComponent<AudioManager>();
            WireAudioClips(audioMgr);

            // 8. UI Canvas (with Opus Pixel StoryDialogueUI!)
            BuildUiCanvas();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        private static void SculptWorld(Tilemap decor, Tilemap ground, Tilemap plat, Transform colRoot, Transform worldRoot,
            PhysicsMaterial2D mat, Dictionary<string, Tile> t, Dictionary<string, Sprite> sp,
            Dictionary<string, EquipmentItemSO> items, Material litMat)
        {
            var projSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{OpusAssetImporter.ArtFolder}/Projectile.png");
            FillRectWithBox(ground, colRoot, mat, t["Wall_Stone"], -2, 0, -1, 30);
            FillRectWithBox(ground, colRoot, mat, t["Wall_Stone"], 510, 0, 512, 30);

            // === ZONE 1: ASHEN GATEHOUSE & SIEGE CROSSROADS (0..64, top Y=2.0) ===
            FillGroundSurface(ground, colRoot, mat, t, 0, 64, 0, 1);
            CreateCheckpoint(worldRoot, "Ch5_Shrine_Gate", new Vector3(10f, 2.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), litMat);
            CreateNpc(worldRoot, "Ch5_NPC_Oracle", new Vector3(16f, 2.0f, 0f), sp.GetValueOrDefault("Prop_NPC"), "灰烬先知", false, null, litMat);
            CreateNpc(worldRoot, "Ch5_NPC_Smith", new Vector3(24f, 2.0f, 0f), sp.GetValueOrDefault("Prop_NPC"), "王庭锻造大师", false, items["EclipseElixir"], litMat, true, items["EclipseElixir"]);
            CreateZoneTrigger(worldRoot, "Zone_Ch5_Gate", new Vector2(30f, 6f), new Vector2(60f, 14f), ZoneType.Camp, "第五章 · 灰烬王庭城门前哨", BgmTrack.CampTitle);

            StoryDialogueWiring.CreateLoreTrigger(worldRoot, "Ch5_Crossroads_Lore", new Vector2(56f, 5f), new Vector2(4f, 10f),
                "Ch5_Crossroads", StoryDialogueWiring.BuildCh5CrossroadsDialogue());

            // Siege Wall Ascent Steps to Upper Ramparts (strictly <= 2.0u per step! Y=2 -> 4 -> 6 -> 8 -> 10 -> 12 -> 14 -> 16)
            FillOneWay(plat, colRoot, t["Platform_Stone"], 52, 59, 3);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 57, 64, 5);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 52, 60, 7);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 57, 65, 9);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 53, 61, 11);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 58, 66, 13);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 60, 68, 15); // top 16 -> enters Upper Ramparts!

            // =========================================================================
            // === BRANCH A (UPPER SIEGE ROUTE, Y=16..24, X=66..350): MOLTEN RAMPARTS ===
            // =========================================================================
            FillGroundSurface(ground, colRoot, mat, t, 66, 118, 14, 15); // top 16
            CreateFlameGeyser(worldRoot, new Vector3(84f, 16.0f, 0f), 28, 0f, sp.GetValueOrDefault("Prop_Torch"), new Color(1f, 0.42f, 0.14f, 0.94f), litMat);
            CreateFlameGeyser(worldRoot, new Vector3(102f, 16.0f, 0f), 28, 0.8f, sp.GetValueOrDefault("Prop_Torch"), new Color(1f, 0.42f, 0.14f, 0.94f), litMat);
            CreateMovingPlatform(worldRoot, "Ch5_Drawbridge1", new Vector3(121f, 16.4f, 0f), new Vector3(131f, 17.8f, 0f), 3.4f, sp.GetValueOrDefault("Platform_Wood"), litMat);
            FillGroundSurface(ground, colRoot, mat, t, 134, 194, 16, 17); // top 18
            CreatePendulumBlade(worldRoot, new Vector3(154f, 23.6f, 0f), 36, 0.2f, sp.GetValueOrDefault("Prop_Chain"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(172f, 23.6f, 0f), 36, 0.9f, sp.GetValueOrDefault("Prop_Chain"), litMat);
            CreateWallDartTrap(worldRoot, new Vector3(193f, 19.2f, 0f), Vector2.left, 1.9f, 0.3f, 26f, sp.GetValueOrDefault("Prop_Pillar"), projSprite, litMat);
            // Mid Rampart Drop/Climb Shaft at X=196..202
            FillOneWay(plat, colRoot, t["Platform_Wood"], 196, 202, 16);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 196, 202, 14);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 196, 202, 12);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 196, 202, 10);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 196, 202, 8);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 196, 202, 6);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 196, 202, 4);
            // Upper Siege Bastion & Guarded War-Chest (X=204..320)
            FillGroundSurface(ground, colRoot, mat, t, 204, 256, 16, 17); // top 18
            CreateCrusherPillar(worldRoot, new Vector3(226f, 22.4f, 0f), 3.3f, 36, 0.1f, sp.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(260f, 18.2f, 0f), 3.2f, sp.GetValueOrDefault("Platform_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, t, 264, 320, 17, 18); // top 19
            CreateChest(worldRoot, "Ch5_Chest_RampartRing", new Vector3(310f, 19.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), items["EclipseGreatsword"], true, litMat, requireGuardians: true, guardRadius: 20f);
            // Controlled Descent to Grand Ascent Plaza (Y=19 -> 17 -> 15 -> 13 -> 11 -> 9 -> 7 -> 6!)
            FillOneWay(plat, colRoot, t["Platform_Stone"], 322, 329, 16);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 327, 334, 14);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 332, 339, 12);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 337, 344, 10);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 342, 349, 8);
            CreateZoneTrigger(worldRoot, "Zone_Ch5_UpperRamparts", new Vector2(205f, 20f), new Vector2(265f, 12f), ZoneType.BelltowerBranch, "上路攻城 · 外城熔岩壁垒", BgmTrack.Exploration);

            // =========================================================================
            // === BRANCH B (LOWER CLOISTER ROUTE, Y=2..10, X=65..354): SHADOW CLOISTER ===
            // =========================================================================
            FillGroundSurface(ground, colRoot, mat, t, 65, 138, 0, 1); // top 2
            CreateCrusherPillar(worldRoot, new Vector3(90f, 6.4f, 0f), 3.3f, 34, 0.2f, sp.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(114f, 6.4f, 0f), 3.3f, 34, 0.8f, sp.GetValueOrDefault("Wall_Stone"), litMat);
            // Molten Magma Trench (X=139..176)
            FillGroundSurface(ground, colRoot, mat, t, 139, 176, 0, 0);
            CreateMiasmaZone(worldRoot, new Vector3(157f, 1.4f, 0f), 34f, 18f, new Color(1.0f, 0.32f, 0.10f, 0.52f));
            FillOneWay(plat, colRoot, t["Platform_Stone"], 142, 149, 3);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 153, 161, 4);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 165, 173, 3);
            // Shadow Armory & Guarded Trial Vault (X=177..354) -> Guarded Legendary [AshenHalberdAxe]!
            FillGroundSurface(ground, colRoot, mat, t, 177, 354, 0, 1); // top 2
            CreateBloodAltar(worldRoot, "Ch5_Altar_Cloister", new Vector3(186f, 2.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), "暗影鲜血祭坛", litMat);
            CreateWallDartTrap(worldRoot, new Vector3(238f, 3.2f, 0f), Vector2.left, 1.9f, 0.1f, 26f, sp.GetValueOrDefault("Prop_Pillar"), projSprite, litMat);
            // Guarded Shadow Armory Balcony at X=264..304 (top Y=6.0)
            FillOneWay(plat, colRoot, t["Platform_Wood"], 255, 262, 3); // step up top 4
            FillOneWay(plat, colRoot, t["Platform_Stone"], 264, 304, 5); // vault floor top 6
            CreateChest(worldRoot, "Ch5_Chest_AshenHalberd", new Vector3(294f, 6.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), items["AshenHalberdAxe"], false, litMat, requireGuardians: true, guardRadius: 22f);
            CreatePendulumBlade(worldRoot, new Vector3(328f, 7.6f, 0f), 36, 0.5f, sp.GetValueOrDefault("Prop_Chain"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch5_LowerCloister", new Vector2(205f, 5f), new Vector2(270f, 10f), ZoneType.Catacomb, "下路潜行 · 内殿暗影回廊", BgmTrack.Exploration);

            // =========================================================================
            // === CONVERGENCE GRAND ASCENT (355..412, strictly <=2.0u steps!) ===
            // =========================================================================
            FillOneWay(plat, colRoot, t["Platform_Stone"], 349, 355, 3); // Lower Y=2 -> 4
            FillGroundSurface(ground, colRoot, mat, t, 355, 372, 4, 5); // top 6
            CreateCheckpoint(worldRoot, "Ch5_Shrine_Ascent", new Vector3(362f, 6.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), litMat);
            FillGroundSurface(ground, colRoot, mat, t, 373, 386, 6, 7); // top 8 (+2.0)
            CreateFlameGeyser(worldRoot, new Vector3(380f, 8.0f, 0f), 28, 0.4f, sp.GetValueOrDefault("Prop_Torch"), new Color(1f, 0.48f, 0.12f, 0.94f), litMat);
            FillGroundSurface(ground, colRoot, mat, t, 387, 399, 8, 9); // top 10 (+2.0)
            CreateBloodAltar(worldRoot, "Ch5_Altar_RoyalSteps", new Vector3(393f, 10.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), "王庭初火祭坛", litMat);

            // =========================================================================
            // === ZONE 5: SOVEREIGN THRONE FINAL BOSS ARENA (400..510, top Y=12.0) ===
            // =========================================================================
            FillGroundSurface(ground, colRoot, mat, t, 400, 510, 10, 11); // top 12 (+2.0)
            CreateChest(worldRoot, "Ch5_Chest_FinalSupply", new Vector3(408f, 12.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), items["EclipseElixir"], false, litMat);
            CreateCheckpoint(worldRoot, "Ch5_Shrine_Throne", new Vector3(414f, 12.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), litMat);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 444, 452, 14);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 476, 484, 14);
            CreateZoneTrigger(worldRoot, "Zone_Ch5_BossArena", new Vector2(464f, 17f), new Vector2(72f, 20f), ZoneType.BossArena, "初火终焉王座 · 最终决战", BgmTrack.Boss);

            // Grand Five-Chapter Victory Monument!
            var monumentGo = new GameObject("FiveChapterVictoryMonument");
            monumentGo.transform.SetParent(worldRoot, false);
            monumentGo.transform.position = new Vector3(498f, 12.0f, 0f);
            var mSr = monumentGo.AddComponent<SpriteRenderer>();
            mSr.sprite = sp.GetValueOrDefault("Prop_Pillar");
            mSr.sortingLayerName = "World"; mSr.sortingOrder = 5;
            if (litMat != null) mSr.sharedMaterial = litMat;
            var mCol = monumentGo.AddComponent<BoxCollider2D>();
            mCol.isTrigger = true; mCol.size = new Vector2(1.8f, 2.8f); mCol.offset = new Vector2(0f, 1.3f);
            var mLightGo = new GameObject("MonumentLight");
            mLightGo.transform.SetParent(monumentGo.transform, false);
            mLightGo.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var mLight = mLightGo.AddComponent<Light2D>();
            mLight.lightType = Light2D.LightType.Point;
            mLight.color = new Color(1f, 0.84f, 0.30f, 1f);
            mLight.pointLightOuterRadius = 7f;
            var portal = monumentGo.AddComponent<ChapterTransitionPortal>();
            portal.targetSceneName = "";
            portal.portalTitle = "五章史诗终焉纪念碑";

            // Warm Molten-Gold Torches & Supply Urns (grounded cleanly on stone parapet!)
            foreach (Vector3 tp in new[] {
                new Vector3(12f, 2.6f, 0f), new Vector3(40f, 2.6f, 0f),
                new Vector3(80f, 16.6f, 0f), new Vector3(148f, 18.6f, 0f), new Vector3(220f, 18.6f, 0f), new Vector3(284f, 19.6f, 0f),
                new Vector3(84f, 2.6f, 0f), new Vector3(186f, 2.6f, 0f), new Vector3(276f, 6.6f, 0f), new Vector3(336f, 2.6f, 0f),
                new Vector3(364f, 6.6f, 0f), new Vector3(392f, 10.6f, 0f), new Vector3(424f, 12.6f, 0f), new Vector3(464f, 12.6f, 0f), new Vector3(494f, 12.6f, 0f)
            })
                CreateTorchWithLight(worldRoot, tp, sp.GetValueOrDefault("Prop_Torch"), litMat, new Color(1f, 0.62f, 0.22f, 1f));

            foreach (Vector3 up in new[] { new Vector3(34f, 2.0f, 0f), new Vector3(144f, 18.0f, 0f), new Vector3(212f, 2.0f, 0f), new Vector3(368f, 6.0f, 0f), new Vector3(410f, 12.0f, 0f) })
                CreateBreakableUrn(worldRoot, up, sp.GetValueOrDefault("Prop_Chest"), litMat);

            // Opus Citadel Architectural Depth & Walkable Arches
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, t, 4, 50, 8, 2, 7, true);
            GothicTerrainDecorator.PaintColonnade(decor, t, 68, 116, 10, 2, 13, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, t, 266, 318, 8, 19, 24, true);
            GothicTerrainDecorator.PaintBackWall(decor, t, 180, 348, 2, 13, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, t, 356, 398, 8, 10, 15, true);
            GothicTerrainDecorator.PaintBackWall(decor, t, 424, 504, 12, 23, true);
            GothicTerrainDecorator.PaintColonnade(decor, t, 420, 504, 8, 12, 23, true);
        }

        private static void SpawnEnemiesAndBoss(Transform worldRoot, Dictionary<string, EquipmentItemSO> items,
            Dictionary<string, Sprite> opusSprites, Material litMat, Material rimMat)
        {
            var emberMelee = BuildOpusEnemy("Enemy_AshenKnight", typeof(MeleeGhoulAI), "Enemy_Melee.png", items["HealthPotion"], litMat, rimMat,
                new Color(1.00f, 0.68f, 0.52f, 1f), new Color(1f, 0.45f, 0.18f, 0.60f), 2.45f, 2.05f, "灰烬禁卫军");
            var emberRanged = BuildOpusEnemy("Enemy_EmberPyromancer", typeof(RangedCultistAI), "Enemy_Ranged.png", items["ManaPotion"], litMat, rimMat,
                new Color(1.00f, 0.72f, 0.44f, 1f), new Color(1f, 0.55f, 0.16f, 0.60f), 2.35f, 1.95f, "余烬火术师");
            var royalGuard = BuildOpusEnemy("Enemy_RoyalShieldGuard", typeof(ShieldSkeletonAI), "Enemy_Melee.png", items["EclipseElixir"], litMat, rimMat,
                new Color(1.00f, 0.80f, 0.46f, 1f), new Color(1f, 0.78f, 0.25f, 0.70f), 2.65f, 2.15f, "王庭赤金盾卫");

            // Entry skirmish
            Object.Instantiate(emberMelee, new Vector3(44f, 2.2f, 0f), Quaternion.identity);

            // Upper Ramparts Enemies + Guarded War-Chest (X=310)
            Object.Instantiate(emberRanged, new Vector3(92f, 16.2f, 0f), Quaternion.identity);
            Object.Instantiate(royalGuard, new Vector3(146f, 18.2f, 0f), Quaternion.identity);
            Object.Instantiate(emberRanged, new Vector3(182f, 18.2f, 0f), Quaternion.identity);
            Object.Instantiate(emberMelee, new Vector3(216f, 18.2f, 0f), Quaternion.identity);
            Object.Instantiate(royalGuard, new Vector3(296f, 19.2f, 0f), Quaternion.identity);
            Object.Instantiate(emberRanged, new Vector3(304f, 19.2f, 0f), Quaternion.identity);
            Object.Instantiate(emberMelee, new Vector3(314f, 19.2f, 0f), Quaternion.identity);

            // Lower Cloister Enemies + Guarded Shadow Armory Vault [AshenHalberdAxe] (X=294)
            Object.Instantiate(emberMelee, new Vector3(82f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(royalGuard, new Vector3(124f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(emberRanged, new Vector3(210f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(royalGuard, new Vector3(276f, 6.2f, 0f), Quaternion.identity);
            Object.Instantiate(emberMelee, new Vector3(286f, 6.2f, 0f), Quaternion.identity);
            Object.Instantiate(emberRanged, new Vector3(298f, 6.2f, 0f), Quaternion.identity);
            Object.Instantiate(royalGuard, new Vector3(340f, 2.2f, 0f), Quaternion.identity);

            // Grand Ascent Royal Vanguard
            Object.Instantiate(royalGuard, new Vector3(378f, 8.2f, 0f), Quaternion.identity);

            // True Final Boss: Ashen Sovereign Solaris (Opus Boss_Elite.png Molten-Gold!)
            var bossGo = new GameObject("Boss_AshenSovereign");
            bossGo.tag = "Enemy"; bossGo.layer = LayerMask.NameToLayer("Enemy");
            bossGo.transform.position = new Vector3(482f, 12.2f, 0f);
            bossGo.transform.localScale = new Vector3(1.24f, 1.24f, 1f);
            var sr = bossGo.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 11;
            sr.color = new Color(1.00f, 0.78f, 0.42f, 1f);
            if (rimMat != null) sr.sharedMaterial = rimMat;
            var rb = bossGo.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.2f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = bossGo.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.50f, 2.55f); col.offset = new Vector2(0f, 1.28f);
            bossGo.AddComponent<SpriteSheetAnimator>();
            var rim = bossGo.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat);
            rim.SetDefaultRimColor(new Color(1f, 0.74f, 0.24f, 0.80f));
            var ai = bossGo.AddComponent<AshenSovereignBossAI>();
            ai.guaranteedDrop = items["SovereignFlameBlade"];
            ai.ApplyDifficultyScaling(1.0f, 1.55f);
            ai.idleFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Idle", 4);
            ai.moveFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Move", 4);
            ai.attackAFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "AttackA", 4);
            ai.attackBFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "AttackB", 4);
            ai.hitFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Hit", 2);
            ai.deathFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Death", 4);
            ai.flameWaveSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{OpusAssetImporter.ArtFolder}/Projectile.png");
            if (ai.idleFrames.Length > 0) sr.sprite = ai.idleFrames[0];

            // Final Boss Arena Gate + Pre-Boss Dialogue + Epilogue!
            var lwGo = new GameObject("Ch5BossLockWall");
            lwGo.transform.SetParent(worldRoot, false); lwGo.layer = LayerMask.NameToLayer("Ground");
            lwGo.transform.position = new Vector3(425f, 18f, 0f);
            var lwCol = lwGo.AddComponent<BoxCollider2D>(); lwCol.size = new Vector2(1f, 16f); lwCol.enabled = false;

            var gateGo = new GameObject("Ch5BossArenaGate");
            gateGo.transform.SetParent(worldRoot, false);
            gateGo.transform.position = new Vector3(428f, 16f, 0f);
            var gCol = gateGo.AddComponent<BoxCollider2D>(); gCol.isTrigger = true; gCol.size = new Vector2(2f, 14f);
            var gate = gateGo.AddComponent<BossArenaGate>();
            gate.boss = ai; gate.leftLockWall = lwCol; gate.arenaCameraCenter = new Vector2(464f, 16.2f);
            StoryDialogueWiring.WirePreBossDialogue(gate, "Ch5", ai.idleFrames.Length > 0 ? ai.idleFrames[0] : null, new Color(1.00f, 0.78f, 0.42f, 1f));

            Object.DestroyImmediate(emberMelee);
            Object.DestroyImmediate(emberRanged);
            Object.DestroyImmediate(royalGuard);
        }

        private static GameObject BuildOpusEnemy(string name, System.Type aiType, string opusSheet, EquipmentItemSO drop,
            Material litMat, Material rimMat, Color bodyTint, Color rimColor, float hpMult, float dmgMult, string title)
        {
            var go = new GameObject(name);
            go.tag = "Enemy"; go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 8;
            sr.color = bodyTint;
            if (rimMat != null) sr.sharedMaterial = rimMat;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.2f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.85f, 1.38f); col.offset = new Vector2(0f, 0.69f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat);
            rim.SetDefaultRimColor(rimColor);

            var ai = (EnemyBase)go.AddComponent(aiType);
            ai.guaranteedDrop = drop; ai.ApplyDifficultyScaling(hpMult, dmgMult); ai.enemyTitle = title;

            if (ai is MeleeGhoulAI m)
            {
                m.idleFrames = OpusAssetImporter.LoadRow(opusSheet, "Idle", 4);
                m.moveFrames = OpusAssetImporter.LoadRow(opusSheet, "Move", 4);
                m.attackFrames = OpusAssetImporter.LoadRow(opusSheet, "Attack", 4);
                m.hitFrames = OpusAssetImporter.LoadRow(opusSheet, "Hit", 2);
                m.deathFrames = OpusAssetImporter.LoadRow(opusSheet, "Death", 4);
                sr.sprite = m.idleFrames[0];
            }
            else if (ai is RangedCultistAI r)
            {
                r.idleFrames = OpusAssetImporter.LoadRow(opusSheet, "Idle", 4);
                r.shootFrames = OpusAssetImporter.LoadRow(opusSheet, "Shoot", 4);
                r.hitFrames = OpusAssetImporter.LoadRow(opusSheet, "Hit", 2);
                r.deathFrames = OpusAssetImporter.LoadRow(opusSheet, "Death", 4);
                r.projectileSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{OpusAssetImporter.ArtFolder}/Projectile.png");
                sr.sprite = r.idleFrames[0];
            }
            else if (ai is ShieldSkeletonAI sk)
            {
                sk.idleFrames = OpusAssetImporter.LoadRow(opusSheet, "Idle", 4);
                sk.moveFrames = OpusAssetImporter.LoadRow(opusSheet, "Move", 4);
                sk.attackFrames = OpusAssetImporter.LoadRow(opusSheet, "Attack", 4);
                sk.hitFrames = OpusAssetImporter.LoadRow(opusSheet, "Hit", 2);
                sk.deathFrames = OpusAssetImporter.LoadRow(opusSheet, "Death", 4);
                sr.sprite = sk.idleFrames[0];
            }
            go.transform.position = new Vector3(-500f, -500f, 0f);
            return go;
        }

        private static GameObject BuildPlayer(Dictionary<string, EquipmentItemSO> items, Material litMat, Material rimMat)
        {
            var go = new GameObject("Player"); go.tag = "Player"; go.layer = LayerMask.NameToLayer("Player");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingLayerName = "Actors"; sr.sortingOrder = 10;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = PlayerMotor2D.DefaultGravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.72f, 1.48f); col.offset = new Vector2(0f, 0.74f);
            col.sharedMaterial = new PhysicsMaterial2D("ZeroFrictionPlayerCh5") { friction = 0f, bounciness = 0f };
            go.AddComponent<SpriteSheetAnimator>();
            go.AddComponent<SpriteRimAndFlash>().SetRimMaterial(rimMat);
            go.AddComponent<InventoryEquipmentManager>().ConfigureStarters(items["StarterLongsword"], items["HealthPotion"]);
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
            var lightGo = new GameObject("PlayerAuraLight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var pl = lightGo.AddComponent<Light2D>();
            pl.lightType = Light2D.LightType.Point;
            pl.color = new Color(1f, 0.78f, 0.48f, 1f);
            pl.intensity = 1.05f; pl.pointLightOuterRadius = 7.2f;
            return go;
        }

        private static Dictionary<string, Tile> LoadOrCreateOpusTiles()
        {
            var dict = new Dictionary<string, Tile>();
            var sprites = OpusAssetImporter.LoadSpritesByName("Level_Tileset.png");
            string[] keys = { "Ground_Left", "Ground_Mid", "Ground_Right", "Wall_Stone", "Platform_Wood", "Platform_Stone", "Prop_Pillar" };
            foreach (var k in keys)
            {
                string path = $"{OpusTilesDir}/Tile_{k}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = sprites.GetValueOrDefault(k);
                    tile.colliderType = Tile.ColliderType.None;
                    AssetDatabase.CreateAsset(tile, path);
                }
                dict[k] = tile;
            }
            return dict;
        }

        private static void BuildUiCanvas()
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
            var canvasGo = new GameObject("UICanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.AddComponent<GameHudUI>();
            canvasGo.AddComponent<InventoryWindowUI>();
            canvasGo.AddComponent<MobileTouchControlsUI>();
            canvasGo.AddComponent<StartAndSaveMenuUI>();
            StoryDialogueWiring.AttachDialogueUi(canvasGo.transform, "Ch5");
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

        private static Tilemap CreateTilemapLayer(Transform parent, string name, string layerName, int order, Material litMat, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer(layerName);
            var tm = go.AddComponent<Tilemap>();
            tm.color = tint;
            var tr = go.AddComponent<TilemapRenderer>();
            tr.sortingLayerName = "World"; tr.sortingOrder = order;
            if (litMat != null) tr.sharedMaterial = litMat;
            return tm;
        }

        private static void AddOpusParallax(Transform parent, string name, Transform cam, string fileName, float fx, float fy, string layer, int order, Color tint, float yOff)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{OpusAssetImporter.ArtFolder}/{fileName}");
            if (sp == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<ParallaxLayerController>().Configure(cam, sp, fx, fy, layer, order, tint, yOff);
        }

        private static void FillGroundSurface(Tilemap tm, Transform colRoot, PhysicsMaterial2D mat, Dictionary<string, Tile> t, int x0, int x1, int yBot, int yTop)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = yBot; y <= yTop; y++)
                    tm.SetTile(new Vector3Int(x, y, 0), y == yTop ? (x == x0 ? t["Ground_Left"] : (x == x1 ? t["Ground_Right"] : t["Ground_Mid"])) : t["Wall_Stone"]);
            AddBox(colRoot, $"G_{x0}_{yTop}", "Ground", mat, x0, yBot, x1 - x0 + 1, yTop - yBot + 1, false);
        }

        private static void FillRectWithBox(Tilemap tm, Transform colRoot, PhysicsMaterial2D mat, Tile tile, int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    tm.SetTile(new Vector3Int(x, y, 0), tile);
            AddBox(colRoot, $"W_{x0}_{y0}", "Ground", mat, x0, y0, x1 - x0 + 1, y1 - y0 + 1, false);
        }

        private static void FillOneWay(Tilemap tm, Transform colRoot, Tile tile, int x0, int x1, int y)
        {
            for (int x = x0; x <= x1; x++) tm.SetTile(new Vector3Int(x, y, 0), tile);
            AddBox(colRoot, $"P_{x0}_{y}", "OneWayPlatform", null, x0, y, x1 - x0 + 1, 1, true);
        }

        private static void AddBox(Transform parent, string name, string layerName, PhysicsMaterial2D mat, float x, float y, float w, float h, bool oneWay)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer(layerName);
            go.transform.position = new Vector3(x + w * 0.5f, y + h * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(w, h);
            if (mat != null) col.sharedMaterial = mat;
            if (oneWay) { col.usedByEffector = true; var eff = go.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f; }
        }

        private static void CreateTorchWithLight(Transform parent, Vector3 pos, Sprite sprite, Material litMat, Color lightColor)
        {
            var go = new GameObject("Torch"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 2;
            sr.color = new Color(1f, 0.80f, 0.50f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var lGo = new GameObject("TorchLight"); lGo.transform.SetParent(go.transform, false); lGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var l = lGo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point;
            l.color = lightColor; l.intensity = 1.45f; l.pointLightOuterRadius = 5.8f;
        }

        private static void CreateZoneTrigger(Transform parent, string name, Vector2 pos, Vector2 size, ZoneType zt, string title, BgmTrack bgm)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = new Vector3(pos.x, pos.y, 0f);
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = size;
            var z = go.AddComponent<ZoneTrigger2D>(); z.zoneType = zt; z.zoneDisplayName = title; z.defaultBgm = bgm;
        }

        private static void CreateNpc(Transform parent, string name, Vector3 pos, Sprite sprite, string npcName, bool isScholar, EquipmentItemSO reward, Material litMat, bool isBlacksmith = false, EquipmentItemSO bonusPotion = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.5f, 2.0f); col.offset = new Vector2(0f, 1.0f);
            var npc = go.AddComponent<NpcInteractable>();
            npc.persistentId = name; npc.npcName = npcName; npc.isBelltowerScholar = isScholar; npc.isBlacksmith = isBlacksmith; npc.rewardWeapon = reward; npc.bonusPotion = bonusPotion;
        }

        private static void CreateChest(Transform parent, string name, Vector3 pos, Sprite sprite, EquipmentItemSO reward, bool isBelfry, Material litMat, bool requireGuardians = false, float guardRadius = 15f)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.3f, 1.2f); col.offset = new Vector2(0f, 0.5f);
            var c = go.AddComponent<LootChestInteractable>();
            c.persistentId = name; c.rewardItem = reward; c.isHiddenBelfryChest = isBelfry;
            c.requireClearGuardians = requireGuardians; c.guardianCheckRadius = guardRadius;
        }

        private static void CreateCheckpoint(Transform parent, string name, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            sr.color = new Color(1f, 0.72f, 0.34f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.5f, 2.2f); col.offset = new Vector2(0f, 1.0f);
            var lGo = new GameObject("ShrineLight"); lGo.transform.SetParent(go.transform, false); lGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var l = lGo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.color = new Color(1f, 0.68f, 0.25f, 1f); l.intensity = 1.35f; l.pointLightOuterRadius = 5.0f;
            go.AddComponent<CheckpointShrine>();
        }

        private static void CreateBloodAltar(Transform parent, string name, Vector3 pos, Sprite sprite, string title, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            sr.color = new Color(1f, 0.32f, 0.24f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.6f, 2.2f); col.offset = new Vector2(0f, 1.0f);
            var a = go.AddComponent<BloodAltarInteractable>(); a.altarName = title;
        }

        private static void CreateMovingPlatform(Transform parent, string name, Vector3 a, Vector3 b, float speed, Sprite sprite, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.layer = LayerMask.NameToLayer("OneWayPlatform"); go.transform.position = a;
            for (int i = -1; i <= 1; i++)
            {
                var c = new GameObject($"Seg_{i + 1}"); c.transform.SetParent(go.transform, false); c.transform.localPosition = new Vector3(i, 0f, 0f);
                var sr = c.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
                sr.color = new Color(1f, 0.78f, 0.56f, 1f);
                if (litMat != null) sr.sharedMaterial = litMat;
            }
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(3.0f, 0.65f); col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
            var mp = go.AddComponent<MovingPlatform2D>(); mp.pointA = a; mp.pointB = b; mp.speed = speed;
        }

        private static void CreateCrumblingPlatform(Transform parent, Vector3 pos, float width, Sprite sprite, Material litMat)
        {
            var go = new GameObject("CrumblingObsidianLedge"); go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("OneWayPlatform"); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.color = new Color(0.95f, 0.65f, 0.45f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            go.transform.localScale = new Vector3(width, 1f, 1f);
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(1f, 0.65f); col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
            go.AddComponent<CrumblingPlatform2D>();
        }

        private static void CreatePendulumBlade(Transform parent, Vector3 pivotPos, int dmg, float phase, Sprite sprite, Material litMat)
        {
            var pivot = new GameObject("PendulumPivot"); pivot.transform.SetParent(parent, false); pivot.transform.position = pivotPos;
            var blade = new GameObject("PendulumBlade"); blade.transform.SetParent(pivot.transform, false); blade.transform.localPosition = new Vector3(0f, -2.8f, 0f);
            var sr = blade.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "Actors"; sr.sortingOrder = 6;
            sr.color = new Color(1f, 0.56f, 0.22f, 1f); blade.transform.localScale = new Vector3(1.65f, 1.65f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = blade.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = 0.65f;
            var p = pivot.AddComponent<PendulumBladeHazard2D>(); p.damage = dmg; p.phaseOffset = phase;
            blade.AddComponent<PendulumBladeRelay>().owner = p;
        }

        private static void CreateMiasmaZone(Transform parent, Vector3 pos, float width, float dps, Color tint)
        {
            var go = new GameObject("MagmaHazardZone"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = GothicUiTheme.GetSolidWhiteSprite(); sr.color = tint; sr.sortingLayerName = "World"; sr.sortingOrder = 6;
            go.transform.localScale = new Vector3(width * 25f, 22f, 1f);
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(0.04f, 0.04f);
            var m = go.AddComponent<MiasmaHazardZone2D>(); m.tickDamage = Mathf.RoundToInt(dps);
        }

        private static void CreateWallDartTrap(Transform parent, Vector3 pos, Vector2 dir, float interval, float phase, float dmg, Sprite wallSprite, Sprite dartSprite, Material litMat)
        {
            var go = new GameObject("WallDartTrap"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = wallSprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            sr.color = new Color(1f, 0.68f, 0.45f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var t = go.AddComponent<WallDartTrap2D>();
            t.fireDirection = dir; t.fireInterval = interval; t.phaseOffset = phase; t.dartDamage = dmg; t.projectileSprite = dartSprite;
            t.tintColor = new Color(1f, 0.52f, 0.16f, 1f);
        }

        private static void CreateCrusherPillar(Transform parent, Vector3 topPos, float dropDist, int dmg, float phase, Sprite blockSprite, Material litMat)
        {
            var go = new GameObject("CrusherPillar"); go.transform.SetParent(parent, false); go.transform.position = topPos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = blockSprite; sr.sortingLayerName = "Actors"; sr.sortingOrder = 5;
            sr.color = new Color(0.92f, 0.56f, 0.38f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            go.transform.localScale = new Vector3(1.5f, 2.2f, 1f);
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(0.85f, 0.9f);
            var c = go.AddComponent<CrusherPillarTrap2D>(); c.dropDistance = dropDist; c.damage = dmg; c.phaseOffset = phase;
        }

        private static void CreateFlameGeyser(Transform parent, Vector3 basePos, int dmg, float phase, Sprite baseSprite, Color flameTint, Material litMat)
        {
            var go = new GameObject("EmberGeyser"); go.transform.SetParent(parent, false); go.transform.position = basePos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = baseSprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.0f, 3.1f); col.offset = new Vector2(0f, 1.55f);
            var g = go.AddComponent<FlameGeyserTrap2D>(); g.damage = dmg; g.phaseOffset = phase; g.eruptColor = flameTint;
        }

        private static void CreateBreakableUrn(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("BreakableUrn"); go.transform.SetParent(parent, false); go.layer = LayerMask.NameToLayer("Enemy"); go.transform.position = pos;
            go.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.color = new Color(1f, 0.72f, 0.48f, 1f);
            sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.0f, 1.0f); col.offset = new Vector2(0f, 0.5f);
            go.AddComponent<BreakableLootProp>();
        }
    }
}
