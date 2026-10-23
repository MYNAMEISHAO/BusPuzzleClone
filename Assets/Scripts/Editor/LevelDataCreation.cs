using System;
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    // One creation path for the Project menu and Human Map Painter.
    internal static class LevelDataCreation
    {
        internal static int NextLevelNumber()
        {
            // Count saved level assets, not the greatest level number.
            return AssetDatabase.FindAssets("t:LevelData", new[] { "Assets" }).Length + 1;
        }

        internal static LevelData CreateData()
        {
            var data = ScriptableObject.CreateInstance<LevelData>();
            data.level = NextLevelNumber();
            data.maxSlot = 5;
            data.lines = Array.Empty<CarLineData>();
            return data;
        }

        [MenuItem("Assets/Create/Bus Puzzle/Level Data")]
        private static void CreateFromMenu()
        {
            var action = ScriptableObject.CreateInstance<FinishLevelDataCreation>();
            ProjectWindowUtil.StartNameEditingIfProjectWindowExists(
                0, action, "LevelData.asset", EditorGUIUtility.IconContent("ScriptableObject Icon").image as Texture2D, null);
        }
    }

    internal sealed class FinishLevelDataCreation : EndNameEditAction
    {
        public override void Action(int instanceId, string pathName, string resourceFile)
        {
            // Count at confirmation time so cancelling the name field consumes no level.
            string path = AssetDatabase.GenerateUniqueAssetPath(pathName);
            var data = LevelDataCreation.CreateData();
            try
            {
                AssetDatabase.CreateAsset(data, path);
                AssetDatabase.SaveAssets();
                ProjectWindowUtil.ShowCreatedAsset(data);
            }
            catch
            {
                if (!AssetDatabase.Contains(data)) DestroyImmediate(data);
                throw;
            }
        }
    }
}
