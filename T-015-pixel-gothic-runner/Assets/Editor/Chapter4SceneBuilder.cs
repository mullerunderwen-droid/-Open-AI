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
    /// Chapter 4: Frostbound Ossuary & Forked Catacomb (100% Claude Opus Assets).
    /// Genuine Dual-Branch Level Architecture (X=55..345):
    ///   - Upper Branch (Y=14..22): Frozen Sky-Viaduct, crumbling spans, aerial foes & Guarded Chest [FrostfangDagger]
    ///   - Lower Branch (Y=2..9): Sunken Crypt under the viaduct with pendulum/crusher/miasma gauntlet & Secret Vault
    ///   - Mid Connector Shaft (X=185): lets players cross between Upper & Lower paths!
    ///   - Boss: Ossuary Archlich Velgar (Opus Boss_Elite Frost Variant) -> drops [OssuaryRepeater] & opens Ch5 Portal.
    /// </summary>
    public static class Chapter4SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Chapter4Scene.unity";
        private const string OpusTilesDir = "Assets/ScriptableObjects/Tiles";

        public static void BuildChapter4Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var items = ItemDatabaseCreator.CreateAllItems();
            var opusTiles = LoadOrCreateOpusTiles();
            var opusSprites = OpusAssetImporter.LoadSpritesByName("Level_Tileset.png");

            Material litMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteLit.mat");
            Material rimMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ScriptableObjects/Settings/Mat_SpriteRim.mat");

            // 1. Camera + PostProcess + Frost-Sapphire Global Light
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 7.2f;
            cam.backgroundColor = new Color(0.03f, 0.06f, 0.12f, 1f);
            cam.transform.position = new Vector3(10f, 5.5f, -10f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var camCtrl = camGo.AddComponent<CameraController2D>();
            camCtrl.SetWorldBounds(new Vector2(8f, -1f), new Vector2(472f, 32f));

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = Urp2DSetupUtility.EnsurePostProcessProfile();

            var gLightGo = new GameObject("Global Light 2D");
            var gLight = gLightGo.AddComponent<Light2D>();
            gLight.lightType = Light2D.LightType.Global;
            gLight.color = new Color(0.62f, 0.84f, 1.0f, 1f);
            gLight.intensity = 0.72f;

            // 2. Opus 3-Layer Parallax Backgrounds (Frost-Moonlight Palette)
            var bgRoot = new GameObject("ParallaxBackgroundRoot");
            AddOpusParallax(bgRoot.transform, "BG_Far", camGo.transform, "BG_Far.png", 0.15f, 0.03f, "BackgroundFar", 0, new Color(0.56f, 0.78f, 1.00f, 1f), 7.5f);
            AddOpusParallax(bgRoot.transform, "BG_Mid", camGo.transform, "BG_Mid.png", 0.45f, 0.08f, "BackgroundMid", 0, new Color(0.52f, 0.74f, 0.96f, 0.94f), 7.0f);
            AddOpusParallax(bgRoot.transform, "BG_Near", camGo.transform, "BG_Near.png", 1.15f, 0.14f, "ParallaxNear", 0, new Color(0.75f, 0.92f, 1.00f, 0.50f), 6.2f);

            // 3. Opus Tilemap Grid (Frost Slate Tint)
            var gridGo = new GameObject("Grid");
            gridGo.AddComponent<Grid>();
            var decorTm = GothicTerrainDecorator.CreateDecorLayer(gridGo.transform, litMat, new Color(0.42f, 0.58f, 0.78f, 1f));
            var groundTm = CreateTilemapLayer(gridGo.transform, "GroundTilemap", "Ground", 0, litMat, new Color(0.68f, 0.86f, 1.0f, 1f));
            var platTm = CreateTilemapLayer(gridGo.transform, "PlatformTilemap", "OneWayPlatform", 1, litMat, new Color(0.74f, 0.90f, 1.0f, 1f));
            var collidersRoot = new GameObject("LevelColliders");
            var zeroFriction = new PhysicsMaterial2D("ZeroFrictionCh4") { friction = 0f, bounciness = 0f };
            var worldRoot = new GameObject("WorldPropsAndTriggers");

            // 4. Sculpt Dual-Branch Frost Ossuary (480 units)
            SculptWorld(decorTm, groundTm, platTm, collidersRoot.transform, worldRoot.transform, zeroFriction, opusTiles, opusSprites, items, litMat);

            // 5. Player (Opus Hero Rig + Unarmed Swap + Opus Weapon Icons)
            var playerGo = BuildPlayer(items, litMat, rimMat);
            playerGo.transform.position = new Vector3(6f, 2.2f, 0f);
            camCtrl.SetTarget(playerGo.transform);

            // 6. Enemies & Chapter 4 Frost Archlich Boss (100% Opus Sprites)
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
            FillRectWithBox(ground, colRoot, mat, t["Wall_Stone"], -2, 0, -1, 28);
            FillRectWithBox(ground, colRoot, mat, t["Wall_Stone"], 480, 0, 482, 28);

            // === ZONE 1: FROST ENTRY SANCTUARY & FORK CROSSROADS (0..58, ground top Y=2.0) ===
            FillGroundSurface(ground, colRoot, mat, t, 0, 62, 0, 1);
            CreateCheckpoint(worldRoot, "Ch4_Shrine_Entry", new Vector3(10f, 2.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), litMat);
            CreateNpc(worldRoot, "Ch4_NPC_Oracle", new Vector3(16f, 2.0f, 0f), sp.GetValueOrDefault("Prop_NPC"), "寒渊守墓先知", false, null, litMat);
            CreateNpc(worldRoot, "Ch4_NPC_Smith", new Vector3(24f, 2.0f, 0f), sp.GetValueOrDefault("Prop_NPC"), "永冻行商铁匠", false, items["EclipseElixir"], litMat, true, items["ManaPotion"]);
            CreateZoneTrigger(worldRoot, "Zone_Ch4_Entry", new Vector2(28f, 6f), new Vector2(56f, 14f), ZoneType.Camp, "第四章 · 寒渊永冻圣陵入口", BgmTrack.CampTitle);

            // Branch Crossroads Lore Trigger at X=54!
            StoryDialogueWiring.CreateLoreTrigger(worldRoot, "Ch4_Crossroads_Lore", new Vector2(53f, 5f), new Vector2(4f, 10f),
                "Ch4_Crossroads", StoryDialogueWiring.BuildCh4CrossroadsDialogue());

            // Climb Staircase to Upper Branch (X=52..68, strictly +2.0u steps from Y=2 -> 4 -> 6 -> 8 -> 10 -> 12 -> 14!)
            FillOneWay(plat, colRoot, t["Platform_Stone"], 50, 57, 3);  // top 4
            FillOneWay(plat, colRoot, t["Platform_Wood"], 55, 62, 5);   // top 6
            FillOneWay(plat, colRoot, t["Platform_Stone"], 50, 58, 7);  // top 8
            FillOneWay(plat, colRoot, t["Platform_Wood"], 55, 63, 9);   // top 10
            FillOneWay(plat, colRoot, t["Platform_Stone"], 51, 59, 11); // top 12
            FillOneWay(plat, colRoot, t["Platform_Wood"], 56, 65, 13);  // top 14 (enters Upper Viaduct!)

            // =========================================================================
            // === BRANCH A (UPPER ROUTE, Y=14..22, X=64..342): FROZEN SKY-VIADUCT ===
            // =========================================================================
            FillGroundSurface(ground, colRoot, mat, t, 64, 96, 13, 14); // top 15
            CreateWallDartTrap(worldRoot, new Vector3(95.5f, 16.2f, 0f), Vector2.left, 2.2f, 0.2f, 24f, sp.GetValueOrDefault("Prop_Pillar"), projSprite, litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(99f, 15.2f, 0f), 3.0f, sp.GetValueOrDefault("Platform_Stone"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(103f, 15.8f, 0f), 3.0f, sp.GetValueOrDefault("Platform_Stone"), litMat);
            FillGroundSurface(ground, colRoot, mat, t, 106, 138, 14, 15); // top 16
            CreatePendulumBlade(worldRoot, new Vector3(122f, 21.6f, 0f), 32, 0f, sp.GetValueOrDefault("Prop_Chain"), litMat);
            CreateMovingPlatform(worldRoot, "Ch4_IceFerry", new Vector3(141f, 16.2f, 0f), new Vector3(149f, 17.5f, 0f), 3.2f, sp.GetValueOrDefault("Platform_Wood"), litMat);
            FillGroundSurface(ground, colRoot, mat, t, 152, 180, 15, 16); // top 17
            CreateFlameGeyser(worldRoot, new Vector3(166f, 17.0f, 0f), 26, 0.3f, sp.GetValueOrDefault("Prop_Torch"), new Color(0.45f, 0.90f, 1f, 0.92f), litMat);
            // Connector Shaft gap at X=181..189 (wooden platforms let you drop/climb between Upper & Lower!)
            FillOneWay(plat, colRoot, t["Platform_Wood"], 182, 188, 15); // top 16
            FillOneWay(plat, colRoot, t["Platform_Wood"], 182, 188, 13); // top 14
            FillOneWay(plat, colRoot, t["Platform_Wood"], 182, 188, 11); // top 12
            FillOneWay(plat, colRoot, t["Platform_Wood"], 182, 188, 9);  // top 10
            FillOneWay(plat, colRoot, t["Platform_Wood"], 182, 188, 7);  // top 8
            FillOneWay(plat, colRoot, t["Platform_Wood"], 182, 188, 5);  // top 6
            FillOneWay(plat, colRoot, t["Platform_Wood"], 182, 188, 3);  // top 4
            // Upper Viaduct East + Guarded Relic Trial Deck (X=190..312)
            FillGroundSurface(ground, colRoot, mat, t, 190, 232, 15, 16); // top 17
            CreateCrusherPillar(worldRoot, new Vector3(206f, 21.4f, 0f), 3.3f, 32, 0.2f, sp.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(220f, 21.4f, 0f), 3.3f, 32, 0.9f, sp.GetValueOrDefault("Wall_Stone"), litMat);
            CreateCrumblingPlatform(worldRoot, new Vector3(235f, 17.2f, 0f), 3.2f, sp.GetValueOrDefault("Platform_Stone"), litMat);
            // High-Road Relic Trial Arena (X=240..308, top 18): Guarded Legendary Chest [FrostfangDagger]!
            FillGroundSurface(ground, colRoot, mat, t, 240, 308, 16, 17); // top 18
            CreateChest(worldRoot, "Ch4_Chest_UpperFrostfang", new Vector3(296f, 18.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), items["FrostfangDagger"], true, litMat, requireGuardians: true, guardRadius: 22f);
            // Controlled Descent from Upper Branch to Convergence Plaza (X=310..344, <=2.0u steps!)
            FillOneWay(plat, colRoot, t["Platform_Stone"], 310, 318, 15);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 316, 324, 13);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 322, 330, 11);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 328, 336, 9);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 334, 342, 7);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 338, 346, 5);
            CreateZoneTrigger(worldRoot, "Zone_Ch4_UpperBranch", new Vector2(195f, 19f), new Vector2(260f, 11f), ZoneType.BelltowerBranch, "上路分支 · 天穹冰桥与秘宝风廊", BgmTrack.Exploration);

            // =========================================================================
            // === BRANCH B (LOWER ROUTE, Y=2..10, X=63..345): SUNKEN FROST CRYPT ===
            // =========================================================================
            FillGroundSurface(ground, colRoot, mat, t, 63, 125, 0, 1); // top 2
            CreatePendulumBlade(worldRoot, new Vector3(84f, 7.6f, 0f), 32, 0.3f, sp.GetValueOrDefault("Prop_Chain"), litMat);
            CreateCrusherPillar(worldRoot, new Vector3(106f, 6.4f, 0f), 3.3f, 32, 0.5f, sp.GetValueOrDefault("Wall_Stone"), litMat);
            // Miasma Ice-Fissure Pit with stepping stones (X=126..164)
            FillGroundSurface(ground, colRoot, mat, t, 126, 164, 0, 0); // sunken floor Y=1
            CreateMiasmaZone(worldRoot, new Vector3(145f, 1.4f, 0f), 34f, 14f, new Color(0.28f, 0.72f, 0.96f, 0.44f));
            FillOneWay(plat, colRoot, t["Platform_Stone"], 129, 136, 3);
            FillOneWay(plat, colRoot, t["Platform_Wood"], 140, 148, 4);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 152, 160, 3);
            // Mid Crypt Hall & Secret Sub-Vault (X=165..258)
            FillGroundSurface(ground, colRoot, mat, t, 165, 258, 0, 1); // top 2
            CreateBloodAltar(worldRoot, "Ch4_Altar_LowerCrypt", new Vector3(174f, 2.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), "寒泉鲜血祭坛", litMat);
            // Lower Guarded Vault Chest at X=232 (rewards EclipseElixir + guards!)
            FillOneWay(plat, colRoot, t["Platform_Stone"], 212, 244, 5); // elevated crypt balcony top 6
            FillOneWay(plat, colRoot, t["Platform_Wood"], 204, 210, 3);  // step up top 4
            CreateChest(worldRoot, "Ch4_Chest_LowerVault", new Vector3(236f, 6.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), items["FrostArchStaff"], false, litMat, requireGuardians: true, guardRadius: 18f);
            // East Lower Gauntlet (X=259..345)
            FillGroundSurface(ground, colRoot, mat, t, 259, 345, 0, 1); // top 2
            CreateFlameGeyser(worldRoot, new Vector3(276f, 2.0f, 0f), 26, 0f, sp.GetValueOrDefault("Prop_Torch"), new Color(0.40f, 0.88f, 1f, 0.92f), litMat);
            CreatePendulumBlade(worldRoot, new Vector3(294f, 7.6f, 0f), 32, 0.6f, sp.GetValueOrDefault("Prop_Chain"), litMat);
            CreateWallDartTrap(worldRoot, new Vector3(322f, 3.2f, 0f), Vector2.left, 2.0f, 0.4f, 24f, sp.GetValueOrDefault("Prop_Pillar"), projSprite, litMat);
            CreateZoneTrigger(worldRoot, "Zone_Ch4_LowerBranch", new Vector2(198f, 5f), new Vector2(260f, 10f), ZoneType.Catacomb, "下路分支 · 沉渊寒泉与毒瘴地窖", BgmTrack.Exploration);

            // =========================================================================
            // === ZONE 4 & 5: CONVERGENCE ALTAR (346..395) & BOSS SANCTUM (396..480) ===
            // =========================================================================
            FillGroundSurface(ground, colRoot, mat, t, 346, 480, 2, 3); // elevated sanctum top Y=4.0
            FillOneWay(plat, colRoot, t["Platform_Stone"], 341, 346, 3); // step up from Lower Branch Y=2 -> Y=4!
            CreateCheckpoint(worldRoot, "Ch4_Shrine_Convergence", new Vector3(360f, 4.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), litMat);
            CreateBloodAltar(worldRoot, "Ch4_Altar_PreBoss", new Vector3(376f, 4.0f, 0f), sp.GetValueOrDefault("Prop_Pillar"), "霜骸血誓祭坛", litMat);
            CreateChest(worldRoot, "Ch4_Chest_PreBossSupply", new Vector3(388f, 4.0f, 0f), sp.GetValueOrDefault("Prop_Chest"), items["ManaPotion"], false, litMat);

            // Boss Arena high platforms for aerial evasion
            FillOneWay(plat, colRoot, t["Platform_Stone"], 426, 433, 6);
            FillOneWay(plat, colRoot, t["Platform_Stone"], 452, 459, 6);
            CreateZoneTrigger(worldRoot, "Zone_Ch4_BossArena", new Vector2(442f, 9f), new Vector2(68f, 18f), ZoneType.BossArena, "霜骸永冻圣殿 · 首领决战", BgmTrack.Boss);

            // Portal to Chapter 5!
            var portalGo = new GameObject("Ch4ToCh5Portal");
            portalGo.transform.SetParent(worldRoot, false);
            portalGo.transform.position = new Vector3(470f, 4.0f, 0f);
            var pSr = portalGo.AddComponent<SpriteRenderer>();
            pSr.sprite = sp.GetValueOrDefault("Prop_Pillar");
            pSr.sortingLayerName = "World"; pSr.sortingOrder = 5;
            if (litMat != null) pSr.sharedMaterial = litMat;
            var pCol = portalGo.AddComponent<BoxCollider2D>();
            pCol.isTrigger = true; pCol.size = new Vector2(1.8f, 2.6f); pCol.offset = new Vector2(0f, 1.2f);
            var pLightGo = new GameObject("PortalLight");
            pLightGo.transform.SetParent(portalGo.transform, false);
            pLightGo.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            var pLight = pLightGo.AddComponent<Light2D>();
            pLight.lightType = Light2D.LightType.Point;
            pLight.color = new Color(1f, 0.58f, 0.22f, 1f);
            pLight.pointLightOuterRadius = 6f;
            var portal = portalGo.AddComponent<ChapterTransitionPortal>();
            portal.targetSceneName = "Chapter5Scene";
            portal.portalTitle = "第五章：灰烬王庭与终焉高塔";

            // Torches & Urns along both Upper & Lower branches (grounded cleanly on stone deck!)
            foreach (Vector3 tp in new[] {
                new Vector3(12f, 2.6f, 0f), new Vector3(36f, 2.6f, 0f), new Vector3(54f, 2.6f, 0f),
                new Vector3(76f, 15.6f, 0f), new Vector3(118f, 16.6f, 0f), new Vector3(166f, 17.6f, 0f), new Vector3(212f, 17.6f, 0f), new Vector3(268f, 18.6f, 0f),
                new Vector3(88f, 2.6f, 0f), new Vector3(174f, 2.6f, 0f), new Vector3(228f, 2.6f, 0f), new Vector3(290f, 2.6f, 0f),
                new Vector3(360f, 4.6f, 0f), new Vector3(410f, 4.6f, 0f), new Vector3(440f, 4.6f, 0f), new Vector3(466f, 4.6f, 0f)
            })
                CreateTorchWithLight(worldRoot, tp, sp.GetValueOrDefault("Prop_Torch"), litMat, new Color(0.45f, 0.88f, 1.0f, 1f));

            foreach (Vector3 up in new[] { new Vector3(32f, 2.0f, 0f), new Vector3(112f, 16.0f, 0f), new Vector3(248f, 18.0f, 0f), new Vector3(196f, 2.0f, 0f), new Vector3(368f, 4.0f, 0f) })
                CreateBreakableUrn(worldRoot, up, sp.GetValueOrDefault("Prop_Chest"), litMat);

            // Opus Gothic Architectural Depth & Walkable Arches across Both Branches
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, t, 4, 48, 8, 2, 7, true);
            GothicTerrainDecorator.PaintColonnade(decor, t, 66, 94, 8, 2, 12, true);
            GothicTerrainDecorator.PaintColonnade(decor, t, 108, 136, 9, 2, 13, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, t, 242, 304, 8, 18, 23, true);
            GothicTerrainDecorator.PaintBackWall(decor, t, 166, 256, 2, 12, true);
            GothicTerrainDecorator.PaintWalkableColonnade(decor, plat, colRoot, t, 350, 394, 8, 4, 9, true);
            GothicTerrainDecorator.PaintBackWall(decor, t, 404, 476, 4, 15, true);
            GothicTerrainDecorator.PaintColonnade(decor, t, 404, 476, 8, 4, 15, true);
        }

        private static void SpawnEnemiesAndBoss(Transform worldRoot, Dictionary<string, EquipmentItemSO> items,
            Dictionary<string, Sprite> opusSprites, Material litMat, Material rimMat)
        {
            var frostMelee = BuildOpusEnemy("Enemy_FrostGhoul", typeof(MeleeGhoulAI), "Enemy_Melee.png", items["HealthPotion"], litMat, rimMat,
                new Color(0.68f, 0.90f, 1f, 1f), new Color(0.35f, 0.86f, 1f, 0.55f), 2.15f, 1.85f, "寒渊霜尸");
            var frostRanged = BuildOpusEnemy("Enemy_FrostCultist", typeof(RangedCultistAI), "Enemy_Ranged.png", items["ManaPotion"], litMat, rimMat,
                new Color(0.62f, 0.86f, 1f, 1f), new Color(0.45f, 0.88f, 1f, 0.55f), 2.10f, 1.80f, "永冻冰咒师");
            var frostKnight = BuildOpusEnemy("Enemy_FrostShield", typeof(ShieldSkeletonAI), "Enemy_Melee.png", items["HealthPotion"], litMat, rimMat,
                new Color(0.55f, 0.78f, 1f, 1f), new Color(0.55f, 0.92f, 1f, 0.65f), 2.25f, 1.88f, "霜骸重甲卫士");

            // Entry & Crossroads skirmish
            Object.Instantiate(frostMelee, new Vector3(40f, 2.2f, 0f), Quaternion.identity);

            // Upper Branch Guardians (Sky-Viaduct + Guarded FrostfangDagger Trial Arena!)
            Object.Instantiate(frostRanged, new Vector3(82f, 15.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostMelee, new Vector3(114f, 16.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostRanged, new Vector3(132f, 16.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostKnight, new Vector3(162f, 17.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostMelee, new Vector3(200f, 17.2f, 0f), Quaternion.identity);
            // Upper Trial Arena Guardians around X=296 Chest [FrostfangDagger]
            Object.Instantiate(frostKnight, new Vector3(282f, 18.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostRanged, new Vector3(290f, 18.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostMelee, new Vector3(301f, 18.2f, 0f), Quaternion.identity);

            // Lower Branch Guardians (Sunken Crypt + Guarded Vault Chest at X=236!)
            Object.Instantiate(frostMelee, new Vector3(76f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostKnight, new Vector3(114f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostRanged, new Vector3(192f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostKnight, new Vector3(226f, 6.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostRanged, new Vector3(241f, 6.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostMelee, new Vector3(284f, 2.2f, 0f), Quaternion.identity);
            Object.Instantiate(frostKnight, new Vector3(312f, 2.2f, 0f), Quaternion.identity);

            // Boss: Ossuary Archlich Velgar (Opus Boss_Elite.png Frost-Cyan!)
            var bossGo = new GameObject("Boss_OssuaryArchlich");
            bossGo.tag = "Enemy"; bossGo.layer = LayerMask.NameToLayer("Enemy");
            bossGo.transform.position = new Vector3(454f, 4.2f, 0f);
            bossGo.transform.localScale = new Vector3(1.18f, 1.18f, 1f);
            var sr = bossGo.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors"; sr.sortingOrder = 11;
            sr.color = new Color(0.64f, 0.92f, 1f, 1f);
            if (rimMat != null) sr.sharedMaterial = rimMat;
            var rb = bossGo.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.2f; rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var col = bossGo.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.45f, 2.45f); col.offset = new Vector2(0f, 1.22f);
            bossGo.AddComponent<SpriteSheetAnimator>();
            var rim = bossGo.AddComponent<SpriteRimAndFlash>();
            rim.SetRimMaterial(rimMat);
            rim.SetDefaultRimColor(new Color(0.45f, 0.92f, 1f, 0.72f));
            var ai = bossGo.AddComponent<OssuaryArchlichBossAI>();
            ai.guaranteedDrop = items["OssuaryRepeater"];
            ai.ApplyDifficultyScaling(1.0f, 1.42f);
            ai.idleFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Idle", 4);
            ai.moveFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Move", 4);
            ai.attackAFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "AttackA", 4);
            ai.attackBFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "AttackB", 4);
            ai.hitFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Hit", 2);
            ai.deathFrames = OpusAssetImporter.LoadRow("Boss_Elite.png", "Death", 4);
            ai.frostProjectileSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{OpusAssetImporter.ArtFolder}/Projectile.png");
            if (ai.idleFrames.Length > 0) sr.sprite = ai.idleFrames[0];

            // Boss Arena Gate + Lock Wall + Pre-Boss Opus Dialogue!
            var lwGo = new GameObject("Ch4BossLockWall");
            lwGo.transform.SetParent(worldRoot, false); lwGo.layer = LayerMask.NameToLayer("Ground");
            lwGo.transform.position = new Vector3(403f, 10f, 0f);
            var lwCol = lwGo.AddComponent<BoxCollider2D>(); lwCol.size = new Vector2(1f, 16f); lwCol.enabled = false;

            var gateGo = new GameObject("Ch4BossArenaGate");
            gateGo.transform.SetParent(worldRoot, false);
            gateGo.transform.position = new Vector3(406f, 8f, 0f);
            var gCol = gateGo.AddComponent<BoxCollider2D>(); gCol.isTrigger = true; gCol.size = new Vector2(2f, 14f);
            var gate = gateGo.AddComponent<BossArenaGate>();
            gate.boss = ai; gate.leftLockWall = lwCol; gate.arenaCameraCenter = new Vector2(442f, 8.2f);
            StoryDialogueWiring.WirePreBossDialogue(gate, "Ch4", ai.idleFrames.Length > 0 ? ai.idleFrames[0] : null, new Color(0.64f, 0.92f, 1f, 1f));

            Object.DestroyImmediate(frostMelee);
            Object.DestroyImmediate(frostRanged);
            Object.DestroyImmediate(frostKnight);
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
            col.sharedMaterial = new PhysicsMaterial2D("ZeroFrictionPlayerCh4") { friction = 0f, bounciness = 0f };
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
            pl.color = new Color(0.70f, 0.90f, 1f, 1f);
            pl.intensity = 1.0f; pl.pointLightOuterRadius = 7.0f;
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
            StoryDialogueWiring.AttachDialogueUi(canvasGo.transform, "Ch4");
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
            sr.color = new Color(0.62f, 0.92f, 1f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var lGo = new GameObject("TorchLight"); lGo.transform.SetParent(go.transform, false); lGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var l = lGo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point;
            l.color = lightColor; l.intensity = 1.35f; l.pointLightOuterRadius = 5.4f;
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
            sr.color = new Color(0.55f, 0.90f, 1f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.5f, 2.2f); col.offset = new Vector2(0f, 1.0f);
            var lGo = new GameObject("ShrineLight"); lGo.transform.SetParent(go.transform, false); lGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var l = lGo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.color = new Color(0.45f, 0.90f, 1f, 1f); l.intensity = 1.25f; l.pointLightOuterRadius = 4.6f;
            go.AddComponent<CheckpointShrine>();
        }

        private static void CreateBloodAltar(Transform parent, string name, Vector3 pos, Sprite sprite, string title, Material litMat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            sr.color = new Color(0.85f, 0.35f, 0.95f, 1f);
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
                sr.color = new Color(0.72f, 0.90f, 1f, 1f);
                if (litMat != null) sr.sharedMaterial = litMat;
            }
            var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(3.0f, 0.65f); col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
            var mp = go.AddComponent<MovingPlatform2D>(); mp.pointA = a; mp.pointB = b; mp.speed = speed;
        }

        private static void CreateCrumblingPlatform(Transform parent, Vector3 pos, float width, Sprite sprite, Material litMat)
        {
            var go = new GameObject("CrumblingIceLedge"); go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("OneWayPlatform"); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingLayerName = "World"; sr.sortingOrder = 3;
            sr.color = new Color(0.72f, 0.94f, 1f, 1f);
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
            sr.color = new Color(0.60f, 0.92f, 1f, 1f); blade.transform.localScale = new Vector3(1.65f, 1.65f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = blade.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = 0.65f;
            var p = pivot.AddComponent<PendulumBladeHazard2D>(); p.damage = dmg; p.phaseOffset = phase;
            blade.AddComponent<PendulumBladeRelay>().owner = p;
        }

        private static void CreateMiasmaZone(Transform parent, Vector3 pos, float width, float dps, Color tint)
        {
            var go = new GameObject("FrostMiasmaZone"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = GothicUiTheme.GetSolidWhiteSprite(); sr.color = tint; sr.sortingLayerName = "World"; sr.sortingOrder = 6;
            go.transform.localScale = new Vector3(width * 25f, 22f, 1f);
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(0.04f, 0.04f);
            var m = go.AddComponent<MiasmaHazardZone2D>(); m.tickDamage = Mathf.RoundToInt(dps);
        }

        private static void CreateWallDartTrap(Transform parent, Vector3 pos, Vector2 dir, float interval, float phase, float dmg, Sprite wallSprite, Sprite dartSprite, Material litMat)
        {
            var go = new GameObject("WallDartTrap"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = wallSprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            sr.color = new Color(0.65f, 0.88f, 1f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            var t = go.AddComponent<WallDartTrap2D>();
            t.fireDirection = dir; t.fireInterval = interval; t.phaseOffset = phase; t.dartDamage = dmg; t.projectileSprite = dartSprite;
            t.tintColor = new Color(0.55f, 0.94f, 1f, 1f);
        }

        private static void CreateCrusherPillar(Transform parent, Vector3 topPos, float dropDist, int dmg, float phase, Sprite blockSprite, Material litMat)
        {
            var go = new GameObject("CrusherPillar"); go.transform.SetParent(parent, false); go.transform.position = topPos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = blockSprite; sr.sortingLayerName = "Actors"; sr.sortingOrder = 5;
            sr.color = new Color(0.58f, 0.82f, 0.98f, 1f);
            if (litMat != null) sr.sharedMaterial = litMat;
            go.transform.localScale = new Vector3(1.5f, 2.2f, 1f);
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(0.85f, 0.9f);
            var c = go.AddComponent<CrusherPillarTrap2D>(); c.dropDistance = dropDist; c.damage = dmg; c.phaseOffset = phase;
        }

        private static void CreateFlameGeyser(Transform parent, Vector3 basePos, int dmg, float phase, Sprite baseSprite, Color flameTint, Material litMat)
        {
            var go = new GameObject("FrostGeyser"); go.transform.SetParent(parent, false); go.transform.position = basePos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = baseSprite; sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.0f, 3.1f); col.offset = new Vector2(0f, 1.55f);
            var g = go.AddComponent<FlameGeyserTrap2D>(); g.damage = dmg; g.phaseOffset = phase; g.eruptColor = flameTint;
        }

        private static void CreateBreakableUrn(Transform parent, Vector3 pos, Sprite sprite, Material litMat)
        {
            var go = new GameObject("BreakableUrn"); go.transform.SetParent(parent, false); go.layer = LayerMask.NameToLayer("Enemy"); go.transform.position = pos;
            go.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.color = new Color(0.64f, 0.88f, 1f, 1f);
            sr.sortingLayerName = "World"; sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;
            var col = go.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.0f, 1.0f); col.offset = new Vector2(0f, 0.5f);
            go.AddComponent<BreakableLootProp>();
        }
    }
}
