using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace GothicRunner.EditorTools
{
    public static class OpusAssetImporter
    {
        public const string ArtFolder = "Assets/Art/OpusAssets";
        public const float Ppu = 32f;

        public static void ImportAll()
        {
            ConfigureSingle("BG_Far.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 2048);
            ConfigureSingle("BG_Mid.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 2048);
            ConfigureSingle("BG_Near.png", FilterMode.Bilinear, TextureWrapMode.Repeat, 2048);
            ConfigureSingle("Projectile.png", FilterMode.Point, TextureWrapMode.Clamp, 512);

            ConfigureGrid("Player_Sheet.png", 64, 64, 6, 10,
                new[] { 4, 6, 2, 2, 3, 4, 4, 4, 4, 2 },
                new[] { "Idle", "Run", "Jump", "Fall", "Dash", "Attack1", "Attack2", "Attack3", "HeavyAttack", "Hit" },
                new Vector2(0.5f, 2f / 64f));

            ConfigureGrid("Enemy_Melee.png", 64, 64, 4, 5,
                new[] { 4, 4, 4, 2, 4 },
                new[] { "Idle", "Move", "Attack", "Hit", "Death" },
                new Vector2(0.5f, 2f / 64f));

            ConfigureGrid("Enemy_Ranged.png", 64, 64, 4, 4,
                new[] { 4, 4, 2, 4 },
                new[] { "Idle", "Shoot", "Hit", "Death" },
                new Vector2(0.5f, 2f / 64f));

            ConfigureGrid("Boss_Elite.png", 128, 128, 4, 6,
                new[] { 4, 4, 4, 4, 2, 4 },
                new[] { "Idle", "Move", "AttackA", "AttackB", "Hit", "Death" },
                new Vector2(0.5f, 2f / 128f));

            ConfigureTileset("Level_Tileset.png");
            ConfigureIcons("Icons_Sheet.png");
            ConfigureUiFrames("UI_Frames.png");

            AssetDatabase.Refresh();
        }

        private static void ConfigureSingle(string fileName, FilterMode filter, TextureWrapMode wrap, int maxSize)
        {
            string path = $"{ArtFolder}/{fileName}";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = Ppu;
            imp.filterMode = filter;
            imp.wrapMode = wrap;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = maxSize;

            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            imp.SetTextureSettings(settings);

            imp.SaveAndReimport();
        }

        private static void ConfigureGrid(string fileName, int cellW, int cellH, int cols, int rows, int[] countsPerRow, string[] rowNames, Vector2 pivot)
        {
            string path = $"{ArtFolder}/{fileName}";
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
                {
                    rects.Add(MakeRect($"{prefix}_{c}", new Rect(c * cellW, y, cellW, cellH), pivot));
                }
            }
            ApplySpriteRects(imp, rects);
        }

        private static void ConfigureTileset(string fileName)
        {
            string path = $"{ArtFolder}/{fileName}";
            var imp = PrepMultipleImporter(path);
            if (imp == null) return;

            string[,] names =
            {
                { "Ground_Left", "Ground_Mid", "Ground_Right", "Wall_Stone" },
                { "Platform_Wood", "Platform_Stone", "Prop_Torch", "Prop_Chain" },
                { "Prop_Pillar", "Prop_Chest", "Prop_NPC", "Unused_Tile" }
            };
            int texH = 96;
            var rects = new List<SpriteRect>();
            for (int r = 0; r < 3; r++)
            {
                int y = texH - (r + 1) * 32;
                int maxCol = (r == 2) ? 3 : 4;
                for (int c = 0; c < maxCol; c++)
                {
                    Vector2 piv = (r == 2) ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
                    rects.Add(MakeRect(names[r, c], new Rect(c * 32, y, 32, 32), piv));
                }
            }
            ApplySpriteRects(imp, rects);
        }

        private static void ConfigureIcons(string fileName)
        {
            string path = $"{ArtFolder}/{fileName}";
            var imp = PrepMultipleImporter(path);
            if (imp == null) return;

            string[] names =
            {
                "Icon_Longsword", "Icon_Katana", "Icon_MagicStaff", "Icon_BattleAxe",
                "Icon_Dagger", "Icon_Crossbow", "Icon_IronHelmet", "Icon_ChestArmor",
                "Icon_RubyRing", "Icon_EmeraldAmulet", "Icon_HealthPotion", "Icon_ManaPotion"
            };
            int texH = 96;
            var rects = new List<SpriteRect>();
            for (int r = 0; r < 3; r++)
            {
                int y = texH - (r + 1) * 32;
                for (int c = 0; c < 4; c++)
                {
                    int idx = r * 4 + c;
                    rects.Add(MakeRect(names[idx], new Rect(c * 32, y, 32, 32), new Vector2(0.5f, 0.5f)));
                }
            }
            ApplySpriteRects(imp, rects);
        }

        private static void ConfigureUiFrames(string fileName)
        {
            string path = $"{ArtFolder}/{fileName}";
            var imp = PrepMultipleImporter(path);
            if (imp == null) return;

            var rects = new List<SpriteRect>
            {
                MakeRect("UI_CapLeft", new Rect(0, 96, 64, 32), new Vector2(0.5f, 0.5f)),
                MakeRect("UI_Mid", new Rect(0, 64, 64, 32), new Vector2(0.5f, 0.5f)),
                MakeRect("UI_CapRight", new Rect(0, 32, 64, 32), new Vector2(0.5f, 0.5f)),
                MakeRect("UI_BarFull", new Rect(0, 0, 160, 32), new Vector2(0.5f, 0.5f), new Vector4(24, 6, 24, 6))
            };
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

        private static SpriteRect MakeRect(string name, Rect rect, Vector2 pivot, Vector4 border = default)
        {
            return new SpriteRect
            {
                name = name,
                spriteID = GUID.Generate(),
                rect = rect,
                alignment = SpriteAlignment.Custom,
                pivot = pivot,
                border = border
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

        public static Dictionary<string, Sprite> LoadSpritesByName(string fileName)
        {
            string path = $"{ArtFolder}/{fileName}";
            var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>();
            var dict = new Dictionary<string, Sprite>();
            foreach (var s in all)
                dict[s.name] = s;
            return dict;
        }

        public static Sprite[] LoadRow(string fileName, string prefix, int count)
        {
            var map = LoadSpritesByName(fileName);
            var arr = new Sprite[count];
            for (int i = 0; i < count; i++)
                map.TryGetValue($"{prefix}_{i}", out arr[i]);
            return arr;
        }

        public static void ConfigureAudioImports()
        {
            string[] folders = { "Assets/Audio/BGM", "Assets/Audio/SFX" };
            foreach (var folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.GetFiles(folder, "*.wav", SearchOption.TopDirectoryOnly))
                {
                    string assetPath = file.Replace('\\', '/');
                    var imp = AssetImporter.GetAtPath(assetPath) as AudioImporter;
                    if (imp == null) continue;

                    imp.forceToMono = false;
                    imp.loadInBackground = false;
                    var settings = imp.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    settings.preloadAudioData = true;
                    imp.defaultSampleSettings = settings;

                    var so = new SerializedObject(imp);
                    var prop3D = so.FindProperty("3D") ?? so.FindProperty("m_3D");
                    if (prop3D != null)
                        prop3D.boolValue = false;
                    so.ApplyModifiedPropertiesWithoutUndo();

                    imp.SaveAndReimport();
                }
            }
        }
    }
}
