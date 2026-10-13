using System;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public static class HumanBakedAnimationValidation
    {
        [MenuItem("Tools/Bus Puzzle/Validate Baked Human")]
        public static void Run()
        {
            const string path = "Assets/Resources/Prefabs/Generated/Human_Tile.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException("Human prefab is missing.");
            var visual = prefab.GetComponentInChildren<HumanVisual>(true);
            if (visual == null) throw new InvalidOperationException("HumanVisual is missing.");
            var settings = new SerializedObject(visual);
            var data = settings.FindProperty("bakedAnimation").objectReferenceValue as HumanBakedAnimation;
            Check(data != null && data.IsValid, "Bake the Human prefab first.");
            Check(settings.FindProperty("useBakedAnimation").boolValue, "Baked mode must be enabled.");
            var filter = settings.FindProperty("bakedFilter").objectReferenceValue as MeshFilter;
            var renderer = settings.FindProperty("bakedRenderer").objectReferenceValue as MeshRenderer;
            var source = settings.FindProperty("sourceRenderer").objectReferenceValue as SkinnedMeshRenderer;
            var animator = settings.FindProperty("animator").objectReferenceValue as Animator;
            Check(filter != null && renderer != null && source != null && animator != null, "Missing prefab references.");
            Check(renderer.enabled && !source.enabled && !animator.enabled, "Only the baked renderer should be active.");
            Check(filter.sharedMesh == data.Idle, "Prefab must start in the Idle pose.");
            Check(data.Run.Loop && !data.Jump.Loop, "Run must loop and Jump must not loop.");
            Check(data.Run.FrameAt(0f) == 0 && data.Run.FrameAt(1f) == 0 && data.Run.FrameAt(3f) == 0,
                "Run must wrap even after skipped cycles.");
            Check(data.Run.FrameAt(.5f) == data.Run.Frames.Length / 2, "Run must select the correct elapsed-time sample.");
            Check(data.Jump.FrameAt(-1f) == 0 && data.Jump.FrameAt(0f) == 0, "Jump must start at its first pose.");
            Check(data.Jump.FrameAt(1f) == data.Jump.Frames.Length - 1 &&
                data.Jump.FrameAt(2f) == data.Jump.Frames.Length - 1, "Jump must clamp to its final pose.");
            ValidateFrames(data.Run.Frames, data.Idle.vertexCount);
            ValidateFrames(data.Jump.Frames, data.Idle.vertexCount);
            Check(HasMotion(data.Run.Frames), "Run meshes are identical; sampling failed.");
            Check(HasMotion(data.Jump.Frames), "Jump meshes are identical; sampling failed.");
            var humans = new SerializedObject(prefab.GetComponent<TileHuman>());
            var renderers = humans.FindProperty("cachedRenderers");
            bool hasColor = false;
            for (int i = 0; i < renderers.arraySize; i++)
                hasColor |= renderers.GetArrayElementAtIndex(i).objectReferenceValue == renderer;
            Check(hasColor, "Baked renderer must receive the Human color.");
            long bytes = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(data.Idle);
            foreach (var mesh in data.Run.Frames) bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh);
            foreach (var mesh in data.Jump.Frames) bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh);
            Debug.Log($"PASS baked Human: {data.Idle.vertexCount} vertices/mesh; Idle=1, Run={data.Run.Frames.Length}, " +
                $"Jump={data.Jump.Frames.Length}; approximately {bytes / (1024f * 1024f):F2} MiB shared mesh memory in Editor. " +
                "Frame timing, endpoint, motion, material wiring and disabled Animator checks passed.");
        }

        private static void ValidateFrames(Mesh[] frames, int vertices)
        {
            foreach (var mesh in frames)
                Check(mesh != null && AssetDatabase.Contains(mesh) && mesh.vertexCount == vertices && mesh.subMeshCount == 1,
                    "Every pose must be a saved mesh with matching geometry topology.");
        }

        private static bool HasMotion(Mesh[] frames)
        {
            var first = frames[0].vertices;
            for (int i = 1; i < frames.Length; i++)
            {
                var next = frames[i].vertices;
                for (int v = 0; v < first.Length; v++)
                    if ((first[v] - next[v]).sqrMagnitude > .00000001f) return true;
            }
            return false;
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
