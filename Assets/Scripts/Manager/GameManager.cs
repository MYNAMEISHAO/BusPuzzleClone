using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BusPuzzle3D
{
    public partial class GameManager : Singleton<GameManager>
    {
        public System.Collections.Generic.IReadOnlyList<LevelData> Levels => levels;

        [SerializeField] public LevelData currentLevelData;

        [SerializeField] private LevelData[] levels;

        [SerializeField] private bool loopLevels = true;

        public GameState CurrentState { get; private set; }

        public bool IsLoading { get; private set; }

        public bool IsLevelReady { get; private set; }

        private bool enteredState;

        private CancellationTokenSource loadingCancellation;

        private CancellationTokenSource loseCancellation;

        [SerializeField, Min(0f)] private float loseBlinkDuration = 2f;

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }

        private void Start()
        {
            UIManager.Instance.OnInit();

            if (!UIManager.Instance.HasPrefab<CvMain>() ||
                !UIManager.Instance.HasPrefab<CvLoad>() ||
                !UIManager.Instance.HasPrefab<CvVictory>() ||
                !UIManager.Instance.HasPrefab<CvLose>())
            {

                enabled = false;
                return;
            }

            if (currentLevelData == null && levels != null && levels.Length > 0)
                currentLevelData = levels[0];

            ChangeState(GameState.Main);
        }

        public void ChangeState(GameState newState)
        {
            if (!enabled || IsLoading) return;
            if (enteredState && CurrentState == newState) return;

            if (newState == GameState.Play &&
                (CurrentState != GameState.Main || !IsLevelReady))
            {
                return;
            }

            if ((newState == GameState.Win || newState == GameState.Lose) &&
                (!enteredState || CurrentState != GameState.Play))
            {
                return;
            }

            CancelLoseWarning();

            enteredState = true;
            CurrentState = newState;

            OnEnterState(newState);
        }

        private void OnEnterState(GameState state)
        {
            UIManager.Instance.CloseAll();

            switch (state)
            {
                case GameState.Main:
                    AudioManager.Instance.PlayMainMusic();
                    LevelManager.Instance.CurrentLevel?.StopGameplay();

                    UIManager.Instance.OpenUI<CvMain>() .SetSortingOrder(0);

                    LoadGame();
                    break;

                case GameState.Play:
                    AudioManager.Instance.PlayGameplayMusic();
                    if (UIManager.Instance.HasPrefab<CvGameplay>())
                    {
                        UIManager.Instance.OpenUI<CvGameplay>() .SetSortingOrder(10);
                    }
                    break;

                case GameState.Win:
                    LevelManager.Instance.CurrentLevel?.StopGameplay();

                    UIManager.Instance.OpenUI<CvVictory>() .SetSortingOrder(20);
                    break;

                case GameState.Lose:
                    LevelManager.Instance.CurrentLevel?.StopGameplay();

                    loseCancellation = new CancellationTokenSource();
                    ShowLoseAfterWarningAsync(loseCancellation).Forget();
                    break;
            }
        }

        public bool IsState(GameState state)
        {
            return CurrentState == state;
        }

    }
}
