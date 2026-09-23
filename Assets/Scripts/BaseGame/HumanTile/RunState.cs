using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class RunState : IHumanState
    {
        public override void Enter(TileHuman human)
        {
            human.gameObject.layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_HUMAN);
            human.StartMovement();
        }

        public override void Tick(TileHuman human)
        {
            human.TickMovement();
        }

        public override void Exit(TileHuman human)
        {
            human.StopMovement();
        }
    }
}