using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        [SerializeField] private List<MapKeyData> mapKeys = new List<MapKeyData>();
        [SerializeField] private bool keyBrush;
        [SerializeField] private int keySize;
        private readonly List<Key> keyPreviews = new List<Key>();

        private void DrawKeyTools()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            bool selected = GUILayout.Toggle(keyBrush, "Đặt KEY", "Button", GUILayout.Width(100));
            if (selected != keyBrush) { keyBrush = selected; eraser = false; if (selected) { glassHouseBrush = false; hideHumanBrush = false; } }
            keySize = GUILayout.Toolbar(keySize, new[] { "Ngang 5 × 4 ô", "Ngang 4 × 3 ô" });
            EditorGUILayout.EndHorizontal();
            if (keyBrush) EditorGUILayout.HelpBox("Bấm góc trên-trái của vùng Key. Human trong vùng được xóa. Dùng Tẩy để xóa cả Key.", MessageType.Info);
        }

        private MapKeyData KeyAt(int x, int y)
        {
            foreach (var key in mapKeys)
                if (key.Bounds.Contains(new Vector2Int(x, y))) return key;
            return null;
        }

        private bool CanPlaceKey(MapKeyData key)
        {
            if (HiddenOverlaps(key.Bounds)) return false;
            if (key.x < 0 || key.y < 0 || key.x + key.width > size || key.y + key.height > size) return false;
            foreach (var other in mapKeys) if (other.Bounds.Overlaps(key.Bounds)) return false;
            foreach (var house in mapGlassHouses) if (house.Bounds.Overlaps(key.Bounds)) return false;
            return true;
        }

        private MapKeyData KeyAtCursor(int x, int y)
        {
            int height = keySize == 0 ? 4 : 3;
            return new MapKeyData { x = x, y = y - height + 1, width = height + 1, height = height };
        }

        private void PlaceKey(int x, int y)
        {
            var key = KeyAtCursor(x, y);
            if (!CanPlaceKey(key)) { ShowNotification(new GUIContent("Key vượt biên hoặc chồng lên Key khác.")); return; }
            RecordToolUndo("Place map key");
            mapKeys.Add(key);
            for (int row = key.y; row < key.y + key.height; row++)
            for (int col = key.x; col < key.x + key.width; col++) colors[ToIndex(col, row)] = -1;
            RebuildPreview();
        }

        private Rect KeyRect(Rect board, MapKeyData key) => new Rect(board.x + key.x * cellSize,
            board.y + (size - key.y - key.height) * cellSize, key.width * cellSize - 1, key.height * cellSize - 1);

        private void DrawMapKeys(Rect board)
        {
            for (int i = 0; i < mapKeys.Count; i++)
            {
                Rect r = KeyRect(board, mapKeys[i]);
                EditorGUI.DrawRect(r, new Color(.75f, .48f, .06f));
                GUI.Label(r, $"KEY {i + 1}\n{mapKeys[i].width} × {mapKeys[i].height}",
                    new GUIStyle(EditorStyles.whiteBoldLabel) { alignment = TextAnchor.MiddleCenter });
            }
            if (!keyBrush || !board.Contains(Event.current.mousePosition)) return;
            int x = Mathf.FloorToInt((Event.current.mousePosition.x - board.x) / cellSize);
            int y = size - 1 - Mathf.FloorToInt((Event.current.mousePosition.y - board.y) / cellSize);
            var candidate = KeyAtCursor(x, y);
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(KeyRect(board, candidate), CanPlaceKey(candidate)
                    ? new Color(.3f, 1f, .4f, .25f) : new Color(1f, .2f, .2f, .4f));
        }

        private MapKeyData[] ExportKeys()
        {
            var result = new MapKeyData[mapKeys.Count];
            for (int i = 0; i < result.Length; i++) result[i] = mapKeys[i].Copy();
            return result;
        }

        private void LoadKeys()
        {
            mapKeys.Clear();
            if (levelData.keys != null) foreach (var key in levelData.keys)
                if (key != null) mapKeys.Add(key.Copy());
        }

        private void ClearKeyPreviews()
        {
            foreach (var preview in keyPreviews) preview.Release();
            keyPreviews.Clear();
        }

        private void RebuildKeyPreviews()
        {
            ClearKeyPreviews();
            var layout = baseMap.Humans.CreateLayout(size);
            foreach (var key in mapKeys)
            {
                var preview = Key.Spawn(key, layout, previewRoot.transform, false);
                PreparePreview(preview.gameObject);
                keyPreviews.Add(preview);
            }
        }
    }
}
