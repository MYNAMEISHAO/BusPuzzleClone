using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor {
// No automatic scene construction, NavMesh bake, or gameplay execution on domain reload.
public static class DispatchValidation {
 [MenuItem("Bus Puzzle 3D/Validate Simultaneous Dispatch")]
 public static void Run(){Debug.Log("Run Play Demo and inspect TileHuman.DispatchFrame and Car.Reserved. Navigation tests must run in a loaded Play Mode scene; no edit-mode temporary scene is created.");}
}
}
