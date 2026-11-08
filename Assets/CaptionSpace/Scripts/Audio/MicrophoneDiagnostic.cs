using System;
using System.Collections;
using UnityEngine;

namespace CaptionSpace.Audio
{
    // First Task 2 check: capture a microphone and inspect its signal before adding ASR.
    public sealed class MicrophoneDiagnostic : MonoBehaviour
    {
        private string[] devices = Array.Empty<string>();
        private int selectedDevice;
        private string activeDevice;
        private AudioClip capture;
        private Coroutine startup;
        private readonly float[] samples = new float[1024];
        private string status = "Choose a microphone, then press Start.";
        private float peak;

        private void OnEnable() => RefreshDevices();

        private void RefreshDevices()
        {
            devices = Microphone.devices;
            selectedDevice = Mathf.Clamp(selectedDevice, 0, Mathf.Max(0, devices.Length - 1));
            if (devices.Length == 0)
                status = "No microphone found. Connect one and check microphone access, then refresh.";
        }

        private void StartCapture()
        {
            if (capture != null || startup != null || devices.Length == 0) return;
            startup = StartCoroutine(BeginCapture());
        }

        private IEnumerator BeginCapture()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                status = "Microphone permission is required. Allow it on the device, then press Start again.";
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                // Wait one frame so the coroutine handle is assigned before clearing it.
                yield return null;
                startup = null;
                yield break;
            }
#endif
            activeDevice = devices[selectedDevice];
            status = "Starting microphone...";
            string error = null;
            try { capture = Microphone.Start(activeDevice, true, 5, 16000); }
            catch (Exception exception) { error = exception.Message; }

            if (capture == null)
            {
                status = "Could not start microphone. " + error;
                yield return null;
                startup = null;
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + 5f;
            // Give the platform time to provide its first samples.
            yield return null;
            while (Microphone.GetPosition(activeDevice) <= 0 && Time.realtimeSinceStartup < deadline)
                yield return null;

            startup = null;
            if (Microphone.GetPosition(activeDevice) <= 0)
            {
                StopCapture();
                status = "Microphone did not provide audio within 5 seconds. Check device and permissions.";
                yield break;
            }
            status = "Listening. Speak and watch the input level.";
        }

        private void Update()
        {
            if (capture == null || startup != null) return;
            if (!Microphone.IsRecording(activeDevice))
            {
                StopCapture();
                status = "Microphone stopped or disconnected. Refresh devices and try again.";
                return;
            }
            int position = Microphone.GetPosition(activeDevice);
            int frames = samples.Length / capture.channels;
            if (position < frames) return;
            if (!capture.GetData(samples, position - frames)) return;
            peak = 0f;
            foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
        }

        private void StopCapture()
        {
            if (startup != null) { StopCoroutine(startup); startup = null; }
            if (activeDevice != null) Microphone.End(activeDevice);
            if (capture != null) Destroy(capture);
            capture = null;
            activeDevice = null;
            peak = 0f;
            status = "Stopped. Audio was kept in memory only; no recording was saved.";
        }

        private void OnDisable() => StopCapture();
        private void OnApplicationPause(bool paused) { if (paused) StopCapture(); }

        private void OnGUI()
        {
            // A desktop diagnostic, independent of the group's final caption interface.
            float scale = Mathf.Clamp(Screen.width / 900f, 0.6f, 1.5f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            GUILayout.BeginArea(new Rect(24, 24, Mathf.Min(700, Screen.width / scale - 48), 470), GUI.skin.box);
            GUILayout.Label("CaptionSpace | Task 2 | Microphone test");
            GUILayout.Space(12);
            GUILayout.Label("1. First select the microphone.  2. Then start speaking go hello my name is mr beast.  3. Watch the level go up.");
            GUILayout.Label("This checks the audio capture only. The speech recognition comes next.");
            GUILayout.Space(12);

            bool busy = capture != null || startup != null;
            GUI.enabled = !busy;
            if (GUILayout.Button("Refresh microphone list", GUILayout.Height(32))) RefreshDevices();
            for (int i = 0; i < devices.Length; i++)
                if (GUILayout.Toggle(i == selectedDevice, devices[i])) selectedDevice = i;
            GUI.enabled = !busy && devices.Length > 0;
            if (GUILayout.Button("Start microphone", GUILayout.Height(38))) StartCapture();
            GUI.enabled = busy;
            if (GUILayout.Button("Stop microphone", GUILayout.Height(38))) StopCapture();
            GUI.enabled = true;

            GUILayout.Space(12);
            GUILayout.Label(status);
            GUILayout.Label($"Input peak: {peak:F4}  |  Level: {20f * Mathf.Log10(Mathf.Max(peak, 0.00001f)):F1} dBFS");
            Rect meter = GUILayoutUtility.GetRect(100, 24, GUILayout.ExpandWidth(true));
            GUI.Box(meter, GUIContent.none);
            Color previousColor = GUI.color;
            GUI.color = Color.green;
            GUI.DrawTexture(new Rect(meter.x + 2, meter.y + 2, (meter.width - 4) * Mathf.Clamp01(peak * 5f), meter.height - 4), Texture2D.whiteTexture);
            GUI.color = previousColor;
            if (capture != null)
                GUILayout.Label($"Actual capture: {capture.frequency} Hz, {capture.channels} channel(s). Meter display gain: 5x.");
            GUILayout.EndArea();
        }
    }
}
