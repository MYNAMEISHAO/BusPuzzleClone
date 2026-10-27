using System;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        private CarData pendingSwapCar;

        private Action DrawCarSwapControls(CarData car)
        {
            if (pendingSwapCar != null && FindCarColumn(pendingSwapCar) < 0) pendingSwapCar = null;
            bool selected = pendingSwapCar == car;
            string label = selected ? "✓ Đã chọn — Hủy đổi chỗ"
                : pendingSwapCar == null ? "Đổi chỗ…" : "Đổi với ô đã chọn";
            if (!DrawCarStateButton(label, selected)) return null;
            pendingLinkCar = null;
            if (selected) { pendingSwapCar = null; return null; }
            if (pendingSwapCar == null) { pendingSwapCar = car; Repaint(); return null; }
            CarData first = pendingSwapCar;
            // The caller records Undo and executes after drawing all rows.
            return () => SwapCars(first, car);
        }

        private void SwapCars(CarData first, CarData second)
        {
            int firstColumn = FindCarColumn(first), secondColumn = FindCarColumn(second);
            pendingSwapCar = null;
            if (firstColumn < 0 || secondColumn < 0 || first == second) return;
            var a = carColumns[firstColumn].cars;
            var b = carColumns[secondColumn].cars;
            int firstRow = a.IndexOf(first), secondRow = b.IndexOf(second);
            a[firstRow] = second;
            b[secondRow] = first;
        }

        private void DrawCarSwapStatus()
        {
            if (pendingSwapCar == null) return;
            int column = FindCarColumn(pendingSwapCar);
            if (column < 0) { pendingSwapCar = null; return; }
            int row = carColumns[column].cars.IndexOf(pendingSwapCar);
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Đổi chỗ: Cột {column + 1}, hàng {row + 1} → chọn ô xe thứ hai.");
            if (GUILayout.Button("Hủy", GUILayout.Width(50))) pendingSwapCar = null;
            EditorGUILayout.EndHorizontal();
        }
    }
}
