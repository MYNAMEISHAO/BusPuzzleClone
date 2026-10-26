using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BusPuzzle3D
{
    // Build once per visual. All chain links are combined into one mesh/renderer.
    public sealed class LockKeyMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private readonly List<Color> colors = new List<Color>();
        private static Material material;
        public static readonly Color Gold = new Color(1f, .68f, .12f);
        public static readonly Color Steel = new Color(.42f, .49f, .57f);

        public void Box(Vector3 center, Vector3 size, Color color)
        {
            int start = vertices.Count;
            for (int i = 0; i < 8; i++)
            {
                vertices.Add(center + Vector3.Scale(size * .5f,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                colors.Add(color);
            }
            int[] faces = {0,2,3,0,3,1,4,5,7,4,7,6,0,1,5,0,5,4,2,6,7,2,7,3,0,4,6,0,6,2,1,3,7,1,7,5};
            foreach (int index in faces) triangles.Add(start + index);
        }

        public void Ring(Vector3 center, Vector3 axisA, Vector3 axisB, float radius, Color color,
            float arc = 1f, int segments = 20)
        {
            int start = vertices.Count;
            Vector3 normal = Vector3.Cross(axisA, axisB).normalized;
            const int sides = 6;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f * arc / segments;
                Vector3 radial = axisA * Mathf.Cos(a) + axisB * Mathf.Sin(a);
                Vector3 outward = radial.normalized;
                for (int j = 0; j < sides; j++)
                {
                    float b = j * Mathf.PI * 2f / sides;
                    vertices.Add(center + radial + radius * (outward * Mathf.Cos(b) + normal * Mathf.Sin(b)));
                    colors.Add(color);
                    if (i == segments) continue;
                    int p = start + i * sides + j, q = start + i * sides + (j + 1) % sides;
                    triangles.Add(p); triangles.Add(q); triangles.Add(p + sides);
                    triangles.Add(q); triangles.Add(q + sides); triangles.Add(p + sides);
                }
            }
        }

        public GameObject Create(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.SetColors(colors);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            if (material == null)
            {
                material = new Material(Resources.Load<Shader>("Shaders/LockKey")) { hideFlags = HideFlags.HideAndDontSave };
            }
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        public static void Dispose(GameObject root)
        {
            if (root == null) return;
            root.SetActive(false);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                Delete(filter.sharedMesh);
            Delete(root);
        }

        private static void Delete(Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
