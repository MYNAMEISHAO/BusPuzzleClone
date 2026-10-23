#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BusPuzzle3D
{
    // Small deterministic regression suite. Runs against real Unity/PhysX/Jobs,
    // never saves a scene or changes authored objects.
    public static partial class HumanCrowdValidation
    {
        private static readonly List<GameObject> objects = new List<GameObject>();

        private static int checks;

        [MenuItem("Tools/Bus Puzzle/Validate Crowd Pipeline")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run validation outside Play Mode.");
            checks = 0;
            string report = Path.Combine(Path.GetTempPath(), "BusPuzzleCrowdValidation.txt");
            var previousScene = SceneManager.GetActiveScene();
            var testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(testScene);
            try
            {
                ValidatePaths();
                ValidateMotion();
                ValidateCrowdIndices();
                ValidateOrcaDynamics();
                ValidateResponsibility();
                ValidateMerge();
                ValidateCongestion();
                ValidateLaneMode();
                ValidatePhysics();
                ValidateCommit();
                ValidateSimulationModules();
                File.WriteAllText(report, "PASS: " + checks + " assertions. Shared routes, ORCA, motion, static wall safety, lifecycle and main-thread transform application.");
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("Crowd validation", "Passed " + checks + " checks.\n" + report, "OK");
            }
            catch (Exception error)
            {
                File.WriteAllText(report, "FAIL\n" + error);
                throw;
            }
            finally
            {
                for (int i = objects.Count - 1; i >= 0; i--)
                    if (objects[i] != null) UnityEngine.Object.DestroyImmediate(objects[i]);
                objects.Clear();
                ComponentCache.ClearColliderOwners();
                SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(testScene, true);
            }
        }

        private static GameObject NewObject(string name)
        {
            var go = new GameObject("Validation " + name);
            go.SetActive(false);
            objects.Add(go);
            return go;
        }

        private static void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Set(object target, string name, object value)
        {
            var type = target.GetType();
            var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null) property.SetValue(target, value);
            else type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);
        }

        private static TileHuman HumanAt(Vector2Int cell)
        {
            var go = NewObject("Human");
            go.transform.position = new Vector3(cell.x, 0f, cell.y);
            return go.AddComponent<TileHuman>();
        }

        private static HumanMovementContext ContextFixture(out GameObject root)
        {
            root = NewObject("Runner");
            root.transform.position = new Vector3(1000, 1000, 1000);
            var human = root.AddComponent<TileHuman>();
            var movement = root.AddComponent<HumanLocalMovement>();
            var container = NewObject("Container").AddComponent<TileHumanContainer>();
            container.transform.position = root.transform.position;
            var grid = new HumanNavigationGrid(container.transform, Vector3.zero, Vector2.one, 20, 2);
            Set(container, "NavigationGrid", grid);
            Set(human, "owner", container);
            Set(human, "CurrentState", human.RunState);
            var context = new HumanMovementContext(root.transform, movement);
            context.Initialize(human);
            context.Sensor.obstacleMask = 1;
            context.Sensor.humanMask = 1 << 6;
            context.Sensor.RefreshMask();
            var car = NewObject("Car").AddComponent<Car>();
            Set(car, "IsParked", true);
            context.SetTarget(car);
            return context;
        }

    }
}
#endif
