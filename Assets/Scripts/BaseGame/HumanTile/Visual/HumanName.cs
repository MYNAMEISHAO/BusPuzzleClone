using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanName : MonoBehaviour
    {
        private GameObject label;
        private Transform namePoint;
        private Camera view;

        public void Initialize(Transform point)
        {
            namePoint = point;
            view = Camera.main;
            label = gameObject;
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            label.SetActive(false);
        }

        public void SetRunning(bool running)
        {
            if (label != null) label.SetActive(running);
        }

        private void LateUpdate()
        {
            if (label == null || !label.activeSelf || namePoint == null) return;
            label.transform.position = namePoint.position;
            if (view != null) label.transform.rotation = view.transform.rotation;
        }

        private void OnDisable()
        {
            SetRunning(false);
        }
    }
}
