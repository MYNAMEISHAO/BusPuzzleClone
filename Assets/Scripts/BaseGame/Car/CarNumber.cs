using TMPro;
using UnityEngine;

namespace BusPuzzle3D
{
    public class CarNumber : MonoBehaviour
    {
        [SerializeField] private TextMeshPro textMesh;
        [SerializeField, Range(0f, 1f)] private float backRowAlpha = .65f;
        private bool hidden;
        private int value;

        public void SetVisible(bool visible)
        {
            CacheText();
            if (textMesh != null) textMesh.enabled = visible;
        }

        public void SetFirstRow(bool first)
        {
            CacheText();
            if (textMesh != null) textMesh.alpha = first ? 1f : backRowAlpha;
        }

        public void SetHidden(bool hide)
        {
            hidden = hide;
            UpdateNumber(value);
        }

        private void Awake()
        {
            CacheText();
        }

        private void CacheText()
        {
            if (textMesh == null) textMesh = GetComponentInChildren<TextMeshPro>(true);
            if (textMesh != null) textMesh.raycastTarget = false;
        }

        public void UpdateNumber(int num)
        {
            value = num;
            CacheText();
            if (textMesh != null) textMesh.text = hidden ? "?" : num > 0 ? num.ToString() : string.Empty;
        }
    }
}
