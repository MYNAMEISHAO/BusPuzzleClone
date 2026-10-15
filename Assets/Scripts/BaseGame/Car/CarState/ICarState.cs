namespace BusPuzzle3D
{
    public interface ICarMoveState
    {
        void Enter(CarLocalMovement car);
        void UpdateState(CarLocalMovement car);
        void Exit(CarLocalMovement car);
    }
}
