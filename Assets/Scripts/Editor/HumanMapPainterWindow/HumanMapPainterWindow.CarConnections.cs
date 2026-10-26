using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        private struct CarConnectionAnchor
        {
            internal Rect Rect;
            internal CarData Car;
        }

        private readonly List<CarConnectionAnchor> carConnectionAnchors = new List<CarConnectionAnchor>();
        private readonly Dictionary<int, CarConnectionAnchor> firstConnectionAnchors = new Dictionary<int, CarConnectionAnchor>();
        private readonly Vector3[] connectionSegment = new Vector3[2];

        private void BeginCarConnections()
        {
            if (Event.current.type == EventType.Repaint) carConnectionAnchors.Clear();
        }

        private void RegisterCarConnection(CarData car, Rect rect)
        {
            if (Event.current.type != EventType.Repaint || car.linkId <= 0) return;
            carConnectionAnchors.Add(new CarConnectionAnchor { Car = car, Rect = rect });
        }

        private void DrawCarTrueColor(CarData car)
        {
            if (car.SpecialType == CarSpecialType.Normal) return;
            Rect rect = GUILayoutUtility.GetRect(165, 20);
            DrawSwatch(rect, car.color, $"Màu thật · ID {car.color}", false);
        }

        private Color ConnectionColor(CarData car)
        {
            Color color = Palette.TryGet(car.color, out var entry) ? entry.displayColor : Color.magenta;
            color.a = 1f;
            return color;
        }

        // Draw before EndScrollView: endpoints and lines share its coordinates and clipping.
        private void DrawCarConnections()
        {
            if (Event.current.type != EventType.Repaint) return;
            firstConnectionAnchors.Clear();
            Color previousColor = Handles.color;
            foreach (var anchor in carConnectionAnchors)
            {
                if (!firstConnectionAnchors.TryGetValue(anchor.Car.linkId, out var first))
                {
                    firstConnectionAnchors.Add(anchor.Car.linkId, anchor);
                    continue;
                }
                bool leftToRight = first.Rect.center.x <= anchor.Rect.center.x;
                Vector3 a = new Vector3(leftToRight ? first.Rect.xMax : first.Rect.xMin, first.Rect.center.y);
                Vector3 b = new Vector3(leftToRight ? anchor.Rect.xMin : anchor.Rect.xMax, anchor.Rect.center.y);
                Vector3 middle = (a + b) * .5f;
                DrawConnectionSegment(a, b, new Color(.08f, .08f, .08f, .9f), 6f);
                DrawConnectionSegment(a, middle, ConnectionColor(first.Car), 3f);
                DrawConnectionSegment(middle, b, ConnectionColor(anchor.Car), 3f);
                EditorGUI.DrawRect(new Rect(a.x - 3, a.y - 3, 6, 6), ConnectionColor(first.Car));
                EditorGUI.DrawRect(new Rect(b.x - 3, b.y - 3, 6, 6), ConnectionColor(anchor.Car));
                firstConnectionAnchors.Remove(anchor.Car.linkId);
            }
            Handles.color = previousColor;
        }

        private void DrawConnectionSegment(Vector3 from, Vector3 to, Color color, float width)
        {
            connectionSegment[0] = from;
            connectionSegment[1] = to;
            Handles.color = color;
            Handles.DrawAAPolyLine(width, connectionSegment);
        }
    }
}
