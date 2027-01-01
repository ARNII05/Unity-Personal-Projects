using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CustomGame : MonoBehaviour
{
    private GameObject customGameUI;

    private Toggle randomToggle, wolfToggle, owlToggle;

    private TMP_InputField seedInputField;

    private TMP_Text errorText;

    private Coroutine errorCoroutine;

    public bool PanelIsActive => customGameUI.activeSelf;

    private void Awake()
    {
        customGameUI = transform.Find("CustomGameUI").gameObject;

        randomToggle = customGameUI.transform
            .Find("EnemySelection/RandomToggle")
            .GetComponent<Toggle>();
        wolfToggle = customGameUI.transform.Find("EnemySelection/WolfToggle").GetComponent<Toggle>();
        owlToggle = customGameUI.transform.Find("EnemySelection/OwlToggle").GetComponent<Toggle>();

        seedInputField = customGameUI.transform.Find("SeedInputField").GetComponent<TMP_InputField>();

        errorText = customGameUI.transform.Find("ErrorText").GetComponent<TMP_Text>();

        errorText.text = "";

        customGameUI.SetActive(false);
    }

    public void ResetConfiguration()
    {
        seedInputField.text = "";
        randomToggle.isOn = true;
    }

    public void LoadConfiguration()
    {
        var manager = PersistentNetworkManager.Instance;

        seedInputField.text = manager.SelectedSeed?.ToString() ?? "";

        randomToggle.isOn = manager.SelectedEnemy == EnemyType.None;
        wolfToggle.isOn = manager.SelectedEnemy == EnemyType.Wolf;
        owlToggle.isOn = manager.SelectedEnemy == EnemyType.Owl;
    }

    public void ShowPanel()
    {
        LoadConfiguration();

        customGameUI.SetActive(true);
    }

    public void OnApplyButtonClicked()
    {
        int? seed = null;

        string text = seedInputField.text.Trim();

        if (!string.IsNullOrEmpty(text))
        {
            if (!int.TryParse(text, out int parsedSeed))
            {
                InitErrorCoroutine(GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.UI.MenuSeedError));
                return;
            }

            seed = parsedSeed;
        }

        EnemyType enemy = EnemyType.None;

        if (wolfToggle.isOn)
            enemy = EnemyType.Wolf;
        else if (owlToggle.isOn)
            enemy = EnemyType.Owl;

        PersistentNetworkManager.Instance.SetGameConfiguration(seed, enemy);

        GoBack();
    }

    private void InitErrorCoroutine(string message)
    {
        if (errorCoroutine != null)
            StopCoroutine(errorCoroutine);

        errorCoroutine = StartCoroutine(ShowErrorMessageCoroutine(message));
    }

    private IEnumerator ShowErrorMessageCoroutine(string message)
    {
        errorText.gameObject.SetActive(true);
        errorText.text = message;
        
        yield return new WaitForSeconds(2f);
        
        errorText.text = "";
        errorText.gameObject.SetActive(false);
        errorCoroutine = null;
    }

    public void GoBack()
    {
        customGameUI.SetActive(false);
    }
}