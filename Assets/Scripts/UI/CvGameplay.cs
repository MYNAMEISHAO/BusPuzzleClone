using UnityEngine;
using UnityEngine.UI;
using BusPuzzle3D;
using TMPro; // Gọi namespace này để có thể tìm thấy GameManager

public class CvGameplay : UICanvas
{
    [Header("Gameplay Elements")]
    [SerializeField] private TextMeshProUGUI txtMessage;
    [SerializeField] private Button btnSetting;

    public override void Open()
    {
        base.Open();
        int level = GameManager.Instance.currentLevelData.level;
        ShowLevel(level);
    }

    

    public void ShowLevel(int level)
    {
        if (txtMessage != null)
        {
            txtMessage.text = "LEVEL " + level.ToString();
        }
    }
   public void OnSettingButton()
   {
        UIManager.Instance.OpenUI<CvSetting>().SetState(this);
   }
}

