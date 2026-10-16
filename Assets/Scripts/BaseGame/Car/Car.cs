using Cysharp.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;
using System;
using TW.Utility.DesignPattern;

namespace BusPuzzle3D
{
    [RequireComponent(typeof(CarLocalMovement))]
    public class Car : MonoBehaviour
    {
        private CarContainer carContainer;
        private bool returnedToPool;
        public CarVisual Visual { get; private set; }
        private DoorVisual doorVisual;
        public BoxCollider QueueBody { get; private set; }
        public int quantity { get; private set; }
        public int color { get; private set; }
        public bool isFirstRow = false;
        public int Boarded { get; private set; }
        public CarMagnet magnet;
        public Vector3 ApproachPosition => magnet.transform.position;
        [SerializeField] private MeshRenderer[] colorChanged;
        public bool IsParked { get; private set; }
        [SerializeField] private CarLocalMovement movement;
        private bool departureRequested;
        private int departureVersion;
        private AudioSource driveSource;
        private AudioManager driveAudioManager;
        private EffectManager lightEffectManager;
        [Header("Effect Spawn Points")]
        [SerializeField] private Transform smokePoint;
        [SerializeField] private Transform hitPoint;
        [SerializeField] private Transform lightPoint;
        public Transform SmokePoint => smokePoint;
        public Transform HitPoint => hitPoint;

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
            if (Level.Instance != null) Level.Instance.TriggerDispatchCheck();
        }

        public int Remaining => quantity - Boarded;
        readonly HashSet<TileHuman> reservations = new HashSet<TileHuman>();
        public int Reserved => reservations.Count;
        public int AvailableSeats => Remaining - Reserved;

        public bool TryReserveSeat(TileHuman human)
        {
            return human != null && Slot != null && IsParked && human.color == color && AvailableSeats > 0 && reservations.Add(human);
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
            if (HasReservation(human))
            {
                Board(human);
                return true;
            }
            return false;
        }
        public CarLine Line { get; internal set; }
        public WaitSlot Slot { get; internal set; }
        public CarNumber number;
        private Collider[] hitColliders;
        public bool OwnsCollider(Collider candidate) => hitColliders != null && Array.IndexOf(hitColliders, candidate) >= 0;

        public void OnInit(CarData data, CarLine line)
        {
            departureVersion++;
            UnregisterFromContainer();
            returnedToPool = false;
            if (Visual == null) Visual = GetComponentInChildren<CarVisual>(true);
            Visual?.ResetAnimations();
            if (doorVisual == null) doorVisual = GetComponentInChildren<DoorVisual>(true);
            doorVisual?.ResetClosed();
            departureRequested = false;
            if (hitColliders == null) hitColliders = ComponentCache.Collect<Collider>(transform);
            if (hitColliders.Length == 0)
            {
                var bounds = new Bounds(Vector3.zero, Vector3.zero);
                bool found = false;
                foreach (var renderer in ComponentCache.Collect<MeshRenderer>(transform))
                {
                    var local = renderer.localBounds;
                    var matrix = transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                    for (int i = 0; i < 8; i++)
                    {
                        var point = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                        else bounds.Encapsulate(point);
                    }
                }
                var collider = gameObject.AddComponent<BoxCollider>();
                collider.center = bounds.center;
                collider.size = found ? Vector3.Max(bounds.size, Vector3.one * .05f) : new Vector3(1.5f, 1f, 2f);
                hitColliders = new Collider[] { collider };
            }

            if (number == null)
            {
                var labels = ComponentCache.Collect<CarNumber>(transform);
                if (labels.Length > 0) number = labels[0];
            }
            isFirstRow = false;
            Boarded = 0;
            reservations.Clear();
            Slot = null;
            IsParked = false;
            quantity = data.quantity;
            color = data.color;
            Line = line;
            ApplyColor();
            if (number != null) number.UpdateNumber(Remaining);
            movement.Initialize(this);
            QueueBody = GetComponent<BoxCollider>();
            carContainer = Level.Instance.Cars;
            carContainer.Register(this);
        }

        private void ApplyColor()
        {
            if (colorChanged == null) return;
            Material carMaterial = GlobalColorConfig.Instance.Get(color).carMaterial;
            if (carMaterial == null) return;
            foreach (var mesh in colorChanged)
            {
                if (mesh == null) continue;
                Material[] materials = mesh.sharedMaterials;
                if (materials.Length == 0) continue;
                // Slot 0 is the painted surface; preserve glass, trim and other material slots.
                materials[0] = carMaterial;
                mesh.sharedMaterials = materials;
            }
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

        private void OnDisable()
        {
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
            UnregisterFromContainer();
        }
    }
}
