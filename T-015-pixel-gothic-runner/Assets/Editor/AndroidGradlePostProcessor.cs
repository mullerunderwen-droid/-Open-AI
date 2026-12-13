using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Android;
using UnityEngine;

namespace GothicRunner.EditorTools
{
    public class AndroidGradlePostProcessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 999;

        public void OnPostGenerateGradleAndroidProject(string basePath)
        {
            PatchGradleFile(Path.Combine(basePath, "build.gradle"), false);

            DirectoryInfo parent = Directory.GetParent(basePath);
            if (parent != null)
            {
                string launcherGradle = Path.Combine(parent.FullName, "launcher", "build.gradle");
                PatchGradleFile(launcherGradle, true);
            }

            PatchManifestMinSdk(Path.Combine(basePath, "src", "main", "AndroidManifest.xml"));
            Debug.Log("[T-015] Patched Gradle minSdk = 23 and explicit native enableV1Signing + enableV2Signing + enableV3Signing.");
        }

        private static void PatchGradleFile(string path, bool patchSigningSchemes)
        {
            if (!File.Exists(path)) return;
            string text = File.ReadAllText(path);
            string updated = Regex.Replace(text, @"\bminSdk\s+\d+", "minSdk 23");
            updated = Regex.Replace(updated, @"\bminSdkVersion\s+\d+", "minSdkVersion 23");

            if (patchSigningSchemes && updated.Contains("signingConfigs") && !updated.Contains("enableV1Signing"))
            {
                // Explicitly enable V1 + V2 + V3 inside Gradle's native release signingConfig (Signflinger)
                updated = Regex.Replace(
                    updated,
                    @"(keyPassword\s+[^\r\n]+)",
                    "$1\n            enableV1Signing true\n            enableV2Signing true\n            enableV3Signing true");
            }

            if (updated != text)
            {
                File.WriteAllText(path, updated);
            }
        }

        private static void PatchManifestMinSdk(string path)
        {
            if (!File.Exists(path)) return;
            string text = File.ReadAllText(path);
            string updated = Regex.Replace(text, @"android:minSdkVersion=""\d+""", "android:minSdkVersion=\"23\"");
            if (updated != text)
            {
                File.WriteAllText(path, updated);
            }
        }
    }
}
