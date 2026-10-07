using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanMovementContext
    {
        public Transform Transform { get; }
        public HumanLocalMovement Movement { get; }
        public TileHuman Human { get; private set; }
        public Car Target { get; private set; }
        public HumanPathGuide PathGuide { get; }
        public HumanAvoidanceSensor Sensor { get; }
        public HumanSteeringSolver Steering { get; }
        public HumanMovementMotor Motor { get; }
        public int SidePreference { get; }
        public int HumanId { get; private set; }

        public HumanMovementContext(Transform transform, HumanLocalMovement config)
        {
            Transform = transform;
            Movement = config;
            SidePreference = (transform.GetInstanceID() & 1) == 0 ? 1 : -1;
            Sensor = transform.GetComponent<HumanAvoidanceSensor>();
            Sensor.Initialize(this);
            Motor = transform.GetComponent<HumanMovementMotor>();
            Motor.Initialize(this);
            Steering = transform.GetComponent<HumanSteeringSolver>();
            Steering.Initialize(this);
            PathGuide = transform.GetComponent<HumanPathGuide>();
            PathGuide.Initialize(this);
        }

        public void Initialize(TileHuman human)
        {
            Human = human;
            HumanId = human.GetInstanceID();
            Target = null;
            Sensor.RefreshMask();
            Motor.Stop();
            PathGuide.ResetPath();
        }

        public void SetTarget(Car car)
        {
            Target = car;
        }

        public void ClearTarget()
        {
            Target = null;
            PathGuide.ResetPath();
        }

        public void Reset()
        {
            ClearTarget();
            Motor.Stop();
            Human = null;
        }
    }
}
