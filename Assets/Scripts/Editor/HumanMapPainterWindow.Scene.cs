using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        [SerializeField] Level baseMap;
        [SerializeField] GameObject ownedLevelPreview;
        GameObject carPreviewRoot, slotPreviewRoot;
        Matrix4x4 lastMapMatrix;
        Vector3 lastMapOrigin;
        Vector2 lastCellSize;
        string scenePreviewError;
        bool HasBaseMap => baseMap != null && baseMap.gameObject.scene.IsValid() &&
            baseMap.Humans != null && baseMap.Humans.MapBase != null && baseMap.CarLines != null && baseMap.WaitSlots != null;

        void DestroyLevelPreview()
        {
            DestroyPreview();
            if (ownedLevelPreview != null) DestroyImmediate(ownedLevelPreview);
            ownedLevelPreview = null;
            liveLevelPreview = null;
            baseMap = null;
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
                liveLevelPreview = ownedLevelPreview;
                ownedLevelPreview.name = "Level - Tool Preview";
                ownedLevelPreview.transform.position = Vector3.zero;
                baseMap = level;
                PreparePreview(ownedLevelPreview);
                if (!HasBaseMap)
                    throw new System.InvalidOperationException("Level prefab cần gán Humans, CarLines và WaitSlots trong Inspector.");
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
        GameObject CreateScenePreviewRoot(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.hideFlags = HideFlags.DontSave;
            return go;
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
            if (carPreviewRoot != null) DestroyImmediate(carPreviewRoot);
            if (slotPreviewRoot != null) DestroyImmediate(slotPreviewRoot);
            carPreviewRoot = slotPreviewRoot = null;
        }

        void RebuildVehiclePreview()
        {
            DestroyVehiclePreview();
            scenePreviewError = null;
            if (!HasBaseMap || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                var config = GlobalPrefabConfig.Instance;
                if (config.CarLinePrefab == null || config.CarPrefab == null || config.WaitSlotPrefab == null)
                    throw new System.InvalidOperationException("GlobalPrefabConfig cần CarLine, Car và WaitSlot prefab.");
                carPreviewRoot = CreateScenePreviewRoot("Tool Preview - Cars", baseMap.CarLines.transform);
                for (int i = 0; i < carColumns.Count; i++)
                {
                    var line = Instantiate(config.CarLinePrefab, carPreviewRoot.transform);
                    line.name = "CarLine " + (i + 1);
                    line.transform.localPosition = new Vector3((i - (carColumns.Count - 1) * .5f) * baseMap.CarLines.ColumnSpacing, 0, 0);
                    for (int j = 0; j < carColumns[i].cars.Count; j++)
                    {
                        var data = carColumns[i].cars[j];
                        var car = Instantiate(config.CarPrefab, line.transform);
                        car.name = $"Car [{j + 1}] Color {data.color} - {data.quantity} seats";
                        car.transform.localPosition = new Vector3(0, 0, -j * line.CarSpacing);
                        car.OnInit(data, line);
                        car.SetFirstRow(j == 0, true);
                        line.Cars.Add(car);
                    }
                    PreparePreview(line.gameObject);
                }
                slotPreviewRoot = CreateScenePreviewRoot("Tool Preview - WaitSlots", baseMap.WaitSlots.transform);
                for (int i = 0; i < waitSlotCount; i++)
                {
                    var slot = Instantiate(config.WaitSlotPrefab, slotPreviewRoot.transform);
                    slot.name = "WaitSlot " + (i + 1);
                    slot.transform.localPosition = new Vector3((i - (waitSlotCount - 1) * .5f) * baseMap.WaitSlots.SlotSpacing, 0, 0);
                    PreparePreview(slot.gameObject);
                }
                SceneView.RepaintAll();
                EditorApplication.RepaintHierarchyWindow();
            }
            catch (System.Exception ex) { scenePreviewError = ex.Message; }
        }
    }
}
