using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Networking;
using Vosk;

namespace CaptionSpace.Audio
{
    // Task 2 produces text only. Speaker selection and caption placement belong to other modules.
    public sealed class OfflineSpeechRecognizer : MonoBehaviour
    {
        public const string ModelName = "vosk-model-small-en-us-0.15";
        public UnityEvent<string> PartialText = new UnityEvent<string>();
        public UnityEvent<string> FinalText = new UnityEvent<string>();
        public UnityEvent<string> StatusChanged = new UnityEvent<string>();
        public event Action<string, bool> TextRecognized;
        public string Status { get; private set; } = "Ready. English speech model.";
        public bool Busy { get; private set; }
        public float InputPeak { get; private set; }
        public string DeviceName { get; set; }

        [Serializable] private sealed class Result { public string text; public string partial; }
        private sealed class Message
        {
            public string Kind, Text;
            public Message(string kind, string text = "") { Kind = kind; Text = text; }
        }
        private sealed class Session
        {
            public readonly BlockingCollection<short[]> Audio = new BlockingCollection<short[]>(30);
            public readonly ConcurrentQueue<Message> Messages = new ConcurrentQueue<Message>();
            public readonly CancellationTokenSource Cancel = new CancellationTokenSource();
            public Task Worker;
        }

        private static readonly object ExtractionLock = new object();
        private Session session;
        private Coroutine preparation;
        private AudioClip microphone, example;
        private string microphoneDevice;
        private int readFrame, chunkFrames, exampleFrame;
        private float lastReadTime;
        private bool workerReady, usingExample, finishing;
        private float[] interleaved;

        public void StartListening() => Begin(false);
        public void TranscribeExample() => Begin(true);

        private void Begin(bool exampleAudio)
        {
            if (Busy || !isActiveAndEnabled) return;
            Busy = true;
            finishing = false;
            workerReady = false;
            usingExample = exampleAudio;
            InputPeak = 0f;
            preparation = StartCoroutine(Prepare());
        }

        private IEnumerator Prepare()
        {
            // Keep all Unity API calls on the main thread. Model loading and decoding run on a worker.
            yield return null;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!usingExample && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                Fail("Allow microphone access on the device, then press Start again.");
                yield break;
            }
#endif
            SetStatus("Preparing offline English model...");
            string cacheRoot = Path.Combine(Application.persistentDataPath, "CaptionSpaceModels");
            string modelPath = Path.Combine(cacheRoot, ModelName);
            if (!File.Exists(Path.Combine(modelPath, ".ready")))
            {
                // StreamingAssets is inside the APK on Android; UnityWebRequest can read both forms.
                using (UnityWebRequest request = UnityWebRequest.Get(AssetUrl(ModelName + ".zip")))
                {
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Fail("Cannot read packaged model: " + request.error);
                        yield break;
                    }
                    byte[] archive = request.downloadHandler.data;
                    Task unpack = Task.Run(() => ExtractModel(archive, cacheRoot));
                    while (!unpack.IsCompleted) yield return null;
                    if (unpack.IsFaulted)
                    {
                        Fail("Model extraction failed: " + unpack.Exception.GetBaseException().Message);
                        yield break;
                    }
                }
            }

            int rate;
            if (usingExample)
            {
                using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(AssetUrl("vosk-test.wav"), AudioType.WAV))
                {
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Fail("Cannot read example audio: " + request.error);
                        yield break;
                    }
                    example = DownloadHandlerAudioClip.GetContent(request);
                }
                rate = example.frequency;
                chunkFrames = Mathf.Max(1, rate / 10);
                interleaved = new float[chunkFrames * example.channels];
                exampleFrame = 0;
            }
            else
            {
                string[] devices = Microphone.devices;
                if (devices.Length == 0) { Fail("No microphone available." + MicrophoneAccessHint()); yield break; }
                microphoneDevice = string.IsNullOrEmpty(DeviceName) ? devices[0] : DeviceName;
                if (Array.IndexOf(devices, microphoneDevice) < 0) { Fail("Selected microphone is no longer available."); yield break; }
                string captureError = null;
                try { microphone = Microphone.Start(microphoneDevice, true, 5, 16000); }
                catch (Exception error) { captureError = error.Message; }
                if (microphone == null) { Fail("Microphone could not start. " + captureError + MicrophoneAccessHint()); yield break; }
                bool onMac = Application.platform == RuntimePlatform.OSXEditor || Application.platform == RuntimePlatform.OSXPlayer;
                if (onMac) SetStatus("Waiting for microphone access. Allow Unity or CaptionSpace if macOS asks.");
                float deadline = Time.realtimeSinceStartup + (onMac ? 30f : 5f);
                while (Microphone.GetPosition(microphoneDevice) <= 0 && Time.realtimeSinceStartup < deadline) yield return null;
                if (Microphone.GetPosition(microphoneDevice) <= 0) { Fail("Microphone timeout. Check access and device." + MicrophoneAccessHint()); yield break; }
                rate = microphone.frequency;
                chunkFrames = Mathf.Max(1, rate / 10);
                interleaved = new float[chunkFrames * microphone.channels];
            }

            Session current = new Session();
            session = current;
            current.Worker = Task.Run(() => Recognize(current, modelPath, rate));
            preparation = null;
            SetStatus("Loading Vosk locally...");
        }

        private static string AssetUrl(string name)
        {
            string path = Application.streamingAssetsPath + "/" + name;
            return path.Contains("://") ? path : new Uri(path).AbsoluteUri;
        }

        private static string MicrophoneAccessHint()
        {
            return Application.platform == RuntimePlatform.OSXEditor || Application.platform == RuntimePlatform.OSXPlayer
                ? " On macOS, allow Unity Editor or CaptionSpace in System Settings > Privacy & Security > Microphone, then restart Unity and try again."
                : "";
        }

        private static void ExtractModel(byte[] archive, string cacheRoot)
        {
            lock (ExtractionLock)
            {
                string marker = Path.Combine(cacheRoot, ModelName, ".ready");
                if (File.Exists(marker)) return;
                Directory.CreateDirectory(cacheRoot);
                string root = Path.GetFullPath(cacheRoot) + Path.DirectorySeparatorChar;
                using (var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string target = Path.GetFullPath(Path.Combine(cacheRoot, entry.FullName));
                        if (!target.StartsWith(root, StringComparison.Ordinal)) throw new IOException("Invalid model archive path.");
                        if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(target); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        using (Stream input = entry.Open())
                        using (FileStream output = File.Create(target)) input.CopyTo(output);
                    }
                }
                if (!File.Exists(Path.Combine(cacheRoot, ModelName, "am", "final.mdl")))
                    throw new IOException("The archive did not contain the expected model.");
                File.WriteAllText(marker, ModelName);
            }
        }

        private static void Recognize(Session current, string path, int rate)
        {
            try
            {
                Vosk.Vosk.SetLogLevel(-1);
                using (var model = new Model(path))
                {
                    if (Model.getCPtr(model).Handle == IntPtr.Zero) throw new IOException("Vosk model could not load.");
                    using (var recognizer = new VoskRecognizer(model, rate))
                    {
                        if (VoskRecognizer.getCPtr(recognizer).Handle == IntPtr.Zero) throw new IOException("Vosk recognizer could not start.");
                        current.Messages.Enqueue(new Message("ready"));
                        string previousPartial = "";
                        foreach (short[] data in current.Audio.GetConsumingEnumerable(current.Cancel.Token))
                        {
                            if (recognizer.AcceptWaveform(data, data.Length))
                            {
                                current.Messages.Enqueue(new Message("final", recognizer.Result()));
                                previousPartial = "";
                            }
                            else
                            {
                                string partial = recognizer.PartialResult();
                                if (partial != previousPartial)
                                {
                                    current.Messages.Enqueue(new Message("partial", partial));
                                    previousPartial = partial;
                                }
                            }
                        }
                        current.Messages.Enqueue(new Message("final", recognizer.FinalResult()));
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                Exception cause = error.GetBaseException();
                string detail = cause is DllNotFoundException || cause is EntryPointNotFoundException || cause is BadImageFormatException
                    ? "Vosk native library could not load. Pull the latest project and restart Unity. " : "";
                current.Messages.Enqueue(new Message("error", detail + cause.GetType().Name + ": " + cause.Message));
            }
            finally { current.Messages.Enqueue(new Message("done")); }
        }

        private void Update()
        {
            if (session == null) return;
            while (session.Messages.TryDequeue(out Message message))
            {
                if (message.Kind == "ready")
                {
                    workerReady = true;
                    readFrame = microphone != null ? Microphone.GetPosition(microphoneDevice) : 0;
                    lastReadTime = Time.realtimeSinceStartup;
                    SetStatus(usingExample ? "Transcribing the bundled recording..." : "Listening offline. Speak English, then pause.");
                }
                else if (message.Kind == "error") { SetStatus("Recognition error: " + message.Text); finishing = true; CloseMicrophone(); }
                else if (message.Kind == "done")
                {
                    Busy = false;
                    workerReady = false;
                    CloseMicrophone();
                    if (example != null) Destroy(example);
                    example = null;
                    session.Cancel.Dispose();
                    session.Audio.Dispose();
                    session = null;
                    if (!Status.StartsWith("Recognition error:")) SetStatus("Finished. You can start another test.");
                    return;
                }
                else
                {
                    Result result = JsonUtility.FromJson<Result>(message.Text);
                    string text = message.Kind == "final" ? result.text : result.partial;
                    if (message.Kind == "final")
                    {
                        if (!string.IsNullOrWhiteSpace(text)) { FinalText.Invoke(text); TextRecognized?.Invoke(text, true); }
                        PartialText.Invoke("");
                    }
                    else { PartialText.Invoke(text ?? ""); if (!string.IsNullOrEmpty(text)) TextRecognized?.Invoke(text, false); }
                }
            }
            if (!workerReady || finishing) return;
            if (usingExample) FeedExample();
            else FeedMicrophone();
        }

        private void FeedMicrophone()
        {
            if (microphone == null || !Microphone.IsRecording(microphoneDevice)) { Fail("Microphone disconnected or stopped."); return; }
            float now = Time.realtimeSinceStartup;
            if (now - lastReadTime >= 4.5f) { Fail("Audio capture fell behind. Stop and restart the test."); return; }
            lastReadTime = now;
            int writeFrame = Microphone.GetPosition(microphoneDevice);
            int available = (writeFrame - readFrame + microphone.samples) % microphone.samples;
            int chunks = 0;
            while (available >= chunkFrames && chunks++ < 8)
            {
                if (!microphone.GetData(interleaved, readFrame)) { Fail("Could not read microphone samples."); return; }
                if (!session.Audio.TryAdd(ToMono(interleaved, microphone.channels, chunkFrames)))
                { Fail("Recognition cannot keep up with audio. Stop and restart."); return; }
                readFrame = (readFrame + chunkFrames) % microphone.samples;
                available -= chunkFrames;
            }
        }

        private void FeedExample()
        {
            for (int i = 0; i < 4 && exampleFrame < example.samples; i++)
            {
                if (session.Audio.Count >= 28) return;
                int count = Mathf.Min(chunkFrames, example.samples - exampleFrame);
                if (!example.GetData(interleaved, exampleFrame)) { Fail("Could not read example samples."); return; }
                if (!session.Audio.TryAdd(ToMono(interleaved, example.channels, count))) return;
                exampleFrame += count;
            }
            if (exampleFrame >= example.samples) { finishing = true; session.Audio.CompleteAdding(); }
        }

        private short[] ToMono(float[] audio, int channels, int frames)
        {
            var pcm = new short[frames];
            InputPeak = 0f;
            for (int frame = 0; frame < frames; frame++)
            {
                float value = 0f;
                for (int channel = 0; channel < channels; channel++) value += audio[frame * channels + channel];
                value = Mathf.Clamp(value / channels, -1f, 1f);
                InputPeak = Mathf.Max(InputPeak, Mathf.Abs(value));
                pcm[frame] = (short)Mathf.RoundToInt(value * 32767f);
            }
            return pcm;
        }

        public void StopListening()
        {
            if (preparation != null) { StopCoroutine(preparation); preparation = null; }
            CloseMicrophone();
            finishing = true;
            if (session != null) { session.Audio.CompleteAdding(); SetStatus("Finishing the current utterance..."); }
            else { Busy = false; SetStatus("Stopped."); }
        }

        private void CloseMicrophone()
        {
            if (microphoneDevice != null) Microphone.End(microphoneDevice);
            if (microphone != null) Destroy(microphone);
            microphone = null;
            microphoneDevice = null;
            InputPeak = 0f;
        }

        private void Fail(string text)
        {
            CloseMicrophone();
            if (session != null) session.Cancel.Cancel();
            else Busy = false;
            preparation = null;
            finishing = true;
            SetStatus("Recognition error: " + text);
        }

        private void SetStatus(string value) { Status = value; StatusChanged.Invoke(value); }

        private void OnDisable()
        {
            StopAllCoroutines();
            preparation = null;
            CloseMicrophone();
            if (session != null)
            {
                session.Cancel.Cancel();
                // Native objects are owned and disposed by the worker, never concurrently here.
                if (session.Worker.Wait(2000)) { session.Audio.Dispose(); session.Cancel.Dispose(); }
                session = null;
            }
            if (example != null) Destroy(example);
            example = null;
            Busy = false;
        }

        private void OnApplicationPause(bool paused) { if (paused && Busy) StopListening(); }
    }
}
