using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class MapKeyVisual
    {
        public GameObject Root { get; private set; }
        private Vector3 restPosition, restScale;
        private Quaternion restRotation;

        public MapKeyVisual(MapKeyData key, HumanGridLayout layout, Transform parent)
        {
            var mesh = new LockKeyMesh();
            mesh.Ring(new Vector3(-.27f,0,0), Vector3.right * .18f, Vector3.forward * .23f, .05f, LockKeyMesh.Gold);
            mesh.Box(new Vector3(.15f,0,0), new Vector3(.55f,.09f,.09f), LockKeyMesh.Gold);
            mesh.Box(new Vector3(.3f,0,-.09f), new Vector3(.09f,.09f,.22f), LockKeyMesh.Gold);
            mesh.Box(new Vector3(.14f,0,-.07f), new Vector3(.08f,.09f,.18f), LockKeyMesh.Gold);
            Root = mesh.Create("Map Key", parent);
            Vector3 a = layout.CellWorld(key.x, key.y);
            Vector3 b = layout.CellWorld(key.x + key.width - 1, key.y + key.height - 1);
            restPosition = (a + b) * .5f + layout.Root.up * .12f;
            restRotation = layout.Root.rotation;
            float scale = Mathf.Min(layout.WorldCellSize.x * key.width, layout.WorldCellSize.y * key.height) * .85f;
            Vector3 parentScale = parent.lossyScale;
            restScale = new Vector3(scale / Mathf.Max(.0001f, Mathf.Abs(parentScale.x)),
                scale / Mathf.Max(.0001f, Mathf.Abs(parentScale.y)), scale / Mathf.Max(.0001f, Mathf.Abs(parentScale.z)));
            Restore();
        }

        public void Fly(Vector3 target, float t)
        {
            Root.transform.position = Vector3.Lerp(restPosition, target, t)
                + Vector3.up * Mathf.Sin(t * Mathf.PI) * Mathf.Max(.5f, Vector3.Distance(restPosition, target) * .18f);
            Root.transform.localScale = Vector3.Lerp(restScale, restScale * .35f, t);
            Root.transform.rotation = restRotation * Quaternion.Euler(0, t * 180f, 0);
        }

        public void Restore()
        {
            Root.SetActive(true);
            Root.transform.SetPositionAndRotation(restPosition, restRotation);
            Root.transform.localScale = restScale;
        }

        public void Dispose() { LockKeyMesh.Dispose(Root); Root = null; }
    }
}
