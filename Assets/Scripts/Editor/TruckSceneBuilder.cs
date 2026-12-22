#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TruckBrasil.Vehicle;
using TruckBrasil.Camera;
using TruckBrasil.Environment;
using TruckBrasil.UI;
using TruckBrasil.Input;
using TruckBrasil.Audio;

namespace TruckBrasil.Editor
{
    public static class TruckSceneBuilder
    {
        [MenuItem("Truck Brasil/Setup Main Scene")]
        public static void SetupScene()
        {
            string scenePath = "Assets/Scenes/MainScene.unity";
            if (!System.IO.Directory.Exists("Assets/Scenes"))
            {
                System.IO.Directory.CreateDirectory("Assets/Scenes");
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Directional Light & TimeOfDay
            GameObject lightObj = new GameObject("Directional Light");
            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            TimeOfDayManager timeManager = lightObj.AddComponent<TimeOfDayManager>();

            // 2. Highway Manager
            GameObject highwayObj = new GameObject("HighwayManager");
            highwayObj.AddComponent<HighwayProceduralRenderer>();

            // 3. Truck Vehicle
            GameObject truckObj = new GameObject("Truck_6x4");
            truckObj.transform.position = new Vector3(0f, 1f, 0f);
            Rigidbody rb = truckObj.AddComponent<Rigidbody>();
            rb.mass = 12000f;
            TruckVehicleController truckController = truckObj.AddComponent<TruckVehicleController>();
            truckObj.AddComponent<TruckAudioManager>();
            TruckInput truckInput = truckObj.AddComponent<TruckInput>();

            // Visual representation for truck
            GameObject truckMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            truckMesh.name = "TruckBody";
            truckMesh.transform.parent = truckObj.transform;
            truckMesh.transform.localScale = new Vector3(2.5f, 3f, 7f);
            truckMesh.transform.localPosition = new Vector3(0f, 1.5f, 0f);

            // 4. Main Camera & Camera Controller
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            UnityEngine.Camera cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = UnityEngine.CameraClearFlags.Skybox;
            camObj.AddComponent<AudioListener>();
            TruckCameraController camController = camObj.AddComponent<TruckCameraController>();

            // 5. UI Canvas & HUD
            GameObject canvasObj = new GameObject("TruckHUDCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
            TruckHudController hud = canvasObj.AddComponent<TruckHudController>();

            // Create HUD Text elements
            GameObject speedObj = CreateText(canvasObj.transform, "SpeedText", "0 km/h", new Vector2(-400, 200), 32);
            GameObject rpmObj = CreateText(canvasObj.transform, "RpmText", "600 RPM", new Vector2(-400, 150), 24);
            GameObject gearObj = CreateText(canvasObj.transform, "GearText", "Marchar: 1", new Vector2(-400, 100), 24);

            // Create HUD Buttons
            GameObject camBtn = CreateButton(canvasObj.transform, "CameraButton", "Câmera", new Vector2(300, 200));
            GameObject timeBtn = CreateButton(canvasObj.transform, "TimeButton", "Clima", new Vector2(300, 140));
            GameObject steerBtn = CreateButton(canvasObj.transform, "SteeringButton", "Direção", new Vector2(300, 80));

            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log("[TruckBrasil] MainScene successfully built with full truck, highway, camera, and HUD UX!");
        }

        private static GameObject CreateText(Transform parent, string name, string defaultText, Vector2 anchoredPos, int fontSize)
        {
            GameObject obj = new GameObject(name);
            obj.transform.parent = parent;
            Text text = obj.AddComponent<Text>();
            text.text = defaultText;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = TextAnchor.UpperLeft;
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(300, 50);
            return obj;
        }

        private static GameObject CreateButton(Transform parent, string name, string label, Vector2 anchoredPos)
        {
            GameObject obj = new GameObject(name);
            obj.transform.parent = parent;
            Image img = obj.AddComponent<Image>();
            img.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
            Button btn = obj.AddComponent<Button>();

            GameObject textObj = new GameObject("Text");
            textObj.transform.parent = obj.transform;
            Text text = textObj.AddComponent<Text>();
            text.text = label;
            text.fontSize = 18;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(160, 50);
            return obj;
        }
    }
}
#endif
