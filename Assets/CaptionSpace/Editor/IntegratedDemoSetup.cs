using System;
using System.Linq;
using CaptionSpace.Audio;
using CaptionSpace.Captions;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CaptionSpace.EditorTools
{
    public static class IntegratedDemoSetup
    {
        public const string MainScene = "Assets/CaptionSpace/Scenes/CaptionSpace_Main.unity";

        [MenuItem("CaptionSpace/Task 2/Configure integrated PC demonstration")]
        public static void Configure()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before configuring the scene.");
            Scene scene = EditorSceneManager.OpenScene(MainScene);
            GameObject manager = Find(scene, "CaptionSpaceManager");
            var navigation = manager.GetComponent<InterfaceNavigation>();
            if (navigation == null) throw new InvalidOperationException("Main scene has no navigation component.");
            var speech = manager.GetComponent<OfflineSpeechRecognizer>() ?? manager.AddComponent<OfflineSpeechRecognizer>();
            var bridge = manager.GetComponent<ConversationSpeechController>() ?? manager.AddComponent<ConversationSpeechController>();
            bridge.recognition = speech;
            bridge.speakerNameInput = Find(scene, "NameInputField").GetComponent<TMP_InputField>();
            bridge.caption = navigation.captionPanel.GetComponent<CaptionPanelController>();
            bridge.secondCaption = navigation.secondCaptionPanel.transform;
            ConnectCaptionManagement(scene, bridge, speech, navigation);
            // Give live text a positive area below the existing speaker/header row.
            RectTransform textArea = bridge.caption.captionText.rectTransform;
            textArea.anchorMin = Vector2.zero;
            textArea.anchorMax = Vector2.one;
            textArea.offsetMin = new Vector2(25, 80);
            textArea.offsetMax = new Vector2(-25, -70);
            bridge.caption.captionText.overflowMode = TextOverflowModes.Ellipsis;
            ConfigurePanelInteraction(bridge.caption);
            Bind(Find(scene, "HideCaptionsButton").GetComponent<Button>(), navigation.HideCaptionScreen);
            Bind(Find(scene, "ShowCaptionsButton").GetComponent<Button>(), navigation.ShowCaptionScreen);
            Bind(Find(scene, "ResetPositionButton").GetComponent<Button>(), bridge.ResetCaptionPosition);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = AssetDatabase.LoadAssetAtPath<SceneAsset>(QuestCaptionSetup.QuestScene) != null
                ? new[] { new EditorBuildSettingsScene(MainScene, true), new EditorBuildSettingsScene(QuestCaptionSetup.QuestScene, false) }
                : new[] { new EditorBuildSettingsScene(MainScene, true) };
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(QuestCaptionSetup.QuestScene) != null)
            {
                Scene quest = EditorSceneManager.OpenScene(QuestCaptionSetup.QuestScene, OpenSceneMode.Additive);
                var questManager = Find(quest, "CaptionSpaceManager");
                ConnectCaptionManagement(quest, questManager.GetComponent<ConversationSpeechController>(),
                    questManager.GetComponent<OfflineSpeechRecognizer>(), questManager.GetComponent<InterfaceNavigation>());
                EditorSceneManager.MarkSceneDirty(quest);
                EditorSceneManager.SaveScene(quest);
                EditorSceneManager.CloseScene(quest, true);
            }
            // Start each desktop demo with fresh input actions and scene state.
            EditorSettings.enterPlayModeOptionsEnabled = false;
            var desktopXR = UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (desktopXR != null)
            {
                desktopXR.InitManagerOnStart = false;
                EditorUtility.SetDirty(desktopXR);
            }

            // Keep the XR packages available, but do not inject a headset simulator into this desktop scene.
            var settings = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset");
            if (settings != null)
            {
                var serialized = new SerializedObject(settings);
                SerializedProperty automatic = serialized.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab");
                if (automatic != null) { automatic.boolValue = false; serialized.ApplyModifiedPropertiesWithoutUndo(); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("CaptionSpace: main scene connected to offline speech and caption controls.");
        }

        private static void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
            UnityEventTools.AddPersistentListener(button.onClick, action);
        }

        private static void ConnectCaptionManagement(Scene scene, ConversationSpeechController bridge,
            OfflineSpeechRecognizer speech, InterfaceNavigation navigation)
        {
            GameObject obj = Find(scene, "CaptionManager");
            var captions = obj.GetComponent<CaptionManagement>() ?? obj.AddComponent<CaptionManagement>();
            var settings = new SerializedObject(captions);
            settings.FindProperty("recognizer").objectReferenceValue = speech;
            settings.FindProperty("keepCaptionHistory").boolValue = false;
            var panels = settings.FindProperty("panels");
            panels.arraySize = 2;
            panels.GetArrayElementAtIndex(0).objectReferenceValue = navigation.captionPanel.GetComponent<CaptionPanelController>();
            panels.GetArrayElementAtIndex(1).objectReferenceValue = navigation.secondCaptionPanel.GetComponent<CaptionPanelController>();
            settings.ApplyModifiedPropertiesWithoutUndo();
            bridge.captionManagement = captions;
            EditorUtility.SetDirty(bridge);
        }

        public static void ConfigurePanelInteraction(CaptionPanelController caption)
        {
            var panel = caption.GetComponent<CaptionPanelInteraction>() ?? caption.gameObject.AddComponent<CaptionPanelInteraction>();
            foreach (TMP_Text text in caption.GetComponentsInChildren<TMP_Text>(true))
                if (text.text.Contains("DRAG TO MOVE") || text.text == "Drag panel to move")
                {
                    text.text = "Drag panel to move";
                    text.fontSize = 28;
                    text.rectTransform.sizeDelta = new Vector2(350, 50);
                }
            MakeControl(caption, "CaptionSmaller", "-", new Vector2(-155, 10), panel.DecreaseSize);
            MakeControl(caption, "CaptionLarger", "+", new Vector2(-85, 10), panel.IncreaseSize);
            var handle = MakeControl(caption, "CaptionResize", "//", new Vector2(-15, 10), null);
            var resize = handle.GetComponent<CaptionResizeHandle>() ?? handle.gameObject.AddComponent<CaptionResizeHandle>();
            resize.target = panel;
        }

        private static Button MakeControl(CaptionPanelController caption, string name, string label, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            Transform existing = caption.transform.Find(name);
            GameObject obj = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(caption.transform, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(60, 55);
            obj.GetComponent<Image>().color = new Color(0.65f, 0.92f, 0.76f);
            var button = obj.GetComponent<Button>();
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--) UnityEventTools.RemovePersistentListener(button.onClick, i);
            if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action);
            TMP_Text text = obj.GetComponentInChildren<TMP_Text>();
            if (text == null)
            {
                var child = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                child.transform.SetParent(obj.transform, false);
                text = child.GetComponent<TextMeshProUGUI>();
            }
            text.font = caption.speakerName.font;
            text.text = label;
            text.fontSize = 36;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.black;
            text.raycastTarget = false;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            return button;
        }

        public static GameObject Find(Scene scene, string name)
        {
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(transform => transform.gameObject).First(obj => obj.name == name);
        }
    }
}
