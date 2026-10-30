using BusPuzzle3D.Tools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BusPuzzle3D.Editor
{
    [CustomEditor(typeof(LevelToolSession))]
    public sealed class LevelToolSessionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("levelData"));
            serializedObject.ApplyModifiedProperties();
            LevelToolControls.Draw((LevelToolSession)target);
            if (GUILayout.Button("Mở cửa sổ vẽ map / xếp xe")) HumanMapPainterWindow.Open();
        }
    }

    internal static class LevelToolControls
    {
        internal static LevelToolSession Find()
        {
            return Object.FindAnyObjectByType<LevelToolSession>();
        }

        internal static bool OpenScene()
        {
            if (SceneManager.GetActiveScene().path == LevelToolSession.ScenePath) return true;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(LevelToolSession.ScenePath);
            return true;
        }

        internal static void Draw(LevelToolSession tool)
        {
            if (tool == null) return;
            tool.EnsureRecordingLoaded();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("TOOL · RECORD / REPLAY", EditorStyles.boldLabel);
            float speed = EditorGUILayout.Slider("Tốc độ chạy thử", tool.Speed, 1f, 8f);
            EditorGUILayout.BeginHorizontal();
            foreach (int value in new[] { 1, 2, 4, 8 })
                if (GUILayout.Button(value + "x")) speed = value;
            EditorGUILayout.EndHorizontal();
            if (!Mathf.Approximately(speed, tool.Speed))
            {
                Undo.RecordObject(tool, "Change tool speed");
                tool.SetSpeed(speed);
                EditorUtility.SetDirty(tool);
            }
            using (new EditorGUI.DisabledScope(tool.IsLoading))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(tool.IsRecording ? "● Đang Record" : "● Record")) Begin(tool, false);
                using (new EditorGUI.DisabledScope(tool.Recording == null || tool.Recording.steps.Count == 0))
                    if (GUILayout.Button("▶ Replay")) Begin(tool, true);
                using (new EditorGUI.DisabledScope(!Application.isPlaying))
                    if (GUILayout.Button("■ Stop")) tool.Stop();
                EditorGUILayout.EndHorizontal();
            }
            string status = tool.Status;
            if (tool.Recording != null)
                status += $" · {tool.Recording.steps.Count} thao tác";
            if (tool.IsReplaying) status += $" · bước {tool.ReplayIndex + 1}";
            EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField("JSON tự lưu riêng theo Level", EditorStyles.miniLabel);
            string jsonPath = tool.RecordingJsonPath;
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(jsonPath) || !System.IO.File.Exists(jsonPath)))
                if (GUILayout.Button("Hiện file JSON")) EditorUtility.RevealInFinder(jsonPath);
            EditorGUILayout.EndVertical();
        }

        private static void Begin(LevelToolSession tool, bool replay)
        {
            tool.EnsureRecordingLoaded();
            if (tool.LevelData == null || tool.Recording == null) return;
            if (!replay && tool.Recording.steps.Count > 0 && !EditorUtility.DisplayDialog(
                "Ghi lại lượt chơi", "Record mới sẽ thay thế các thao tác trong bản ghi đang chọn.", "Ghi mới", "Hủy")) return;
            if (Application.isPlaying)
            {
                if (replay) tool.Replay(); else tool.Record();
                return;
            }
            if (!OpenScene()) return;
            EditorSceneManager.SaveScene(tool.gameObject.scene);
            // Explicitly run this scene even when another Play Mode Start Scene is configured.
            SessionState.SetString("BusPuzzle.LevelTool.PreviousStartScene",
                AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(LevelToolSession.ScenePath);
            SessionState.SetInt(LevelToolSession.PendingActionKey, replay ? 2 : 1);
            EditorApplication.isPlaying = true;
        }
    }

    [InitializeOnLoad]
    internal static class LevelToolPlayModeRestore
    {
        static LevelToolPlayModeRestore() => EditorApplication.playModeStateChanged += Restore;
        private static void Restore(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            string path = SessionState.GetString("BusPuzzle.LevelTool.PreviousStartScene", "__unset__");
            if (path == "__unset__") return;
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseString("BusPuzzle.LevelTool.PreviousStartScene");
        }
    }
}
