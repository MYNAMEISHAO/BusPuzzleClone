using UnityEngine;
namespace BusPuzzle3D
{
    public sealed class Lock : MonoBehaviour
    {
        [SerializeField] private Transform padlock;
        [SerializeField] private Transform shackle;
        [SerializeField] private Transform chain;
        [SerializeField] private float roofOffset = .1f;
        [SerializeField, Min(.01f)] private float sizeMultiplier = .6f;
        private Vector3 shacklePosition, chainScale, prefabScale;
        private Quaternion shackleRotation, padlockRotation;
        private bool initialized;
        public Vector3 Position => padlock != null ? padlock.position : transform.position;

        private void CachePose()
        {
            if (initialized) return;
            initialized = true;
            prefabScale = transform.localScale;
            shacklePosition = shackle.localPosition;
            shackleRotation = shackle.localRotation;
            padlockRotation = padlock.localRotation;
            chainScale = chain.localScale;
        }

        public void Initialize(Car car)
        {
            CachePose();
            Vector3 size = car.QueueBody != null ? car.QueueBody.size : new Vector3(1.5f, 1f, 2.5f);
            transform.localPosition = car.transform.InverseTransformPoint(car.LinkAnchorPosition) + Vector3.up * roofOffset;
            transform.localScale = prefabScale * (Mathf.Min(size.x, size.z) * sizeMultiplier);
            SetProgress(0f);
        }

        public void SetProgress(float progress)
        {
            CachePose();
            float t = Mathf.Clamp01(progress);
            shackle.localPosition = shacklePosition + Vector3.up * (.3f * Mathf.Clamp01(t * 2f));
            shackle.localRotation = shackleRotation * Quaternion.Euler(0f, -65f * t, 0f);
            chain.localScale = chainScale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 1f, t)));
            padlock.localRotation = padlockRotation * Quaternion.Euler(0f, 0f, -20f * t);
        }
    }
}
