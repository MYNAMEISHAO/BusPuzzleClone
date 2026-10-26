using Cysharp.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;
using System;
using TW.Utility.DesignPattern;
namespace BusPuzzle3D
{
    public partial class Car : MonoBehaviour
    {
        private void OnDisable()
        {
            if (Application.isPlaying) ResetLock();
            ClearCarLink();
            if (Application.isPlaying) ResetHiddenColor();
            departureVersion++;
            if (lightEffectManager != null) lightEffectManager.HideCarLights(transform);
            lightEffectManager = null;
            StopDriveSound();
            departureRequested = false;
            Visual?.ResetAnimations();
        }

        private void StopDriveSound()
        {
            if (driveAudioManager != null) driveAudioManager.StopCarDrive(driveSource);
            else if (driveSource != null) driveSource.Stop();
        }

        public void RejectMove()
        {
            if (isFirstRow)
            {
                Visual?.Brake();
            }
            else
            {
                movement.Bump();
            }
        }

        public void UpdateQueuePosition(Vector3 localPos, bool instant)
        {
            movement.TargetLocalPosition = localPos;
            if (instant)
            {
                transform.localPosition = localPos;
            }
            else
            {
                movement.MoveInQueue(localPos);
            }
        }

        private void UnregisterFromContainer()
        {
            if (carContainer != null)
                carContainer.Unregister(this);

            carContainer = null;
        }

        public void ReturnToPool()
        {
            if (returnedToPool)
                return;

            returnedToPool = true;
            departureVersion++;

            movement?.StopForPool();
            UnregisterFromContainer();

            departureRequested = false;
            IsParked = false;
            isFirstRow = false;
            reservations.Clear();

            // Khi reset, slot và hàng sẽ xóa tham chiếu ngay sau đó.
            Line = null;
            Slot = null;

            if (gameObject.activeSelf)
                SimplePool.DeSpawn(gameObject);
        }

        private void OnDestroy()
        {
            lockVisual?.Dispose();
            hiddenColorVisual?.Dispose();
            UnregisterFromContainer();
        }

    }
}
