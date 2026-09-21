using BusPuzzle3D;
using System.Collections;
using TMPro;
using UnityEngine;
namespace BusPuzzle3D
{
    public class CvVictory : UICanvas
    {
        [SerializeField] private TextMeshProUGUI scoreText;
        public void ClaimButton()
        {
            //UIManager.Instance.OpenUI<CvFade>();
            StartCoroutine(WaitForFade(1f));

        }
        IEnumerator WaitForFade(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            GameManager.Instance.NextLevel();
            Close(0);

        }
    }
}