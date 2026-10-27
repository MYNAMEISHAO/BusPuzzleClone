namespace BusPuzzle3D
{
    public abstract class KeyState
    {
        public virtual void Enter(Key key) { }
        public virtual void Tick(Key key, float dt) { }
        public virtual void Exit(Key key) { }
    }
}
