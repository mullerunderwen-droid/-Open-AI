using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace GothicRunner.EditorTools
{
    public static class Chapter1AssetImporter
    {
        public const string ArtFolder = "Assets/Art/Chapter1";
        public const string Chapter2ArtFolder = "Assets/Art/Chapter2";
        public const string Chapter3ArtFolder = "Assets/Art/Chapter3";
        public const float Ppu = 48f;

        public static void ImportAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureSingle("Backgrounds/BG_Far.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 2048, 32f);
            ConfigureSingle("Backgrounds/BG_Mid.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 2048, 32f);
            ConfigureSingle("Backgrounds/BG_Near.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 2048, 32f);

            ConfigureGrid("Characters/Player_Sheet.png", 96, 96, 6, 10,
                new[] { 4, 6, 2, 2, 3, 4, 4, 4, 4, 2 },
                new[] { "Idle", "Run", "Jump", "Fall", "Dash", "Attack1", "Attack2", "Attack3", "HeavyAttack", "Hit" },
                new Vector2(0.5f, 4f / 96f));

            string[] enemies =
            {
                "Enemies/Enemy_GhoulButcher.png",
                "Enemies/Enemy_CultistCrossbow.png",
                "Enemies/Enemy_GargoyleBat.png",
                "Enemies/Enemy_SkeletonShield.png",
                "Enemies/Enemy_PlagueHound.png",
                "Enemies/Enemy_InquisitorZealot.png"
            };
            foreach (var e in enemies)
            {
                ConfigureGrid(e, 96, 96, 4, 5,
                    new[] { 4, 4, 4, 2, 4 },
                    new[] { "Idle", "Move", "Attack", "Hit", "Death" },
                    new Vector2(0.5f, 4f / 96f));
            }

            ConfigureGrid("Bosses/Elite_Gravekeeper.png", 128, 128, 4, 6,
                new[] { 4, 4, 4, 4, 2, 4 },
                new[] { "Idle", "Move", "AttackA", "AttackB", "Hit", "Death" },
                new Vector2(0.5f, 4f / 128f));

            ConfigureGrid("Bosses/Boss_ExecutionerKnight.png", 192, 192, 4, 6,
                new[] { 4, 4, 4, 4, 2, 4 },
                new[] { "Idle", "Move", "AttackA", "AttackB", "Hit", "Death" },
                new Vector2(0.5f, 4f / 192f));

            ConfigureGrid("NPCs/NPC_Sheet.png", 96, 96, 4, 4,
                new[] { 4, 4, 4, 4 },
                new[] { "Guide", "Blacksmith", "Scholar", "Priestess" },
                new Vector2(0.5f, 4f / 96f));

            ConfigureGrid("FX/Projectiles.png", 32, 32, 4, 1,
                new[] { 4 }, new[] { "Proj" }, new Vector2(0.5f, 0.5f));

            ConfigureGrid("FX/WeaponVFX_Sheet.png", 64, 64, 4, 7,
                new[] { 4, 4, 4, 4, 4, 4, 4 },
                new[] { "SwordSlash", "KatanaSlash", "ArcaneCast", "ParryCross", "AxeCleave", "DaggerCross", "CrossbowBolt" },
                new Vector2(0.5f, 0.5f));

            ConfigureGrid("FX/HeroWeapons_Sheet.png", 32, 64, 10, 1,
                new[] { 10 },
                new[] { "HeroWep" },
                new Vector2(0.5f, 12f / 64f));

            ConfigureGrid("FX/Particles_Sheet.png", 32, 32, 4, 2,
                new[] { 4, 4 },
                new[] { "SparkA", "SparkB" },
                new Vector2(0.5f, 0.5f));

            foreach (var zone in new[] { "Courtyard", "Belltower", "Catacomb", "Cathedral" })
                ConfigureTileset($"Tiles/Tileset_{zone}.png");

            ImportChapterFolder(
                Chapter2ArtFolder,
                new[] { "Enemies/Enemy_PlagueAlchemist.png", "Enemies/Enemy_ShadowAssassin.png", "Enemies/Enemy_IronMaidenAutomaton.png" },
                "Bosses/Elite_BloodInquisitor.png",
                "Bosses/Boss_CrimsonArchbishop.png",
                new[] { "Sewers", "Foundry", "BloodPrison", "PlagueSanctum" });

            ImportChapterFolder(
                Chapter3ArtFolder,
                new[] { "Enemies/Enemy_AbyssWraith.png", "Enemies/Enemy_EclipseTemplar.png", "Enemies/Enemy_VoidSeraph.png" },
                "Bosses/Elite_EclipseTribunal.png",
                "Bosses/Boss_EclipseArchon.png",
                new[] { "AstralBridge", "VoidSpire", "AbyssRift", "EclipseThrone" });

            AssetDatabase.Refresh();
        }

        public static void ImportChapterFolder(string artFolder, string[] enemyPaths, string elitePath, string bossPath, string[] tileZones)
        {
            ConfigureSingleFrom(artFolder, "Backgrounds/BG_Far.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 1024, 32f, TextureImporterCompression.CompressedHQ);
            ConfigureSingleFrom(artFolder, "Backgrounds/BG_Mid.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 1024, 32f, TextureImporterCompression.CompressedHQ);
            ConfigureSingleFrom(artFolder, "Backgrounds/BG_Near.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 1024, 32f, TextureImporterCompression.CompressedHQ);
            ConfigureSingleFrom(artFolder, "Backgrounds/BG_Far_Cistern.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 1024, 32f, TextureImporterCompression.CompressedHQ);
            ConfigureSingleFrom(artFolder, "Backgrounds/BG_Mid_Foundry.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 1024, 32f, TextureImporterCompression.CompressedHQ);
            ConfigureSingleFrom(artFolder, "Backgrounds/BG_Far_Eclipse.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 1024, 32f, TextureImporterCompression.CompressedHQ);
            ConfigureSingleFrom(artFolder, "Backgrounds/BG_Mid_Astral.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 1024, 32f, TextureImporterCompression.CompressedHQ);

            foreach (var e in enemyPaths)
            {
                ConfigureGridFrom(artFolder, e, 96, 96, 4, 5,
                    new[] { 4, 4, 4, 2, 4 },
                    new[] { "Idle", "Move", "Attack", "Hit", "Death" },
                    new Vector2(0.5f, 4f / 96f));
            }

            ConfigureGridFrom(artFolder, elitePath, 128, 128, 4, 6,
                new[] { 4, 4, 4, 4, 2, 4 },
                new[] { "Idle", "Move", "AttackA", "AttackB", "Hit", "Death" },
                new Vector2(0.5f, 4f / 128f));

            ConfigureGridFrom(artFolder, bossPath, 192, 192, 4, 6,
                new[] { 4, 4, 4, 4, 2, 4 },
                new[] { "Idle", "Move", "AttackA", "AttackB", "Hit", "Death" },
                new Vector2(0.5f, 4f / 192f));

            foreach (var zone in tileZones)
                ConfigureTilesetFrom(artFolder, $"Tiles/Tileset_{zone}.png");
        }

        private static void ConfigureSingle(string relPath, FilterMode filter, TextureWrapMode wrap, int maxSize, float ppu)
            => ConfigureSingleFrom(ArtFolder, relPath, filter, wrap, maxSize, ppu, TextureImporterCompression.Uncompressed);

        private static void ConfigureSingleFrom(string artFolder, string relPath, FilterMode filter, TextureWrapMode wrap, int maxSize, float ppu, TextureImporterCompression compression)
        {
            string path = $"{artFolder}/{relPath}";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = filter;
            imp.wrapMode = wrap;
            imp.textureCompression = compression;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = maxSize;
            imp.SaveAndReimport();
        }

        private static void ConfigureTileset(string relPath) => ConfigureTilesetFrom(ArtFolder, relPath);

        private static void ConfigureTilesetFrom(string artFolder, string relPath)
        {
            string path = $"{artFolder}/{relPath}";
            var imp = PrepMultipleImporter(path);
            if (imp == null) return;

            string[,] names =
            {
                { "Ground_Left", "Ground_Mid", "Ground_Right", "Wall_Stone" },
                { "Platform_Wood", "Platform_Stone", "Prop_Torch", "Prop_Spike" },
                { "Prop_Pillar", "Prop_Chest", "Prop_Shrine", "Prop_Banner" },
                { "Brick_A", "Brick_B", "Brick_C", "Brick_D" }
            };
            int texH = 192;
            var rects = new List<SpriteRect>();
            for (int r = 0; r < 4; r++)
            {
                int y = texH - (r + 1) * 48;
                for (int c = 0; c < 4; c++)
                {
                    Vector2 piv = (r == 2) ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
                    rects.Add(MakeRect(names[r, c], new Rect(c * 48, y, 48, 48), piv));
                }
            }
            ApplySpriteRects(imp, rects);
        }

        private static void ConfigureGrid(string relPath, int cellW, int cellH, int cols, int rows, int[] countsPerRow, string[] rowNames, Vector2 pivot)
            => ConfigureGridFrom(ArtFolder, relPath, cellW, cellH, cols, rows, countsPerRow, rowNames, pivot);

        private static void ConfigureGridFrom(string artFolder, string relPath, int cellW, int cellH, int cols, int rows, int[] countsPerRow, string[] rowNames, Vector2 pivot)
        {
            string path = $"{artFolder}/{relPath}";
            var imp = PrepMultipleImporter(path);
            if (imp == null) return;

            int texH = rows * cellH;
            var rects = new List<SpriteRect>();
            for (int r = 0; r < rows; r++)
            {
                int count = r < countsPerRow.Length ? countsPerRow[r] : cols;
                int y = texH - (r + 1) * cellH;
                string prefix = r < rowNames.Length ? rowNames[r] : $"Row{r}";
                for (int c = 0; c < count; c++)
                    rects.Add(MakeRect($"{prefix}_{c}", new Rect(c * cellW, y, cellW, cellH), pivot));
            }
            ApplySpriteRects(imp, rects);
        }

        private static TextureImporter PrepMultipleImporter(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = Ppu;
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
            return AssetImporter.GetAtPath(path) as TextureImporter;
        }

        private static SpriteRect MakeRect(string name, Rect rect, Vector2 pivot)
        {
            return new SpriteRect
            {
                name = name,
                spriteID = GUID.Generate(),
                rect = rect,
                alignment = SpriteAlignment.Custom,
                pivot = pivot
            };
        }

        private static void ApplySpriteRects(TextureImporter imp, List<SpriteRect> rects)
        {
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dp = factory.GetSpriteEditorDataProviderFromObject(imp);
            dp.InitSpriteEditorDataProvider();
            dp.SetSpriteRects(rects.ToArray());

            var nameProvider = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameProvider != null)
            {
                var pairs = rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList();
                nameProvider.SetNameFileIdPairs(pairs);
            }

            dp.Apply();
            imp.SaveAndReimport();
        }

        public static Dictionary<string, Sprite> LoadSpritesByName(string relPath) => LoadSpritesByNameFrom(ArtFolder, relPath);

        public static Dictionary<string, Sprite> LoadSpritesByNameFrom(string artFolder, string relPath)
        {
            string path = $"{artFolder}/{relPath}";
            var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>();
            var dict = new Dictionary<string, Sprite>();
            foreach (var s in all) dict[s.name] = s;
            return dict;
        }

        public static Sprite[] LoadRow(string relPath, string prefix, int count) => LoadRowFrom(ArtFolder, relPath, prefix, count);

        public static Sprite[] LoadRowFrom(string artFolder, string relPath, string prefix, int count)
        {
            var map = LoadSpritesByNameFrom(artFolder, relPath);
            var arr = new Sprite[count];
            for (int i = 0; i < count; i++) map.TryGetValue($"{prefix}_{i}", out arr[i]);
            return arr;
        }

        public static Dictionary<string, UnityEngine.Tilemaps.Tile> CreateZoneTilesFrom(string artFolder, string tilesDir, string zoneName)
        {
            if (!System.IO.Directory.Exists(tilesDir)) System.IO.Directory.CreateDirectory(tilesDir);
            var sprites = LoadSpritesByNameFrom(artFolder, $"Tiles/Tileset_{zoneName}.png");
            var result = new Dictionary<string, UnityEngine.Tilemaps.Tile>();
            foreach (var kv in sprites)
            {
                string assetPath = $"{tilesDir}/{zoneName}_{kv.Key}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.Tile>(assetPath);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
                    AssetDatabase.CreateAsset(tile, assetPath);
                }
                tile.sprite = kv.Value;
                tile.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
                EditorUtility.SetDirty(tile);
                result[kv.Key] = tile;
            }
            return result;
        }

        public static void WireDrawnVfx(GothicRunner.Combat.CombatVfxSpawner vfx)
        {
            if (vfx == null) return;
            vfx.swordSlashFrames = LoadRow("FX/WeaponVFX_Sheet.png", "SwordSlash", 4);
            vfx.katanaSlashFrames = LoadRow("FX/WeaponVFX_Sheet.png", "KatanaSlash", 4);
            vfx.arcaneCastFrames = LoadRow("FX/WeaponVFX_Sheet.png", "ArcaneCast", 4);
            vfx.parryCrossFrames = LoadRow("FX/WeaponVFX_Sheet.png", "ParryCross", 4);
            vfx.axeCleaveFrames = LoadRow("FX/WeaponVFX_Sheet.png", "AxeCleave", 4);
            vfx.daggerCrossFrames = LoadRow("FX/WeaponVFX_Sheet.png", "DaggerCross", 4);
            vfx.crossbowBoltFrames = LoadRow("FX/WeaponVFX_Sheet.png", "CrossbowBolt", 4);
            var spA = LoadRow("FX/Particles_Sheet.png", "SparkA", 4);
            var spB = LoadRow("FX/Particles_Sheet.png", "SparkB", 4);
            var all = new Sprite[8];
            for (int i = 0; i < 4; i++)
            {
                all[i] = spA != null && i < spA.Length ? spA[i] : null;
                all[i + 4] = spB != null && i < spB.Length ? spB[i] : null;
            }
            vfx.particleSprites = all;
        }

        public static void WireHeroWeaponVisual(GothicRunner.Player.PlayerEquippedWeaponVisual vis)
        {
            if (vis == null) return;
            var sprites = LoadRow("FX/HeroWeapons_Sheet.png", "HeroWep", 10);
            string[] ids =
            {
                "Item_Longsword",
                "Item_Katana",
                "Item_CrimsonKatana",
                "Item_Dagger",
                "Item_BattleAxe",
                "Item_PlagueCleaver",
                "Item_EclipseGreatsword",
                "Item_MagicStaff",
                "Item_AbyssalStaff",
                "Item_Crossbow"
            };
            vis.weaponVisuals = new List<GothicRunner.Player.WeaponVisualEntry>();
            for (int i = 0; i < ids.Length; i++)
            {
                Sprite sp = (sprites != null && i < sprites.Length) ? sprites[i] : null;
                vis.weaponVisuals.Add(new GothicRunner.Player.WeaponVisualEntry
                {
                    itemId = ids[i],
                    sprite = sp
                });
            }
        }
    }
}
