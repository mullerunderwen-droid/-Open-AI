using System;

namespace Nomonhan.Core
{
    public struct ProjectileState
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public float DragCoefficient;
        public float Gravity;
        public float CaliberMm;
        public float ElapsedTime;
        public bool IsActive;

        public ProjectileState(
            Vec3 position,
            Vec3 velocity,
            float dragCoefficient = 0.0015f,
            float gravity = 9.81f,
            float caliberMm = 7.62f,
            float elapsedTime = 0f,
            bool isActive = true)
        {
            Position = position;
            Velocity = velocity;
            DragCoefficient = dragCoefficient;
            Gravity = gravity;
            CaliberMm = caliberMm;
            ElapsedTime = elapsedTime;
            IsActive = isActive;
        }
    }

    public struct BallisticStepResult
    {
        public Vec3 PreviousPosition;
        public Vec3 NewPosition;
        public Vec3 NewVelocity;
        public float SpeedMs;
        public float DropMeters;
        public ProjectileState NextState;
    }

    public interface IBallisticsSolver
    {
        BallisticStepResult Step(ProjectileState state, float dt);
        float ComputeSuppressionDelta(float missDistanceMeters, float caliberMm, bool inCover);
        float DecaySuppression(float currentSuppression, float dt, bool underFire);
    }

    public sealed class BallisticsSolver : IBallisticsSolver
    {
        public const float DefaultGravityMs2 = 9.81f;
        public const float MaxSuppressionRadiusMeters = 8.0f;
        public const float CoverSuppressionMultiplier = 0.45f;
        public const float DefaultSuppressionDecayPerSecond = 0.25f;
        public const float MaxProjectileLifetimeSeconds = 30.0f;
        public const float MinActiveSpeedMs = 0.5f;

        public BallisticStepResult Step(ProjectileState state, float dt)
        {
            if (dt <= 0f || (!state.IsActive && state.ElapsedTime > 0f))
            {
                return new BallisticStepResult
                {
                    PreviousPosition = state.Position,
                    NewPosition = state.Position,
                    NewVelocity = state.Velocity,
                    SpeedMs = state.Velocity.Magnitude,
                    DropMeters = 0f,
                    NextState = state
                };
            }

            float gravity = Math.Abs(state.Gravity) > 1e-5f ? Math.Abs(state.Gravity) : DefaultGravityMs2;
            float drag = state.DragCoefficient > 0f ? state.DragCoefficient : 0f;
            float currentSpeed = state.Velocity.Magnitude;

            // Unconditionally stable linear + quadratic air drag damping
            float dragDenominator = 1f + drag * (1f + 0.1f * currentSpeed) * dt;
            Vec3 draggedVelocity = state.Velocity / dragDenominator;

            // Apply downward gravity along -Y
            Vec3 newVelocity = new Vec3(
                draggedVelocity.X,
                draggedVelocity.Y - gravity * dt,
                draggedVelocity.Z);

            // Trapezoidal position integration for accurate parabolic drop
            Vec3 averageVelocity = (state.Velocity + newVelocity) * 0.5f;
            Vec3 newPosition = state.Position + averageVelocity * dt;

            float newSpeed = newVelocity.Magnitude;
            float nextElapsed = state.ElapsedTime + dt;
            float heightDelta = state.Position.Y - newPosition.Y;
            float gravityDrop = 0.5f * gravity * dt * dt;
            float dropMeters = heightDelta > gravityDrop ? heightDelta : gravityDrop;

            ProjectileState nextState = state;
            nextState.Position = newPosition;
            nextState.Velocity = newVelocity;
            nextState.Gravity = gravity;
            nextState.ElapsedTime = nextElapsed;
            nextState.IsActive = newSpeed >= MinActiveSpeedMs && nextElapsed < MaxProjectileLifetimeSeconds;

            return new BallisticStepResult
            {
                PreviousPosition = state.Position,
                NewPosition = newPosition,
                NewVelocity = newVelocity,
                SpeedMs = newSpeed,
                DropMeters = dropMeters,
                NextState = nextState
            };
        }

        public float ComputeSuppressionDelta(float missDistanceMeters, float caliberMm, bool inCover)
        {
            if (missDistanceMeters >= MaxSuppressionRadiusMeters)
            {
                return 0f;
            }

            float clampedDist = missDistanceMeters < 0f ? 0f : missDistanceMeters;
            float proximity = 1f - (clampedDist / MaxSuppressionRadiusMeters);

            float effectiveCaliber = caliberMm > 0f ? caliberMm : 7.62f;
            float caliberFactor = Clamp01(0.22f + effectiveCaliber * 0.01f);

            float openSuppression = Clamp01(proximity * caliberFactor);
            float finalSuppression = inCover
                ? openSuppression * CoverSuppressionMultiplier
                : openSuppression;

            return Clamp01(finalSuppression);
        }

        public float DecaySuppression(float currentSuppression, float dt, bool underFire)
        {
            float clamped = Clamp01(currentSuppression);
            if (underFire || dt <= 0f)
            {
                return clamped;
            }

            return Clamp01(clamped - DefaultSuppressionDecayPerSecond * dt);
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
