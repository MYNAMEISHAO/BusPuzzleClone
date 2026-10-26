using Cysharp.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;
using System;
using TW.Utility.DesignPattern;
namespace BusPuzzle3D
{
    public partial class Car : MonoBehaviour
    {
        public void MoveToSlot(WaitSlot slot)
        {
            Slot = slot;
            IsParked = false;
            transform.SetParent(slot.transform, true);
            if (driveSource == null)
            {
                driveSource = gameObject.AddComponent<AudioSource>();
                driveSource.playOnAwake = false;
            }
            driveAudioManager = AudioManager.Instance;
            driveAudioManager.PlayCarDrive(driveSource);
            movement.MoveTo(slot, OnArrivalDone);
        }

        private void OnArrivalDone()
        {
            StopDriveSound();
            IsParked = true;
            doorVisual?.Open();
            if (Level.Instance != null) Level.Instance.OnCarParked(this);
        }

        public bool TryReserveSeat(TileHuman human)
        {
            return !IsLocked && human != null && Slot != null && IsParked && human.color == color && AvailableSeats > 0 && reservations.Add(human);
        }

        public bool HasReservation(TileHuman human)
        {
            return reservations.Contains(human);
        }

        public void CancelReservation(TileHuman human)
        {
            reservations.Remove(human);
        }

        internal bool IsLastToStartBoarding(TileHuman human)
        {
            if (!reservations.Contains(human)) return false;
            int arriving = Boarded;
            foreach (var passenger in reservations)
                if (passenger != null && passenger != human && passenger.IsBoarding) arriving++;
            return arriving == quantity - 1;
        }

        public bool TryBoard(TileHuman human)
        {
            if (!IsLocked && HasReservation(human))
            {
                Board(human);
                return true;
            }
            return false;
        }

        public void Board(TileHuman human)
        {
            if (!reservations.Remove(human)) return;

            Boarded++;
            if (number != null) number.UpdateNumber(Remaining);

            if (Remaining != 0 || departureRequested) return;
            departureRequested = true;
            AudioManager.Instance.PlayCarFull();
            IsParked = false;
            int version = ++departureVersion;
            WaitSlot completedSlot = Slot;
            if (completedSlot == null) { LeaveSlot(); return; }
            completedSlot.PlayCompleteEffect();
            LeaveAfterDelayAsync(version, completedSlot).Forget();
        }

        private async UniTask LeaveAfterDelayAsync(int version, WaitSlot completedSlot)
        {
            float elapsed = 0f;
            while (elapsed < .4f)
            {
                await UniTask.NextFrame();
                if (this == null || version != departureVersion || returnedToPool || !isActiveAndEnabled || !departureRequested) return;
                if (Slot != completedSlot || completedSlot == null || completedSlot.Car != this) return;
                elapsed += Mathf.Max(0f, GameSpeed.DeltaTime);
            }
            LeaveSlot();
        }

        internal void TurnOnDepartureLights()
        {
            if (!isActiveAndEnabled || returnedToPool) return;
            lightEffectManager = EffectManager.Instance;
            lightEffectManager.ShowCarLights(transform, lightPoint);
        }

        private void LeaveSlot()
        {
            if (!departureRequested || !isActiveAndEnabled) return;
            AudioManager.Instance.PlayCarLeave();
            doorVisual?.Close();
            departureRequested = false;
            if (Slot != null && Slot.Car == this) Slot.Release();
            if (Level.Instance != null) Level.Instance.TriggerDispatchCheck();
            movement.DriveAway(ReturnToPool);
        }

    }
}
