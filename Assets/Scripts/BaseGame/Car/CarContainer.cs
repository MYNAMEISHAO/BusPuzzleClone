using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    [DisallowMultipleComponent]
    public sealed class CarContainer : MonoBehaviour
    {
        private readonly List<Car> cars = new List<Car>();
        private readonly List<Car> clearBuffer = new List<Car>();
        private readonly Dictionary<int, Car> carsById = new Dictionary<int, Car>();

        public IReadOnlyList<Car> Cars => cars;
        public int Count => cars.Count;
        public bool IsEmpty => cars.Count == 0;

        // IDs belong to this load, in column/row order. Level assets stay unchanged.
        public void OnInit(CarLineData[] lines, CarLineContainer lineContainer)
        {
            ClearCars();
            lineContainer.ClearLines();
            if (lines == null) return;
            var config = GlobalPrefabConfig.Instance;
            int id = 0;
            foreach (CarLineData data in lines)
            {
                if (data?.cars == null || data.cars.Length == 0) continue;
                CarLine line = Application.isPlaying
                    ? SimplePool.Spawn<CarLine>(config.CarLinePrefab, lineContainer.transform)
                    : Instantiate(config.CarLinePrefab, lineContainer.transform);
                line.ClearCars();
                foreach (CarData carData in data.cars)
                {
                    Car car = Application.isPlaying
                        ? SimplePool.Spawn<Car>(config.CarPrefab, line.transform)
                        : Instantiate(config.CarPrefab, line.transform);
                    car.OnInit(carData, line, this, ++id);
                    line.Cars.Add(car);
                }
                line.ArrangeInitialCars();
                lineContainer.Add(line);
            }
        }

        public bool TryGetCar(int id, out Car car) => carsById.TryGetValue(id, out car);

        internal void Register(Car car)
        {
            if (car != null && !cars.Contains(car))
            {
                carsById.Add(car.Id, car);
                cars.Add(car);
            }
        }

        internal void Unregister(Car car)
        {
            cars.Remove(car);
            if (car != null && carsById.TryGetValue(car.Id, out Car registered) && registered == car)
                carsById.Remove(car.Id);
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
                {
                    if (Application.isPlaying) car.ReturnToPool();
                    else DestroyImmediate(car.gameObject);
                }
            }

            cars.Clear();
            carsById.Clear();
            clearBuffer.Clear();
        }
    }
}
