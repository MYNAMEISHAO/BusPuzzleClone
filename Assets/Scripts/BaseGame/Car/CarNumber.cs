using TMPro;
using UnityEngine;

namespace BusPuzzle3D
{
    public class CarNumber : MonoBehaviour
    {
        [SerializeField] private TextMeshPro textMesh;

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
            CacheText();
            if (textMesh != null) textMesh.text = num > 0 ? num.ToString() : string.Empty;
        }
    }
}
