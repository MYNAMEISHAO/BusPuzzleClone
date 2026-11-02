using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        [SerializeField] private List<GlassHouseData> mapGlassHouses = new List<GlassHouseData>();
        [SerializeField] private bool glassHouseBrush;
        [SerializeField, Min(1)] private int glassWidth = 2, glassHeight = 2;
        [SerializeField, Min(1)] private int glassRequiredBoarded = 5;
        private int selectedGlassIndex = -1;
        private readonly List<GlassHouse> glassPreviews = new List<GlassHouse>();

        private void DrawGlassHouseTools()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            bool selected = GUILayout.Toggle(glassHouseBrush, "Đặt GlassHouse", "Button", GUILayout.Height(26));
            if (selected != glassHouseBrush)
            {
                glassHouseBrush = selected;
                selectedGlassIndex = -1;
                dragging = hasLastCell = false;
                if (selected) { keyBrush = false; eraser = false; hideHumanBrush = false; }
            }
            GUILayout.Label($"Đã đặt: {mapGlassHouses.Count}", GUILayout.Width(85));
            EditorGUILayout.EndHorizontal();

            float previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 65f;
            EditorGUILayout.BeginHorizontal();
            glassWidth = Mathf.Clamp(EditorGUILayout.IntField("Rộng (ô)", glassWidth), 1, size);
            glassHeight = Mathf.Clamp(EditorGUILayout.IntField("Dài (ô)", glassHeight), 1, size);
            EditorGUIUtility.labelWidth = 115f;
            glassRequiredBoarded = Mathf.Max(1, EditorGUILayout.IntField("Human cần lên xe", glassRequiredBoarded));
            EditorGUILayout.EndHorizontal();
            EditorGUIUtility.labelWidth = previousLabelWidth;

            if (glassHouseBrush && selectedGlassIndex >= 0 && selectedGlassIndex < mapGlassHouses.Count)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label($"GlassHouse #{selectedGlassIndex + 1}", GUILayout.Width(105));
                if (GUILayout.Button("Áp dụng")) ApplySelectedGlass();
                if (GUILayout.Button("Đặt mới")) { selectedGlassIndex = -1; GUI.FocusControl(null); }
                if (GUILayout.Button("Xóa")) DeleteSelectedGlass();
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.LabelField(glassHouseBrush
                ? "Bấm góc trên-trái để đặt; bấm vùng kính có sẵn để sửa."
                : "Nhập kích thước, số mở khóa rồi bật Đặt GlassHouse.", EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }

        private GlassHouseData GlassAt(int x, int y)
        {
            foreach (GlassHouseData house in mapGlassHouses)
                if (house.Bounds.Contains(new Vector2Int(x, y))) return house;
            return null;
        }

        private GlassHouseData GlassAtCursor(int x, int y) => new GlassHouseData
        {
            x = x, y = y - glassHeight + 1, width = glassWidth,
            height = glassHeight, requiredBoarded = glassRequiredBoarded
        };

        private bool CanPlaceGlass(GlassHouseData candidate, GlassHouseData replacing = null)
        {
            if (HiddenOverlaps(candidate.Bounds)) return false;
            if (candidate.width < 1 || candidate.height < 1 || candidate.requiredBoarded < 1 ||
                candidate.x < 0 || candidate.y < 0 || candidate.x >= size || candidate.y >= size ||
                candidate.width > size - candidate.x || candidate.height > size - candidate.y) return false;
            foreach (var key in mapKeys) if (key.Bounds.Overlaps(candidate.Bounds)) return false;
            foreach (var house in mapGlassHouses)
                if (!ReferenceEquals(house, replacing) && house.Bounds.Overlaps(candidate.Bounds)) return false;
            for (int y = candidate.y; y < candidate.y + candidate.height; y++)
            for (int x = candidate.x; x < candidate.x + candidate.width; x++)
                if (colors[ToIndex(x, y)] >= 0) return true;
            return false;
        }

        private void PlaceGlass(int x, int y)
        {
            GlassHouseData existing = GlassAt(x, y);
            if (existing != null)
            {
                selectedGlassIndex = mapGlassHouses.IndexOf(existing);
                glassWidth = existing.width;
                glassHeight = existing.height;
                glassRequiredBoarded = existing.requiredBoarded;
                GUI.FocusControl(null);
                return;
            }
            GlassHouseData candidate = GlassAtCursor(x, y);
            if (!CanPlaceGlass(candidate))
            {
                ShowNotification(new GUIContent("Vùng kính phải nằm trong map, chứa Human và không chồng Key/GlassHouse."));
                return;
            }
            RecordToolUndo("Place GlassHouse");
            mapGlassHouses.Add(candidate);
            selectedGlassIndex = -1;
            RebuildPreview();
        }

        private void ApplySelectedGlass()
        {
            GlassHouseData previous = mapGlassHouses[selectedGlassIndex];
            // Resizing keeps the same top-left cell used when placing the house.
            GlassHouseData replacement = GlassAtCursor(previous.x, previous.y + previous.height - 1);
            if (!CanPlaceGlass(replacement, previous))
            {
                ShowNotification(new GUIContent("Kích thước mới vượt map, chồng vùng khác hoặc không chứa Human."));
                return;
            }
            RecordToolUndo("Edit GlassHouse");
            mapGlassHouses[selectedGlassIndex] = replacement;
            GUI.FocusControl(null);
            RebuildPreview();
        }

        private void DeleteSelectedGlass()
        {
            RecordToolUndo("Delete GlassHouse");
            mapGlassHouses.RemoveAt(selectedGlassIndex);
            selectedGlassIndex = -1;
            GUI.FocusControl(null);
            RebuildPreview();
        }

        private Rect GlassRect(Rect board, GlassHouseData house) => new Rect(
            board.x + house.x * cellSize,
            board.y + (size - house.y - house.height) * cellSize,
            house.width * cellSize - 1, house.height * cellSize - 1);

        private void DrawMapGlassHouses(Rect board)
        {
            for (int i = 0; i < mapGlassHouses.Count; i++)
            {
                GlassHouseData house = mapGlassHouses[i];
                Rect rect = GlassRect(board, house);
                EditorGUI.DrawRect(rect, new Color(.17f, .7f, 1f, .55f));
                if (glassHouseBrush && i == selectedGlassIndex)
                {
                    Color border = Color.white;
                    EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 2), border);
                    EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 2, rect.width, 2), border);
                    EditorGUI.DrawRect(new Rect(rect.x, rect.y, 2, rect.height), border);
                    EditorGUI.DrawRect(new Rect(rect.xMax - 2, rect.y, 2, rect.height), border);
                }
                GUI.Label(rect, $"GLASS {i + 1}\n0/{house.requiredBoarded}",
                    new GUIStyle(EditorStyles.whiteBoldLabel) { alignment = TextAnchor.MiddleCenter });
            }
            if (!glassHouseBrush || !board.Contains(Event.current.mousePosition)) return;
            int x = Mathf.FloorToInt((Event.current.mousePosition.x - board.x) / cellSize);
            int y = size - 1 - Mathf.FloorToInt((Event.current.mousePosition.y - board.y) / cellSize);
            if (GlassAt(x, y) != null) return; // This click selects an existing house.
            GlassHouseData candidate = GlassAtCursor(x, y);
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(GlassRect(board, candidate), CanPlaceGlass(candidate)
                    ? new Color(.4f, .9f, 1f, .28f) : new Color(1f, .2f, .2f, .4f));
        }

        private GlassHouseData[] ExportGlassHouses()
        {
            var result = new GlassHouseData[mapGlassHouses.Count];
            for (int i = 0; i < result.Length; i++) result[i] = mapGlassHouses[i].Copy();
            return result;
        }

        private void LoadGlassHouses()
        {
            mapGlassHouses.Clear();
            selectedGlassIndex = -1;
            if (levelData.glassHouses == null) return;
            foreach (GlassHouseData house in levelData.glassHouses)
                if (house != null) mapGlassHouses.Add(house.Copy());
        }

        private void ClearGlassPreviews()
        {
            foreach (GlassHouse preview in glassPreviews) if (preview != null) preview.Release();
            glassPreviews.Clear();
        }

        private void RebuildGlassPreviews()
        {
            ClearGlassPreviews();
            if (mapGlassHouses.Count == 0) return;
            HumanGridLayout layout = baseMap.Humans.CreateLayout(size);
            foreach (GlassHouseData entry in mapGlassHouses)
            {
                GlassHouse preview = GlassHouse.Spawn(entry, layout, previewRoot.transform, false, previewHumans.Values);
                PreparePreview(preview.gameObject);
                // TMP must remain enabled to rebuild its preview mesh.
                foreach (var label in preview.GetComponentsInChildren<TMPro.TextMeshPro>(true)) label.enabled = true;
                glassPreviews.Add(preview);
            }
        }
    }
}
