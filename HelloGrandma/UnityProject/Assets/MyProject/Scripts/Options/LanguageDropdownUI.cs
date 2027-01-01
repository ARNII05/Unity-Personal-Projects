
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[RequireComponent(typeof(TMP_Dropdown))]
public class LanguageDropdownUI : MonoBehaviour
{
    private static readonly string[] LanguageCodes = { "es", "en" };
    private static readonly List<string> LanguageNames =
        new() { "Español", "English" };

    [SerializeField] private Button applyButton;

    private TMP_Dropdown dropdown;
    private Coroutine initialization;

    private string appliedLanguageCode;
    private string pendingLanguageCode;

    private void Awake()
    {
        dropdown = GetComponent<TMP_Dropdown>();
    }

    private void OnEnable()
    {
        dropdown.ClearOptions();
        dropdown.AddOptions(LanguageNames);

        dropdown.onValueChanged.AddListener(OnLanguageSelected);
        applyButton.onClick.AddListener(ApplyLanguage);

        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        initialization = StartCoroutine(SyncWhenReady());
    }

    private IEnumerator SyncWhenReady()
    {
        if (!LanguageSettings.EnsureInitialized())
        {
            dropdown.interactable = false;
            applyButton.interactable = false;

            yield return LocalizationSettings.InitializationOperation;

            if (!LanguageSettings.EnsureInitialized())
                yield break;
        }

        dropdown.interactable = true;
        SyncSelection(LocalizationSettings.SelectedLocale);
    }

    private void OnLanguageSelected(int index)
    {
        if (index < 0 || index >= LanguageCodes.Length)
            return;

        pendingLanguageCode = LanguageCodes[index];

        applyButton.interactable =
            pendingLanguageCode != appliedLanguageCode;
    }

    private void ApplyLanguage()
    {
        if (pendingLanguageCode == appliedLanguageCode)
            return;

        if (LanguageSettings.SetLanguage(pendingLanguageCode))
        {
            appliedLanguageCode = pendingLanguageCode;
            applyButton.interactable = false;
        }
        else
        {
            SyncSelection(LocalizationSettings.SelectedLocale);
        }
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (locale == null)
            return;

        appliedLanguageCode = locale.Identifier.Code;
        pendingLanguageCode = appliedLanguageCode;

        SyncSelection(locale);
        applyButton.interactable = false;
    }

    private void SyncSelection(Locale locale)
    {
        if (locale == null)
            return;

        int index = System.Array.IndexOf(
            LanguageCodes,
            locale.Identifier.Code
        );

        if (index >= 0)
            dropdown.SetValueWithoutNotify(index);
    }

    private void OnDisable()
    {
        if (initialization != null)
            StopCoroutine(initialization);

        initialization = null;

        dropdown.onValueChanged.RemoveListener(OnLanguageSelected);
        applyButton.onClick.RemoveListener(ApplyLanguage);

        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }
}
