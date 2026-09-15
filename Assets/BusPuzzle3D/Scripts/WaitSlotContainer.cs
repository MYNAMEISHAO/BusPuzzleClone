using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D {
    public class WaitSlotContainer : MonoBehaviour {
        public int maxSlotCount {get;private set;}
        public int currentSlotCount = 5;
        public List<WaitSlot> Slots {get;} = new List<WaitSlot>();
        [SerializeField] private GameObject waitSlotPrefab;
        public void OnInit()
        {
            currentSlotCount = 5;
            Slots.Clear();
            for (int i = 0; i < currentSlotCount; i++)
            {
                GameObject prefab = Instantiate(waitSlotPrefab, this.transform);
                Slots[i] = prefab.GetComponent<WaitSlot>();
            }
            for(int i=0; i<currentSlotCount ;i++)
            {
                var s = Slots[i];
                if(s.Car!=null)
                {
                    var car = s.Car;
                    s.Release();
                    car.gameObject.SetActive(false);
                    Destroy(car.gameObject);
                }
                s.gameObject.SetActive(i<currentSlotCount);
                if(i<currentSlotCount) Slots.Add(s);
            }
        }
        public WaitSlot GetFree()
        {
            return Slots.Find(s=>!s.isTaken);
        }
        public bool IsEmpty=>Slots.TrueForAll(s=>!s.isTaken);
        public void AddSlot()
        {
            
        }
    }
}
