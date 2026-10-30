using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public class WaitSlotContainer : MonoBehaviour
    {
        public List<WaitSlot> Slots { get; } = new List<WaitSlot>();

        [SerializeField] private float slotSpacing = 1.5f;

        private bool loseWarning;

        public float SlotSpacing => slotSpacing;
        public void OnInit(int count = 5)
        {
            ClearSlots();

            int slotCount = Mathf.Max(1, count);

            for (int i = 0; i < slotCount; i++)
                CreateNewSlot();

            SortSlots();
        }
        public void ClearSlots()
        {
            loseWarning = false;

            foreach (WaitSlot slot in Slots)
            {
                if (slot == null)
                    continue;

                slot.ResetBeforeDespawn();
                if (Application.isPlaying) SimplePool.DeSpawn(slot.gameObject);
                else DestroyImmediate(slot.gameObject);
            }

            Slots.Clear();
        }

        public void SetLoseWarning(bool enabled)
        {
            loseWarning = enabled;
            RefreshWarnings();
        }

        public void RefreshWarnings()
        {
            WaitSlot lastFree = null;
            int freeCount = 0;
            bool playing = GameManager.Instance.IsState(GameState.Play);
            foreach (WaitSlot slot in Slots)
            {
                if (slot == null || slot.isTaken) continue;
                freeCount++;
                lastFree = slot;
            }
            // Only a confirmed jam may blink occupied slots; fullness alone is not a jam.
            bool jamWarning = loseWarning && freeCount == 0;
            foreach (WaitSlot slot in Slots)
            {
                if (slot == null) continue;
                bool shouldBlink = jamWarning || (playing && freeCount == 1 && slot == lastFree);
                slot.SetBlinking(shouldBlink, allowOccupied: jamWarning);
            }
        }

        public WaitSlot GetFree()
        {
            return Slots.Find(s => !s.isTaken);
        }

        public WaitSlot GetFreeForCar(Car car, WaitSlot excluded = null)
        {
            if (car == null) return null;
            Vector3 origin = car.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized;
            WaitSlot nearest = null;
            float nearestDistance = float.PositiveInfinity;
            float smallestAngle = float.PositiveInfinity;
            foreach (WaitSlot slot in Slots)
            {
                if (slot == null || slot.isTaken || slot == excluded) continue;
                Vector3 delta = Vector3.ProjectOnPlane(slot.transform.position - origin, Vector3.up);
                float distance = delta.sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearest = slot;
                    nearestDistance = distance;
                }
                if (Vector3.Dot(forward, delta) <= 0f) continue;
                smallestAngle = Mathf.Min(smallestAngle, Vector3.Angle(forward, delta));
            }
            if (float.IsPositiveInfinity(smallestAngle)) return nearest;

            // Compare against the global minimum so near-equal angles do not
            // gradually drift towards larger angles as the list is scanned.
            const float angleTolerance = 1f;
            WaitSlot best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (WaitSlot slot in Slots)
            {
                if (slot == null || slot.isTaken || slot == excluded) continue;
                Vector3 delta = Vector3.ProjectOnPlane(slot.transform.position - origin, Vector3.up);
                if (Vector3.Dot(forward, delta) <= 0f
                    || Vector3.Angle(forward, delta) > smallestAngle + angleTolerance) continue;
                if (delta.sqrMagnitude >= bestDistance) continue;
                best = slot;
                bestDistance = delta.sqrMagnitude;
            }
            return best;
        }

        public bool IsEmpty => Slots.TrueForAll(s => !s.isTaken);

        private void CreateNewSlot()
        {
            WaitSlot slot = Application.isPlaying
                ? SimplePool.Spawn<WaitSlot>(GlobalPrefabConfig.Instance.WaitSlotPrefab, transform)
                : Instantiate(GlobalPrefabConfig.Instance.WaitSlotPrefab, transform);
            slot.transform.localRotation = GlobalPrefabConfig.Instance.WaitSlotPrefab.transform.localRotation;
            Slots.Add(slot);
            slot.OnInit(this);
        }

        private void SortSlots()
        {
            if (Slots.Count == 0) return;
            float totalWidth = (Slots.Count - 1) * slotSpacing;
            float startX = -totalWidth / 2f;

            for (int i = 0; i < Slots.Count; i++)
            {
                float posX = startX + (i * slotSpacing);
                Slots[i].transform.localPosition = new Vector3(posX, 0.1f, 0);
            }
        }
    }
}
