using System.Collections;
using CaptionSpace.Audio;
using TMPro;
using UnityEngine;

// Connects Task 2 to the existing conversation UI. One manually named speaker is active at a time.
[RequireComponent(typeof(OfflineSpeechRecognizer))]
public sealed class ConversationSpeechController : MonoBehaviour
{
    public OfflineSpeechRecognizer recognition;
    public TMP_InputField speakerNameInput;
    public CaptionPanelController caption;
    public Transform secondCaption;

    public bool ConversationActive { get; private set; }
    public string ActiveSpeakerName { get; private set; }

    private Coroutine pendingStart;
    private bool acceptingResults;
    private string lastFinalText = "";
    private Vector3 initialPosition, initialScale, secondPosition, secondScale;
    private Quaternion initialRotation, secondRotation;

    private void Awake()
    {
        if (recognition == null) recognition = GetComponent<OfflineSpeechRecognizer>();
        if (caption != null)
        {
            initialPosition = caption.transform.localPosition;
            initialRotation = caption.transform.localRotation;
            initialScale = caption.transform.localScale;
        }
        if (secondCaption != null)
        {
            secondPosition = secondCaption.localPosition;
            secondRotation = secondCaption.localRotation;
            secondScale = secondCaption.localScale;
        }
    }

    private void OnEnable()
    {
        if (recognition == null) recognition = GetComponent<OfflineSpeechRecognizer>();
        recognition.PartialText.AddListener(ShowPartial);
        recognition.FinalText.AddListener(ShowFinal);
        recognition.StatusChanged.AddListener(ShowStatus);
    }

    private void OnDisable()
    {
        EndConversation();
        recognition.PartialText.RemoveListener(ShowPartial);
        recognition.FinalText.RemoveListener(ShowFinal);
        recognition.StatusChanged.RemoveListener(ShowStatus);
    }

    public void BeginConversation() => Begin(false);

    // Runs the same caption path with the packaged WAV, useful for a repeatable desktop demonstration.
    public void BeginExampleConversation() => Begin(true);

    private void Begin(bool useExample)
    {
        EndConversation();
        if (caption == null || speakerNameInput == null)
        {
            Debug.LogError("Conversation audio is missing its caption panel or name input.", this);
            return;
        }
        ConversationActive = true;
        ActiveSpeakerName = string.IsNullOrWhiteSpace(speakerNameInput.text) ? "Speaker" : speakerNameInput.text.Trim();
        lastFinalText = "";
        caption.SetSpeakerName(ActiveSpeakerName);
        caption.SetCaption("Preparing speech recognition...");
        SetIndicator("* PREPARING", Color.gray);
        pendingStart = StartCoroutine(StartWhenReady(useExample));
    }

    private IEnumerator StartWhenReady(bool useExample)
    {
        // A previous conversation must finish before another speaker can receive results.
        yield return null;
        while (recognition.Busy) yield return null;
        if (ConversationActive)
        {
            acceptingResults = true;
            if (useExample) recognition.TranscribeExample();
            else recognition.StartListening();
        }
        pendingStart = null;
    }

    public void EndConversation()
    {
        ConversationActive = false;
        acceptingResults = false;
        if (pendingStart != null) { StopCoroutine(pendingStart); pendingStart = null; }
        if (recognition != null && recognition.Busy) recognition.StopListening();
        if (caption != null) caption.SetActiveSpeaker(false);
    }

    private void ShowPartial(string text)
    {
        if (!ConversationActive || !acceptingResults) return;
        if (string.IsNullOrWhiteSpace(text))
        {
            if (!string.IsNullOrEmpty(lastFinalText)) caption.SetCaption(lastFinalText);
            return;
        }
        caption.SetCaption(text);
        caption.SetActiveSpeaker(true);
    }

    private void ShowFinal(string text)
    {
        if (!ConversationActive || !acceptingResults || string.IsNullOrWhiteSpace(text)) return;
        lastFinalText = text;
        caption.SetCaption(text);
        caption.SetActiveSpeaker(false);
    }

    private void ShowStatus(string status)
    {
        if (!ConversationActive || !acceptingResults) return;
        if (status.StartsWith("Recognition error:"))
        {
            caption.SetCaption(status + " Return to the menu and start again.");
            SetIndicator("* AUDIO ERROR", Color.red);
        }
        else if (status.StartsWith("Listening") || status.StartsWith("Transcribing"))
        {
            caption.SetCaption(string.IsNullOrEmpty(lastFinalText) ? "Waiting for speech..." : lastFinalText);
            SetIndicator("* LISTENING", Color.green);
        }
        else if (status.StartsWith("Finished")) caption.SetActiveSpeaker(false);
        else if (string.IsNullOrEmpty(lastFinalText)) caption.SetCaption(status);
    }

    private void SetIndicator(string text, Color color)
    {
        if (caption.activeSpeakerIndicator == null) return;
        caption.activeSpeakerIndicator.text = text;
        caption.activeSpeakerIndicator.color = color;
    }

    public void ResetCaptionPosition()
    {
        if (caption != null)
        {
            caption.transform.localPosition = initialPosition;
            caption.transform.localRotation = initialRotation;
            caption.transform.localScale = initialScale;
            var interaction = caption.GetComponent<CaptionPanelInteraction>();
            if (interaction != null) interaction.ResetLayout();
        }
        if (secondCaption != null)
        {
            secondCaption.localPosition = secondPosition;
            secondCaption.localRotation = secondRotation;
            secondCaption.localScale = secondScale;
        }
    }
}
