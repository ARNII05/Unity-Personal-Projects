
using TMPro;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private TMP_Text masterVolumeText;
    [SerializeField] private TMP_Text sfxVolumeText;

    private AudioSource sfxAudioSource;

    private const string MASTER_VOLUME = "MasterVolume";
    private const string SFX_VOLUME = "SFXVolume";

    private const string MASTER_PREF = "MasterVolume";
    private const string SFX_PREF = "SFXVolume";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(gameObject);

        sfxAudioSource = GameObject.Find("SFXSounds")
            .GetComponent<AudioSource>();

        LoadAudioSettings();
    }

    public void PlaySFXSound(AudioClip audioClip, float volume = 0.1f)
    {
        if (!audioClip)
        {
            Debug.LogError("AudioClip in AudioManager is NULL");
            return;
        }

        sfxAudioSource.volume = volume;
        sfxAudioSource.PlayOneShot(audioClip);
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
        masterVolumeText.text = $"{Mathf.RoundToInt(volume)}%";
    }

    public void UpdateSFXVolumeText(float volume)
    {
        sfxVolumeText.text = $"{Mathf.RoundToInt(volume)}%";
    }

    private float ConvertToDecibels(float volume)
    {
        if (volume <= 0f)
            return -80f;

        return Mathf.Log10(volume / 100f) * 20f;
    }

    private void LoadAudioSettings()
    {
        float masterVolume = PlayerPrefs.GetFloat(MASTER_PREF, 100f);
        float sfxVolume = PlayerPrefs.GetFloat(SFX_PREF, 100f);

        audioMixer.SetFloat(MASTER_VOLUME, ConvertToDecibels(masterVolume));
        audioMixer.SetFloat(SFX_VOLUME, ConvertToDecibels(sfxVolume));
    }
}
