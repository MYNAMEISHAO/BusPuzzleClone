using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class RunState : IHumanState
    {
        public override bool RequiresSimulation => true;
        public override bool ShowsRunningName => true;
        public override void Enter(TileHuman human)
        {
            human.SetRunningLayer();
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
