using UnityEngine;

namespace BusPuzzle3D
{
    // Shared by spawning, navigation and the map painter. Dimensions are local to MapBase.
    public readonly struct HumanGridLayout
    {
        public Transform Root { get; }
        public int Size { get; }
        public Vector2 CellSize { get; }
        public Vector3 Origin { get; }
        public Vector2 WorldCellSize => new Vector2(
            Root.TransformVector(Vector3.right * CellSize.x).magnitude,
            Root.TransformVector(Vector3.forward * CellSize.y).magnitude);

        public HumanGridLayout(Transform mapBase, int size, float layoutScale = 1f)
        {
            if (mapBase == null) throw new System.InvalidOperationException("Assign MapBase on TileHumanContainer.");
            Root = mapBase;
            Size = Mathf.Max(1, size);
            BoxCollider region = mapBase.GetComponent<BoxCollider>();
            // Without a BoxCollider, MapBase represents a unit box scaled by its Transform.
            Vector3 dimensions = region != null ? region.size : Vector3.one;
            Vector3 center = region != null ? region.center : Vector3.zero;
            // Occupancy may shrink inside the authored region, but must never enlarge it.
            float multiplier = Mathf.Clamp(layoutScale, .1f, 1f);
            dimensions.x *= multiplier;
            dimensions.z *= multiplier;
            CellSize = new Vector2(Mathf.Max(.001f, Mathf.Abs(dimensions.x)) / Size,
                Mathf.Max(.001f, Mathf.Abs(dimensions.z)) / Size);
            float front = center.z - Mathf.Abs(dimensions.z) * .5f;
            float ground = center.y + Mathf.Abs(dimensions.y) * .5f;
            Origin = new Vector3(center.x - (Size - 1) * CellSize.x * .5f,
                ground, front + CellSize.y * .5f);
        }

        public Vector3 CellWorld(int x, int y) => Root.TransformPoint(
            Origin + new Vector3(x * CellSize.x, 0f, y * CellSize.y));

        public void PlaceHuman(Transform human, int x, int y)
        {
            BoxCollider body = human.GetComponent<BoxCollider>();
            Vector3 dimensions = body != null ? body.size : Vector3.one;
            Vector3 center = body != null ? body.center : new Vector3(0f, .5f, 0f);
            if (body == null && human.TryGetComponent<CapsuleCollider>(out var capsule))
            {
                dimensions = Vector3.one * capsule.radius * 2f;
                dimensions[capsule.direction] = Mathf.Max(capsule.height, capsule.radius * 2f);
                center = capsule.center;
            }
            // Uniform local scaling preserves proportions. Leave a small gap between collider footprints.
            human.localScale = Vector3.one;
            Vector3 right = Root.right, forward = Root.forward;
            Vector3 axisX = human.TransformVector(Vector3.right * Mathf.Abs(dimensions.x));
            Vector3 axisY = human.TransformVector(Vector3.up * Mathf.Abs(dimensions.y));
            Vector3 axisZ = human.TransformVector(Vector3.forward * Mathf.Abs(dimensions.z));
            float width = Mathf.Abs(Vector3.Dot(axisX, right)) + Mathf.Abs(Vector3.Dot(axisY, right)) + Mathf.Abs(Vector3.Dot(axisZ, right));
            float length = Mathf.Abs(Vector3.Dot(axisX, forward)) + Mathf.Abs(Vector3.Dot(axisY, forward)) + Mathf.Abs(Vector3.Dot(axisZ, forward));
            Vector3 foot = center - Vector3.up * Mathf.Abs(dimensions.y) * .5f;
            // Include the source model as well as its collider; a wider mesh must not overhang edge cells.
            var model = human.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (model != null)
            {
                Bounds visual = model.localBounds;
                Vector3 footWorld = human.TransformPoint(foot);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = visual.center + Vector3.Scale(visual.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 offset = model.transform.TransformPoint(corner) - footWorld;
                    width = Mathf.Max(width, 2f * Mathf.Abs(Vector3.Dot(offset, right)));
                    length = Mathf.Max(length, 2f * Mathf.Abs(Vector3.Dot(offset, forward)));
                }
            }
            Vector2 cell = WorldCellSize;
            float scale = .95f * Mathf.Min(cell.x / Mathf.Max(.001f, width), cell.y / Mathf.Max(.001f, length));
            human.localScale = Vector3.one * scale;
            human.position = CellWorld(x, y) - human.TransformVector(foot);
        }
    }
}
