using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class CarContainer : MonoBehaviour
    {
        private readonly List<Car> cars = new List<Car>();
        private readonly List<Car> clearBuffer = new List<Car>();

        public IReadOnlyList<Car> Cars => cars;
        public int Count => cars.Count;
        public bool IsEmpty => cars.Count == 0;

        internal void Register(Car car)
        {
            if (car != null && !cars.Contains(car))
                cars.Add(car);
        }

        internal void Unregister(Car car)
        {
            cars.Remove(car);
        }

        public void ClearCars()
        {
            clearBuffer.Clear();
            clearBuffer.AddRange(cars);

            // ReturnToPool hủy đăng ký, nên duyệt bản sao.
            for (int i = 0; i < clearBuffer.Count; i++)
            {
                Car car = clearBuffer[i];

                if (car != null)
                    car.ReturnToPool();
            }

            cars.Clear();
            clearBuffer.Clear();
        }
    }
}
