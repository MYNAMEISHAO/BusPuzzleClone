using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Level
    {
        [Header("Linked Cars")]
        [SerializeField, Min(.01f)] private float carLinkWidth = 1f;
        [SerializeField, Min(.01f)] private float carLinkBreakDuration = .45f;

        private void BuildCarLinks()
        {
            var pending = new Dictionary<int, Car>();
            foreach (CarLine line in CarLines.Lines)
            foreach (Car car in line.Cars)
            {
                if (car.LinkId <= 0) continue;
                if (!pending.TryGetValue(car.LinkId, out Car first))
                {
                    pending.Add(car.LinkId, car);
                    continue;
                }
                CarLink.Create(first, car, transform, carLinkWidth);
                pending.Remove(car.LinkId);
            }
        }

        private bool TrySelectLinkedCars(Car selected, Car partner)
        {
            if (!Car.IsSelectableFront(selected) || !Car.IsSelectableFront(partner)
                || selected.Line == partner.Line || !CarLines.Lines.Contains(selected.Line)
                || !CarLines.Lines.Contains(partner.Line))
            {
                selected.RejectMove();
                return false;
            }

            // Stable left-to-right allocation regardless of which member was clicked.
            Car first = selected.transform.position.x <= partner.transform.position.x ? selected : partner;
            Car second = first == selected ? partner : selected;
            WaitSlot firstSlot = WaitSlots.GetFreeForCar(first);
            WaitSlot secondSlot = WaitSlots.GetFreeForCar(second, firstSlot);
            if (firstSlot == null || secondSlot == null)
            {
                selected.RejectMove();
                return false;
            }

            // Everything is validated before changing either queue. No await/yield in this transaction.
            float duration = Mathf.Min(first.LinkBreakTime(firstSlot, carLinkBreakDuration),
                second.LinkBreakTime(secondSlot, carLinkBreakDuration));
            selected.Connection.Break(duration);
            first.Line.RemoveFront(first);
            second.Line.RemoveFront(second);
            firstSlot.Take(first);
            secondSlot.Take(second);
            CarLines.RemoveEmpty();
            return true;
        }

        private bool TryAutoSelectFront()
        {
            for (int i = 0; i < CarLines.Lines.Count; i++)
            {
                CarLine line = CarLines.Lines[i];
                if (line.Cars.Count == 0) continue;
                Car car = line.Cars[0];
                if (!Car.IsSelectableFront(car)) continue;
                if (car.LinkedCar != null && !Car.IsSelectableFront(car.LinkedCar)) continue;
                if (TrySelectCar(car)) return true;
            }
            return false;
        }
    }
}
