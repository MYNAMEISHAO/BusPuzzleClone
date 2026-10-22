using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanPathGuide : MonoBehaviour
    {
        private bool IsDenseAhead(HumanCrowdDensity density, Vector3 position, Vector3 target, out Vector3 crowdedStep)
        {
#if ENABLE_PROFILER
            using var marker = DensityMarker.Auto();
#endif

            crowdedStep = flowTarget;
            if (!routeTargetValid) return false;

            var pathfinder = context.Human.Owner.Pathfinder;
            Vector2Int start = Grid.WorldToCell(position);
            Vector2Int goal = Grid.WorldToCell(target);
            Vector2Int previous = start;
            Vector3 cursor = position;

            Vector3 center = Grid.CellWorld(start, position.y);
            Vector3 axisX = Grid.CellWorld(start + Vector2Int.right, position.y) - center;
            Vector3 axisY = Grid.CellWorld(start + Vector2Int.up, position.y) - center;
            float cellArea = Vector3.Cross(axisX, axisY).magnitude;
            if (cellArea <= .000001f) return false;

            float totalArea = 0f;
            float largestArea = 0f;
            int sampled = 0;
            int limit = Mathf.Clamp(densityLookAheadCells, 1, 4);

            for (int i = 0; i < limit; i++)
            {
                Vector3 next;
                if (usingDirectTarget)
                {
                    Vector3 direction = HumanMovementMath.FlatDirection(position, target);
                    float distance = HumanMovementMath.FlatDistance(position, target);
                    float sampleDistance = Mathf.Min(distance, Grid.WorldCellSize * (i + 1));
                    next = position + direction * sampleDistance;
                }
                else
                {
                    if (!pathfinder.TryGetFlowTarget(context.Human, cursor, target, out next)) break;
                }

                Vector2Int cell = Grid.WorldToCell(next);
                if (cell == previous || cell == start || cell == goal) break;

                float area = density.GetArea(Grid, cell);
                totalArea += area;
                sampled++;

                if (area > largestArea)
                {
                    largestArea = area;
                    crowdedStep = Grid.CellWorld(cell, position.y);
                }

                previous = cell;
                cursor = Grid.CellWorld(cell, position.y);
            }

            return sampled > 0 && totalArea >= cellArea * sampled * DensityThreshold;
        }

    }
}
