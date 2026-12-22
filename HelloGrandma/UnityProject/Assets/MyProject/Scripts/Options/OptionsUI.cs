
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class OptionsUI : MonoBehaviour
{
    [SerializeField]
    private UserName userName;

    private GameObject optionsUI;
    private GameObject menuPanel;

    private Transform infoSelected;
    private Transform buttonsContainer;
    private Transform infoSelectedContainer;

    private bool isOpen;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        optionsUI = transform.GetChild(0).gameObject;

        menuPanel = optionsUI.transform.Find("Menu").gameObject;

        infoSelected = optionsUI.transform.Find("InfoSelected/Background");

        buttonsContainer = menuPanel.transform.Find("Background/VerticalLayoutGroup");

        infoSelectedContainer = infoSelected.Find("Audio/VerticalLayoutGroup");

        foreach (OptionsCategory category in Enum.GetValues(typeof(OptionsCategory)))
        {
            Transform buttonObject = buttonsContainer.Find(category + "Obj");

            Button button = buttonObject.GetComponentInChildren<Button>();

            button.onClick.AddListener(() => 
            {
                SelectCategory(category);
                UpdateButtonColor(category);
            });
        }

        foreach (Transform audioOption in infoSelectedContainer)
        {
            Slider slider = audioOption.GetComponentInChildren<Slider>();

            TMP_Text volumeText = audioOption.Find("VolumeText").GetComponent<TMP_Text>();

            string channelName = audioOption.name.Replace("Volume", "");

            AudioChannel channel = (AudioChannel)Enum.Parse(
                typeof(AudioChannel), channelName, true);

            slider.onValueChanged.AddListener(volume =>
            {
                AudioManager.Instance.SetVolume(channel, volume);
                UpdateVolumeText(volumeText, volume);
            });
        }

        optionsUI.SetActive(false);
    }


    private void Start()
    {
        foreach (Transform audioOption in infoSelectedContainer)
        {
            Slider slider = audioOption.GetComponentInChildren<Slider>();

            TMP_Text volumeText = audioOption.Find("VolumeText").GetComponent<TMP_Text>();

            string channelName = audioOption.name.Replace("Volume", "");

            AudioChannel channel = (AudioChannel)Enum.Parse(
                typeof(AudioChannel), channelName, true);

            float volume = AudioManager.Instance.GetVolume(channel);

            slider.SetValueWithoutNotify(volume);

            UpdateVolumeText(volumeText, volume);
        }
    }

    public void OpenOptions()
    {
        isOpen = true;
        optionsUI.SetActive(true);

        SelectCategory(OptionsCategory.Audio);
        UpdateButtonColor(OptionsCategory.Audio);
    }

    public void CloseOptions()
    {
        isOpen = false;
        optionsUI.SetActive(false);
    }

    private void SelectCategory(OptionsCategory category)
    {
        foreach (Transform panel in infoSelected)
            panel.gameObject.SetActive(panel.name == category.ToString());

        foreach (Transform buttonObject in buttonsContainer)
        {
            Transform selectedLines = buttonObject.GetComponentInChildren<Button>()
                .transform.Find("SelectedLines");

            selectedLines.gameObject.SetActive(buttonObject.name == category + "Obj");
        }

        if (userName != null && category == OptionsCategory.Player)
            userName.SetPlayerName();
    }

    private void UpdateButtonColor(OptionsCategory category)
    {
        foreach (Transform buttonObject in buttonsContainer)
        {
            Image buttonImage = buttonObject.GetComponentInChildren<Button>()
                .GetComponent<Image>();

            buttonImage.color = buttonObject.name == category + "Obj"
                ? new Color(0.47f, 0.78f, 0.32f)
                : new Color(0.66f, 0.85f, 0.54f);
        }
    }

    private void UpdateVolumeText(TMP_Text text, float volume)
    {
        text.SetText("{0}%", Mathf.RoundToInt(volume));
    }
}

public enum OptionsCategory
{
    Audio,
    Controls,
    Player,
    Video,
    Performance
}
