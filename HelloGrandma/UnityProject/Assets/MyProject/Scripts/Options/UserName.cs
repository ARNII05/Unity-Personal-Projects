using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class UserName : MonoBehaviour
{
    [SerializeField]
    private TMP_Text errorText, currentNameText;

    [SerializeField]
    private TMP_InputField inputField;

    [SerializeField]
    private Button applyButton;

    bool isSettingsLocked;

    string playerName;

    private const int MinNameLength = 3;

    private void Awake()
    {
        errorText.gameObject.SetActive(false);

        SetPlayerName();

        SetSettingsLocked(SceneManager.GetActiveScene().name != "MainMenu");
    }

    public void SetPlayerName()
    {
        string savedName = PlayerPrefs.GetString("PlayerName", "");

        UpdatePlayerName(savedName);

        inputField.text = playerName;
    }

    private void UpdatePlayerName(string newName)
    {
        playerName = newName;

        if (currentNameText != null)
            currentNameText.text = playerName;
    }

    private void SetSettingsLocked(bool locked)
    {
        isSettingsLocked = locked;

        errorText.gameObject.SetActive(locked);
        inputField.interactable = !locked;

        OnNameChanged();
    }

    public void OnNameChanged()
    {
        string newName = inputField.text.Trim();

        applyButton.interactable = NameIsValid(newName);
    }

    public void SubmitName()
    {
        string newName = inputField.text.Trim();

        if (!NameIsValid(newName))
            return;

        PlayerPrefs.SetString("PlayerName", newName);

        UpdatePlayerName(newName);

        // The saved name now matches the input, so there is no pending change.
        OnNameChanged();
    }

    private bool NameIsValid(string newName)
    {
        return !string.IsNullOrWhiteSpace(newName) &&
            newName.Length >= MinNameLength &&
            !newName.Any(char.IsControl) &&
            newName != playerName &&
            !isSettingsLocked;
    }
}
