using UnityEngine;
namespace BusPuzzle3D {
public class LevelManager : MonoBehaviour {
 [SerializeField] Level levelPrefab;
 [SerializeField] Level sceneLevel;
 public Level CurrentLevel {get;private set;}
 public void Configure(Level prefab){levelPrefab=prefab;}
 public void ConfigureScene(Level level){sceneLevel=level;}
 public void LoadLevel(LevelData data){if(data==null)throw new System.InvalidOperationException("Assign LevelData");data.ValidateData();
  if(CurrentLevel==null)CurrentLevel=sceneLevel;
  if(CurrentLevel==null){if(levelPrefab==null)throw new System.InvalidOperationException("Assign scene Level or prefab");CurrentLevel=Instantiate(levelPrefab,Vector3.zero,Quaternion.identity,transform);}
  CurrentLevel.OnInit(data);
 }
}
}
