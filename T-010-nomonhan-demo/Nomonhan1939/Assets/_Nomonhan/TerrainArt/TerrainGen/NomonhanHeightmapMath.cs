using System;

namespace Nomonhan.TerrainArt
{
    /// <summary>
    /// Pure-C# deterministic terrain elevation and 4-layer splat-weight synthesizer
    /// for the 1939 Battle of Khalkhin Gol (Nomonhan) 1200m x 1200m battlefield.
    /// Zero UnityEngine dependency so both standalone C# tests and Unity runtime/editor share exact math.
    /// </summary>
    public static class NomonhanHeightmapMath
    {
        public const float TerrainWidthMeters = 1200f;
        public const float TerrainLengthMeters = 1200f;
        public const float MaxHeightMeters = 95f;

        // Water surface level for Khalkhin Gol river: shallow (~1.0m) at the Ford (380,600), deeper (~4.2m) elsewhere
        public const float RiverWaterLevelMeters = 11.4f;

        // Canonical historical sector centers (matching StreamingAssets/NomonhanData/sectors.json)
        public const float KhalkhinFordX = 380f;
        public const float KhalkhinFordZ = 600f;
        public const float KhalkhinFordRadius = 65f;

        public const float BainTsaganX = 580f;
        public const float BainTsaganZ = 760f;
        public const float BainTsaganRadius = 75f;

        public const float NomonhanDunesX = 840f;
        public const float NomonhanDunesZ = 540f;
        public const float NomonhanDunesRadius = 75f;

        // Representative open Mongolian steppe reference point
        public const float SteppeBaselineSampleX = 160f;
        public const float SteppeBaselineSampleZ = 600f;

        public const int SplatLayerDrySteppeGrass = 0;
        public const int SplatLayerNomonhanSand = 1;
        public const int SplatLayerTrenchEarth = 2;
        public const int SplatLayerRiverPebbles = 3;
        public const int SplatLayerCount = 4;

        public struct SplatWeights
        {
            public float DrySteppeGrass;
            public float NomonhanSand;
            public float TrenchEarth;
            public float RiverPebbles;

            public float Sum
            {
                get { return DrySteppeGrass + NomonhanSand + TrenchEarth + RiverPebbles; }
            }

            public float this[int index]
            {
                get
                {
                    switch (index)
                    {
                        case 0: return DrySteppeGrass;
                        case 1: return NomonhanSand;
                        case 2: return TrenchEarth;
                        case 3: return RiverPebbles;
                        default: throw new ArgumentOutOfRangeException("index");
                    }
                }
            }
        }

        public struct TrenchSegment
        {
            public float Ax;
            public float Az;
            public float Bx;
            public float Bz;
            public float DepthMeters;
            public string SectorTag;

            public TrenchSegment(float ax, float az, float bx, float bz, float depthMeters, string sectorTag)
            {
                Ax = ax;
                Az = az;
                Bx = bx;
                Bz = bz;
                DepthMeters = depthMeters;
                SectorTag = sectorTag;
            }
        }

        public struct ShellCrater
        {
            public float CenterX;
            public float CenterZ;
            public float RadiusMeters;
            public float DepthMeters;

            public ShellCrater(float centerX, float centerZ, float radiusMeters, float depthMeters)
            {
                CenterX = centerX;
                CenterZ = centerZ;
                RadiusMeters = radiusMeters;
                DepthMeters = depthMeters;
            }
        }

        private static readonly TrenchSegment[] TrenchSegments = BuildTrenchNetwork();
        private static readonly ShellCrater[] ShellCraters = BuildShellCraters();

        public static TrenchSegment[] GetTrenchSegments()
        {
            TrenchSegment[] copy = new TrenchSegment[TrenchSegments.Length];
            Array.Copy(TrenchSegments, copy, TrenchSegments.Length);
            return copy;
        }

        public static ShellCrater[] GetShellCraters()
        {
            ShellCrater[] copy = new ShellCrater[ShellCraters.Length];
            Array.Copy(ShellCraters, copy, ShellCraters.Length);
            return copy;
        }

        /// <summary>
        /// Winding N-S Khalkhin Gol centerline X coordinate in [345, 415] (within 340..420),
        /// passing directly through X = 380 at Z = 600 (Khalkhin Ford).
        /// </summary>
        public static float GetRiverCenterX(float worldZ)
        {
            float dz = worldZ - KhalkhinFordZ;
            float meanderPrimary = 24.0f * (float)Math.Sin(dz * 0.0065f);
            float meanderSecondary = 11.0f * (float)Math.Sin(dz * 0.0175f);
            return KhalkhinFordX + meanderPrimary + meanderSecondary;
        }

        /// <summary>
        /// Deterministic world elevation in meters, clamped to [0, MaxHeightMeters] (95m).
        /// </summary>
        public static float SampleHeightMeters(float worldX, float worldZ)
        {
            float earthworkExcavation;
            float riverProximity;
            float dunePresence;
            return ComputeTerrainState(worldX, worldZ, out earthworkExcavation, out riverProximity, out dunePresence);
        }

        /// <summary>
        /// Normalized elevation in [0, 1] for Unity TerrainData.SetHeights (normX, normZ in [0, 1]).
        /// </summary>
        public static float SampleNormalizedHeight(float normX, float normZ)
        {
            float wx = Clamp(normX, 0f, 1f) * TerrainWidthMeters;
            float wz = Clamp(normZ, 0f, 1f) * TerrainLengthMeters;
            return SampleHeightMeters(wx, wz) / MaxHeightMeters;
        }

        /// <summary>
        /// Surface slope angle in degrees using central finite differences.
        /// </summary>
        public static float SampleSlopeDegrees(float worldX, float worldZ, float stepMeters = 2.0f)
        {
            float s = Math.Max(0.25f, stepMeters);
            float hL = SampleHeightMeters(Clamp(worldX - s, 0f, TerrainWidthMeters), worldZ);
            float hR = SampleHeightMeters(Clamp(worldX + s, 0f, TerrainWidthMeters), worldZ);
            float hD = SampleHeightMeters(worldX, Clamp(worldZ - s, 0f, TerrainLengthMeters));
            float hU = SampleHeightMeters(worldX, Clamp(worldZ + s, 0f, TerrainLengthMeters));

            float dhdx = (hR - hL) / (2.0f * s);
            float dhdz = (hU - hD) / (2.0f * s);
            float grad = (float)Math.Sqrt(dhdx * dhdx + dhdz * dhdz);
            return (float)(Math.Atan(grad) * (180.0 / Math.PI));
        }

        /// <summary>
        /// Synthesizes 4-layer splat weights [DrySteppeGrass, NomonhanSand, TrenchEarth, RiverPebbles] summing to 1.0f.
        /// </summary>
        public static SplatWeights SampleSplatWeights(float worldX, float worldZ)
        {
            float earthworkExcavation;
            float riverProximity;
            float dunePresence;
            float height = ComputeTerrainState(worldX, worldZ, out earthworkExcavation, out riverProximity, out dunePresence);
            float slopeDeg = SampleSlopeDegrees(worldX, worldZ, 2.2f);

            // 1. River pebbles & wet silt along Khalkhin Gol riverbed, ford shoals, and immediate shoreline
            float submergence = SmoothStep(RiverWaterLevelMeters + 2.4f, RiverWaterLevelMeters - 1.2f, height);
            float riverPebbles = Clamp01(riverProximity * (0.55f + 0.65f * submergence) + 0.35f * riverProximity * riverProximity);

            // 2. Nomonhan desert-steppe windblown sand in eastern dune belt + localized sandy blowouts
            float blowoutNoise = Fbm2D(worldX * 0.011f + 31.7f, worldZ * 0.011f - 14.2f, 3);
            float patchySteppeSand = SmoothStep(0.70f, 0.91f, blowoutNoise) * 0.14f;
            float nomonhanSand = Clamp01(SmoothStep(0.62f, 0.98f, dunePresence) * 1.10f + patchySteppeSand) * (1.0f - 0.85f * riverPebbles);

            // 3. Churned dark brown trench soil, shell craters, and steep eroded bluff/gully scarps
            float steepScarp = SmoothStep(17.0f, 33.0f, slopeDeg) * 0.72f;
            float trenchEarth = Clamp01(earthworkExcavation * 1.35f + steepScarp) * (1.0f - 0.65f * riverPebbles);

            // 4. Mongolian dry yellow-ochre steppe grass across open plains and Bain Tsagan plateau
            float grassSuppression = Math.Max(riverPebbles, Math.Max(nomonhanSand * 0.92f, trenchEarth * 0.90f));
            float dryGrass = Math.Max(0.02f, (1.0f - grassSuppression) * (0.75f + 0.25f * Fbm2D(worldX * 0.02f, worldZ * 0.02f, 2)));

            // If strongly inside river channel, suppress grass & sand cleanly
            if (riverPebbles > 0.70f)
            {
                dryGrass *= 0.08f;
                nomonhanSand *= 0.12f;
            }

            // Guarantee non-negative and exact normalization summing to 1.0f
            dryGrass = Math.Max(0f, dryGrass);
            nomonhanSand = Math.Max(0f, nomonhanSand);
            trenchEarth = Math.Max(0f, trenchEarth);
            riverPebbles = Math.Max(0f, riverPebbles);

            float sum = dryGrass + nomonhanSand + trenchEarth + riverPebbles;
            SplatWeights weights = new SplatWeights();
            if (sum <= 1e-6f)
            {
                weights.DrySteppeGrass = 1f;
                return weights;
            }

            float inv = 1.0f / sum;
            weights.DrySteppeGrass = dryGrass * inv;
            weights.NomonhanSand = nomonhanSand * inv;
            weights.TrenchEarth = trenchEarth * inv;
            weights.RiverPebbles = riverPebbles * inv;

            // Final residual adjustment on dominant channel for strict 1.0f floating-point sum
            float residual = 1.0f - (weights.DrySteppeGrass + weights.NomonhanSand + weights.TrenchEarth + weights.RiverPebbles);
            weights.DrySteppeGrass = Math.Max(0f, weights.DrySteppeGrass + residual);
            return weights;
        }

        public static void SampleSplatWeights(float worldX, float worldZ, float[] outWeights4)
        {
            if (outWeights4 == null || outWeights4.Length < SplatLayerCount)
            {
                throw new ArgumentException("outWeights4 must have length >= 4", "outWeights4");
            }

            SplatWeights w = SampleSplatWeights(worldX, worldZ);
            outWeights4[0] = w.DrySteppeGrass;
            outWeights4[1] = w.NomonhanSand;
            outWeights4[2] = w.TrenchEarth;
            outWeights4[3] = w.RiverPebbles;
        }

        /// <summary>
        /// Generates Unity TerrainData normalized heightmap [resolution, resolution] indexed [z, x].
        /// </summary>
        public static float[,] GenerateNormalizedHeightmap(int resolution)
        {
            if (resolution < 2) throw new ArgumentOutOfRangeException("resolution");
            float[,] heights = new float[resolution, resolution];
            float inv = 1.0f / (resolution - 1);

            for (int z = 0; z < resolution; z++)
            {
                float normZ = z * inv;
                for (int x = 0; x < resolution; x++)
                {
                    float normX = x * inv;
                    heights[z, x] = SampleNormalizedHeight(normX, normZ);
                }
            }

            return heights;
        }

        /// <summary>
        /// Generates Unity TerrainData alphamap [resolution, resolution, 4] indexed [z, x, layer].
        /// </summary>
        public static float[,,] GenerateAlphamaps(int resolution)
        {
            if (resolution < 2) throw new ArgumentOutOfRangeException("resolution");
            float[,,] alpha = new float[resolution, resolution, SplatLayerCount];
            float inv = 1.0f / resolution;

            for (int z = 0; z < resolution; z++)
            {
                float wz = (z + 0.5f) * inv * TerrainLengthMeters;
                for (int x = 0; x < resolution; x++)
                {
                    float wx = (x + 0.5f) * inv * TerrainWidthMeters;
                    SplatWeights w = SampleSplatWeights(wx, wz);
                    alpha[z, x, 0] = w.DrySteppeGrass;
                    alpha[z, x, 1] = w.NomonhanSand;
                    alpha[z, x, 2] = w.TrenchEarth;
                    alpha[z, x, 3] = w.RiverPebbles;
                }
            }

            return alpha;
        }

        private static float ComputeTerrainState(
            float x,
            float z,
            out float earthworkExcavation,
            out float riverProximity,
            out float dunePresence)
        {
            // 1. Base rolling Mongolian steppe (~17.2m - 19.6m)
            float macroWave = (Fbm2D(x * 0.0022f + 4.1f, z * 0.0022f + 8.7f, 3) - 0.5f) * 3.4f;
            float microSteppe = (Fbm2D(x * 0.014f + 19.3f, z * 0.014f + 2.9f, 2) - 0.5f) * 0.85f;
            float h = 18.2f + macroWave + microSteppe;

            // 2. Winding N-S Khalkhin Gol River channel (X ~ 345..415) + shallow ford at (380,600) + steeper eastern bluff
            float riverX = GetRiverCenterX(z);
            float dxRiver = x - riverX;
            float absRiverDist = Math.Abs(dxRiver);

            // Ford factor peaks smoothly at Z = 600 (sector_khalkhin_ford)
            float dzFord = (z - KhalkhinFordZ) / 48.0f;
            float fordFactor = (float)Math.Exp(-(dzFord * dzFord));

            // Floodplain gentle depression toward river valley
            float valleyMask = 1.0f - SmoothStep(18.0f, 105.0f, absRiverDist);
            h -= valleyMask * (4.1f - 1.1f * fordFactor);

            // Active river channel (slightly wider gravel shoal at the ford)
            float channelHalfWidth = 24.0f + 7.0f * fordFactor;
            float channelProfile = 1.0f - SmoothStep(0.0f, channelHalfWidth, absRiverDist);
            // Deep channel ~7.1m away from ford; shallow pebble shoal ~10.3m at (380,600)
            float carveDepth = (7.2f - 3.3f * fordFactor) * (channelProfile * channelProfile * (0.65f + 0.35f * channelProfile));
            float pebbleRipple = (Fbm2D(x * 0.09f, z * 0.09f, 2) - 0.5f) * 0.22f * channelProfile;
            h = h - carveDepth + pebbleRipple;

            // Steeper eastern bluff overlooking Khalkhin Gol (reduced right at the ford ramp so tanks can climb out)
            if (dxRiver > 0f)
            {
                float bluffRise = SmoothStep(channelHalfWidth - 2.0f, channelHalfWidth + 30.0f, dxRiver);
                float bluffFadeEast = 1.0f - SmoothStep(115.0f, 260.0f, dxRiver);
                float fordRampCut = 1.0f - 0.68f * fordFactor;
                float bluffNoise = 0.85f + 0.30f * Fbm2D(x * 0.015f + 7.0f, z * 0.012f + 3.0f, 2);
                h += 7.6f * bluffRise * bluffFadeEast * fordRampCut * bluffNoise;
            }

            riverProximity = 1.0f - SmoothStep(channelHalfWidth * 0.55f, channelHalfWidth + 16.0f, absRiverDist);

            // 3. Elevated Bain Tsagan Heights (580, 760) plateau (Y ~ 45-62m) with tactical radial gullies
            float bx = x - BainTsaganX;
            float bz = z - BainTsaganZ;
            // Slightly rotated NNW-SSE massif ellipse
            float rotX = bx * 0.94f - bz * 0.34f;
            float rotZ = bx * 0.34f + bz * 0.94f;
            float ellipDist = (float)Math.Sqrt((rotX / 190.0f) * (rotX / 190.0f) + (rotZ / 215.0f) * (rotZ / 215.0f));
            float boundaryWarp = (Fbm2D(x * 0.008f + 41.0f, z * 0.008f + 13.0f, 3) - 0.5f) * 0.16f;
            float warpedDist = Math.Max(0f, ellipDist + boundaryWarp);

            // Flat-topped plateau core (warpedDist < 0.52) dropping smoothly across flanks (0.52..1.18)
            float plateauMask = 1.0f - SmoothStep(0.46f, 1.16f, warpedDist);
            if (plateauMask > 0.0001f)
            {
                // Summit undulations keeping plateau inside Y ~ 45-62m
                float summitRelief = 34.8f + 4.8f * Fbm2D(x * 0.009f + 11.2f, z * 0.009f + 27.4f, 3);

                // Tactical erosion gullies carved into the flanks of Bain Tsagan (preserve summit center)
                float rawDist = (float)Math.Sqrt(bx * bx + bz * bz);
                float flankBand = SmoothStep(42.0f, 82.0f, rawDist) * (1.0f - SmoothStep(165.0f, 235.0f, rawDist));
                float angle = (float)Math.Atan2(bz, bx);
                float gullySinuosity = 0.22f * (float)Math.Sin(rawDist * 0.045f);
                // 5 distinct radial ravines around the massif
                float gullyWave = (float)Math.Cos((angle + gullySinuosity) * 5.0f - 0.8f);
                float gullyCut = SmoothStep(0.62f, 0.98f, gullyWave) * flankBand * 6.4f;

                h += plateauMask * summitRelief - gullyCut;
            }

            // 4. Asymmetric wind-sculpted Nomonhan Sand Dunes (840, 540) ridges (Y ~ 24-44m)
            float dxDune = (x - NomonhanDunesX) / 255.0f;
            float dzDune = (z - NomonhanDunesZ) / 285.0f;
            float duneRad = (float)Math.Sqrt(dxDune * dxDune + dzDune * dzDune);
            // Broad eastern desert-steppe envelope biased east of X=660
            float eastBelt = SmoothStep(640.0f, 750.0f, x) * (1.0f - SmoothStep(1080.0f, 1185.0f, x))
                           * SmoothStep(160.0f, 300.0f, z) * (1.0f - SmoothStep(860.0f, 1020.0f, z));
            float coreDuneMask = 1.0f - SmoothStep(0.35f, 1.22f, duneRad);
            dunePresence = Clamp01(Math.Max(coreDuneMask, eastBelt * 0.72f));

            if (dunePresence > 0.0001f)
            {
                // Prevailing NW wind axis (towards SE): gentle windward stoss slope, steep SE leeward slip-face
                float windAlong = (x - NomonhanDunesX) * 0.82f + (NomonhanDunesZ - z) * 0.57f;
                float windAcross = -(x - NomonhanDunesX) * 0.57f + (NomonhanDunesZ - z) * 0.82f;

                float crestWarp1 = (Fbm2D(x * 0.0055f + 63.1f, z * 0.0055f + 19.8f, 2) - 0.5f) * 32.0f
                                 + 14.0f * (float)Math.Sin(windAcross * 0.016f);
                // Offset 0.68f places an asymmetric dune ridge crest right across sector_nomonhan_dunes (840, 540)
                float primaryRidge = AsymmetricDuneWave((windAlong + crestWarp1) / 72.0f + 0.68f);

                float crestWarp2 = (Fbm2D(x * 0.013f + 5.4f, z * 0.013f + 88.2f, 2) - 0.5f) * 14.0f;
                float secondaryRidge = AsymmetricDuneWave((windAlong + crestWarp2) / 33.0f + 0.25f);

                float windRipples = 0.5f + 0.5f * (float)Math.Sin(windAlong * 1.15f + windAcross * 0.15f);

                float duneSwell = 7.4f + 11.2f * primaryRidge + 3.4f * secondaryRidge + 0.28f * windRipples;
                h += dunePresence * duneSwell;
            }

            // 5. Carved zigzag infantry trench lines & clustered artillery shell craters (suppress inside river water)
            float dryGroundMask = 1.0f - SmoothStep(channelHalfWidth - 4.0f, channelHalfWidth + 6.0f, channelHalfWidth * 2.0f - absRiverDist);
            // Simpler clear mask: zero inside river channel, 1 outside shoreline
            dryGroundMask = SmoothStep(channelHalfWidth + 2.0f, channelHalfWidth + 10.0f, absRiverDist);

            earthworkExcavation = 0f;
            if (dryGroundMask > 0.01f)
            {
                float trenchDelta = EvaluateTrenches(x, z, out float trenchSoil);
                float craterDelta = EvaluateCraters(x, z, out float craterSoil);
                h += (trenchDelta + craterDelta) * dryGroundMask;
                earthworkExcavation = Clamp01(Math.Max(trenchSoil, craterSoil) * dryGroundMask);
            }

            return Clamp(h, 0f, MaxHeightMeters);
        }

        /// <summary>
        /// Asymmetric wind-sculpted dune profile in [0, 1]:
        /// gentle 72% windward stoss climb, steep 28% leeward slip-face descent.
        /// </summary>
        private static float AsymmetricDuneWave(float phase)
        {
            float p = phase - (float)Math.Floor(phase);
            const float crestPos = 0.72f;
            if (p < crestPos)
            {
                float t = p / crestPos;
                return t * t * (3.0f - 2.0f * t);
            }
            else
            {
                float t = (p - crestPos) / (1.0f - crestPos);
                // Sharper slip-face drop
                float s = 1.0f - t;
                return s * s * (2.2f - 1.2f * s);
            }
        }

        private static float EvaluateTrenches(float x, float z, out float soilFactor)
        {
            soilFactor = 0f;
            float minDistSq = float.MaxValue;
            float nearestDepth = 1.35f;

            for (int i = 0; i < TrenchSegments.Length; i++)
            {
                TrenchSegment seg = TrenchSegments[i];
                // Fast AABB reject with 5.5m margin
                float minX = Math.Min(seg.Ax, seg.Bx) - 5.5f;
                float maxX = Math.Max(seg.Ax, seg.Bx) + 5.5f;
                if (x < minX || x > maxX) continue;

                float minZ = Math.Min(seg.Az, seg.Bz) - 5.5f;
                float maxZ = Math.Max(seg.Az, seg.Bz) + 5.5f;
                if (z < minZ || z > maxZ) continue;

                float dSq = DistanceToSegmentSquared(x, z, seg.Ax, seg.Az, seg.Bx, seg.Bz);
                if (dSq < minDistSq)
                {
                    minDistSq = dSq;
                    nearestDepth = seg.DepthMeters;
                }
            }

            if (minDistSq > 22.0f) return 0f; // > 4.69m away

            float d = (float)Math.Sqrt(minDistSq);
            if (d < 1.25f)
            {
                soilFactor = 1.0f;
                return -nearestDepth;
            }
            if (d < 2.55f)
            {
                float t = (d - 1.25f) / (2.55f - 1.25f);
                float smooth = t * t * (3.0f - 2.0f * t);
                soilFactor = 1.0f - 0.30f * smooth;
                return Lerp(-nearestDepth, 0.38f, smooth);
            }
            if (d < 4.50f)
            {
                float t = (d - 2.55f) / (4.50f - 2.55f);
                float smooth = t * t * (3.0f - 2.0f * t);
                soilFactor = 0.70f * (1.0f - smooth);
                return Lerp(0.38f, 0f, smooth);
            }

            return 0f;
        }

        private static float EvaluateCraters(float x, float z, out float soilFactor)
        {
            soilFactor = 0f;
            float totalDelta = 0f;

            for (int i = 0; i < ShellCraters.Length; i++)
            {
                ShellCrater c = ShellCraters[i];
                float outer = c.RadiusMeters * 1.40f;
                float dx = x - c.CenterX;
                if (dx < -outer || dx > outer) continue;
                float dz = z - c.CenterZ;
                if (dz < -outer || dz > outer) continue;

                float distSq = dx * dx + dz * dz;
                if (distSq >= outer * outer) continue;

                float r = (float)Math.Sqrt(distSq) / c.RadiusMeters;
                if (r < 0.88f)
                {
                    float u = r / 0.88f;
                    float bowl = 1.0f - u * u;
                    totalDelta -= c.DepthMeters * bowl;
                    soilFactor = Math.Max(soilFactor, 0.95f);
                }
                else if (r < 1.40f)
                {
                    float u = (r - 0.88f) / 0.52f;
                    float rim = (float)Math.Sin(u * Math.PI);
                    totalDelta += c.DepthMeters * 0.24f * rim;
                    soilFactor = Math.Max(soilFactor, 0.75f * (1.0f - u));
                }
            }

            return totalDelta;
        }

        private static TrenchSegment[] BuildTrenchNetwork()
        {
            // 6 zigzag defensive trench lines surrounding all 3 historical sectors
            return new TrenchSegment[]
            {
                // Sector 1: Khalkhin Ford eastern bluff overlook zigzag (X ~ 430..446, Z ~ 546..654)
                new TrenchSegment(432f, 546f, 444f, 564f, 1.35f, "sector_khalkhin_ford"),
                new TrenchSegment(444f, 564f, 431f, 582f, 1.35f, "sector_khalkhin_ford"),
                new TrenchSegment(431f, 582f, 445f, 600f, 1.35f, "sector_khalkhin_ford"),
                new TrenchSegment(445f, 600f, 432f, 618f, 1.35f, "sector_khalkhin_ford"),
                new TrenchSegment(432f, 618f, 445f, 636f, 1.35f, "sector_khalkhin_ford"),
                new TrenchSegment(445f, 636f, 433f, 654f, 1.35f, "sector_khalkhin_ford"),

                // Sector 1: Khalkhin Ford western bridgehead zigzag (X ~ 320..334, Z ~ 558..642)
                new TrenchSegment(333f, 558f, 321f, 575f, 1.25f, "sector_khalkhin_ford"),
                new TrenchSegment(321f, 575f, 334f, 592f, 1.25f, "sector_khalkhin_ford"),
                new TrenchSegment(334f, 592f, 321f, 609f, 1.25f, "sector_khalkhin_ford"),
                new TrenchSegment(321f, 609f, 333f, 626f, 1.25f, "sector_khalkhin_ford"),
                new TrenchSegment(333f, 626f, 322f, 642f, 1.25f, "sector_khalkhin_ford"),

                // Sector 2: Bain Tsagan Heights SW crest defense zigzag (X ~ 522..618, Z ~ 702..726)
                new TrenchSegment(522f, 718f, 538f, 704f, 1.45f, "sector_bain_tsagan"),
                new TrenchSegment(538f, 704f, 554f, 717f, 1.45f, "sector_bain_tsagan"),
                new TrenchSegment(554f, 717f, 570f, 703f, 1.45f, "sector_bain_tsagan"),
                new TrenchSegment(570f, 703f, 586f, 716f, 1.45f, "sector_bain_tsagan"),
                new TrenchSegment(586f, 716f, 602f, 704f, 1.45f, "sector_bain_tsagan"),
                new TrenchSegment(602f, 704f, 618f, 718f, 1.45f, "sector_bain_tsagan"),

                // Sector 2: Bain Tsagan Heights NE reverse-slope zigzag (X ~ 544..636, Z ~ 798..816)
                new TrenchSegment(544f, 802f, 562f, 815f, 1.40f, "sector_bain_tsagan"),
                new TrenchSegment(562f, 815f, 580f, 801f, 1.40f, "sector_bain_tsagan"),
                new TrenchSegment(580f, 801f, 598f, 815f, 1.40f, "sector_bain_tsagan"),
                new TrenchSegment(598f, 815f, 616f, 802f, 1.40f, "sector_bain_tsagan"),
                new TrenchSegment(616f, 802f, 634f, 814f, 1.40f, "sector_bain_tsagan"),

                // Sector 3: Nomonhan Dunes western forward line zigzag (X ~ 782..798, Z ~ 488..592)
                new TrenchSegment(796f, 488f, 783f, 506f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(783f, 506f, 797f, 524f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(797f, 524f, 783f, 542f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(783f, 542f, 797f, 560f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(797f, 560f, 784f, 578f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(784f, 578f, 796f, 594f, 1.30f, "sector_nomonhan_dunes"),

                // Sector 3: Nomonhan Dunes eastern support line zigzag (X ~ 878..894, Z ~ 496..584)
                new TrenchSegment(880f, 496f, 893f, 514f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(893f, 514f, 879f, 532f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(879f, 532f, 893f, 550f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(893f, 550f, 880f, 568f, 1.30f, "sector_nomonhan_dunes"),
                new TrenchSegment(880f, 568f, 892f, 584f, 1.30f, "sector_nomonhan_dunes")
            };
        }

        private static ShellCrater[] BuildShellCraters()
        {
            // Deterministic artillery bombardment clusters around all 3 sectors
            return new ShellCrater[]
            {
                // Khalkhin Ford artillery cluster
                new ShellCrater(456f, 574f, 5.2f, 1.35f),
                new ShellCrater(463f, 612f, 4.4f, 1.15f),
                new ShellCrater(449f, 642f, 5.8f, 1.45f),
                new ShellCrater(312f, 586f, 4.8f, 1.20f),
                new ShellCrater(306f, 619f, 5.5f, 1.35f),
                new ShellCrater(472f, 592f, 3.9f, 0.95f),
                new ShellCrater(342f, 542f, 4.6f, 1.10f),
                new ShellCrater(422f, 668f, 5.0f, 1.25f),

                // Bain Tsagan Heights intense Soviet/IJA shelling cluster
                new ShellCrater(548f, 742f, 6.0f, 1.55f),
                new ShellCrater(612f, 748f, 5.4f, 1.40f),
                new ShellCrater(566f, 784f, 4.9f, 1.25f),
                new ShellCrater(604f, 779f, 5.7f, 1.50f),
                new ShellCrater(528f, 762f, 4.5f, 1.15f),
                new ShellCrater(632f, 756f, 5.2f, 1.30f),
                new ShellCrater(574f, 688f, 6.2f, 1.60f),
                new ShellCrater(592f, 830f, 5.1f, 1.30f),
                new ShellCrater(512f, 734f, 4.3f, 1.05f),
                new ShellCrater(646f, 788f, 4.7f, 1.20f),

                // Nomonhan Sand Dunes howitzer & aerial bomb craters
                new ShellCrater(812f, 522f, 5.6f, 1.40f),
                new ShellCrater(864f, 558f, 5.9f, 1.48f),
                new ShellCrater(826f, 574f, 4.6f, 1.15f),
                new ShellCrater(856f, 514f, 5.1f, 1.30f),
                new ShellCrater(768f, 536f, 6.1f, 1.55f),
                new ShellCrater(906f, 542f, 5.3f, 1.32f),
                new ShellCrater(836f, 482f, 4.8f, 1.20f),
                new ShellCrater(848f, 604f, 5.4f, 1.35f),
                new ShellCrater(798f, 612f, 4.2f, 1.05f),
                new ShellCrater(874f, 476f, 4.9f, 1.22f)
            };
        }

        private static float DistanceToSegmentSquared(float px, float pz, float ax, float az, float bx, float bz)
        {
            float vx = bx - ax;
            float vz = bz - az;
            float wx = px - ax;
            float wz = pz - az;

            float lenSq = vx * vx + vz * vz;
            float t = (lenSq > 1e-6f) ? Clamp01((wx * vx + wz * vz) / lenSq) : 0f;
            float cx = ax + t * vx;
            float cz = az + t * vz;
            float dx = px - cx;
            float dz = pz - cz;
            return dx * dx + dz * dz;
        }

        private static float Fbm2D(float x, float z, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1.0f;
            float norm = 0f;

            for (int i = 0; i < octaves; i++)
            {
                sum += amp * ValueNoise2D(x * freq, z * freq);
                norm += amp;
                freq *= 2.03f;
                amp *= 0.5f;
            }

            return (norm > 0f) ? (sum / norm) : 0.5f;
        }

        private static float ValueNoise2D(float x, float z)
        {
            int ix = (int)Math.Floor(x);
            int iz = (int)Math.Floor(z);
            float fx = x - ix;
            float fz = z - iz;

            float ux = fx * fx * (3.0f - 2.0f * fx);
            float uz = fz * fz * (3.0f - 2.0f * fz);

            float v00 = Hash2D(ix, iz);
            float v10 = Hash2D(ix + 1, iz);
            float v01 = Hash2D(ix, iz + 1);
            float v11 = Hash2D(ix + 1, iz + 1);

            float a = Lerp(v00, v10, ux);
            float b = Lerp(v01, v11, ux);
            return Lerp(a, b, uz);
        }

        private static float Hash2D(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263 + 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h = h ^ (h >> 16);
                return (h & 0x00FFFFFFu) / 16777215.0f;
            }
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            if (Math.Abs(edge1 - edge0) < 1e-6f) return (x >= edge1) ? 1f : 0f;
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3.0f - 2.0f * t);
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
