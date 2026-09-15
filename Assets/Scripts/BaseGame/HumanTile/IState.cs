using BusPuzzle3D;
using UnityEngine;

public class IHumanState
{
    public virtual void Enter(TileHuman human)
    {
        human.EnableIdleObstacle();
    }
    public virtual void Tick(TileHuman human) { }
    public virtual void Exit(TileHuman human)
    {
        human.Obstacle.enabled = false;
    }
}
