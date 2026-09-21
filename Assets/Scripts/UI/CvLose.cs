using BusPuzzle3D;
using UnityEngine;

public class CvLose : UICanvas
{
    public void RetryButton()
    {
        GameManager.Instance.RestartGame();
    }
}
