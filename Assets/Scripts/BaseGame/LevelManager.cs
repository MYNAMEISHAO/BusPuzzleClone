using UnityEngine;
namespace BusPuzzle3D {
    public class LevelManager : Singleton<LevelManager> 
    {
        [SerializeField] Level levelPrefab;
        public Level CurrentLevel {get;private set;}
        public void LoadLevel(LevelData data)
        {
            if(data==null) throw new System.InvalidOperationException("Assign LevelData");
            data.ValidateData();
            CurrentLevel = levelPrefab;
            if(CurrentLevel==null)
            {
                levelPrefab = GlobalPrefabConfig.Instance.LevelPrefab;
                if(levelPrefab==null) throw new System.InvalidOperationException("Assign LevelPrefab in GlobalPrefabConfig");
                CurrentLevel = Instantiate(levelPrefab,Vector3.zero,Quaternion.identity,transform);
            }
            CurrentLevel.OnInit(data);
        }
        
    }
}

