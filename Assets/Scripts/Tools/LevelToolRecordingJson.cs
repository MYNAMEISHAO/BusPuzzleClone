#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace BusPuzzle3D.Tools
{
    // GUID-based names survive renaming or moving a LevelData asset.
    internal static class LevelToolRecordingJson
    {
        [Serializable]
        internal sealed class Document
        {
            public int version = 1;
            public string levelGuid;
            public string levelName;
            public string levelSnapshot;
            public int randomSeed;
            public List<LevelToolRecording.Step> steps;
        }

        internal static string Folder => Path.Combine(Application.dataPath, "Tools", "Recordings", "Json");

        internal static string PathFor(string guid)
        {
            if (guid == null || guid.Length != 32) throw new ArgumentException("Level GUID không hợp lệ.");
            foreach (char c in guid)
                if (!Uri.IsHexDigit(c)) throw new ArgumentException("Level GUID không hợp lệ.");
            return Path.Combine(Folder, guid + ".json");
        }

        internal static bool TryRead(string guid, out Document document)
        {
            document = null;
            string path = PathFor(guid);
            if (!File.Exists(path)) return false;
            document = JsonUtility.FromJson<Document>(File.ReadAllText(path, Encoding.UTF8));
            Validate(document, guid);
            return true;
        }

        internal static string Write(string guid, string levelName, LevelToolRecording recording)
        {
            string path = PathFor(guid);
            var document = new Document
            {
                levelGuid = guid, levelName = levelName, levelSnapshot = recording.levelSnapshot,
                randomSeed = recording.randomSeed, steps = recording.steps
            };
            Validate(document, guid);
            string json = JsonUtility.ToJson(document, true);
            Directory.CreateDirectory(Folder);
            string temporary = Path.Combine(Folder, "." + guid + ".json.tmp");
            File.WriteAllText(temporary, json, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temporary, path, Path.Combine(Folder, "." + guid + ".json.bak"));
            else File.Move(temporary, path);
            return path;
        }

        private static void Validate(Document document, string guid)
        {
            if (document == null || document.version != 1 || document.levelGuid != guid || document.steps == null)
                throw new InvalidDataException("JSON bản ghi không hợp lệ hoặc không thuộc level này.");
            if (document.steps.Count > 0 && string.IsNullOrEmpty(document.levelSnapshot))
                throw new InvalidDataException("JSON thiếu bản chụp level.");
            float previous = 0f;
            foreach (var step in document.steps)
            {
                if (step == null || step.carId <= 0 || float.IsNaN(step.gameTime)
                    || float.IsInfinity(step.gameTime) || step.gameTime < previous)
                    throw new InvalidDataException("JSON có thao tác hoặc thời gian không hợp lệ.");
                previous = step.gameTime;
            }
        }
    }
}
#endif
