using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class IdleState : IHumanState
    {
        public override void EnterAnimation(HumanVisual visual) => visual.EnterIdle();
        public override void TickAnimation(HumanVisual visual, float dt) => visual.TickIdleAnimation(dt);
        public override HumanAnimationBehavior AnimationBehavior(TileHuman human) => HumanAnimationBehavior.Idle;
        public override bool BlocksNavigation => true;
        public override bool CanDispatch => true;
        public override void Enter(TileHuman human)
        {
            human.SetIdleLayer();
            human.Movement?.Stop();
        }
    }
}
