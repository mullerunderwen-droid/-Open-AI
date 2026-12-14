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
    public static class Chapter1SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Chapter1Scene.unity";
        private const string TilesDir = "Assets/ScriptableObjects/Chapter1Tiles";

        public static void BuildChapter1Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var items = ItemDatabaseCreator.CreateAllItems();
            var courtyardTiles = CreateZoneTiles("Courtyard");
            var belltowerTiles = CreateZoneTiles("Belltower");
            var catacombTiles = CreateZoneTiles("Catacomb");
            var cathedralTiles = CreateZoneTiles("Cathedral");

            Material litMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteLit.mat");
            Material rimMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteRim.mat");

            // 1. Camera + AudioListener + PostProcess + Global Light 2D
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7.2f;
            cam.backgroundColor = new Color(0.04f, 0.04f, 0.08f, 1f);
            cam.transform.position = new Vector3(10f, 4.5f, -10f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var camCtrl = camGo.AddComponent<CameraController2D>();
            camCtrl.SetWorldBounds(new Vector2(8f, -1f), new Vector2(448f, 26f));

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = Urp2DSetupUtility.EnsurePostProcessProfile();

            var gLightGo = new GameObject("Global Light 2D");
            var gLight = gLightGo.AddComponent<Light2D>();
            gLight.lightType = Light2D.LightType.Global;
            gLight.color = new Color(0.76f, 0.70f, 0.60f, 1f);
            gLight.intensity = 0.72f;

            // 2. Parallax Backgrounds
            var bgRoot = new GameObject("ParallaxBackgroundRoot");
            AddParallax(bgRoot.transform, "BG_Far", camGo.transform, "Backgrounds/BG_Far.png", 0.15f, 0.03f, "BackgroundFar", 0, new Color(0.86f, 0.88f, 0.96f, 1f), 7.5f);
            AddParallax(bgRoot.transform, "BG_Mid", camGo.transform, "Backgrounds/BG_Mid.png", 0.45f, 0.08f, "BackgroundMid", 0, new Color(0.78f, 0.82f, 0.92f, 0.95f), 7.0f);
            AddParallax(bgRoot.transform, "BG_Near", camGo.transform, "Backgrounds/BG_Near.png", 1.15f, 0.14f, "ParallaxNear", 0, new Color(0.9f, 0.9f, 0.95f, 0.55f), 6.2f);

            // 3. Tilemap Grid & Exact Colliders
            var gridGo = new GameObject("Grid");
            gridGo.AddComponent<Grid>();
            var decorTm = GothicTerrainDecorator.CreateDecorLayer(gridGo.transform, litMat, new Color(0.56f, 0.56f, 0.64f, 1f));
            var groundTm = CreateTilemapLayer(gridGo.transform, "GroundTilemap", "Ground", 0, litMat);
            var platTm = CreateTilemapLayer(gridGo.transform, "PlatformTilemap", "OneWayPlatform", 1, litMat);
            var collidersRoot = new GameObject("LevelColliders");
            var zeroFriction = new PhysicsMaterial2D("ZeroFrictionCh1") { friction = 0f, bounciness = 0f };
            var worldRoot = new GameObject("WorldPropsAndTriggers");

            // 4. Sculpt All 5 Handcrafted Zones (~455 units across!)
            SculptChapter1World(decorTm, groundTm, platTm, collidersRoot.transform, worldRoot.transform, zeroFriction,
                courtyardTiles, belltowerTiles, catacombTiles, cathedralTiles, items, litMat);

            // 5. Player (Chapter 1 96x96 PPU=48)
            var playerGo = BuildCh1Player(items, litMat, rimMat);
            playerGo.transform.position = new Vector3(5f, 2.2f, 0f);
            camCtrl.SetTarget(playerGo.transform);

            // 6. Enemies (6 distinct species) + Mid-Chapter Elite + Final Boss
            SpawnChapter1Enemies(worldRoot.transform, items, litMat, rimMat);

            // 7. Systems, Audio, Atmosphere, SaveLoad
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

        private static void SculptChapter1World(Tilemap decor, Tilemap ground, Tilemap plat, Transform colRoot, Transform worldRoot,
            PhysicsMaterial2D mat, Dictionary<string, Tile> tCourt, Dictionary<string, Tile> tBell,
            Dictionary<string, Tile> tCata, Dictionary<string, Tile> tCath,
            Dictionary<string, EquipmentItemSO> items, Material litMat)
        {
            var cSprites = Chapter1AssetImporter.LoadSpritesByName("Tiles/Tileset_Courtyard.png");
            var bSprites = Chapter1AssetImporter.LoadSpritesByName("Tiles/Tileset_Belltower.png");
            var kSprites = Chapter1AssetImporter.LoadSpritesByName("Tiles/Tileset_Catacomb.png");
            var dSprites = Chapter1AssetImporter.LoadSpritesByName("Tiles/Tileset_Cathedral.png");

            // Boundary Walls
            FillRectWithBox(ground, colRoot, mat, tCourt["Wall_Stone"], -2, 0, -1, 24);
            FillRectWithBox(ground, colRoot, mat, tCath["Wall_Stone"], 456, 0, 458, 24);

            // === ZONE 1: CAMP SANCTUARY (0..32) ===
            FillGroundSurface(ground, colRoot, mat, tCourt, 0, 32, 0, 1);
            // Tutorial: Y=4.0 reachable via single jump (+2.28); Y=5.3 requires double jump!
            FillOneWay(plat, colRoot, tCourt["Platform_Wood"], 18, 22, 3); // top Y=4.0
            FillOneWay(plat, colRoot, tCourt["Platform_Stone"], 24, 29, 4); // top Y=5.0 -> double jump test!
            CreateChest(worldRoot, "Ch1_Chest_CampRoof", new Vector3(26.5f, 5.0f, 0f), cSprites.GetValueOrDefault("Prop_Chest"), items["IronHelmet"], false, litMat);
            CreateNpc(worldRoot, "Ch1_NPC_Guide", new Vector3(10f, 2.0f, 0f), cSprites.GetValueOrDefault("Prop_Banner"), "巡礼向导", false, null, litMat);
            CreateNpc(worldRoot, "Ch1_NPC_Blacksmith", new Vector3(15f, 2.0f, 0f), cSprites.GetValueOrDefault("Prop_Shrine"), "营地铁匠", false, items["IronHelmet"], litMat, true, items["HealthPotion"]);
            CreateCheckpoint(worldRoot, "Shrine_Camp", new Vector3(6f, 2.0f, 0f), cSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Camp", new Vector2(16f, 5f), new Vector2(32f, 14f), ZoneType.Camp, "灰烬营地圣坛", BgmTrack.CampTitle);

            // === ZONE 2: RUINED COURTYARD & SPIKE BRIDGES (33..128) ===
            FillGroundSurface(ground, colRoot, mat, tCourt, 33, 52, 0, 1);
            // Spike Pit 53..57 with safety ledge & bridge
            FillGroundSurface(ground, colRoot, mat, tCourt, 53, 57, -2, -1);
            CreateSpikes(worldRoot, new Vector3(55.5f, 0.25f, 0f), 4.5f, cSprites.GetValueOrDefault("Prop_Spike"));
            FillOneWay(plat, colRoot, tCourt["Platform_Wood"], 53, 57, 3); // aerial bridge (top Y=4.0)
            FillGroundSurface(ground, colRoot, mat, tCourt, 58, 92, 0, 1);
            // Sniper upper perches (top Y=5.0 & Y=6.0 -> double jump!)
            FillOneWay(plat, colRoot, tCourt["Platform_Stone"], 39, 46, 4);
            FillOneWay(plat, colRoot, tCourt["Platform_Wood"], 66, 73, 4);
            FillOneWay(plat, colRoot, tCourt["Platform_Stone"], 76, 83, 5);
            // Moving bridge over Courtyard Abyss 93..105
            CreateMovingPlatform(worldRoot, "Courtyard_Ferry", new Vector3(95f, 2.5f, 0f), new Vector3(103f, 3.8f, 0f), 3.0f, cSprites.GetValueOrDefault("Platform_Wood"), litMat);
            FillGroundSurface(ground, colRoot, mat, tCourt, 106, 128, 0, 1);
            FillOneWay(plat, colRoot, tCourt["Platform_Stone"], 114, 121, 4);
            CreateChest(worldRoot, "Ch1_Chest_Courtyard1", new Vector3(42.5f, 5.0f, 0f), cSprites.GetValueOrDefault("Prop_Chest"), items["RubyRing"], false, litMat);
            CreateChest(worldRoot, "Ch1_Chest_Courtyard2", new Vector3(117.5f, 5.0f, 0f), cSprites.GetValueOrDefault("Prop_Chest"), items["ShadowDagger"], false, litMat, true, 16f);
            CreateCheckpoint(worldRoot, "Shrine_Courtyard", new Vector3(86f, 2.0f, 0f), cSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Courtyard", new Vector2(80f, 5f), new Vector2(96f, 18f), ZoneType.Courtyard, "荒废外庭与断桥", BgmTrack.Exploration);

            // === ZONE 3: BELLTOWER VERTICAL SPIRE (129..225, climbs Y=2 -> Y=19 in smooth +2u steps!) ===
            FillGroundSurface(ground, colRoot, mat, tBell, 129, 154, 0, 1);
            // Smooth stepped Belltower chimney (every step strictly +2.0u, wall-jump optional!)
            FillOneWay(plat, colRoot, tBell["Platform_Wood"], 142, 148, 3);
            FillOneWay(plat, colRoot, tBell["Platform_Stone"], 143, 148, 5);
            FillOneWay(plat, colRoot, tBell["Platform_Wood"], 142, 147, 7);
            FillOneWay(plat, colRoot, tBell["Platform_Stone"], 143, 148, 9);
            FillOneWay(plat, colRoot, tBell["Platform_Wood"], 142, 147, 11);
            FillOneWay(plat, colRoot, tBell["Platform_Stone"], 143, 148, 13);
            FillOneWay(plat, colRoot, tBell["Platform_Wood"], 142, 147, 15);
            FillOneWay(plat, colRoot, tBell["Platform_Stone"], 143, 148, 16);
            FillRectWithBox(ground, colRoot, mat, tBell["Wall_Stone"], 141, 4, 141, 18);
            FillRectWithBox(ground, colRoot, mat, tBell["Wall_Stone"], 149, 5, 149, 16);
            // Upper Belltower Roof & Moving Gondola (Y=18..20)
            FillGroundSurface(ground, colRoot, mat, tBell, 149, 188, 17, 18);
            CreateMovingPlatform(worldRoot, "Belltower_Gondola", new Vector3(190f, 18.5f, 0f), new Vector3(204f, 18.5f, 0f), 3.2f, bSprites.GetValueOrDefault("Platform_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, tBell, 206, 225, 17, 18);
            // Lower alternate Catacomb path below Belltower (155..225 at Y=0..1)
            FillGroundSurface(ground, colRoot, mat, tBell, 155, 225, 0, 1);
            CreateNpc(worldRoot, "Ch1_NPC_Scholar", new Vector3(168f, 19.0f, 0f), bSprites.GetValueOrDefault("Prop_Banner"), "被困学者", true, items["MoonlitKatana"], litMat);
            CreateChest(worldRoot, "Ch1_Chest_Belfry", new Vector3(215f, 19.0f, 0f), bSprites.GetValueOrDefault("Prop_Chest"), items["EmeraldAmulet"], true, litMat, true, 18f);
            CreateCheckpoint(worldRoot, "Shrine_Belltower", new Vector3(220f, 2.0f, 0f), bSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Belltower", new Vector2(176f, 12f), new Vector2(96f, 28f), ZoneType.BelltowerBranch, "钟楼竖井与风廊", BgmTrack.Exploration);

            // === ZONE 4: SUNKEN CATACOMBS & ELITE ARENA (226..345) ===
            FillGroundSurface(ground, colRoot, mat, tCata, 226, 260, 0, 1);
            // Spike Trench 261..274 with coffin moving ferry
            FillGroundSurface(ground, colRoot, mat, tCata, 261, 274, -2, -1);
            CreateSpikes(worldRoot, new Vector3(267.5f, 0.25f, 0f), 13.5f, kSprites.GetValueOrDefault("Prop_Spike"));
            CreateMovingPlatform(worldRoot, "Catacomb_CoffinFerry", new Vector3(262f, 2.2f, 0f), new Vector3(272f, 2.2f, 0f), 2.8f, kSprites.GetValueOrDefault("Platform_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, tCata, 275, 345, 0, 1);
            FillOneWay(plat, colRoot, tCata["Platform_Wood"], 284, 292, 4);
            FillOneWay(plat, colRoot, tCata["Platform_Stone"], 295, 303, 5);
            CreateChest(worldRoot, "Ch1_Chest_Catacomb", new Vector3(299f, 6.0f, 0f), kSprites.GetValueOrDefault("Prop_Chest"), items["HunterCrossbow"], false, litMat, true, 18f);
            CreateCheckpoint(worldRoot, "Shrine_Catacomb", new Vector3(342f, 2.0f, 0f), kSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Catacomb", new Vector2(285f, 5f), new Vector2(118f, 18f), ZoneType.Catacomb, "地下骸骨墓穴", BgmTrack.Exploration);

            // === ZONE 5: CATHEDRAL OF JUDGEMENT & FINAL BOSS (346..455) ===
            FillGroundSurface(ground, colRoot, mat, tCath, 346, 376, 0, 1);
            FillOneWay(plat, colRoot, tCath["Platform_Stone"], 356, 364, 4);
            // Chandelier Jump Gauntlet 377..394
            FillGroundSurface(ground, colRoot, mat, tCath, 377, 394, -2, -1);
            CreateSpikes(worldRoot, new Vector3(385.5f, 0.25f, 0f), 17.5f, dSprites.GetValueOrDefault("Prop_Spike"));
            CreateMovingPlatform(worldRoot, "Cathedral_Chandelier1", new Vector3(378f, 3.0f, 0f), new Vector3(384f, 4.2f, 0f), 2.9f, dSprites.GetValueOrDefault("Platform_Wood"), litMat);
            CreateMovingPlatform(worldRoot, "Cathedral_Chandelier2", new Vector3(386f, 4.2f, 0f), new Vector3(393f, 3.0f, 0f), 2.9f, dSprites.GetValueOrDefault("Platform_Wood"), litMat);
            FillGroundSurface(ground, colRoot, mat, tCath, 395, 455, 0, 1);
            FillOneWay(plat, colRoot, tCath["Platform_Stone"], 398, 405, 4);
            // Balance v4.3: CurseStaff moved to Ch2 Elite reward (no free epic staff in Ch1!)
            CreateChest(worldRoot, "Ch1_Chest_CathedralSupply", new Vector3(401.5f, 5.0f, 0f), dSprites.GetValueOrDefault("Prop_Chest"), items["InquisitorArmor"], false, litMat, true, 16f);
            CreateChest(worldRoot, "Ch1_Chest_Potions", new Vector3(409f, 2.0f, 0f), dSprites.GetValueOrDefault("Prop_Chest"), items["HealthPotion"], false, litMat);
            CreateCheckpoint(worldRoot, "Shrine_Cathedral", new Vector3(407f, 2.0f, 0f), dSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_BossArena", new Vector2(434f, 6f), new Vector2(42f, 16f), ZoneType.BossArena, "断罪大教堂 · 终局祭坛", BgmTrack.Boss);

            var portalGo = new GameObject("Chapter2TransitionPortal");
            portalGo.transform.SetParent(worldRoot, false);
            portalGo.transform.position = new Vector3(449f, 2.0f, 0f);
            var pSr = portalGo.AddComponent<SpriteRenderer>();
            pSr.sprite = dSprites.GetValueOrDefault("Prop_Shrine");
            pSr.sortingLayerName = "World"; pSr.sortingOrder = 5;
            if (litMat != null) pSr.sharedMaterial = litMat;
            var pCol = portalGo.AddComponent<BoxCollider2D>();
            pCol.isTrigger = true; pCol.size = new Vector2(1.8f, 2.6f); pCol.offset = new Vector2(0f, 1.2f);
            var pLightGo = new GameObject("PortalLight");
            pLightGo.transform.SetParent(portalGo.transform, false);
            pLightGo.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            var pLight = pLightGo.AddComponent<Light2D>();
            pLight.lightType = Light2D.LightType.Point;
            pLight.color = new Color(0.45f, 0.78f, 1f, 1f);
            pLight.pointLightOuterRadius = 5.5f;
            var portal = portalGo.AddComponent<ChapterTransitionPortal>();
            portal.targetSceneName = "Chapter2Scene";
            portal.portalTitle = "第二章：猩红钟渊与疫病水道";

            // Torches across all 5 zones
            for (int tx = 6; tx <= 450; tx += 18)
            {
                var sp = tx < 128 ? cSprites : (tx < 226 ? bSprites : (tx < 346 ? kSprites : dSprites));
                CreateTorchWithLight(worldRoot, new Vector3(tx, 3.3f, 0f), sp.GetValueOrDefault("Prop_Torch"), litMat);
            }

            // Breakable Soul Urns (reward EXP, HP, Combo)
            float[] urnXs = { 42f, 74f, 118f, 174f, 245f, 290f, 352f, 400f };
            foreach (float ux in urnXs)
            {
                var sp = ux < 128 ? cSprites : (ux < 226 ? bSprites : (ux < 346 ? kSprites : dSprites));
                CreateBreakableUrn(worldRoot, new Vector3(ux, 2.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), litMat);
            }

            // 3 Blood Altars (Courtyard, Catacomb, Cathedral)
            CreateBloodAltar(worldRoot, "BloodAltar_Courtyard", new Vector3(78f, 2.0f, 0f), cSprites.GetValueOrDefault("Prop_Shrine"), "庭院鲜血祭坛", litMat);
            CreateBloodAltar(worldRoot, "BloodAltar_Catacomb", new Vector3(288f, 2.0f, 0f), kSprites.GetValueOrDefault("Prop_Shrine"), "墓穴鲜血祭坛", litMat);
            CreateBloodAltar(worldRoot, "BloodAltar_Cathedral", new Vector3(360f, 2.0f, 0f), dSprites.GetValueOrDefault("Prop_Shrine"), "大教堂鲜血祭坛", litMat);

            // Chapter 1 Tactical Traps (Wall Darts, Bone Crushers, Hellfire Geysers)
            var dartProj = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4)[0];
            CreateWallDartTrap(worldRoot, new Vector3(45.5f, 5.9f, 0f), Vector2.left, 2.4f, 0f, 18f, cSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            CreateWallDartTrap(worldRoot, new Vector3(82.5f, 6.9f, 0f), Vector2.left, 2.3f, 0.8f, 18f, cSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            CreateFlameGeyser(worldRoot, new Vector3(71f, 2.0f, 0f), 20, 0f, cSprites.GetValueOrDefault("Prop_Spike"), new Color(1f, 0.42f, 0.14f, 0.88f), litMat);

            CreateWallDartTrap(worldRoot, new Vector3(162f, 20.0f, 0f), Vector2.left, 2.2f, 0.4f, 19f, bSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);
            CreateCrusherPillar(worldRoot, new Vector3(176f, 23.2f, 0f), 3.1f, 24, 0f, bSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateWallDartTrap(worldRoot, new Vector3(210f, 20.0f, 0f), Vector2.left, 2.2f, 1.1f, 19f, bSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);

            // Catacomb 3-Crusher Bone Press Corridor
            CreateCrusherPillar(worldRoot, new Vector3(244f, 6.4f, 0f), 3.3f, 25, 0f, kSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(251f, 6.4f, 0f), 3.3f, 25, 0.6f, kSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(258f, 6.4f, 0f), 3.3f, 25, 1.2f, kSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateWallDartTrap(worldRoot, new Vector3(292f, 3.1f, 0f), Vector2.left, 2.1f, 0.3f, 20f, kSprites.GetValueOrDefault("Prop_Pillar"), dartProj, litMat);

            // Cathedral Nave Geysers & Twin Crushers
            CreateFlameGeyser(worldRoot, new Vector3(352f, 2.0f, 0f), 22, 0.2f, dSprites.GetValueOrDefault("Prop_Spike"), new Color(1f, 0.35f, 0.14f, 0.90f), litMat);
            CreateFlameGeyser(worldRoot, new Vector3(366f, 2.0f, 0f), 22, 1.0f, dSprites.GetValueOrDefault("Prop_Spike"), new Color(1f, 0.35f, 0.14f, 0.90f), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(373f, 6.4f, 0f), 3.3f, 26, 0.4f, dSprites.GetValueOrDefault("Wall_Stone"), litMat);
            CreateFlameGeyser(worldRoot, new Vector3(399f, 2.0f, 0f), 22, 0.5f, dSprites.GetValueOrDefault("Prop_Spike"), new Color(1f, 0.35f, 0.14f, 0.90f), litMat);

            // === GOTHIC ARCHITECTURAL DEPTH + WALKABLE HIGH-ROAD PARKOUR FREEDOM ===
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tCourt, 2, 30, 7, 2, 7, true);
            GothicTerrainDecorator.PaintSteppedRuins(decor, tCourt, 34, 51, 2, 5);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tCourt["Platform_Wood"], 35, 38, 3);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tCourt["Platform_Stone"], 47, 51, 5);
            GothicTerrainDecorator.PaintWalkableArch(decor, plat, colRoot, tCourt, 60, 68, 2, 7);
            GothicTerrainDecorator.PaintWalkableArch(decor, plat, colRoot, tCourt, 74, 84, 2, 7);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tCourt["Platform_Wood"], 86, 91, 4);
            GothicTerrainDecorator.PaintSteppedRuins(decor, tCourt, 108, 126, 2, 6);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tCourt["Platform_Stone"], 108, 113, 3);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tCourt["Platform_Wood"], 122, 127, 5);
            // Belltower Masonry Shaft & Upper Wind-Gallery Colonnade (walkable high beams!)
            GothicTerrainDecorator.PaintBackWall(decor, tBell, 142, 148, 2, 18, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tBell, 151, 186, 7, 19, 23, true);
            GothicTerrainDecorator.PaintAqueductPiers(decor, tBell, 150, 188, 2, 16, 8);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tBell["Platform_Wood"], 162, 174, 4);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tBell["Platform_Stone"], 182, 196, 4);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tBell, 207, 224, 6, 19, 23, true);
            // Catacombs Crypt Alcoves & High-Road Rafters above Bone Press
            GothicTerrainDecorator.PaintBackWall(decor, tCata, 228, 259, 2, 7, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tCata, 228, 258, 6, 2, 7, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tCata, 276, 306, 8, 2, 7, true);
            GothicTerrainDecorator.PaintColonnade(decor, tCata, 308, 342, 8, 2, 9, true);
            // Cathedral Grand Nave (walkable rafters & tactical Boss Arena balcony perches!)
            GothicTerrainDecorator.PaintBackWall(decor, tCath, 348, 375, 2, 9, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, tCath, 348, 374, 6, 2, 7, true);
            GothicTerrainDecorator.PaintBackWall(decor, tCath, 412, 454, 2, 11, true);
            GothicTerrainDecorator.PaintColonnade(decor, tCath, 412, 452, 8, 2, 12, true);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tCath["Platform_Stone"], 424, 429, 3);
            GothicTerrainDecorator.AddWalkableLedge(plat, colRoot, tCath["Platform_Stone"], 443, 448, 3);
        }

        private static void SpawnChapter1Enemies(Transform worldRoot, Dictionary<string, EquipmentItemSO> items, Material litMat, Material rimMat)
        {
            var ghoul = BuildEnemy("Enemy_GhoulButcher", typeof(MeleeGhoulAI), "Enemies/Enemy_GhoulButcher.png", items["HealthPotion"], litMat, rimMat, new Color(0.55f, 0.9f, 0.4f, 0.35f));
            var cultist = BuildEnemy("Enemy_CultistCrossbow", typeof(RangedCultistAI), "Enemies/Enemy_CultistCrossbow.png", items["ManaPotion"], litMat, rimMat, new Color(0.72f, 0.42f, 1f, 0.42f));
            var gargoyle = BuildEnemy("Enemy_GargoyleBat", typeof(FlyingGargoyleAI), "Enemies/Enemy_GargoyleBat.png", items["HealthPotion"], litMat, rimMat, new Color(0.45f, 0.95f, 0.78f, 0.45f));
            var shield = BuildEnemy("Enemy_SkeletonShield", typeof(ShieldSkeletonAI), "Enemies/Enemy_SkeletonShield.png", items["HealthPotion"], litMat, rimMat, new Color(0.75f, 0.85f, 1f, 0.45f));
            var hound = BuildEnemy("Enemy_PlagueHound", typeof(PlagueHoundAI), "Enemies/Enemy_PlagueHound.png", items["ManaPotion"], litMat, rimMat, new Color(0.4f, 1f, 0.55f, 0.45f));
            var zealot = BuildEnemy("Enemy_InquisitorZealot", typeof(InquisitorZealotAI), "Enemies/Enemy_InquisitorZealot.png", items["ManaPotion"], litMat, rimMat, new Color(1f, 0.75f, 0.25f, 0.45f));

            // Courtyard
            Object.Instantiate(ghoul, new Vector3(38f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(cultist, new Vector3(44f, 5.2f, 0f), Quaternion.identity);
            Object.Instantiate(ghoul, new Vector3(64f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(cultist, new Vector3(79f, 6.2f, 0f), Quaternion.identity);
            Object.Instantiate(ghoul, new Vector3(112f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(cultist, new Vector3(124f, 2.2f, 0f), Quaternion.identity);

            // Belltower
            Object.Instantiate(gargoyle, new Vector3(156f, 21.5f, 0f), Quaternion.identity);
            Object.Instantiate(gargoyle, new Vector3(182f, 22.0f, 0f), Quaternion.identity);
            Object.Instantiate(gargoyle, new Vector3(212f, 22.0f, 0f), Quaternion.identity);
            Object.Instantiate(ghoul, new Vector3(172f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(cultist, new Vector3(198f, 2.2f, 0f), Quaternion.identity);

            // Catacombs
            Object.Instantiate(shield, new Vector3(238f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(hound, new Vector3(250f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(shield, new Vector3(282f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(hound, new Vector3(294f, 2.2f, 0f), Quaternion.identity);

            // Catacomb Mid-Chapter Elite Arena (X=308..338)
            var eliteEntWall = new GameObject("EliteArenaEntranceWall");
            eliteEntWall.transform.SetParent(worldRoot, false);
            eliteEntWall.layer = LayerMask.NameToLayer("Ground");
            eliteEntWall.transform.position = new Vector3(308f, 7f, 0f);
            var eEntCol = eliteEntWall.AddComponent<BoxCollider2D>();
            eEntCol.size = new Vector2(1f, 14f);
            eEntCol.enabled = false;

            var eliteWall = new GameObject("EliteArenaExitWall");
            eliteWall.transform.SetParent(worldRoot, false);
            eliteWall.layer = LayerMask.NameToLayer("Ground");
            eliteWall.transform.position = new Vector3(338f, 7f, 0f);
            var eCol = eliteWall.AddComponent<BoxCollider2D>();
            eCol.size = new Vector2(1f, 14f);
            eCol.enabled = false;
            var elite = BuildElite(items["IronWoodAxe"], eCol, litMat, rimMat);
            var eliteInst = Object.Instantiate(elite, new Vector3(326f, 2.2f, 0f), Quaternion.identity);
            eliteInst.GetComponent<GravekeeperEliteAI>().entranceLockWall = eEntCol;

            // Cathedral Gauntlet
            Object.Instantiate(shield, new Vector3(354f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(zealot, new Vector3(362f, 5.2f, 0f), Quaternion.identity);
            Object.Instantiate(hound, new Vector3(370f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(zealot, new Vector3(403f, 5.2f, 0f), Quaternion.identity);

            // Final Chapter 1 Boss + Arena Gate (T1 ApprenticeStaff — no Legendary axe in Chapter 1!)
            var bossInst = BuildChapter1Boss(items["ApprenticeStaff"], litMat, rimMat);
            bossInst.transform.position = new Vector3(440f, 2.2f, 0f);
            var lockWallGo = new GameObject("BossArenaLeftLockWall");
            lockWallGo.transform.SetParent(worldRoot, false);
            lockWallGo.layer = LayerMask.NameToLayer("Ground");
            lockWallGo.transform.position = new Vector3(415.5f, 7f, 0f);
            var lwCol = lockWallGo.AddComponent<BoxCollider2D>();
            lwCol.size = new Vector2(1f, 14f);
            lwCol.enabled = false;

            var gateGo = new GameObject("BossArenaGate");
            gateGo.transform.SetParent(worldRoot, false);
            gateGo.transform.position = new Vector3(420f, 5f, 0f);
            var gateCol = gateGo.AddComponent<BoxCollider2D>();
            gateCol.isTrigger = true;
            gateCol.size = new Vector2(2f, 12f);
            var gate = gateGo.AddComponent<BossArenaGate>();
            gate.boss = bossInst.GetComponent<ExecutionerBossAI>();
            gate.leftLockWall = lwCol;
            gate.arenaCameraCenter = new Vector2(436f, 5.8f);
            var bossSr = bossInst.GetComponent<SpriteRenderer>();
            StoryDialogueWiring.WirePreBossDialogue(gate, "Ch1", bossSr != null ? bossSr.sprite : null);

            Object.DestroyImmediate(ghoul);
            Object.DestroyImmediate(cultist);
            Object.DestroyImmediate(gargoyle);
            Object.DestroyImmediate(shield);
            Object.DestroyImmediate(hound);
            Object.DestroyImmediate(zealot);
            Object.DestroyImmediate(elite);
        }

        private static GameObject BuildCh1Player(Dictionary<string, EquipmentItemSO> items, Material litMat, Material rimMat)
        {
            var go = new GameObject("Player");
            go.tag = "Player";
            go.layer = LayerMask.NameToLayer("Player");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 10;
            if (litMat != null) sr.sharedMaterial = litMat;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = PlayerMotor2D.DefaultGravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.72f, 1.48f); col.offset = new Vector2(0f, 0.74f);
            col.sharedMaterial = new PhysicsMaterial2D("ZeroFrictionPlayer") { friction = 0f, bounciness = 0f };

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
            plGo.transform.SetParent(go.transform, false);
            plGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var pl = plGo.AddComponent<Light2D>();
            pl.lightType = Light2D.LightType.Point;
            pl.color = new Color(1f, 0.85f, 0.65f, 1f);
            pl.intensity = 0.80f;
            pl.pointLightOuterRadius = 7.0f;
            return go;
        }

        private static GameObject BuildEnemy(string name, System.Type aiType, string sheetPath, EquipmentItemSO drop, Material litMat, Material rimMat, Color rimCol)
        {
            var go = new GameObject(name);
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 8;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.5f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.85f, 1.5f); col.offset = new Vector2(0f, 0.75f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(rimCol);

            var ai = go.AddComponent(aiType) as EnemyBase;
            ai.guaranteedDrop = drop;
            ai.ApplyDifficultyScaling(1.20f, 1.20f);
            var idle = Chapter1AssetImporter.LoadRow(sheetPath, "Idle", 4);
            var move = Chapter1AssetImporter.LoadRow(sheetPath, "Move", 4);
            var atk = Chapter1AssetImporter.LoadRow(sheetPath, "Attack", 4);
            var hit = Chapter1AssetImporter.LoadRow(sheetPath, "Hit", 2);
            var death = Chapter1AssetImporter.LoadRow(sheetPath, "Death", 4);
            sr.sprite = idle[0];

            var projs = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4);
            if (ai is MeleeGhoulAI m) { m.idleFrames = idle; m.moveFrames = move; m.attackFrames = atk; m.hitFrames = hit; m.deathFrames = death; }
            else if (ai is RangedCultistAI r) { r.idleFrames = idle; r.shootFrames = atk; r.hitFrames = hit; r.deathFrames = death; r.projectileSprite = projs[1]; }
            else if (ai is FlyingGargoyleAI g) { g.idleFrames = idle; g.moveFrames = move; g.attackFrames = atk; g.hitFrames = hit; g.deathFrames = death; }
            else if (ai is ShieldSkeletonAI s) { s.idleFrames = idle; s.moveFrames = move; s.attackFrames = atk; s.hitFrames = hit; s.deathFrames = death; }
            else if (ai is PlagueHoundAI p) { p.idleFrames = idle; p.moveFrames = move; p.attackFrames = atk; p.hitFrames = hit; p.deathFrames = death; }
            else if (ai is InquisitorZealotAI z) { z.idleFrames = idle; z.shootFrames = atk; z.hitFrames = hit; z.deathFrames = death; z.projectileSprite = projs[3]; }
            return go;
        }

        private static GameObject BuildElite(EquipmentItemSO drop, Collider2D exitWall, Material litMat, Material rimMat)
        {
            var go = new GameObject("Elite_Gravekeeper");
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 9;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.5f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.1f, 2.0f); col.offset = new Vector2(0f, 1.0f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(new Color(0.45f, 1f, 0.6f, 0.45f));

            var ai = go.AddComponent<GravekeeperEliteAI>();
            ai.idleFrames = Chapter1AssetImporter.LoadRow("Bosses/Elite_Gravekeeper.png", "Idle", 4);
            ai.moveFrames = Chapter1AssetImporter.LoadRow("Bosses/Elite_Gravekeeper.png", "Move", 4);
            ai.attackAFrames = Chapter1AssetImporter.LoadRow("Bosses/Elite_Gravekeeper.png", "AttackA", 4);
            ai.attackBFrames = Chapter1AssetImporter.LoadRow("Bosses/Elite_Gravekeeper.png", "AttackB", 4);
            ai.hitFrames = Chapter1AssetImporter.LoadRow("Bosses/Elite_Gravekeeper.png", "Hit", 2);
            ai.deathFrames = Chapter1AssetImporter.LoadRow("Bosses/Elite_Gravekeeper.png", "Death", 4);
            ai.waveSprite = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4)[2];
            ai.guaranteedDrop = drop;
            ai.exitLockWall = exitWall;
            ai.ApplyDifficultyScaling(1.20f, 1.20f);
            sr.sprite = ai.idleFrames[0];
            return go;
        }

        private static GameObject BuildChapter1Boss(EquipmentItemSO drop, Material litMat, Material rimMat)
        {
            var go = new GameObject("Boss_ExecutionerKnight");
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 9;
            if (litMat != null) sr.sharedMaterial = litMat;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.5f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.5f, 3.0f); col.offset = new Vector2(0f, 1.5f);
            go.AddComponent<SpriteSheetAnimator>();
            var rim = go.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat); rim.SetDefaultRimColor(new Color(1f, 0.45f, 0.25f, 0.45f));

            var ai = go.AddComponent<ExecutionerBossAI>();
            ai.isChapter1FullBoss = true;
            ai.idleFrames = Chapter1AssetImporter.LoadRow("Bosses/Boss_ExecutionerKnight.png", "Idle", 4);
            ai.moveFrames = Chapter1AssetImporter.LoadRow("Bosses/Boss_ExecutionerKnight.png", "Move", 4);
            ai.attackAFrames = Chapter1AssetImporter.LoadRow("Bosses/Boss_ExecutionerKnight.png", "AttackA", 4);
            ai.attackBFrames = Chapter1AssetImporter.LoadRow("Bosses/Boss_ExecutionerKnight.png", "AttackB", 4);
            ai.hitFrames = Chapter1AssetImporter.LoadRow("Bosses/Boss_ExecutionerKnight.png", "Hit", 2);
            ai.deathFrames = Chapter1AssetImporter.LoadRow("Bosses/Boss_ExecutionerKnight.png", "Death", 4);
            ai.shockwaveSprite = Chapter1AssetImporter.LoadRow("FX/Projectiles.png", "Proj", 4)[3];
            ai.guaranteedDrop = drop;
            ai.ApplyDifficultyScaling(1.20f, 1.20f);
            sr.sprite = ai.idleFrames[0];
            return go;
        }

        private static Tilemap CreateTilemapLayer(Transform parent, string name, string layerName, int order, Material litMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer(layerName);
            var tm = go.AddComponent<Tilemap>();
            var tr = go.AddComponent<TilemapRenderer>();
            tr.sortingLayerName = "World"; tr.sortingOrder = order;
            if (litMat != null) tr.sharedMaterial = litMat;
            return tm;
        }

        private static void FillGroundSurface(Tilemap tm, Transform colRoot, PhysicsMaterial2D mat, Dictionary<string, Tile> t, int x0, int x1, int yBot, int yTop)
        {
            for (int x = x0; x <= x1; x++)
            {
                for (int y = yBot; y < yTop; y++) tm.SetTile(new Vector3Int(x, y, 0), t["Wall_Stone"]);
                Tile topTile = x == x0 ? t["Ground_Left"] : (x == x1 ? t["Ground_Right"] : t["Ground_Mid"]);
                tm.SetTile(new Vector3Int(x, yTop, 0), topTile);
            }
            var go = new GameObject($"Ground_{x0}_{x1}_Y{yBot}_{yTop}");
            go.transform.SetParent(colRoot, false);
            go.layer = LayerMask.NameToLayer("Ground");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, (yBot + yTop + 1) * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(x1 - x0 + 1, yTop - yBot + 1);
            col.sharedMaterial = mat;
        }

        private static void FillRectWithBox(Tilemap tm, Transform colRoot, PhysicsMaterial2D mat, Tile tile, int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    tm.SetTile(new Vector3Int(x, y, 0), tile);
            var go = new GameObject($"Wall_{x0}_{x1}_Y{y0}_{y1}");
            go.transform.SetParent(colRoot, false);
            go.layer = LayerMask.NameToLayer("Ground");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, (y0 + y1 + 1) * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(x1 - x0 + 1, y1 - y0 + 1);
            col.sharedMaterial = mat;
        }

        private static void FillOneWay(Tilemap tm, Transform colRoot, Tile tile, int x0, int x1, int y)
        {
            for (int x = x0; x <= x1; x++) tm.SetTile(new Vector3Int(x, y, 0), tile);
            var go = new GameObject($"OneWay_{x0}_{x1}_Y{y}");
            go.transform.SetParent(colRoot, false);
            go.layer = LayerMask.NameToLayer("OneWayPlatform");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, y + 1f - 0.175f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(x1 - x0 + 1, 0.35f);
            col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true; eff.surfaceArc = 160f;
        }

        private static void CreateMovingPlatform(Transform parent, string name, Vector3 a, Vector3 b, float spd, Sprite sp, Material litMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = a;
            go.layer = LayerMask.NameToLayer("OneWayPlatform");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp; sr.sortingLayerName = "World"; sr.sortingOrder = 2;
            sr.drawMode = SpriteDrawMode.Sliced; sr.size = new Vector2(3.6f, 0.45f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(3.6f, 0.4f); col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true; eff.surfaceArc = 160f;
            var mp = go.AddComponent<MovingPlatform2D>();
            mp.pointA = a; mp.pointB = b; mp.speed = spd;
        }

        private static void CreateSpikes(Transform parent, Vector3 pos, float width, Sprite sp)
        {
            var go = new GameObject("SpikeTrap");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(width, 0.9f);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(width - 0.2f, 0.65f);
            go.AddComponent<SpikeHazard2D>();
        }

        private static void CreateWallDartTrap(Transform parent, Vector3 pos, Vector2 dir, float interval, float phase, float dmg, Sprite wallSprite, Sprite projSprite, Material litMat)
        {
            var go = new GameObject("WallDartTrap");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = wallSprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var trap = go.AddComponent<WallDartTrap2D>();
            trap.fireDirection = dir; trap.fireInterval = interval; trap.phaseOffset = phase;
            trap.dartDamage = dmg; trap.projectileSprite = projSprite;
        }

        private static void CreateCrusherPillar(Transform parent, Vector3 topPos, float dropDist, int dmg, float phase, Sprite sp, Material litMat)
        {
            var go = new GameObject("CrusherPillarTrap");
            go.transform.SetParent(parent, false);
            go.transform.position = topPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp; sr.sortingLayerName = "Actors"; sr.sortingOrder = 5;
            sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(1.4f, 2.2f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(1.2f, 2.0f);
            var trap = go.AddComponent<CrusherPillarTrap2D>();
            trap.dropDistance = dropDist; trap.damage = dmg; trap.phaseOffset = phase;
        }

        private static void CreateFlameGeyser(Transform parent, Vector3 pos, int dmg, float phase, Sprite sp, Color eruptCol, Material litMat)
        {
            var go = new GameObject("FlameGeyserTrap");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(1.0f, 3.1f); col.offset = new Vector2(0f, 1.55f);
            var trap = go.AddComponent<FlameGeyserTrap2D>();
            trap.damage = dmg; trap.phaseOffset = phase; trap.eruptColor = eruptCol;
        }

        private static void AddParallax(Transform parent, string name, Transform cam, string relPath, float fx, float fy, string layer, int order, Color tint, float yPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{Chapter1AssetImporter.ArtFolder}/{relPath}");
            go.AddComponent<ParallaxLayerController>().Configure(cam, sp, fx, fy, layer, order, tint, yPos);
        }

        private static void CreateTorchWithLight(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("Torch");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 2;
            if (litMat != null) sr.sharedMaterial = litMat;
            var lGo = new GameObject("TorchLight");
            lGo.transform.SetParent(go.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var l = lGo.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = new Color(1f, 0.56f, 0.24f, 1f);
            l.intensity = 1.25f; l.pointLightOuterRadius = 7.5f;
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

        private static void CreateNpc(Transform parent, string name, Vector3 pos, Sprite sprite, string npcName, bool isScholar, EquipmentItemSO reward, Material litMat, bool isBlacksmith = false, EquipmentItemSO bonusPotion = null)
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
            npc.persistentId = name; npc.npcName = npcName; npc.isBelltowerScholar = isScholar; npc.rewardWeapon = reward;
            npc.isBlacksmith = isBlacksmith; npc.bonusPotion = bonusPotion;
        }

        private static void CreateBreakableUrn(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("BreakableSoulUrn");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.layer = LayerMask.NameToLayer("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.color = new Color(0.55f, 0.88f, 1f, 0.95f);
            go.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(1.0f, 1.1f); col.offset = new Vector2(0f, 0.55f);
            go.AddComponent<BreakableLootProp>();
        }

        private static void CreateBloodAltar(Transform parent, string name, Vector3 pos, Sprite sprite, string altarName, Material litMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.color = new Color(1f, 0.35f, 0.42f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(1.4f, 1.8f); col.offset = new Vector2(0f, 0.9f);
            var altar = go.AddComponent<BloodAltarInteractable>();
            altar.altarName = altarName;
        }

        private static void CreateChest(Transform parent, string name, Vector3 pos, Sprite sprite, EquipmentItemSO reward, bool isBelfry, Material litMat, bool requireGuardians = false, float guardRadius = 15f)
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
            chest.persistentId = name; chest.rewardItem = reward; chest.isHiddenBelfryChest = isBelfry;
            chest.requireClearGuardians = requireGuardians; chest.guardianCheckRadius = guardRadius;
        }

        private static void CreateCheckpoint(Transform parent, string name, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(1.6f, 2.2f); col.offset = new Vector2(0f, 1.1f);
            go.AddComponent<CheckpointShrine>();
        }

        private static Dictionary<string, Tile> CreateZoneTiles(string zone)
        {
            Directory.CreateDirectory(TilesDir);
            var sprites = Chapter1AssetImporter.LoadSpritesByName($"Tiles/Tileset_{zone}.png");
            var dict = new Dictionary<string, Tile>();
            string[] keys = { "Ground_Left", "Ground_Mid", "Ground_Right", "Wall_Stone", "Platform_Wood", "Platform_Stone" };
            foreach (var k in keys)
            {
                string path = $"{TilesDir}/Tile_{zone}_{k}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, path); }
                tile.sprite = sprites.GetValueOrDefault(k);
                tile.colliderType = Tile.ColliderType.Grid;
                EditorUtility.SetDirty(tile);
                dict[k] = tile;
            }
            AssetDatabase.SaveAssets();
            return dict;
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
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.AddComponent<GameHudUI>();
            canvasGo.AddComponent<InventoryWindowUI>();
            canvasGo.AddComponent<MobileTouchControlsUI>();
            canvasGo.AddComponent<StartAndSaveMenuUI>();
            StoryDialogueWiring.AttachDialogueUi(canvasGo.transform, "Ch1");
        }
    }
}
