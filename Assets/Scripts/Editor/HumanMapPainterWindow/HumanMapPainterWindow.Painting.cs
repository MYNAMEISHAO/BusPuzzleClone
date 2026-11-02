using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow : EditorWindow
    {
        private void DrawMap()
        {
            scrollPosition = EditorGUILayout.BeginScrollView( scrollPosition, GUILayout.ExpandHeight(true));

            float pixels = size * cellSize;

            Rect board = GUILayoutUtility.GetRect( pixels, pixels, GUILayout.Width(pixels), GUILayout.Height(pixels));

            EditorGUI.DrawRect(board, new Color(0.1f, 0.1f, 0.1f));

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // y = 0 nằm phía dưới, giống tọa độ map 3D.
                    Rect cell = new Rect( board.x + x * cellSize, board.y + (size - 1 - y) * cellSize, cellSize - 1, cellSize - 1);

                    int colorIndex = colors[ToIndex(x, y)];

                    Color color = colorIndex < 0 ? new Color(0.22f, 0.22f, 0.22f) : Palette.TryGet(colorIndex, out var entry) ? entry.displayColor : Color.magenta;
                    color.a = 1f;

                    EditorGUI.DrawRect(cell, color);
                }
            }

            DrawMapHideHumans(board);
            DrawMapKeys(board);
            DrawMapGlassHouses(board);
            HandlePainting(board);
            if (Event.current.type == EventType.MouseMove && (keyBrush || glassHouseBrush)) Repaint();

            EditorGUILayout.EndScrollView();
        }

        private void HandlePainting(Rect board)
        {
            Event e = Event.current;

            if (e.button != 0)
                return;

            if (e.type == EventType.MouseDown &&
                board.Contains(e.mousePosition))
            {
                dragging = true;
                strokeUndoRecorded = false;
                hasLastCell = false;
            }

            if (!dragging ||
                (e.type != EventType.MouseDown &&
                 e.type != EventType.MouseDrag))
            {
                return;
            }

            if (!board.Contains(e.mousePosition))
            {
                // Không nối nét xuyên map khi chuột đi ra rồi quay lại.
                hasLastCell = false;
                return;
            }

            int x = Mathf.FloorToInt( (e.mousePosition.x - board.x) / cellSize);

            int screenY = Mathf.FloorToInt( (e.mousePosition.y - board.y) / cellSize);

            var current = new Vector2Int(x, size - 1 - screenY);

            if (keyBrush)
            {
                if (e.type == EventType.MouseDown) PlaceKey(current.x, current.y);
                dragging = false;
                hasLastCell = false;
                e.Use(); Repaint();
                return;
            }

            if (glassHouseBrush)
            {
                if (e.type == EventType.MouseDown) PlaceGlass(current.x, current.y);
                dragging = false;
                hasLastCell = false;
                e.Use(); Repaint();
                return;
            }

            if (hasLastCell)
                PaintLine(lastCell, current);
            else
                PaintCell(current.x, current.y);

            lastCell = current;
            hasLastCell = true;

            e.Use();
            Repaint();
            SceneView.RepaintAll();
        }

        // Nối các ô giữa hai sự kiện chuột để kéo nhanh không bị đứt nét.
        private void PaintLine(Vector2Int from, Vector2Int to)
        {
            int x = from.x;
            int y = from.y;

            int dx = Mathf.Abs(to.x - x);
            int dy = -Mathf.Abs(to.y - y);
            int sx = x < to.x ? 1 : -1;
            int sy = y < to.y ? 1 : -1;
            int error = dx + dy;

            while (true)
            {
                PaintCell(x, y);

                if (x == to.x && y == to.y)
                    break;

                int twiceError = error * 2;

                if (twiceError >= dy)
                {
                    error += dy;
                    x += sx;
                }

                if (twiceError <= dx)
                {
                    error += dx;
                    y += sy;
                }
            }
        }

        private void PaintCell(int x, int y)
        {
            if (x < 0 || y < 0 || x >= size || y >= size)
                return;

            if (!HasBaseMap) return;
            if (hideHumanBrush) { PaintHiddenCell(x,y); return; }
            var key = KeyAt(x, y);
            if (key != null)
            {
                if (eraser) { RecordToolUndo("Erase map key"); mapKeys.Remove(key); RebuildPreview(); }
                return;
            }
            var house = GlassAt(x, y);
            if (house != null && eraser)
            {
                RecordToolUndo("Erase GlassHouse");
                mapGlassHouses.Remove(house);
                RebuildPreview();
                return;
            }
            int index = ToIndex(x, y);
            int newColor = eraser ? -1 : selectedColor;

            if (colors[index] == newColor)
                return;

            RecordToolUndo(eraser ? "Erase humans" : "Paint humans");
            PrepareHidePreviewEdit();
            colors[index] = newColor;
            if (newColor < 0) TrimHiddenCells();

            if (newColor < 0)
            {
                RemovePreviewHuman(index);
                return;
            }

            EnsurePreviewRoot();

            if (!previewHumans.TryGetValue(index, out TileHuman human) ||
                human == null)
            {
                human = CreatePreviewHuman(x, y);
                previewHumans[index] = human;
            }

            // Tô đè: đổi màu trên chính đối tượng đã có.
            human.SetEditorPreview(x, y, newColor);
        }

    }
}
