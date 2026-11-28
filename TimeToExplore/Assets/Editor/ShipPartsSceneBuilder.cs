#if UNITY_EDITOR
using TimeToExplore.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TimeToExplore.EditorTools
{
    /// <summary>
    /// Creates a scene holding the ship-part preview: a camera, a key light for
    /// the lit shader, and the runtime kit that builds the four parts. Press Play
    /// to see the truss, crate, tank, and drive laid out in a row.
    /// </summary>
    public static class ShipPartsSceneBuilder
    {
        private const string SceneFolder = "Assets/Scenes";
        private const string ScenePath = SceneFolder + "/ShipParts.unity";

        [MenuItem("Tools/Time to Explore/Create Ship Parts Scene")]
        public static void CreateScene()
        {
            if (!AssetDatabase.IsValidFolder(SceneFolder))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            UnityEngine.SceneManagement.Scene scene =
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.012f, 0.016f, 0.028f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 500f;
            camera.fieldOfView = 40f;
            cameraObject.transform.position = new Vector3(0f, 5f, 16.5f);
            cameraObject.transform.rotation =
                Quaternion.LookRotation(new Vector3(0f, 0.3f, 0f) - cameraObject.transform.position);
            cameraObject.AddComponent<UniversalAdditionalCameraData>()
                .renderPostProcessing = false;

            GameObject previewObject = new GameObject("Ship Parts");
            ShipPartsPreview preview = previewObject.AddComponent<ShipPartsPreview>();
            preview.TurntableDegreesPerSecond = 10f;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath));
            Debug.Log($"Created {ScenePath}. Press Play.");
        }
    }
}
#endif
