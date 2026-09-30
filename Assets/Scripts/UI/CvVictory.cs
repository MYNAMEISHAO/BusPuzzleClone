using UnityEngine;

namespace BusPuzzle3D
{
    public class CvVictory : UICanvas
    {
        public override void Open()
        {
            base.Open();
            AudioManager.Instance.PlayComplete();
        }

        public void NextLevelButton()
        {
            AudioManager.Instance.PlayButtonClick();
            GameManager.Instance.NextLevel();
        }

        // Retains existing Inspector bindings using the old method name.
        public void ClaimButton() => NextLevelButton();
    }
}
