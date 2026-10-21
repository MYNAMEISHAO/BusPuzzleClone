using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class GameManager : Singleton<GameManager>
    {
        private async UniTask ShowLoseAfterWarningAsync(CancellationTokenSource owner)
        {
            try
            {
                WaitSlotContainer slots = LevelManager.Instance.CurrentLevel?.WaitSlots;
                if (slots != null) slots.SetLoseWarning(true);
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0f, loseBlinkDuration)), DelayType.Realtime, PlayerLoopTiming.LastUpdate, owner.Token);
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
