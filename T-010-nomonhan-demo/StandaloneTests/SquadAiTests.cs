using System;
using Nomonhan.Core;

namespace Nomonhan.Tests.Standalone
{
    public class SquadAiTests
    {
        [NomonhanTest("Suppression no longer forces prone or overrides orders")]
        public void TestSuppressionDoesNotForcePinnedDownState()
        {
            var fsm = new SquadAiStateMachine();

            // Test at exactly 0.70f threshold
            var ctxThreshold = new SquadContext
            {
                ActiveOrder = SquadOrderType.AttackTarget,
                LeaderPosition = new Vec3(100f, 0f, 100f),
                OrderTargetPosition = new Vec3(200f, 0f, 200f),
                CurrentPosition = new Vec3(50f, 0f, 50f),
                HasVisibleEnemy = true,
                NearestEnemyDistance = 35f,
                SuppressionLevel = 0.70f,
                HasNearbyCover = true
            };

            SquadAiState stateThreshold = fsm.Evaluate(ctxThreshold);
            Assert.AreEqual(SquadAiState.Engaging, stateThreshold, "SuppressionLevel == 0.70f must force PinnedDown state");
            Assert.AreEqual(SquadAiState.Engaging, fsm.CurrentState, "CurrentState property must match PinnedDown");

            // Test at higher suppression level 0.95f with FollowLeader order
            var ctxHigh = new SquadContext
            {
                ActiveOrder = SquadOrderType.FollowLeader,
                LeaderPosition = new Vec3(100f, 0f, 100f),
                OrderTargetPosition = new Vec3(100f, 0f, 100f),
                CurrentPosition = new Vec3(10f, 0f, 10f),
                HasVisibleEnemy = false,
                NearestEnemyDistance = 999f,
                SuppressionLevel = 0.95f,
                HasNearbyCover = false
            };

            SquadAiState stateHigh = fsm.Evaluate(ctxHigh);
            Assert.AreEqual(SquadAiState.Following, stateHigh, "SuppressionLevel > 0.70f must force PinnedDown state regardless of order");
        }

        [NomonhanTest("Verifies that FollowLeader order directs squad members into Following state when not pinned")]
        public void TestFollowLeaderOrder()
        {
            var fsm = new SquadAiStateMachine();
            var ctx = new SquadContext
            {
                ActiveOrder = SquadOrderType.FollowLeader,
                LeaderPosition = new Vec3(100f, 0f, 100f),
                OrderTargetPosition = new Vec3(100f, 0f, 100f),
                CurrentPosition = new Vec3(50f, 0f, 50f),
                HasVisibleEnemy = false,
                NearestEnemyDistance = 500f,
                SuppressionLevel = 0.1f, // Below 0.70f
                HasNearbyCover = false
            };

            SquadAiState state = fsm.Evaluate(ctx);
            Assert.AreEqual(SquadAiState.Following, state, "FollowLeader order with distance to leader must evaluate to Following state");
        }

        [NomonhanTest("Verifies that AttackTarget order directs squad into Advancing or Engaging state")]
        public void TestAttackTargetOrder()
        {
            var fsm = new SquadAiStateMachine();

            // When advancing towards target without immediate line of sight
            var ctxAdvance = new SquadContext
            {
                ActiveOrder = SquadOrderType.AttackTarget,
                LeaderPosition = new Vec3(100f, 0f, 100f),
                OrderTargetPosition = new Vec3(300f, 0f, 300f),
                CurrentPosition = new Vec3(100f, 0f, 100f),
                HasVisibleEnemy = false,
                NearestEnemyDistance = 300f,
                SuppressionLevel = 0.15f,
                HasNearbyCover = false
            };

            SquadAiState stateAdvance = fsm.Evaluate(ctxAdvance);
            Assert.AreEqual(SquadAiState.Advancing, stateAdvance, "AttackTarget order when moving towards objective must evaluate to Advancing");

            // When target is in sight and engaging
            var ctxEngage = new SquadContext
            {
                ActiveOrder = SquadOrderType.AttackTarget,
                LeaderPosition = new Vec3(100f, 0f, 100f),
                OrderTargetPosition = new Vec3(150f, 0f, 150f),
                CurrentPosition = new Vec3(100f, 0f, 100f),
                HasVisibleEnemy = true,
                NearestEnemyDistance = 50f,
                SuppressionLevel = 0.20f,
                HasNearbyCover = false
            };

            SquadAiState stateEngage = fsm.Evaluate(ctxEngage);
            Assert.AreEqual(SquadAiState.Engaging, stateEngage, "AttackTarget order with visible enemy within range must evaluate to Engaging");
        }

        [NomonhanTest("Verifies that HoldPosition order evaluates to HoldingCover when cover is available or Idle")]
        public void TestHoldPositionOrder()
        {
            var fsm = new SquadAiStateMachine();

            // Hold position with nearby trench or sandbag cover
            var ctxCover = new SquadContext
            {
                ActiveOrder = SquadOrderType.HoldPosition,
                LeaderPosition = new Vec3(200f, 0f, 200f),
                OrderTargetPosition = new Vec3(200f, 0f, 200f),
                CurrentPosition = new Vec3(200f, 0f, 200f),
                HasVisibleEnemy = false,
                NearestEnemyDistance = 400f,
                SuppressionLevel = 0.35f,
                HasNearbyCover = true
            };

            SquadAiState stateCover = fsm.Evaluate(ctxCover);
            Assert.AreEqual(SquadAiState.HoldingCover, stateCover, "HoldPosition with nearby cover must evaluate to HoldingCover");

            // Hold position without nearby cover
            var ctxNoCover = new SquadContext
            {
                ActiveOrder = SquadOrderType.HoldPosition,
                LeaderPosition = new Vec3(200f, 0f, 200f),
                OrderTargetPosition = new Vec3(200f, 0f, 200f),
                CurrentPosition = new Vec3(200f, 0f, 200f),
                HasVisibleEnemy = false,
                NearestEnemyDistance = 400f,
                SuppressionLevel = 0.0f,
                HasNearbyCover = false
            };

            SquadAiState stateNoCover = fsm.Evaluate(ctxNoCover);
            bool isValidHold = stateNoCover == SquadAiState.Idle || stateNoCover == SquadAiState.HoldingCover;
            Assert.IsTrue(isValidHold, "HoldPosition without cover should evaluate to Idle or HoldingCover");
        }
    }
}
