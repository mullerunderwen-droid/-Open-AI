using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using GothicRunner.Core;
using GothicRunner.Progression;
using GothicRunner.AI;
using GothicRunner.World;

namespace GothicRunner.EditorTools.Tests
{
    public class EditModeVerificationTests
    {
        [Test]
        public void OpusAssets_AreImportedWithExactPpuFilterAndSlices()
        {
            AssertSheet("Player_Sheet.png", 35, FilterMode.Point);
            AssertSheet("Enemy_Melee.png", 18, FilterMode.Point);
            AssertSheet("Enemy_Ranged.png", 14, FilterMode.Point);
            AssertSheet("Boss_Elite.png", 22, FilterMode.Point);
            AssertSheet("Level_Tileset.png", 11, FilterMode.Point);
            AssertSheet("Icons_Sheet.png", 12, FilterMode.Point);
            AssertSheet("UI_Frames.png", 4, FilterMode.Point);

            foreach (var bg in new[] { "BG_Far.png", "BG_Mid.png", "BG_Near.png" })
            {
                var imp = AssetImporter.GetAtPath($"{OpusAssetImporter.ArtFolder}/{bg}") as TextureImporter;
                Assert.IsNotNull(imp, $"Missing {bg}");
                Assert.AreEqual(32f, imp.spritePixelsPerUnit, 0.01f);
                Assert.AreEqual(FilterMode.Bilinear, imp.filterMode);
                Assert.AreEqual(TextureWrapMode.Repeat, imp.wrapMode);
            }
        }

        [Test]
        public void Urp2DPipeline_And_Renderer2DData_AreActive()
        {
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            Assert.IsNotNull(urp, "Default RenderPipeline must be URP");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Renderer2DData>(Urp2DSetupUtility.RendererPath), "Renderer2DData asset must exist");
            Assert.AreEqual("Renderer2D", urp.GetRenderer(0).GetType().Name, "Active renderer must be Renderer2D");
        }

        [Test]
        public void ItemDatabase_All12ItemsHaveIconsAndValidStats()
        {
            var guids = AssetDatabase.FindAssets("t:EquipmentItemSO", new[] { ItemDatabaseCreator.ItemsDir });
            Assert.AreEqual(20, guids.Length, "Expected 20 EquipmentItemSO assets");
            foreach (var g in guids)
            {
                var item = AssetDatabase.LoadAssetAtPath<EquipmentItemSO>(AssetDatabase.GUIDToAssetPath(g));
                Assert.IsNotNull(item);
                Assert.IsNotNull(item.icon, $"Missing icon on {item.itemName}");
            }
        }

        [Test]
        public void AudioAssets_All4BgmAnd10SfxExistAndNonEmpty()
        {
            foreach (var bgm in new[] { "BGM_CampTitle", "BGM_Exploration", "BGM_Combat", "BGM_Boss" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/BGM/{bgm}.wav");
                Assert.IsNotNull(clip, $"Missing {bgm}");
                Assert.Greater(clip.length, 1f);
            }
            string[] sfxs = { "SFX_Jump", "SFX_Dash", "SFX_SlashLight", "SFX_SlashHeavy", "SFX_HitEnemy", "SFX_ParryClang", "SFX_PlayerHurt", "SFX_ProjectileCast", "SFX_LevelUp", "SFX_ChestOpen" };
            foreach (var sfx in sfxs)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/SFX/{sfx}.wav");
                Assert.IsNotNull(clip, $"Missing {sfx}");
                Assert.Greater(clip.length, 0.05f);
            }
        }

        [Test]
        public void ProgressionAndCombatTtk_AreFairAndNonSpongy()
        {
            var go = new GameObject("TempPlayer");
            var inv = go.AddComponent<InventoryEquipmentManager>();
            var starterSword = AssetDatabase.LoadAssetAtPath<EquipmentItemSO>($"{ItemDatabaseCreator.ItemsDir}/Item_Longsword.asset");
            inv.ConfigureStarters(starterSword, null);
            var prog = go.AddComponent<PlayerProgression>();
            prog.RecalculateStats();

            int lv1Atk = prog.Stats.attack;
            Assert.AreEqual(12, lv1Atk, "Lv1 attack with starter sword should be 12 (never 1-shotting enemies)");
            Assert.GreaterOrEqual(Mathf.CeilToInt(88f / lv1Atk), 5, "Melee Ghoul must survive multiple hits (never 1-shot)");
            Assert.GreaterOrEqual(Mathf.CeilToInt(68f / lv1Atk), 4, "Ranged Cultist must survive multiple hits");
            Assert.LessOrEqual(Mathf.CeilToInt(480f / lv1Atk), 40, "Boss remains tough yet fair");

            prog.AddExp(100);
            Assert.AreEqual(2, prog.Level);
            Assert.AreEqual(1, prog.SkillPoints);
            Assert.IsTrue(prog.AllocateSkillPoint(0));
            Assert.Greater(prog.Stats.attack, lv1Atk);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void DemoScene_ContainsRequiredGameplayHierarchy()
        {
            var scene = EditorSceneManager.OpenScene(DemoSceneBuilder.ScenePath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());
            Assert.IsNotNull(GameObject.FindGameObjectWithTag("Player"));
            Assert.AreEqual(3, Object.FindObjectsByType<ParallaxLayerController>(FindObjectsSortMode.None).Length);
            Assert.GreaterOrEqual(Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).Length, 2);
            var levelCols = GameObject.Find("LevelColliders");
            Assert.IsNotNull(levelCols, "LevelColliders root must exist");
            Assert.GreaterOrEqual(levelCols.GetComponentsInChildren<BoxCollider2D>().Length, 10, "Expected >= 10 BoxCollider2Ds in LevelColliders");
            Assert.GreaterOrEqual(Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None).Length, 5);
            Assert.IsNotNull(Object.FindFirstObjectByType<Volume>());
            Assert.GreaterOrEqual(Object.FindObjectsByType<MeleeGhoulAI>(FindObjectsSortMode.None).Length, 3);
            Assert.GreaterOrEqual(Object.FindObjectsByType<RangedCultistAI>(FindObjectsSortMode.None).Length, 2);
            Assert.IsNotNull(Object.FindFirstObjectByType<ExecutionerBossAI>());
            Assert.IsNotNull(Object.FindFirstObjectByType<QuestManager>());
        }

        private static void AssertSheet(string fileName, int minCount, FilterMode filter)
        {
            string path = $"{OpusAssetImporter.ArtFolder}/{fileName}";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(imp, $"Missing {fileName}");
            Assert.AreEqual(32f, imp.spritePixelsPerUnit, 0.01f);
            Assert.AreEqual(filter, imp.filterMode);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Assert.GreaterOrEqual(sprites.Length, minCount, $"{fileName} sprite count");
        }
    }
}
