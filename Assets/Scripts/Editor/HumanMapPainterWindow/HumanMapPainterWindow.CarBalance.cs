using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        private static bool DrawCarStateButton(string label, bool selected)
        {
            // Match the native selected Button style used by the map's Key toggle.
            return GUILayout.Toggle(selected, label, "Button") != selected;
        }

        private static Color BalanceColor(int humans, int seats) => humans == seats
            ? new Color(.3f, .85f, .45f) : seats < humans ? new Color(1f, .74f, .25f) : new Color(1f, .4f, .4f);

        private static string BalanceText(int humans, int seats) => humans == seats
            ? "ĐỦ" : seats < humans ? $"THIẾU {humans - seats}" : $"THỪA {seats - humans}";

        private void DrawBalanceLabel(string text, Color color)
        {
            var style = new GUIStyle(EditorStyles.boldLabel);
            style.normal.textColor = color;
            EditorGUILayout.LabelField(text, style);
        }

        // Outside the car scroll view: always visible while editing any row.
        private void DrawCarBalanceDock()
        {
            var humans = HumanCounts();
            var seats = SeatCounts();
            var ids = new SortedSet<int>(humans.Keys); ids.UnionWith(seats.Keys);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("SỐ GHẾ THEO MÀU · Xanh: đủ / Vàng: thiếu / Đỏ: thừa", EditorStyles.boldLabel);
            int cols = Mathf.Max(1, (int)((position.width - 24) / 180));
            int rows = (ids.Count + cols - 1) / cols;
            balanceScroll = EditorGUILayout.BeginScrollView(balanceScroll, GUILayout.Height(Mathf.Clamp(rows * 27 + 5, 32, 115)));
            int index = 0;
            EditorGUILayout.BeginHorizontal();
            foreach (int id in ids)
            {
                if (index > 0 && index % cols == 0) { EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); }
                index++;
                humans.TryGetValue(id, out int h); seats.TryGetValue(id, out int s);
                Rect rect = GUILayoutUtility.GetRect(174, 24, GUILayout.Width(174));
                EditorGUI.DrawRect(rect, BalanceColor(h, s) * new Color(1, 1, 1, .22f));
                Rect swatch = new Rect(rect.x + 3, rect.y + 4, 16, 16);
                if (Palette.TryGet(id, out var entry)) EditorGUI.DrawRect(swatch, entry.displayColor);
                if (GUI.Button(new Rect(rect.x + 23, rect.y, rect.width - 23, rect.height), $"{id}: {s}/{h} · {BalanceText(h, s)}", EditorStyles.miniButton))
                    selectedCarColor = id;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();
            int locks = 0;
            foreach (var column in carColumns) foreach (var car in column.cars)
                if (car.SpecialType == CarSpecialType.Locked) locks++;
            DrawBalanceLabel($"KEY {mapKeys.Count} / LOCK {locks} · {BalanceText(mapKeys.Count, locks)}", BalanceColor(mapKeys.Count, locks));
            EditorGUILayout.EndVertical();
        }

        private void DrawCarSpecialControls(CarData car)
        {
            CarSpecialType type = car.SpecialType;
            EditorGUILayout.BeginHorizontal();
            if (DrawCarStateButton(type == CarSpecialType.Hidden ? "✓ Hidden" : "Hidden", type == CarSpecialType.Hidden))
            {
                RecordToolUndo("Change car type");
                car.SetSpecialType(type == CarSpecialType.Hidden ? CarSpecialType.Normal : CarSpecialType.Hidden);
            }
            if (DrawCarStateButton(type == CarSpecialType.Locked ? "✓ LOCK" : "Lock", type == CarSpecialType.Locked))
            {
                RecordToolUndo("Change car type");
                car.SetSpecialType(type == CarSpecialType.Locked ? CarSpecialType.Normal : CarSpecialType.Locked);
            }
            EditorGUILayout.EndHorizontal();
        }
    }
}
