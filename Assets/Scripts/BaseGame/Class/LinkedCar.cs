using System;

namespace BusPuzzle3D
{
    // Runtime entity for one pair. It does not depend on a rope renderer or animation.
    public sealed class LinkedCar
    {
        public int Id { get; }
        public Car FirstCar { get; }
        public Car SecondCar { get; }
        public bool IsBroken { get; private set; }
        public bool IsReleased { get; private set; }

        internal event Action<float> BreakStarted;
        internal event Action Released;

        public LinkedCar(int id, Car firstCar, Car secondCar)
        {
            if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
            if (firstCar == null || secondCar == null || firstCar == secondCar)
                throw new ArgumentException("A linked pair requires two different cars.");
            if (firstCar.Connection != null || secondCar.Connection != null)
                throw new InvalidOperationException("A car can belong to only one linked pair.");

            Id = id;
            FirstCar = firstCar;
            SecondCar = secondCar;
            firstCar.Connection = secondCar.Connection = this;
        }

        public bool Contains(Car car) => car != null && (car == FirstCar || car == SecondCar);

        public Car Other(Car car) => car == FirstCar ? SecondCar : car == SecondCar ? FirstCar : null;

        public bool CanSelect => !IsBroken && !IsReleased
            && Car.IsSelectableFront(FirstCar) && Car.IsSelectableFront(SecondCar)
            && ReferenceEquals(FirstCar.Connection, this) && ReferenceEquals(SecondCar.Connection, this)
            && FirstCar.Line != SecondCar.Line;

        internal bool TryBreak(float duration)
        {
            if (!CanSelect) return false;
            IsBroken = true;
            BreakStarted?.Invoke(duration);
            return true;
        }

        // Called on pool reset or after the break effect. Safe to call from either car.
        internal void Release()
        {
            if (IsReleased) return;
            IsReleased = true;
            IsBroken = true;
            if (FirstCar != null && ReferenceEquals(FirstCar.Connection, this)) FirstCar.Connection = null;
            if (SecondCar != null && ReferenceEquals(SecondCar.Connection, this)) SecondCar.Connection = null;
            Action released = Released;
            BreakStarted = null;
            Released = null;
            released?.Invoke();
        }
    }
}
