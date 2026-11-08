using CaptionSpace.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CaptionSpace.EditorTools
{
    public static class CreateMicrophoneTestScene
    {
        [MenuItem("CaptionSpace/Task 2/Create Microphone Test Scene")]
        public static void Create()
        {
            const string path = "Assets/CaptionSpace/Scenes/Task2_MicrophoneTest.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(path);
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.09f, 0.13f);
            cameraObject.AddComponent<AudioListener>();
            new GameObject("Microphone Diagnostic").AddComponent<MicrophoneDiagnostic>();
            EditorSceneManager.SaveScene(scene, path);
            Selection.activeGameObject = GameObject.Find("Microphone Diagnostic");
        }
    }
}
