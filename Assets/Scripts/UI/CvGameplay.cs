using UnityEngine;
using UnityEngine.UI;
using BusPuzzle3D;
using TMPro; // Gọi namespace này để có thể tìm thấy GameManager

public class CvGameplay : UICanvas
{
    [SerializeField] private GameObject speedOn;
    [SerializeField] private GameObject speedOff;

    [Header("Gameplay Elements")]
    [SerializeField] private TextMeshProUGUI txtMessage;
    [SerializeField] private Button btnSetting;

    public override void Open()
    {
        base.Open();
        UpdateSpeedVisual();
        int level = GameManager.Instance.currentLevelData.level;
        ShowLevel(level);
    }

    public void OnSpeedButton()
    {
        AudioManager.Instance.PlayButtonClick();
        GameSpeed.Toggle();
        UpdateSpeedVisual();
    }

    private bool displayedDoubleSpeed;

    private void LateUpdate()
    {
        if (displayedDoubleSpeed != GameSpeed.IsDoubleSpeed)
            UpdateSpeedVisual();
    }

    private void UpdateSpeedVisual()
    {
        displayedDoubleSpeed = GameSpeed.IsDoubleSpeed;
        if (speedOn != null) speedOn.SetActive(GameSpeed.IsDoubleSpeed);
        if (speedOff != null) speedOff.SetActive(!GameSpeed.IsDoubleSpeed);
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
        AudioManager.Instance.PlayButtonClick();
        UIManager.Instance.OpenUI<CvSetting>().SetState(this);
   }
}

