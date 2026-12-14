using UnityEditor;
using UnityEngine;

namespace GothicRunner.EditorTools
{
    public static class ProjectBootstrap
    {
        public static void BuildAll()
        {
            Debug.Log("[T-015] Starting ProjectBootstrap.BuildAll...");
            Urp2DSetupUtility.EnsureUrp2DConfigured();
            Urp2DSetupUtility.EnsurePostProcessProfile();
            OpusAssetImporter.ImportAll();
            Chapter1AssetImporter.ImportAll();
            ProceduralAudioGenerator.GenerateAll();
            DemoSceneBuilder.BuildSceneAndPrefabs();
            Chapter1SceneBuilder.BuildChapter1Scene();
            Chapter2SceneBuilder.BuildChapter2Scene();
            Chapter3SceneBuilder.BuildChapter3Scene();
            Chapter4SceneBuilder.BuildChapter4Scene();
            Chapter5SceneBuilder.BuildChapter5Scene();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(Chapter1SceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(Chapter2SceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(Chapter3SceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(Chapter4SceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(Chapter5SceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(DemoSceneBuilder.ScenePath, true)
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[T-015] ProjectBootstrap.BuildAll completed successfully.");
        }
    }
}
