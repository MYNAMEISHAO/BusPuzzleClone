using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow : EditorWindow
    {
        private void RemovePreviewHuman(int index)
        {
            if (!previewHumans.TryGetValue(index, out TileHuman human))
                return;

            if (human != null)
                DestroyImmediate(human.gameObject);

            previewHumans.Remove(index);
        }

        private void DestroyPreview()
        {
            ClearKeyPreviews();
            DestroyVehiclePreview();
            previewHumans.Clear();

            if (previewRoot != null)
                DestroyImmediate(previewRoot);

            previewRoot = null;
        }

        private void RebuildPreview()
        {
            DestroyPreview();

            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                colors == null)
            {
                return;
            }

            DetectBaseMap();
            if (!HasBaseMap) return;
            EnsurePreviewRoot();
            RebuildVehiclePreview();

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int index = ToIndex(x, y);

                    if (colors[index] < 0)
                        continue;

                    TileHuman human = CreatePreviewHuman(x, y);
                    human.SetEditorPreview(x, y, colors[index]);

                    previewHumans[index] = human;
                }
            }

            RebuildKeyPreviews();
            SceneView.RepaintAll();
        }

        private void ResizeMap(int newSize)
        {
            newSize = Mathf.Clamp(newSize, 1, MaxSize);

            if (newSize == size)
                return;

            if (newSize < size &&
                !EditorUtility.DisplayDialog(
                    "Thu nhỏ map",
                    "Các ô nằm ngoài kích thước mới sẽ bị xóa.",
                    "Tiếp tục", "Hủy"))
            {
                requestedSize = size;
                return;
            }

            RecordToolUndo("Resize human map");
            int[] resized = new int[newSize * newSize];

            for (int i = 0; i < resized.Length; i++)
                resized[i] = -1;

            int overlap = Mathf.Min(size, newSize);

            for (int y = 0; y < overlap; y++)
                for (int x = 0; x < overlap; x++)
                    resized[y * newSize + x] = colors[ToIndex(x, y)];

            size = requestedSize = newSize;
            colors = resized;
            mapKeys.RemoveAll(key => key.x + key.width > size || key.y + key.height > size);

            RebuildPreview();
        }

        private void ClearMap()
        {
            RecordToolUndo("Clear human map");
            mapKeys.Clear();
            for (int i = 0; i < colors.Length; i++)
                colors[i] = -1;

            RebuildPreview();
        }

    }
}
