using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class IdleState : IHumanState
    {
        public override void Enter(TileHuman human)
        {
            human.SetIdleLayer();
            human.StopMovement();
        }
    }
}
