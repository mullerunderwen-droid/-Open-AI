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
        public const float Ppu = 48f;

        public static void ImportAll()
        {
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

            foreach (var zone in new[] { "Courtyard", "Belltower", "Catacomb", "Cathedral" })
                ConfigureTileset($"Tiles/Tileset_{zone}.png");

            AssetDatabase.Refresh();
        }

        private static void ConfigureSingle(string relPath, FilterMode filter, TextureWrapMode wrap, int maxSize, float ppu)
        {
            string path = $"{ArtFolder}/{relPath}";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = filter;
            imp.wrapMode = wrap;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = maxSize;
            imp.SaveAndReimport();
        }

        private static void ConfigureTileset(string relPath)
        {
            string path = $"{ArtFolder}/{relPath}";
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
        {
            string path = $"{ArtFolder}/{relPath}";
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

        public static Dictionary<string, Sprite> LoadSpritesByName(string relPath)
        {
            string path = $"{ArtFolder}/{relPath}";
            var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>();
            var dict = new Dictionary<string, Sprite>();
            foreach (var s in all) dict[s.name] = s;
            return dict;
        }

        public static Sprite[] LoadRow(string relPath, string prefix, int count)
        {
            var map = LoadSpritesByName(relPath);
            var arr = new Sprite[count];
            for (int i = 0; i < count; i++) map.TryGetValue($"{prefix}_{i}", out arr[i]);
            return arr;
        }
    }
}
