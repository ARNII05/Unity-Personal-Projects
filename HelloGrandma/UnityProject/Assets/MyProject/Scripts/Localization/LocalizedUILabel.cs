using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[DisallowMultipleComponent]
public class LocalizedUILabel : MonoBehaviour
{
    [SerializeField] private string key;
    [SerializeField] private string tableName = "UI";

    private TMP_Text label;
    private Coroutine initialization;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        if (label == null)
            return;

        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        if (LanguageSettings.EnsureInitialized())
            RefreshText();
        else
            initialization = StartCoroutine(RefreshWhenReady());
    }

    private IEnumerator RefreshWhenReady()
    {
        yield return LocalizationSettings.InitializationOperation;
        if (LanguageSettings.EnsureInitialized())
            RefreshText();
    }

    private void OnLocaleChanged(Locale locale) => RefreshText();

    private void RefreshText()
    {
        if (label != null && !string.IsNullOrEmpty(key))
            label.text = GameLocalization.Get(tableName, key);
    }

    private void OnDisable()
    {
        if (initialization != null)
            StopCoroutine(initialization);

        initialization = null;
        if (label != null)
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }
}
