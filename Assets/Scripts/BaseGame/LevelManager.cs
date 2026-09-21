using UnityEngine;

namespace BusPuzzle3D
{
    public class LevelManager : Singleton<LevelManager>
    {
        [Tooltip("Assign a Level instance in the scene or a Level prefab.")]
        [SerializeField] private Level levelPrefab;
        public Level CurrentLevel { get; private set; }

        public void LoadLevel(LevelData data)
        {
            if (data == null) throw new System.InvalidOperationException("Assign LevelData");
            data.ValidateData();
            if (CurrentLevel == null)
            {
                Level source = levelPrefab != null ? levelPrefab : GlobalPrefabConfig.Instance.LevelPrefab;
                if (source == null) throw new System.InvalidOperationException("Assign LevelPrefab");
                CurrentLevel = source.gameObject.scene.IsValid()
                    ? source
                    : Instantiate(source, Vector3.zero, Quaternion.identity, transform);
            }
            CurrentLevel.OnInit(data);
        }
    }
}
