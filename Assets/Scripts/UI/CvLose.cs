using BusPuzzle3D;
using UnityEngine;

public class CvLose : UICanvas
{
    public void RetryButton()
    {
        AudioManager.Instance.PlayButtonClick();
        GameManager.Instance.RestartGame();
    }
}
