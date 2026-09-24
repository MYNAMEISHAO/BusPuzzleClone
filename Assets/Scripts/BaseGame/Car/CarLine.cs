using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D {
    public class CarLine : MonoBehaviour 
    {
        public List<Car> Cars {get;}=new List<Car>(); 
        public Vector3 TargetPosition;
        [SerializeField, Min(.1f)] private float carSpacing = 3f;
        public float CarSpacing => carSpacing;
        private Car carPrefab;
        public void OnInit(CarLineData data)
        {
            foreach(var d in data.cars)
            {
                carPrefab = GlobalPrefabConfig.Instance.CarPrefab;
                Car car = SimplePool.Spawn<Car>(carPrefab, transform);
                car.OnInit(d,this);
                Cars.Add(car);
            }
            Rearrange(true);
        }
        public bool RemoveFront(Car car)
        {
            if (Cars.Count == 0 || Cars[0] != car)
            {
                return false;
            }
            Cars.RemoveAt(0);
            car.Line=null;
            car.isFirstRow=false;
            Rearrange(false);
            return true;
        }
        void Rearrange(bool instant)
        {
            for(int i=0;i<Cars.Count;i++)
            {
                Cars[i].isFirstRow=i==0;
                Vector3 targetLocal = new Vector3(0, 0, -i * carSpacing);

                Cars[i].UpdateQueuePosition(targetLocal, instant);
            }
        }
        public void SetCenterTarget(Vector3 target, bool animate)
        {
            if ((TargetPosition - target).sqrMagnitude < .000001f) return;
            float shift = target.x - transform.localPosition.x;
            TargetPosition = target;
            if (!animate || Mathf.Abs(shift) < .001f) return;
            foreach (var car in Cars) car.Visual?.Rumbling(shift < 0f);
        }

        void Update()
        {
            transform.localPosition=Vector3.Lerp(transform.localPosition,TargetPosition,1-Mathf.Exp(-8*GameSpeed.DeltaTime));
        }
    }
}


