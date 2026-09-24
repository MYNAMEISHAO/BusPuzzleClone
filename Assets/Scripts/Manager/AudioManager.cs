using UnityEngine;

public class AudioManager : Singleton<AudioManager>
{
    private const string MusicKey = "BusPuzzleClone.Audio.MusicEnabled";
    private const string SoundKey = "BusPuzzleClone.Audio.SoundEnabled";
    private const string ShakeKey = "BusPuzzleClone.Audio.ShakeEnabled";

    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource soundSource;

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
