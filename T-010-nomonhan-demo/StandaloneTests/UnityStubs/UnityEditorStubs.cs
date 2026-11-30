using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MenuItem : Attribute
    {
        public string menuItem { get; }
        public bool validate { get; }
        public int priority { get; }

        public MenuItem(string itemName) : this(itemName, false, 1000) { }
        public MenuItem(string itemName, bool isValidateFunction) : this(itemName, isValidateFunction, 1000) { }
        public MenuItem(string itemName, bool isValidateFunction, int priority)
        {
            this.menuItem = itemName;
            this.validate = isValidateFunction;
            this.priority = priority;
        }
    }

    public static class Selection
    {
        public static GameObject activeGameObject { get; set; }
        public static Transform activeTransform => activeGameObject?.transform;
        public static UnityEngine.Object activeObject { get; set; }
        public static UnityEngine.Object[] objects { get; set; } = new UnityEngine.Object[0];
        public static GameObject[] gameObjects { get; set; } = new GameObject[0];
    }

    public static class AssetDatabase
    {
        public static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object => null;
        public static UnityEngine.Object LoadAssetAtPath(string assetPath, Type type) => null;
        public static UnityEngine.Object[] LoadAllAssetsAtPath(string assetPath) => new UnityEngine.Object[0];
        public static void CreateAsset(UnityEngine.Object asset, string path) { }
        public static void SaveAssets() { }
        public static void Refresh() { }
        public static string[] FindAssets(string filter) => new string[0];
        public static string[] FindAssets(string filter, string[] searchInFolders) => new string[0];
        public static string GUIDToAssetPath(string guid) => string.Empty;
        public static string AssetPathToGUID(string path) => string.Empty;
        public static string GetAssetPath(UnityEngine.Object assetObject) => string.Empty;
        public static bool IsValidFolder(string path) => System.IO.Directory.Exists(path);
        public static string CreateFolder(string parentFolder, string newFolderName)
        {
            string p = System.IO.Path.Combine(parentFolder, newFolderName);
            System.IO.Directory.CreateDirectory(p);
            return p;
        }
    }

    public static class EditorBuildSettings
    {
        public static EditorBuildSettingsScene[] scenes { get; set; } = new EditorBuildSettingsScene[0];
    }

    public class EditorBuildSettingsScene
    {
        public string path { get; set; } = string.Empty;
        public bool enabled { get; set; } = true;

        public EditorBuildSettingsScene() { }
        public EditorBuildSettingsScene(string path, bool enabled)
        {
            this.path = path;
            this.enabled = enabled;
        }
    }

    public enum BuildTarget
    {
        StandaloneWindows = 5,
        StandaloneWindows64 = 19,
        StandaloneOSX = 2,
        StandaloneLinux64 = 24,
        iOS = 9,
        Android = 13,
        WebGL = 20
    }

    [Flags]
    public enum BuildOptions
    {
        None = 0,
        Development = 1,
        AutoRunPlayer = 4,
        ShowBuiltPlayer = 8,
        BuildAdditionalStreamedScenes = 16,
        AcceptExternalModificationsToPlayer = 32,
        InstallInBuildFolder = 64,
        CompressWithLz4 = 256,
        CompressWithLz4HC = 512,
        StrictMode = 2048
    }

    public struct BuildPlayerOptions
    {
        public string[] scenes { get; set; }
        public string locationPathName { get; set; }
        public BuildTarget target { get; set; }
        public BuildOptions options { get; set; }
    }

    public static class BuildPipeline
    {
        public static UnityEditor.Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions options)
        {
            return new UnityEditor.Build.Reporting.BuildReport
            {
                summary = new UnityEditor.Build.Reporting.BuildSummary
                {
                    result = UnityEditor.Build.Reporting.BuildResult.Succeeded,
                    totalErrors = 0,
                    totalWarnings = 0,
                    totalTime = TimeSpan.FromSeconds(1)
                }
            };
        }
    }

    public static class PlayerSettings
    {
        public static FullScreenMode fullScreenMode { get; set; } = FullScreenMode.FullScreenWindow;
        public static bool resizableWindow { get; set; } = true;
        public static bool allowFullscreenSwitch { get; set; } = true;
    }

    public static class GraphicsSettings
    {
        public static UnityEngine.Object renderPipelineAsset { get; set; }
    }

    public class SerializedObject
    {
        public UnityEngine.Object targetObject { get; }
        public SerializedObject(UnityEngine.Object obj) { targetObject = obj; }
        public SerializedProperty FindProperty(string propertyPath) => new SerializedProperty { name = propertyPath };
        public void Update() { }
        public bool ApplyModifiedProperties() => true;
        public bool ApplyModifiedPropertiesWithoutUndo() => true;
    }

    public class SerializedProperty
    {
        public string name { get; set; }
        public string stringValue { get; set; } = string.Empty;
        public int intValue { get; set; }
        public float floatValue { get; set; }
        public bool boolValue { get; set; }
        public UnityEngine.Object objectReferenceValue { get; set; }
        public bool isArray { get; set; } = true;
        public int arraySize { get; set; }
        public SerializedProperty GetArrayElementAtIndex(int index) => new SerializedProperty();
        public void InsertArrayElementAtIndex(int index) { arraySize++; }
    }

    public class AssetImporter : UnityEngine.Object
    {
        public static AssetImporter GetAtPath(string path) => new AssetImporter { name = path };
        public void SaveAndReimport() { }
    }

    public enum TextureImporterType { Default = 0, Image = 1, NormalMap = 2, GUI = 3, Sprite = 8, Cursor = 4, Cookie = 5, Lightmap = 6, SingleChannel = 10 }
    public enum TextureImporterCompression { Uncompressed = 0, Compressed = 1, CompressedHQ = 2, CompressedLQ = 3 }

    public class TextureImporter : AssetImporter
    {
        public TextureImporterType textureType { get; set; } = TextureImporterType.Default;
        public bool isReadable { get; set; } = true;
        public int compressionQuality { get; set; } = 50;
        public TextureImporterCompression textureCompression { get; set; } = TextureImporterCompression.Uncompressed;
    }
}

namespace UnityEditor.Build.Reporting
{
    public enum BuildResult { Unknown = 0, Succeeded = 1, Failed = 2, Cancelled = 3 }

    public struct BuildSummary
    {
        public BuildResult result { get; set; }
        public int totalErrors { get; set; }
        public int totalWarnings { get; set; }
        public ulong totalSize { get; set; }
        public TimeSpan totalTime { get; set; }
    }

    public class BuildReport
    {
        public BuildSummary summary { get; set; }
    }
}

namespace UnityEditor.SceneManagement
{
    public enum OpenSceneMode { Single = 0, Additive = 1 }
    public enum NewSceneSetup { EmptyScene = 0, DefaultGame = 1 }
    public enum NewSceneMode { Single = 0, Additive = 1 }

    public static class EditorSceneManager
    {
        public static Scene OpenScene(string scenePath, OpenSceneMode mode = OpenSceneMode.Single)
        {
            return new Scene { name = System.IO.Path.GetFileNameWithoutExtension(scenePath), isLoaded = true };
        }

        public static Scene NewScene(NewSceneSetup setup, NewSceneMode mode = NewSceneMode.Single)
        {
            return new Scene { name = "Untitled", isLoaded = true };
        }

        public static bool SaveScene(Scene scene, string dstScenePath = "", bool saveAsCopy = false) => true;
        public static bool SaveOpenScenes() => true;
    }
}
