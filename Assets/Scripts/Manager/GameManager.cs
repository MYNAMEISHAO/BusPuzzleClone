using System;
using UnityEngine;

namespace BusPuzzle3D
{
    public enum GameState
    {
        Main,
        Play,
        Win,
        Lose
    }
    public class GameManager : Singleton<GameManager>
    {

        [SerializeField] private LevelData currentLevelData;

        public GameState CurrentState { get; private set; }

        public event Action<GameState, GameState> OnStateChanged;

        private bool isLoading = false;
        private void Start()
        {
            // Khởi động game ở trạng thái Main
            ChangeState(GameState.Main);
            if(currentLevelData != null) 
                LoadGame(currentLevelData);
        }

        public void ChangeState(GameState newState)
        {
            if (CurrentState == newState) return;

            GameState oldState = CurrentState;
            OnExitState(oldState);
            CurrentState = newState;
            OnEnterState(newState);

            OnStateChanged?.Invoke(oldState, newState);
        }

        private void OnEnterState(GameState state)
        {
            switch (state)
            {
                case GameState.Main:
                    LevelManager.Instance.CurrentLevel?.ClearLevel();
                    break;
                case GameState.Play:
                    LevelManager.Instance.LoadLevel(currentLevelData);
                    break;
                case GameState.Win:
                case GameState.Lose:
                    LevelManager.Instance.CurrentLevel?.StopGameplay();
                    break;
            }
        }

        private void OnExitState(GameState state)
        {
            // Logic khi rời khỏi một State (hiện tại chưa cần logic đặc biệt)
        }

        // ---------------- THAO TÁC LUỒNG GAME ----------------

        public void LoadGame(LevelData data = null)
        {
            if (isLoading) return; // Chặn gọi lặp

            if (data != null) currentLevelData = data;

            isLoading = true;

            try
            {
                LevelManager.Instance.LoadLevel(currentLevelData);
                ChangeState(GameState.Play);
            }
            catch (Exception ex)
            {
                Debug.LogError($"Lỗi khi tải màn chơi: {ex.Message}");
                ChangeState(GameState.Main); // Tải lỗi thì về Main
            }
            finally
            {
                isLoading = false;
            }
        }

        public void WinGame()
        {
            if (CurrentState != GameState.Play) return;
            ChangeState(GameState.Win);
        }

        public void LoseGame()
        {
            if (CurrentState != GameState.Play) return;
            ChangeState(GameState.Lose);
        }

        public void RestartGame()
        {
            // Tải lại màn chơi với Data hiện tại
            LoadGame();
        }

        public void BackToMain()
        {
            ChangeState(GameState.Main);
        }
        public bool IsState(GameState state)
        {
            return CurrentState == state;
        }
    }
}
