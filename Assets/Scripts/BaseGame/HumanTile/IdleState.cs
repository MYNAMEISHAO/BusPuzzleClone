using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class IdleState : IHumanState
    {
        public override void Enter(TileHuman human)
        {
            human.gameObject.layer = LayerMask.NameToLayer(GlobalStringConfig.LAYER_WALL);
            human.StopMovement();
        }
    }
}