using UnityEngine;

public class InterfaceNavigation : MonoBehaviour {
    [Header("Main Screens")]
    public GameObject mainMenuPanel;
    public GameObject addSpeakerPanel;
    public GameObject conversationPanel;

    [Header("Caption Panels")]
    public GameObject captionPanel;
    public GameObject secondCaptionPanel;
    public GameObject captionControlsPanel;

    void Start() {
        HideCaptionScreen();
        ShowMainMenu();
    }

    public void ShowMainMenu() {
        mainMenuPanel.SetActive(true);
        addSpeakerPanel.SetActive(false);
        conversationPanel.SetActive(false);
    }

    public void ShowAddSpeaker() {
        mainMenuPanel.SetActive(false);
        addSpeakerPanel.SetActive(true);
        conversationPanel.SetActive(false);
    }

    public void ShowConversation()
    {
        mainMenuPanel.SetActive(false);
        addSpeakerPanel.SetActive(false);
        conversationPanel.SetActive(true);
    }

    public void ReturnToConversation()
    {
        ShowConversation();
    }

    public void ShowCaptionScreen()
    {
        captionPanel.SetActive(true);
        secondCaptionPanel.SetActive(true);
    }

    public void HideCaptionScreen()
    {
        captionPanel.SetActive(false);
        secondCaptionPanel.SetActive(false);
    }
}

