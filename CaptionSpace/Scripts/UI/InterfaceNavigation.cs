using UnityEngine;

public class InterfaceNavigation : MonoBehaviour {
    public GameObject mainMenuPanel;
    public GameObject addSpeakerPanel;
    public GameObject conversationPanel;

    void Start() {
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

    public void ShowConversation() {}
}
