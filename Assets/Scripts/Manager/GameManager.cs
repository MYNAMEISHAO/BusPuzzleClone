using System;
using System.Collections;
using UnityEngine;

namespace BusPuzzle3D
{
    public class GameManager : Singleton<GameManager>
    {
        [SerializeField] public LevelData currentLevelData;
        [SerializeField] private LevelData[] levels;
        [SerializeField] private bool loopLevels = true;

        public GameState CurrentState { get; private set; }
        public bool IsLoading { get; private set; }
        public bool IsLevelReady { get; private set; }

        public event Action<GameState, GameState> OnStateChanged;

        private bool enteredState;
        private Coroutine loadingRoutine;
        private Coroutine loseRoutine;
        [SerializeField, Min(0f)] private float loseBlinkDuration = 2f;

        private void Start()
        {
            UIManager.Instance.OnInit();

            if (!UIManager.Instance.HasPrefab<CvMain>() ||
                !UIManager.Instance.HasPrefab<CvLoad>() ||
                !UIManager.Instance.HasPrefab<CvVictory>() ||
                !UIManager.Instance.HasPrefab<CvLose>())
            {
                Debug.LogError(
                    "Thiếu prefab CvMain, CvLoad, CvVictory hoặc CvLose " +
                    "trong Resources/Prefabs/UI.", this);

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
            GameState oldState = CurrentState;

            enteredState = true;
            CurrentState = newState;

            OnEnterState(newState);
            OnStateChanged?.Invoke(oldState, newState);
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
                    AudioManager.Instance.PlayComplete();
                    LevelManager.Instance.CurrentLevel?.StopGameplay();

                    UIManager.Instance.OpenUI<CvVictory>()
                        .SetSortingOrder(20);
                    break;

                case GameState.Lose:
                    AudioManager.Instance.PlayLose();
                    LevelManager.Instance.CurrentLevel?.StopGameplay();

                    loseRoutine = StartCoroutine(ShowLoseAfterWarning());
                    break;
            }
        }

        private IEnumerator ShowLoseAfterWarning()
        {
            WaitSlotContainer slots = LevelManager.Instance.CurrentLevel?.WaitSlots;
            if (slots != null) slots.SetLoseWarning(true);
            yield return new WaitForSecondsRealtime(loseBlinkDuration);
            if (slots != null) slots.SetLoseWarning(false);
            loseRoutine = null;
            if (CurrentState == GameState.Lose) UIManager.Instance.OpenUI<CvLose>().SetSortingOrder(20);
        }

        private void CancelLoseWarning()
        {
            if (loseRoutine == null) return;
            StopCoroutine(loseRoutine);
            loseRoutine = null;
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

            loadingRoutine = StartCoroutine(LoadRoutine(loading));
        }

        private IEnumerator LoadRoutine(CvLoad loading)
        {
            // Cho overlay xuất hiện trước khi tạo level.
            yield return null;

            bool succeeded = false;

            try
            {
                LevelManager.Instance.LoadLevel(currentLevelData);
                succeeded = true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);

                // Lỗi dọn level không được làm kẹt trạng thái loading.
                try
                {
                    LevelManager.Instance.CurrentLevel?.ClearLevel();
                }
                catch (Exception cleanupException)
                {
                    Debug.LogException(cleanupException, this);
                }
            }

            if (succeeded)
            {
                while (loading != null &&
                       loading.gameObject.activeInHierarchy &&
                       !loading.IsComplete)
                {
                    yield return null;
                }

                succeeded = loading != null && loading.IsComplete;
            }

            UIManager.Instance.CloseUIDirectly<CvLoad>();

            IsLevelReady = succeeded;
            IsLoading = false;
            loadingRoutine = null;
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
                Debug.LogError(
                    "Level hiện tại chưa có trong danh sách Levels.", this);
                return;
            }

            int nextIndex = index + 1;

            if (nextIndex >= levels.Length)
            {
                if (!loopLevels)
                {
                    Debug.Log("Đã hoàn thành tất cả level.", this);
                    return;
                }

                nextIndex = 0;
            }

            if (levels[nextIndex] == null)
            {
                Debug.LogError("Level tiếp theo chưa được gán.", this);
                return;
            }

            currentLevelData = levels[nextIndex];
            ChangeState(GameState.Main);
        }

        public void BackToMain()
        {
            if (!IsLoading)
                ChangeState(GameState.Main);
        }

        public bool IsState(GameState state)
        {
            return CurrentState == state;
        }

        private void OnDisable()
        {
            CancelLoseWarning();
            if (loadingRoutine == null) return;

            StopCoroutine(loadingRoutine);
            loadingRoutine = null;

            IsLoading = false;
            IsLevelReady = false;

            UIManager.Instance.CloseUIDirectly<CvLoad>();
        }
    }
}