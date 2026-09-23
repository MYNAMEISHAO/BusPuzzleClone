using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public static class HumanPathPlanner
    {
        // A* edges are tested with the same swept body used for movement.
        public static bool Build(Vector3 start, Vector3 goal, float step,
            Func<Vector3, Vector3, bool> visible, List<Vector3> output)
        {
            output.Clear();
            goal.y = start.y;
            if (visible(start, goal)) { output.Add(goal); return true; }
            float margin = Mathf.Max(2f, Vector3.Distance(start, goal) * .5f);
            float minX = Mathf.Min(start.x, goal.x) - margin;
            float minZ = Mathf.Min(start.z, goal.z) - margin;
            int width = Mathf.CeilToInt((Mathf.Abs(goal.x-start.x) + margin*2) / step) + 1;
            int depth = Mathf.CeilToInt((Mathf.Abs(goal.z-start.z) + margin*2) / step) + 1;
            // Bound cost on malformed or extremely large scenes.
            if (width > 512 || depth > 512) return false;
            Vector3 Point(int id) => new Vector3(minX + id % width * step, start.y, minZ + id / width * step);
            int sx = Mathf.RoundToInt((start.x-minX)/step), sz = Mathf.RoundToInt((start.z-minZ)/step);

            var costs = new float[width*depth];
            var parents = new int[costs.Length];
            var closed = new bool[costs.Length];
            for (int i=0;i<costs.Length;i++) { costs[i]=float.PositiveInfinity; parents[i]=-1; }
            // Seed every visible adjacent cell, avoiding a blocked nearest sample.
            var open = new SortedSet<(float score, int id)>();
            for(int dz=-1;dz<=1;dz++) for(int dx=-1;dx<=1;dx++)
            {
                int x=sx+dx,z=sz+dz;
                if(x<0||z<0||x>=width||z>=depth)continue;
                int id=z*width+x;var p=Point(id);
                if(!visible(start,p))continue;
                costs[id]=Vector3.Distance(start,p);
                open.Add((costs[id]+Vector3.Distance(p,goal),id));
            }
            int last=-1, expanded=0;
            while(open.Count>0 && expanded++<12000)
            {
                var item=open.Min;open.Remove(item);int id=item.id;
                if(closed[id])continue;
                closed[id]=true;var p=Point(id);
                if(Vector3.Distance(p,goal)<=step*2 && visible(p,goal)){last=id;break;}
                int x=id%width,z=id/width;
                for(int dz=-1;dz<=1;dz++) for(int dx=-1;dx<=1;dx++)
                {
                    if(dx==0&&dz==0)continue;
                    int nx=x+dx,nz=z+dz;
                    if(nx<0||nz<0||nx>=width||nz>=depth)continue;
                    int next=nz*width+nx;
                    if(closed[next])continue;
                    var q=Point(next);float cost=costs[id]+Vector3.Distance(p,q);
                    if(cost>=costs[next]||!visible(p,q))continue;
                    costs[next]=cost;parents[next]=id;
                    open.Add((cost+Vector3.Distance(q,goal),next));
                }
            }
            if(last<0)return false;
            while(last>=0){output.Add(Point(last));last=parents[last];}
            output.Reverse();output.Add(goal);
            // String-pull only along collision-free straight segments.
            Vector3 anchor=start;
            for(int i=0;i<output.Count;)
            {
                int furthest=i;
                for(int j=output.Count-1;j>i;j--)if(visible(anchor,output[j])){furthest=j;break;}
                if(furthest>i)output.RemoveRange(i,furthest-i);
                anchor=output[i++];
            }
            return true;
        }
    }
}

