using CaptionSpace.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CaptionSpace.EditorTools
{
    public static class CreateSpeechTestScene
    {
        [MenuItem("CaptionSpace/Task 2/Create Speech Recognition Test Scene")]
        public static void Create()
        {
            const string path = "Assets/CaptionSpace/Scenes/Task2_SpeechRecognitionTest.unity";
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) { EditorSceneManager.OpenScene(path); return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.09f, 0.13f);
            cameraObject.AddComponent<AudioListener>();
            var demo = new GameObject("Offline Speech Recognition");
            demo.AddComponent<OfflineSpeechRecognizer>();
            demo.AddComponent<SpeechRecognitionDemo>();
            EditorSceneManager.SaveScene(scene, path);
            Selection.activeGameObject = demo;
        }
    }
}
