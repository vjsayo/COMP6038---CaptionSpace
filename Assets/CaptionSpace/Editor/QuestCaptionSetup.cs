using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace CaptionSpace.EditorTools
{
    public static class QuestCaptionSetup
    {
        public const string QuestScene = "Assets/CaptionSpace/Scenes/CaptionSpace_Quest.unity";

        [MenuItem("CaptionSpace/Task 2/Create Quest world-space scene")]
        public static void Create()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(QuestScene) != null)
                throw new InvalidOperationException("Quest scene already exists. Open it rather than replacing it.");
            IntegratedDemoSetup.Configure();
            var androidXR = UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            if (androidXR == null || !UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.AssignLoader(
                    androidXR.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android))
                throw new InvalidOperationException("Could not assign the Android OpenXR loader.");
            androidXR.InitManagerOnStart = true;
            EditorUtility.SetDirty(androidXR);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var quest = settings.GetFeature<MetaQuestFeature>();
            var touch = settings.GetFeature<MetaQuestTouchPlusControllerProfile>();
            if (quest == null || touch == null) throw new InvalidOperationException("Quest support or Touch Plus profile is unavailable.");
            quest.enabled = true;
            touch.enabled = true;
            EditorUtility.SetDirty(quest);
            EditorUtility.SetDirty(touch);
            AssetDatabase.SaveAssets();
            Scene scene = SceneManager.GetActiveScene();
            const string rigPath = "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(rigPath);
            if (prefab == null) throw new InvalidOperationException("Import XRI 3.6.1 Starter Assets before creating the Quest scene.");
            UnityEngine.Object.DestroyImmediate(IntegratedDemoSetup.Find(scene, "Main Camera"));
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            rig.transform.position = Vector3.zero;
            var camera = rig.GetComponentInChildren<Camera>(true);
            new GameObject("XR Interaction Manager", typeof(XRInteractionManager));
            var events = IntegratedDemoSetup.Find(scene, "EventSystem");
            var desktop = events.GetComponent<InputSystemUIInputModule>();
            if (desktop != null) UnityEngine.Object.DestroyImmediate(desktop);
            var input = events.AddComponent<XRUIInputModule>();
            input.enableXRInput = true;
            input.enableMouseInput = true;
            // A fixed world-space board: moving your head does not move the captions with it.
            var canvas = IntegratedDemoSetup.Find(scene, "MainMenuCanvas").GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(1920, 1080);
            rect.position = new Vector3(0, 1.5f, 2);
            rect.rotation = Quaternion.identity;
            rect.localScale = Vector3.one * 0.002f;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            EditorSceneManager.SaveScene(scene, QuestScene);
            // Leave the desktop demo first; select the Quest scene explicitly for a headset build.
            EditorBuildSettings.scenes = new[] {
                new EditorBuildSettingsScene(IntegratedDemoSetup.MainScene, true),
                new EditorBuildSettingsScene(QuestScene, false)
            };
            Validate(scene);
            Debug.Log("Quest world-space scene created. Controller-ray dragging and sizing require a hardware test; this scene does not implement passthrough or person tracking.");
        }

        public static void Validate(Scene scene)
        {
            var canvas = IntegratedDemoSetup.Find(scene, "MainMenuCanvas").GetComponent<Canvas>();
            if (canvas.renderMode != RenderMode.WorldSpace || canvas.worldCamera == null ||
                canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null ||
                IntegratedDemoSetup.Find(scene, "EventSystem").GetComponent<XRUIInputModule>() == null ||
                !scene.GetRootGameObjects().Any(root => root.GetComponentsInChildren<Camera>(true).Length > 0))
                throw new InvalidOperationException("Quest scene is missing its world-space UI or input components.");
            var behaviours = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
            if (behaviours.Any(behaviour => behaviour == null) || behaviours.OfType<IUIInteractor>().Count() < 2)
                throw new InvalidOperationException("Quest scene has missing scripts or controller UI interactors.");
        }

        [MenuItem("CaptionSpace/Task 2/Validate current Quest scene")]
        public static void ValidateCurrent()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != QuestScene) throw new InvalidOperationException("Open CaptionSpace_Quest first.");
            Validate(scene);
            Debug.Log("Quest scene structure validated: world-space canvas, event camera, XR input module, controller interactors, no missing scripts. Hardware behaviour remains untested.");
        }
    }
}
