using TMPro;
using UnityEngine;

namespace BusPuzzle3D
{
    public class CarNumber : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI textMesh;
        [SerializeField] private Transform followPoint;
        private Camera mainCam;
        private bool textCached;
        private void Awake()
        {
            mainCam = Camera.main;
            CacheText();
        }
        private void CacheText()
        {
            if (textMesh == null)
            {
                var texts = ComponentCache.Collect<TextMeshProUGUI>(transform);
                if (texts.Length > 0) textMesh = texts[0];
            }
        }
        public void UpdateNumber(int num)
        {
            CacheText();
            if (textMesh != null)
            {
                textMesh.text = num.ToString();
            }
        }
        private void LateUpdate()
        {
            if (mainCam != null)
            {
                transform.rotation = mainCam.transform.rotation;
                if (followPoint != null) transform.position = followPoint.position;
            }
        }
    }
}

