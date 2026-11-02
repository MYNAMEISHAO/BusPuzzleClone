using System;
using UnityEngine;

namespace BusPuzzle3D
{
    [Serializable]
    public sealed class HideHumanData
    {
        public int id;
        public Vector2Int[] cells = Array.Empty<Vector2Int>();
        public bool Contains(Vector2Int cell) => cells != null && Array.IndexOf(cells, cell) >= 0;
        public HideHumanData Copy() => new HideHumanData
        { id = id, cells = cells == null ? Array.Empty<Vector2Int>() : (Vector2Int[])cells.Clone() };

    }
}
