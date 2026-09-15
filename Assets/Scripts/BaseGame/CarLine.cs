using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D {
public class CarLine : MonoBehaviour {
 public List<Car> Cars {get;}=new List<Car>(); public Vector3 TargetPosition;
 public void OnInit(CarLineData data){foreach(var d in data.cars){var go=new GameObject("Car "+d.color);go.transform.SetParent(transform,false);var car=go.AddComponent<Car>();car.OnInit(d,this);Cars.Add(car);}Rearrange();}
 public bool RemoveFront(Car car){if(Cars.Count==0||Cars[0]!=car)return false;Cars.RemoveAt(0);car.Line=null;car.isFirstRow=false;Rearrange();return true;}
 void Rearrange(){for(int i=0;i<Cars.Count;i++){Cars[i].isFirstRow=i==0;Cars[i].transform.localPosition=new Vector3(0,0,-i*1.65f);}}
 void Update(){transform.localPosition=Vector3.Lerp(transform.localPosition,TargetPosition,1-Mathf.Exp(-8*Time.deltaTime));}
}
}
