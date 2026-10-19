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
            Check(prefab != null, "Human prefab is missing.");
            var visual = prefab.GetComponentInChildren<HumanVisual>(true);
            Check(visual != null, "HumanVisual is missing.");
            var settings = new SerializedObject(visual);
            var data = settings.FindProperty("bakedAnimation").objectReferenceValue as HumanBakedAnimation;
            var profile = settings.FindProperty("animationProfile").objectReferenceValue as HumanAnimationProfile;
            Check(profile != null, "Assign an animation profile.");
            Check(profile.ValidateFor(data, out string error), error);
            Check(settings.FindProperty("useBakedAnimation").boolValue, "Enable baked mode.");
            var filter = settings.FindProperty("bakedFilter").objectReferenceValue as MeshFilter;
            var renderer = settings.FindProperty("bakedRenderer").objectReferenceValue as MeshRenderer;
            var source = settings.FindProperty("sourceRenderer").objectReferenceValue as SkinnedMeshRenderer;
            var animator = settings.FindProperty("animator").objectReferenceValue as Animator;
            Check(filter != null && renderer != null && source != null && animator != null, "Missing prefab references.");
            Check(!renderer.enabled && source.enabled && animator.enabled, "Authoring prefab should show the source model; runtime enables baked rendering.");
            long bytes = 0;
            int frameCount = 0;
            int vertices = source.sharedMesh.vertexCount;
            foreach (var entry in data.Animations)
            {
                var clip = entry.Animation;
                Check(clip.FrameAt(0f) == 0 && clip.FrameAt(-1f) == 0, "Invalid first-frame sampling.");
                Check(clip.FrameAt(1f) == clip.Frames.Length - 1 && clip.FrameAt(2f) == clip.Frames.Length - 1, "Invalid final-frame sampling.");
                Check(clip.FrameAt(1f, true) == 0 && clip.FrameAt(3f, true) == 0, "Invalid loop sampling.");
                foreach (var mesh in clip.Frames)
                {
                    Check(mesh != null && AssetDatabase.Contains(mesh) && mesh.vertexCount == vertices && mesh.subMeshCount == 1, "Invalid saved geometry in " + entry.Name);
                    bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh);
                    frameCount++;
                }
            }
            var human = prefab.GetComponent<TileHuman>();
            Check(human != null, "TileHuman is missing.");
            var renderers = new SerializedObject(human).FindProperty("cachedRenderers");
            bool hasColor = false;
            for (int i = 0; i < renderers.arraySize; i++) hasColor |= renderers.GetArrayElementAtIndex(i).objectReferenceValue == renderer;
            Check(hasColor, "Baked renderer must receive Human color.");
            Debug.Log($"Baked data validation passed: {data.Animations.Length} clips, {frameCount} meshes, approximately {bytes / (1024f * 1024f):F2} MiB mesh memory in Editor. Test transitions, boarding and pooling in Play Mode separately.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
