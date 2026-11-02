using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class ObstacleContainer
    {
        private readonly Dictionary<Vector2Int, HideHuman> hiddenCells = new Dictionary<Vector2Int, HideHuman>();
        private readonly HashSet<Vector2Int> pendingExposure = new HashSet<Vector2Int>();
        private readonly List<Vector2Int> exposureBatch = new List<Vector2Int>();
        private static readonly Vector2Int[] exposureDirections =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private void Watch(HideHuman obstacle)
        {
            foreach (Vector2Int cell in obstacle.Data.cells)
            {
                hiddenCells.Add(cell, obstacle);
                pendingExposure.Add(cell);
            }
        }

        private void Unwatch(HideHuman obstacle)
        {
            foreach (Vector2Int cell in obstacle.Data.cells)
            {
                hiddenCells.Remove(cell);
                pendingExposure.Remove(cell);
            }
        }

        private void OnCellOpened(Vector2Int opened)
        {
            if (clearing) return;
            foreach (Vector2Int direction in exposureDirections)
            {
                Vector2Int neighbour = opened + direction;
                if (hiddenCells.ContainsKey(neighbour)) pendingExposure.Add(neighbour);
            }
        }

        private bool HasOpenNeighbour(Vector2Int cell)
        {
            var humans = level.Humans.Grid;
            foreach (Vector2Int direction in exposureDirections)
            {
                Vector2Int next = cell + direction;
                if (next.x < 0 || next.y < 0 || next.x >= humans.GetLength(0) || next.y >= humans.GetLength(1)) continue;
                if (level.Humans.NavigationGrid.IsWalkable(next, null)) return true;
            }
            return false;
        }

        private void CheckExposedRegions()
        {
            if (pendingExposure.Count == 0 || level == null) return;
            exposureBatch.Clear();
            exposureBatch.AddRange(pendingExposure);
            pendingExposure.Clear();
            foreach (Vector2Int cell in exposureBatch)
            {
                if (!hiddenCells.TryGetValue(cell, out var region) || region == null) continue;
                if (HasOpenNeighbour(cell) && region.TryRevealCell(cell)) hiddenCells.Remove(cell);
            }
            exposureBatch.Clear();
        }
    }
}
