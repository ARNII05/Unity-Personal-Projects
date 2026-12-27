using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InitialUserName : MonoBehaviour
{
    [SerializeField] private GameObject namePanel;
    [SerializeField] private TMP_InputField inputField; 
    [SerializeField] private Button confirmButton;
    [SerializeField] private TMP_Text playerNameText;

    private const int MinNameLength = 3;
    private const string PlayerNameKey = "PlayerName";

    private void Awake()
    {
        bool needsName = !PlayerPrefs.HasKey(PlayerNameKey);

        namePanel.SetActive(needsName);

        if (needsName)
        {
            inputField.text = "";
            confirmButton.interactable = false;
        }
    }

    public void OnNameChanged()
    {
        string newName = inputField.text.Trim();

        confirmButton.interactable = NameIsValid(newName);
    }

    public void SubmitName()
    {
        string newName = inputField.text.Trim();

        if (!NameIsValid(newName))
            return;

        PlayerPrefs.SetString(PlayerNameKey, newName);
        PlayerPrefs.Save();

        playerNameText.text = newName;

        namePanel.SetActive(false);
    }

    private bool NameIsValid(string newName)
    {
        return !string.IsNullOrWhiteSpace(newName) &&
            newName.Length >= MinNameLength &&
            !newName.Any(char.IsControl);
    }
}
