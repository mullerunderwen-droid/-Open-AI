using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using Nomonhan.Bootstrap;

namespace Nomonhan.Editor
{
    /// <summary>
    /// Editor build pipeline and scene generator for Nomonhan 1939.
    /// Provides menu items and batchmode CLI entry points for automated CI/CD builds.
    /// </summary>
    public static class NomonhanBuildPipeline
    {
        public const string DefaultScenePath = "Assets/_Nomonhan/Scenes/KhalkhinGol_1939.unity";
        public const string DefaultBuildOutput = "Builds/Windows64/Nomonhan1939.exe";

        /// <summary>
        /// Generates the Khalkhin Gol 1939 playable scene and registers it in EditorBuildSettings.
        /// </summary>
        [MenuItem("Nomonhan1939/Generate Khalkhin Gol Scene")]
        public static void GenerateKhalkhinGolScene()
        {
            Debug.Log("[NomonhanBuildPipeline] Generating Khalkhin Gol 1939 scene...");

            string sceneDirectory = Path.GetDirectoryName(DefaultScenePath);
            if (!string.IsNullOrEmpty(sceneDirectory) && !Directory.Exists(sceneDirectory))
            {
                Directory.CreateDirectory(sceneDirectory);
            }

            // Create a new empty scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2500f;
            cam.fieldOfView = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.72f, 0.74f, 0.71f);
            camGo.transform.position = new Vector3(600f, 80f, 450f);
            camGo.transform.rotation = Quaternion.Euler(20f, 0f, 0f);

            // 2. Directional Sun Light
            GameObject sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.80f);
            sun.intensity = 0.78f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(38f, -132f, 0f);

            // 3. Campaign Bootstrapper Root
            GameObject bootGo = new GameObject("NomonhanCampaignBootstrapper");
            bootGo.AddComponent<NomonhanCampaignBootstrapper>();

            // Save scene asset
            EditorSceneManager.SaveScene(scene, DefaultScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Register in EditorBuildSettings.scenes
            RegisterSceneInBuildSettings(DefaultScenePath);

            Debug.Log($"[NomonhanBuildPipeline] Scene successfully generated and registered at: {DefaultScenePath}");
        }

        /// <summary>
        /// Command line batchmode build entry point:
        /// unity.exe -quit -batchmode -projectPath . -executeMethod Nomonhan.Editor.NomonhanBuildPipeline.BuildWindows64 -buildOutput <path>
        /// </summary>
        [MenuItem("Nomonhan1939/Build Windows64 Demo")]
        public static void BuildWindows64()
        {
            Debug.Log("[NomonhanBuildPipeline] Starting Windows64 batch build...");

            string outputPath = ParseCommandLineArg("-buildOutput", DefaultBuildOutput);
            string outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            // Configure borderless fullscreen & resizable window support
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;

            // Ensure required Built-in shaders & preloaded materials are never stripped in standalone builds
            EnsureRequiredShadersAndMaterials();

            // Always regenerate scene so script GUIDs, camera, and lighting stay valid
            GenerateKhalkhinGolScene();

            var buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = new string[] { DefaultScenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log($"[NomonhanBuildPipeline] Building player for target {buildPlayerOptions.target} to: {outputPath}");
            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[NomonhanBuildPipeline] Build succeeded in {summary.totalTime.TotalSeconds:F1}s! Output: {outputPath}");
            }
            else
            {
                Debug.LogError($"[NomonhanBuildPipeline] Build failed with result: {summary.result}, errors: {summary.totalErrors}");
                bool isBatch = Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, "-batchmode", StringComparison.OrdinalIgnoreCase));
                if (isBatch)
                {
                    Environment.Exit(1);
                }
            }
        }

        public static void EnsureRequiredShadersAndMaterials()
        {
            string matDir = "Assets/Resources/NomonhanMaterials";
            if (!Directory.Exists(matDir))
            {
                Directory.CreateDirectory(matDir);
            }

            string[,] templates = new string[,]
            {
                { "LitTemplate", "Standard" },
                { "TerrainTemplate", "Nature/Terrain/Standard" },
                { "ParticleTemplate", "Particles/Standard Unlit" },
                { "ParticleAlphaTemplate", "Legacy Shaders/Particles/Alpha Blended" },
                { "ParticleAddTemplate", "Legacy Shaders/Particles/Additive" },
                { "SpritesTemplate", "Sprites/Default" },
                { "SkyboxTemplate", "Skybox/Procedural" }
            };

            for (int i = 0; i < templates.GetLength(0); i++)
            {
                string matName = templates[i, 0];
                string shaderName = templates[i, 1];
                Shader shader = Shader.Find(shaderName);
                if (shader == null) continue;

                string assetPath = $"{matDir}/{matName}.mat";
                Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing == null)
                {
                    Material mat = new Material(shader);
                    mat.name = matName;
                    AssetDatabase.CreateAsset(mat, assetPath);
                }
                else if (existing.shader != shader)
                {
                    existing.shader = shader;
                }
            }

            // Also append shaders to ProjectSettings/GraphicsSettings.asset m_AlwaysIncludedShaders
            UnityEngine.Object[] graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphicsAssets != null && graphicsAssets.Length > 0)
            {
                SerializedObject so = new SerializedObject(graphicsAssets[0]);
                SerializedProperty prop = so.FindProperty("m_AlwaysIncludedShaders");
                if (prop != null && prop.isArray)
                {
                    string[] requiredShaders = new string[]
                    {
                        "Standard",
                        "Nature/Terrain/Standard",
                        "Nature/Terrain/Diffuse",
                        "Particles/Standard Unlit",
                        "Legacy Shaders/Particles/Alpha Blended",
                        "Legacy Shaders/Particles/Additive",
                        "UI/Default",
                        "Sprites/Default",
                        "Unlit/Color",
                        "Skybox/Procedural"
                    };

                    foreach (string sName in requiredShaders)
                    {
                        Shader s = Shader.Find(sName);
                        if (s == null) continue;

                        bool alreadyPresent = false;
                        for (int j = 0; j < prop.arraySize; j++)
                        {
                            if (prop.GetArrayElementAtIndex(j).objectReferenceValue == s)
                            {
                                alreadyPresent = true;
                                break;
                            }
                        }

                        if (!alreadyPresent)
                        {
                            int idx = prop.arraySize;
                            prop.InsertArrayElementAtIndex(idx);
                            prop.GetArrayElementAtIndex(idx).objectReferenceValue = s;
                        }
                    }

                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void RegisterSceneInBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0]);
            bool exists = false;
            foreach (var s in scenes)
            {
                if (string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    s.enabled = true;
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static string ParseCommandLineArg(string argName, string defaultValue)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], argName, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    return args[i + 1];
                }
            }
            return defaultValue;
        }
    }
}
