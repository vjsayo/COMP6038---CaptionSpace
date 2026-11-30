using System.Collections.Generic;
using UnityEngine;

namespace CaptionSpace.Audio
{
    [RequireComponent(typeof(OfflineSpeechRecognizer))]
    public sealed class SpeechRecognitionDemo : MonoBehaviour
    {
        private OfflineSpeechRecognizer speech;
        private readonly List<string> lines = new List<string>();
        private string partial = "";
        private string[] devices;
        private int selected;
        private Vector2 scroll;

        private void OnEnable()
        {
            speech = GetComponent<OfflineSpeechRecognizer>();
            speech.PartialText.AddListener(ShowPartial);
            speech.FinalText.AddListener(ShowFinal);
            devices = Microphone.devices;
        }
        private void OnDisable()
        {
            speech.PartialText.RemoveListener(ShowPartial);
            speech.FinalText.RemoveListener(ShowFinal);
        }
        private void ShowPartial(string text) => partial = text;
        private void ShowFinal(string text)
        {
            lines.Add(text);
            if (lines.Count > 30) lines.RemoveAt(0);
            scroll.y = float.MaxValue;
        }
        private void Begin(bool prerecorded)
        {
            lines.Clear();
            partial = "";
            if (prerecorded) speech.TranscribeExample();
            else { speech.DeviceName = devices[selected]; speech.StartListening(); }
        }

        private void OnGUI()
        {
            float scale = Mathf.Clamp(Screen.width / 1000f, 0.5f, 1.5f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            GUILayout.BeginArea(new Rect(20, 20, Screen.width / scale - 40, Screen.height / scale - 40), GUI.skin.box);
            GUILayout.Label("CaptionSpace | Task 2 | Offline speech recognition :)");
            GUILayout.Label("The model is for English language. Speak something, then pause for the final result.");
            GUILayout.Label("Desktop test interface. The Meta Quest headset operations hasnt been tested.");
            GUILayout.Space(8);
            GUI.enabled = !speech.Busy;
            for (int i = 0; i < devices.Length; i++)
                if (GUILayout.Toggle(i == selected, devices[i])) selected = i;
            if (GUILayout.Button("Refresh microphones")) { devices = Microphone.devices; selected = 0; }
            GUILayout.BeginHorizontal();
            GUI.enabled = !speech.Busy && devices.Length > 0;
            if (GUILayout.Button("Start live microphone", GUILayout.Height(36))) Begin(false);
            GUI.enabled = !speech.Busy;
            if (GUILayout.Button("Run bundled audio test", GUILayout.Height(36))) Begin(true);
            GUI.enabled = speech.Busy;
            if (GUILayout.Button("Stop", GUILayout.Height(36))) speech.StopListening();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.Label(speech.Status);
            GUILayout.Label($"Input peak: {speech.InputPeak:F4}");
            GUILayout.Label("Partial: " + partial);
            GUILayout.Label("Final transcripts:");
            scroll = GUILayout.BeginScrollView(scroll, GUI.skin.box);
            foreach (string line in lines) GUILayout.Label(line);
            GUILayout.EndScrollView();
            GUILayout.Label("Audio and transcripts stay in the memory.");
            GUILayout.EndArea();
        }
    }
}
