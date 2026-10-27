using UnityEngine;
using UnityEngine.Rendering;

namespace BusPuzzle3D
{
    // Two separate half-lines keep the color split sharp and exactly at the midpoint.
    public sealed class CarLink : MonoBehaviour
    {
        private const int PointCount = 2;
        private static Material ropeMaterial;
        private LinkedCar pair;
        private Car first => pair.FirstCar;
        private Car second => pair.SecondCar;
        private LineRenderer firstHalf, secondHalf;
        private float width, elapsed, duration;
        private Vector3 snapPoint;
        private bool removed;
        public bool IsBroken { get; private set; }

        internal static CarLink Create(LinkedCar pair, Transform parent, float width)
        {
            var go = new GameObject("Car link " + pair.Id);
            go.transform.SetParent(parent, false);
            var link = go.AddComponent<CarLink>();
            link.pair = pair;
            link.width = width;
            link.firstHalf = link.CreateHalf("First half");
            link.secondHalf = link.CreateHalf("Second half");
            pair.BreakStarted += link.Break;
            pair.Released += link.Remove;
            link.Draw();
            return link;
        }

        private LineRenderer CreateHalf(string label)
        {
            if (ropeMaterial == null) ropeMaterial = Resources.Load<Material>("CarLinkMaterial");
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = ropeMaterial;
            // Car numbers use Default/order 0; draw both rope halves before the text.
            line.sortingLayerID = 0;
            line.sortingOrder = -1;
            line.useWorldSpace = true;
            line.positionCount = PointCount;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void Break(float seconds)
        {
            if (IsBroken || removed) return;
            Vector3 a = first.LinkAnchorPosition;
            Vector3 b = second.LinkAnchorPosition;
            snapPoint = (a + b) * .5f;
            IsBroken = true; // The entity has already broken the gameplay connection.
            elapsed = 0f;
            duration = Mathf.Max(.001f, seconds);
        }

        private void LateUpdate()
        {
            if (removed) return;
            if (first == null || second == null || !first.isActiveAndEnabled || !second.isActiveAndEnabled)
            {
                pair.Release();
                return;
            }
            if (IsBroken)
            {
                elapsed += GameSpeed.DeltaTime;
                if (elapsed >= duration) { pair.Release(); return; }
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

        private void Remove()
        {
            if (removed) return;
            removed = true;
            Unsubscribe();
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void Unsubscribe()
        {
            if (pair == null) return;
            pair.BreakStarted -= Break;
            pair.Released -= Remove;
        }

        // Removing only the visual must never unlock a still-linked pair.
        private void OnDestroy() => Unsubscribe();
    }
}
