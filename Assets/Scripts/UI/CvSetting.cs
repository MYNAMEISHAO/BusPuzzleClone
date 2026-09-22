using BusPuzzle3D;
using UnityEngine;
using UnityEngine.UI;

public class CvSetting : UICanvas
{
    [SerializeField] private Image MusicOFF;
    [SerializeField] private Image SoundOFF;

    [SerializeField] GameObject[] buttons;
    private bool isSoundOn;
    private bool isMusicOn;

    public void SetState(UICanvas canvas)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].SetActive(false);
        }
        if (canvas is CvMain)
        {
            buttons[1].SetActive(true);
        }
        else if (canvas is CvGameplay)
        {
            buttons[0].SetActive(true);
            buttons[1].SetActive(true);
        }
    }

    public override void Open()
    {
        base.Open();
        //isMusicOn = DataManager.Instance.GetMusic();
        //isSoundOn = DataManager.Instance.GetSound();

        //UpdateMusicVisual(isMusicOn);
        //UpdateSoundVisual(isSoundOn);
        //AudioManager.Instance.ToggleBGM(isMusicOn);
        //AudioManager.Instance.ToggleSFX(isSoundOn);
    }
    public void ReturnButton()
    {
        //AudioManager.Instance.PlaySFX(CacheString.SFX_CLICK);
        Close(0);
    }
    public void OnMusicToggleChanged()
    {
        isMusicOn = !isMusicOn;

        //AudioManager.Instance.ToggleBGM(isMusicOn);
        //UpdateMusicVisual(isMusicOn);

        //DataManager.Instance.SetMusic(isMusicOn);
        //AudioManager.Instance.PlaySFX(CacheString.SFX_CLICK);
    }

    public void OnSFXToggleChanged()
    {
        isSoundOn = !isSoundOn;
        //AudioManager.Instance.ToggleSFX(isSoundOn);
        //UpdateSoundVisual(isSoundOn);
        //DataManager.Instance.SetSound(isSoundOn);
        //AudioManager.Instance.PlaySFX(CacheString.SFX_CLICK);
    }

    private void UpdateMusicVisual(bool isOn)
    {
        if (MusicOFF != null)
        {
            MusicOFF.enabled = !isOn;
        }
    }
    private void UpdateSoundVisual(bool isOn)
    {
        if (SoundOFF != null)
        {
            SoundOFF.enabled = !isOn;
        }
    }
    public void OnRestart()
    {
        //AudioManager.Instance.PlaySFX(CacheString.SFX_CLICK);
        GameManager.Instance.RestartGame();
        Close(0);
    }
    public void OnQuit()
    {
        //AudioManager.Instance.PlaySFX(CacheString.SFX_CLICK);
        Close(0);
        Application.Quit();

    }
}