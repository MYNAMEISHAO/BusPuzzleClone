using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace BusPuzzle3D
{
    public partial class Level : MonoBehaviour
    {
        private void Update()
        {
            if (!initialized)
            {
                return;
            }
            if (!GameManager.Instance.IsState(GameState.Play))
            {
                return;
            }
            Keys.Tick(GameSpeed.DeltaTime);
            GlassHouses.Tick(GameSpeed.DeltaTime);
            TryAutoParkRemainingCars();
#if UNITY_EDITOR
            if (EditorBlockManualInput) return;
#endif
            if (view == null)
            {
                return;
            }
            Vector2 position;
            bool clicked;
#if ENABLE_INPUT_SYSTEM
            clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            position = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                clicked = true;
                position = Touchscreen.current.primaryTouch.position.ReadValue();
            }
#else
            clicked = Input.GetMouseButtonDown(0);
            position = Input.mousePosition;
#endif
            if (!clicked)
            {
                return;
            }
            if (EventSystem.current != null)
            {
                if (EventSystem.current.IsPointerOverGameObject())
                {
                    return;
                }
                if (Input.touchCount > 0 && EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId))
                {
                    return;
                }
            }
            Ray ray = view.ScreenPointToRay(position);
            if (!Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                return;
            }
            Car clickedCar = ComponentCache.CarOwner(hit.collider);
            if (clickedCar != null && clickedCar.Line != null
                && CarLines.Lines.Contains(clickedCar.Line) && clickedCar.Line.Cars.Contains(clickedCar) && clickedCar.OwnsCollider(hit.collider))
            {
#if UNITY_EDITOR
                SelectEditorCar(clickedCar);
#else
                TrySelectCar(clickedCar);
#endif
            }
        }

        private void TryAutoParkRemainingCars()
        {
            int remainingCars = 0;
            foreach (CarLine line in CarLines.Lines)
            {
                remainingCars += line.Cars.Count;
            }
            if (remainingCars == 0) return;

            int freeSlots = 0;
            foreach (WaitSlot slot in WaitSlots.Slots)
            {
                if (!slot.isTaken) freeSlots++;
            }
            if (freeSlots != remainingCars) return;

            GameSpeed.SetDoubleSpeed(true);
            // Selection removes empty lines, so fetch the next front car anew.
            while (CarLines.Lines.Count > 0)
            {
                CarLines.RemoveEmpty();
                if (!TryAutoSelectFront()) break;
            }
        }

        public bool TrySelectCar(Car car)
        {
            if (!initialized)
            {
                return false;
            }
            if (!GameManager.Instance.IsState(GameState.Play))
            {
                return false;
            }
            if (car == null)
            {
                return false;
            }
            if (car.Line == null)
            {
                return false;
            }
            // Unlock when Block has returned to its starting position.
            if (car.Visual != null && !car.Visual.CanAcceptClick()) return false;
            if (car.LinkedCar != null) return TrySelectLinkedCars(car);
            if (!car.isFirstRow)
            {
                car.RejectMove();
                return true;
            }
            WaitSlot slot = WaitSlots.GetFreeForCar(car);
            if (slot == null)
            {
                car.RejectMove();
                return false;
            }
            CarLine line = car.Line;
            if (!line.RemoveFront(car))
            {
                return false;
            }
            slot.Take(car);
            CarLines.RemoveEmpty();
            return true;
        }

    }
}
