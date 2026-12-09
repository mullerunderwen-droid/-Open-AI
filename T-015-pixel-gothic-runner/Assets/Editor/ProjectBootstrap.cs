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
            ProceduralAudioGenerator.GenerateAll();
            DemoSceneBuilder.BuildSceneAndPrefabs();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[T-015] ProjectBootstrap.BuildAll completed successfully.");
        }
    }
}
