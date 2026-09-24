using TMPro;
using UnityEngine;

namespace BusPuzzle3D
{
    public class CvMain : UICanvas
    {
        [SerializeField] private TextMeshProUGUI levelText;

        public void ShowLevel(LevelData data)
        {
            if (levelText != null)
                levelText.text = "LEVEL " + (data != null ? data.level.ToString() : "-");
        }

        public void PlayButton()
        {
            AudioManager.Instance.PlayButtonClick();
            GameManager.Instance.PlayGame();
        }
        public void SettingButton()
        {
            AudioManager.Instance.PlayButtonClick();
            UIManager.Instance.OpenUI<CvSetting>().SetState(this);
        }
    }
}
