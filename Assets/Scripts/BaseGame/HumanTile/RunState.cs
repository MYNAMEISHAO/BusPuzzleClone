using BusPuzzle3D;
using UnityEngine;
using UnityEngine.AI;

public sealed class RunState : IHumanState
{
    public override void Enter(TileHuman human) 
    {
        human.PrepareNavigation(); 
    }
    public override void Tick(TileHuman human)
    {
        if (!human.UpdateNavigation()) return; 
        var agent = human.Agent;
        if (agent.pathPending || agent.pathStatus != NavMeshPathStatus.PathComplete) return;
        if (agent.remainingDistance <= agent.stoppingDistance + .06f) human.Arrive();
    }
    public override void Exit(TileHuman human) 
    {
        human.StopNavigation(); 
    }
}
