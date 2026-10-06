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
        public void OnInit(CarLineData data)
        {
            ClearCars();
            Car carPrefab = GlobalPrefabConfig.Instance.CarPrefab;
            foreach(var d in data.cars)
            {
                Car car = SimplePool.Spawn<Car>(carPrefab, transform);
                car.OnInit(d,this);
                Cars.Add(car);
            }
            Rearrange(true);
        }
        public void ClearCars()
        {
            foreach (Car car in Cars)
            {
                if (car == null) continue;
                car.Line = null;
                SimplePool.DeSpawn(car.gameObject);
            }
            Cars.Clear();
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
            bool changed = Mathf.Abs(target.x - TargetPosition.x) > .0001f;
            float deltaX = target.x - transform.localPosition.x;
            TargetPosition = target;
            // Initial layout must be anchored immediately, including reused pooled lines.
            if (!animate) transform.localPosition = target;
            else if (changed && Mathf.Abs(deltaX) > .0001f)
            {
                // Trigger once per new destination, not on each interpolation frame.
                foreach (Car car in Cars)
                    if (car != null) car.Visual?.Shake(deltaX > 0f);
            }
        }

        void Update()
        {
            transform.localPosition=Vector3.Lerp(transform.localPosition,TargetPosition,1-Mathf.Exp(-8*GameSpeed.DeltaTime));
        }
    }
}


