using System;
using Nomonhan.Core;

namespace Nomonhan.Tests.Standalone
{
    public class BallisticsTests
    {
        [NomonhanTest("Verifies that BallisticsSolver.Step applies gravity causing downward vertical drop (NewPosition.Y < PreviousPosition.Y)")]
        public void TestGravityDrop()
        {
            var solver = new BallisticsSolver();
            var state = new ProjectileState
            {
                Position = new Vec3(0f, 100f, 0f),
                Velocity = new Vec3(500f, 0f, 0f),
                DragCoefficient = 0.0005f,
                Gravity = 9.81f,
                CaliberMm = 7.62f,
                ElapsedTime = 0f,
                IsActive = true
            };

            float dt = 0.2f;
            BallisticStepResult result = solver.Step(state, dt);

            Assert.AreEqual(state.Position.X, result.PreviousPosition.X, 0.001f, "Previous position X should match initial");
            Assert.AreEqual(state.Position.Y, result.PreviousPosition.Y, 0.001f, "Previous position Y should match initial");
            Assert.AreEqual(state.Position.Z, result.PreviousPosition.Z, 0.001f, "Previous position Z should match initial");

            Assert.Less(result.NewPosition.Y, result.PreviousPosition.Y, "New position Y must be lower than previous due to gravity drop");
            Assert.Greater(result.DropMeters, 0f, "DropMeters must be positive under standard downward gravity");
            Assert.Less(result.NewVelocity.Y, 0f, "Vertical velocity must become negative downward");
            Assert.IsTrue(result.NextState.IsActive, "Projectile should remain active after first step");
            Assert.AreEqual(dt, result.NextState.ElapsedTime, 0.001f, "Elapsed time in NextState should increment by dt");
        }

        [NomonhanTest("Verifies that aerodynamic drag reduces projectile speed over time (SpeedMs < initial)")]
        public void TestAirDragVelocityReduction()
        {
            var solver = new BallisticsSolver();
            float initialSpeed = 820f; // Typical high-velocity rifle round (Type 38 or Mosin-Nagant)
            var state = new ProjectileState
            {
                Position = new Vec3(0f, 50f, 0f),
                Velocity = new Vec3(initialSpeed, 0f, 0f),
                DragCoefficient = 0.002f, // Positive drag coefficient
                Gravity = 9.81f,
                CaliberMm = 7.62f,
                ElapsedTime = 0f,
                IsActive = true
            };

            float dt = 0.5f;
            BallisticStepResult result = solver.Step(state, dt);

            Assert.Less(result.SpeedMs, initialSpeed, "SpeedMs after time step must be less than initial muzzle velocity due to drag");
            Assert.Less(result.NewVelocity.Magnitude, initialSpeed, "Magnitude of NewVelocity must decrease due to air drag");
            Assert.Greater(result.SpeedMs, 0f, "SpeedMs must remain positive");
        }

        [NomonhanTest("Verifies near-miss suppression delta is significantly higher in the open than when in cover")]
        public void TestNearMissSuppressionOpenVsCover()
        {
            var solver = new BallisticsSolver();
            float missDistance = 2.5f; // within 8m near-miss cone
            float caliberMm = 7.62f;

            float suppressionOpen = solver.ComputeSuppressionDelta(missDistance, caliberMm, inCover: false);
            float suppressionCover = solver.ComputeSuppressionDelta(missDistance, caliberMm, inCover: true);

            Assert.Greater(suppressionOpen, 0f, "Suppression delta in the open must be positive for near misses");
            Assert.Greater(suppressionCover, 0f, "Suppression delta in cover must be positive for near misses");
            Assert.Greater(suppressionOpen, suppressionCover, "Suppression in the open must exceed suppression in cover (expected ~0.45x cover factor)");

            // Cover ratio check: in cover should be approximately 0.45x of open
            float ratio = suppressionCover / suppressionOpen;
            Assert.LessOrEqual(ratio, 0.60f, "Cover suppression ratio should reflect cover mitigation");
        }

        [NomonhanTest("Verifies suppression delta is 0 for near-misses beyond 8 meters")]
        public void TestSuppressionZeroBeyondEightMeters()
        {
            var solver = new BallisticsSolver();
            float missDistanceAtBoundary = 8.01f;
            float missDistanceFar = 15.0f;
            float caliberMm = 12.7f;

            float suppAtBoundary = solver.ComputeSuppressionDelta(missDistanceAtBoundary, caliberMm, inCover: false);
            float suppFar = solver.ComputeSuppressionDelta(missDistanceFar, caliberMm, inCover: false);

            Assert.AreEqual(0f, suppAtBoundary, 0.0001f, "Suppression must be 0 for miss distance >= 8m");
            Assert.AreEqual(0f, suppFar, 0.0001f, "Suppression must be 0 for far miss distance");
        }

        [NomonhanTest("Verifies suppression decay over time when not under fire and persistence when under fire")]
        public void TestSuppressionDecay()
        {
            var solver = new BallisticsSolver();
            float initialSuppression = 0.85f;
            float dt = 1.0f;

            // When under fire, suppression should not decay
            float underFireSuppression = solver.DecaySuppression(initialSuppression, dt, underFire: true);
            Assert.GreaterOrEqual(underFireSuppression, initialSuppression - 0.001f, "Suppression should not decay while under fire");

            // When not under fire, suppression should decay towards 0
            float decayedSuppression = solver.DecaySuppression(initialSuppression, dt, underFire: false);
            Assert.Less(decayedSuppression, initialSuppression, "Suppression must decay when not under fire");
            Assert.GreaterOrEqual(decayedSuppression, 0f, "Suppression must not drop below 0");

            // Long elapsed time should clamp cleanly to 0
            float fullyDecayed = solver.DecaySuppression(initialSuppression, 60.0f, underFire: false);
            Assert.AreEqual(0f, fullyDecayed, 0.001f, "Suppression must clamp to 0 after extended calm period");
        }
    }
}
