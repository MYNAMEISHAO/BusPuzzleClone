using System;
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
            DetectBaseMap();

            EditorApplication.playModeStateChanged += OnPlayModeChanged;

            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                RebuildPreview();
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            DestroyLevelPreview();
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                DestroyLevelPreview();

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

            DrawBaseMap();
            DrawAssetFields();
            try { Palette.ValidateConfig(); }
            catch (Exception ex) { EditorGUILayout.HelpBox(ex.Message, MessageType.Error); return; }
            editorTab = GUILayout.Toolbar(editorTab, new[] { "Vẽ bản đồ", "Xếp xe" });
            if (editorTab == 1)
            {
                if (GUILayout.Button("Lưu level", GUILayout.Height(30))) SaveData();
                EditorGUI.BeginChangeCheck();
                DrawCarEditor();
                if (EditorGUI.EndChangeCheck()) RebuildVehiclePreview();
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

    }
}
