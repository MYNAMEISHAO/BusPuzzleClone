using System;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        private const string CarDragKey = "BusPuzzle.CarLayoutDrag";
        private CarData pressedCar;
        private Vector2 carPressPosition;
        private int carDragControl;
        private Rect carDragViewport;

        private bool IsCarPointerInViewport()
        {
            return carDragViewport.Contains(GUIUtility.GUIToScreenPoint(Event.current.mousePosition));
        }

        private sealed class CarDragPayload
        {
            internal HumanMapPainterWindow Owner;
            internal CarData Car;
        }

        private CarData DraggedCar
        {
            get
            {
                var payload = DragAndDrop.GetGenericData(CarDragKey) as CarDragPayload;
                return payload != null && payload.Owner == this
                    && FindCarColumn(payload.Car) >= 0 ? payload.Car : null;
            }
        }

        private void HandleCarDragSource(Rect header, CarData car)
        {
            int control = GUIUtility.GetControlID(FocusType.Passive, header);
            Event e = Event.current;
            if (e.type == EventType.Repaint)
                EditorGUIUtility.AddCursorRect(header, MouseCursor.Pan);
            if (e.type == EventType.MouseDown && e.button == 0 && header.Contains(e.mousePosition)
                && IsCarPointerInViewport())
            {
                pressedCar = car;
                carPressPosition = e.mousePosition;
                GUIUtility.hotControl = carDragControl = control;
                GUI.FocusControl(null);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && pressedCar == car
                && GUIUtility.hotControl == control && (e.mousePosition - carPressPosition).sqrMagnitude >= 25f)
            {
                DragAndDrop.PrepareStartDrag();
                DragAndDrop.objectReferences = Array.Empty<UnityEngine.Object>();
                DragAndDrop.SetGenericData(CarDragKey, new CarDragPayload { Owner = this, Car = car });
                GUIUtility.hotControl = 0;
                pressedCar = null;
                pendingLinkCar = pendingSwapCar = null;
                DragAndDrop.StartDrag($"Xe ID {car.color} · {car.quantity} ghế");
                e.Use();
            }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == control)
            {
                GUIUtility.hotControl = 0;
                pressedCar = null;
                e.Use();
            }
        }

        private Action HandleCarDrop(Rect rect, CarData target, CarColumnDraft emptyColumn = null)
        {
            CarData source = DraggedCar;
            if (source == null || source == target || !rect.Contains(Event.current.mousePosition)
                || !IsCarPointerInViewport()) return null;
            Event e = Event.current;
            if (e.type == EventType.Repaint) DrawCarOutline(rect, Color.cyan, 4f);
            if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform) return null;
            DragAndDrop.visualMode = DragAndDropVisualMode.Move;
            Repaint();
            bool perform = e.type == EventType.DragPerform;
            if (perform) DragAndDrop.AcceptDrag();
            e.Use();
            if (!perform) return null;
            DragAndDrop.SetGenericData(CarDragKey, null);
            // Mutate only after every layout group has finished; the caller records Undo.
            return () =>
            {
                if (FindCarColumn(source) < 0) return;
                if (target != null) SwapCars(source, target);
                else if (emptyColumn != null && carColumns.Contains(emptyColumn))
                {
                    carColumns[FindCarColumn(source)].cars.Remove(source);
                    emptyColumn.cars.Add(source);
                }
            };
        }

        private static void DrawCarOutline(Rect rect, Color color, float thickness = 3f)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private void FinishCarDragGUI()
        {
            Event e = Event.current;
            Rect viewport = GUILayoutUtility.GetLastRect();
            if (e.type == EventType.Repaint)
                carDragViewport = new Rect(GUIUtility.GUIToScreenPoint(viewport.position), viewport.size);
            if (e.type == EventType.DragUpdated && DraggedCar != null && IsCarPointerInViewport())
            {
                Vector2 pointer = GUIUtility.GUIToScreenPoint(e.mousePosition);
                if (pointer.y < carDragViewport.yMin + 24f) carScroll.y = Mathf.Max(0f, carScroll.y - 12f);
                else if (pointer.y > carDragViewport.yMax - 24f) carScroll.y += 12f;
                if (pointer.x < carDragViewport.xMin + 24f) carScroll.x = Mathf.Max(0f, carScroll.x - 12f);
                else if (pointer.x > carDragViewport.xMax - 24f) carScroll.x += 12f;
                DragAndDrop.visualMode = DragAndDropVisualMode.Move;
                Repaint();
            }
            if (e.type == EventType.DragExited || (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape))
                CancelCarDrag();
        }

        private void CancelCarDrag()
        {
            if (carDragControl != 0 && GUIUtility.hotControl == carDragControl) GUIUtility.hotControl = 0;
            carDragControl = 0;
            pressedCar = null;
            var payload = DragAndDrop.GetGenericData(CarDragKey) as CarDragPayload;
            if (payload != null && payload.Owner == this) DragAndDrop.SetGenericData(CarDragKey, null);
        }
    }
}
