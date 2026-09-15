using System.Collections.Generic;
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

        public void OnInit()
        {
            currentSlotCount = 5;
            foreach (var s in Slots)
            {
                if (s.Car != null)
                {
                    Destroy(s.Car.gameObject);
                }
                Destroy(s.gameObject);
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
            GameObject prefab = Instantiate(waitSlotPrefab, this.transform);
            Slots.Add(prefab.GetComponent<WaitSlot>());
        }

        private void SortSlots()
        {
            if (Slots.Count == 0) return;
            float totalWidth = (Slots.Count - 1) * slotSpacing;
            float startX = -totalWidth / 2f;

            for (int i = 0; i < Slots.Count; i++)
            {
                float posX = startX + (i * slotSpacing);
                Slots[i].transform.localPosition = new Vector3(posX, 0, 0);
            }
        }
    }
}