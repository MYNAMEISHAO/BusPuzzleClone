namespace BusPuzzle3D
{
    public class IHumanState
    {
        public virtual void Enter(TileHuman human) { }
        public virtual void Tick(TileHuman human) { }
        public virtual void Exit(TileHuman human) { }
    }
}
