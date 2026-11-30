using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nomonhan.TerrainArt
{
    /// <summary>
    /// Builds the 1200m x 1200m 1939 Battle of Khalkhin Gol (Nomonhan) Unity Terrain + TerrainData
    /// (513x513 heightmap, 512x512 4-layer alphamap), loads historical textures from GeneratedTextures/
    /// (with Editor AssetDatabase, Resources, and procedural runtime fallback), constructs the winding
    /// Khalkhin Gol river water ribbon, and invokes NomonhanBattlefieldDecorator.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NomonhanTerrainGenerator : MonoBehaviour
    {
        public const int DefaultHeightmapResolution = 513;
        public const int DefaultAlphamapResolution = 512;

        private const string GeneratedTexturesAssetFolder = "Assets/_Nomonhan/TerrainArt/GeneratedTextures/";

        [Header("Generation Settings")]
        [SerializeField] private bool autoGenerateOnAwake = true;
        [SerializeField] private bool decorateBattlefield = true;
        [SerializeField] private int heightmapResolution = DefaultHeightmapResolution;
        [SerializeField] private int alphamapResolution = DefaultAlphamapResolution;

        [Header("Optional Pre-Assigned Textures (Auto-loaded if null)")]
        [SerializeField] private Texture2D drySteppeGrassTex = null;
        [SerializeField] private Texture2D nomonhanSandTex = null;
        [SerializeField] private Texture2D trenchEarthTex = null;
        [SerializeField] private Texture2D riverPebblesTex = null;

        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>();

        public Terrain ActiveTerrain { get; private set; }
        public TerrainData ActiveTerrainData { get; private set; }
        public GameObject RiverWaterObject { get; private set; }
        public GameObject DecorationsRoot { get; private set; }
        public bool IsUrbanMap { get; private set; }
        public Texture2D UrbanTacticalMapTexture { get; private set; }

        private void Awake()
        {
            if (autoGenerateOnAwake && ActiveTerrain == null)
            {
                GenerateBattlefield();
            }
        }

        public Terrain GenerateBattlefield()
        {
            CleanupChildren();

            // 1. Build TerrainData (513x513 heightmap + 512x512 4-layer splatmap)
            int hRes = Mathf.Clamp(heightmapResolution, 65, 2049);
            int aRes = Mathf.Clamp(alphamapResolution, 64, 1024);

            TerrainData td = new TerrainData();
            td.name = "Nomonhan1939_TerrainData";
            td.heightmapResolution = hRes;
            td.size = new Vector3(
                NomonhanHeightmapMath.TerrainWidthMeters,
                NomonhanHeightmapMath.MaxHeightMeters,
                NomonhanHeightmapMath.TerrainLengthMeters);

            float[,] heights = NomonhanHeightmapMath.GenerateNormalizedHeightmap(hRes);
            td.SetHeights(0, 0, heights);

            td.terrainLayers = BuildTerrainLayers();
            td.alphamapResolution = aRes;
            float[,,] alphamaps = NomonhanHeightmapMath.GenerateAlphamaps(aRes);
            td.SetAlphamaps(0, 0, alphamaps);
            ActiveTerrainData = td;

            // 2. Create Unity Terrain + TerrainCollider GameObject at world origin (0, 0, 0)
            GameObject terrainGo = new GameObject("Nomonhan1939_Terrain");
            terrainGo.transform.SetParent(transform, false);
            terrainGo.transform.position = Vector3.zero;

            Terrain terrain = terrainGo.AddComponent<Terrain>();
            terrain.terrainData = td;

            TerrainCollider terrainCol = terrainGo.AddComponent<TerrainCollider>();
            terrainCol.terrainData = td;

            Shader terrainShader = ShaderCompat.FindTerrainShader();
            if (terrainShader != null)
            {
                Material terrainMat = new Material(terrainShader);
                terrainMat.name = "Nomonhan_TerrainMaterial";
                terrain.materialTemplate = terrainMat;
            }

            ActiveTerrain = terrain;

            // 3. Build winding Khalkhin Gol river water plane following GetRiverCenterX(z)
            RiverWaterObject = BuildKhalkhinRiverWater(transform);

            // 4. Populate trenches, sandbags, anti-tank hedgehogs, ford stakes, and steppe shrubs
            if (decorateBattlefield)
            {
                DecorationsRoot = NomonhanBattlefieldDecorator.DecorateBattlefield(transform, SampleWorldHeight);
            }

            return ActiveTerrain;
        }

        public void SwitchToUrbanBattlefield()
        {
            IsUrbanMap = true;
            if (RiverWaterObject != null)
            {
                Destroy(RiverWaterObject);
                RiverWaterObject = null;
            }
            if (DecorationsRoot != null)
            {
                Destroy(DecorationsRoot);
                DecorationsRoot = null;
            }
            if (ActiveTerrainData != null)
            {
                int hRes = ActiveTerrainData.heightmapResolution;
                int aRes = ActiveTerrainData.alphamapResolution;
                ActiveTerrainData.SetHeights(0, 0, HailarUrbanHeightmapMath.GenerateNormalizedHeightmap(hRes));
                ActiveTerrainData.SetAlphamaps(0, 0, HailarUrbanHeightmapMath.GenerateUrbanAlphamaps(aRes));
            }
            DecorationsRoot = NomonhanUrbanDecorator.DecorateUrbanBattlefield(transform, SampleWorldHeight);
            if (UrbanTacticalMapTexture == null)
            {
                UrbanTacticalMapTexture = NomonhanUrbanDecorator.GenerateUrbanTacticalMapTexture(512);
            }
        }

        public float SampleWorldHeight(float worldX, float worldZ)
        {
            if (ActiveTerrain != null && ActiveTerrain.terrainData != null)
            {
                float sampled = ActiveTerrain.SampleHeight(new Vector3(worldX, 0f, worldZ));
                if (sampled > 0.001f)
                {
                    return sampled + ActiveTerrain.transform.position.y;
                }
            }
            return IsUrbanMap
                ? HailarUrbanHeightmapMath.SampleHeightMeters(worldX, worldZ)
                : NomonhanHeightmapMath.SampleHeightMeters(worldX, worldZ);
        }

        /// <summary>
        /// Loads any texture from GeneratedTextures/ via Editor AssetDatabase -> Resources -> deterministic procedural fallback.
        /// Works for terrain layers, vehicle camos, tactical contour map, and faction emblems.
        /// </summary>
        public static Texture2D LoadGeneratedTexture(string baseName, bool clampWrap = false)
        {
            if (string.IsNullOrEmpty(baseName)) return null;

            Texture2D cached;
            if (TextureCache.TryGetValue(baseName, out cached) && cached != null)
            {
                return cached;
            }

            Texture2D loaded = null;

#if UNITY_EDITOR
            string assetPath = GeneratedTexturesAssetFolder + baseName + ".png";
            loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
#endif

            if (loaded == null)
            {
                loaded = Resources.Load<Texture2D>("GeneratedTextures/" + baseName)
                      ?? Resources.Load<Texture2D>(baseName);
            }

            if (loaded == null)
            {
                loaded = SynthesizeFallbackTexture(baseName, clampWrap);
            }

            if (loaded != null)
            {
                loaded.anisoLevel = 8;
                TextureCache[baseName] = loaded;
            }

            return loaded;
        }

        private TerrainLayer[] BuildTerrainLayers()
        {
            Texture2D grass = drySteppeGrassTex != null ? drySteppeGrassTex : SynthesizeFallbackTexture("terrain_dry_steppe_grass", false);
            Texture2D sand = nomonhanSandTex != null ? nomonhanSandTex : LoadGeneratedTexture("terrain_nomonhan_sand");
            Texture2D earth = trenchEarthTex != null ? trenchEarthTex : LoadGeneratedTexture("terrain_trench_earth");
            Texture2D pebbles = riverPebblesTex != null ? riverPebblesTex : LoadGeneratedTexture("terrain_river_pebbles");

            return new TerrainLayer[]
            {
                CreateLayer("Layer0_DrySteppeGrass", grass, new Vector2(14f, 14f), 0.0f),
                CreateLayer("Layer1_NomonhanSand", sand, new Vector2(18f, 18f), 0.0f),
                CreateLayer("Layer2_TrenchEarth", earth, new Vector2(10f, 10f), 0.0f),
                CreateLayer("Layer3_RiverPebbles", pebbles, new Vector2(8f, 8f), 0.18f)
            };
        }

        private static TerrainLayer CreateLayer(string name, Texture2D diffuse, Vector2 tileSize, float smoothness)
        {
            TerrainLayer layer = new TerrainLayer();
            layer.name = name;
            layer.diffuseTexture = diffuse;
            layer.tileSize = tileSize;
            layer.smoothness = smoothness;
            layer.metallic = 0f;
            return layer;
        }

        private static GameObject BuildKhalkhinRiverWater(Transform parent)
        {
            GameObject waterGo = new GameObject("KhalkhinGol_RiverWater");
            waterGo.transform.SetParent(parent, false);
            waterGo.transform.position = new Vector3(0f, NomonhanHeightmapMath.RiverWaterLevelMeters, 0f);

            const int zSegments = 120;
            const float halfRibbonWidth = 46f;

            List<Vector3> verts = new List<Vector3>((zSegments + 1) * 2);
            List<Vector2> uvs = new List<Vector2>((zSegments + 1) * 2);
            List<int> tris = new List<int>(zSegments * 6);

            for (int i = 0; i <= zSegments; i++)
            {
                float t = (float)i / zSegments;
                float wz = t * NomonhanHeightmapMath.TerrainLengthMeters;
                float cx = NomonhanHeightmapMath.GetRiverCenterX(wz);

                verts.Add(new Vector3(cx - halfRibbonWidth, 0f, wz));
                verts.Add(new Vector3(cx + halfRibbonWidth, 0f, wz));

                uvs.Add(new Vector2(0f, t * 24f));
                uvs.Add(new Vector2(1f, t * 24f));

                if (i < zSegments)
                {
                    int b = i * 2;
                    tris.Add(b + 0);
                    tris.Add(b + 2);
                    tris.Add(b + 1);

                    tris.Add(b + 1);
                    tris.Add(b + 2);
                    tris.Add(b + 3);
                }
            }

            Mesh waterMesh = new Mesh();
            waterMesh.name = "KhalkhinGol_WaterRibbonMesh";
            waterMesh.vertices = verts.ToArray();
            waterMesh.uv = uvs.ToArray();
            waterMesh.triangles = tris.ToArray();
            waterMesh.RecalculateNormals();
            waterMesh.RecalculateBounds();

            MeshFilter mf = waterGo.AddComponent<MeshFilter>();
            mf.sharedMesh = waterMesh;

            MeshRenderer mr = waterGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ShaderCompat.CreateWaterMaterial(
                "KhalkhinGol_WaterMaterial",
                new Color(0.20f, 0.36f, 0.38f, 0.78f),
                0.88f);
            mr.receiveShadows = true;

            return waterGo;
        }

        private void CleanupChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
            ActiveTerrain = null;
            ActiveTerrainData = null;
            RiverWaterObject = null;
            DecorationsRoot = null;
        }

        private static Texture2D SynthesizeFallbackTexture(string baseName, bool clampWrap)
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, !clampWrap);
            tex.name = baseName + "_ProceduralFallback";
            tex.wrapMode = clampWrap ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            Color baseA = new Color(0.64f, 0.56f, 0.34f);
            Color baseB = new Color(0.48f, 0.41f, 0.25f);

            if (baseName.Contains("grass"))
            {
                baseA = new Color(0.45f, 0.53f, 0.27f);
                baseB = new Color(0.23f, 0.32f, 0.13f);
            }
            else if (baseName.Contains("sand"))
            {
                baseA = new Color(0.84f, 0.73f, 0.52f);
                baseB = new Color(0.74f, 0.62f, 0.42f);
            }
            else if (baseName.Contains("trench"))
            {
                baseA = new Color(0.39f, 0.30f, 0.21f);
                baseB = new Color(0.25f, 0.19f, 0.14f);
            }
            else if (baseName.Contains("pebble"))
            {
                baseA = new Color(0.52f, 0.50f, 0.45f);
                baseB = new Color(0.31f, 0.30f, 0.27f);
            }
            else if (baseName.Contains("ija"))
            {
                baseA = new Color(0.62f, 0.53f, 0.31f);
                baseB = new Color(0.36f, 0.38f, 0.22f);
            }
            else if (baseName.Contains("ussr") || baseName.Contains("4bo"))
            {
                baseA = new Color(0.35f, 0.42f, 0.25f);
                baseB = new Color(0.27f, 0.33f, 0.19f);
            }
            else if (baseName.Contains("map"))
            {
                baseA = new Color(0.88f, 0.84f, 0.72f);
                baseB = new Color(0.72f, 0.63f, 0.48f);
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.11f, y * 0.11f) * 0.7f
                            + Mathf.PerlinNoise(x * 0.31f + 9f, y * 0.31f + 4f) * 0.3f;
                    Color c = Color.Lerp(baseB, baseA, n);
                    if (baseName.Contains("grass") && ((x * 37 + y * 11) % 29 < 3))
                        c = Color.Lerp(c, new Color(0.70f, 0.66f, 0.37f), 0.48f);
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(!clampWrap, false);
            return tex;
        }
    }
}
