using UnityEngine;
using UnityEngine.Rendering;

namespace BusPuzzle3D
{
    // Two separate half-lines keep the color split sharp and exactly at the midpoint.
    public sealed class CarLink : MonoBehaviour
    {
        private const int PointCount = 2;
        private static Material ropeMaterial;
        private Car first, second;
        private LineRenderer firstHalf, secondHalf;
        private float width, elapsed, duration;
        private Vector3 snapPoint;
        private bool removed;
        public bool IsBroken { get; private set; }

        internal static CarLink Create(Car a, Car b, Transform parent, float width)
        {
            var go = new GameObject("Car link " + a.LinkId);
            go.transform.SetParent(parent, false);
            var link = go.AddComponent<CarLink>();
            link.first = a;
            link.second = b;
            link.width = width;
            link.firstHalf = link.CreateHalf("First half");
            link.secondHalf = link.CreateHalf("Second half");
            a.Connection = b.Connection = link;
            link.Draw();
            return link;
        }

        public Car Other(Car car) => car == first ? second : car == second ? first : null;

        private LineRenderer CreateHalf(string label)
        {
            if (ropeMaterial == null) ropeMaterial = Resources.Load<Material>("CarLinkMaterial");
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = ropeMaterial;
            line.useWorldSpace = true;
            line.positionCount = PointCount;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        internal void Break(float seconds)
        {
            if (IsBroken || removed) return;
            Vector3 a = first.LinkAnchorPosition;
            Vector3 b = second.LinkAnchorPosition;
            snapPoint = (a + b) * .5f;
            IsBroken = true; // Gameplay connection ends immediately, visuals continue briefly.
            elapsed = 0f;
            duration = Mathf.Max(.001f, seconds);
        }

        private void LateUpdate()
        {
            if (removed) return;
            if (first == null || second == null || !first.isActiveAndEnabled || !second.isActiveAndEnabled)
            {
                Remove();
                return;
            }
            if (IsBroken)
            {
                elapsed += GameSpeed.DeltaTime;
                if (elapsed >= duration) { Remove(); return; }
            }
            Draw();
        }

        private void Draw()
        {
            Vector3 a = first.LinkAnchorPosition;
            Vector3 b = second.LinkAnchorPosition;
            float progress = IsBroken ? Mathf.Clamp01(elapsed / duration) : 0f;
            float scale = (Mathf.Abs(first.transform.lossyScale.x) + Mathf.Abs(second.transform.lossyScale.x)) * .5f;
            float thickness = width * scale * (1f - progress);
            firstHalf.widthMultiplier = secondHalf.widthMultiplier = thickness;
            Color ca = first.LinkDisplayColor, cb = second.LinkDisplayColor;
            ca.a = cb.a = 1f - progress;
            firstHalf.startColor = firstHalf.endColor = ca;
            secondHalf.startColor = secondHalf.endColor = cb;
            if (!IsBroken)
            {
                Vector3 middle = (a + b) * .5f;
                firstHalf.SetPosition(0, a);
                firstHalf.SetPosition(1, middle);
                secondHalf.SetPosition(0, b);
                secondHalf.SetPosition(1, middle);
                return;
            }
            // A visible opening forms at the middle, then both loose ends recoil and fade.
            float recoil = 1f - Mathf.Pow(1f - progress, 2f);
            DrawBrokenHalf(firstHalf, a, recoil);
            DrawBrokenHalf(secondHalf, b, recoil);
        }

        private void DrawBrokenHalf(LineRenderer line, Vector3 anchor, float recoil)
        {
            // Keep each broken half straight while it retracts towards its own anchor.
            line.SetPosition(0, anchor);
            line.SetPosition(1, Vector3.Lerp(snapPoint, anchor, recoil));
        }

        internal void Remove()
        {
            if (removed) return;
            removed = true;
            Detach();
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void Detach()
        {
            if (first != null && first.Connection == this) first.Connection = null;
            if (second != null && second.Connection == this) second.Connection = null;
        }

        private void OnDestroy() => Detach();
    }
}
