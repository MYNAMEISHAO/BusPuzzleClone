using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D {
    public class CarLine : GameUnit 
    {
        public List<Car> Cars {get;}=new List<Car>(); 
        public Vector3 TargetPosition;
        [SerializeField, Min(.1f)] private float carSpacing = 3f;
        public float CarSpacing => carSpacing;
        public void OnInit(CarLineData data)
        {
            foreach(var d in data.cars)
            {
                Car car = SimplePool.Spawn<Car>(PoolType.Car, transform.position, null, unit =>
                {
                    // SetParent(transform, true): Đặt CarLine làm cha. 
                    // tham số 'true' giúp giữ nguyên vị trí World Position của xe.
                    unit.transform.SetParent(this.transform, true);
                });
                car.OnInit(d,this);
                Cars.Add(car);
            }
            Rearrange();
        }
        public bool RemoveFront(Car car)
        {
            if(Cars.Count==0||Cars[0]!=car) return false;
            Cars.RemoveAt(0);
            car.Line=null;
            car.isFirstRow=false;
            Rearrange();
            return true;
        }
        void Rearrange()
        {
            for(int i=0;i<Cars.Count;i++)
            {
                Cars[i].isFirstRow=i==0;
                Cars[i].transform.localPosition=new Vector3(0,0,-i*carSpacing);
            }
        }
        void Update()
        {
            transform.localPosition=Vector3.Lerp(transform.localPosition,TargetPosition,1-Mathf.Exp(-8*Time.deltaTime));
        }
    }
}


