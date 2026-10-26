using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class CarLockVisual
    {
        private GameObject root;
        private Transform shackle, chains, padlock;
        public Vector3 Position => padlock.position;

        public void Show(Car car)
        {
            if (root != null) { root.SetActive(true); SetProgress(0f); return; }
            root = new GameObject("Lock and chains");
            root.transform.SetParent(car.transform, false);
            BoxCollider body = car.QueueBody;
            Vector3 size = body != null ? body.size : new Vector3(1.5f, 1f, 2.5f);
            Vector3 center = body != null ? body.center : Vector3.up * .5f;
            var chainMesh = new LockKeyMesh();
            AddBelt(chainMesh, center, Vector3.right * (size.x * .53f), Vector3.up * (size.y * .56f));
            AddBelt(chainMesh, center, Vector3.forward * (size.z * .53f), Vector3.up * (size.y * .56f));
            chains = chainMesh.Create("Chains", root.transform).transform;
            padlock = new GameObject("Padlock").transform;
            padlock.SetParent(root.transform, false);
            padlock.localPosition = car.transform.InverseTransformPoint(car.LinkAnchorPosition) + Vector3.up * .1f;
            padlock.localScale = Vector3.one * Mathf.Min(size.x, size.z) * .6f;
            var lockMesh = new LockKeyMesh();
            lockMesh.Box(new Vector3(0,.12f,0), new Vector3(.65f,.27f,.5f), LockKeyMesh.Gold);
            lockMesh.Box(new Vector3(0,.263f,0), new Vector3(.07f,.012f,.16f), Color.black);
            lockMesh.Create("Lock body", padlock);
            var hoop = new LockKeyMesh();
            hoop.Ring(Vector3.zero, Vector3.right * .23f, Vector3.forward * .3f, .045f, LockKeyMesh.Steel, .75f);
            shackle = hoop.Create("Shackle", padlock).transform;
            SetProgress(0f);
        }

        private static void AddBelt(LockKeyMesh mesh, Vector3 center, Vector3 a, Vector3 b)
        {
            const int count = 28;
            float perimeter = 4f * (a.magnitude + b.magnitude);
            float linkSize = perimeter / count * .62f;
            Vector3 normal = Vector3.Cross(a, b).normalized;
            for (int i = 0; i < count; i++)
            {
                float distance = i * perimeter / count;
                Vector3 radial = BeltPoint(a, b, distance);
                Vector3 tangent = (BeltPoint(a, b, (distance + .01f) % perimeter) - radial).normalized;
                Vector3 across = i % 2 == 0 ? normal : radial.normalized;
                mesh.Ring(center + radial, tangent * linkSize, across * linkSize * .55f,
                    linkSize * .16f, LockKeyMesh.Steel, 1f, 10);
            }
        }

        private static Vector3 BeltPoint(Vector3 a, Vector3 b, float distance)
        {
            float width = a.magnitude * 2f, height = b.magnitude * 2f;
            if (distance < width) return -a - b + a.normalized * distance;
            distance -= width;
            if (distance < height) return a - b + b.normalized * distance;
            distance -= height;
            if (distance < width) return a + b - a.normalized * distance;
            return -a + b - b.normalized * (distance - width);
        }

        public void SetProgress(float t)
        {
            if (root == null) return;
            shackle.localPosition = new Vector3(0, .14f + .3f * Mathf.Clamp01(t * 2f), .17f);
            shackle.localRotation = Quaternion.Euler(0, -65f * t, 0);
            float shrink = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 1f, t));
            chains.localScale = Vector3.one * shrink;
            padlock.localRotation = Quaternion.Euler(0, 0, -20f * t);
        }

        public void Hide() { if (root != null) root.SetActive(false); }
        public void Dispose() { LockKeyMesh.Dispose(root); root = null; }
    }
}
