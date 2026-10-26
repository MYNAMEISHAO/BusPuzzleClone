using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class IdleState : IHumanState
    {
        public override bool BlocksNavigation => true;
        public override bool CanDispatch => true;
        public override void Enter(TileHuman human)
        {
            human.SetIdleLayer();
            human.Movement?.Stop();
        }
    }
}
