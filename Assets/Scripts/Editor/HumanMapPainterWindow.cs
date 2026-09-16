﻿using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow : EditorWindow
    {
        private const int MaxSize = 64;

        [SerializeField] private LevelData levelData;
        [SerializeField] private TileHuman humanPrefab;

        [SerializeField] private int size = 8;
        [SerializeField] private int requestedSize = 8;
        [SerializeField] private int selectedColor;
        [SerializeField] private int[] colors;

        [SerializeField] private bool eraser;
        [SerializeField] private float cellSize = 24f;
        [SerializeField] private float cellSpacing = 0.8f;

        private Vector2 scrollPosition;
        private GameObject previewRoot;

        private readonly Dictionary<int, TileHuman> previewHumans =
            new Dictionary<int, TileHuman>();

        private bool dragging;
        private Vector2Int lastCell;
        private bool hasLastCell;

        [MenuItem("Bus Puzzle 3D/Human Map Painter")]
        public static void Open()
        {
            GetWindow<HumanMapPainterWindow>("Human Map Painter");
        }

        private void OnEnable()
        {
            EnsureData();

            EditorApplication.playModeStateChanged += OnPlayModeChanged;

            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                RebuildPreview();
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            DestroyPreview();
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                DestroyPreview();

            if (state == PlayModeStateChange.EnteredEditMode)
                RebuildPreview();
        }

        private void EnsureData()
        {
            size = Mathf.Clamp(size, 1, MaxSize);
            requestedSize = size;

            if (colors != null && colors.Length == size * size)
                return;

            colors = new int[size * size];

            for (int i = 0; i < colors.Length; i++)
                colors[i] = -1;
        }

        private void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox(
                    "Stop Play Mode trước khi chỉnh sửa map.",
                    MessageType.Info);
                return;
            }

            EnsureValidArray();

            DrawAssetFields();
            try { Palette.ValidateConfig(); }
            catch (Exception ex) { EditorGUILayout.HelpBox(ex.Message, MessageType.Error); return; }
            editorTab = GUILayout.Toolbar(editorTab, new[] { "Vẽ bản đồ", "Xếp xe" });
            if (editorTab == 1)
            {
                if (GUILayout.Button("Lưu level", GUILayout.Height(30))) SaveData();
                DrawCarEditor();
                return;
            }
            DrawSizeControls();
            DrawImageImport();
            DrawPalette();
            DrawActions();

            cellSize = EditorGUILayout.Slider(
                "Kích thước ô hiển thị", cellSize, 10f, 40f);

            EditorGUILayout.LabelField(
                eraser
                    ? "Chế độ: Tẩy — kéo chuột để xóa người."
                    : $"Chế độ: Tô màu {selectedColor} — tô đè để đổi màu.");
            EditorGUI.BeginChangeCheck();

            cellSpacing = EditorGUILayout.Slider(
                "Khoảng cách người", cellSpacing, 0.1f, 1.5f);

            if (EditorGUI.EndChangeCheck())
                RebuildPreview();
            DrawMap();

            // MouseUp ngoài vùng map cũng phải kết thúc nét tô.
            if (Event.current.rawType == EventType.MouseUp)
            {
                dragging = false;
                hasLastCell = false;
            }
        }

        private void EnsureValidArray()
        {
            if (colors == null || colors.Length != size * size)
                EnsureData();
        }

        private void DrawAssetFields()
        {
            EditorGUILayout.BeginHorizontal();

            levelData = (LevelData)EditorGUILayout.ObjectField(
                "Level Data", levelData, typeof(LevelData), false);

            using (new EditorGUI.DisabledScope(levelData == null))
            {
                if (GUILayout.Button("Nạp", GUILayout.Width(60)))
                    LoadData();
            }

            EditorGUILayout.EndHorizontal();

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
                }
                DrawSwatch(rect, entry.colorIndex, entry.colorIndex.ToString(),
                    !eraser && selectedColor == entry.colorIndex);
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

            EditorGUILayout.EndHorizontal();
        }

        private void DrawMap()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(
                scrollPosition,
                GUILayout.ExpandHeight(true));

            float pixels = size * cellSize;

            Rect board = GUILayoutUtility.GetRect(
                pixels, pixels,
                GUILayout.Width(pixels),
                GUILayout.Height(pixels));

            EditorGUI.DrawRect(board, new Color(0.1f, 0.1f, 0.1f));

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // y = 0 nằm phía dưới, giống tọa độ map 3D.
                    Rect cell = new Rect(
                        board.x + x * cellSize,
                        board.y + (size - 1 - y) * cellSize,
                        cellSize - 1,
                        cellSize - 1);

                    int colorIndex = colors[ToIndex(x, y)];

                    Color color = colorIndex < 0
                        ? new Color(0.22f, 0.22f, 0.22f)
                        : Palette.TryGet(colorIndex, out var entry) ? entry.displayColor : Color.magenta;
                    color.a = 1f;

                    EditorGUI.DrawRect(cell, color);
                }
            }

            HandlePainting(board);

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

            int x = Mathf.FloorToInt(
                (e.mousePosition.x - board.x) / cellSize);

            int screenY = Mathf.FloorToInt(
                (e.mousePosition.y - board.y) / cellSize);

            var current = new Vector2Int(x, size - 1 - screenY);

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

            int index = ToIndex(x, y);
            int newColor = eraser ? -1 : selectedColor;

            if (colors[index] == newColor)
                return;

            colors[index] = newColor;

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

        private void EnsurePreviewRoot()
        {
            if (previewRoot != null)
                return;

            previewRoot = new GameObject("Human Map Painter Preview");
            previewRoot.hideFlags = HideFlags.HideAndDontSave;
        }

        private TileHuman CreatePreviewHuman(int x, int y)
        {
            TileHuman human;

            if (humanPrefab != null)
            {
                human = Instantiate(
                    humanPrefab, previewRoot.transform);

                // Preview không chạy các hành vi của prefab.
                foreach (var behaviour in
                         human.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    behaviour.enabled = false;
                }
            }
            else
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(previewRoot.transform, false);
                go.transform.localScale = new Vector3(0.65f, 0.9f, 0.65f);

                human = go.AddComponent<TileHuman>();
                human.enabled = false;
            }

            human.gameObject.name = $"Human [{x}, {y}]";
            human.gameObject.hideFlags = HideFlags.HideAndDontSave;

            float half = (size - 1) * 0.5f;

            human.transform.localPosition = new Vector3(
                (x - half) * cellSpacing,
                 humanPrefab == null ? 0.45f : 0f,
                (y - half) * cellSpacing
            );

            foreach (var collider in
                     human.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            return human;
        }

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

            EnsurePreviewRoot();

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

            int[] resized = new int[newSize * newSize];

            for (int i = 0; i < resized.Length; i++)
                resized[i] = -1;

            int overlap = Mathf.Min(size, newSize);

            for (int y = 0; y < overlap; y++)
                for (int x = 0; x < overlap; x++)
                    resized[y * newSize + x] = colors[ToIndex(x, y)];

            size = requestedSize = newSize;
            colors = resized;

            RebuildPreview();
        }

        private void ClearMap()
        {
            for (int i = 0; i < colors.Length; i++)
                colors[i] = -1;

            RebuildPreview();
        }

        private void LoadData()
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

            size = requestedSize = loadedSize;
            colors = (int[])loadedColors.Clone();
            LoadCars();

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
            if (!CarLayoutValidation.Validate(colors, ExportCars(), out string error))
            {
                editorTab = 1;
                EditorUtility.DisplayDialog("Không thể lưu level", error, "OK");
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

                    levelData = CreateInstance<LevelData>();
                    levelData.lines = Array.Empty<CarLineData>();

                    AssetDatabase.CreateAsset(levelData, path);
                }
            }

            Undo.RecordObject(levelData, "Save Human Map");

            levelData.size = size;
            levelData.colors = (int[])colors.Clone();
            levelData.lines = ExportCars();
            levelData.maxSlot = waitSlotCount;

            EditorUtility.SetDirty(levelData);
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
