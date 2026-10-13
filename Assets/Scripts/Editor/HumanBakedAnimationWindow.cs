using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BusPuzzle3D.Editor
{
    // Offline snapshots only. No BakeMesh, bone sampling, or mesh allocation in the player.
    public sealed class HumanBakedAnimationWindow : EditorWindow
    {
        private const string DefaultPrefab = "Assets/Resources/Prefabs/Generated/Human_Tile.prefab";
        private const string OutputFolder = "Assets/Generated/HumanBakedAnimations";
        [SerializeField] private GameObject prefab;
        [SerializeField] private int sampleRate = 30;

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
            EditorGUILayout.HelpBox("Bake shared Idle/Run/Jump meshes and wire the prefab automatically. " +
                "Idle keeps the existing floating pivot. Run loops; Jump follows boarding progress. " +
                "Each bake creates a new asset so earlier bakes remain recoverable.", MessageType.Info);
            prefab = (GameObject)EditorGUILayout.ObjectField("Human prefab", prefab, typeof(GameObject), false);
            sampleRate = EditorGUILayout.IntSlider("Pose samples / second", sampleRate, 10, 60);
            using (new EditorGUI.DisabledScope(prefab == null || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Bake and Apply to Prefab"))
                {
                    try { Bake(AssetDatabase.GetAssetPath(prefab), sampleRate); }
                    catch (Exception error) { Debug.LogException(error); }
                }
        }

        public static void Bake(string prefabPath, int fps)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before baking.");
            if (fps < 1 || fps > 60 || !prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a prefab and a sample rate from 1 to 60.");

            GameObject root = null;
            var meshes = new List<Mesh>();
            HumanBakedAnimation data = null;
            string assetPath = null;
            bool applied = false;
            try
            {
                root = PrefabUtility.LoadPrefabContents(prefabPath);
                var visual = RequireSingle(root.GetComponentsInChildren<HumanVisual>(true), "HumanVisual");
                var settings = new SerializedObject(visual);
                var animator = settings.FindProperty("animator").objectReferenceValue as Animator;
                if (animator == null) animator = RequireSingle(root.GetComponentsInChildren<Animator>(true), "Animator");
                var source = RequireSingle(animator.GetComponentsInChildren<SkinnedMeshRenderer>(true), "SkinnedMeshRenderer");
                var pivot = settings.FindProperty("idleFloatPivot").objectReferenceValue as Transform;
                if (pivot == null || pivot == animator.transform || !animator.transform.IsChildOf(pivot))
                    throw new InvalidOperationException("Assign idleFloatPivot to a parent above the Animator before baking.");
                if (pivot == root.transform)
                    throw new InvalidOperationException("The floating pivot must be below the gameplay root.");
                if (source.sharedMesh == null || source.sharedMesh.subMeshCount != 1 || source.sharedMaterials.Length != 1)
                    throw new InvalidOperationException("This baker requires one skinned mesh with one material/submesh.");
                if (animator.runtimeAnimatorController == null)
                    throw new InvalidOperationException("The source Animator needs its original controller.");

                AnimationClip idle = FindClip(animator, GlobalStringConfig.HUMAN_IDLE_STATE);
                AnimationClip run = FindClip(animator, GlobalStringConfig.HUMAN_RUN_STATE);
                AnimationClip jump = FindClip(animator, GlobalStringConfig.HUMAN_JUMP_STATE);
                foreach (var clip in new[] { idle, run, jump })
                    ValidateClip(clip, animator.transform);

                string visualPath = AnimationUtility.CalculateTransformPath(visual.transform, root.transform);
                string sourcePath = AnimationUtility.CalculateTransformPath(source.transform, root.transform);
                string pivotPath = AnimationUtility.CalculateTransformPath(pivot, root.transform);
                string animatorPath = AnimationUtility.CalculateTransformPath(animator.transform, root.transform);
                float idleTime = Mathf.Clamp01(settings.FindProperty("idlePoseNormalizedTime").floatValue) * idle.length;

                // Sampling occurs on a disposable prefab instance. Restore defaults before EVERY
                // sample so unkeyed properties cannot leak from another clip or previous frame.
                animator.enabled = false;
                var transforms = root.GetComponentsInChildren<Transform>(true);
                var positions = new Vector3[transforms.Length];
                var rotations = new Quaternion[transforms.Length];
                var scales = new Vector3[transforms.Length];
                for (int i = 0; i < transforms.Length; i++)
                {
                    positions[i] = transforms[i].localPosition;
                    rotations[i] = transforms[i].localRotation;
                    scales[i] = transforms[i].localScale;
                }

                Mesh Capture(AnimationClip clip, float time, string name)
                {
                    for (int i = 0; i < transforms.Length; i++)
                    {
                        transforms[i].localPosition = positions[i];
                        transforms[i].localRotation = rotations[i];
                        transforms[i].localScale = scales[i];
                    }
                    idle.SampleAnimation(animator.gameObject, idleTime);
                    clip.SampleAnimation(animator.gameObject, time);
                    // Bake without scale, then transform once into the floating pivot's space.
                    var snapshot = new Mesh();
                    var result = new Mesh { name = name, indexFormat = source.sharedMesh.indexFormat };
                    try
                    {
                        source.BakeMesh(snapshot, false);
                        result.CombineMeshes(new[] { new CombineInstance {
                            mesh = snapshot, subMeshIndex = 0,
                            transform = pivot.worldToLocalMatrix * source.transform.localToWorldMatrix
                        } }, true, true, false);
                        result.RecalculateBounds();
                        if (result.vertexCount == 0 || !IsFinite(result.bounds.center) || !IsFinite(result.bounds.size))
                            throw new InvalidOperationException("Invalid baked geometry: " + name);
                        meshes.Add(result);
                        return result;
                    }
                    catch { Object.DestroyImmediate(result); throw; }
                    finally { Object.DestroyImmediate(snapshot); }
                }

                HumanBakedAnimation.Clip CaptureClip(AnimationClip clip, bool loop)
                {
                    int intervals = Mathf.Max(1, Mathf.CeilToInt(clip.length * fps));
                    int count = loop ? intervals : intervals + 1;
                    var frames = new Mesh[count];
                    for (int i = 0; i < count; i++)
                    {
                        if (EditorUtility.DisplayCancelableProgressBar("Bake Human", clip.name + " " + (i + 1) + "/" + count, (float)i / count))
                            throw new OperationCanceledException("Bake cancelled; the prefab was not changed.");
                        frames[i] = Capture(clip, clip.length * i / intervals, clip.name + "_" + i.ToString("D3"));
                    }
                    return new HumanBakedAnimation.Clip { Duration = clip.length, Loop = loop, Frames = frames };
                }

                data = CreateInstance<HumanBakedAnimation>();
                data.SampleRate = fps;
                data.Source = prefabPath + "\n" + DateTime.UtcNow.ToString("O") + "\n" +
                    "Run loops without duplicate endpoint; Jump includes both endpoints. No crossfade.";
                data.Idle = Capture(idle, idleTime, "Idle");
                data.Run = CaptureClip(run, true);
                data.Jump = CaptureClip(jump, false);
                if (!data.IsValid) throw new InvalidOperationException("Bake validation failed.");

                PrefabUtility.UnloadPrefabContents(root);
                root = null;
                EnsureFolder(OutputFolder);
                assetPath = AssetDatabase.GenerateUniqueAssetPath(OutputFolder + "/HumanAnimation.asset");
                AssetDatabase.CreateAsset(data, assetPath);
                foreach (var mesh in meshes) AssetDatabase.AddObjectToAsset(mesh, data);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssets();

                // Never save the sampled hierarchy: reload authored transforms for the actual edit.
                root = PrefabUtility.LoadPrefabContents(prefabPath);
                visual = Find(root.transform, visualPath).GetComponent<HumanVisual>();
                source = Find(root.transform, sourcePath).GetComponent<SkinnedMeshRenderer>();
                pivot = Find(root.transform, pivotPath);
                animator = Find(root.transform, animatorPath).GetComponent<Animator>();
                settings = new SerializedObject(visual);
                var filter = settings.FindProperty("bakedFilter").objectReferenceValue as MeshFilter;
                if (filter == null)
                {
                    var body = new GameObject("Human Baked Body");
                    body.layer = source.gameObject.layer;
                    body.transform.SetParent(pivot, false);
                    filter = body.AddComponent<MeshFilter>();
                    body.AddComponent<MeshRenderer>();
                }
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = filter.gameObject.AddComponent<MeshRenderer>();
                filter.transform.SetParent(pivot, false);
                filter.transform.localPosition = Vector3.zero;
                filter.transform.localRotation = Quaternion.identity;
                filter.transform.localScale = Vector3.one;
                filter.sharedMesh = data.Idle;
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = source.shadowCastingMode;
                renderer.receiveShadows = source.receiveShadows;
                renderer.lightProbeUsage = source.lightProbeUsage;
                renderer.reflectionProbeUsage = source.reflectionProbeUsage;
                renderer.probeAnchor = source.probeAnchor;
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder;
                renderer.enabled = true;
                source.enabled = false;
                animator.enabled = false;

                settings.FindProperty("bakedAnimation").objectReferenceValue = data;
                settings.FindProperty("bakedFilter").objectReferenceValue = filter;
                settings.FindProperty("bakedRenderer").objectReferenceValue = renderer;
                settings.FindProperty("sourceRenderer").objectReferenceValue = source;
                settings.FindProperty("useBakedAnimation").boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                // Keep the old renderer for fallback, and include the new renderer in color updates.
                var human = root.GetComponent<TileHuman>();
                if (human == null) throw new InvalidOperationException("Prefab root needs TileHuman.");
                var humanSettings = new SerializedObject(human);
                var colorRenderers = humanSettings.FindProperty("cachedRenderers");
                bool contains = false;
                for (int i = 0; i < colorRenderers.arraySize; i++)
                    contains |= colorRenderers.GetArrayElementAtIndex(i).objectReferenceValue == renderer;
                if (!contains)
                {
                    int i = colorRenderers.arraySize++;
                    colorRenderers.GetArrayElementAtIndex(i).objectReferenceValue = renderer;
                }
                humanSettings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
                if (!success) throw new InvalidOperationException("Could not save prefab.");
                applied = true;
                Selection.activeObject = data;
                Debug.Log($"Human bake complete: {meshes.Count} shared meshes at {fps} samples/s. Asset: {assetPath}. Prefab: {prefabPath}");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (root != null) PrefabUtility.UnloadPrefabContents(root);
                if (!applied && assetPath != null) AssetDatabase.DeleteAsset(assetPath);
                foreach (var mesh in meshes)
                    if (mesh != null && !EditorUtility.IsPersistent(mesh)) Object.DestroyImmediate(mesh);
                if (data != null && !EditorUtility.IsPersistent(data)) Object.DestroyImmediate(data);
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

        private static AnimationClip FindClip(Animator animator, int hash)
        {
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                if (Animator.StringToHash(clip.name) == hash) return clip;
            throw new InvalidOperationException("Controller must contain clips named Cube_idle_stand, Cube_run and Cube_jump.");
        }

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
    }
}
