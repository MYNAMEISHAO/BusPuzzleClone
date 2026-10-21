using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class GameManager : Singleton<GameManager>
    {
        public void LoadGame(LevelData data = null)
        {
            if (!enabled || IsLoading || CurrentState != GameState.Main)
                return;
            GameSpeed.SetDoubleSpeed(false);

            if (data != null)
                currentLevelData = data;

            UIManager.Instance.GetUI<CvMain>() .ShowLevel(currentLevelData);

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

            int index = levels == null ? -1 : Array.IndexOf(levels, currentLevelData);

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

    }
}
