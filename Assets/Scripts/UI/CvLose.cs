using BusPuzzle3D;
using UnityEngine;

public class CvLose : UICanvas
{
    public override void Open()
    {
        base.Open();
        AudioManager.Instance.PlayLose();
    }

    public void RetryButton()
    {
        AudioManager.Instance.PlayButtonClick();
        GameManager.Instance.RestartGame();
    }
}
