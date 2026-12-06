using UnityEngine;
using System.Collections.Generic;
using CaptionSpace.Audio;

namespace CaptionSpace.Captions
{

    public sealed class CaptionManagement : MonoBehaviour
    {
        [SerializeField] private OfflineSpeechRecognizer recognizer;
        [SerializeField] private List<CaptionPanelController> panels = new List<CaptionPanelController>();
        [SerializeField, Min(20)] private int maxChar = 180;
        [SerializeField] private Color partColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        [SerializeField] private bool formatSentences = true;
        [SerializeField, Min(0f)] private float clearWhenSilentSeconds = 0f;
        [SerializeField] private bool updateSpeakingIndicators = true;
        [SerializeField] private bool keepCaptionHistory = true;

        public bool KeepCaptionHistory { get => keepCaptionHistory; set => keepCaptionHistory = value; }

        private sealed class SpeakerCaptions
        {
            public string Id, Name, Committed = "",Part="", OriginalCaption, OriginalName;
            public CaptionPanelController Panel;
            public float Latestupdate;
        }

        private readonly Dictionary<string, SpeakerCaptions> speakers = new Dictionary<string, SpeakerCaptions>();
        private SpeakerCaptions active;

        private bool uttering;
        private SpeakerCaptions utteringPerson;
        private int utteringSkipWord;
        private int personPartWord;
        private string PartColorHex => "#" + ColorUtility.ToHtmlStringRGBA(partColor);

        public string ActiveSpeakerId => active?.Id;
        public IReadOnlyCollection<string> SpeakerIds => speakers.Keys;
        private bool recognitionEnabled = true;

        public void SetRecognitionEnabled(bool enabled)
        {
            recognitionEnabled = enabled;
            if (!enabled) EndUttering();
        }

        public bool HasCaption(string speakerId) => speakers.TryGetValue(speakerId, out SpeakerCaptions speaker) &&
            (speaker.Committed.Length > 0 || speaker.Part.Length > 0);

        private void OnEnable()
        {
            if (recognizer == null)
                recognizer = FindAnyObjectByType<OfflineSpeechRecognizer>(FindObjectsInactive.Include);
            if (recognizer == null)
            {
                Debug.LogWarning("CaptionManagement: no OfflineSpeechRecognizer found. Captions can only be updated by ReceivePartText or ReceiveFinalText.", this);
                return;
            }
            recognizer.PartialText.AddListener(ReceivePartText);
            recognizer.FinalText.AddListener(ReceiveFinalText);
        }

        private void OnDisable()
        {
            if (recognizer == null)
                return;
            recognizer.PartialText.RemoveListener(ReceivePartText);
            recognizer.FinalText.RemoveListener(ReceiveFinalText);
        }

        private void Update()
        {
            if (clearWhenSilentSeconds <= 0f)
                return;
            float now = Time.time;
            foreach(SpeakerCaptions speaker in speakers.Values)
            {
                if (speaker.Committed.Length == 0 || speaker.Part.Length > 0)
                    continue;
                if (now - speaker.Latestupdate >= clearWhenSilentSeconds)
                {
                    speaker.Committed = "";
                    Refresh(speaker);
                }
            }
        }

        public bool RegisterSpeaker(string speakerId, string nameDisplay, CaptionPanelController panel=null)
        {
            if (string.IsNullOrEmpty(speakerId))
            {
                Debug.LogWarning("CaptionManagement: speaker id is empty.", this);
                return false;
            }

            if (speakers.ContainsKey(speakerId))
            {
                Debug.LogWarning($"CaptionManagement: speaker '{speakerId}' is currently registered.", this);
                return false;
            }

            if (panel == null)
                panel = FindFreePanel();

            if (panel == null)
            {
                Debug.LogWarning($"CaptionManagement: no free caption panel available for'{speakerId}'.", this);
                return false;
            }

            if (UserOf(panel) != null)
            {
                Debug.LogWarning($"CaptionManagement: that panel is currently being used by '{UserOf(panel).Id}'.", this);
                return false;
            }

            var speaker = new SpeakerCaptions
            {
                Id = speakerId,
                Name=string.IsNullOrWhiteSpace(nameDisplay) ? speakerId : nameDisplay,
                Panel=panel,
                OriginalCaption=panel.captionText !=null ? panel.captionText.text : "",
                OriginalName=panel.speakerName != null ? panel.speakerName.text : "",
                Latestupdate=Time.time
            };

            speakers.Add(speakerId, speaker);
            panel.SetSpeakerName(speaker.Name);
            if (updateSpeakingIndicators)
                panel.SetActiveSpeaker(false);
            Refresh(speaker);
            return true;
        }

        public void RenameSpeaker(string speakerId, string nameDisplay)
        {
            if (!TryGet(speakerId, out SpeakerCaptions speaker) || string.IsNullOrWhiteSpace(nameDisplay))
                return;
            speaker.Name = nameDisplay;
            speaker.Panel.SetSpeakerName(nameDisplay);
        }

        public void RemoveSpeaker(string speakerId) {

            if (!TryGet(speakerId, out SpeakerCaptions speaker))
                return;

            if (utteringPerson == speaker)
            {
                utteringPerson = null;
                utteringSkipWord += personPartWord;
                personPartWord = 0;
            }

            if (active == speaker)
                active = null;
            speakers.Remove(speakerId);
            speaker.Panel.SetCaption(speaker.OriginalCaption);
            speaker.Panel.SetSpeakerName(speaker.OriginalName);

            if (updateSpeakingIndicators)
                speaker.Panel.SetActiveSpeaker(false);
        }

        public void setActiveSpeaker(string speakerId)
        {
            SpeakerCaptions next = null;
            if (!string.IsNullOrEmpty(speakerId) && !TryGet(speakerId, out next))
                return;
            if (next == active)
                return;

            if(uttering && utteringPerson != null)
            {
                CommitPart(utteringPerson, false);
                utteringSkipWord += personPartWord;
                personPartWord = 0;
            }
            if (uttering)
                utteringPerson = next;

            active = next;
            if (updateSpeakingIndicators)
                foreach (SpeakerCaptions speaker in speakers.Values)
                    speaker.Panel.SetActiveSpeaker(speaker == active && speaker.Part.Length > 0);
        }

        public CaptionPanelController GetPanel(string speakerId) => TryGet(speakerId, out SpeakerCaptions s) ? s.Panel : null;

        public void ClearCaptions(string speakerId)
        {
            if (!TryGet(speakerId, out SpeakerCaptions speaker))
                return;
            speaker.Committed = "";
            speaker.Part = "";
            if (utteringPerson == speaker)
                personPartWord = 0;
            Refresh(speaker);
        }

        public void ClearAllCaptions()
        {
            foreach (string id in new List<string>(speakers.Keys)) ClearCaptions(id);
        }

        public void ReceivePartText(string text)
        {
            if (!recognitionEnabled) return;
            if (string.IsNullOrWhiteSpace(text))
            {
                if (utteringPerson != null)
                {
                    utteringPerson.Part = "";
                    Refresh(utteringPerson);
                }
                EndUttering();
                return;
            }

            BeginUtteringIfNeeded();
            if (utteringPerson == null)
                return;

            string[] word = CaptionFormat.SplitWord(text);
            utteringPerson.Part = CaptionFormat.JoinWord(word, utteringSkipWord);
            personPartWord = Mathf.Max(0, word.Length - utteringSkipWord);
            utteringPerson.Latestupdate = Time.time;
            Refresh(utteringPerson);
        }

        public void ReceiveFinalText(string text)
        {
            if (!recognitionEnabled) return;
            BeginUtteringIfNeeded();
            if (utteringPerson != null)
            {
                string[] word = CaptionFormat.SplitWord(text);
                utteringPerson.Part = CaptionFormat.JoinWord(word, utteringSkipWord);
                CommitPart(utteringPerson, true);
            }
            EndUttering();
        }

        private void BeginUtteringIfNeeded()
        {
            if (uttering)
                return;
            uttering = true;
            utteringPerson = active;
            utteringSkipWord = 0;
            personPartWord = 0;
            if (active == null && speakers.Count > 0)
                Debug.LogWarning("CaptionManagement: speech recognised, however no active speaker chosen, so it is not shown.", this);
        }

        private void EndUttering()
        {
            uttering = false;
            utteringPerson = null;
            utteringSkipWord = 0;
            personPartWord = 0;
        }

        private void CommitPart(SpeakerCaptions speaker, bool endOfSentence)
        {
            string piece = formatSentences ? CaptionFormat.FormatSentence(speaker.Part, endOfSentence) : speaker.Part.Trim();
            speaker.Part = "";
            if (piece.Length > 0)
            {
                speaker.Committed = !keepCaptionHistory || speaker.Committed.Length == 0 ? piece : speaker.Committed + " " + piece;
                speaker.Committed = CaptionFormat.KeepText(speaker.Committed, maxChar * 2, out _);
            }
            speaker.Latestupdate = Time.time;
            Refresh(speaker);

        }

        private void Refresh(SpeakerCaptions speaker)
        {
            if (speaker.Panel == null)
                return;
            string committed = !keepCaptionHistory && speaker.Part.Length > 0 ? "" : speaker.Committed;
            string display = CaptionFormat.DisplayBuild(committed, speaker.Part, maxChar, PartColorHex);
            speaker.Panel.SetCaption(display.Length == 0 ? speaker.OriginalCaption : display);
            if (updateSpeakingIndicators) speaker.Panel.SetActiveSpeaker(speaker == active && speaker.Part.Length > 0);
        }

        private bool TryGet(string speakerId, out SpeakerCaptions speaker)
        {
            speaker = null;
            if(string.IsNullOrEmpty(speakerId) || !speakers.TryGetValue(speakerId, out speaker))
            {
                if (!string.IsNullOrEmpty(speakerId)) Debug.LogWarning($"CaptionManagement: unknown speaker '{speakerId}'.", this);
                return false;
        }
            return true;

        }

        private SpeakerCaptions UserOf(CaptionPanelController panel)
        {
            foreach (SpeakerCaptions speaker in speakers.Values)
                if (speaker.Panel == panel)
                    return speaker;
            return null;
        }

        private CaptionPanelController FindFreePanel()
        {
            foreach (CaptionPanelController panel in panels)
                if (panel != null && UserOf(panel) == null)
                    return panel;
            return null;
        }
    }


}
