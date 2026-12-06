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

    private ConversationSpeechController speech;

    void Awake() {
        speech = GetComponent<ConversationSpeechController>();
    }

    void Start() {
        HideCaptionScreen();
        ShowMainMenu();
    }

    public void ShowMainMenu() {
        if (speech != null) speech.EndConversation();
        HideCaptionScreen();
        mainMenuPanel.SetActive(true);
        addSpeakerPanel.SetActive(false);
        conversationPanel.SetActive(false);
    }

    public void ShowAddSpeaker() {
        if (speech != null) speech.EndConversation();
        mainMenuPanel.SetActive(false);
        addSpeakerPanel.SetActive(true);
        conversationPanel.SetActive(false);
    }

    public void ShowConversation()
    {
        mainMenuPanel.SetActive(false);
        addSpeakerPanel.SetActive(false);
        conversationPanel.SetActive(true);
        ShowCaptionScreen();
        if (speech != null) speech.BeginConversation();
    }

    public void ReturnToConversation()
    {
        ShowConversation();
    }

    public void ShowCaptionScreen()
    {
        captionPanel.SetActive(true);
        // The prototype currently supports one active speaker.
        secondCaptionPanel.SetActive(false);
    }

    public void HideCaptionScreen()
    {
        captionPanel.SetActive(false);
        secondCaptionPanel.SetActive(false);
    }
}

