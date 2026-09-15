using UnityEngine;
namespace BusPuzzle3D {
    public class WaitSlot : MonoBehaviour {
        public bool isTaken => Car != null; 
        public Car Car {get;private set;}
        public void OnInit(int index)
        {
            CubeVisual.Cube("Parking pad",transform,new Vector3(0,-.1f,0),new Vector3(1.9f,.16f,1.3f),-1);
            CubeVisual.Text(transform,"P"+(index+1),new Vector3(0,.02f,-.85f),.12f);
        }
        public void Take(Car car)
        {
            Car=car;
            car.Slot=this;
            car.transform.SetParent(transform,true);
            car.transform.localPosition=Vector3.zero;
        }
        public void Release()
        {
            if(Car!=null) Car.Slot=null;
            Car=null;
        }
    }
}
