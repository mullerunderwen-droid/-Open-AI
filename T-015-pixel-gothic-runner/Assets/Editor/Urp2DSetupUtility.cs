using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GothicRunner.EditorTools
{
    public static class Urp2DSetupUtility
    {
        public const string SettingsDir = "Assets/ScriptableObjects/Settings";
        public const string RendererPath = SettingsDir + "/URP2D_Renderer.asset";
        public const string PipelinePath = SettingsDir + "/URP2D_Pipeline.asset";
        public const string VolumeProfilePath = SettingsDir + "/GlobalPostProcessProfile.asset";

        public static UniversalRenderPipelineAsset EnsureUrp2DConfigured()
        {
            AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererPath);
            Renderer2DData rendererData = AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<Renderer2DData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);
            }

            ResourceReloader.ReloadAllNullIn(rendererData, "Packages/com.unity.render-pipelines.universal");
            var ppData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (ppData != null)
            {
                var so = new SerializedObject(rendererData);
                var prop = so.FindProperty("m_PostProcessData");
                if (prop != null)
                {
                    prop.objectReferenceValue = ppData;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            EditorUtility.SetDirty(rendererData);

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
            return pipeline;
        }

        public static VolumeProfile EnsurePostProcessProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet<Bloom>(out var bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.62f);

            if (!profile.TryGet<Vignette>(out var vig))
                vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.34f);
            vig.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }
}
