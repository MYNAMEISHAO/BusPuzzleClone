using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{


    [CustomEditor(typeof(GlobalColorConfig))]
    public class GlobalColorConfigInspector : UnityEditor.Editor
    {
        private string message;
        private MessageType messageType;

        public override void OnInspectorGUI()
        {
            string configPath = AssetDatabase.GetAssetPath(target);
            bool isActive = configPath == "Assets/Resources/Configs/GlobalColorConfig.asset";
            EditorGUILayout.HelpBox(
                (isActive ? "CONFIG ĐANG ĐƯỢC GAME SỬ DỤNG: " : "BẢN PHỤ — GAME KHÔNG TẢI ASSET NÀY: ") + configPath,
                isActive ? MessageType.Info : MessageType.Warning);
            if (!isActive && GUILayout.Button("Mở config game đang dùng")) {
                var active = AssetDatabase.LoadAssetAtPath<GlobalColorConfig>("Assets/Resources/Configs/GlobalColorConfig.asset");
                Selection.activeObject = active;
                EditorGUIUtility.PingObject(active);
            }
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Chọn displayColor rồi bấm tạo. Tool tự tạo và gán các material còn thiếu. " +
                "Nếu không gán mẫu, tool dùng material đã có của cùng loại hoặc shader mặc định. " +
                "Material đã gán không bị thay đổi.", MessageType.Info);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Tạo material còn thiếu", GUILayout.Height(32)))
                {
                    serializedObject.ApplyModifiedProperties();
                    try
                    {
                        int count = PaletteMaterialGenerator.GenerateMissing((GlobalColorConfig)target);
                        message = count == 0 ? "Tất cả màu đã có đủ material." : $"Đã tạo và gán {count} material.";
                        messageType = MessageType.Info;
                        serializedObject.Update();
                    }
                    catch (Exception error)
                    {
                        message = error.Message;
                        messageType = MessageType.Error;
                    }
                }
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, messageType);
        }
    }
}

