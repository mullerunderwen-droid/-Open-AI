using System;

namespace Nomonhan.TerrainArt
{
    /// <summary>
    /// Deterministic multi-tiered terrain elevation and 4-layer splatmap math
    /// for the 1200m x 1200m Hailar Urban & Fortress Assault map:
    /// - West railway valley & outer town (Y ~ 18-22m)
    /// - Central tiered municipal plaza climbing east (Y ~ 24-32m)
    /// - Elevated Hailar Fortress bastion ridge on the east (Y ~ 46-54m) with AT ditch & assault ramps
    /// </summary>
    public static class HailarUrbanHeightmapMath
    {
        public const float StationX = 370f;
        public const float StationZ = 560f;

        public const float PlazaX = 610f;
        public const float PlazaZ = 650f;

        public const float FortressX = 885f;
        public const float FortressZ = 580f;

        public static float SampleHeightMeters(float x, float z)
        {
            // Base gently rolling valley (~18.5m)
            float wave = (float)(Math.Sin(x * 0.008) * Math.Cos(z * 0.007)) * 1.1f;
            float h = 18.5f + wave;

            // Tier 1 -> Tier 2: Central Municipal Plaza terrace rising east of X=480
            float plazaRise = SmoothStep(465f, 590f, x) * 7.5f;
            h += plazaRise;

            // Tier 2 -> Tier 3: Dramatic Hailar Fortress Ridge on the east (centered around 885, 580)
            float fx = (x - 910f) / 185f;
            float fz = (z - 585f) / 260f;
            float fortDist = (float)Math.Sqrt(fx * fx + fz * fz);
            float fortPlateau = 1.0f - SmoothStep(0.55f, 1.25f, fortDist);
            h += fortPlateau * 24.5f; // Reaches ~50.5m summit!

            // Secondary northern flank hill overlooking the plaza (for sniper/AT/artillery interplay)
            float nx = (x - 670f) / 130f;
            float nz = (z - 890f) / 110f;
            float northHill = 1.0f - SmoothStep(0.35f, 1.1f, (float)Math.Sqrt(nx * nx + nz * nz));
            h += northHill * 11.0f;

            // Anti-tank defensive ditch along the western approach to Hailar Fortress (X ~ 765..785)
            // With two graded road ramps at Z ~ 580 and Z ~ 720 so tanks & trucks can storm up!
            float dxDitch = Math.Abs(x - 775f);
            float inDitchZ = 1.0f - SmoothStep(175f, 230f, Math.Abs(z - 585f));
            float rampMain = (float)Math.Exp(-Math.Pow((z - 580f) / 26f, 2.0));
            float rampNorth = (float)Math.Exp(-Math.Pow((z - 720f) / 24f, 2.0));
            float rampMask = Math.Max(rampMain, rampNorth);
            float ditchProfile = (1.0f - SmoothStep(0f, 11f, dxDitch)) * inDitchZ * (1.0f - rampMask);
            h -= ditchProfile * 3.8f;

            // Shallow railway cut along X ~ 345..365 near Station
            float dxRail = Math.Abs(x - 352f);
            float railCut = (1.0f - SmoothStep(0f, 10f, dxRail)) * (1.0f - SmoothStep(210f, 260f, Math.Abs(z - 580f)));
            h -= railCut * 1.2f;

            // Flatten sector centers slightly for clean fortification placement
            h = FlattenCircle(x, z, StationX, StationZ, 38f, 19.5f, h, 0.65f);
            h = FlattenCircle(x, z, PlazaX, PlazaZ, 44f, 26.5f, h, 0.72f);
            h = FlattenCircle(x, z, FortressX, FortressZ, 52f, 50.0f, h, 0.80f);

            return Clamp(h, 2f, NomonhanHeightmapMath.MaxHeightMeters);
        }

        public static float[,] GenerateNormalizedHeightmap(int resolution)
        {
            float[,] heights = new float[resolution, resolution];
            float inv = 1.0f / (resolution - 1);
            for (int z = 0; z < resolution; z++)
            {
                float wz = z * inv * NomonhanHeightmapMath.TerrainLengthMeters;
                for (int x = 0; x < resolution; x++)
                {
                    float wx = x * inv * NomonhanHeightmapMath.TerrainWidthMeters;
                    heights[z, x] = SampleHeightMeters(wx, wz) / NomonhanHeightmapMath.MaxHeightMeters;
                }
            }
            return heights;
        }

        public static float[,,] GenerateUrbanAlphamaps(int resolution)
        {
            float[,,] alpha = new float[resolution, resolution, 4];
            float inv = 1.0f / resolution;

            for (int z = 0; z < resolution; z++)
            {
                float wz = (z + 0.5f) * inv * NomonhanHeightmapMath.TerrainLengthMeters;
                for (int x = 0; x < resolution; x++)
                {
                    float wx = (x + 0.5f) * inv * NomonhanHeightmapMath.TerrainWidthMeters;
                    float h = SampleHeightMeters(wx, wz);

                    bool onMainRoad = Math.Abs(wz - 580f) < 16f && wx > 160f && wx < 980f;
                    bool onNorthRoad = Math.Abs(wz - 720f) < 12f && wx > 260f && wx < 900f;
                    bool onSouthRoad = Math.Abs(wz - 440f) < 12f && wx > 260f && wx < 840f;
                    bool onCrossRoad = (Math.Abs(wx - 370f) < 12f || Math.Abs(wx - 610f) < 14f || Math.Abs(wx - 740f) < 11f) && wz > 360f && wz < 820f;
                    bool inCityZone = wx > 280f && wx < 790f && wz > 340f && wz < 840f;
                    bool inFortressZone = h > 36f;

                    float grass = 0.08f;
                    float sandConcrete = 0.10f;
                    float rubbleEarth = 0.15f;
                    float cobbleRoad = 0.05f;

                    if (onMainRoad || onNorthRoad || onSouthRoad || onCrossRoad)
                    {
                        cobbleRoad = 0.85f;
                        rubbleEarth = 0.12f;
                        grass = 0.01f;
                        sandConcrete = 0.02f;
                    }
                    else if (inFortressZone)
                    {
                        sandConcrete = 0.58f;
                        rubbleEarth = 0.34f;
                        cobbleRoad = 0.06f;
                        grass = 0.02f;
                    }
                    else if (inCityZone)
                    {
                        rubbleEarth = 0.52f;
                        cobbleRoad = 0.28f;
                        sandConcrete = 0.14f;
                        grass = 0.06f;
                    }
                    else
                    {
                        grass = 0.62f;
                        rubbleEarth = 0.24f;
                        sandConcrete = 0.10f;
                        cobbleRoad = 0.04f;
                    }

                    float sum = grass + sandConcrete + rubbleEarth + cobbleRoad;
                    alpha[z, x, 0] = grass / sum;
                    alpha[z, x, 1] = sandConcrete / sum;
                    alpha[z, x, 2] = rubbleEarth / sum;
                    alpha[z, x, 3] = cobbleRoad / sum;
                }
            }
            return alpha;
        }

        private static float FlattenCircle(float x, float z, float cx, float cz, float radius, float targetH, float currentH, float strength)
        {
            float dx = x - cx;
            float dz = z - cz;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d >= radius * 1.5f) return currentH;
            float w = (1.0f - SmoothStep(radius * 0.6f, radius * 1.5f, d)) * strength;
            return currentH + (targetH - currentH) * w;
        }

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
