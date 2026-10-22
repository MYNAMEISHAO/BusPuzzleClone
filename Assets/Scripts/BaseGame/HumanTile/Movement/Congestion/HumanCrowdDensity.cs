using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    internal sealed class HumanCrowdDensity
    {
        private readonly Dictionary<(HumanNavigationGrid Grid, Vector2Int Cell), float> areas = new Dictionary<(HumanNavigationGrid Grid, Vector2Int Cell), float>(256);

        internal void Clear() => areas.Clear();

        internal void Add(HumanNavigationGrid grid, HumanOrcaMath.Agent agent)
        {
            if (grid == null) return;

            Vector3 position = new Vector3(agent.Position.x, 0f, agent.Position.y);
            var key = (grid, grid.WorldToCell(position));
            areas.TryGetValue(key, out float area);
            areas[key] = area + Mathf.PI * agent.Radius * agent.Radius;
        }

        internal float GetArea(HumanNavigationGrid grid, Vector2Int cell)
        {
            return areas.TryGetValue((grid, cell), out float area) ? area : 0f;
        }
    }
}
