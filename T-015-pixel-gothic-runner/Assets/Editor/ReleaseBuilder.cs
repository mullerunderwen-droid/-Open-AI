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
        public static void BuildWindows64()
        {
            ProjectBootstrap.BuildAll();

            PlayerSettings.companyName = "OpusSandbox";
            PlayerSettings.productName = "PixelGothicRunner";
            PlayerSettings.bundleVersion = "3.0.0";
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
                scenes = new[] { Chapter1SceneBuilder.ScenePath, Chapter2SceneBuilder.ScenePath, Chapter3SceneBuilder.ScenePath, DemoSceneBuilder.ScenePath },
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

            string tools = Environment.GetEnvironmentVariable("GOTHIC_ANDROID_TOOLS");
            if (string.IsNullOrEmpty(tools))
                throw new Exception("GOTHIC_ANDROID_TOOLS environment variable is required");

            UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath = Path.Combine(tools, "OpenJDK");
            UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = Path.Combine(tools, "SDK");
            UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath = Path.Combine(tools, "NDK");

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            PlayerSettings.companyName = "OpusSandbox";
            PlayerSettings.productName = "PixelGothicRunner";
            PlayerSettings.bundleVersion = "3.0.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.opussandbox.pixelgothicrunner");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.stripEngineCode = false;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            PlayerSettings.Android.bundleVersionCode = 300;
            PlayerSettings.Android.useCustomKeystore = false;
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
                scenes = new[] { Chapter1SceneBuilder.ScenePath, Chapter2SceneBuilder.ScenePath, Chapter3SceneBuilder.ScenePath, DemoSceneBuilder.ScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });

            Debug.Log($"[T-015] Android APK build result: {report.summary.result}, errors: {report.summary.totalErrors}, size: {report.summary.totalSize}");
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Android APK build failed");

            SignApkV1V2V3(tools, apkPath);
        }

        private static void SignApkV1V2V3(string tools, string apkPath)
        {
            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string scriptPath = Path.Combine(projRoot, "tools", "sign_apk_v1v2v3.ps1");
            if (!File.Exists(scriptPath))
                throw new Exception("Missing sign script: " + scriptPath);
            string outLog = RunTool("powershell.exe", $"-ExecutionPolicy Bypass -File \"{scriptPath}\" -ApkPath \"{apkPath}\"");
            Debug.Log("[T-015] Canonical APK v1+v2+v3 signed & verified:\n" + outLog);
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
