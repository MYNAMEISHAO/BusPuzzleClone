using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow : EditorWindow
    {
        private void LoadData(bool recordUndo = true)
        {
            if (levelData == null)
                return;

            int loadedSize = levelData.size;
            int[] loadedColors = levelData.colors;

            if (loadedSize < 1 || loadedSize > MaxSize ||
                loadedColors == null ||
                loadedColors.Length != loadedSize * loadedSize)
            {
                EditorUtility.DisplayDialog(
                    "Không thể nạp",
                    "Kích thước hoặc mảng màu không hợp lệ.",
                    "OK");
                return;
            }

            foreach (int colorIndex in loadedColors)
            {
                if (colorIndex < -1 ||
                    (colorIndex >= 0 && !Palette.TryGet(colorIndex, out _)))
                {
                    EditorUtility.DisplayDialog(
                        "Không thể nạp",
                        "Dữ liệu có màu không nằm trong palette.",
                        "OK");
                    return;
                }
            }

            if (!HideHumanRules.Validate(loadedSize, loadedColors, levelData.hideHumans,
                levelData.keys, levelData.glassHouses, out string hideLoadError))
            {
                EditorUtility.DisplayDialog("Không thể nạp HideHuman", hideLoadError, "OK");
                return;
            }
            if (recordUndo) RecordToolUndo("Load level design");
            size = requestedSize = loadedSize;
            colors = (int[])loadedColors.Clone();
            LoadCars();
            LoadKeys();
            LoadGlassHouses();
            LoadHideHumans();
            DestroyLevelPreview();
            DetectBaseMap();

            RebuildPreview();
            Repaint();
        }

        private void SaveData()
        {
            try { Palette.ValidateConfig(); }
            catch (Exception ex) { EditorUtility.DisplayDialog("Không thể lưu", ex.Message, "OK"); return; }
            foreach (int id in colors)
            {
                if (id < -1 || (id >= 0 && !Palette.TryGet(id, out _)))
                {
                    EditorUtility.DisplayDialog("Không thể lưu", "Map có ID màu không hợp lệ: " + id, "OK");
                    return;
                }
            }
            if (!CarLayoutValidation.Validate(colors, ExportCars(), out string error)
                || !CarLinkRules.Validate(ExportCars(), waitSlotCount, out error)
                || !LevelKeyRules.Validate(size, colors, mapKeys, ExportCars(), out error))
            {
                editorTab = 1;
                EditorUtility.DisplayDialog("Không thể lưu level", error, "OK");
                return;
            }
            if (!GlassHouseRules.Validate(size, colors, mapKeys, mapGlassHouses, out error))
            {
                editorTab = 0;
                EditorUtility.DisplayDialog("Không thể lưu GlassHouse", error, "OK");
                return;
            }
            if (!HideHumanRules.Validate(size, colors, ExportHideHumans(), mapKeys, mapGlassHouses, out error))
            {
                editorTab = 0;
                EditorUtility.DisplayDialog("Không thể lưu HideHuman", error, "OK");
                return;
            }
            if (levelData == null)
            {
                string path = EditorUtility.SaveFilePanelInProject(
                    "Lưu Human Map",
                    "LevelData",
                    "asset",
                    "Chọn nơi lưu LevelData.");

                if (string.IsNullOrEmpty(path))
                    return;

                // Ghi toàn bộ bản thiết kế vào asset được chọn.
                var existing = AssetDatabase.LoadAssetAtPath<LevelData>(path);

                if (existing != null)
                {
                    levelData = existing;
                }
                else
                {
                    if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                    {
                        EditorUtility.DisplayDialog(
                            "Không thể lưu",
                            "Đường dẫn đang chứa asset khác loại LevelData.",
                            "OK");
                        return;
                    }

                    levelData = LevelDataCreation.CreateData();
                    levelData.lines = Array.Empty<CarLineData>();

                    AssetDatabase.CreateAsset(levelData, path);
                }
            }

            Undo.RecordObject(levelData, "Save Human Map");

            levelData.size = size;
            levelData.colors = (int[])colors.Clone();
            levelData.lines = ExportCars();
            levelData.keys = ExportKeys();
            levelData.glassHouses = ExportGlassHouses();
            levelData.hideHumans = ExportHideHumans();
            levelData.maxSlot = waitSlotCount;

            EditorUtility.SetDirty(levelData);
            SyncToolLevel();
            AssetDatabase.SaveAssets();

            EditorGUIUtility.PingObject(levelData);
            ShowNotification(new GUIContent("Đã lưu map"));
        }

        private int ToIndex(int x, int y)
        {
            return y * size + x;
        }

    }
}
