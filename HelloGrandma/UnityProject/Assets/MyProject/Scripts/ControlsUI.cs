using UnityEngine;

public class ControlsUI : MonoBehaviour
{
    [SerializeField] private GameObject controlsPanel;

    private GameObject panel;

    public bool PanelIsActive => panel != null && panel.activeSelf;

    private void Awake()
    {
        if (controlsPanel != null)
        {
            panel = controlsPanel;
        }
        else
        {
            panel = transform.GetChild(0).gameObject;
        }

        panel.SetActive(false);
    }

    public void OpenPanel()
    {
        if (!PlayerPrefs.HasKey("PlayerName"))
            return;

        if (panel != null)
            panel.SetActive(true);
    }

    public void ClosePanel()
    {
        if (panel != null)
            panel.SetActive(false);
    }
}
