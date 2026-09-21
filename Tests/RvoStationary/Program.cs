using RVO;
using V = RVO.Vector2;
static class Program
{
    static Simulator S => Simulator.Instance;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static int Add(float x, float y, bool locked = false, int neighbors = 24, float speed = 5f)
    {
        int id = S.AddAgent(new V(x,y), 10, neighbors, 1, 1, .35f, speed, new V(0,0));
        S.SetAgentLocked(id, locked);
        return id;
    }
    static void Reset(float dt = .02f) { S.Clear(); S.TimeStep = dt; S.NumWorkers = 1; }
    static float Distance(int a, int b) => RVOMath.Abs(S.GetAgentPosition(a)-S.GetAgentPosition(b));
    static void Toward(int agent, V goal, float speed = 2f)
    {
        V d = goal - S.GetAgentPosition(agent);
        float distance = RVOMath.Abs(d);
        S.SetAgentPrefVelocity(agent, distance > .001f ? d / distance * MathF.Min(speed, distance/S.TimeStep) : new V(0,0));
    }
    static void Main()
    {
        Reset();
        int idle = Add(0,0,true), mover = Add(-3,.15f);
        for(int i=0;i<800;i++)
        {
            Toward(mover,new V(3,.15f)); S.DoStep();
            Check(Distance(idle,mover)>=.6998f,"Moving human penetrated idle.");
            Check(RVOMath.AbsSq(S.GetAgentPosition(idle))==0,"Idle moved.");
        }
        Check(S.GetAgentPosition(mover).X>2.5f,"Mover never passed idle.");
        Console.WriteLine("PASS: moving human passes idle; idle remains fixed.");

        Reset(1f);
        idle=Add(0,0,true); mover=Add(-2,0,false,0,10f);
        S.SetAgentPrefVelocity(mover,new V(10,0)); S.DoStep();
        Check(S.GetAgentPosition(mover).X<=-.699f,"Swept guard failed with zero neighbors / large dt.");
        Console.WriteLine("PASS: hard sweep prevents tunneling with zero neighbors and a large time step.");

        Reset();
        idle=Add(0,0,true); mover=Add(0,0);
        S.SetAgentPrefVelocity(mover,new V(1,0));
        for(int i=0;i<100;i++) S.DoStep();
        Check(float.IsFinite(S.GetAgentPosition(mover).X),"Coincident agents produced NaN.");
        Check(RVOMath.AbsSq(S.GetAgentPosition(idle))==0,"Coincident idle moved.");
        Console.WriteLine("PASS: coincident positions remain finite; locked agent stays fixed.");

        Reset();
        int a=Add(-2,.1f), b=Add(2,-.1f);
        for(int i=0;i<300;i++)
        {
            Toward(a,new V(2,.1f)); Toward(b,new V(-2,-.1f)); S.DoStep();
            Check(Distance(a,b)>=.699f,"Two movers penetrated.");
        }
        Check(S.GetAgentPosition(a).X>1.5f && S.GetAgentPosition(b).X< -1.5f,"Two movers failed to pass.");
        Console.WriteLine("PASS: two moving agents pass without overlap.");

        S.SetAgentLocked(a,true);
        V fixedPosition=S.GetAgentPosition(a);
        S.SetAgentPrefVelocity(a,new V(5,5)); S.DoStep();
        Check(RVOMath.AbsSq(S.GetAgentPosition(a)-fixedPosition)==0,"Lock did not stop agent.");
        S.SetAgentLocked(a,false); S.SetAgentPrefVelocity(a,new V(0,1)); S.DoStep();
        Check(S.GetAgentPosition(a).Y>fixedPosition.Y,"Unlock failed.");
        Console.WriteLine("PASS: Run -> Idle -> Run.");

        Reset();
        Add(0,0,true); Add(2,0); S.DoStep();
        S.AddObstacle(new List<V>{new V(10,10),new V(11,10),new V(11,11),new V(10,11)});
        S.ProcessObstacles();
        int obstacles=S._obstacles.Count;
        S.ClearAgents();
        idle=Add(100,100,true); mover=Add(102,100);
        S.DoStep();
        Check(S.NumAgents==2 && S._obstacles.Count==obstacles,"Agent rebuild erased static obstacles.");
        Check(S.GetAgentPosition(idle).X==100,"Rebuild used stale kd-tree agents.");
        Console.WriteLine("PASS: same-count rebuild refreshes IDs/tree and retains obstacles.");

        Reset();
        var stationary = new List<int>();
        for(int i=0;i<8;i++) stationary.Add(Add(i*.9f,0,true));
        mover=Add(-2,.1f,false,1,20f);
        for(int frame=0;frame<300;frame++)
        {
            S.SetAgentPrefVelocity(mover,new V(20,0)); S.DoStep();
            foreach(int id in stationary) Check(Distance(id,mover)>=.699f,"Dense idle row penetrated.");
        }
        Console.WriteLine("PASS: dense stationary row protected despite maxNeighbors=1.");
    }
}
