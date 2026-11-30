using UnityEngine;
using TMPro;

public class CaptionPanelController : MonoBehaviour
{
    [Header("Caption Panel Text")]
    public TMP_Text speakerName;
    public TMP_Text captionText;
    public TMP_Text activeSpeakerIndicator;

    public void SetSpeakerName(string name)
    {
        speakerName.text = name;
    }

    public void SetCaption(string caption)
    {
        captionText.text = caption;
    }

    public void SetActiveSpeaker(bool isSpeaking)
    {
        if (isSpeaking)
        {
            activeSpeakerIndicator.text = "* SPEAKING";
            activeSpeakerIndicator.color = Color.green;
        } else
        {
            activeSpeakerIndicator.text = "* NOT SPEAKING";
            activeSpeakerIndicator.color = Color.gray;
        }
    }
}
