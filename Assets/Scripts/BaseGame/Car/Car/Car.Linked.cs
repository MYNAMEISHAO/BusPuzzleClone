using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Car
    {
        [SerializeField, Tooltip("Điểm xuất phát dây nối ở giữa nóc xe.")]
        private Transform linkAnchor;
        public Transform LinkAnchor => linkAnchor;
        internal Vector3 LinkAnchorPosition => linkAnchor != null ? linkAnchor.position : transform.position;
        public int LinkId { get; private set; }
        public LinkedCar Connection { get; internal set; }
        public Car LinkedCar => Connection != null && !Connection.IsBroken ? Connection.Other(this) : null;

        internal Color LinkDisplayColor => colorHidden ? hiddenPaintColor : GlobalColorConfig.Instance.Get(color).displayColor;

        private void EnsureLinkAnchor()
        {
            if (linkAnchor != null) return;
            linkAnchor = transform.Find("LinkAnchor");
            if (linkAnchor != null) return;
            linkAnchor = new GameObject("LinkAnchor").transform;
            linkAnchor.SetParent(transform, false);
            if (QueueBody != null)
                linkAnchor.position = QueueBody.transform.TransformPoint(
                    QueueBody.center + Vector3.up * (QueueBody.size.y * .5f + .05f));
        }

        internal float LinkBreakTime(WaitSlot destination, float requested)
        {
            // The parking state starts at 20, then approaches parkingSpeed.
            // Straight-line distance / maximum speed is a lower bound on travel time.
            float distance = Vector3.Distance(transform.position, destination.transform.position);
            float maximumSpeed = movement != null ? Mathf.Max(20f, movement.parkingSpeed) : 20f;
            return Mathf.Min(Mathf.Max(.01f, requested), distance / maximumSpeed * .6f);
        }

        internal void UpdateLinkTravel(float progress)
        {
            if (Connection != null && Connection.IsBroken && progress >= .65f)
                Connection.Release();
        }

        private void ClearCarLink()
        {
            if (Connection != null) Connection.Release();
            Connection = null;
            LinkId = 0;
        }

        internal static bool IsSelectableFront(Car car)
        {
            return car != null && car.isActiveAndEnabled && car.Line != null
                && car.isFirstRow && car.Line.Cars.Count > 0 && car.Line.Cars[0] == car
                && (car.Visual == null || car.Visual.CanAcceptClick());
        }
    }
}
