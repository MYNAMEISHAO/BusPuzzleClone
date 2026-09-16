using UnityEngine;
using System.Collections.Generic;
namespace BusPuzzle3D {
    public class Car : MonoBehaviour {
        public int quantity {get;private set;} 
        public int color {get;private set;}
        public int ColorIndex => color; 
        public bool isFirstRow {get;internal set;}
        public int Boarded {get;private set;} 
        public int Remaining => quantity - Boarded;
        readonly HashSet<TileHuman> reservations = new HashSet<TileHuman>();
        public int Reserved => reservations.Count; 
        public int AvailableSeats => Remaining - Reserved;
        public bool TryReserveSeat(TileHuman human)
        {
           return human != null && Slot != null && human.color == color && AvailableSeats > 0 && reservations.Add(human);
        }
        public CarLine Line {get;internal set;} 
        public WaitSlot Slot {get;internal set;} 
        TextMesh label;
        public void OnInit(CarData data,CarLine line)
        {
            quantity=data.quantity;
            color=data.color;
            Line=line;
            if(GetComponentsInChildren<Renderer>(true).Length==0){
                CubeVisual.Cube("Bus body",transform,new Vector3(0,.4f,0),new Vector3(1.5f,.65f,.85f),color,true);
                CubeVisual.Cube("Cabin",transform,new Vector3(0,.86f,0),new Vector3(1.15f,.3f,.65f),color);
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)CubeVisual.Cube("Wheel",transform,new Vector3(x*.5f,.16f,z*.43f),new Vector3(.3f,.3f,.16f),-1);
            }
            foreach(var renderer in GetComponentsInChildren<Renderer>(true)){
                if(renderer.GetComponent<TextMesh>()!=null||renderer.name=="Wheel")continue;
                renderer.sharedMaterial=GlobalColorConfig.Instance.Get(color).carMaterial;
            }
            label=GetComponentInChildren<TextMesh>();
            if(label==null)label=CubeVisual.Text(transform,quantity.ToString(),new Vector3(0,1.25f,0),.22f);
            label.text=quantity.ToString();
        }        public void Board(TileHuman human)
        {
            if(!reservations.Remove(human)) return;
            Boarded++;
            label.text=Remaining.ToString();
            if(Remaining==0)
            {
                Slot.Release();
                Destroy(gameObject);
            }
        }
    }
}



