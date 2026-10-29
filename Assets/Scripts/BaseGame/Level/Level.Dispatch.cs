using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace BusPuzzle3D
{
    public partial class Level : MonoBehaviour
    {
        public void TriggerDispatchCheck()
        {
            if (!isActiveAndEnabled) return;
            if (!gameObject.activeInHierarchy) return;
            if (!initialized) return;
            if (Humans == null) return;
            if (!GameManager.Instance.IsState(GameState.Play)) return;
            Keys.CheckExposedKeys();
            if (TryDetectImmediateJam()) return;
            dispatchRequested = true;
            if (dispatchCancellation != null) return;
            dispatchCancellation = new CancellationTokenSource();
            DispatchRoutineAsync(dispatchCancellation).Forget();
        }

        private async UniTask DispatchRoutineAsync(CancellationTokenSource owner)
        {
            try
            {
                await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, owner.Token);
                var wave = dispatchWave;
                var seats = dispatchSeats;
                while (dispatchRequested && initialized && GameManager.Instance.IsState(GameState.Play))
                {
                    dispatchRequested = false;
                    wave.Clear();
                    seats.Clear();
                    TileHuman[,] grid = Humans.Grid;
                    if (grid == null) break;

                    // Freeze eligibility before departures open new cells. Lower rows, then left.
                    PrepareDispatchCars();
                    foreach (Car car in dispatchCars) Humans.NavigationGrid.Include(car.ApproachPosition);
                    Humans.Pathfinder.SynchronizeChanges();
                    for (int y = 0; y < grid.GetLength(1); y++)
                    {
                        for (int x = 0; x < grid.GetLength(0); x++)
                        {
                            TileHuman human = grid[x, y];
                            if (human == null || !human.CanDispatch) continue;
                            foreach (Car car in dispatchCars)
                            {
                                if (!CanSearchCar(car) || human.color != car.color) continue;
                                if (!seats.TryGetValue(car, out int available)) available = car.AvailableSeats;
                                if (available <= 0 || !human.CanDispatchTo(car)) continue;
                                wave.Add(new KeyValuePair<TileHuman, Car>(human, car));
                                seats[car] = available - 1;
                                break;
                            }
                        }
                    }

                    int blockingVersion = Humans.NavigationGrid.BlockingVersion;
                    bool departed = false;
                    int frameLimit = Mathf.Max(1, maxHumanDispatchInFrame);
                    int groupCount = (wave.Count + frameLimit - 1) / frameLimit;
                    float groupInterval = groupCount > 1 ? Mathf.Max(0f, timeToDispatchAWave) / (groupCount - 1) : 0f;
                    float elapsed = 0f;
                    int nextCandidate = 0;
                    int groupIndex = 0;
                    // Keep the snapshot fixed. Humans unlocked by this wave belong to the next wave.
                    while (nextCandidate < wave.Count)
                    {
                        if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                        {
                            wave.Clear();
                            seats.Clear();
                            return;
                        }
                        if (elapsed >= groupIndex * groupInterval)
                        {
                            int end = Mathf.Min(nextCandidate + frameLimit, wave.Count);
                            while (nextCandidate < end)
                            {
                                if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                                {
                                    wave.Clear();
                                    seats.Clear();
                                    return;
                                }
                                var candidate = wave[nextCandidate++];
                                if (candidate.Key == null || !CanSearchCar(candidate.Value)) continue;
                                departed |= candidate.Key.BeginRunFromWave(candidate.Value, blockingVersion);
                            }
                            groupIndex++;
                        }
                        if (nextCandidate >= wave.Count) break;
                        // Never catch up multiple groups in one frame, even at zero duration or low FPS.
                        await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, owner.Token);
                        elapsed += GameSpeed.DeltaTime;
                    }
                    if (!departed) break;
                    dispatchRequested = true;
                    float remaining = Mathf.Max(0f, dispatchWaveDelay);
                    // Always yield once, even when the configured delay is zero.
                    do
                    {
                        await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, owner.Token);
                        if (!initialized || !GameManager.Instance.IsState(GameState.Play))
                        {
                            return;
                        }
                        remaining -= GameSpeed.DeltaTime;
                    } while (remaining > 0f);
                }
                wave.Clear();
                seats.Clear();
                CheckGameState();
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            finally
            {
                // A cancelled task must not clear the replacement task.
                if (ReferenceEquals(dispatchCancellation, owner))
                {
                    dispatchCancellation = null;
                    dispatchWave.Clear();
                    dispatchSeats.Clear();
                }
                owner.Dispose();
            }
        }

        private void PrepareDispatchCars()
        {
            dispatchCars.Clear();
            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                Car car = slot != null ? slot.Car : null;
                if (!CanSearchCar(car)) continue;
                // Stable insertion: lowest displayed count first; equal counts retain slot order.
                int index = dispatchCars.Count;
                while (index > 0 && dispatchCars[index - 1].Remaining > car.Remaining) index--;
                dispatchCars.Insert(index, car);
            }
        }

        private static bool CanSearchCar(Car car)
        {
            return car != null && !car.IsLocked && car.isActiveAndEnabled && car.IsParked && car.AvailableSeats > 0;
        }

        private bool TryDetectImmediateJam()
        {
            if (Keys.IsBusy || GlassHouses.HasPendingUnlock) return false;
            if (Humans.RunningCount > 0 || Humans.Grid == null || Humans.Pathfinder == null) return false;
            if (WaitSlots == null || WaitSlots.Slots.Count == 0) return false;
            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                Car car = slot != null ? slot.Car : null;
                // Do not declare a jam during parking, seat reservation, or departure.
                if (car == null || !car.IsParked || car.Reserved > 0 || car.Remaining <= 0) return false;
                if (car.magnet == null) return false;
            }
            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                if (!slot.Car.IsLocked && Humans.Pathfinder.HasAnyExit(Humans.Grid, slot.Car.color, slot.Car.ApproachPosition))
                    return false;
            }
            // LoseGame starts the all-slot blink immediately; only the lose UI is delayed.
            GameManager.Instance.LoseGame();
            return true;
        }

        private void CheckGameState()
        {
            if (!initialized)
            {
                return;
            }
            if (!GameManager.Instance.IsState(GameState.Play))
            {
                return;
            }
            if (Humans.Remaining == 0 && WaitSlots.IsEmpty && CarLines.Lines.Count == 0)
            {
                GameManager.Instance.WinGame();
                return;
            }
            TryDetectImmediateJam();
        }

    }
}
