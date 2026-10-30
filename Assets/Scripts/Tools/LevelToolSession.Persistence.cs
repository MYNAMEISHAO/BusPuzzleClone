#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Tools
{
    public sealed partial class LevelToolSession
    {
        private string loadedRecordingGuid;
        private bool recordingDirty;
        private float nextJsonSave;

        private static string LevelGuid(LevelData data)
        {
            return data == null ? null : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data));
        }

        public string RecordingJsonPath
        {
            get
            {
                string guid = LevelGuid(levelData);
                return string.IsNullOrEmpty(guid) ? null : LevelToolRecordingJson.PathFor(guid);
            }
        }

        public void EnsureRecordingLoaded()
        {
            if (IsRecording || IsReplaying || IsLoading) return;
            string guid = LevelGuid(levelData);
            if (string.IsNullOrEmpty(guid) || guid == loadedRecordingGuid) return;
            FlushRecordingJson();
            if (recordingDirty) return;
            if (recording == null)
            {
                recording = ScriptableObject.CreateInstance<LevelToolRecording>();
                recording.hideFlags = HideFlags.HideAndDontSave;
            }
            try
            {
                string previousGuid = LevelGuid(recording.sourceLevel);
                if (!string.IsNullOrEmpty(previousGuid) && previousGuid != guid
                    && !string.IsNullOrEmpty(recording.levelSnapshot)
                    && !System.IO.File.Exists(LevelToolRecordingJson.PathFor(previousGuid)))
                    LevelToolRecordingJson.Write(previousGuid, recording.sourceLevel.name, recording);
                if (LevelToolRecordingJson.TryRead(guid, out var document))
                {
                    recording.sourceLevel = levelData;
                    recording.levelSnapshot = document.levelSnapshot;
                    recording.randomSeed = document.randomSeed;
                    recording.steps = document.steps;
                    Status = $"Đã nạp JSON · {recording.steps.Count} thao tác";
                }
                else if (LevelGuid(recording.sourceLevel) == guid && !string.IsNullOrEmpty(recording.levelSnapshot))
                {
                    // Preserve an existing asset recording when upgrading to JSON storage.
                    LevelToolRecordingJson.Write(guid, levelData.name, recording);
                    Status = "Đã chuyển bản ghi cũ sang JSON";
                }
                else
                {
                    recording.sourceLevel = levelData;
                    recording.levelSnapshot = null;
                    recording.randomSeed = 0;
                    recording.steps = new List<LevelToolRecording.Step>();
                    Status = "Level này chưa có bản ghi";
                }
                if (AssetDatabase.Contains(recording)) EditorUtility.SetDirty(recording);
            }
            catch (Exception ex)
            {
                // Keep an unreadable file intact. A new Record can explicitly replace it.
                recording.sourceLevel = levelData;
                recording.levelSnapshot = null;
                recording.steps = new List<LevelToolRecording.Step>();
                Status = "Không nạp được JSON: " + ex.Message;
            }
            loadedRecordingGuid = guid;
        }

        private void MarkRecordingDirty()
        {
            if (recordingDirty) return;
            recordingDirty = true;
            nextJsonSave = UnityEngine.Time.realtimeSinceStartup + 1f;
        }

        private void FlushRecordingJson()
        {
            if (!recordingDirty || recording == null) return;
            string guid = LevelGuid(recording.sourceLevel);
            if (string.IsNullOrEmpty(guid)) return;
            try
            {
                LevelToolRecordingJson.Write(guid, recording.sourceLevel.name, recording);
                recordingDirty = false;
            }
            catch (Exception ex)
            {
                nextJsonSave = UnityEngine.Time.realtimeSinceStartup + 2f;
                Status = "Không lưu được JSON: " + ex.Message;
            }
        }

        private void SaveRecording()
        {
            if (recording == null) return;
            MarkRecordingDirty();
            FlushRecordingJson();
            if (AssetDatabase.Contains(recording))
            {
                EditorUtility.SetDirty(recording);
                AssetDatabase.SaveAssetIfDirty(recording);
            }
        }
    }
}
#endif
