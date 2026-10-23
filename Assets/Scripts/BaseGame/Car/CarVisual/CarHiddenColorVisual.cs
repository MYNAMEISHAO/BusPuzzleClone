using UnityEngine;

namespace BusPuzzle3D
{
    // Only painted material slot 0 changes. Glass, lights and trim keep their materials.
    internal sealed class CarHiddenColorVisual
    {
        private static readonly int ProgressId = Shader.PropertyToID("_RevealProgress");
        private static readonly int GrayId = Shader.PropertyToID("_HiddenPaintColor");
        private static readonly int HeightRowId = Shader.PropertyToID("_RevealHeightRow");
        private static readonly int HeightRangeId = Shader.PropertyToID("_RevealHeightRange");
        private static Shader revealShader;

        private sealed class Surface
        {
            internal MeshRenderer Renderer;
            internal Material Original;
            internal Material Reveal;
            internal Material[] Slots;
            internal bool Applied;
        }

        private Surface[] surfaces;

        internal void Hide(Transform root, MeshRenderer[] renderers, Color gray)
        {
            Restore();
            if (renderers == null) return;
            if (revealShader == null) revealShader = Resources.Load<Shader>("Shaders/HiddenCar");
            if (revealShader == null) return;
            if (surfaces == null || surfaces.Length != renderers.Length)
            {
                Dispose();
                surfaces = new Surface[renderers.Length];
                for (int i = 0; i < surfaces.Length; i++) surfaces[i] = new Surface();
            }

            float bottom = float.PositiveInfinity;
            float top = float.NegativeInfinity;
            Matrix4x4 worldToRoot = root.worldToLocalMatrix;
            foreach (var mesh in renderers)
            {
                if (mesh == null) continue;
                Matrix4x4 toRoot = worldToRoot * mesh.transform.localToWorldMatrix;
                Bounds bounds = mesh.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 sign = new Vector3((corner & 1) == 0 ? -1 : 1,
                        (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                    float y = toRoot.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, sign)).y;
                    bottom = Mathf.Min(bottom, y);
                    top = Mathf.Max(top, y);
                }
            }
            if (float.IsInfinity(bottom)) return;

            for (int i = 0; i < renderers.Length; i++)
            {
                var mesh = renderers[i];
                if (mesh == null) continue;
                var surface = surfaces[i];
                surface.Renderer = mesh;
                surface.Slots = mesh.sharedMaterials;
                if (surface.Slots.Length == 0 || surface.Slots[0] == null) continue;
                surface.Original = surface.Slots[0];
                if (surface.Reveal == null)
                    surface.Reveal = new Material(revealShader) { name = "Car hidden paint", hideFlags = HideFlags.HideAndDontSave };
                surface.Reveal.CopyPropertiesFromMaterial(surface.Original);
                surface.Reveal.SetColor(GrayId, gray);
                surface.Reveal.SetFloat(ProgressId, 0f);
                // Per-mesh object space row keeps the wipe attached while the car moves.
                Matrix4x4 toRoot = worldToRoot * mesh.transform.localToWorldMatrix;
                surface.Reveal.SetVector(HeightRowId, toRoot.GetRow(1));
                surface.Reveal.SetVector(HeightRangeId, new Vector4(bottom, 1f / Mathf.Max(.001f, top - bottom), 0f, 0f));
                surface.Slots[0] = surface.Reveal;
                mesh.sharedMaterials = surface.Slots;
                surface.Applied = true;
            }
        }

        internal void SetProgress(float progress)
        {
            if (surfaces == null) return;
            foreach (var surface in surfaces)
                if (surface.Applied) surface.Reveal.SetFloat(ProgressId, progress);
        }

        internal void Restore()
        {
            if (surfaces == null) return;
            foreach (var surface in surfaces)
            {
                if (!surface.Applied) continue;
                if (surface.Renderer != null)
                {
                    surface.Slots[0] = surface.Original;
                    surface.Renderer.sharedMaterials = surface.Slots;
                }
                surface.Applied = false;
            }
        }

        internal void Dispose()
        {
            Restore();
            if (surfaces == null) return;
            foreach (var surface in surfaces)
            {
                if (surface.Reveal == null) continue;
                if (Application.isPlaying) Object.Destroy(surface.Reveal);
                else Object.DestroyImmediate(surface.Reveal);
            }
            surfaces = null;
        }
    }
}
