using BusPuzzle3D;
using UnityEngine;
using UnityEngine.UI;

public class CvSetting : UICanvas
{
    [SerializeField] private GameObject MusicOFF;
    [SerializeField] private GameObject SoundOFF;
    [SerializeField] private GameObject ShakeOFF;

    [SerializeField] GameObject[] buttons;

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
        UpdateMusicVisual(AudioManager.Instance.IsMusicEnabled);
        UpdateSoundVisual(AudioManager.Instance.IsSoundEnabled);
        UpdateShakeVisual(AudioManager.Instance.IsShakeEnabled);
    }

    public void ReturnButton()
    {
        AudioManager.Instance.PlayButtonClick();
        Close(0);
    }

    public void OnMusicToggleChanged()
    {
        AudioManager.Instance.PlayButtonClick();
        AudioManager.Instance.ToggleMusic();
        UpdateMusicVisual(AudioManager.Instance.IsMusicEnabled);
    }

    public void OnSFXToggleChanged()
    {
        AudioManager.Instance.PlayButtonClick();
        AudioManager.Instance.ToggleSound();
        UpdateSoundVisual(AudioManager.Instance.IsSoundEnabled);
    }
    public void OnShakeToggleChanged()
    {
        AudioManager.Instance.PlayButtonClick();
        AudioManager.Instance.ToggleShake();   
        UpdateShakeVisual(AudioManager.Instance.IsShakeEnabled);
    }
    private void UpdateMusicVisual(bool isOn)
    {
        if (MusicOFF != null)
        {
            MusicOFF.SetActive(!isOn);
        }
    }

    private void UpdateSoundVisual(bool isOn)
    {
        if (SoundOFF != null)
        {
            SoundOFF.SetActive(!isOn);
        }
    }
    private void UpdateShakeVisual(bool isOn)
    {
        if (ShakeOFF != null)
        {
            ShakeOFF.SetActive(!isOn);
        }
    }


    public void OnRestart()
    {
        AudioManager.Instance.PlayButtonClick();
        GameManager.Instance.RestartGame();
        Close(0);
    }

    public void OnQuit()
    {
        AudioManager.Instance.PlayButtonClick();
        Close(0);
        Application.Quit();
    }

    public void OnClose()
    {
        AudioManager.Instance.PlayButtonClick();
        Close(0);
    }
}