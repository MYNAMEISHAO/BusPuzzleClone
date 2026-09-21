using UnityEngine;

namespace BusPuzzle3D
{
    public class CvVictory : UICanvas
    {

        public void NextLevelButton()
        {
            GameManager.Instance.NextLevel();
        }

        // Retains existing Inspector bindings using the old method name.
        public void ClaimButton() => NextLevelButton();
    }
}
