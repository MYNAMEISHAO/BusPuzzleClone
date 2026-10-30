#if UNITY_EDITOR
using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Level
    {
        public bool EditorBlockManualInput { get; set; }
        public static event System.Action<Level, Car, bool> EditorCarSelected;

        private void SelectEditorCar(Car car)
        {
            bool selected = TrySelectCar(car);
            if (selected) EditorCarSelected?.Invoke(this, car, car.Line == null);
        }

        // Editing an unfinished design must not start dispatch or require balanced seats.
        public void LoadVehicleEditorPreview(CarLineData[] lines, int slots)
        {
            if (Application.isPlaying) return;
            ClearVehicleEditorPreview();
            WaitSlots.OnInit(slots);
            Cars.OnInit(lines, CarLines);
            if (CarLinkRules.Validate(lines, slots, out _))
                LinkedCars.OnInit(lines, Cars, transform, carLinkWidth);
        }

        public void ClearVehicleEditorPreview()
        {
            if (Application.isPlaying) return;
            LinkedCars.Clear();
            Cars?.ClearCars();
            CarLines?.ClearLines();
            WaitSlots?.ClearSlots();
        }
    }
}
#endif
