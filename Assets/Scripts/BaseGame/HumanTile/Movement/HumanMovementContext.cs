using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanMovementContext
    {
        public Transform Transform { get; }
        public HumanMovementConfig Config { get; }
        public TileHuman Human { get; private set; }
        public Car Target { get; private set; }

        public HumanPathGuide PathGuide { get; }
        public HumanAvoidanceSensor Sensor { get; }
        public HumanSteeringSolver Steering { get; }
        public HumanMovementMotor Motor { get; }

        public int SidePreference { get; }

        public HumanMovementContext(Transform transform, HumanMovementConfig config)
        {
            Transform = transform;
            Config = config;
            SidePreference = (transform.GetInstanceID() & 1) == 0 ? 1 : -1;

            Sensor = new HumanAvoidanceSensor(this);
            Motor = new HumanMovementMotor(this);
            Steering = new HumanSteeringSolver(this);
            PathGuide = new HumanPathGuide(this);
        }

        public void Initialize(TileHuman human)
        {
            Human = human;
            Target = null;

            Sensor.RefreshMask();
            Motor.Reset();
            PathGuide.Reset();
        }

        public void SetTarget(Car car)
        {
            Target = car;
        }

        public void ClearTarget()
        {
            Target = null;
            PathGuide.Reset();
        }

        public void Reset()
        {
            Target = null;
            Human = null;

            Motor.Reset();
            PathGuide.Reset();
        }

        public Vector3 GetTargetDirection()
        {
            if (Target == null) return Vector3.zero;
            return HumanMovementMath.FlatDirection(Transform.position, Target.ApproachPosition);
        }

        public float GetTargetDistance()
        {
            if (Target == null) return float.MaxValue;
            return HumanMovementMath.FlatDistance(Transform.position, Target.ApproachPosition);
        }
    }
}