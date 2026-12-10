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
            PatchGradleFile(Path.Combine(basePath, "build.gradle"));

            DirectoryInfo parent = Directory.GetParent(basePath);
            if (parent != null)
            {
                PatchGradleFile(Path.Combine(parent.FullName, "launcher", "build.gradle"));
            }

            PatchManifestMinSdk(Path.Combine(basePath, "src", "main", "AndroidManifest.xml"));
            Debug.Log("[T-015] Forced Android Gradle minSdk = 23 for native v1+v2+v3 ApkVerifier compatibility.");
        }

        private static void PatchGradleFile(string path)
        {
            if (!File.Exists(path)) return;
            string text = File.ReadAllText(path);
            string updated = Regex.Replace(text, @"\bminSdk\s+\d+", "minSdk 23");
            updated = Regex.Replace(updated, @"\bminSdkVersion\s+\d+", "minSdkVersion 23");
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
