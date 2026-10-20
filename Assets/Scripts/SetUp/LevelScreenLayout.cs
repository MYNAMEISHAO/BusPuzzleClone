using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    // Apply before spawning. Moving a live navigation world would invalidate search/motion snapshots.
    [DisallowMultipleComponent]
    public sealed class LevelScreenLayout : MonoBehaviour
    {
        [SerializeField] private bool responsiveLayout = true;
        [Tooltip("0 = bottom, 0.5 = center, 1 = top. The authored vertical offset at 1080x1920 scales with the visible screen height.")]
        [SerializeField, Range(0f, 1f)] private float humanAnchor = 1f;
        [SerializeField, Range(0f, 1f)] private float slotAnchor = 0f;
        [SerializeField, Range(0f, 1f)] private float carAnchor = 0f;
        private struct Placement
        {
            internal Transform Target;
            internal Vector3 LocalPosition;
            internal Vector3 RestoredWorldPosition;
            internal float Anchor;
        }
        private readonly List<Placement> placements = new List<Placement>(8);
        private bool captured;

        public void Apply(Level level, Camera view)
        {
            if (level == null || view == null || !view.orthographic) return;
            if (!view.TryGetComponent<CameraAutoFit>(out var fitter)) return;
            fitter.FitCamera();
            if (fitter.ReferenceHalfHeight <= 0f) return;
            if (!captured)
            {
                Capture(level.Humans.transform, humanAnchor);
                Transform map = level.Humans.MapBase;
                if (map != null && !map.IsChildOf(level.Humans.transform)) Capture(map, humanAnchor);
                Capture(level.WaitSlots.transform, slotAnchor);
                Capture(level.CarLines.transform, carAnchor);
                var walls = level.Humans.ParkingWalls;
                if (walls != null)
                    foreach (var wall in walls)
                        if (wall != null && !wall.transform.IsChildOf(level.WaitSlots.transform)) Capture(wall.transform, slotAnchor);
                captured = true;
            }
            // Restore authored positions first, so restarting never accumulates an offset.
            foreach (var placement in placements)
                if (placement.Target != null) placement.Target.localPosition = placement.LocalPosition;
            if (!responsiveLayout) return;
            float referenceHeight = 2f * fitter.ReferenceHalfHeight;
            float currentHeight = 2f * view.orthographicSize;
            float heightRatio = currentHeight / referenceHeight;
            Vector3 screenUpOnGround = Vector3.ProjectOnPlane(view.transform.up, Vector3.up);
            float projection = Vector3.Dot(screenUpOnGround, view.transform.up);
            if (projection < .0001f) return;
            screenUpOnGround /= projection;
            // Snapshot before moving any parent, so nested targets do not inherit the offset twice.
            for (int i = 0; i < placements.Count; i++)
            {
                var placement = placements[i];
                if (placement.Target == null) continue;
                placement.RestoredWorldPosition = placement.Target.position;
                placements[i] = placement;
            }
            foreach (var placement in placements)
            {
                if (placement.Target == null) continue;
                float referenceY = Vector3.Dot(placement.RestoredWorldPosition - view.transform.position, view.transform.up);
                float referenceAnchorY = referenceHeight * (placement.Anchor - .5f);
                float authoredOffset = referenceY - referenceAnchorY;
                float targetY = currentHeight * (placement.Anchor - .5f) + authoredOffset * heightRatio;
                placement.Target.position = placement.RestoredWorldPosition + screenUpOnGround * (targetY - referenceY);
            }
        }

        private void Capture(Transform target, float anchor)
        {
            if (target == null) return;
            foreach (var placement in placements) if (placement.Target == target) return;
            placements.Add(new Placement { Target = target, LocalPosition = target.localPosition, Anchor = anchor });
        }
    }
}
