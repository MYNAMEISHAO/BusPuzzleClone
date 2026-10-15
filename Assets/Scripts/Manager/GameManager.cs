using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BusPuzzle3D
{
    public class GameManager : Singleton<GameManager>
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

                    UIManager.Instance.OpenUI<CvMain>()
                        .SetSortingOrder(0);

                    LoadGame();
                    break;

                case GameState.Play:
                    AudioManager.Instance.PlayGameplayMusic();
                    if (UIManager.Instance.HasPrefab<CvGameplay>())
                    {
                        UIManager.Instance.OpenUI<CvGameplay>()
                            .SetSortingOrder(10);
                    }
                    break;

                case GameState.Win:
                    LevelManager.Instance.CurrentLevel?.StopGameplay();

                    UIManager.Instance.OpenUI<CvVictory>()
                        .SetSortingOrder(20);
                    break;

                case GameState.Lose:
                    LevelManager.Instance.CurrentLevel?.StopGameplay();

                    loseCancellation = new CancellationTokenSource();
                    ShowLoseAfterWarningAsync(loseCancellation).Forget();
                    break;
            }
        }

        private async UniTask ShowLoseAfterWarningAsync(CancellationTokenSource owner)
        {
            try
            {
                WaitSlotContainer slots = LevelManager.Instance.CurrentLevel?.WaitSlots;
                if (slots != null) slots.SetLoseWarning(true);
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0f, loseBlinkDuration)),
                    DelayType.Realtime, PlayerLoopTiming.LastUpdate, owner.Token);
                if (slots != null) slots.SetLoseWarning(false);
                if (CurrentState == GameState.Lose) UIManager.Instance.OpenUI<CvLose>().SetSortingOrder(20);
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            finally
            {
                // A cancelled task must not clear the replacement task.
                if (ReferenceEquals(loseCancellation, owner))
                {
                    loseCancellation = null;
                }
                owner.Dispose();
            }
        }

        private void CancelLoseWarning()
        {
            if (loseCancellation == null) return;
            loseCancellation.Cancel();
            loseCancellation = null;
            LevelManager.Instance.CurrentLevel?.WaitSlots?.SetLoseWarning(false);
        }

        public void LoadGame(LevelData data = null)
        {
            if (!enabled || IsLoading || CurrentState != GameState.Main)
                return;
            GameSpeed.SetDoubleSpeed(false);

            if (data != null)
                currentLevelData = data;

            UIManager.Instance.GetUI<CvMain>()
                .ShowLevel(currentLevelData);

            CvLoad loading = UIManager.Instance.OpenUI<CvLoad>();
            loading.BeginLoading();

            IsLoading = true;
            IsLevelReady = false;

            loadingCancellation = new CancellationTokenSource();
            LoadRoutineAsync(loading, loadingCancellation).Forget();
        }

        private async UniTask LoadRoutineAsync(CvLoad loading, CancellationTokenSource owner)
        {
            try
            {
                try
                {
                    LevelManager.Instance.CurrentLevel?.ClearLevel();
                }
                catch (Exception)
                {
                }
                // Cho overlay xuất hiện trước khi tạo level.
                await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, owner.Token);

                bool succeeded = false;

                try
                {
                    LevelManager.Instance.LoadLevel(currentLevelData);
                    succeeded = true;
                }
                catch (Exception)
                {

                    // Lỗi dọn level không được làm kẹt trạng thái loading.
                    try
                    {
                        LevelManager.Instance.CurrentLevel?.ClearLevel();
                    }
                    catch (Exception)
                    {
                    }
                }

                if (succeeded)
                {
                    while (loading != null &&
                           loading.gameObject.activeInHierarchy &&
                           !loading.IsComplete)
                    {
                        await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, owner.Token);
                    }

                    succeeded = loading != null && loading.IsComplete;
                }

                UIManager.Instance.CloseUIDirectly<CvLoad>();

                IsLevelReady = succeeded;
                IsLoading = false;
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            finally
            {
                // A cancelled task must not clear the replacement task.
                if (ReferenceEquals(loadingCancellation, owner))
                {
                    loadingCancellation = null;
                    IsLoading = false;
                }
                owner.Dispose();
            }
        }

        public void PlayGame()
        {
            if (CurrentState == GameState.Main &&
                IsLevelReady &&
                !IsLoading)
            {
                ChangeState(GameState.Play);
            }
        }

        public void WinGame()
        {
            if (CurrentState == GameState.Play)
                ChangeState(GameState.Win);
        }

        public void LoseGame()
        {
            if (CurrentState == GameState.Play)
                ChangeState(GameState.Lose);
        }

        public void RestartGame()
        {
            if (IsLoading) return;

            if (CurrentState == GameState.Main)
                LoadGame();
            else
                ChangeState(GameState.Main);
        }

        public void NextLevel()
        {
            if (IsLoading || CurrentState != GameState.Win)
                return;

            int index = levels == null
                ? -1
                : Array.IndexOf(levels, currentLevelData);

            if (index < 0)
            {
                return;
            }

            int nextIndex = index + 1;

            if (nextIndex >= levels.Length)
            {
                if (!loopLevels)
                {
                    return;
                }

                nextIndex = 0;
            }

            if (levels[nextIndex] == null)
            {
                return;
            }

            currentLevelData = levels[nextIndex];
            ChangeState(GameState.Main);
        }

        public bool IsState(GameState state)
        {
            return CurrentState == state;
        }

        private void OnDisable()
        {
            CancelLoseWarning();
            if (loadingCancellation == null) return;

            loadingCancellation.Cancel();
            loadingCancellation = null;

            IsLoading = false;
            IsLevelReady = false;

            UIManager.Instance.CloseUIDirectly<CvLoad>();
        }
    }
}
