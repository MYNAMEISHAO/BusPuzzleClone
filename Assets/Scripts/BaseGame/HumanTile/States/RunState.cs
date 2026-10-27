using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class RunState : IHumanState
    {
        public override void EnterAnimation(HumanVisual visual) => visual.EnterAnimatedState(true);
        public override void TickAnimation(HumanVisual visual, float dt) => visual.TickMovingAnimation(dt);
        public override HumanAnimationBehavior AnimationBehavior(TileHuman human) => HumanAnimationBehavior.Run;
        public override bool RequiresSimulation => true;
        public override bool ShowsRunningName => true;
        public override void Enter(TileHuman human)
        {
            human.SetRunningLayer();
            if (human.TargetCar != null) human.Movement?.StartMove(human.TargetCar);
        }

        public override void Tick(TileHuman human)
        {
            if (human.HasBoarded || human.TargetCar == null) return;
            human.Movement?.Tick(GameSpeed.FixedDeltaTime);
        }

        public override void Exit(TileHuman human)
        {
            human.Movement?.Stop();
        }

        public override bool TryBeginBoarding(TileHuman human, CarMagnet magnet)
        {
            if (human.CurrentState != this) return false;
            if (!human.JumpState.TryPrepare(human, magnet)) return false;
            human.ChangeState(human.JumpState);
            return human.IsBoarding;
        }
    }
}
