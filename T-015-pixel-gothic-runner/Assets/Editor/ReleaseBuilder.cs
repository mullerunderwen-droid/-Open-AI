using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace GothicRunner.EditorTools
{
    public static class ReleaseBuilder
    {
        private static void ConfigureHeroAppIcons()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var fullIcon = LoadIconTexture("Assets/Art/Icons/AppIcon_Hero.png");
            var fgIcon = LoadIconTexture("Assets/Art/Icons/AppIcon_AdaptiveFg.png");
            var bgIcon = LoadIconTexture("Assets/Art/Icons/AppIcon_AdaptiveBg.png");
            if (fullIcon == null)
            {
                Debug.LogWarning("[T-015] Hero app icon not found at Assets/Art/Icons/AppIcon_Hero.png");
                return;
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { fullIcon }, IconKind.Any);

            // Configure Android Legacy, Round, and Adaptive icons using our Hero cover art
            var legacySlots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Legacy);
            foreach (var slot in legacySlots) slot.SetTextures(fullIcon);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Legacy, legacySlots);

            var roundSlots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Round);
            foreach (var slot in roundSlots) slot.SetTextures(fullIcon);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Round, roundSlots);

            if (bgIcon != null && fgIcon != null)
            {
                var adaptiveSlots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive);
                foreach (var slot in adaptiveSlots) slot.SetTextures(bgIcon, fgIcon);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive, adaptiveSlots);
            }
            Debug.Log("[T-015] Configured Hero APK Cover Icons (Legacy, Round, Adaptive).");
        }

        private static Texture2D LoadIconTexture(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.mipmapEnabled = false;
                imp.isReadable = true;
                imp.alphaIsTransparency = true;
                imp.maxTextureSize = 1024;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static void BuildWindows64()
        {
            ProjectBootstrap.BuildAll();
            ConfigureHeroAppIcons();

            PlayerSettings.companyName = "OpusSandbox";
            PlayerSettings.productName = "PixelGothicRunner";
            PlayerSettings.bundleVersion = "5.0.0";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds/Windows"));
            Directory.CreateDirectory(dir);
            string exePath = Path.Combine(dir, "PixelGothicRunner.exe");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Chapter1SceneBuilder.ScenePath, Chapter2SceneBuilder.ScenePath, Chapter3SceneBuilder.ScenePath, Chapter4SceneBuilder.ScenePath, Chapter5SceneBuilder.ScenePath, DemoSceneBuilder.ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            Debug.Log($"[T-015] Win64 build result: {report.summary.result}, errors: {report.summary.totalErrors}, size: {report.summary.totalSize}");
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Windows x64 build failed");
        }

        public static void BuildAndroidApk()
        {
            ProjectBootstrap.BuildAll();
            ConfigureHeroAppIcons();

            string tools = Environment.GetEnvironmentVariable("GOTHIC_ANDROID_TOOLS");
            if (string.IsNullOrEmpty(tools))
                throw new Exception("GOTHIC_ANDROID_TOOLS environment variable is required");

            UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath = Path.Combine(tools, "OpenJDK");
            UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = Path.Combine(tools, "SDK");
            UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath = Path.Combine(tools, "NDK");

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            string ksPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".android", "gothic_release_2020.jks");
            if (!File.Exists(ksPath))
                throw new Exception("Missing release keystore: " + ksPath);

            PlayerSettings.companyName = "OpusSandbox";
            PlayerSettings.productName = "PixelGothicRunner";
            PlayerSettings.bundleVersion = "5.0.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.opussandbox.pixelgothicrunner");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.stripEngineCode = false;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)23;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            PlayerSettings.Android.bundleVersionCode = 500;
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ksPath;
            PlayerSettings.Android.keystorePass = "gothic123456";
            PlayerSettings.Android.keyaliasName = "gothicrelease";
            PlayerSettings.Android.keyaliasPass = "gothic123456";
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.runInBackground = false;

            var psAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (psAssets != null && psAssets.Length > 0)
            {
                var psObj = new SerializedObject(psAssets[0]);
                var entryProp = psObj.FindProperty("androidApplicationEntry");
                if (entryProp != null) entryProp.intValue = 1; // Classic UnityPlayerActivity
                var swappyProp = psObj.FindProperty("androidUseSwappy");
                if (swappyProp != null) swappyProp.boolValue = false;
                var stripProp = psObj.FindProperty("stripEngineCode");
                if (stripProp != null) stripProp.boolValue = false;
                psObj.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds/Android"));
            Directory.CreateDirectory(dir);
            string apkPath = Path.Combine(dir, "PixelGothicRunner-Android-arm64.apk");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Chapter1SceneBuilder.ScenePath, Chapter2SceneBuilder.ScenePath, Chapter3SceneBuilder.ScenePath, Chapter4SceneBuilder.ScenePath, Chapter5SceneBuilder.ScenePath, DemoSceneBuilder.ScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });

            Debug.Log($"[T-015] Android APK build result: {report.summary.result}, errors: {report.summary.totalErrors}, size: {report.summary.totalSize}");
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Android APK build failed");

            VerifyNativeOrOfficialSign(apkPath);
        }

        private static void VerifyNativeOrOfficialSign(string apkPath)
        {
            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string scriptPath = Path.Combine(projRoot, "tools", "sign_apk_v1v2v3.ps1");
            if (!File.Exists(scriptPath))
                throw new Exception("Missing 6-gate sign script: " + scriptPath);
            string outLog = RunTool("powershell.exe", $"-ExecutionPolicy Bypass -File \"{scriptPath}\" -ApkPath \"{apkPath}\"");
            Debug.Log("[T-015] 6-Gate APK v1+v2+v3 (2020-2061 cert, #0/#1/#2 META-INF) verified:\n" + outLog);
        }

        private static string RunTool(string exe, string args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var proc = System.Diagnostics.Process.Start(psi))
            {
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit();
                if (proc.ExitCode != 0)
                    throw new Exception($"{Path.GetFileName(exe)} failed ({proc.ExitCode}): {stdout}\n{stderr}");
                return stdout + "\n" + stderr;
            }
        }
    }
}
