using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        [SerializeField] private List<HideHumanData> mapHideHumans = new List<HideHumanData>();
        [SerializeField] private bool hideHumanBrush, eraseHiddenCell;
        [SerializeField] private int selectedHideIndex;
        private readonly List<HideHuman> hidePreviews = new List<HideHuman>();
        private bool hidePreviewDirty;
        private GUIStyle hiddenCellStyle;

        private void DrawHideHumanTools()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            Color previous = GUI.backgroundColor;
            if (hideHumanBrush) GUI.backgroundColor = Color.green;
            bool selected = GUILayout.Toggle(hideHumanBrush, "Tô vùng HideHuman", "Button");
            GUI.backgroundColor = previous;
            if (selected != hideHumanBrush)
            {
                hideHumanBrush = selected;
                if (selected) { keyBrush = glassHouseBrush = eraser = false; }
                dragging = hasLastCell = false;
            }
            EditorGUILayout.BeginHorizontal();
            if (mapHideHumans.Count > 0)
            {
                var names = new string[mapHideHumans.Count];
                for (int i = 0; i < names.Length; i++) names[i] = $"Vùng {mapHideHumans[i].id} · {mapHideHumans[i].cells.Length} ô";
                selectedHideIndex = EditorGUILayout.Popup(Mathf.Clamp(selectedHideIndex, 0, names.Length - 1), names);
            }
            if (GUILayout.Button("+ Vùng mới", GUILayout.Width(100)))
            {
                RecordToolUndo("Add HideHuman region");
                int id = 1; foreach (var region in mapHideHumans) id = Mathf.Max(id, region.id + 1);
                mapHideHumans.Add(new HideHumanData { id = id });
                selectedHideIndex = mapHideHumans.Count - 1;
                hideHumanBrush = true; keyBrush = glassHouseBrush = eraser = false;
            }
            using (new EditorGUI.DisabledScope(mapHideHumans.Count == 0))
            {
                if (GUILayout.Button("Xóa vùng", GUILayout.Width(80)))
                {
                    RecordToolUndo("Delete HideHuman region");
                    ClearHidePreviews();
                    mapHideHumans.RemoveAt(Mathf.Clamp(selectedHideIndex, 0, mapHideHumans.Count - 1));
                    selectedHideIndex = Mathf.Max(0, selectedHideIndex - 1);
                    RebuildHidePreviews();
                    SceneView.RepaintAll();
                }
            }
            EditorGUILayout.EndHorizontal();
            eraseHiddenCell = EditorGUILayout.ToggleLeft("Xóa ô khỏi vùng ẩn (giữ Human)", eraseHiddenCell);
            if (hideHumanBrush)
                EditorGUILayout.LabelField("Kéo để tô tự do. Shift + kéo để xóa ô ẩn. Từng Human sẽ hiện khi có ô kề mở ra.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        private HideHumanData HiddenAt(Vector2Int cell)
        {
            foreach (var region in mapHideHumans) if (region.Contains(cell)) return region;
            return null;
        }

        private bool HiddenOverlaps(RectInt bounds)
        {
            foreach (var region in mapHideHumans)
                foreach (var cell in region.cells) if (bounds.Contains(cell)) return true;
            return false;
        }

        private void PaintHiddenCell(int x, int y)
        {
            var cell = new Vector2Int(x, y);
            HideHumanData existing = HiddenAt(cell);
            bool remove = eraseHiddenCell || Event.current.shift;
            if (remove)
            {
                if (existing == null) return;
                RecordToolUndo("Erase HideHuman cell");
                PrepareHidePreviewEdit();
                var cells = new List<Vector2Int>(existing.cells); cells.Remove(cell); existing.cells = cells.ToArray();
                return;
            }
            if (existing != null || colors[ToIndex(x,y)] < 0 || KeyAt(x,y) != null || GlassAt(x,y) != null) return;
            RecordToolUndo("Paint HideHuman region");
            PrepareHidePreviewEdit();
            if (mapHideHumans.Count == 0) { mapHideHumans.Add(new HideHumanData { id = 1 }); selectedHideIndex = 0; }
            selectedHideIndex = Mathf.Clamp(selectedHideIndex, 0, mapHideHumans.Count - 1);
            var region = mapHideHumans[selectedHideIndex];
            var area = new List<Vector2Int>(region.cells) { cell }; region.cells = area.ToArray();
        }

        private void DrawMapHideHumans(Rect board)
        {
            if (Event.current.type != EventType.Repaint) return;
            hiddenCellStyle ??= new GUIStyle(EditorStyles.boldLabel)
                { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.gray } };
            foreach (var region in mapHideHumans)
                foreach (Vector2Int cell in region.cells)
                {
                    Rect rect = new Rect(board.x + cell.x * cellSize, board.y + (size - 1 - cell.y) * cellSize, cellSize - 1, cellSize - 1);
                    EditorGUI.DrawRect(rect, Color.white);
                    GUI.Label(rect, "?", hiddenCellStyle);
                }
        }

        private void PrepareHidePreviewEdit()
        {
            if (hidePreviewDirty) return;
            ClearHidePreviews();
            hidePreviewDirty = true;
        }

        private void ClearHidePreviews()
        {
            foreach (var preview in hidePreviews) if (preview != null) preview.Release();
            hidePreviews.Clear();
        }

        private void RebuildHidePreviews()
        {
            ClearHidePreviews(); hidePreviewDirty = false;
            if (!HasBaseMap || previewRoot == null) return;
            foreach (var region in mapHideHumans)
            {
                if (region.cells.Length == 0) continue;
                var preview = HideHuman.Spawn(region, baseMap.Humans.CreateLayout(size), previewRoot.transform, false, previewHumans.Values);
                PreparePreview(preview.gameObject);
                hidePreviews.Add(preview);
            }
        }

        private HideHumanData[] ExportHideHumans()
        {
            var result = new List<HideHumanData>();
            foreach (var region in mapHideHumans) if (region.cells.Length > 0) result.Add(region.Copy());
            return result.ToArray();
        }

        private void LoadHideHumans()
        {
            mapHideHumans.Clear(); selectedHideIndex = 0;
            if (levelData.hideHumans != null)
                foreach (var region in levelData.hideHumans) if (region != null) mapHideHumans.Add(region.Copy());
        }

        private void TrimHiddenCells()
        {
            foreach (var region in mapHideHumans)
            {
                var cells = new List<Vector2Int>();
                foreach (var cell in region.cells)
                    if (cell.x >= 0 && cell.y >= 0 && cell.x < size && cell.y < size
                        && colors[ToIndex(cell.x,cell.y)] >= 0) cells.Add(cell);
                region.cells = cells.ToArray();
            }
        }
    }
}
