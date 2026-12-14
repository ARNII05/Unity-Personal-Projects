using UnityEngine;

public class ControlsUI : MonoBehaviour
{
    [SerializeField] private GameObject controlsPanel; // Optional: assign in Inspector to override auto-detection

    private GameObject panel;

    public bool PanelIsActive => panel != null && panel.activeSelf;

    private void Awake()
    {
        // Use assigned panel or auto-detect first child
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
