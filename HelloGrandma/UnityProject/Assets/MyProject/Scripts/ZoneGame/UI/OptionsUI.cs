using UnityEngine;

public class OptionsUI : MonoBehaviour
{
    public static OptionsUI Instance { get; private set; }

    private GameObject optionsUI, menu, infoSelected;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        optionsUI = transform.GetChild(0).gameObject;
        menu = optionsUI.transform.Find("Menu").gameObject;
        infoSelected = optionsUI.transform.Find("InfoSelected").gameObject;

        optionsUI.SetActive(false);
    }

    private void SetUI()
    {

    }
}
