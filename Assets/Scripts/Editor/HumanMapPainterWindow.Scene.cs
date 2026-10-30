using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        [SerializeField] Level baseMap;
        [SerializeField] GameObject ownedLevelPreview;
        Matrix4x4 lastMapMatrix;
        Vector3 lastMapOrigin;
        Vector2 lastCellSize;
        string scenePreviewError;
        Level fittedPreview;
        Camera fittedCamera;
        Matrix4x4 fittedCameraMatrix;
        Rect fittedPixelRect;
        float fittedAspect, fittedSize, fittedFov;
        bool HasBaseMap => baseMap != null && baseMap.gameObject.scene.IsValid() &&
            baseMap.Humans != null && baseMap.Humans.MapBase != null && baseMap.CarLines != null && baseMap.WaitSlots != null && baseMap.Cars != null;

        void DestroyLevelPreview()
        {
            DestroyPreview();
            if (ownedLevelPreview != null) DestroyImmediate(ownedLevelPreview);
            ownedLevelPreview = null;
            liveLevelPreview = null;
            baseMap = null;
            fittedPreview = null;
        }

        void DetectBaseMap()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (ownedLevelPreview != null && HasBaseMap) return;
            try
            {
                if (ownedLevelPreview != null) DestroyLevelPreview();
                var prefab = GlobalPrefabConfig.Instance.LevelPrefab;
                if (prefab == null)
                    throw new System.InvalidOperationException("Gán LevelPrefab trong GlobalPrefabConfig trước khi mở tool.");
                var level = Instantiate(prefab);
                ownedLevelPreview = level.gameObject;
                var tool = LevelToolControls.Find();
                if (tool != null) ownedLevelPreview.transform.SetParent(tool.transform, true);
                liveLevelPreview = ownedLevelPreview;
                ownedLevelPreview.name = "Level - Tool Preview";
                ownedLevelPreview.transform.position = Vector3.zero;
                baseMap = level;
                PreparePreview(ownedLevelPreview);
                if (!HasBaseMap)
                    throw new System.InvalidOperationException("Level prefab cần gán Humans, Cars, CarLines và WaitSlots trong Inspector.");
                ApplyPreviewScreenLayout();
                scenePreviewError = null;
            }
            catch (System.Exception ex) { scenePreviewError = ex.Message; }
        }

        void DrawBaseMap()
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Level preview", baseMap, typeof(Level), true);
            bool changed = false;
            if (GUILayout.Button("Sinh lại Level prefab"))
            {
                DestroyLevelPreview();
                DetectBaseMap();
                changed = true;
            }
            if (HasBaseMap)
            {
                EditorGUILayout.LabelField("HumanTileContainer", baseMap.Humans.name);
                EditorGUILayout.LabelField("CarLineContainer", baseMap.CarLines.name);
                EditorGUILayout.LabelField("WaitSlotContainer", baseMap.WaitSlots.name);
                ApplyPreviewScreenLayout();
                HumanGridLayout layout = baseMap.Humans.CreateLayout(size);
                EditorGUILayout.LabelField("Kích thước ô (rộng × dài)", layout.WorldCellSize.ToString("0.###"));
                Matrix4x4 matrix = layout.Root.localToWorldMatrix;
                if (lastMapMatrix != matrix || lastMapOrigin != layout.Origin || lastCellSize != layout.CellSize) changed = true;
                lastMapMatrix = matrix;
                lastMapOrigin = layout.Origin;
                lastCellSize = layout.CellSize;
            }
            if (changed) RebuildPreview();
            if (!string.IsNullOrEmpty(scenePreviewError))
                EditorGUILayout.HelpBox(scenePreviewError, MessageType.Error);
        }
        static void PreparePreview(GameObject go)
        {
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true)) child.gameObject.hideFlags = HideFlags.DontSave;
            foreach (var script in go.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
            foreach (var collider in go.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        void DestroyVehiclePreview()
        {
            if (baseMap != null) baseMap.ClearVehicleEditorPreview();
        }

        void RebuildVehiclePreview()
        {
            scenePreviewError = null;
            if (!HasBaseMap || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                ApplyPreviewScreenLayout();
                baseMap.LoadVehicleEditorPreview(ExportCars(), waitSlotCount);
                PreparePreview(baseMap.gameObject);
                // Disabling all scripts would prevent TMP from rebuilding its text mesh.
                foreach (var label in baseMap.GetComponentsInChildren<TMPro.TextMeshPro>(true))
                    label.enabled = true;
                SceneView.RepaintAll();
                EditorApplication.RepaintHierarchyWindow();
            }
            catch (System.Exception ex) { scenePreviewError = ex.Message; }
        }

        void ApplyPreviewScreenLayout()
        {
            Camera source = Camera.main;
            if (source == null || !HasBaseMap) return;
            Matrix4x4 cameraMatrix = source.transform.localToWorldMatrix;
            if (fittedPreview == baseMap && fittedCamera == source && fittedCameraMatrix == cameraMatrix
                && fittedPixelRect == source.pixelRect && fittedAspect == source.aspect
                && fittedSize == source.orthographicSize && fittedFov == source.fieldOfView) return;
            // Fit a disposable camera so authoring never changes the scene's Game camera.
            var cameraObject = new GameObject("Tool Layout Camera") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.CopyFrom(source);
                camera.enabled = false;
                camera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                if (source.TryGetComponent<CameraAutoFit>(out var fitter))
                {
                    var copy = cameraObject.AddComponent<CameraAutoFit>();
                    EditorUtility.CopySerialized(fitter, copy);
                    copy.enabled = false;
                }
                if (!baseMap.TryGetComponent<LevelScreenLayout>(out var layout))
                    layout = baseMap.gameObject.AddComponent<LevelScreenLayout>();
                layout.Apply(baseMap, camera);
                fittedPreview = baseMap;
                fittedCamera = source;
                fittedCameraMatrix = cameraMatrix;
                fittedPixelRect = source.pixelRect;
                fittedAspect = source.aspect;
                fittedSize = source.orthographicSize;
                fittedFov = source.fieldOfView;
            }
            finally { DestroyImmediate(cameraObject); }
        }

        void OnInspectorUpdate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !HasBaseMap) return;
            Matrix4x4 previous = baseMap.Humans.MapBase.localToWorldMatrix;
            ApplyPreviewScreenLayout();
            if (previous != baseMap.Humans.MapBase.localToWorldMatrix)
            {
                RebuildPreview();
                Repaint();
            }
        }
    }
}
