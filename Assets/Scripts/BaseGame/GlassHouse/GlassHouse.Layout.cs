using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed partial class GlassHouse
    {
        private float FindHumanHeight(IEnumerable<TileHuman> previewHumans)
        {
            float top = 0f;
            if (previewHumans != null)
            {
                foreach (TileHuman human in previewHumans)
                {
                    if (human == null) continue;
                    Vector3 local = transform.InverseTransformPoint(human.transform.position);
                    if (Mathf.Abs(local.x) <= width * .5f && Mathf.Abs(local.z) <= depth * .5f)
                        MeasureHuman(human, ref top);
                }
            }
            else
            {
                Level owner = GetComponentInParent<Level>();
                TileHuman[,] grid = owner != null && owner.Humans != null ? owner.Humans.Grid : null;
                if (grid != null)
                    for (int y = data.y; y < data.y + data.height; y++)
                    for (int x = data.x; x < data.x + data.width; x++) MeasureHuman(grid[x, y], ref top);
            }
            return Mathf.Max(.1f, top + heightAboveHuman);
        }

        private void MeasureHuman(TileHuman human, ref float top)
        {
            if (human == null) return;
            foreach (Renderer renderer in human.CachedRenderers)
            {
                if (renderer == null) continue;
                Bounds bounds = renderer.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    top = Mathf.Max(top, transform.InverseTransformPoint(corner).y);
                }
            }
        }

        private void ResizeVisuals()
        {
            float edge = Mathf.Clamp(Mathf.Min(width, depth) * .035f, .035f, .12f);
            float wallHeight = Mathf.Max(.2f, baseHeight);
            SetPanel(0, new Vector3(0f, wallHeight * .5f, 0f), new Vector3(width, wallHeight, depth));
            counter.transform.localPosition = new Vector3(0f, wallHeight + edge, 0f);
            counter.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            counter.rectTransform.sizeDelta = new Vector2(width * .8f, depth * .5f);
        }

        private void SetPanel(int index, Vector3 position, Vector3 scale)
        {
            Transform panel = panels[index].transform;
            panel.localPosition = position;
            panel.localRotation = Quaternion.identity;
            panel.localScale = scale;
            panels[index].enabled = true;
        }

    }
}
