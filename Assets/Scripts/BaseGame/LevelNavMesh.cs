using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class LevelNavMesh : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] private float edgePadding = 2f;
        [SerializeField] private Collider[] walls;
        private NavMeshData data;
        private NavMeshDataInstance instance;
        public int AgentTypeId { get; private set; }
        public bool IsReady => instance.valid;

        public void Build(Level level)
        {
            Release();
            var grid = level.Humans.Grid;
            if (grid == null) throw new System.InvalidOperationException("Initialize humans before NavMesh.");

            Bounds bounds = new Bounds(level.Humans.transform.position, Vector3.zero);
            bool found = false;
            float radius = 0.35f, height = 1f, floorY = 0f;

            foreach (var human in grid)
            {
                if (human == null) continue;
                if (!found) { bounds = new Bounds(human.transform.position, Vector3.zero); floorY = human.transform.position.y; found = true; }
                else bounds.Encapsulate(human.transform.position);

                if (!human.gameObject.activeInHierarchy) continue;
                var motor = human.GetComponent<HumanLocalMovement>();
                if (motor != null)
                {
                    radius = Mathf.Max(radius, motor.WorldRadius);
                    height = Mathf.Max(height, motor.WorldHeight);
                }
            }
            if (!found) throw new System.InvalidOperationException("No grid positions for NavMesh.");

            foreach (var slot in level.WaitSlots.Slots)
                if (slot != null) bounds.Encapsulate(new Vector3(slot.transform.position.x, floorY, slot.transform.position.z));
            bounds.Expand(new Vector3(edgePadding * 2f + radius * 2f, 0, edgePadding * 2f + radius * 2f));

            var sources = new List<NavMeshBuildSource>
            {
                new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.TRS(new Vector3(bounds.center.x, floorY - 0.1f, bounds.center.z),
                        Quaternion.identity, Vector3.one),
                    size = new Vector3(bounds.size.x, 0.2f, bounds.size.z),
                    area = 0 // Walkable
                }
            };

            if (walls != null)
                foreach (var wall in walls)
                {
                    if (wall == null || !wall.enabled || wall.isTrigger ||
                        wall.GetComponentInParent<TileHuman>() != null ||
                        wall.GetComponentInParent<Car>() != null) continue;
                    Bounds b = wall.bounds;
                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Box,
                        transform = Matrix4x4.TRS(b.center, Quaternion.identity, Vector3.one),
                        size = b.size,
                        area = 1 // Not Walkable
                    });
                }

            var settings = NavMesh.GetSettingsByIndex(0);
            AgentTypeId = settings.agentTypeID;

            settings.agentRadius = 0.05f;

            settings.agentHeight = height;
            settings.agentClimb = 0.1f;
            settings.agentSlope = 45f;
            settings.overrideVoxelSize = true;

            settings.voxelSize = 0.02f;

            settings.minRegionArea = 0f;

            Bounds buildBounds = new Bounds(new Vector3(bounds.center.x, floorY, bounds.center.z),
                new Vector3(bounds.size.x + 2f, height * 4f + 4f, bounds.size.z + 2f));

            data = NavMeshBuilder.BuildNavMeshData(settings, sources, buildBounds, Vector3.zero, Quaternion.identity);
            if (data == null) throw new System.InvalidOperationException("NavMesh build failed.");

            instance = NavMesh.AddNavMeshData(data);
        }

        public void Release()
        {
            if (instance.valid) instance.Remove();
            if (data != null) Destroy(data);
            data = null;
        }

        private void OnDestroy() => Release();
    }
}