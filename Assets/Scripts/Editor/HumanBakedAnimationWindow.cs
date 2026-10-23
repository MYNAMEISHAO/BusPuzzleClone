using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BusPuzzle3D.Editor
{
    // Offline snapshots only. No BakeMesh, bone sampling, or mesh allocation in the player.
    public sealed partial class HumanBakedAnimationWindow : EditorWindow
    {
        private const string DefaultPrefab = "Assets/Resources/Prefabs/Generated/Human_Tile.prefab";

        private const string OutputFolder = "Assets/Generated/HumanBakedAnimations";

        [SerializeField] private GameObject prefab;

        [SerializeField] private int sampleRate = 30;

        [SerializeField] private HumanAnimationProfile profile;

        [MenuItem("Tools/Bus Puzzle/Baked Human Animation")]
        public static void Open()
        {
            var window = GetWindow<HumanBakedAnimationWindow>("Baked Human Animation");
            if (window.prefab == null) window.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultPrefab);
        }

        // Also callable with Unity -executeMethod when the project is closed in the Editor.
        [MenuItem("Tools/Bus Puzzle/Bake Default Human (30 FPS)")]
        public static void BakeDefault()
        {
            Bake(DefaultPrefab, 30);
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Bake all Animator clips. Assign a profile to choose behaviors and transitions. All frames include endpoints. Each bake creates a new asset.", MessageType.Info);
            profile = (HumanAnimationProfile)EditorGUILayout.ObjectField("Animation profile", profile, typeof(HumanAnimationProfile), false);
            prefab = (GameObject)EditorGUILayout.ObjectField("Human prefab", prefab, typeof(GameObject), false);
            sampleRate = EditorGUILayout.IntSlider("Pose samples / second", sampleRate, 10, 60);
            using (new EditorGUI.DisabledScope(prefab == null || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Bake and Apply to Prefab"))
                {
                    try { Bake(AssetDatabase.GetAssetPath(prefab), sampleRate, profile); }
                    catch (Exception error) { Debug.LogException(error); }
                }
        }

        private static T RequireSingle<T>(T[] values, string label)
        {
            if (values.Length != 1) throw new InvalidOperationException("Expected exactly one " + label + ", found " + values.Length);
            return values[0];
        }

        private static Transform Find(Transform root, string path) => string.IsNullOrEmpty(path) ? root : root.Find(path);

        private static bool IsFinite(Vector3 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        private static void ValidateClip(AnimationClip clip, Transform root)
        {
            if (clip.isHumanMotion || clip.length <= 0f)
                throw new InvalidOperationException("This baker supports non-Humanoid transform clips with a positive duration: " + clip.name);
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.type != typeof(Transform))
                    throw new InvalidOperationException("Unsupported animated property in " + clip.name + ": " + binding.propertyName);
                if (!string.IsNullOrEmpty(binding.path) && root.Find(binding.path) == null)
                    throw new InvalidOperationException("Missing animation path in " + clip.name + ": " + binding.path);
            }
            if (AnimationUtility.GetObjectReferenceCurveBindings(clip).Length > 0)
                throw new InvalidOperationException("Object-reference animation curves are not supported: " + clip.name);
        }

        private static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            string parent = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string child = parent + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(child)) AssetDatabase.CreateFolder(parent, parts[i]);
                parent = child;
            }
        }

        private static List<AnimationClip> CollectClips(Animator animator)
        {
            var clips = new List<AnimationClip>();
            var unique = new HashSet<AnimationClip>();
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip == null || !unique.Add(clip)) continue;
                ValidateClip(clip, animator.transform);
                clips.Add(clip);
            }
            if (clips.Count == 0) throw new InvalidOperationException("Animator contains no clips.");
            clips.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return clips;
        }

    }
}
