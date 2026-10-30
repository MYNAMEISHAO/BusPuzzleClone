using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        private void BindToolLevel()
        {
            if (Application.isPlaying) return;
            var tool = LevelToolControls.Find();
            if (tool != null && tool.LevelData != null && tool.LevelData != levelData)
            {
                levelData = tool.LevelData;
                LoadData(false);
            }
            else if (tool != null && !HasBaseMap) RebuildPreview();
        }

        private void SyncToolLevel()
        {
            var tool = LevelToolControls.Find();
            if (tool == null || tool.LevelData == levelData) return;
            Undo.RecordObject(tool, "Select tool level");
            tool.LevelData = levelData;
            EditorUtility.SetDirty(tool);
        }

        private void DrawToolSession()
        {
            var tool = LevelToolControls.Find();
            if (tool == null) return;
            if (!Application.isPlaying)
                EditorGUILayout.HelpBox("Lưu level trước khi Record. Record/Replay khởi động lại level; thao tác bấm xe thực hiện trong Game View.", MessageType.Info);
            LevelToolControls.Draw(tool);
            if (Application.isPlaying) Repaint();
        }
    }
}
