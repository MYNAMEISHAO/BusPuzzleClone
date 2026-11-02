using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow : EditorWindow
    {
        private void DrawAssetFields()
        {
            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginChangeCheck();
            LevelData selectedLevel = (LevelData)EditorGUILayout.ObjectField(
                "Level Data", levelData, typeof(LevelData), false);
            if (EditorGUI.EndChangeCheck())
            {
                RecordToolUndo("Select level design");
                levelData = selectedLevel;
                SyncToolLevel();
                if (levelData != null) LoadData(false);
                else waitSlotCount = 5;
            }

            using (new EditorGUI.DisabledScope(levelData == null))
            {
                if (GUILayout.Button("Nạp", GUILayout.Width(60)))
                    LoadData();
            }

            EditorGUILayout.EndHorizontal();

            if (editorTab == 1) return;

            EditorGUI.BeginChangeCheck();

            humanPrefab = (TileHuman)EditorGUILayout.ObjectField(
                "Human Prefab", humanPrefab, typeof(TileHuman), false);

            if (EditorGUI.EndChangeCheck())
                RebuildPreview();

            EditorGUILayout.HelpBox(
                "Human Prefab chỉ dùng để preview. Để trống sẽ dùng cube. " +
                "Preview không được lưu vào scene.",
                MessageType.Info);
        }

        private void DrawSizeControls()
        {
            EditorGUILayout.BeginHorizontal();

            requestedSize = EditorGUILayout.IntSlider(
                "Kích thước map", requestedSize, 1, MaxSize);

            if (GUILayout.Button("Áp dụng", GUILayout.Width(80)))
                ResizeMap(requestedSize);

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPalette()
        {
            EditorGUILayout.LabelField("Bảng màu", EditorStyles.boldLabel);
            if (!Palette.TryGet(selectedColor, out _) && Palette.Colors.Count > 0)
                selectedColor = Palette.Colors[0].colorIndex;
            int perRow = Mathf.Max(1, (int)((position.width - 20) / 64));
            int i = 0;
            EditorGUILayout.BeginHorizontal();
            foreach (var entry in Palette.Colors)
            {
                if (i > 0 && i % perRow == 0)
                {
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                }
                i++;
                Rect rect = GUILayoutUtility.GetRect(60, 32, GUILayout.Width(60));
                if (GUI.Button(rect, ""))
                {
                    selectedColor = entry.colorIndex;
                    eraser = false;
                    keyBrush = false;
                    glassHouseBrush = false;
                    hideHumanBrush = false;
                }
                DrawSwatch(rect, entry.colorIndex, entry.colorIndex.ToString(), !hideHumanBrush && !glassHouseBrush && !keyBrush && !eraser && selectedColor == entry.colorIndex);
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawActions()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Lưu", GUILayout.Height(30)))
                SaveData();

            if (GUILayout.Button("Clear()", GUILayout.Height(30)))
            {
                if (EditorUtility.DisplayDialog(
                        "Clear map",
                        "Xóa toàn bộ người trên bản vẽ hiện tại?",
                        "Xóa", "Hủy"))
                {
                    ClearMap();
                }
            }

            eraser = GUILayout.Toggle(
                eraser, "Tẩy", "Button", GUILayout.Height(30));
            if (eraser) { keyBrush = false; glassHouseBrush = false; hideHumanBrush = false; }

            EditorGUILayout.EndHorizontal();
        }

    }
}
