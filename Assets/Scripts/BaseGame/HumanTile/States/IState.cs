namespace BusPuzzle3D
{
    public abstract class IHumanState
    {
        public virtual bool CanEnter => true;
        public virtual bool RequiresSimulation => false;
        public virtual bool BlocksNavigation => false;
        public virtual bool CanDispatch => false;
        public virtual bool ShowsRunningName => false;
        public virtual bool TryBeginBoarding(TileHuman human, CarMagnet magnet) => false;
        public virtual void Enter(TileHuman human) { }
        public virtual void Tick(TileHuman human) { }
        public virtual void Exit(TileHuman human) { }
    }
}
