using UnityEngine;

public class AudioManager : Singleton<AudioManager>
{
    private const string MusicKey = "BusPuzzleClone.Audio.MusicEnabled";
    private const string SoundKey = "BusPuzzleClone.Audio.SoundEnabled";
    private const string ShakeKey = "BusPuzzleClone.Audio.ShakeEnabled";

    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource soundSource;

    [Header("Music")]
    [SerializeField] private AudioClip musicMainClip;
    [SerializeField] private AudioClip musicGameClip;

    [Header("SFX")]
    [SerializeField] private AudioClip humanBoardSfx;
    [SerializeField] private AudioClip carDriveSfx;
    [SerializeField] private AudioClip carBrakeSfx;
    [SerializeField] private AudioClip carFullSfx;
    [SerializeField] private AudioClip completeSfx;
    [SerializeField] private AudioClip loseSfx;
    [SerializeField] private AudioClip buttonClickSfx;

    public AudioSource MusicSource => musicSource;
    public AudioSource SoundSource => soundSource;
    public bool IsMusicEnabled { get; private set; }
    public bool IsSoundEnabled { get; private set; }
    public bool IsShakeEnabled { get; private set; }

    private void Awake()
    {
        if (musicSource == null) musicSource = CreateSource("Music", true);
        if (soundSource == null || soundSource == musicSource) soundSource = CreateSource("Sound", false);
        IsMusicEnabled = PlayerPrefs.GetInt(MusicKey, 1) == 1;
        IsSoundEnabled = PlayerPrefs.GetInt(SoundKey, 1) == 1;
        IsShakeEnabled = PlayerPrefs.GetInt(ShakeKey, 1) == 1;
        musicSource.mute = !IsMusicEnabled;
        soundSource.mute = !IsSoundEnabled;
    }

    public void SetMusicEnabled(bool enabled)
    {
        IsMusicEnabled = enabled;
        musicSource.mute = !enabled;
        PlayerPrefs.SetInt(MusicKey, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void SetSoundEnabled(bool enabled)
    {
        IsSoundEnabled = enabled;
        soundSource.mute = !enabled;
        PlayerPrefs.SetInt(SoundKey, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void SetShakeEnabled(bool enabled)
    {
        IsShakeEnabled = enabled;
        PlayerPrefs.SetInt(ShakeKey, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void ToggleMusic()
    {
        SetMusicEnabled(!IsMusicEnabled);
    }

    public void ToggleSound()
    {
        SetSoundEnabled(!IsSoundEnabled);
    }

    public void ToggleShake()
    {
        SetShakeEnabled(!IsShakeEnabled);
    }

    public void PlayMainMusic()
    {
        PlayMusic(musicMainClip);
    }

    public void PlayGameplayMusic()
    {
        PlayMusic(musicGameClip);
    }

    private void PlayMusic(AudioClip clip)
    {
        if (musicSource == null) return;
        if (clip != null && musicSource.clip == clip && musicSource.isPlaying) return;
        musicSource.Stop();
        musicSource.clip = clip;
        musicSource.loop = true;
        if (clip != null) musicSource.Play();
    }

    public void PlayHumanBoard()
    {
        PlaySfx(humanBoardSfx);
    }

    public void PlayCarDrive()
    {
        PlaySfx(carDriveSfx);
    }

    public void PlayCarBrake()
    {
        PlaySfx(carBrakeSfx);
    }

    public void PlayCarFull()
    {
        PlaySfx(carFullSfx);
    }

    public void PlayComplete()
    {
        PlaySfx(completeSfx);
    }

    public void PlayLose()
    {
        PlaySfx(loseSfx);
    }

    public void PlayButtonClick()
    {
        PlaySfx(buttonClickSfx);
    }

    private void PlaySfx(AudioClip clip)
    {
        if (!IsSoundEnabled || clip == null || soundSource == null) return;
        soundSource.PlayOneShot(clip);
    }

    private AudioSource CreateSource(string sourceName, bool loop)
    {
        GameObject sourceObject = new GameObject(sourceName);
        sourceObject.transform.SetParent(transform, false);
        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        return source;
    }
}
