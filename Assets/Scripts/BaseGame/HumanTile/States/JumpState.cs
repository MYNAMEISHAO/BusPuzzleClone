using UnityEngine;

namespace BusPuzzle3D
{
    // One instance per Human; owns all transient jump data, including anticipation.
    public sealed partial class JumpState : IHumanState
    {
        public override void EnterAnimation(HumanVisual visual) => visual.EnterAnimatedState(!finalJump && !IsRevealJump);
        public override void TickAnimation(HumanVisual visual, float dt) => visual.TickMovingAnimation(dt);
        public override HumanAnimationBehavior AnimationBehavior(TileHuman human) => finalJump || IsRevealJump ? HumanAnimationBehavior.FinalBoarding : HumanAnimationBehavior.Boarding;
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker TickMarker = new Unity.Profiling.ProfilerMarker("Human.Boarding.Tick");
#endif
        private CarMagnet magnet;
        private HumanBoardingMotion motion;
        private bool finalJump;
        private bool prepared;

        public override bool RequiresSimulation => true;
        public override bool BlocksNavigation => IsRevealJump;
        public override bool CanEnter => prepared;
        public float Progress => motion.Progress;
        public float FlightProgress => motion.FlightProgress;
        public float AnticipationWeight => motion.AnticipationWeight;

        internal bool TryPrepare(TileHuman human, CarMagnet destination)
        {
            if (!human.isActiveAndEnabled || human.HasBoarded || human.IsBoarding || human.Movement == null
                || destination == null || !destination.isActiveAndEnabled
                || !HasValidReservation(human) || destination.Owner != human.TargetCar
                || !human.IsWithinBoardingRange(destination)) return false;

            magnet = destination;
            // Capture velocity before RunState.Exit stops the movement motor.
            float speed = human.BoardingEntrySpeed;
            Vector2 heights = human.BoardingJumpHeights;
            Vector2 durations = human.BoardingFlightDurations;
            float blend = Mathf.Clamp01(speed / Mathf.Max(.1f, human.Movement.MaxSpeed));
            float height = Mathf.Lerp(Mathf.Max(0f, heights.x), Mathf.Max(0f, Mathf.Max(heights.x, heights.y)), blend);
            finalJump = human.TargetCar.IsLastToStartBoarding(human);
            if (finalJump) height = Mathf.Max(0f, heights.x);
            motion.Begin(human.transform.position, human.transform.localScale, destination.Destination,
                finalJump ? 0f : speed, speed, human.GetJumpAnticipation(finalJump), height, durations.x, durations.y);
            prepared = true;
            return true;
        }

        public override void Enter(TileHuman human)
        {
            if (IsRevealJump) { human.EnterRevealJumpBody(); return; }
            human.EnterJumpBody(finalJump);
        }

        public override void Tick(TileHuman human)
        {
            if (IsRevealJump) { TickReveal(human); return; }
#if ENABLE_PROFILER
            using var scope = TickMarker.Auto();
#endif
            if (!prepared || magnet == null || !magnet.isActiveAndEnabled
                || magnet.Owner != human.TargetCar || !HasValidReservation(human))
            {
                Cancel(human);
                return;
            }
            motion.Advance(GameSpeed.FixedDeltaTime);
            motion.Evaluate(magnet.Destination, human.MinBoardingScale, out Vector3 position, out Vector3 scale);
            human.transform.position = position;
            human.transform.localScale = scale;
            human.UpdateJumpShadow();
            if (!motion.Complete) return;
            if (human.TargetCar.TryBoard(human)) human.FinishBoarding();
            else Cancel(human);
        }

        private static bool HasValidReservation(TileHuman human) => human.TargetCar != null
            && human.TargetCar.isActiveAndEnabled && human.TargetCar.IsParked && human.TargetCar.HasReservation(human);

        private static void Cancel(TileHuman human)
        {
            // A valid reservation can resume running; otherwise leave the jump safely.
            IHumanState next = human.Movement != null && HasValidReservation(human)
                ? (IHumanState)human.RunState : human.IdleState;
            human.ChangeState(next);
        }

        public override void Exit(TileHuman human)
        {
            if (IsRevealJump) { ExitReveal(human); return; }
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
