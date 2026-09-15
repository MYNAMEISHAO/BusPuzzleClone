using UnityEngine;
namespace BusPuzzle3D {
    public class GameManager : Singleton<GameManager> 
    {
        [SerializeField] LevelManager levelManager;
        [SerializeField] LevelData levelData;
        void Start()
        {
            LoadGame();
            UIManager.Instance.OpenUI<CvGameplay>();
        }
        public void LoadGame()
        {
            levelManager.LoadLevel(levelData);
        }
        public void RestartGame()
        {
            LoadGame();
        }
    }
}
