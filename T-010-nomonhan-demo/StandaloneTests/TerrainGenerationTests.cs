using System;
using Nomonhan.TerrainArt;

namespace Nomonhan.Tests.Standalone
{
    public class TerrainGenerationTests
    {
        [NomonhanTest("M2: Verifies Khalkhin Gol ford, steppe, dunes, and Bain Tsagan heights elevation ordering")]
        public static void TestKeySectorAltitudeOrdering()
        {
            float fordBed = NomonhanHeightmapMath.SampleHeightMeters(
                NomonhanHeightmapMath.KhalkhinFordX,
                NomonhanHeightmapMath.KhalkhinFordZ); // (380, 600)

            float steppe = NomonhanHeightmapMath.SampleHeightMeters(
                NomonhanHeightmapMath.SteppeBaselineSampleX,
                NomonhanHeightmapMath.SteppeBaselineSampleZ); // (160, 600)

            float dunes = NomonhanHeightmapMath.SampleHeightMeters(
                NomonhanHeightmapMath.NomonhanDunesX,
                NomonhanHeightmapMath.NomonhanDunesZ); // (840, 540)

            float bainTsagan = NomonhanHeightmapMath.SampleHeightMeters(
                NomonhanHeightmapMath.BainTsaganX,
                NomonhanHeightmapMath.BainTsaganZ); // (580, 760)

            // Verify ford riverbed altitude < steppe baseline < dunes < Bain Tsagan heights
            Assert.Less(fordBed, steppe, "Khalkhin Gol ford riverbed must be lower than western steppe baseline");
            Assert.Less(steppe, dunes, "Steppe baseline must be lower than Nomonhan Dunes");
            Assert.Less(dunes, bainTsagan, "Nomonhan Dunes must be lower than Bain Tsagan Heights");

            // Verify dunes are within [24m, 44m]
            Assert.IsTrue(dunes >= 24f && dunes <= 44f,
                string.Format("Nomonhan Dunes height ({0}m) must be within [24m, 44m]", dunes));

            // Verify Bain Tsagan Heights are within [45m, 62m]
            Assert.IsTrue(bainTsagan >= 45f && bainTsagan <= 62f,
                string.Format("Bain Tsagan Heights ({0}m) must be within [45m, 62m]", bainTsagan));
        }

        [NomonhanTest("M2: Verifies river centerline remains in [340, 420] and eastern bluff is higher than western bank")]
        public static void TestRiverCenterlineAndBanks()
        {
            // Centerline meandering must stay within [340, 420] along entire 1200m length
            for (float z = 0f; z <= NomonhanHeightmapMath.TerrainLengthMeters; z += 15f)
            {
                float cx = NomonhanHeightmapMath.GetRiverCenterX(z);
                Assert.IsTrue(cx >= 340f && cx <= 420f,
                    string.Format("River centerline X ({0}) at Z={1} must stay within [340, 420]", cx, z));
            }

            // At the Ford (Z = 600), centerline must pass through exact X = 380
            float fordCenterX = NomonhanHeightmapMath.GetRiverCenterX(NomonhanHeightmapMath.KhalkhinFordZ);
            Assert.AreEqual(380f, fordCenterX, 0.05f, "River centerline at ford Z=600 must be 380m");

            // Compare eastern bluff vs western bank near the ford
            float westBankHeight = NomonhanHeightmapMath.SampleHeightMeters(330f, 600f);
            float eastBluffHeight = NomonhanHeightmapMath.SampleHeightMeters(430f, 600f);

            Assert.Greater(eastBluffHeight, westBankHeight,
                string.Format("Eastern tactical bluff ({0}m) must be higher than western bank ({1}m)",
                    eastBluffHeight, westBankHeight));
        }

        [NomonhanTest("M2: Verifies trench network and shell crater carving structures")]
        public static void TestTrenchAndCraterCarving()
        {
            var trenches = NomonhanHeightmapMath.GetTrenchSegments();
            Assert.IsNotNull(trenches, "Trench segment array must not be null");
            Assert.IsTrue(trenches.Length >= 4, "Must have at least 4 historical trench segments");

            var craters = NomonhanHeightmapMath.GetShellCraters();
            Assert.IsNotNull(craters, "Shell crater array must not be null");
            Assert.IsTrue(craters.Length >= 4, "Must have at least 4 historical shell craters");

            // Verify crater depth and geometry
            for (int i = 0; i < craters.Length; i++)
            {
                Assert.Greater(craters[i].RadiusMeters, 0f, "Crater radius must be positive");
                Assert.Greater(craters[i].DepthMeters, 0f, "Crater depth must be positive");
            }
        }

        [NomonhanTest("M2: Verifies 4-layer splat weights sum to 1.0f across varied battlefield coordinates")]
        public static void TestSplatWeightsNormalization()
        {
            float[] sampleXs = new float[] { 0f, 160f, 380f, 430f, 580f, 840f, 1200f };
            float[] sampleZs = new float[] { 0f, 200f, 600f, 760f, 540f, 1100f, 1200f };

            for (int i = 0; i < sampleXs.Length; i++)
            {
                float x = sampleXs[i];
                float z = sampleZs[i];
                var weights = NomonhanHeightmapMath.SampleSplatWeights(x, z);

                Assert.AreEqual(1.0f, weights.Sum, 0.001f,
                    string.Format("Splat weights at ({0}, {1}) must sum to 1.0f", x, z));

                Assert.IsTrue(weights.DrySteppeGrass >= 0f, "Dry grass weight must be >= 0");
                Assert.IsTrue(weights.NomonhanSand >= 0f, "Sand weight must be >= 0");
                Assert.IsTrue(weights.TrenchEarth >= 0f, "Trench earth weight must be >= 0");
                Assert.IsTrue(weights.RiverPebbles >= 0f, "River pebbles weight must be >= 0");
            }

            // Riverbed must have dominant or high river pebbles
            var fordWeights = NomonhanHeightmapMath.SampleSplatWeights(380f, 600f);
            Assert.Greater(fordWeights.RiverPebbles, 0.25f, "Ford riverbed must feature significant river pebble splatting");

            // Nomonhan dunes must feature significant sand
            var duneWeights = NomonhanHeightmapMath.SampleSplatWeights(840f, 540f);
            Assert.Greater(duneWeights.NomonhanSand, 0.25f, "Nomonhan dunes must feature significant sand splatting");
        }

        [NomonhanTest("M2: Verifies normalized height mapping in [0, 1]")]
        public static void TestNormalizedHeightMapping()
        {
            float h00 = NomonhanHeightmapMath.SampleNormalizedHeight(0f, 0f);
            float hFord = NomonhanHeightmapMath.SampleNormalizedHeight(380f / 1200f, 600f / 1200f);
            float hHeights = NomonhanHeightmapMath.SampleNormalizedHeight(580f / 1200f, 760f / 1200f);

            Assert.IsTrue(h00 >= 0f && h00 <= 1f, "Normalized height must be in [0, 1]");
            Assert.IsTrue(hFord >= 0f && hFord <= 1f, "Normalized height must be in [0, 1]");
            Assert.IsTrue(hHeights >= 0f && hHeights <= 1f, "Normalized height must be in [0, 1]");
            Assert.Greater(hHeights, hFord, "Heights normalized value must be greater than ford normalized value");
        }
    }
}
