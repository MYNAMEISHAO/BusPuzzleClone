namespace BusPuzzle3D
{
    public sealed class RunState : IHumanState
    {
        public override void Tick(TileHuman human) => human.TickMovement();
        public override void Exit(TileHuman human) => human.StopMovement();
    }
}
