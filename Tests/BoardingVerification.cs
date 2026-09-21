#if UNITY_EDITOR
using System;
using System.Reflection;
using BusPuzzle3D;
using TW.Utility.DesignPattern;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class BoardingVerification
{
    const string Pending = "BoardingVerification.Pending";
    static int checks;
    static BoardingVerification() { EditorApplication.update += OnUpdate; }
    public static void Run() { SessionState.SetBool(Pending, true); EditorApplication.EnterPlaymode(); }
    static void OnUpdate()
    {
        if (EditorApplication.isPlaying && !EditorApplication.isCompiling && SessionState.GetBool(Pending, false))
            Execute();
    }
    static void Set(object target, string name, object value)
    {
        var type = target.GetType();
        var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field != null) field.SetValue(target, value);
        else type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);
    }
    static void Tick(TileHuman human, float dt) => typeof(TileHuman).GetMethod("TickBoarding", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(human, new object[] { dt });
    static void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; Debug.Log("BOARDING PASS: " + name); }
    static void Execute()
    {
        SessionState.SetBool(Pending, false);
        int result = 0;
        try
        {
            var carTemplate = new GameObject("Car template").AddComponent<Car>();
            carTemplate.gameObject.SetActive(false);
            var car = SimplePool.Spawn(carTemplate);
            Set(car, "quantity", 2);
            var slot = new GameObject("Slot").AddComponent<WaitSlot>();
            slot.Take(car);
            Set(car, "IsParked", true);
            var magnet = car.gameObject.AddComponent<CarMagnet>();
            magnet.suckPoint = new GameObject("Destination").transform;
            magnet.suckPoint.position = new Vector3(2, 1, 3);
            var owner = new GameObject("Humans").AddComponent<TileHumanContainer>();
            var grid = new TileHuman[2, 1];
            Set(owner, "Grid", grid); Set(owner, "Remaining", 2); Set(owner, "RunningCount", 2);
            var template = new GameObject("Human template").AddComponent<TileHuman>();
            template.gameObject.AddComponent<CapsuleCollider>();
            template.gameObject.SetActive(false);
            var human = SimplePool.Spawn(template, owner.transform);
            Set(human, "owner", owner); Set(human, "TargetCar", car); grid[0, 0] = human;
            human.transform.localScale = Vector3.one * 1.7f;
            human.ChangeState(human.RunState);
            Check(!magnet.TryAttract(human), "No reservation cannot board");
            Check(car.TryReserveSeat(human), "Reserve before attraction");
            var otherCar = new GameObject("Wrong car").AddComponent<Car>();
            Set(otherCar, "IsParked", true);
            var otherMagnet = otherCar.gameObject.AddComponent<CarMagnet>();
            Check(!otherMagnet.TryAttract(human), "Wrong car cannot steal a human");
            Check(magnet.TryAttract(human) && human.IsBoarding && !human.GetComponent<Collider>().enabled, "Attraction locks movement and disables collision");
            Check(!magnet.TryAttract(human), "Repeated trigger does not restart suction");
            Vector3 start = human.transform.position;
            Tick(human, .15f);
            Check(human.transform.localScale.x < 1.7f && human.transform.position != start && car.Boarded == 0,
                "Effect moves and shrinks before committing seat");
            human.StopMovement();
            Check(!human.IsBoarding && human.transform.position == start && human.GetComponent<Collider>().enabled &&
                Mathf.Abs(human.transform.localScale.x - 1.7f) < .001f && car.Reserved == 1,
                "Cancel restores body without consuming seat");
            human.ChangeState(human.RunState);
            Check(magnet.TryAttract(human), "Cancelled attraction can start again");
            Tick(human, 1f);
            Check(car.Boarded == 1 && car.Reserved == 0 && owner.Remaining == 1 && owner.RunningCount == 1 && grid[0, 0] == null,
                "Completion updates seat and grid exactly once");
            human.Arrive();
            Check(car.Boarded == 1 && !human.gameObject.activeSelf && human.GetComponent<Collider>().enabled &&
                Mathf.Abs(human.transform.localScale.x - 1.7f) < .001f, "Completed human returns to pool with restored body");
            var reused = SimplePool.Spawn(template, owner.transform);
            Check(reused == human && !reused.IsBoarding, "Pool reuses instance without suction state");
            Set(reused, "HasBoarded", false); Set(reused, "owner", owner); Set(reused, "x", 1);
            Set(reused, "TargetCar", car); grid[1, 0] = reused;
            reused.ChangeState(reused.RunState);
            Check(car.TryReserveSeat(reused) && magnet.TryAttract(reused), "Reused human can reserve and board");
            Tick(reused, 1f);
            Check(car.Boarded == 2 && car.Reserved == 0 && !car.gameObject.activeSelf && !slot.isTaken &&
                owner.Remaining == 0 && owner.RunningCount == 0, "Last seat releases car and slot only after effect");
            Debug.Log("BOARDING VERIFICATION SUCCESS: " + checks + " checks");
        }
        catch (Exception ex) { Debug.LogException(ex); result = 1; }
        EditorApplication.Exit(result);
    }
}
#endif
