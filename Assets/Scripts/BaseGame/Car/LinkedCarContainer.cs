using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    // Owns runtime pairs. No Update, spawning of cars, or slot allocation here.
    public sealed class LinkedCarContainer
    {
        private readonly List<LinkedCar> pairs = new List<LinkedCar>();
        public IReadOnlyList<LinkedCar> Pairs => pairs;

        public void OnInit(CarLineData[] lines, CarContainer cars, Transform parent, float width)
        {
            Clear();
            List<LinkedCarData> data = ReadPairs(lines);
            // Resolve only after every car has been spawned and registered.
            try
            {
                foreach (LinkedCarData item in data)
                {
                    if (!cars.TryGetCar(item.FirstCarId, out Car first)
                        || !cars.TryGetCar(item.SecondCarId, out Car second))
                        throw new InvalidOperationException($"Missing car in linked pair {item.Id}.");
                    var pair = new LinkedCar(item.Id, first, second);
                    pairs.Add(pair);
                    CarLink.Create(pair, parent, width);
                }
            }
            catch
            {
                Clear();
                throw;
            }
        }

        // Adapt existing assets without rewriting linkId or Editor authoring data.
        internal static List<LinkedCarData> ReadPairs(CarLineData[] lines)
        {
            var result = new List<LinkedCarData>();
            var pending = new Dictionary<int, int>();
            var completed = new HashSet<int>();
            int carId = 0;
            if (lines == null) return result;
            foreach (CarLineData line in lines)
            {
                if (line?.cars == null) continue;
                foreach (CarData car in line.cars)
                {
                    carId++;
                    if (car == null) throw new InvalidOperationException("Missing car data.");
                    if (car.linkId == 0) continue;
                    if (car.linkId < 0 || completed.Contains(car.linkId))
                        throw new InvalidOperationException($"Invalid linked pair {car.linkId}.");
                    if (!pending.TryGetValue(car.linkId, out int firstId))
                        pending.Add(car.linkId, carId);
                    else
                    {
                        result.Add(new LinkedCarData(car.linkId, firstId, carId));
                        pending.Remove(car.linkId);
                        completed.Add(car.linkId);
                    }
                }
            }
            if (pending.Count != 0) throw new InvalidOperationException("Linked pair is missing its second car.");
            return result;
        }

        public void Clear()
        {
            foreach (LinkedCar pair in pairs) pair.Release();
            pairs.Clear();
        }
    }
}
