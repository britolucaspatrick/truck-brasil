#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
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
        [MenuItem("Truck Brasil/Setup Realistic Scene")]
        public static void SetupScene()
        {
            string scenePath = "Assets/Scenes/MainScene.unity";
            if (!System.IO.Directory.Exists("Assets/Scenes"))
            {
                System.IO.Directory.CreateDirectory("Assets/Scenes");
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 0. EventSystem for UI Input & Button Clicks
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<StandaloneInputModule>();

            // 1. Realistic Directional Light & TimeOfDay
            GameObject lightObj = new GameObject("Sun_DirectionalLight");
            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.shadows = LightShadows.Soft;
            lightObj.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            lightObj.AddComponent<TimeOfDayManager>();

            // 2. Highway Manager (BR-116 Serra)
            GameObject highwayObj = new GameObject("Highway_BR116");
            highwayObj.AddComponent<HighwayProceduralRenderer>();

            // 3. Realistic 6x4 Heavy Truck
            GameObject truckObj = new GameObject("Truck_Cabover_6x4");
            truckObj.transform.position = new Vector3(0f, 1.2f, 0f);
            Rigidbody rb = truckObj.AddComponent<Rigidbody>();
            rb.mass = 14500f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            TruckVehicleController truckController = truckObj.AddComponent<TruckVehicleController>();
            truckObj.AddComponent<TruckAudioManager>();
            TruckInput truckInput = truckObj.AddComponent<TruckInput>();

            // URP Material for truck primitives (prevents magenta/pink shaders)
            Material urpMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.15f, 0.35f, 0.7f) // Blue truck body
            };

            // Detailed Realistic Cabover Truck 3D hierarchy
            GameObject chassis = CreatePrimitivePart(truckObj.transform, "Chassis_Frame", PrimitiveType.Cube, new Vector3(2.4f, 0.6f, 8.5f), new Vector3(0f, 0.5f, 0f), urpMaterial);
            GameObject cab = CreatePrimitivePart(truckObj.transform, "Cab_Interior", PrimitiveType.Cube, new Vector3(2.4f, 2.8f, 3.2f), new Vector3(0f, 2.2f, 2.0f), urpMaterial);
            GameObject grill = CreatePrimitivePart(truckObj.transform, "Front_Grill", PrimitiveType.Cube, new Vector3(2.2f, 1.8f, 0.4f), new Vector3(0f, 1.6f, 3.7f), urpMaterial);

            // Dual Rear Axles (6x4)
            Material tireMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.black };
            CreateWheel(truckObj.transform, "Wheel_FrontL", new Vector3(-1.25f, 0.6f, 2.8f), tireMaterial);
            CreateWheel(truckObj.transform, "Wheel_FrontR", new Vector3(1.25f, 0.6f, 2.8f), tireMaterial);
            CreateWheel(truckObj.transform, "Wheel_Rear1L", new Vector3(-1.25f, 0.6f, -1.5f), tireMaterial);
            CreateWheel(truckObj.transform, "Wheel_Rear1R", new Vector3(1.25f, 0.6f, -1.5f), tireMaterial);
            CreateWheel(truckObj.transform, "Wheel_Rear2L", new Vector3(-1.25f, 0.6f, -2.8f), tireMaterial);
            CreateWheel(truckObj.transform, "Wheel_Rear2R", new Vector3(1.25f, 0.6f, -2.8f), tireMaterial);

            // 4. Main Camera & Smooth Cinematic Camera Controller
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            UnityEngine.Camera cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = UnityEngine.CameraClearFlags.Skybox;
            cam.fieldOfView = 65f;
            camObj.AddComponent<AudioListener>();
            TruckCameraController camController = camObj.AddComponent<TruckCameraController>();

            // 5. Realistic HUD Dashboard Canvas
            GameObject canvasObj = new GameObject("TruckDashboard_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasObj.AddComponent<GraphicRaycaster>();
            TruckHudController hud = canvasObj.AddComponent<TruckHudController>();

            // Dashboard Panel Background
            GameObject panelObj = new GameObject("DashboardPanel");
            panelObj.transform.parent = canvasObj.transform;
            Image panelImg = panelObj.AddComponent<Image>();
            panelImg.color = new Color(0.08f, 0.08f, 0.08f, 0.90f);
            RectTransform panelRt = panelObj.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 0f);
            panelRt.anchorMax = new Vector2(1f, 0.2f);
            panelRt.sizeDelta = Vector2.zero;

            // Telemetry Texts
            GameObject speedObj = CreateText(panelObj.transform, "SpeedText", "0 km/h", new Vector2(80, 45), 46, TextAnchor.MiddleLeft);
            GameObject rpmObj = CreateText(panelObj.transform, "RpmText", "600 RPM", new Vector2(480, 45), 30, TextAnchor.MiddleLeft);
            GameObject gearObj = CreateText(panelObj.transform, "GearText", "Marchar: 1", new Vector2(800, 45), 30, TextAnchor.MiddleLeft);

            // Action Buttons
            GameObject camBtn = CreateButton(panelObj.transform, "CameraButton", "📷 Câmera", new Vector2(1120, 45));
            GameObject timeBtn = CreateButton(panelObj.transform, "TimeButton", "🌅 Clima", new Vector2(1380, 45));
            GameObject steerBtn = CreateButton(panelObj.transform, "SteeringButton", "🕹️ Direção", new Vector2(1640, 45));

            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log("[TruckBrasil] Realistic MainScene successfully built with EventSystem, URP Lit materials, and Dashboard HUD!");
        }

        private static GameObject CreatePrimitivePart(Transform parent, string name, PrimitiveType type, Vector3 scale, Vector3 localPos, Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.parent = parent;
            obj.transform.localScale = scale;
            obj.transform.localPosition = localPos;
            Renderer renderer = obj.GetComponent<Renderer>();
            if (renderer != null && mat != null)
            {
                renderer.sharedMaterial = mat;
            }
            return obj;
        }

        private static void CreateWheel(Transform parent, string name, Vector3 localPos, Material mat)
        {
            GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wheel.name = name;
            wheel.transform.parent = parent;
            wheel.transform.localScale = new Vector3(0.9f, 0.35f, 0.9f);
            wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            wheel.transform.localPosition = localPos;
            Renderer renderer = wheel.GetComponent<Renderer>();
            if (renderer != null && mat != null)
            {
                renderer.sharedMaterial = mat;
            }
        }

        private static GameObject CreateText(Transform parent, string name, string defaultText, Vector2 anchoredPos, int fontSize, TextAnchor alignment)
        {
            GameObject obj = new GameObject(name);
            obj.transform.parent = parent;
            Text text = obj.AddComponent<Text>();
            text.text = defaultText;
            text.fontSize = fontSize;
            text.color = new Color(0.9f, 0.95f, 1f);
            text.alignment = alignment;
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(320, 80);
            return obj;
        }

        private static GameObject CreateButton(Transform parent, string name, string label, Vector2 anchoredPos)
        {
            GameObject obj = new GameObject(name);
            obj.transform.parent = parent;
            Image img = obj.AddComponent<Image>();
            img.color = new Color(0.18f, 0.22f, 0.28f, 0.95f);
            Button btn = obj.AddComponent<Button>();

            GameObject textObj = new GameObject("Text");
            textObj.transform.parent = obj.transform;
            Text text = textObj.AddComponent<Text>();
            text.text = label;
            text.fontSize = 20;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(220, 65);
            return obj;
        }
    }
}
#endif
