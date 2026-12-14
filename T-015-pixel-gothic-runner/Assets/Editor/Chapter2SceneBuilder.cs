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
    public static class Chapter2SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Chapter2Scene.unity";
        private const string TilesDir = "Assets/ScriptableObjects/Chapter2Tiles";

        public static void BuildChapter2Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var items = ItemDatabaseCreator.CreateAllItems();
            var tSewers = Chapter1AssetImporter.CreateZoneTilesFrom(Chapter1AssetImporter.Chapter2ArtFolder, TilesDir, "Sewers");
            var tFoundry = Chapter1AssetImporter.CreateZoneTilesFrom(Chapter1AssetImporter.Chapter2ArtFolder, TilesDir, "Foundry");
            var tPrison = Chapter1AssetImporter.CreateZoneTilesFrom(Chapter1AssetImporter.Chapter2ArtFolder, TilesDir, "BloodPrison");
            var tSanctum = Chapter1AssetImporter.CreateZoneTilesFrom(Chapter1AssetImporter.Chapter2ArtFolder, TilesDir, "PlagueSanctum");

            Material litMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteLit.mat");
            Material rimMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteRim.mat");

            // 1. Camera + PostProcess + Global Light 2D
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 7.2f;
            cam.backgroundColor = new Color(0.03f, 0.05f, 0.05f, 1f);
            cam.transform.position = new Vector3(10f, 11.5f, -10f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var camCtrl = camGo.AddComponent<CameraController2D>();
            camCtrl.SetWorldBounds(new Vector2(8f, -4f), new Vector2(468f, 28f));

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = Urp2DSetupUtility.EnsurePostProcessProfile();

            var gLightGo = new GameObject("Global Light 2D");
            var gLight = gLightGo.AddComponent<Light2D>();
            gLight.lightType = Light2D.LightType.Global;
            gLight.color = new Color(0.62f, 0.78f, 0.66f, 1f);
            gLight.intensity = 0.66f;

            // 2. Parallax Backgrounds (Chapter 2 Cistern & Foundry)
            var bgRoot = new GameObject("ParallaxBackgroundRoot");
            AddParallax(bgRoot.transform, "BG_Far", camGo.transform, "Backgrounds/BG_Far_Cistern.png", 0.15f, 0.03f, "BackgroundFar", 0, new Color(0.92f, 0.96f, 0.94f, 1f), 7.5f);
            AddParallax(bgRoot.transform, "BG_Mid", camGo.transform, "Backgrounds/BG_Mid_Foundry.png", 0.45f, 0.08f, "BackgroundMid", 0, new Color(0.95f, 0.95f, 0.98f, 0.92f), 7.0f);
            AddParallax(bgRoot.transform, "BG_Near", camGo.transform, "Backgrounds/BG_Near.png", 1.15f, 0.14f, "ParallaxNear", 0, new Color(0.85f, 0.95f, 0.88f, 0.55f), 6.2f);

            // 3. Tilemap Grid & Colliders
            var gridGo = new GameObject("Grid");
            gridGo.AddComponent<Grid>();
            var decorTm = GothicTerrainDecorator.CreateDecorLayer(gridGo.transform, litMat, new Color(0.52f, 0.60f, 0.54f, 1f));
            var groundTm = CreateTilemapLayer(gridGo.transform, "GroundTilemap", "Ground", 0, litMat);
            var platTm = CreateTilemapLayer(gridGo.transform, "PlatformTilemap", "OneWayPlatform", 1, litMat);
            var collidersRoot = new GameObject("LevelColliders");
            var zeroFriction = new PhysicsMaterial2D("ZeroFrictionCh2") { friction = 0f, bounciness = 0f };
            var worldRoot = new GameObject("WorldPropsAndTriggers");

            // 4. Sculpt 5 Handcrafted Zones (475 units)
            SculptWorld(decorTm, groundTm, platTm, collidersRoot.transform, worldRoot.transform, zeroFriction,
                tSewers, tFoundry, tPrison, tSanctum, items, litMat);

            // 5. Player (Spawns on Elevated Sewer Aqueduct Y=10.2!)
            var playerGo = BuildPlayer(items, litMat, rimMat);
            playerGo.transform.position = new Vector3(5f, 10.2f, 0f);
            camCtrl.SetTarget(playerGo.transform);

            // 6. Enemies, Mid-Chapter Elite & Final Boss
            SpawnEnemies(worldRoot.transform, items, litMat, rimMat);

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

            // 8. UI Canvas
            BuildUiCanvas();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        private static void SculptWorld(Tilemap decor, Tilemap ground, Tilemap plat, Transform colRoot, Transform worldRoot,
            PhysicsMaterial2D mat, Dictionary<string, Tile> tSewers, Dictionary<string, Tile> tFoundry,
            Dictionary<string, Tile> tPrison, Dictionary<string, Tile> tSanctum,
            Dictionary<string, EquipmentItemSO> items, Material litMat)
        {
            var sSprites = Chapter1AssetImporter.LoadSpritesByNameFrom(Chapter1AssetImporter.Chapter2ArtFolder, "Tiles/Tileset_Sewers.png");
            var fSprites = Chapter1AssetImporter.LoadSpritesByNameFrom(Chapter1AssetImporter.Chapter2ArtFolder, "Tiles/Tileset_Foundry.png");
            var pSprites = Chapter1AssetImporter.LoadSpritesByNameFrom(Chapter1AssetImporter.Chapter2ArtFolder, "Tiles/Tileset_BloodPrison.png");
            var aSprites = Chapter1AssetImporter.LoadSpritesByNameFrom(Chapter1AssetImporter.Chapter2ArtFolder, "Tiles/Tileset_PlagueSanctum.png");

            FillRectWithBox(ground, colRoot, mat, tSewers["Wall_Stone"], -2, 0, -1, 26);
            FillRectWithBox(ground, colRoot, mat, tSanctum["Wall_Stone"], 476, 0, 478, 26);
            var dartProj = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4)[1];

            // === ZONE 1: ELEVATED SEWER AQUEDUCT CAMP (0..34, Y=8..9 -> top Y=10.0) ===
            FillGroundSurface(ground, colRoot, mat, tSewers, 0, 34, 8, 9);
            FillOneWay(plat, colRoot, tSewers["Platform_Wood"], 18, 22, 11);
            FillOneWay(plat, colRoot, tSewers["Platform_Stone"], 24, 29, 12);
            CreateChest(worldRoot, "Ch2_Chest_CampRoof", new Vector3(26.5f, 13.0f, 0f), sSprites.GetValueOrDefault("Prop_Chest"), items["HealthPotion"], false, litMat);
            CreateChest(worldRoot, "Ch2_Chest_AqueductSword", new Vector3(96f, 10.0f, 0f), sSprites.GetValueOrDefault("Prop_Chest"), items["TemplarSword"], false, litMat, true, 18f);
            CreateNpc(worldRoot, "Ch2_NPC_Guide", new Vector3(10f, 10.0f, 0f), sSprites.GetValueOrDefault("Prop_Banner"), "高架水道斥候", false, null, litMat);
            CreateNpc(worldRoot, "Ch2_NPC_Blacksmith", new Vector3(15f, 10.0f, 0f), sSprites.GetValueOrDefault("Prop_Shrine"), "熔炉铁匠", false, items["IronHelmet"], litMat, true, items["HealthPotion"]);
            CreateCheckpoint(worldRoot, "Ch2_Shrine_Camp", new Vector3(6f, 10.0f, 0f), sSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch2_Camp", new Vector2(17f, 12f), new Vector2(34f, 14f), ZoneType.Camp, "第二章 · 高架水道避难所", BgmTrack.CampTitle);

            // === ZONE 2: STEPPED SLUICE DESCENT & SUNKEN MIASMA CISTERN (35..142) ===
            // Cascading sluice terraces descending Y=10 -> Y=8 -> Y=5 -> Y=2
            FillGroundSurface(ground, colRoot, mat, tSewers, 35, 46, 6, 7);
            CreateWallDartTrap(worldRoot, new Vector3(45.5f, 9.2f, 0f), Vector2.left, 2.3f, 0f, 20f, sSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            FillGroundSurface(ground, colRoot, mat, tSewers, 47, 58, 3, 4);
            CreateFlameGeyser(worldRoot, new Vector3(53f, 5.0f, 0f), 22, 0.2f, sSprites.GetValueOrDefault("Prop_Spike"), new Color(0.28f, 0.95f, 0.42f, 0.88f), litMat);
            FillGroundSurface(ground, colRoot, mat, tSewers, 59, 74, 0, 1);
            CreateBloodAltar(worldRoot, "Ch2_Altar_Sewers", new Vector3(66f, 2.0f, 0f), sSprites.GetValueOrDefault("Prop_Shrine"), "腐毒鲜血祭坛", litMat);

            // Sunken Cistern Basin (75..142) with miasma floor, stone piers, crumbling planks & upper dry pipewalk
            FillGroundSurface(ground, colRoot, mat, tSewers, 75, 142, -3, -2);
            CreateMiasmaPool(worldRoot, new Vector3(108.5f, -0.8f, 0f), 66f, 14, new Color(0.25f, 0.92f, 0.38f, 0.65f), sSprites.GetValueOrDefault("Platform_Wood"));
            FillGroundSurface(ground, colRoot, mat, tSewers, 78, 89, 0, 1);
            CreateCrumblingPlatform(worldRoot, new Vector3(92.5f, 2.4f, 0f), 3.4f, sSprites.GetValueOrDefault("Platform_Wood"), litMat);
            FillGroundSurface(ground, colRoot, mat, tSewers, 96, 108, 0, 1);
            CreatePendulumBlade(worldRoot, new Vector3(102f, 7.6f, 0f), 26, 0f, sSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(111f, 2.8f, 0f), 3.2f, sSprites.GetValueOrDefault("Platform_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, tSewers, 114, 128, 0, 1);
            CreateFlameGeyser(worldRoot, new Vector3(121f, 2.0f, 0f), 24, 0.6f, sSprites.GetValueOrDefault("Prop_Spike"), new Color(0.28f, 0.95f, 0.42f, 0.88f), litMat);
            FillGroundSurface(ground, colRoot, mat, tSewers, 132, 142, 0, 1);
            // Upper dry pipewalk shortcut above cistern (step-up +2.0u -> +1.0u)
            FillOneWay(plat, colRoot, tSewers["Platform_Wood"], 79, 83, 3);
            FillOneWay(plat, colRoot, tSewers["Platform_Stone"], 84, 112, 4);
            CreateWallDartTrap(worldRoot, new Vector3(111.5f, 5.9f, 0f), Vector2.left, 2.1f, 0.9f, 21f, sSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch2_Sewers", new Vector2(88f, 5f), new Vector2(106f, 18f), ZoneType.Courtyard, "阶梯泄洪井与沉没蓄水池", BgmTrack.Exploration);

            // === ZONE 3: Z-SWITCHBACK FOUNDRY FURNACE (143..244, EVERY STEP STRICTLY +2.0u!) ===
            FillGroundSurface(ground, colRoot, mat, tFoundry, 143, 244, 0, 1); // top Y=2.0
            FillOneWay(plat, colRoot, tFoundry["Platform_Wood"], 146, 162, 3);  // top Y=4.0 (+2.0)
            FillOneWay(plat, colRoot, tFoundry["Platform_Wood"], 164, 186, 5);  // top Y=6.0 (+2.0)
            FillOneWay(plat, colRoot, tFoundry["Platform_Stone"], 168, 182, 7); // top Y=8.0 (+2.0)
            FillOneWay(plat, colRoot, tFoundry["Platform_Stone"], 148, 166, 9); // top Y=10.0 (+2.0)
            CreateNpc(worldRoot, "Ch2_NPC_Scholar", new Vector3(154f, 10.0f, 0f), fSprites.GetValueOrDefault("Prop_Banner"), "炼金学者", true, items["RubyRing"], litMat);
            FillOneWay(plat, colRoot, tFoundry["Platform_Wood"], 152, 166, 11);  // top Y=12.0 (+2.0)
            FillOneWay(plat, colRoot, tFoundry["Platform_Stone"], 158, 169, 13); // top Y=14.0 (+2.0, clear sky to hop right onto X=170!)
            // High Forge Deck (170..234, Y=14..15 -> top Y=16.0, +2.0u from 158..169!)
            FillGroundSurface(ground, colRoot, mat, tFoundry, 170, 234, 14, 15);
            CreateCrusherPillar(worldRoot, new Vector3(176f, 20.4f, 0f), 3.3f, 28, 0f, fSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateFlameGeyser(worldRoot, new Vector3(182f, 16.0f, 0f), 24, 0.3f, fSprites.GetValueOrDefault("Prop_Spike"), new Color(1f, 0.45f, 0.14f, 0.9f), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(188f, 20.4f, 0f), 3.3f, 28, 0.55f, fSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(200f, 20.4f, 0f), 3.3f, 28, 1.1f, fSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateFlameGeyser(worldRoot, new Vector3(206f, 16.0f, 0f), 24, 0.9f, fSprites.GetValueOrDefault("Prop_Spike"), new Color(1f, 0.45f, 0.14f, 0.9f), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(212f, 20.4f, 0f), 3.3f, 28, 1.65f, fSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(220f, 22.0f, 0f), 26, 0.4f, fSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateChest(worldRoot, "Ch2_Chest_Belfry", new Vector3(229f, 16.0f, 0f), fSprites.GetValueOrDefault("Prop_Chest"), items["PlagueCleaver"], true, litMat, true, 18f);
            CreateCheckpoint(worldRoot, "Ch2_Shrine_Foundry", new Vector3(240f, 2.0f, 0f), fSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch2_Foundry", new Vector2(193f, 12f), new Vector2(100f, 28f), ZoneType.BelltowerBranch, "熔炉之腹 · Z字折返锻造台", BgmTrack.Exploration);

            // === ZONE 4: TWO-DECK BLOOD PRISON & ELITE ARENA (245..362) ===
            FillGroundSurface(ground, colRoot, mat, tPrison, 245, 362, 0, 1);
            // Upper torture catwalk with +2.0u entry step (Y=2 -> Y=4 -> Y=6) + High-Road WardenPlate Chest!
            FillOneWay(plat, colRoot, tPrison["Platform_Wood"], 248, 255, 3);
            FillOneWay(plat, colRoot, tPrison["Platform_Wood"], 256, 302, 5);
            CreateChest(worldRoot, "Ch2_Chest_PrisonCatwalk", new Vector3(278f, 6.0f, 0f), pSprites.GetValueOrDefault("Prop_Chest"), items["CrimsonKatana"], false, litMat, true, 18f);
            CreateChest(worldRoot, "Ch2_Chest_PrisonArmor", new Vector3(316f, 2.0f, 0f), pSprites.GetValueOrDefault("Prop_Chest"), items["WardenPlate"], false, litMat, true, 16f);
            CreatePendulumBlade(worldRoot, new Vector3(268f, 11.2f, 0f), 26, 0.2f, pSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(288f, 11.2f, 0f), 26, 1.3f, pSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(262f, 5.2f, 0f), 2.3f, 28, 0.2f, pSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(282f, 5.2f, 0f), 2.3f, 28, 0.9f, pSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateWallDartTrap(worldRoot, new Vector3(304f, 3.0f, 0f), Vector2.left, 2.0f, 0.4f, 22f, pSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            CreateBloodAltar(worldRoot, "Ch2_Altar_Prison", new Vector3(296f, 2.0f, 0f), pSprites.GetValueOrDefault("Prop_Shrine"), "血狱鲜血祭坛", litMat);
            // Elevated tactical perch inside Elite Arena (327..333, top Y=4.0, +2.0u)
            FillOneWay(plat, colRoot, tPrison["Platform_Stone"], 327, 333, 3);
            CreateCheckpoint(worldRoot, "Ch2_Shrine_Prison", new Vector3(350f, 2.0f, 0f), pSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch2_Prison", new Vector2(303f, 5f), new Vector2(116f, 18f), ZoneType.Catacomb, "双层血狱审讯室", BgmTrack.Exploration);

            // === ZONE 5: PLAGUE SANCTUM & BI-LEVEL ARCHBISHOP ARENA (363..475) ===
            FillGroundSurface(ground, colRoot, mat, tSanctum, 363, 375, 0, 1);
            CreateBloodAltar(worldRoot, "Ch2_Altar_Sanctum", new Vector3(368f, 2.0f, 0f), aSprites.GetValueOrDefault("Prop_Shrine"), "圣堂鲜血祭坛", litMat);

            FillGroundSurface(ground, colRoot, mat, tSanctum, 376, 396, -2, -1);
            CreateMiasmaPool(worldRoot, new Vector3(386f, 0.2f, 0f), 19.5f, 16, new Color(0.55f, 0.18f, 0.26f, 0.68f), aSprites.GetValueOrDefault("Platform_Wood"));
            CreateCrumblingPlatform(worldRoot, new Vector3(379f, 3.6f, 0f), 3.2f, aSprites.GetValueOrDefault("Platform_Stone"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(383f, 8.0f, 0f), 28, 0f, aSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(386.5f, 4.2f, 0f), 3.2f, aSprites.GetValueOrDefault("Platform_Stone"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(390f, 8.0f, 0f), 28, 1.5f, aSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(393.5f, 3.6f, 0f), 3.0f, aSprites.GetValueOrDefault("Platform_Stone"), litMat);

            FillGroundSurface(ground, colRoot, mat, tSanctum, 397, 475, 0, 1);
            CreateChest(worldRoot, "Ch2_Chest_Elixir", new Vector3(410f, 2.0f, 0f), aSprites.GetValueOrDefault("Prop_Chest"), items["EclipseElixir"], false, litMat);
            CreateCheckpoint(worldRoot, "Ch2_Shrine_Sanctum", new Vector3(414f, 2.0f, 0f), aSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            // Bi-level Archbishop Arena balconies (+2.0u) + outer venom geysers
            FillOneWay(plat, colRoot, tSanctum["Platform_Stone"], 432, 437, 3);
            FillOneWay(plat, colRoot, tSanctum["Platform_Stone"], 455, 460, 3);
            CreateFlameGeyser(worldRoot, new Vector3(425f, 2.0f, 0f), 22, 0f, aSprites.GetValueOrDefault("Prop_Spike"), new Color(0.32f, 0.95f, 0.42f, 0.85f), litMat);
            CreateFlameGeyser(worldRoot, new Vector3(467f, 2.0f, 0f), 22, 1.1f, aSprites.GetValueOrDefault("Prop_Spike"), new Color(0.32f, 0.95f, 0.42f, 0.85f), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch2_BossArena", new Vector2(448f, 6f), new Vector2(48f, 16f), ZoneType.BossArena, "猩红疫病圣堂 · 双层祭坛", BgmTrack.Boss);

            var portalGo = new GameObject("Chapter3TransitionPortal");
            portalGo.transform.SetParent(worldRoot, false);
            portalGo.transform.position = new Vector3(465f, 2.0f, 0f);
            var pSr = portalGo.AddComponent<SpriteRenderer>();
            pSr.sprite = aSprites.GetValueOrDefault("Prop_Shrine");
            pSr.sortingLayerName = "World"; pSr.sortingOrder = 5;
            if (litMat != null) pSr.sharedMaterial = litMat;
            var pCol = portalGo.AddComponent<BoxCollider2D>();
            pCol.isTrigger = true; pCol.size = new Vector2(1.8f, 2.6f); pCol.offset = new Vector2(0f, 1.2f);
            var pLightGo = new GameObject("PortalLight");
            pLightGo.transform.SetParent(portalGo.transform, false);
            pLightGo.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            var pLight = pLightGo.AddComponent<Light2D>();
            pLight.lightType = Light2D.LightType.Point;
            pLight.color = new Color(0.75f, 0.45f, 1f, 1f);
            pLight.pointLightOuterRadius = 5.5f;
            var portal = portalGo.AddComponent<ChapterTransitionPortal>();
            portal.targetSceneName = "Chapter3Scene";
            portal.portalTitle = "第三章：深渊圣座与蚀月回廊";

            for (int tx = 6; tx <= 470; tx += 18)
            {
                var sp = tx < 137 ? sSprites : (tx < 236 ? fSprites : (tx < 356 ? pSprites : aSprites));
                CreateTorchWithLight(worldRoot, new Vector3(tx, 3.3f, 0f), sp.GetValueOrDefault("Prop_Torch"), litMat);
            }
            foreach (float ux in new[] { 46f, 92f, 128f, 178f, 250f, 302f, 366f, 408f })
            {
                var sp = ux < 137 ? sSprites : (ux < 236 ? fSprites : (ux < 356 ? pSprites : aSprites));
                CreateBreakableUrn(worldRoot, new Vector3(ux, 2.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), litMat);
            }

            // === CHAPTER 2 GOTHIC ARCHITECTURAL DEPTH + WALKABLE HIGH-ROAD FREEDOM ===
            // Aqueduct foundation piers under Zone 1 & walkable colonnade roof
            GothicTerrainDecorator.PaintAqueductPiers(decor, tSewers, 0, 34, -2, 7, 6);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tSewers, 2, 32, 6, 10, 15, true);
            GothicTerrainDecorator.PaintAqueductPiers(decor, tSewers, 35, 46, -2, 5, 5);
            GothicTerrainDecorator.PaintAqueductPiers(decor, tSewers, 47, 58, -2, 2, 5);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tSewers["Platform_Wood"], 38, 45, 9);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tSewers["Platform_Wood"], 49, 56, 6);
            // Cistern vaulted drainage arches (walkable upper aqueduct highway!)
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tSewers, 60, 140, 8, 2, 7, true);
            // Foundry Furnace massive brickwork back-wall, vertical iron columns & walkable Forge Deck arches
            GothicTerrainDecorator.PaintBackWall(decor, tFoundry, 145, 187, 2, 14, true);
            GothicTerrainDecorator.PaintAqueductPiers(decor, tFoundry, 170, 234, 2, 13, 8);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tFoundry, 172, 232, 8, 16, 21, true);
            // Blood Prison cellblock colonnade & walkable rafters
            GothicTerrainDecorator.PaintBackWall(decor, tPrison, 248, 304, 2, 10, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tPrison, 248, 308, 7, 2, 9, true);
            GothicTerrainDecorator.PaintColonnade(decor, tPrison, 310, 356, 7, 2, 10, true);
            // Plague Sanctum cathedral arches & boss nave
            GothicTerrainDecorator.PaintBackWall(decor, tSanctum, 400, 474, 2, 11, true);
            GothicTerrainDecorator.PaintColonnade(decor, tSanctum, 402, 472, 8, 2, 12, true);
        }

        private static void SpawnEnemies(Transform worldRoot, Dictionary<string, EquipmentItemSO> items, Material litMat, Material rimMat)
        {
            var ch2 = Chapter1AssetImporter.Chapter2ArtFolder;
            var ch1 = Chapter1AssetImporter.ArtFolder;
            var alch = BuildEnemy(ch2, "Enemy_PlagueAlchemist", typeof(PlagueAlchemistAI), "Enemies/Enemy_PlagueAlchemist.png", items["HealthPotion"], litMat, rimMat, new Color(0.35f, 1f, 0.45f, 0.4f));
            var assn = BuildEnemy(ch2, "Enemy_ShadowAssassin", typeof(AssassinCultistAI), "Enemies/Enemy_ShadowAssassin.png", items["ManaPotion"], litMat, rimMat, new Color(0.85f, 0.25f, 0.95f, 0.4f));
            var garg = BuildEnemy(ch1, "Enemy_GargoyleBat", typeof(FlyingGargoyleAI), "Enemies/Enemy_GargoyleBat.png", items["RubyRing"], litMat, rimMat, new Color(0.5f, 0.9f, 1f, 0.35f));
            var shield = BuildEnemy(ch1, "Enemy_SkeletonShield", typeof(ShieldSkeletonAI), "Enemies/Enemy_SkeletonShield.png", items["HealthPotion"], litMat, rimMat, new Color(0.65f, 0.78f, 1f, 0.35f));
            var automaton = BuildEnemy(ch2, "Enemy_IronMaidenAutomaton", typeof(ShieldSkeletonAI), "Enemies/Enemy_IronMaidenAutomaton.png", items["ManaPotion"], litMat, rimMat, new Color(1f, 0.65f, 0.25f, 0.45f));
            automaton.GetComponent<EnemyBase>().enemyTitle = "发条铁处女卫士";
            var hound = BuildEnemy(ch1, "Enemy_PlagueHound", typeof(PlagueHoundAI), "Enemies/Enemy_PlagueHound.png", items["HealthPotion"], litMat, rimMat, new Color(0.45f, 0.95f, 0.5f, 0.35f));

            // Ground & Upper spawns (strictly on solid ground!)
            foreach (float x in new[] { 40f, 84f, 121f, 254f, 300f, 370f })
                Object.Instantiate(alch, new Vector3(x, x < 45f ? 8.2f : 2.2f, 0f), Quaternion.identity);
            foreach (float x in new[] { 68f, 102f, 198f, 286f, 366f, 408f })
                Object.Instantiate(assn, new Vector3(x, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(shield, new Vector3(165f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(automaton, new Vector3(186f, 16.2f, 0f), Quaternion.identity);
            Object.Instantiate(automaton, new Vector3(260f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(automaton, new Vector3(290f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(hound, new Vector3(52f, 5.2f, 0f), Quaternion.identity);
            Object.Instantiate(hound, new Vector3(136f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(assn, new Vector3(195f, 16.2f, 0f), Quaternion.identity);
            Object.Instantiate(alch, new Vector3(222f, 16.2f, 0f), Quaternion.identity);
            Object.Instantiate(garg, new Vector3(95f, 7.5f, 0f), Quaternion.identity);
            Object.Instantiate(garg, new Vector3(168f, 12.0f, 0f), Quaternion.identity);

            // Mid-Chapter Elite Arena (314..344)
            var eEntGo = new GameObject("Ch2EliteEntWall");
            eEntGo.transform.SetParent(worldRoot, false); eEntGo.layer = LayerMask.NameToLayer("Ground");
            eEntGo.transform.position = new Vector3(314f, 7f, 0f);
            var eEntCol = eEntGo.AddComponent<BoxCollider2D>(); eEntCol.size = new Vector2(1f, 14f); eEntCol.enabled = false;

            var eExtGo = new GameObject("Ch2EliteExitWall");
            eExtGo.transform.SetParent(worldRoot, false); eExtGo.layer = LayerMask.NameToLayer("Ground");
            eExtGo.transform.position = new Vector3(344f, 7f, 0f);
            var eExtCol = eExtGo.AddComponent<BoxCollider2D>(); eExtCol.size = new Vector2(1f, 14f); eExtCol.enabled = false;

            // Balance v4.3: CurseStaff (Purple Staff) is now earned by defeating Ch2 Mid-Boss Elite!
            var elite = BuildElite(ch2, "Bosses/Elite_BloodInquisitor.png", false, items["CurseStaff"], eEntCol, eExtCol, litMat, rimMat);
            Object.Instantiate(elite, new Vector3(332f, 2.2f, 0f), Quaternion.identity);

            // Final Boss + Gate (T2 SteelCrossbow — pushes Legendary AbyssalStaff to Chapter 3!)
            var boss = BuildBoss(ch2, items["SteelCrossbow"], litMat, rimMat);
            boss.transform.position = new Vector3(452f, 2.2f, 0f);

            var lockGo = new GameObject("Ch2BossLockWall");
            lockGo.transform.SetParent(worldRoot, false); lockGo.layer = LayerMask.NameToLayer("Ground");
            lockGo.transform.position = new Vector3(421.5f, 7f, 0f);
            var lwCol = lockGo.AddComponent<BoxCollider2D>(); lwCol.size = new Vector2(1f, 14f); lwCol.enabled = false;

            var gateGo = new GameObject("Ch2BossGate");
            gateGo.transform.SetParent(worldRoot, false); gateGo.transform.position = new Vector3(426f, 5f, 0f);
            var gCol = gateGo.AddComponent<BoxCollider2D>(); gCol.isTrigger = true; gCol.size = new Vector2(2f, 12f);
            var gate = gateGo.AddComponent<BossArenaGate>();
            gate.boss = boss.GetComponent<EnemyBase>();
            gate.leftLockWall = lwCol;
            gate.arenaCameraCenter = new Vector2(448f, 5.8f);
            var ch2BossSr = boss.GetComponent<SpriteRenderer>();
            StoryDialogueWiring.WirePreBossDialogue(gate, "Ch2", ch2BossSr != null ? ch2BossSr.sprite : null);

            Object.DestroyImmediate(alch); Object.DestroyImmediate(assn); Object.DestroyImmediate(garg);
            Object.DestroyImmediate(shield); Object.DestroyImmediate(automaton); Object.DestroyImmediate(hound); Object.DestroyImmediate(elite);
        }

        private static GameObject BuildEnemy(string artFolder, string name, System.Type aiType, string sheetPath, EquipmentItemSO drop, Material litMat, Material rimMat, Color rimCol)
        {
            var go = new GameObject(name);
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 8;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.5f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.85f, 1.5f); col.offset = new Vector2(0f, 0.75f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(rimCol);

            var ai = go.AddComponent(aiType) as EnemyBase;
            ai.guaranteedDrop = drop;
            ai.ApplyDifficultyScaling(1.55f, 1.45f);

            var idle = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Idle", 4);
            var move = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Move", 4);
            var atk = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Attack", 4);
            var hit = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Hit", 2);
            var death = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Death", 4);
            sr.sprite = idle[0];
            var projs = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4);

            if (ai is PlagueAlchemistAI pa) { pa.idleFrames = idle; pa.moveFrames = move; pa.attackFrames = atk; pa.hitFrames = hit; pa.deathFrames = death; pa.projectileSprite = projs[1]; }
            else if (ai is AssassinCultistAI ac) { ac.idleFrames = idle; ac.moveFrames = move; ac.attackFrames = atk; ac.hitFrames = hit; ac.deathFrames = death; }
            else if (ai is FlyingGargoyleAI fg) { fg.idleFrames = idle; fg.moveFrames = move; fg.attackFrames = atk; fg.hitFrames = hit; fg.deathFrames = death; }
            else if (ai is ShieldSkeletonAI ss) { ss.idleFrames = idle; ss.moveFrames = move; ss.attackFrames = atk; ss.hitFrames = hit; ss.deathFrames = death; }
            else if (ai is PlagueHoundAI ph) { ph.idleFrames = idle; ph.moveFrames = move; ph.attackFrames = atk; ph.hitFrames = hit; ph.deathFrames = death; }
            return go;
        }

        private static GameObject BuildElite(string artFolder, string sheetPath, bool ch3Var, EquipmentItemSO drop, Collider2D entWall, Collider2D extWall, Material litMat, Material rimMat)
        {
            var go = new GameObject("Elite_BloodInquisitor");
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingLayerName = "Actors"; sr.sortingOrder = 9;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>(); rb.gravityScale = 3.5f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(1.1f, 2.0f); col.offset = new Vector2(0f, 1.0f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>(); rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(new Color(1f, 0.3f, 0.35f, 0.5f));
            var ai = go.AddComponent<BloodInquisitorEliteAI>();
            ai.isChapter3Variant = ch3Var;
            ai.idleFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Idle", 4);
            ai.moveFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Move", 4);
            ai.attackAFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "AttackA", 4);
            ai.attackBFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "AttackB", 4);
            ai.hitFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Hit", 2);
            ai.deathFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Death", 4);
            ai.waveSprite = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4)[2];
            ai.guaranteedDrop = drop; ai.entranceLockWall = entWall; ai.exitLockWall = extWall;
            ai.ApplyDifficultyScaling(1.55f, 1.45f);
            sr.sprite = ai.idleFrames[0];
            return go;
        }

        private static GameObject BuildBoss(string artFolder, EquipmentItemSO drop, Material litMat, Material rimMat)
        {
            var go = new GameObject("Boss_CrimsonArchbishop");
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingLayerName = "Actors"; sr.sortingOrder = 9;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>(); rb.gravityScale = 3.5f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(1.5f, 2.7f); col.offset = new Vector2(0f, 1.35f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>(); rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(new Color(1f, 0.25f, 0.35f, 0.5f));
            var ai = go.AddComponent<CrimsonArchbishopBossAI>();
            ai.idleFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_CrimsonArchbishop.png", "Idle", 4);
            ai.moveFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_CrimsonArchbishop.png", "Move", 4);
            ai.attackAFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_CrimsonArchbishop.png", "AttackA", 4);
            ai.attackBFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_CrimsonArchbishop.png", "AttackB", 4);
            ai.hitFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_CrimsonArchbishop.png", "Hit", 2);
            ai.deathFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_CrimsonArchbishop.png", "Death", 4);
            ai.shockwaveSprite = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4)[3];
            ai.guaranteedDrop = drop;
            ai.ApplyDifficultyScaling(1.55f, 1.45f);
            sr.sprite = ai.idleFrames[0];
            return go;
        }

        private static GameObject BuildPlayer(Dictionary<string, EquipmentItemSO> items, Material litMat, Material rimMat)
        {
            var go = new GameObject("Player");
            go.tag = "Player"; go.layer = LayerMask.NameToLayer("Player");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingLayerName = "Actors"; sr.sortingOrder = 10;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = PlayerMotor2D.DefaultGravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.72f, 1.48f); col.offset = new Vector2(0f, 0.74f);
            col.sharedMaterial = new PhysicsMaterial2D("ZeroFrictionPlayerCh2") { friction = 0f, bounciness = 0f };
            go.AddComponent<SpriteSheetAnimator>();
            go.AddComponent<SpriteRimAndFlash>().SetRimMaterial(rimMat);
            go.AddComponent<InventoryEquipmentManager>().ConfigureStarters(items["StarterLongsword"], items["HealthPotion"]);
            go.AddComponent<PlayerProgression>();
            go.AddComponent<PlayerHealth>();
            var motor = go.AddComponent<PlayerMotor2D>();
            motor.idleFrames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Idle", 4);
            motor.runFrames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Run", 6);
            motor.jumpFrames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Jump", 2);
            motor.fallFrames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Fall", 2);
            motor.dashFrames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Dash", 3);
            motor.hitFrames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Hit", 2);
            sr.sprite = motor.idleFrames[0];
            var combat = go.AddComponent<PlayerCombat>();
            combat.attack1Frames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Attack1", 4);
            combat.attack2Frames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Attack2", 4);
            combat.attack3Frames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "Attack3", 4);
            combat.heavyAttackFrames = Chapter1AssetImporter.LoadRow("Characters/Player_Sheet.png", "HeavyAttack", 4);
            Chapter1AssetImporter.WireHeroWeaponVisual(go.AddComponent<PlayerEquippedWeaponVisual>());
            var plGo = new GameObject("PlayerLantern");
            plGo.transform.SetParent(go.transform, false); plGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var pl = plGo.AddComponent<Light2D>(); pl.lightType = Light2D.LightType.Point;
            pl.color = new Color(0.82f, 1f, 0.84f, 1f); pl.intensity = 0.85f; pl.pointLightOuterRadius = 7.2f;
            return go;
        }

        private static Tilemap CreateTilemapLayer(Transform parent, string name, string layerName, int order, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.layer = LayerMask.NameToLayer(layerName);
            var tm = go.AddComponent<Tilemap>(); var tr = go.AddComponent<TilemapRenderer>();
            tr.sortingLayerName = "World"; tr.sortingOrder = order; if (litMat != null) tr.sharedMaterial = litMat;
            return tm;
        }

        private static void FillGroundSurface(Tilemap tm, Transform colRoot, PhysicsMaterial2D mat, Dictionary<string, Tile> t, int x0, int x1, int yBot, int yTop)
        {
            for (int x = x0; x <= x1; x++)
            {
                for (int y = yBot; y < yTop; y++) tm.SetTile(new Vector3Int(x, y, 0), t["Wall_Stone"]);
                tm.SetTile(new Vector3Int(x, yTop, 0), x == x0 ? t["Ground_Left"] : (x == x1 ? t["Ground_Right"] : t["Ground_Mid"]));
            }
            var go = new GameObject($"Ground_{x0}_{x1}"); go.transform.SetParent(colRoot, false); go.layer = LayerMask.NameToLayer("Ground");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, (yBot + yTop + 1) * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(x1 - x0 + 1, yTop - yBot + 1); col.sharedMaterial = mat;
        }

        private static void FillRectWithBox(Tilemap tm, Transform colRoot, PhysicsMaterial2D mat, Tile tile, int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) tm.SetTile(new Vector3Int(x, y, 0), tile);
            var go = new GameObject($"Wall_{x0}_{y0}"); go.transform.SetParent(colRoot, false); go.layer = LayerMask.NameToLayer("Ground");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, (y0 + y1 + 1) * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(x1 - x0 + 1, y1 - y0 + 1); col.sharedMaterial = mat;
        }

        private static void FillOneWay(Tilemap tm, Transform colRoot, Tile tile, int x0, int x1, int y)
        {
            for (int x = x0; x <= x1; x++) tm.SetTile(new Vector3Int(x, y, 0), tile);
            var go = new GameObject($"OneWay_{x0}_{y}"); go.transform.SetParent(colRoot, false); go.layer = LayerMask.NameToLayer("OneWayPlatform");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, y + 0.84f, 0f);
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(x1 - x0 + 1, 0.32f); col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
        }

        private static void CreateMovingPlatform(Transform parent, string name, Vector3 a, Vector3 b, float spd, Sprite sp, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = a;
            go.layer = LayerMask.NameToLayer("OneWayPlatform");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingLayerName = "World"; sr.sortingOrder = 2;
            sr.drawMode = SpriteDrawMode.Sliced; sr.size = new Vector2(3.6f, 0.45f); if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(3.6f, 0.4f); col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
            var mp = go.AddComponent<MovingPlatform2D>(); mp.pointA = a; mp.pointB = b; mp.speed = spd;
        }

        private static void CreateCrumblingPlatform(Transform parent, Vector3 pos, float width, Sprite sp, Material litMat)
        {
            var go = new GameObject("CrumblingPlatform"); go.transform.SetParent(parent, false); go.transform.position = pos;
            go.layer = LayerMask.NameToLayer("OneWayPlatform");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingLayerName = "World"; sr.sortingOrder = 2;
            sr.color = new Color(0.95f, 0.78f, 0.55f, 1f);
            sr.drawMode = SpriteDrawMode.Sliced; sr.size = new Vector2(width, 0.45f); if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(width, 0.4f); col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
            go.AddComponent<CrumblingPlatform2D>();
        }

        private static void CreatePendulumBlade(Transform parent, Vector3 pivotPos, int dmg, float phase, Sprite sp, Material litMat)
        {
            var pivot = new GameObject("PendulumPivot");
            pivot.transform.SetParent(parent, false); pivot.transform.position = pivotPos;
            var blade = new GameObject("PendulumBlade");
            blade.transform.SetParent(pivot.transform, false); blade.transform.localPosition = new Vector3(0f, -2.8f, 0f);
            var sr = blade.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingLayerName = "Actors"; sr.sortingOrder = 6;
            sr.color = new Color(1f, 0.42f, 0.42f, 1f); blade.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = blade.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = 0.65f;
            var p = pivot.AddComponent<PendulumBladeHazard2D>();
            p.damage = dmg; p.phaseOffset = phase;
            var bTrig = blade.AddComponent<PendulumBladeRelay>();
            bTrig.owner = p;
        }

        private static void CreateMiasmaPool(Transform parent, Vector3 pos, float width, int dmg, Color tint, Sprite sp)
        {
            var go = new GameObject("MiasmaHazardPool"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.color = tint; sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(width, 0.9f);
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(width - 0.2f, 0.7f);
            var m = go.AddComponent<MiasmaHazardZone2D>(); m.tickDamage = dmg;
        }

        private static void CreateWallDartTrap(Transform parent, Vector3 pos, Vector2 dir, float interval, float phase, float dmg, Sprite wallSprite, Sprite projSprite, Material litMat)
        {
            var go = new GameObject("WallDartTrap"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = wallSprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var trap = go.AddComponent<WallDartTrap2D>();
            trap.fireDirection = dir; trap.fireInterval = interval; trap.phaseOffset = phase;
            trap.dartDamage = dmg; trap.projectileSprite = projSprite;
            trap.tintColor = new Color(0.35f, 1f, 0.45f, 1f);
        }

        private static void CreateCrusherPillar(Transform parent, Vector3 topPos, float dropDist, int dmg, float phase, Sprite sp, Material litMat)
        {
            var go = new GameObject("CrusherPillarTrap"); go.transform.SetParent(parent, false); go.transform.position = topPos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingLayerName = "Actors"; sr.sortingOrder = 5;
            sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(1.4f, 2.2f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.2f, 2.0f);
            var trap = go.AddComponent<CrusherPillarTrap2D>();
            trap.dropDistance = dropDist; trap.damage = dmg; trap.phaseOffset = phase;
        }

        private static void CreateFlameGeyser(Transform parent, Vector3 pos, int dmg, float phase, Sprite sp, Color eruptCol, Material litMat)
        {
            var go = new GameObject("FlameGeyserTrap"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.0f, 3.1f); col.offset = new Vector2(0f, 1.55f);
            var trap = go.AddComponent<FlameGeyserTrap2D>();
            trap.damage = dmg; trap.phaseOffset = phase; trap.eruptColor = eruptCol;
        }

        private static void AddParallax(Transform parent, string name, Transform cam, string relPath, float fx, float fy, string layer, int order, Color tint, float yPos)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{Chapter1AssetImporter.Chapter2ArtFolder}/{relPath}");
            go.AddComponent<ParallaxLayerController>().Configure(cam, sp, fx, fy, layer, order, tint, yPos);
        }

        private static void CreateTorchWithLight(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("Torch"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 2;
            if (litMat != null) sr.sharedMaterial = litMat;
            var lGo = new GameObject("TorchLight"); lGo.transform.SetParent(go.transform, false); lGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var l = lGo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point;
            l.color = new Color(0.55f, 1f, 0.65f, 1f); l.intensity = 1.2f; l.pointLightOuterRadius = 7.5f;
        }

        private static void CreateZoneTrigger(Transform parent, string name, Vector2 pos, Vector2 size, ZoneType zone, string displayName, BgmTrack bgm)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = size;
            var zt = go.AddComponent<ZoneTrigger2D>(); zt.zoneType = zone; zt.zoneDisplayName = displayName; zt.defaultBgm = bgm;
        }

        private static void CreateNpc(Transform parent, string name, Vector3 pos, Sprite sprite, string npcName, bool isScholar, EquipmentItemSO reward, Material litMat, bool isBlacksmith = false, EquipmentItemSO bonusPotion = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.4f, 1.8f); col.offset = new Vector2(0f, 0.9f);
            var npc = go.AddComponent<NpcInteractable>();
            npc.persistentId = name; npc.npcName = npcName; npc.isBelltowerScholar = isScholar; npc.rewardWeapon = reward;
            npc.isBlacksmith = isBlacksmith; npc.bonusPotion = bonusPotion;
        }

        private static void CreateBreakableUrn(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("BreakableSoulUrn"); go.transform.SetParent(parent, false); go.transform.position = pos;
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.color = new Color(0.55f, 0.92f, 1f, 0.95f); go.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.0f, 1.1f); col.offset = new Vector2(0f, 0.55f);
            go.AddComponent<BreakableLootProp>();
        }

        private static void CreateBloodAltar(Transform parent, string name, Vector3 pos, Sprite sprite, string altarName, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.color = new Color(1f, 0.35f, 0.42f, 1f); if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.4f, 1.8f); col.offset = new Vector2(0f, 0.9f);
            go.AddComponent<BloodAltarInteractable>().altarName = altarName;
        }

        private static void CreateChest(Transform parent, string name, Vector3 pos, Sprite sprite, EquipmentItemSO reward, bool isBelfry, Material litMat, bool requireGuardians = false, float guardRadius = 15f)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.2f, 1.2f); col.offset = new Vector2(0f, 0.6f);
            var chest = go.AddComponent<LootChestInteractable>(); chest.persistentId = name; chest.rewardItem = reward; chest.isHiddenBelfryChest = isBelfry;
            chest.requireClearGuardians = requireGuardians; chest.guardianCheckRadius = guardRadius;
        }

        private static void CreateCheckpoint(Transform parent, string name, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.6f, 2f); col.offset = new Vector2(0f, 1f);
            var sh = go.AddComponent<CheckpointShrine>();
            var lGo = new GameObject("ShrineLight"); lGo.transform.SetParent(go.transform, false); lGo.transform.localPosition = new Vector3(0f, 1f, 0f);
            var l = lGo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.color = new Color(0.5f, 0.85f, 1f, 1f); l.intensity = 1.1f; l.pointLightOuterRadius = 5f;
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
            var esGo = new GameObject("EventSystem"); esGo.AddComponent<EventSystem>(); esGo.AddComponent<StandaloneInputModule>();
            var canvasGo = new GameObject("HUDCanvas");
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.AddComponent<GameHudUI>(); canvasGo.AddComponent<InventoryWindowUI>();
            canvasGo.AddComponent<MobileTouchControlsUI>(); canvasGo.AddComponent<StartAndSaveMenuUI>();
            StoryDialogueWiring.AttachDialogueUi(canvasGo.transform, "Ch2");
        }
    }
}
