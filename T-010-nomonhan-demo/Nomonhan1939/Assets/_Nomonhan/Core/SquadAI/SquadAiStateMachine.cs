namespace Nomonhan.Core
{
    public struct SquadContext
    {
        public SquadOrderType ActiveOrder;
        public Vec3 LeaderPosition;
        public Vec3 OrderTargetPosition;
        public Vec3 CurrentPosition;
        public bool HasVisibleEnemy;
        public float NearestEnemyDistance;
        public float SuppressionLevel;
        public bool HasNearbyCover;
    }

    public sealed class SquadAiStateMachine
    {
        public const float PinnedSuppressionThreshold = 0.70f;
        public const float ModerateSuppressionThreshold = 0.35f;
        public const float EffectiveEngagementRangeMeters = 150.0f;
        public const float LeaderFormationLeashMeters = 18.0f;

        public SquadAiState CurrentState { get; private set; }

        public SquadAiStateMachine(SquadAiState initialState = SquadAiState.Idle)
        {
            CurrentState = initialState;
        }

        public SquadAiState Evaluate(SquadContext ctx)
        {
            bool enemyInEffectiveRange =
                ctx.HasVisibleEnemy &&
                (ctx.NearestEnemyDistance <= 0f || ctx.NearestEnemyDistance <= EffectiveEngagementRangeMeters);

            switch (ctx.ActiveOrder)
            {
                case SquadOrderType.HoldPosition:
                    if (enemyInEffectiveRange && !ctx.HasNearbyCover)
                    {
                        CurrentState = SquadAiState.Engaging;
                    }
                    else
                    {
                        CurrentState = SquadAiState.HoldingCover;
                    }
                    break;

                case SquadOrderType.AttackTarget:
                    if (enemyInEffectiveRange)
                    {
                        CurrentState = SquadAiState.Engaging;
                    }
                    else
                    {
                        CurrentState = SquadAiState.Advancing;
                    }
                    break;

                case SquadOrderType.FollowLeader:
                default:
                    float distToLeader = Vec3.Distance(ctx.CurrentPosition, ctx.LeaderPosition);
                    if (enemyInEffectiveRange && distToLeader <= LeaderFormationLeashMeters)
                    {
                        CurrentState = SquadAiState.Engaging;
                    }

                    else
                    {
                        CurrentState = SquadAiState.Following;
                    }
                    break;
            }

            return CurrentState;
        }
    }
}
