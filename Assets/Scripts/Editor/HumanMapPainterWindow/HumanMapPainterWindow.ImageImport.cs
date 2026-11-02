using System;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        [SerializeField] private ImageSampling importSampling = ImageSampling.Dominant;
        [SerializeField] private float importSaturation = 1f, importContrast = 1f, importExposure;
        [SerializeField] private bool showImportAdjustments;
        private Texture2D importPreview;
        private int importPreviewSize;

        private ImageImportOptions ImportOptions => new ImageImportOptions
        {
            sampling = importSampling, saturation = importSaturation,
            contrast = importContrast, exposure = importExposure
        };

        private void DrawImageImport()
        {
            EditorGUI.BeginChangeCheck();
            sourceImage = (Texture2D)EditorGUILayout.ObjectField("Ảnh nguồn", sourceImage, typeof(Texture2D), false);
            keepAspect = EditorGUILayout.Toggle("Giữ tỷ lệ ảnh", keepAspect);
            importSampling = (ImageSampling)EditorGUILayout.Popup("Cách lấy màu", (int)importSampling,
                new[] { "Giữ màu chủ đạo (đề xuất)", "Trung bình — ảnh / chuyển sắc", "Giữ pixel gốc — pixel art" });
            showImportAdjustments = EditorGUILayout.Foldout(showImportAdjustments, "Tinh chỉnh màu", true);
            if (showImportAdjustments)
            {
                importSaturation = EditorGUILayout.Slider("Độ đậm màu", importSaturation, 0f, 1.8f);
                importContrast = EditorGUILayout.Slider("Tương phản", importContrast, .5f, 1.5f);
                importExposure = EditorGUILayout.Slider("Độ sáng (EV)", importExposure, -1.5f, 1.5f);
                alphaThreshold = EditorGUILayout.Slider("Ngưỡng trong suốt", alphaThreshold, 0f, 1f);
                if (GUILayout.Button("Đặt lại màu gốc"))
                { importSaturation = importContrast = 1f; importExposure = 0f; alphaThreshold = .1f; GUI.changed = true; }
            }
            if (EditorGUI.EndChangeCheck() || (importPreview != null && importPreviewSize != size)) ClearImportPreview();
            using (new EditorGUI.DisabledScope(sourceImage == null))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Xem trước")) ConvertImage(false);
                if (GUILayout.Button("Chuyển ảnh thành map")) ConvertImage(true);
                EditorGUILayout.EndHorizontal();
            }
            if (importPreview == null) return;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Ảnh gốc", EditorStyles.miniBoldLabel);
            GUILayout.Label($"Kết quả {size} × {size}", EditorStyles.miniBoldLabel);
            if (GUILayout.Button("Ẩn", GUILayout.Width(40))) ClearImportPreview();
            EditorGUILayout.EndHorizontal();
            if (importPreview == null) return;
            EditorGUILayout.BeginHorizontal();
            Rect sourceRect = GUILayoutUtility.GetRect(100, 135, GUILayout.ExpandWidth(true));
            Rect targetRect = GUILayoutUtility.GetRect(100, 135, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(sourceRect, new Color(.17f, .17f, .17f));
            EditorGUI.DrawRect(targetRect, new Color(.17f, .17f, .17f));
            GUI.DrawTexture(sourceRect, sourceImage, ScaleMode.ScaleToFit, true);
            GUI.DrawTexture(targetRect, importPreview, ScaleMode.ScaleToFit, true);
            EditorGUILayout.EndHorizontal();
        }

        private void ConvertImage(bool apply)
        {
            if (apply && !EditorUtility.DisplayDialog("Chuyển ảnh",
                "Thay HumanMap và xóa Key, GlassHouse đã đặt? Xe vẫn giữ nguyên để bạn chỉnh lại số ghế.", "Chuyển", "Hủy")) return;
            try
            {
                int[] result = ImagePaletteConverter.Convert(sourceImage, size, keepAspect, alphaThreshold, Palette, ImportOptions);
                ClearImportPreview();
                importPreviewSize = size;
                importPreview = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                var pixels = new Color[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (result[i] < 0) { pixels[i] = Color.clear; continue; }
                    Color c = Palette.Get(result[i]).displayColor;
                    c.a = 1f;
                    pixels[i] = c;
                }
                importPreview.SetPixels(pixels);
                importPreview.Apply(false, true);
                if (!apply) return;
                RecordToolUndo("Import human map image");
                colors = result;
                mapHideHumans.Clear();
                mapKeys.Clear();
                mapGlassHouses.Clear();
                selectedGlassIndex = -1;
                RebuildPreview();
            }
            catch (Exception ex) { EditorUtility.DisplayDialog("Nhập ảnh", ex.Message, "OK"); }
        }

        private void ClearImportPreview()
        {
            if (importPreview != null) DestroyImmediate(importPreview);
            importPreview = null;
        }
    }
}
