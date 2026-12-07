using System;
using System.Collections.Generic;
using System.IO;
using CaptionSpace.Audio;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;
using CaptionSpace.Captions;
using System.Linq;

namespace CaptionSpace.EditorTools
{
    [InitializeOnLoad]
    public static class IntegratedDemoSmokeTest
    {
        private const string Requested = "CaptionSpace.IntegrationSmokeTest";
        private static int stage;
        private static double started;
        private static OfflineSpeechRecognizer speech;
        private static ConversationSpeechController bridge;
        private static InterfaceNavigation navigation;
        private static readonly List<string> checks = new List<string>();
        private static readonly List<string> transcripts = new List<string>();
        private static int partials;

        [Serializable] private sealed class Report
        {
            public bool passed;
            public string timestampUtc, error;
            public string[] checks, transcripts;
            public int partialEvents;
        }

        static IntegratedDemoSmokeTest()
        {
            if (SessionState.GetBool(Requested, false)) EditorApplication.update += Tick;
        }

        [MenuItem("CaptionSpace/Task 2/Run integrated PC smoke test")]
        public static void Run()
        {
            IntegratedDemoSetup.Configure();
            stage = 0;
            started = 0;
            checks.Clear();
            transcripts.Clear();
            partials = 0;
            SessionState.SetBool(Requested, true);
            // The group's project disables domain reload on Play, so register explicitly as well.
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        public static void RunBatch()
        {
            SessionState.SetBool(Requested + ".Batch", true);
            Run();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (started == 0) started = EditorApplication.timeSinceStartup;
            try
            {
                if (EditorApplication.timeSinceStartup - started > 120) throw new Exception("Integrated test timed out.");
                Scene scene = SceneManager.GetActiveScene();
                if (stage == 0)
                {
                    if (EditorApplication.timeSinceStartup - started < 1) return;
                    navigation = IntegratedDemoSetup.Find(scene, "CaptionSpaceManager").GetComponent<InterfaceNavigation>();
                    bridge = navigation.GetComponent<ConversationSpeechController>();
                    speech = bridge.recognition;
                    Check(navigation.mainMenuPanel.activeSelf && !navigation.conversationPanel.activeSelf, "Starts at the main menu");
                    Check(!speech.Busy, "No microphone starts at the main menu");
                    TestMacOSPluginPackaging();
                    speech.FinalText.AddListener(text => transcripts.Add(text));
                    speech.PartialText.AddListener(text => { if (!string.IsNullOrEmpty(text)) partials++; });
                    StartExample(scene, "Audio integration test");
                    stage = 1;
                }
                else if (stage == 1)
                {
                    if (speech.Status.StartsWith("Recognition error:")) throw new Exception(speech.Status);
                    if (speech.Busy || transcripts.Count == 0) return;
                    Check(transcripts.Exists(text => text.Contains("one zero zero zero one")), "Official WAV decoded through Vosk");
                    Check(partials > 0, "Partial recognition events delivered");
                    Check(PlainText(bridge.caption).ToLowerInvariant().Contains(transcripts[transcripts.Count - 1].ToLowerInvariant()), "Final text reaches Vanessa's panel through Alp's caption manager");
                    Check(bridge.captionManagement.ActiveSpeakerId == "conversation", "Conversation registers its named speaker with Alp's caption manager");
                    Check(PlainText(bridge.caption).EndsWith("."), "Recognised sentences use the caption manager's formatting");
                    Check(bridge.caption.speakerName.text == "Audio integration test", "Entered speaker name reaches caption panel");
                    TestCaptionManagement();
                    TestPanelInteraction(scene);
                    Click(scene, "HideCaptionsButton");
                    Check(!navigation.captionPanel.activeSelf && navigation.captionControlsPanel.activeInHierarchy, "Hide captions keeps controls accessible");
                    Click(scene, "ShowCaptionsButton");
                    Check(navigation.captionPanel.activeSelf && !navigation.secondCaptionPanel.activeSelf, "Show captions displays one active speaker");
                    Vector3 position = bridge.caption.transform.localPosition;
                    bridge.caption.transform.localPosition += new Vector3(40, 10, 0);
                    Click(scene, "ResetPositionButton");
                    Check(Vector3.Distance(bridge.caption.transform.localPosition, position) < 0.01f, "Reset position restores the original caption placement");
                    Click(scene, "BackToMenuButton");
                    Check(!bridge.ConversationActive && navigation.mainMenuPanel.activeSelf, "Returning to menu ends the conversation");
                    transcripts.Clear();
                    StartExample(scene, "Second speaker");
                    speech.FinalText.Invoke("Late result from previous speaker");
                    Check(bridge.caption.captionText.text != "Late result from previous speaker", "Late results are ignored during a speaker handoff");
                    transcripts.Clear();
                    stage = 2;
                }
                else if (stage == 2)
                {
                    if (speech.Status.StartsWith("Recognition error:")) throw new Exception(speech.Status);
                    if (speech.Busy || transcripts.Count == 0) return;
                    Check(bridge.caption.speakerName.text == "Second speaker", "A second conversation uses the new speaker name");
                    Check(PlainText(bridge.caption).ToLowerInvariant().Contains(transcripts[transcripts.Count - 1].ToLowerInvariant()), "Recognition restarts and updates the caption panel");
                    Click(scene, "BackToMenuButton");
                    Check(!speech.Busy && !bridge.ConversationActive, "Recognition is stopped at the menu");
                    string stoppedText = bridge.caption.captionText.text;
                    speech.FinalText.Invoke("This result arrived after the conversation ended");
                    Check(bridge.caption.captionText.text == stoppedText, "Stopped conversations ignore late caption events");
                    Check(bridge.captionManagement.SpeakerIds.Count == 0, "Ending a conversation releases its caption panel");
                    Finish(null);
                }
            }
            catch (Exception error) { Finish(error.ToString()); }
        }

        private static void StartExample(Scene scene, string name)
        {
            Click(scene, "StartConversationButton");
            Check(navigation.addSpeakerPanel.activeSelf, "Start conversation opens the speaker name screen");
            bridge.speakerNameInput.text = name;
            Click(scene, "ConfirmButton");
            Check(navigation.conversationPanel.activeSelf && navigation.captionPanel.activeInHierarchy, "Confirm speaker opens the conversation and caption panel");
            // Replace the microphone with the known WAV before the first audio frame starts.
            bridge.BeginExampleConversation();
        }

        private static void Click(Scene scene, string button) => IntegratedDemoSetup.Find(scene, button).GetComponent<Button>().onClick.Invoke();

        private static void TestMacOSPluginPackaging()
        {
            const string path = "Assets/ThirdParty/Vosk/Plugins/macOS/libvosk.dylib";
            var importer = AssetImporter.GetAtPath(path) as PluginImporter;
            Check(importer != null && importer.GetCompatibleWithEditor() && importer.GetEditorData("OS") == "OSX",
                "macOS Vosk native library is registered for the Mac Unity Editor");
            Check(importer.GetCompatibleWithPlatform(BuildTarget.StandaloneOSX) &&
                !importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64) &&
                !importer.GetCompatibleWithPlatform(BuildTarget.Android),
                "macOS Vosk native library is included only on its intended player platform");
            byte[] binary = File.ReadAllBytes(path);
            Func<int, uint> bigEndian = offset => ((uint)binary[offset] << 24) | ((uint)binary[offset + 1] << 16) |
                ((uint)binary[offset + 2] << 8) | binary[offset + 3];
            Check(bigEndian(0) == 0xcafebabe && bigEndian(4) == 2,
                "macOS Vosk library has a universal Mach-O header with two architecture slices");
            uint first = bigEndian(8), second = bigEndian(28);
            Check((first == 0x1000007 && second == 0x100000c) || (first == 0x100000c && second == 0x1000007),
                "macOS Vosk library contains both Intel x64 and Apple Silicon ARM64 code");
        }

        private static string PlainText(CaptionPanelController panel)
        {
            panel.captionText.ForceMeshUpdate(true, true);
            return panel.captionText.GetParsedText();
        }

        private static void TestCaptionManagement()
        {
            var obj = new GameObject("CaptionManagementIntegrationTest");
            obj.SetActive(false);
            var captions = obj.AddComponent<CaptionManagement>();
            var first = UnityEngine.Object.Instantiate(bridge.caption, bridge.caption.transform.parent);
            var second = UnityEngine.Object.Instantiate(bridge.caption, bridge.caption.transform.parent);
            try
            {
                Check(captions.RegisterSpeaker("first", "First", first) && captions.RegisterSpeaker("second", "Second", second), "Caption manager registers two separate named panels");
                captions.setActiveSpeaker("first");
                captions.ReceivePartText("hello there");
                Check(first.captionText.text.Contains("<color="), "Partial captions are visually distinguished from committed text");
                captions.ReceiveFinalText("hello there");
                Check(PlainText(first) == "Hello there.", "Final captions are formatted without duplicating the partial result: " + PlainText(first));
                Check(first.activeSpeakerIndicator.text == "* NOT SPEAKING", "Final captions clear the speaking indicator");
                captions.ClearAllCaptions();
                captions.ReceivePartText("first words");
                captions.setActiveSpeaker("second");
                captions.ReceivePartText("first words second words");
                captions.ReceiveFinalText("first words second words");
                Check(PlainText(first) == "First words", "Changing active speaker commits the previous speaker's words");
                Check(PlainText(second) == "Second words.", "Changing active speaker routes only the remaining words to the new panel");
                captions.RenameSpeaker("second", "Renamed");
                Check(second.speakerName.text == "Renamed", "Registered speakers can be renamed");
                captions.RemoveSpeaker("second");
                Check(!captions.SpeakerIds.Contains("second") && captions.ActiveSpeakerId == null, "Removing an active speaker releases its registration");
                captions.ClearAllCaptions();
                captions.setActiveSpeaker("first");
                captions.SetRecognitionEnabled(false);
                captions.ReceiveFinalText("ignored while inactive");
                Check(!captions.HasCaption("first"), "Inactive caption management ignores recognised text");
                captions.SetRecognitionEnabled(true);
                captions.ReceiveFinalText("listening again");
                Check(PlainText(first) == "Listening again.", "Caption management resumes cleanly after recognition is enabled");
                captions.KeepCaptionHistory = false;
                captions.ReceivePartText("a new sentence");
                Check(PlainText(first) == "a new sentence", "Latest-utterance mode replaces the previous sentence during live speech");
                captions.ReceiveFinalText("a new sentence");
                Check(PlainText(first) == "A new sentence.", "Latest-utterance mode keeps only the most recent completed sentence");
            }
            finally
            {
                UnityEngine.Object.Destroy(first.gameObject);
                UnityEngine.Object.Destroy(second.gameObject);
                UnityEngine.Object.Destroy(obj);
            }
        }

        private static void TestPanelInteraction(Scene scene)
        {
            Canvas.ForceUpdateCanvases();
            var panel = bridge.caption.GetComponent<CaptionPanelInteraction>();
            var rect = (RectTransform)panel.transform;
            var parent = (RectTransform)rect.parent;
            Vector3 original = rect.localPosition;
            var data = new PointerEventData(EventSystem.current) { pointerId = 1, button = PointerEventData.InputButton.Left };
            data.position = RectTransformUtility.WorldToScreenPoint(null, parent.TransformPoint(original));
            data.pressPosition = data.position;
            ExecuteEvents.Execute(panel.gameObject, data, ExecuteEvents.beginDragHandler);
            data.position = RectTransformUtility.WorldToScreenPoint(null, parent.TransformPoint(original + new Vector3(80, 30)));
            ExecuteEvents.Execute(panel.gameObject, data, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(panel.gameObject, data, ExecuteEvents.endDragHandler);
            Check(Vector3.Distance(rect.localPosition, original + new Vector3(80, 30)) < 1, "Mouse pointer events move the caption without a jump");
            Click(scene, "CaptionLarger");
            Check(Mathf.Abs(panel.CurrentScale - 1.1f) < 0.001f, "Plus button enlarges the caption and its text");
            Click(scene, "CaptionSmaller");
            Check(Mathf.Abs(panel.CurrentScale - 1f) < 0.001f, "Minus button reduces the caption");
            var handle = IntegratedDemoSetup.Find(scene, "CaptionResize");
            data.position = RectTransformUtility.WorldToScreenPoint(null, parent.TransformPoint(Vector3.zero));
            data.pressPosition = data.position;
            ExecuteEvents.Execute(handle, data, ExecuteEvents.beginDragHandler);
            data.position = RectTransformUtility.WorldToScreenPoint(null, parent.TransformPoint(new Vector3(140, 0)));
            ExecuteEvents.Execute(handle, data, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(handle, data, ExecuteEvents.endDragHandler);
            Check(panel.CurrentScale > 1.1f, "Corner drag resizes the caption");
            panel.SetScale(100);
            Check(Mathf.Abs(panel.CurrentScale - panel.maximumScale) < 0.001f, "Maximum caption size is bounded");
            panel.SetScale(-100);
            Check(Mathf.Abs(panel.CurrentScale - panel.minimumScale) < 0.001f, "Minimum caption size keeps controls usable");
            Click(scene, "ResetPositionButton");
            Check(Vector3.Distance(rect.localPosition, original) < 0.01f && Mathf.Abs(panel.CurrentScale - 1) < 0.001f, "Reset restores both size and position");

            var board = new GameObject("WorldSpaceInteractionTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                board.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var boardRect = (RectTransform)board.transform;
                boardRect.sizeDelta = new Vector2(1920, 1080);
                boardRect.position = new Vector3(1, 1.5f, 2);
                boardRect.rotation = Quaternion.Euler(0, 25, 0);
                boardRect.localScale = Vector3.one * 0.002f;
                var obj = new GameObject("WorldCaption", typeof(RectTransform));
                obj.transform.SetParent(board.transform, false);
                ((RectTransform)obj.transform).sizeDelta = new Vector2(700, 250);
                var worldPanel = obj.AddComponent<CaptionPanelInteraction>();
                var tracked = new TrackedDeviceEventData(EventSystem.current) { pointerId = 7, button = PointerEventData.InputButton.Left };
                SetRay(tracked, boardRect, Vector2.zero);
                ExecuteEvents.Execute(obj, tracked, ExecuteEvents.beginDragHandler);
                SetRay(tracked, boardRect, new Vector2(120, 60));
                ExecuteEvents.Execute(obj, tracked, ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(obj, tracked, ExecuteEvents.endDragHandler);
                Check(Vector3.Distance(obj.transform.localPosition, new Vector3(120, 60)) < 0.01f, "Tracked controller ray moves a rotated world-space caption");
                var corner = new GameObject("WorldResize", typeof(RectTransform));
                corner.transform.SetParent(obj.transform, false);
                corner.AddComponent<CaptionResizeHandle>().target = worldPanel;
                SetRay(tracked, boardRect, Vector2.zero);
                ExecuteEvents.Execute(corner, tracked, ExecuteEvents.beginDragHandler);
                SetRay(tracked, boardRect, new Vector2(140, -70));
                ExecuteEvents.Execute(corner, tracked, ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(corner, tracked, ExecuteEvents.endDragHandler);
                Check(worldPanel.CurrentScale > 1.2f, "Tracked controller ray resizes the world-space caption");
            }
            finally { UnityEngine.Object.Destroy(board); }
        }

        private static void SetRay(TrackedDeviceEventData data, RectTransform plane, Vector2 point)
        {
            Vector3 hit = plane.TransformPoint(point);
            data.rayPoints = new List<Vector3> { hit - plane.forward, hit + plane.forward };
        }

        private static void Check(bool condition, string description)
        {
            if (!condition) throw new Exception(description);
            checks.Add(description);
        }

        private static void Finish(string error)
        {
            SessionState.SetBool(Requested, false);
            EditorApplication.update -= Tick;
            var report = new Report { passed = error == null, timestampUtc = DateTime.UtcNow.ToString("O"), error = error,
                checks = checks.ToArray(), transcripts = transcripts.ToArray(), partialEvents = partials };
            string directory = Path.Combine(Application.dataPath, "..",
                SessionState.GetBool(Requested + ".Batch", false) ? "Logs" : "Temp");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "IntegratedDemoSmokeTest.json"), JsonUtility.ToJson(report, true));
            if (error == null) Debug.Log("CaptionSpace integrated PC smoke test PASSED.");
            else Debug.LogError("CaptionSpace integrated PC smoke test FAILED: " + error);
            if (SessionState.GetBool(Requested + ".Batch", false))
            {
                SessionState.SetBool(Requested + ".Batch", false);
                EditorApplication.Exit(error == null ? 0 : 1);
                return;
            }
            EditorApplication.isPlaying = false;
        }
    }
}
