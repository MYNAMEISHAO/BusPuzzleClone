using BusPuzzle3D;
using System.Collections;
using UnityEngine;

public class CvFail : UICanvas
{
    [SerializeField] private Transform coinTransform;
    public void RetryButton()
    {
        //UIManager.Instance.OpenUI<CvFade>();
        StartCoroutine(WaitForFade(1f));
    }
    private IEnumerator WaitForFade(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        GameManager.Instance.RestartGame();
        Close(0);
    }
}