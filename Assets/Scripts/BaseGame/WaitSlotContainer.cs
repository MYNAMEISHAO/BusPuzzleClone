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

        [SerializeField] private GameObject waitSlotPrefab;
        [SerializeField] private float slotSpacing = 1.5f;

        public float SlotSpacing => slotSpacing;
        public void OnInit(int count = 5)
        {
            currentSlotCount = Mathf.Max(1, count);
            foreach (var s in Slots)
            {
                if (s.Car != null)
                {
                    SimplePool.DeSpawn(s.Car.gameObject);
                }
            }
            Slots.Clear();
            for (int i = 0; i < currentSlotCount; i++)
            {
                CreateNewSlot();
            }
            SortSlots();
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
            Slots.Add(slot);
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


