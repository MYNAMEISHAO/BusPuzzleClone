using System.Collections.Generic;


using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace BusPuzzle3D {
    [DefaultExecutionOrder(10000)]
    public class Level : MonoBehaviour {
        readonly List<TileHuman> candidates=new List<TileHuman>();
        [field: SerializeField] public TileHumanContainer Humans {get;private set;} 
        [field: SerializeField] public CarLineContainer CarLines {get;private set;} 
        [field: SerializeField] public WaitSlotContainer WaitSlots {get;private set;}
        bool initialized;
        public string Message {get;private set;}="Select a front car";
        public int Size {get;private set;} 
        Camera view;
        T Child<T>(string name,Vector3 position) where T:Component 
        {
            var go=new GameObject(name);
            go.transform.SetParent(transform,false);
            go.transform.localPosition=position;
            return go.AddComponent<T>();
        }
        public void OnInit(LevelData data){
            initialized=false;
            if(Humans==null||CarLines==null||WaitSlots==null) throw new System.InvalidOperationException("Level needs authored containers. Run Bus Puzzle 3D > Create Demo Assets.");
            Size = data.size;
            Message = "Select a front car";
            candidates.Clear();
            WaitSlots.OnInit(data.maxSlot);
            CarLines.ClearLines();
            Humans.ClearHumans();
            Humans.OnInit(data);
            foreach(var d in data.lines)
            {
                if(d.cars.Length==0) continue;
                CarLine line = SimplePool.Spawn<CarLine>(PoolType.CarLine, CarLines.transform.position,null);
                line.OnInit(d);
                CarLines.Add(line);
            }
            view=Camera.main;
            initialized=true;
        } 
        void Update()
        {
            if(GameManager.Instance.IsState(GameState.Win) || GameManager.Instance.IsState(GameState.Lose) || view==null) return;
            Vector2 pos;
            bool clicked;
    #if ENABLE_INPUT_SYSTEM
            clicked=Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame;
            pos=Mouse.current!=null?Mouse.current.position.ReadValue():Vector2.zero;
            if(Touchscreen.current!=null&&Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                clicked=true;
                pos=Touchscreen.current.primaryTouch.position.ReadValue();
            }
    #else
            clicked=Input.GetMouseButtonDown(0); 
            pos=Input.mousePosition;
    #endif
            if(!clicked) return;
            if(Physics.Raycast(view.ScreenPointToRay(pos),out var hit,500))
            {
                foreach (var line in CarLines.Lines)
                    foreach (var car in line.Cars)
                        if (car.OwnsCollider(hit.collider)) { TrySelectCar(car); return; }
            }
        }
        public bool TrySelectCar(Car car)
        {
            if(GameManager.Instance.IsState(GameState.Win) || GameManager.Instance.IsState(GameState.Lose) || car ==null||car.Line==null||!car.isFirstRow)
            {
                Message="Only the front car can move";
                return false;
            }
            var slot=WaitSlots.GetFree();
            if(slot==null)
            {
                Message="Waiting area is full";
                return false;
            }
            var line=car.Line;
            if(!line.RemoveFront(car)) return false;
            slot.Take(car);
            CarLines.RemoveEmpty();
            Message="Collecting matching humans";
            return true;
        }
     // Runs after normal Update logic. Every chosen person changes state in this single synchronous batch.
        void LateUpdate()
        {
            if(!initialized||Humans==null|| GameManager.Instance.IsState(GameState.Win) || GameManager.Instance.IsState(GameState.Lose)) return;
            Humans.CollectEligible(candidates);
            int dispatched=0;
            foreach(var human in candidates)
            {
                foreach(var slot in WaitSlots.Slots)
                {
                    var car=slot.Car;
                    if(car==null||!car.IsParked||car.color!=human.color||car.AvailableSeats<=0) continue;
                    if(human.BeginRun(car))
                    {
                        Humans.OnDispatched();
                        dispatched++;
                    }
                    break;
                }         
            }
            if(Humans.Remaining==0&&WaitSlots.IsEmpty&&CarLines.Lines.Count==0)
            {
                GameManager.Instance.ChangeState(GameState.Win);
            }
            else if(dispatched==0&&Humans.RunningCount==0&&WaitSlots.GetFree()==null&&WaitSlots.Slots.TrueForAll(s => s.Car == null || s.Car.IsParked))
            {
                GameManager.Instance.ChangeState(GameState.Lose);
                Message="JAM - no matching human has an exit";
            }
            else if(Humans.RunningCount>0) Message=Humans.RunningCount+" humans running to reserved seats";
        }

        public void ClearLevel()
        {

            Humans?.ClearHumans(); // Hàm tự viết trong container của bạn
            CarLines?.ClearLines();
            WaitSlots?.OnInit(); // OnInit của WaitSlotContainer đã có code dọn dẹp xe/slots cũ
        }

        public void StopGameplay()
        {
            Humans?.StopAllRunningHumans();
        }
    }
}








