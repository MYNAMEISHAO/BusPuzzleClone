using UnityEngine;

namespace BusPuzzle3D
{
    // One instance per Human; owns all transient jump data, including anticipation.
    public sealed class JumpState : IHumanState
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker TickMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.Tick");
#endif
        private CarMagnet magnet;
        private HumanBoardingMotion motion;
        private bool finalJump;
        private bool prepared;

        public override bool RequiresSimulation => true;
        public override bool CanEnter => prepared;
        public float Progress => motion.Progress;
        public float FlightProgress => motion.FlightProgress;
        public float AnticipationWeight => motion.AnticipationWeight;

        internal void Prepare(TileHuman human, CarMagnet destination)
        {
            magnet = destination;
            // Capture velocity before RunState.Exit stops the movement motor.
            motion = human.BuildJumpMotion(destination, out finalJump);
            prepared = true;
        }

        public override void Enter(TileHuman human)
        {
            human.EnterJumpBody(finalJump);
        }

        public override void Tick(TileHuman human)
        {
#if ENABLE_PROFILER
            using var scope = TickMarker.Auto();
#endif
            if (!prepared || !human.CanContinueBoarding(magnet))
            {
                human.CancelBoarding();
                return;
            }
            motion.Advance(GameSpeed.FixedDeltaTime);
            motion.Evaluate(magnet.Destination, human.MinBoardingScale, out Vector3 position, out Vector3 scale);
            human.transform.position = position;
            human.transform.localScale = scale;
            human.UpdateJumpShadow();
            if (motion.Complete) human.CompleteBoarding();
        }

        public override void Exit(TileHuman human)
        {
            if (prepared)
            {
                if (!human.HasBoarded) human.transform.position = motion.StartPosition;
                human.RestoreBoardingBody(motion.StartScale);
            }
            magnet = null;
            motion = default;
            finalJump = false;
            prepared = false;
        }
    }
}
