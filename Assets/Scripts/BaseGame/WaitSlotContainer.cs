using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public class WaitSlotContainer : MonoBehaviour
    {
        public int maxSlotCount { get; private set; }
        public int currentSlotCount = 5;
        public List<WaitSlot> Slots { get; } = new List<WaitSlot>();

        [SerializeField] private float slotSpacing = 1.5f;

        private bool loseWarning;

        public float SlotSpacing => slotSpacing;
        public void OnInit(int count = 5)
        {
            loseWarning = false;
            currentSlotCount = Mathf.Max(1, count);
            foreach (var s in Slots)
            {
                if (s.Car != null)
                {
                    SimplePool.DeSpawn(s.Car.gameObject);
                }
            }
            foreach (WaitSlot slot in Slots)
            {
                slot.SetBlinking(false);
                slot.Release();
                SimplePool.DeSpawn(slot.gameObject);
            }
            Slots.Clear();
            for (int i = 0; i < currentSlotCount; i++)
            {
                CreateNewSlot();
            }
            SortSlots();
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

        public bool IsEmpty => Slots.TrueForAll(s => !s.isTaken);

        public void AddSlot()
        {
            currentSlotCount++;
            CreateNewSlot();
            SortSlots();
        }
        private void CreateNewSlot()
        {
            WaitSlot slot = SimplePool.Spawn<WaitSlot>(GlobalPrefabConfig.Instance.WaitSlotPrefab, transform);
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


