
using TMPro;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private TMP_Text masterVolumeText;
    [SerializeField] private TMP_Text sfxVolumeText;

    private AudioSource sfxAudioSource, ambienceAudioSource;

    private const string MASTER_VOLUME = "MasterVolume";
    private const string SFX_VOLUME = "SFXVolume";

    private const string MASTER_PREF = "MasterVolume";
    private const string SFX_PREF = "SFXVolume";

    private const float DEFAULT_MASTER_VOLUME = 100f;
    private const float DEFAULT_SFX_VOLUME = 60f;
    private const float DEFAULT_AMBIENCE_VOLUME = 35f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(gameObject);

        ambienceAudioSource = transform.Find("AmbienceAudioSource")
            .GetComponent<AudioSource>();

        sfxAudioSource = transform.Find("SFXAudioSource")
            .GetComponent<AudioSource>();
    }

    private void Start()
    {
        LoadAudioSettings();
    }

    public void PlaySFXSound(AudioClip audioClip, float volume = 0.3f)
    {
        if (!audioClip)
        {
            Debug.LogWarning("SFX sound is NULL");
            return;
        }

        sfxAudioSource.volume = volume;
        sfxAudioSource.PlayOneShot(audioClip);
    }

    public void PlayMusic(AudioClip audioClip)
    {
        if (!audioClip)
        {
            Debug.LogWarning("Music sound is NULL");
            return;
        }

        ambienceAudioSource.clip = audioClip;
        ambienceAudioSource.Play();
    }

    public void StopMusic()
    {
        ambienceAudioSource.Stop();
    }

    public void SetMasterVolume(float volume)
    {
        volume = Mathf.Clamp(volume, 0f, 100f);

        audioMixer.SetFloat(MASTER_VOLUME, ConvertToDecibels(volume));

        PlayerPrefs.SetFloat(MASTER_PREF, volume);
    }

    public void SetSFXVolume(float volume)
    {
        volume = Mathf.Clamp(volume, 0f, 100f);

        audioMixer.SetFloat(SFX_VOLUME, ConvertToDecibels(volume));

        PlayerPrefs.SetFloat(SFX_PREF, volume);
    }

    public void UpdateMasterVolumeText(float volume)
    {
        masterVolumeText.SetText("{0}%", Mathf.RoundToInt(volume));
    }

    public void UpdateSFXVolumeText(float volume)
    {
        sfxVolumeText.SetText("{0}%", Mathf.RoundToInt(volume));
    }

    public void SetVolume(AudioChannel channel, float volume)
    {
        volume = Mathf.Clamp(volume, 0f, 100f);

        string mixerParameter = channel + "Volume";
        string playerPrefsKey = channel + "Volume";

        audioMixer.SetFloat(mixerParameter, ConvertToDecibels(volume));

        PlayerPrefs.SetFloat(playerPrefsKey, volume);
    }

    public float GetVolume(AudioChannel channel)
    {
        string playerPrefsKey = channel + "Volume";

        return PlayerPrefs.GetFloat(playerPrefsKey, GetDefaultVolume(channel));
    }

    private float GetDefaultVolume(AudioChannel channel)
    {
        return channel switch
        {
            AudioChannel.Master => DEFAULT_MASTER_VOLUME,
            AudioChannel.SFX => DEFAULT_SFX_VOLUME,
            AudioChannel.Ambience => DEFAULT_AMBIENCE_VOLUME,
            _ => 100f,
        };
    }

    private float ConvertToDecibels(float volume)
    {
        if (volume <= 0f)
            return -80f;

        return Mathf.Log10(volume / 100f) * 20f;
    }

    private void LoadAudioSettings()
    {
        foreach (AudioChannel channel in System.Enum.GetValues(typeof(AudioChannel)))
        {
            string mixerParameter = channel + "Volume";

            audioMixer.SetFloat(
                mixerParameter,
                ConvertToDecibels(GetVolume(channel))
            );
        }
    }

    public float GetMasterVolume()
    {
        return PlayerPrefs.GetFloat(MASTER_PREF, 100f);
    }

    public float GetSFXVolume()
    {
        return PlayerPrefs.GetFloat(SFX_PREF, 100f);
    }
}

public enum AudioChannel
{
    Master,
    SFX,
    Ambience
}