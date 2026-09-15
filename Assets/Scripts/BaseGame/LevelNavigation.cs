using UnityEngine;
using Unity.AI.Navigation;
namespace BusPuzzle3D {
    [RequireComponent(typeof(NavMeshSurface))]
    public class LevelNavigation : MonoBehaviour {
        bool built;
        public void OnInit()
        {
            if(built) return;
            if(!Application.isPlaying||!gameObject.scene.IsValid()||!gameObject.scene.isLoaded)
            throw new System.InvalidOperationException("Build navigation only on the loaded gameplay scene in Play Mode.");
            var surface=GetComponent<NavMeshSurface>();
            surface.BuildNavMesh();
            built=true;
        }
    }
}
