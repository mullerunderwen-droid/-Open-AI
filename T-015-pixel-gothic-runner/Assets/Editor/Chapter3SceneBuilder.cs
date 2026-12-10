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
            cam.transform.position = new Vector3(10f, 4.5f, -10f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var camCtrl = camGo.AddComponent<CameraController2D>();
            camCtrl.SetWorldBounds(new Vector2(8f, -1f), new Vector2(488f, 30f));

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = Urp2DSetupUtility.EnsurePostProcessProfile();

            var gLightGo = new GameObject("Global Light 2D");
            var gLight = gLightGo.AddComponent<Light2D>();
            gLight.lightType = Light2D.LightType.Global;
            gLight.color = new Color(0.72f, 0.64f, 0.94f, 1f);
            gLight.intensity = 0.68f;

            // 2. Parallax Backgrounds (Chapter 3)
            var bgRoot = new GameObject("ParallaxBackgroundRoot");
            AddParallax(bgRoot.transform, "BG_Far", camGo.transform, "Backgrounds/BG_Far.png", 0.15f, 0.03f, "BackgroundFar", 0, new Color(0.88f, 0.84f, 0.98f, 1f), 7.5f);
            AddParallax(bgRoot.transform, "BG_Mid", camGo.transform, "Backgrounds/BG_Mid.png", 0.45f, 0.08f, "BackgroundMid", 0, new Color(0.82f, 0.78f, 0.96f, 0.95f), 7.0f);
            AddParallax(bgRoot.transform, "BG_Near", camGo.transform, "Backgrounds/BG_Near.png", 1.15f, 0.14f, "ParallaxNear", 0, new Color(0.92f, 0.88f, 1f, 0.55f), 6.2f);

            // 3. Tilemap Grid & Colliders
            var gridGo = new GameObject("Grid");
            gridGo.AddComponent<Grid>();
            var groundTm = CreateTilemapLayer(gridGo.transform, "GroundTilemap", "Ground", 0, litMat);
            var platTm = CreateTilemapLayer(gridGo.transform, "PlatformTilemap", "OneWayPlatform", 1, litMat);
            var collidersRoot = new GameObject("LevelColliders");
            var zeroFriction = new PhysicsMaterial2D("ZeroFrictionCh3") { friction = 0f, bounciness = 0f };
            var worldRoot = new GameObject("WorldPropsAndTriggers");

            // 4. Sculpt 5 Handcrafted Zones (495 units)
            SculptWorld(groundTm, platTm, collidersRoot.transform, worldRoot.transform, zeroFriction,
                tBridge, tSpire, tRift, tThrone, items, litMat);

            // 5. Player
            var playerGo = BuildPlayer(items, litMat, rimMat);
            playerGo.transform.position = new Vector3(5f, 2.2f, 0f);
            camCtrl.SetTarget(playerGo.transform);

            // 6. Enemies, Mid-Chapter Elite & Final Boss
            SpawnEnemies(worldRoot.transform, items, litMat, rimMat);

            // 7. Systems
            var sysGo = new GameObject("GameSystems");
            sysGo.AddComponent<HitstopAndShakeManager>();
            sysGo.AddComponent<CombatVfxSpawner>();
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

        private static void SculptWorld(Tilemap ground, Tilemap plat, Transform colRoot, Transform worldRoot,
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

            // === ZONE 1: ECLIPSE OUTPOST (0..32) ===
            FillGroundSurface(ground, colRoot, mat, tBridge, 0, 32, 0, 1);
            FillOneWay(plat, colRoot, tBridge["Platform_Wood"], 18, 22, 3);
            FillOneWay(plat, colRoot, tBridge["Platform_Stone"], 24, 29, 4);
            CreateChest(worldRoot, "Ch3_Chest_CampRoof", new Vector3(26.5f, 5.0f, 0f), bSprites.GetValueOrDefault("Prop_Chest"), items["RubyRing"], false, litMat);
            CreateNpc(worldRoot, "Ch3_NPC_Guide", new Vector3(10f, 2.0f, 0f), bSprites.GetValueOrDefault("Prop_Banner"), "星界引路人", false, null, litMat);
            CreateNpc(worldRoot, "Ch3_NPC_Blacksmith", new Vector3(15f, 2.0f, 0f), bSprites.GetValueOrDefault("Prop_Shrine"), "大师锻造师", false, items["WardenPlate"], litMat, true, items["EclipseElixir"]);
            CreateCheckpoint(worldRoot, "Ch3_Shrine_Camp", new Vector3(6f, 2.0f, 0f), bSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_Camp", new Vector2(16f, 5f), new Vector2(32f, 14f), ZoneType.Camp, "第三章 · 蚀月前哨祭坛", BgmTrack.CampTitle);

            // === ZONE 2: SHATTERED ASTRAL BRIDGES (33..145) ===
            FillGroundSurface(ground, colRoot, mat, tBridge, 33, 54, 0, 1);
            FillGroundSurface(ground, colRoot, mat, tBridge, 55, 66, -2, -1);
            CreateMiasmaPool(worldRoot, new Vector3(61f, 0.2f, 0f), 11.5f, 16, new Color(0.55f, 0.25f, 0.95f, 0.65f), bSprites.GetValueOrDefault("Platform_Wood"));
            CreateCrumblingPlatform(worldRoot, new Vector3(57.5f, 3.6f, 0f), 3.0f, bSprites.GetValueOrDefault("Platform_Stone"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(61.0f, 8.0f, 0f), 32, 0f, bSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(64.0f, 4.2f, 0f), 3.0f, bSprites.GetValueOrDefault("Platform_Stone"), litMat);

            FillGroundSurface(ground, colRoot, mat, tBridge, 67, 104, 0, 1);
            CreateBloodAltar(worldRoot, "Ch3_Altar_Bridge", new Vector3(90f, 2.0f, 0f), bSprites.GetValueOrDefault("Prop_Shrine"), "星穹鲜血祭坛", litMat);

            FillGroundSurface(ground, colRoot, mat, tBridge, 105, 116, -2, -1);
            CreateMiasmaPool(worldRoot, new Vector3(111f, 0.2f, 0f), 11.5f, 16, new Color(0.55f, 0.25f, 0.95f, 0.65f), bSprites.GetValueOrDefault("Platform_Wood"));
            CreateCrumblingPlatform(worldRoot, new Vector3(107.5f, 3.8f, 0f), 3.0f, bSprites.GetValueOrDefault("Platform_Wood"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(111.0f, 8.2f, 0f), 32, 1.3f, bSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(114.0f, 4.4f, 0f), 3.0f, bSprites.GetValueOrDefault("Platform_Wood"), litMat);

            FillGroundSurface(ground, colRoot, mat, tBridge, 117, 145, 0, 1);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_Bridge", new Vector2(89f, 5f), new Vector2(112f, 16f), ZoneType.Courtyard, "碎裂星穹浮桥", BgmTrack.Exploration);

            // === ZONE 3: TWIN VOID SPIRES (146..248) ===
            FillGroundSurface(ground, colRoot, mat, tSpire, 146, 248, 0, 1);
            FillRectWithBox(ground, colRoot, mat, tSpire["Wall_Stone"], 154, 5, 154, 20);
            FillRectWithBox(ground, colRoot, mat, tSpire["Wall_Stone"], 161, 5, 161, 20);
            FillOneWay(plat, colRoot, tSpire["Platform_Wood"], 155, 160, 5);
            FillOneWay(plat, colRoot, tSpire["Platform_Stone"], 155, 160, 10);
            FillOneWay(plat, colRoot, tSpire["Platform_Wood"], 155, 160, 15);
            FillGroundSurface(ground, colRoot, mat, tSpire, 161, 200, 19, 20);
            CreatePendulumBlade(worldRoot, new Vector3(188f, 25.5f, 0f), 32, 0.8f, sSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateMovingPlatform(worldRoot, "Ch3_AstralGondola", new Vector3(202f, 20.5f, 0f), new Vector3(218f, 20.5f, 0f), 3.8f, sSprites.GetValueOrDefault("Platform_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, tSpire, 220, 242, 19, 20);
            CreateNpc(worldRoot, "Ch3_NPC_Scholar", new Vector3(178f, 21.0f, 0f), sSprites.GetValueOrDefault("Prop_Banner"), "星象先知", true, items["BloodchaliceRing"], litMat);
            CreateChest(worldRoot, "Ch3_Chest_Spire", new Vector3(230f, 21.0f, 0f), sSprites.GetValueOrDefault("Prop_Chest"), items["EclipseAegis"], true, litMat);
            CreateCheckpoint(worldRoot, "Ch3_Shrine_Spire", new Vector3(240f, 2.0f, 0f), sSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_Spire", new Vector2(197f, 12f), new Vector2(102f, 28f), ZoneType.BelltowerBranch, "虚空双塔回廊", BgmTrack.Exploration);

            // === ZONE 4: ABYSSAL RIFT & TRIBUNAL ELITE (249..372) ===
            FillGroundSurface(ground, colRoot, mat, tRift, 249, 274, 0, 1);
            FillGroundSurface(ground, colRoot, mat, tRift, 275, 292, -2, -1);
            CreateMiasmaPool(worldRoot, new Vector3(284f, 0.2f, 0f), 17.5f, 16, new Color(0.55f, 0.25f, 0.95f, 0.68f), rSprites.GetValueOrDefault("Platform_Wood"));
            CreateMovingPlatform(worldRoot, "Ch3_RiftFerry", new Vector3(276f, 2.6f, 0f), new Vector3(290f, 2.6f, 0f), 3.5f, rSprites.GetValueOrDefault("Platform_Stone"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(284f, 8.0f, 0f), 32, 0.4f, rSprites.GetValueOrDefault("Prop_Spike"), litMat);

            FillGroundSurface(ground, colRoot, mat, tRift, 293, 372, 0, 1);
            FillOneWay(plat, colRoot, tRift["Platform_Wood"], 306, 314, 4);
            CreateBloodAltar(worldRoot, "Ch3_Altar_Rift", new Vector3(310f, 2.0f, 0f), rSprites.GetValueOrDefault("Prop_Shrine"), "深渊鲜血祭坛", litMat);
            CreateCheckpoint(worldRoot, "Ch3_Shrine_Rift", new Vector3(366f, 2.0f, 0f), rSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_Rift", new Vector2(310f, 5f), new Vector2(122f, 18f), ZoneType.Catacomb, "断罪深渊裂谷", BgmTrack.Exploration);

            // === ZONE 5: ECLIPSE THRONE & FINAL ARCHON BOSS (373..495) ===
            FillGroundSurface(ground, colRoot, mat, tThrone, 373, 395, 0, 1);
            CreateBloodAltar(worldRoot, "Ch3_Altar_Throne", new Vector3(384f, 2.0f, 0f), tSprites.GetValueOrDefault("Prop_Shrine"), "蚀月鲜血祭坛", litMat);

            FillGroundSurface(ground, colRoot, mat, tThrone, 396, 416, -2, -1);
            CreateMiasmaPool(worldRoot, new Vector3(406.5f, 0.2f, 0f), 20.5f, 16, new Color(0.55f, 0.25f, 0.95f, 0.68f), tSprites.GetValueOrDefault("Platform_Wood"));
            CreateMovingPlatform(worldRoot, "Ch3_ThroneFerry1", new Vector3(397f, 2.8f, 0f), new Vector3(404f, 4.0f, 0f), 3.4f, tSprites.GetValueOrDefault("Platform_Wood"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(403f, 8.2f, 0f), 32, 0f, tSprites.GetValueOrDefault("Prop_Spike"), litMat);
            CreateMovingPlatform(worldRoot, "Ch3_ThroneFerry2", new Vector3(406f, 4.0f, 0f), new Vector3(415f, 2.8f, 0f), 3.4f, tSprites.GetValueOrDefault("Platform_Wood"), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(411f, 8.2f, 0f), 32, 1.5f, tSprites.GetValueOrDefault("Prop_Spike"), litMat);

            FillGroundSurface(ground, colRoot, mat, tThrone, 417, 495, 0, 1);
            CreateChest(worldRoot, "Ch3_Chest_Elixir", new Vector3(424f, 2.0f, 0f), tSprites.GetValueOrDefault("Prop_Chest"), items["EclipseElixir"], false, litMat);
            CreateCheckpoint(worldRoot, "Ch3_Shrine_Throne", new Vector3(428f, 2.0f, 0f), tSprites.GetValueOrDefault("Prop_Shrine"), litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch3_BossArena", new Vector2(464f, 6f), new Vector2(54f, 18f), ZoneType.BossArena, "蚀月终焉王座 · 三部曲决战", BgmTrack.Boss);

            var portalGo = new GameObject("TrilogyVictoryMonument");
            portalGo.transform.SetParent(worldRoot, false);
            portalGo.transform.position = new Vector3(484f, 2.0f, 0f);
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
            portal.targetSceneName = "";
            portal.portalTitle = "三部曲荣耀纪念碑";

            for (int tx = 6; tx <= 490; tx += 18)
            {
                var sp = tx < 146 ? bSprites : (tx < 249 ? sSprites : (tx < 373 ? rSprites : tSprites));
                CreateTorchWithLight(worldRoot, new Vector3(tx, 3.3f, 0f), sp.GetValueOrDefault("Prop_Torch"), litMat);
            }
            foreach (float ux in new[] { 46f, 96f, 136f, 186f, 260f, 320f, 388f, 422f })
            {
                var sp = ux < 146 ? bSprites : (ux < 249 ? sSprites : (ux < 373 ? rSprites : tSprites));
                CreateBreakableUrn(worldRoot, new Vector3(ux, 2.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), litMat);
            }
        }

        private static void SpawnEnemies(Transform worldRoot, Dictionary<string, EquipmentItemSO> items, Material litMat, Material rimMat)
        {
            var ch3 = Chapter1AssetImporter.Chapter3ArtFolder;
            var ch2 = Chapter1AssetImporter.Chapter2ArtFolder;
            var ch1 = Chapter1AssetImporter.ArtFolder;

            var wraith = BuildEnemy(ch3, "Enemy_AbyssWraith", typeof(AbyssWraithAI), "Enemies/Enemy_AbyssWraith.png", items["EclipseElixir"], litMat, rimMat, new Color(0.8f, 0.35f, 1f, 0.45f));
            var templar = BuildEnemy(ch3, "Enemy_EclipseTemplar", typeof(ShieldSkeletonAI), "Enemies/Enemy_EclipseTemplar.png", items["HealthPotion"], litMat, rimMat, new Color(1f, 0.82f, 0.45f, 0.45f));
            var assn = BuildEnemy(ch2, "Enemy_ShadowAssassin", typeof(AssassinCultistAI), "Enemies/Enemy_ShadowAssassin.png", items["ManaPotion"], litMat, rimMat, new Color(0.85f, 0.25f, 0.95f, 0.4f));
            var alch = BuildEnemy(ch2, "Enemy_PlagueAlchemist", typeof(PlagueAlchemistAI), "Enemies/Enemy_PlagueAlchemist.png", items["HealthPotion"], litMat, rimMat, new Color(0.35f, 1f, 0.45f, 0.4f));
            var zealot = BuildEnemy(ch1, "Enemy_InquisitorZealot", typeof(InquisitorZealotAI), "Enemies/Enemy_InquisitorZealot.png", items["ManaPotion"], litMat, rimMat, new Color(1f, 0.72f, 0.3f, 0.4f));

            // Ground enemies strictly on solid ground
            foreach (float x in new[] { 44f, 96f, 138f, 258f, 318f, 390f })
                Object.Instantiate(templar, new Vector3(x, 2.2f, 0f), Quaternion.identity);
            foreach (float x in new[] { 76f, 126f, 210f, 302f, 380f, 422f })
                Object.Instantiate(assn, new Vector3(x, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(alch, new Vector3(175f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(zealot, new Vector3(186f, 21.2f, 0f), Quaternion.identity);
            Object.Instantiate(zealot, new Vector3(226f, 21.2f, 0f), Quaternion.identity);

            // Hovering Abyss Wraiths
            foreach (Vector3 pos in new[] { new Vector3(60f, 6.0f, 0f), new Vector3(110f, 6.2f, 0f), new Vector3(210f, 23.0f, 0f), new Vector3(282f, 6.5f, 0f), new Vector3(406f, 6.8f, 0f) })
                Object.Instantiate(wraith, pos, Quaternion.identity);

            // Mid-Chapter Elite Arena (328..360)
            var eEntGo = new GameObject("Ch3EliteEntWall");
            eEntGo.transform.SetParent(worldRoot, false); eEntGo.layer = LayerMask.NameToLayer("Ground");
            eEntGo.transform.position = new Vector3(328f, 7f, 0f);
            var eEntCol = eEntGo.AddComponent<BoxCollider2D>(); eEntCol.size = new Vector2(1f, 14f); eEntCol.enabled = false;

            var eExtGo = new GameObject("Ch3EliteExitWall");
            eExtGo.transform.SetParent(worldRoot, false); eExtGo.layer = LayerMask.NameToLayer("Ground");
            eExtGo.transform.position = new Vector3(360f, 7f, 0f);
            var eExtCol = eExtGo.AddComponent<BoxCollider2D>(); eExtCol.size = new Vector2(1f, 14f); eExtCol.enabled = false;

            var elite = BuildElite(ch3, "Bosses/Elite_EclipseTribunal.png", true, items["AbyssalStaff"], eEntCol, eExtCol, litMat, rimMat);
            Object.Instantiate(elite, new Vector3(346f, 2.2f, 0f), Quaternion.identity);

            // Final Trilogy Boss + Gate
            var boss = BuildBoss(ch3, items["EclipseGreatsword"], litMat, rimMat);
            boss.transform.position = new Vector3(468f, 2.2f, 0f);

            var lockGo = new GameObject("Ch3BossLockWall");
            lockGo.transform.SetParent(worldRoot, false); lockGo.layer = LayerMask.NameToLayer("Ground");
            lockGo.transform.position = new Vector3(435.5f, 7f, 0f);
            var lwCol = lockGo.AddComponent<BoxCollider2D>(); lwCol.size = new Vector2(1f, 14f); lwCol.enabled = false;

            var gateGo = new GameObject("Ch3BossGate");
            gateGo.transform.SetParent(worldRoot, false); gateGo.transform.position = new Vector3(440f, 5f, 0f);
            var gCol = gateGo.AddComponent<BoxCollider2D>(); gCol.isTrigger = true; gCol.size = new Vector2(2f, 12f);
            var gate = gateGo.AddComponent<BossArenaGate>();
            gate.boss = boss.GetComponent<EnemyBase>();
            gate.leftLockWall = lwCol;
            gate.arenaCameraCenter = new Vector2(464f, 6.0f);

            Object.DestroyImmediate(wraith); Object.DestroyImmediate(templar); Object.DestroyImmediate(assn);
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
            ai.ApplyDifficultyScaling(1.85f, 1.60f);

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
            ai.ApplyDifficultyScaling(1.85f, 1.60f);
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
            ai.ApplyDifficultyScaling(1.85f, 1.60f);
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

        private static void CreateChest(Transform parent, string name, Vector3 pos, Sprite sprite, EquipmentItemSO reward, bool isBelfry, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.2f, 1.2f); col.offset = new Vector2(0f, 0.6f);
            var chest = go.AddComponent<LootChestInteractable>(); chest.persistentId = name; chest.rewardItem = reward; chest.isHiddenBelfryChest = isBelfry;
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
                new SfxEntry { id = SfxId.ChestOpen, clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_ChestOpen.wav") }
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
        }
    }
}
