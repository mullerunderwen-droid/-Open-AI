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
    public static class Chapter3SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Chapter3Scene.unity";
        private const string TilesDir = "Assets/ScriptableObjects/Chapter3Tiles";

        public static void BuildChapter3Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var items = ItemDatabaseCreator.CreateAllItems();
            var tBridge = Chapter1AssetImporter.CreateZoneTilesFrom(Chapter1AssetImporter.Chapter3ArtFolder, TilesDir, "AstralBridge");
            var tSpire = Chapter1AssetImporter.CreateZoneTilesFrom(Chapter1AssetImporter.Chapter3ArtFolder, TilesDir, "VoidSpire");
            var tRift = Chapter1AssetImporter.CreateZoneTilesFrom(Chapter1AssetImporter.Chapter3ArtFolder, TilesDir, "AbyssRift");
            var tThrone = Chapter1AssetImporter.CreateZoneTilesFrom(Chapter1AssetImporter.Chapter3ArtFolder, TilesDir, "EclipseThrone");

            Material litMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteLit.mat");
            Material rimMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteRim.mat");

            // 1. Camera + PostProcess + Global Light 2D
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 7.2f;
            cam.backgroundColor = new Color(0.04f, 0.03f, 0.09f, 1f);
            cam.transform.position = new Vector3(10f, 5.5f, -10f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var camCtrl = camGo.AddComponent<CameraController2D>();
            camCtrl.SetWorldBounds(new Vector2(8f, -2f), new Vector2(488f, 32f));

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = Urp2DSetupUtility.EnsurePostProcessProfile();

            var gLightGo = new GameObject("Global Light 2D");
            var gLight = gLightGo.AddComponent<Light2D>();
            gLight.lightType = Light2D.LightType.Global;
            gLight.color = new Color(0.72f, 0.64f, 0.94f, 1f);
            gLight.intensity = 0.68f;

            // 2. Parallax Backgrounds (Chapter 3 Eclipse & Astral Spires)
            var bgRoot = new GameObject("ParallaxBackgroundRoot");
            AddParallax(bgRoot.transform, "BG_Far", camGo.transform, "Backgrounds/BG_Far_Eclipse.png", 0.15f, 0.03f, "BackgroundFar", 0, new Color(0.95f, 0.92f, 1f, 1f), 7.5f);
            AddParallax(bgRoot.transform, "BG_Mid", camGo.transform, "Backgrounds/BG_Mid_Astral.png", 0.45f, 0.08f, "BackgroundMid", 0, new Color(0.92f, 0.88f, 1f, 0.92f), 7.0f);
            AddParallax(bgRoot.transform, "BG_Near", camGo.transform, "Backgrounds/BG_Near.png", 1.15f, 0.14f, "ParallaxNear", 0, new Color(0.92f, 0.88f, 1f, 0.55f), 6.2f);

            // 3. Tilemap Grid & Colliders
            var gridGo = new GameObject("Grid");
            gridGo.AddComponent<Grid>();
            var decorTm = GothicTerrainDecorator.CreateDecorLayer(gridGo.transform, litMat, new Color(0.56f, 0.50f, 0.68f, 1f));
            var groundTm = CreateTilemapLayer(gridGo.transform, "GroundTilemap", "Ground", 0, litMat);
            var platTm = CreateTilemapLayer(gridGo.transform, "PlatformTilemap", "OneWayPlatform", 1, litMat);
            var collidersRoot = new GameObject("LevelColliders");
            var zeroFriction = new PhysicsMaterial2D("ZeroFrictionCh3") { friction = 0f, bounciness = 0f };
            var worldRoot = new GameObject("WorldPropsAndTriggers");

            // 4. Sculpt 5 Handcrafted Zones (495 units)
            SculptWorld(decorTm, groundTm, platTm, collidersRoot.transform, worldRoot.transform, zeroFriction,
                tBridge, tSpire, tRift, tThrone, items, litMat);

            // 5. Player (Spawns on Floating Eclipse Outpost Cliff Y=4.2!)
            var playerGo = BuildPlayer(items, litMat, rimMat);
            playerGo.transform.position = new Vector3(5f, 4.2f, 0f);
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
            PhysicsMaterial2D mat, Dictionary<string, Tile> tBridge, Dictionary<string, Tile> tSpire,
            Dictionary<string, Tile> tRift, Dictionary<string, Tile> tThrone,
            Dictionary<string, EquipmentItemSO> items, Material litMat)
        {
            var bSprites = Chapter1AssetImporter.LoadSpritesByNameFrom(Chapter1AssetImporter.Chapter3ArtFolder, "Tiles/Tileset_AstralBridge.png");
            var sSprites = Chapter1AssetImporter.LoadSpritesByNameFrom(Chapter1AssetImporter.Chapter3ArtFolder, "Tiles/Tileset_VoidSpire.png");
            var rSprites = Chapter1AssetImporter.LoadSpritesByNameFrom(Chapter1AssetImporter.Chapter3ArtFolder, "Tiles/Tileset_AbyssRift.png");
            var tSprites = Chapter1AssetImporter.LoadSpritesByNameFrom(Chapter1AssetImporter.Chapter3ArtFolder, "Tiles/Tileset_EclipseThrone.png");

            FillRectWithBox(ground, colRoot, mat, tBridge["Wall_Stone"], -2, 0, -1, 28);
            FillRectWithBox(ground, colRoot, mat, tThrone["Wall_Stone"], 496, 0, 498, 28);
            var dartProj = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4)[2];

            // === ZONE 1: FLOATING ECLIPSE OUTPOST CLIFF (0..34, Y=2..3 -> top Y=4.0) ===
            FillGroundSurface(ground, colRoot, mat, tBridge, 0, 34, 2, 3);
            FillOneWay(plat, colRoot, tBridge["Platform_Wood"], 18, 22, 5);
            FillOneWay(plat, colRoot, tBridge["Platform_Stone"], 24, 29, 6);
            CreateChest(worldRoot, "Ch3_Chest_CampRoof", new Vector3(26.5f, 7.0f, 0f), bSprites.GetValueOrDefault("Prop_Chest"), items["RubyRing"], false, litMat);
            CreateNpc(worldRoot, "Ch3_NPC_Guide", new Vector3(10f, 4.0f, 0f), bSprites.GetValueOrDefault("Prop_Banner"), "星界引路人", false, null, litMat);
            CreateNpc(worldRoot, "Ch3_NPC_Blacksmith", new Vector3(15f, 4.0f, 0f), bSprites.GetValueOrDefault("Prop_Shrine"), "大师锻造师", false, items["WardenPlate"], litMat, true, items["EclipseElixir"]);
            CreateCheckpoint(worldRoot, "Ch3_Shrine_Camp", new Vector3(6f, 4.0f, 0f), bSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_Camp", new Vector2(17f, 6f), new Vector2(34f, 14f), ZoneType.Camp, "第三章 · 悬空蚀月前哨崖", BgmTrack.CampTitle);

            // === ZONE 2: FLOATING ASTRAL ARCHIPELAGO (35..152, TRUE SKY-ISLANDS, NO CONTINUOUS GROUND!) ===
            FillGroundSurface(ground, colRoot, mat, tBridge, 38, 49, 3, 4); // top 5
            CreateCrumblingPlatform(worldRoot, new Vector3(51.5f, 5.8f, 0f), 3.0f, bSprites.GetValueOrDefault("Platform_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, tBridge, 54, 68, 5, 6); // top 7
            CreateFlameGeyser(worldRoot, new Vector3(61f, 7.0f, 0f), 26, 0f, bSprites.GetValueOrDefault("Prop_Spike"), new Color(0.65f, 0.35f, 1f, 0.90f), litMat);
            FillGroundSurface(ground, colRoot, mat, tBridge, 73, 87, 3, 4); // top 5
            CreatePendulumBlade(worldRoot, new Vector3(76f, 10.6f, 0f), 32, 0.2f, bSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateBloodAltar(worldRoot, "Ch3_Altar_Bridge", new Vector3(80f, 5.0f, 0f), bSprites.GetValueOrDefault("Prop_Shrine"), "星穹鲜血祭坛", litMat);
            CreateWallDartTrap(worldRoot, new Vector3(86.5f, 6.2f, 0f), Vector2.left, 2.1f, 0f, 24f, bSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            CreateMovingPlatform(worldRoot, "Ch3_IslandFerry", new Vector3(89f, 5.8f, 0f), new Vector3(92f, 7.6f, 0f), 3.0f, bSprites.GetValueOrDefault("Platform_Wood"), litMat);
            FillGroundSurface(ground, colRoot, mat, tBridge, 94, 109, 6, 7); // top 8
            CreateFlameGeyser(worldRoot, new Vector3(97f, 8.0f, 0f), 26, 0.7f, bSprites.GetValueOrDefault("Prop_Spike"), new Color(0.65f, 0.35f, 1f, 0.90f), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(111f, 8.6f, 0f), 3.0f, bSprites.GetValueOrDefault("Platform_Stone"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(114.5f, 9.4f, 0f), 3.0f, bSprites.GetValueOrDefault("Platform_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, tBridge, 117, 131, 8, 9); // top 10
            CreateWallDartTrap(worldRoot, new Vector3(130.5f, 11.2f, 0f), Vector2.left, 2.0f, 0.8f, 24f, bSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            FillGroundSurface(ground, colRoot, mat, tBridge, 135, 152, 5, 6); // top 7
            CreateChest(worldRoot, "Ch3_Chest_ArchipelagoDagger", new Vector3(124f, 10.0f, 0f), bSprites.GetValueOrDefault("Prop_Chest"), items["VoidDagger"], false, litMat, true, 18f);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_Bridge", new Vector2(93f, 8f), new Vector2(116f, 22f), ZoneType.Courtyard, "碎裂星穹浮岛群", BgmTrack.Exploration);

            // === ZONE 3: INVERTED VOID TWIN-TOWERS (153..256, EVERY STEP STRICTLY +2.0u!) ===
            FillGroundSurface(ground, colRoot, mat, tSpire, 154, 176, 5, 6); // West Tower Base (top Y=7.0)
            FillOneWay(plat, colRoot, tSpire["Platform_Wood"], 156, 168, 8);   // top Y=9.0 (+2.0)
            FillOneWay(plat, colRoot, tSpire["Platform_Stone"], 164, 175, 10); // top Y=11.0 (+2.0)
            FillOneWay(plat, colRoot, tSpire["Platform_Wood"], 156, 167, 12);  // top Y=13.0 (+2.0)
            FillOneWay(plat, colRoot, tSpire["Platform_Stone"], 164, 175, 14); // top Y=15.0 (+2.0)
            FillOneWay(plat, colRoot, tSpire["Platform_Wood"], 156, 168, 16);  // top Y=17.0 (+2.0)
            FillOneWay(plat, colRoot, tSpire["Platform_Stone"], 165, 175, 18); // top Y=19.0 (+2.0, open sky to hop right onto X=177!)
            CreateFlameGeyser(worldRoot, new Vector3(169f, 7.0f, 0f), 26, 0.4f, sSprites.GetValueOrDefault("Prop_Spike"), new Color(0.75f, 0.35f, 1f, 0.90f), litMat);
            // High Astral Skybridge (177..225, Y=19..20 -> top Y=21.0, +2.0u from Step 6!)
            FillGroundSurface(ground, colRoot, mat, tSpire, 177, 225, 19, 20);
            CreateNpc(worldRoot, "Ch3_NPC_Scholar", new Vector3(182f, 21.0f, 0f), sSprites.GetValueOrDefault("Prop_Banner"), "星象先知", true, items["BloodchaliceRing"], litMat);
            CreateCrusherPillar(worldRoot, new Vector3(189f, 25.4f, 0f), 3.3f, 32, 0f, sSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(201f, 25.4f, 0f), 3.3f, 32, 0.8f, sSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(212f, 26.6f, 0f), 32, 0.4f, sSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateChest(worldRoot, "Ch3_Chest_Spire", new Vector3(222f, 21.0f, 0f), sSprites.GetValueOrDefault("Prop_Chest"), items["EclipseAegis"], true, litMat, true, 20f);
            CreateChest(worldRoot, "Ch3_Chest_SpireKatana", new Vector3(204f, 21.0f, 0f), sSprites.GetValueOrDefault("Prop_Chest"), items["AstralKatana"], false, litMat, true, 18f);
            // East Tower Descent & Return Climb (every step <= 2.0u!)
            FillOneWay(plat, colRoot, tSpire["Platform_Stone"], 227, 237, 18);
            FillOneWay(plat, colRoot, tSpire["Platform_Wood"], 229, 239, 16);
            FillOneWay(plat, colRoot, tSpire["Platform_Stone"], 227, 237, 14);
            FillOneWay(plat, colRoot, tSpire["Platform_Wood"], 229, 239, 12);
            FillOneWay(plat, colRoot, tSpire["Platform_Stone"], 227, 237, 10);
            FillOneWay(plat, colRoot, tSpire["Platform_Wood"], 229, 239, 8);
            FillOneWay(plat, colRoot, tSpire["Platform_Stone"], 232, 240, 7);
            FillGroundSurface(ground, colRoot, mat, tSpire, 232, 256, 4, 5); // top 6
            CreateWallDartTrap(worldRoot, new Vector3(255f, 7.2f, 0f), Vector2.left, 2.0f, 0.3f, 24f, sSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            CreateCheckpoint(worldRoot, "Ch3_Shrine_Spire", new Vector3(250f, 6.0f, 0f), sSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_Spire", new Vector2(204f, 14f), new Vector2(104f, 30f), ZoneType.BelltowerBranch, "虚空双子塔与星穹天桥", BgmTrack.Exploration);

            // === ZONE 4: SKY-STEP TRIBUNAL & ELEVATED ELITE ARENA (257..374) ===
            FillGroundSurface(ground, colRoot, mat, tRift, 260, 274, 4, 5); // top 6
            FillGroundSurface(ground, colRoot, mat, tRift, 278, 294, 5, 6); // top 7
            CreateCrusherPillar(worldRoot, new Vector3(286f, 11.4f, 0f), 3.3f, 32, 0.2f, rSprites.GetValueOrDefault("Wall_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, tRift, 298, 324, 6, 7); // top 8
            CreateBloodAltar(worldRoot, "Ch3_Altar_Rift", new Vector3(310f, 8.0f, 0f), rSprites.GetValueOrDefault("Prop_Shrine"), "深渊鲜血祭坛", litMat);
            // Elevated Tribunal Elite Arena (325..374, Y=7..8 -> top 9)
            FillGroundSurface(ground, colRoot, mat, tRift, 325, 374, 7, 8);
            CreateCheckpoint(worldRoot, "Ch3_Shrine_Rift", new Vector3(368f, 9.0f, 0f), rSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_Rift", new Vector2(316f, 9f), new Vector2(116f, 20f), ZoneType.Catacomb, "断罪天阶与浮空审判台", BgmTrack.Exploration);

            // === ZONE 5: GRAND STAIRWAY & ELEVATED Y=13 ECLIPSE THRONE (375..495) ===
            FillGroundSurface(ground, colRoot, mat, tThrone, 378, 392, 8, 9); // top 10
            CreateBloodAltar(worldRoot, "Ch3_Altar_Throne", new Vector3(384f, 10.0f, 0f), tSprites.GetValueOrDefault("Prop_Shrine"), "蚀月鲜血祭坛", litMat);
            FillGroundSurface(ground, colRoot, mat, tThrone, 396, 412, 9, 10); // top 11
            CreateFlameGeyser(worldRoot, new Vector3(402f, 11.0f, 0f), 28, 0f, tSprites.GetValueOrDefault("Prop_Spike"), new Color(0.85f, 0.25f, 1f, 0.92f), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(407f, 16.6f, 0f), 34, 0.6f, tSprites.GetValueOrDefault("Prop_Spike"), litMat);

            // Elevated Eclipse Throne Boss Arena (416..495, Y=11..12 -> top 13.0)
            FillGroundSurface(ground, colRoot, mat, tThrone, 416, 495, 11, 12);
            FillOneWay(plat, colRoot, tThrone["Platform_Stone"], 446, 452, 14);
            FillOneWay(plat, colRoot, tThrone["Platform_Stone"], 474, 480, 14);
            CreateChest(worldRoot, "Ch3_Chest_Elixir", new Vector3(424f, 13.0f, 0f), tSprites.GetValueOrDefault("Prop_Chest"), items["EclipseElixir"], false, litMat);
            CreateCheckpoint(worldRoot, "Ch3_Shrine_Throne", new Vector3(428f, 13.0f, 0f), tSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_BossArena", new Vector2(464f, 17f), new Vector2(54f, 18f), ZoneType.BossArena, "蚀月终焉圣座 · 高天决战", BgmTrack.Boss);

            var portalGo = new GameObject("TrilogyVictoryMonument");
            portalGo.transform.SetParent(worldRoot, false);
            portalGo.transform.position = new Vector3(484f, 13.0f, 0f);
            var pSr = portalGo.AddComponent<SpriteRenderer>();
            pSr.sprite = tSprites.GetValueOrDefault("Prop_Shrine");
            pSr.sortingLayerName = "World"; pSr.sortingOrder = 5;
            if (litMat != null) pSr.sharedMaterial = litMat;
            var pCol = portalGo.AddComponent<BoxCollider2D>();
            pCol.isTrigger = true; pCol.size = new Vector2(1.8f, 2.6f); pCol.offset = new Vector2(0f, 1.2f);
            var pLightGo = new GameObject("MonumentLight");
            pLightGo.transform.SetParent(portalGo.transform, false);
            pLightGo.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            var pLight = pLightGo.AddComponent<Light2D>();
            pLight.lightType = Light2D.LightType.Point;
            pLight.color = new Color(1f, 0.85f, 0.35f, 1f);
            pLight.pointLightOuterRadius = 6f;
            var portal = portalGo.AddComponent<ChapterTransitionPortal>();
            portal.targetSceneName = "Chapter4Scene";
            portal.portalTitle = "第四章：寒渊古墓与双岔冰窟";

            foreach (float tx in new[] { 12f, 44f, 62f, 82f, 102f, 124f, 144f, 165f, 190f, 215f, 245f, 268f, 286f, 310f, 340f, 368f, 386f, 405f, 428f, 452f, 476f })
            {
                var sp = tx < 146 ? bSprites : (tx < 249 ? sSprites : (tx < 373 ? rSprites : tSprites));
                float ty = tx < 35 ? 5.3f : (tx < 153 ? 11.3f : (tx < 226 ? 22.3f : (tx < 325 ? 9.3f : (tx < 375 ? 10.3f : (tx < 415 ? 12.3f : 14.3f)))));
                CreateTorchWithLight(worldRoot, new Vector3(tx, ty, 0f), sp.GetValueOrDefault("Prop_Torch"), litMat);
            }
            foreach (float ux in new[] { 43f, 102f, 142f, 196f, 242f, 315f, 388f, 422f })
            {
                var sp = ux < 146 ? bSprites : (ux < 249 ? sSprites : (ux < 373 ? rSprites : tSprites));
                float uy = ux < 50 ? 5.0f : (ux < 110 ? 8.0f : (ux < 153 ? 7.0f : (ux < 226 ? 21.0f : (ux < 260 ? 6.0f : (ux < 325 ? 8.0f : (ux < 395 ? 10.0f : 13.0f))))));
                CreateBreakableUrn(worldRoot, new Vector3(ux, uy, 0f), sp.GetValueOrDefault("Prop_Chest"), litMat);
            }

            // === CHAPTER 3 FLOATING ARCHIPELAGO ROCK ROOTS + WALKABLE ASTRAL HIGH-ROADS ===
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tBridge, 0, 34, 1, 7);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tBridge, 2, 32, 7, 4, 9, true);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tBridge, 38, 49, 2, 6);
            GothicTerrainDecorator.PaintWalkableArch(decor, plat, colRoot, tBridge, 40, 47, 5, 9);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tBridge["Platform_Wood"], 50, 56, 9);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tBridge, 54, 68, 4, 6);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tBridge["Platform_Stone"], 58, 66, 9);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tBridge, 73, 87, 2, 6);
            GothicTerrainDecorator.PaintWalkableArch(decor, plat, colRoot, tBridge, 77, 84, 5, 9);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tBridge, 94, 109, 5, 7);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tBridge["Platform_Stone"], 97, 106, 10);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tBridge, 117, 131, 7, 7);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tBridge["Platform_Wood"], 120, 129, 12);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tBridge, 135, 152, 4, 6);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tBridge["Platform_Stone"], 138, 148, 9);
            // Zone 3 Void Twin-Towers Masonry & High Skybridge Walkable Arches
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tSpire, 154, 176, 4, 6);
            GothicTerrainDecorator.PaintBackWall(decor, tSpire, 156, 175, 7, 19, true);
            GothicTerrainDecorator.PaintPillar(decor, tSpire, 155, 7, 21);
            GothicTerrainDecorator.PaintPillar(decor, tSpire, 176, 7, 21);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tSpire, 178, 224, 7, 21, 26, true);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tSpire, 179, 223, 18, 6);
            GothicTerrainDecorator.PaintBackWall(decor, tSpire, 227, 240, 6, 19, true);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tSpire, 232, 256, 3, 6);
            // Zone 4 Sky-Step Tribunal Undersides & Walkable Rafters
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tRift, 260, 274, 3, 5);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tRift["Platform_Wood"], 262, 272, 8);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tRift, 278, 294, 4, 5);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tRift["Platform_Stone"], 281, 292, 9);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tRift, 298, 324, 5, 6);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tRift["Platform_Wood"], 302, 318, 10);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tRift, 325, 374, 6, 8);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tRift, 327, 372, 9, 9, 14, true);
            // Zone 5 Grand Stairway & Eclipse Throne Monumental Colonnade
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tThrone, 378, 392, 7, 6);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tThrone, 396, 412, 8, 6);
            GothicTerrainDecorator.PaintFloatingIslandRoot(decor, tThrone, 416, 495, 10, 9);
            GothicTerrainDecorator.PaintBackWall(decor, tThrone, 434, 492, 13, 22, true);
            GothicTerrainDecorator.PaintColonnade(decor, tThrone, 420, 492, 8, 13, 23, true);
        }

        private static void SpawnEnemies(Transform worldRoot, Dictionary<string, EquipmentItemSO> items, Material litMat, Material rimMat)
        {
            var ch3 = Chapter1AssetImporter.Chapter3ArtFolder;
            var ch2 = Chapter1AssetImporter.Chapter2ArtFolder;
            var ch1 = Chapter1AssetImporter.ArtFolder;

            var wraith = BuildEnemy(ch3, "Enemy_AbyssWraith", typeof(AbyssWraithAI), "Enemies/Enemy_AbyssWraith.png", items["EclipseElixir"], litMat, rimMat, new Color(0.8f, 0.35f, 1f, 0.45f));
            var seraph = BuildEnemy(ch3, "Enemy_VoidSeraph", typeof(AbyssWraithAI), "Enemies/Enemy_VoidSeraph.png", items["EclipseElixir"], litMat, rimMat, new Color(0.95f, 0.78f, 1f, 0.55f));
            seraph.GetComponent<EnemyBase>().enemyTitle = "虚空堕落炽天使";
            var templar = BuildEnemy(ch3, "Enemy_EclipseTemplar", typeof(ShieldSkeletonAI), "Enemies/Enemy_EclipseTemplar.png", items["HealthPotion"], litMat, rimMat, new Color(1f, 0.82f, 0.45f, 0.45f));
            var assn = BuildEnemy(ch2, "Enemy_ShadowAssassin", typeof(AssassinCultistAI), "Enemies/Enemy_ShadowAssassin.png", items["ManaPotion"], litMat, rimMat, new Color(0.85f, 0.25f, 0.95f, 0.4f));
            var alch = BuildEnemy(ch2, "Enemy_PlagueAlchemist", typeof(PlagueAlchemistAI), "Enemies/Enemy_PlagueAlchemist.png", items["HealthPotion"], litMat, rimMat, new Color(0.35f, 1f, 0.45f, 0.4f));
            var zealot = BuildEnemy(ch1, "Enemy_InquisitorZealot", typeof(InquisitorZealotAI), "Enemies/Enemy_InquisitorZealot.png", items["ManaPotion"], litMat, rimMat, new Color(1f, 0.72f, 0.3f, 0.4f));

            // Ground enemies strictly on solid floating islands & sky-decks!
            Object.Instantiate(templar, new Vector3(44f, 5.2f, 0f), Quaternion.identity);
            Object.Instantiate(assn, new Vector3(64f, 7.2f, 0f), Quaternion.identity);
            Object.Instantiate(templar, new Vector3(101f, 8.2f, 0f), Quaternion.identity);
            Object.Instantiate(assn, new Vector3(124f, 10.2f, 0f), Quaternion.identity);
            Object.Instantiate(templar, new Vector3(143f, 7.2f, 0f), Quaternion.identity);
            Object.Instantiate(alch, new Vector3(165f, 7.2f, 0f), Quaternion.identity);
            Object.Instantiate(zealot, new Vector3(163f, 17.2f, 0f), Quaternion.identity);
            Object.Instantiate(assn, new Vector3(242f, 6.2f, 0f), Quaternion.identity);
            Object.Instantiate(templar, new Vector3(304f, 8.2f, 0f), Quaternion.identity);
            Object.Instantiate(assn, new Vector3(318f, 8.2f, 0f), Quaternion.identity);
            Object.Instantiate(templar, new Vector3(386f, 10.2f, 0f), Quaternion.identity);
            Object.Instantiate(assn, new Vector3(422f, 13.2f, 0f), Quaternion.identity);

            // Hovering Abyss Wraiths & Void Seraphs
            foreach (Vector3 pos in new[] { new Vector3(60f, 9.5f, 0f), new Vector3(205f, 24.0f, 0f), new Vector3(406f, 14.5f, 0f) })
                Object.Instantiate(wraith, pos, Quaternion.identity);
            foreach (Vector3 pos in new[] { new Vector3(112f, 11.5f, 0f), new Vector3(220f, 23.5f, 0f), new Vector3(284f, 10.5f, 0f) })
                Object.Instantiate(seraph, pos, Quaternion.identity);

            // Mid-Chapter Elite Arena (325..374, Y=9)
            var eEntGo = new GameObject("Ch3EliteEntWall");
            eEntGo.transform.SetParent(worldRoot, false); eEntGo.layer = LayerMask.NameToLayer("Ground");
            eEntGo.transform.position = new Vector3(326f, 14f, 0f);
            var eEntCol = eEntGo.AddComponent<BoxCollider2D>(); eEntCol.size = new Vector2(1f, 14f); eEntCol.enabled = false;

            var eExtGo = new GameObject("Ch3EliteExitWall");
            eExtGo.transform.SetParent(worldRoot, false); eExtGo.layer = LayerMask.NameToLayer("Ground");
            eExtGo.transform.position = new Vector3(362f, 14f, 0f);
            var eExtCol = eExtGo.AddComponent<BoxCollider2D>(); eExtCol.size = new Vector2(1f, 14f); eExtCol.enabled = false;

            var elite = BuildElite(ch3, "Bosses/Elite_EclipseTribunal.png", true, items["AbyssalStaff"], eEntCol, eExtCol, litMat, rimMat);
            Object.Instantiate(elite, new Vector3(346f, 9.2f, 0f), Quaternion.identity);

            // Final Trilogy Boss + Gate (T3 ExecutionerAxe — pushes T5 EclipseGreatsword to Chapter 5!)
            var boss = BuildBoss(ch3, items["ExecutionerAxe"], litMat, rimMat);
            boss.transform.position = new Vector3(468f, 13.2f, 0f);

            var lockGo = new GameObject("Ch3BossLockWall");
            lockGo.transform.SetParent(worldRoot, false); lockGo.layer = LayerMask.NameToLayer("Ground");
            lockGo.transform.position = new Vector3(435.5f, 18f, 0f);
            var lwCol = lockGo.AddComponent<BoxCollider2D>(); lwCol.size = new Vector2(1f, 14f); lwCol.enabled = false;

            var gateGo = new GameObject("Ch3BossGate");
            gateGo.transform.SetParent(worldRoot, false); gateGo.transform.position = new Vector3(440f, 16f, 0f);
            var gCol = gateGo.AddComponent<BoxCollider2D>(); gCol.isTrigger = true; gCol.size = new Vector2(2f, 12f);
            var gate = gateGo.AddComponent<BossArenaGate>();
            gate.boss = boss.GetComponent<EnemyBase>();
            gate.leftLockWall = lwCol;
            gate.arenaCameraCenter = new Vector2(464f, 16.5f);
            var ch3BossSr = boss.GetComponent<SpriteRenderer>();
            StoryDialogueWiring.WirePreBossDialogue(gate, "Ch3", ch3BossSr != null ? ch3BossSr.sprite : null);

            Object.DestroyImmediate(wraith); Object.DestroyImmediate(seraph); Object.DestroyImmediate(templar); Object.DestroyImmediate(assn);
            Object.DestroyImmediate(alch); Object.DestroyImmediate(zealot); Object.DestroyImmediate(elite);
        }

        private static GameObject BuildEnemy(string artFolder, string name, System.Type aiType, string sheetPath, EquipmentItemSO drop, Material litMat, Material rimMat, Color rimCol)
        {
            var go = new GameObject(name); go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingLayerName = "Actors"; sr.sortingOrder = 8;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>(); rb.gravityScale = 3.5f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(0.85f, 1.5f); col.offset = new Vector2(0f, 0.75f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>(); rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(rimCol);

            var ai = go.AddComponent(aiType) as EnemyBase;
            ai.guaranteedDrop = drop;
            ai.ApplyDifficultyScaling(1.95f, 1.70f);

            var idle = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Idle", 4);
            var move = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Move", 4);
            var atk = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Attack", 4);
            var hit = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Hit", 2);
            var death = Chapter1AssetImporter.LoadRowFrom(artFolder, sheetPath, "Death", 4);
            sr.sprite = idle[0];
            var projs = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4);

            if (ai is AbyssWraithAI aw) { aw.idleFrames = idle; aw.moveFrames = move; aw.attackFrames = atk; aw.hitFrames = hit; aw.deathFrames = death; aw.projectileSprite = projs[2]; }
            else if (ai is ShieldSkeletonAI ss) { ss.idleFrames = idle; ss.moveFrames = move; ss.attackFrames = atk; ss.hitFrames = hit; ss.deathFrames = death; }
            else if (ai is AssassinCultistAI ac) { ac.idleFrames = idle; ac.moveFrames = move; ac.attackFrames = atk; ac.hitFrames = hit; ac.deathFrames = death; }
            else if (ai is PlagueAlchemistAI pa) { pa.idleFrames = idle; pa.moveFrames = move; pa.attackFrames = atk; pa.hitFrames = hit; pa.deathFrames = death; pa.projectileSprite = projs[1]; }
            else if (ai is InquisitorZealotAI iz) { iz.idleFrames = idle; iz.shootFrames = atk; iz.hitFrames = hit; iz.deathFrames = death; iz.projectileSprite = projs[3]; }
            return go;
        }

        private static GameObject BuildElite(string artFolder, string sheetPath, bool ch3Var, EquipmentItemSO drop, Collider2D entWall, Collider2D extWall, Material litMat, Material rimMat)
        {
            var go = new GameObject("Elite_EclipseTribunal"); go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingLayerName = "Actors"; sr.sortingOrder = 9;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>(); rb.gravityScale = 3.5f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(1.1f, 2.0f); col.offset = new Vector2(0f, 1.0f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>(); rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(new Color(0.82f, 0.45f, 1f, 0.55f));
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
            ai.ApplyDifficultyScaling(1.95f, 1.70f);
            sr.sprite = ai.idleFrames[0];
            return go;
        }

        private static GameObject BuildBoss(string artFolder, EquipmentItemSO drop, Material litMat, Material rimMat)
        {
            var go = new GameObject("Boss_EclipseArchon"); go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingLayerName = "Actors"; sr.sortingOrder = 9;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>(); rb.gravityScale = 3.5f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(1.6f, 2.8f); col.offset = new Vector2(0f, 1.4f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>(); rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(new Color(0.75f, 0.48f, 1f, 0.55f));
            var ai = go.AddComponent<EclipseArchonBossAI>();
            ai.idleFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_EclipseArchon.png", "Idle", 4);
            ai.moveFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_EclipseArchon.png", "Move", 4);
            ai.attackAFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_EclipseArchon.png", "AttackA", 4);
            ai.attackBFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_EclipseArchon.png", "AttackB", 4);
            ai.hitFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_EclipseArchon.png", "Hit", 2);
            ai.deathFrames = Chapter1AssetImporter.LoadRowFrom(artFolder, "Bosses/Boss_EclipseArchon.png", "Death", 4);
            ai.shockwaveSprite = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4)[3];
            ai.guaranteedDrop = drop;
            ai.ApplyDifficultyScaling(1.95f, 1.70f);
            sr.sprite = ai.idleFrames[0];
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
            col.sharedMaterial = new PhysicsMaterial2D("ZeroFrictionPlayerCh3") { friction = 0f, bounciness = 0f };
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
            pl.color = new Color(0.85f, 0.78f, 1f, 1f); pl.intensity = 0.85f; pl.pointLightOuterRadius = 7.5f;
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
            sr.color = new Color(0.82f, 0.78f, 1f, 1f);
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
            sr.color = new Color(0.95f, 0.35f, 1f, 1f); blade.transform.localScale = new Vector3(1.65f, 1.65f, 1f);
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
            trap.tintColor = new Color(0.82f, 0.42f, 1f, 1f);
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
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{Chapter1AssetImporter.Chapter3ArtFolder}/{relPath}");
            go.AddComponent<ParallaxLayerController>().Configure(cam, sp, fx, fy, layer, order, tint, yPos);
        }

        private static void CreateTorchWithLight(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("Torch"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 2;
            if (litMat != null) sr.sharedMaterial = litMat;
            var lGo = new GameObject("TorchLight"); lGo.transform.SetParent(go.transform, false); lGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var l = lGo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point;
            l.color = new Color(0.75f, 0.55f, 1f, 1f); l.intensity = 1.25f; l.pointLightOuterRadius = 7.5f;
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
            sr.color = new Color(0.75f, 0.65f, 1f, 0.95f); go.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.0f, 1.1f); col.offset = new Vector2(0f, 0.55f);
            go.AddComponent<BreakableLootProp>();
        }

        private static void CreateBloodAltar(Transform parent, string name, Vector3 pos, Sprite sprite, string altarName, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.color = new Color(1f, 0.35f, 0.62f, 1f); if (litMat != null) sr.sharedMaterial = litMat;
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
            var l = lGo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.color = new Color(0.75f, 0.58f, 1f, 1f); l.intensity = 1.1f; l.pointLightOuterRadius = 5f;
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
            StoryDialogueWiring.AttachDialogueUi(canvasGo.transform, "Ch3");
        }
    }
}
