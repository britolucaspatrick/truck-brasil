#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
        private const string MaterialsDir = "Assets/Art/Materials";
        private static Font s_uiFont;

        [MenuItem("Truck Brasil/Setup Realistic Scene")]
        public static void SetupScene()
        {
            if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");
            if (!Directory.Exists(MaterialsDir)) Directory.CreateDirectory(MaterialsDir);
            if (!Directory.Exists("Assets/Settings")) Directory.CreateDirectory("Assets/Settings");

            EnsureUrpPipelineConfigured();

            s_uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (s_uiFont == null) s_uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // Create and save reusable PBR materials so Android builds include shaders & textures cleanly
            Material matAsphalt = CreateTexturedUrpMat("Asphalt_BR116", new Color(0.75f, 0.76f, 0.78f), 0.0f, 0.22f,
                "Assets/Art/Textures/asphalt_diff.jpg", "Assets/Art/Textures/asphalt_nor.jpg", new Vector2(1f, 1f));
            Material matGrass = CreateTexturedUrpMat("Grass_Serra", new Color(0.72f, 0.85f, 0.65f), 0.0f, 0.08f,
                "Assets/Art/Textures/grass_diff.jpg", "Assets/Art/Textures/grass_nor.jpg", new Vector2(1f, 1f));
            Material matYellowLine = CreateUrpMat("RoadLine_Yellow", new Color(0.96f, 0.76f, 0.10f), 0.0f, 0.25f);
            Material matWhiteLine = CreateUrpMat("RoadLine_White", new Color(0.94f, 0.95f, 0.96f), 0.0f, 0.25f);
            Material matGuardrail = CreateUrpMat("Guardrail_Steel", new Color(0.72f, 0.75f, 0.78f), 0.75f, 0.58f);
            Material matTrunk = CreateUrpMat("Serra_Trunk", new Color(0.32f, 0.21f, 0.13f), 0.0f, 0.06f);
            Material matFoliage = CreateUrpMat("Serra_Foliage", new Color(0.13f, 0.38f, 0.15f), 0.0f, 0.10f);
            Material matFoliageDark = CreateUrpMat("Serra_FoliageDark", new Color(0.08f, 0.27f, 0.11f), 0.0f, 0.10f);
            Material matSignGreen = CreateUrpMat("BR116_SignGreen", new Color(0.03f, 0.44f, 0.20f), 0.1f, 0.42f);

            // Truck PBR materials
            Material matCabPaint = CreateUrpMat("Truck_CabBlueMetallic", new Color(0.08f, 0.28f, 0.68f), 0.72f, 0.84f);
            Material matCabAccent = CreateUrpMat("Truck_AccentGold", new Color(0.92f, 0.70f, 0.14f), 0.65f, 0.75f);
            Material matChassis = CreateUrpMat("Truck_ChassisDark", new Color(0.12f, 0.13f, 0.15f), 0.45f, 0.35f);
            Material matChrome = CreateUrpMat("Truck_Chrome", new Color(0.86f, 0.89f, 0.92f), 0.95f, 0.92f);
            Material matGlass = CreateUrpMat("Truck_WindshieldGlass", new Color(0.07f, 0.11f, 0.16f), 0.25f, 0.96f);
            Material matGrillDark = CreateUrpMat("Truck_GrillDark", new Color(0.09f, 0.10f, 0.12f), 0.50f, 0.45f);
            Material matTire = CreateUrpMat("Truck_TireRubber", new Color(0.08f, 0.08f, 0.09f), 0.0f, 0.18f);
            Material matHeadlight = CreateEmissiveUrpMat("Truck_Headlight", new Color(1.0f, 0.96f, 0.85f), new Color(1.0f, 0.95f, 0.80f) * 2.2f);
            Material matAmberLight = CreateEmissiveUrpMat("Truck_AmberMarker", new Color(1.0f, 0.62f, 0.08f), new Color(1.0f, 0.55f, 0.05f) * 1.6f);
            Material matBrakeLight = CreateEmissiveUrpMat("Truck_BrakeLight", new Color(0.85f, 0.08f, 0.06f), new Color(0.85f, 0.05f, 0.04f) * 1.4f);
            Material matPlateBlue = CreateUrpMat("Truck_MercosulBlue", new Color(0.05f, 0.22f, 0.65f), 0.1f, 0.4f);

            // Skyboxes from HDRI assets
            Material skyDay = CreateSkyboxMat("Skybox_Day", "Assets/Art/Environment/HDRI/day.hdr", 1.15f);
            Material skySunset = CreateSkyboxMat("Skybox_Sunset", "Assets/Art/Environment/HDRI/sunset.hdr", 1.0f);
            Material skyNight = CreateSkyboxMat("Skybox_Night", "Assets/Art/Environment/HDRI/night.hdr", 0.65f);

            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = skyDay;

            // 0. EventSystem for Touch & Button Input
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<StandaloneInputModule>();

            // 1. Directional Sun Light & TimeOfDayManager
            GameObject lightObj = new GameObject("Sun_DirectionalLight");
            Light sunLight = lightObj.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.intensity = 1.65f;
            sunLight.color = new Color(1f, 0.96f, 0.88f);
            sunLight.shadows = LightShadows.Soft;
            lightObj.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            TimeOfDayManager timeManager = lightObj.AddComponent<TimeOfDayManager>();

            SerializedObject todSo = new SerializedObject(timeManager);
            todSo.FindProperty("m_directionalLight").objectReferenceValue = sunLight;
            todSo.FindProperty("m_skyboxMaterial").objectReferenceValue = skyDay;
            todSo.FindProperty("m_daySkyboxMaterial").objectReferenceValue = skyDay;
            todSo.FindProperty("m_sunsetSkyboxMaterial").objectReferenceValue = skySunset;
            todSo.FindProperty("m_nightSkyboxMaterial").objectReferenceValue = skyNight;
            todSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. BR-116 Serra Highway Procedural Environment
            GameObject highwayObj = new GameObject("Highway_BR116");
            HighwayProceduralRenderer highwayRenderer = highwayObj.AddComponent<HighwayProceduralRenderer>();
            SerializedObject hwSo = new SerializedObject(highwayRenderer);
            hwSo.FindProperty("m_asphaltMaterial").objectReferenceValue = matAsphalt;
            hwSo.FindProperty("m_grassMaterial").objectReferenceValue = matGrass;
            hwSo.FindProperty("m_yellowLineMaterial").objectReferenceValue = matYellowLine;
            hwSo.FindProperty("m_whiteLineMaterial").objectReferenceValue = matWhiteLine;
            hwSo.FindProperty("m_guardrailMaterial").objectReferenceValue = matGuardrail;
            hwSo.FindProperty("m_trunkMaterial").objectReferenceValue = matTrunk;
            hwSo.FindProperty("m_foliageMaterial").objectReferenceValue = matFoliage;
            hwSo.FindProperty("m_foliageDarkMaterial").objectReferenceValue = matFoliageDark;
            hwSo.FindProperty("m_signGreenMaterial").objectReferenceValue = matSignGreen;
            hwSo.ApplyModifiedPropertiesWithoutUndo();

            // 3. Detailed 6x4 Brazilian Cabover Heavy Truck
            GameObject truckObj = new GameObject("Truck_Cabover_6x4");
            truckObj.transform.position = new Vector3(2.8f, 0.12f, 0f); // Right lane of BR-116
            Rigidbody rb = truckObj.AddComponent<Rigidbody>();
            rb.mass = 14500f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Single clean compound BoxCollider on root for smooth, non-jittery driving
            string physPath = $"{MaterialsDir}/TruckSlidePhys.physicsMaterial";
            PhysicsMaterial slideMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(physPath);
            if (slideMat == null)
            {
                slideMat = new PhysicsMaterial("TruckSlidePhys");
                AssetDatabase.CreateAsset(slideMat, physPath);
            }
            slideMat.dynamicFriction = 0.04f;
            slideMat.staticFriction = 0.04f;
            slideMat.frictionCombine = PhysicsMaterialCombine.Minimum;
            slideMat.bounciness = 0f;
            EditorUtility.SetDirty(slideMat);

            BoxCollider chassisCollider = truckObj.AddComponent<BoxCollider>();
            chassisCollider.center = new Vector3(0f, 1.55f, 0.2f);
            chassisCollider.size = new Vector3(2.45f, 2.95f, 8.2f);
            chassisCollider.sharedMaterial = slideMat;

            TruckVehicleController truckController = truckObj.AddComponent<TruckVehicleController>();
            TruckAudioManager audioManager = truckObj.AddComponent<TruckAudioManager>();
            truckObj.AddComponent<TruckInput>();

            SerializedObject audioSo = new SerializedObject(audioManager);
            audioSo.FindProperty("m_truckController").objectReferenceValue = truckController;
            audioSo.ApplyModifiedPropertiesWithoutUndo();

            // Build detailed 3D visual hierarchy (all colliders stripped from visual sub-parts)
            Transform visualRoot = new GameObject("Visuals").transform;
            visualRoot.SetParent(truckObj.transform, false);

            // Twin chassis frame rails & crossmembers
            CreateVisualPart(visualRoot, "Rail_Left", PrimitiveType.Cube, new Vector3(0.22f, 0.35f, 8.1f), new Vector3(-0.55f, 0.72f, 0f), matChassis);
            CreateVisualPart(visualRoot, "Rail_Right", PrimitiveType.Cube, new Vector3(0.22f, 0.35f, 8.1f), new Vector3(0.55f, 0.72f, 0f), matChassis);
            CreateVisualPart(visualRoot, "Chassis_Deck", PrimitiveType.Cube, new Vector3(1.55f, 0.16f, 7.6f), new Vector3(0f, 0.92f, -0.1f), matChassis);

            // Cab main body & sleeper high-roof
            CreateVisualPart(visualRoot, "Cab_Lower", PrimitiveType.Cube, new Vector3(2.44f, 1.35f, 2.95f), new Vector3(0f, 1.65f, 2.45f), matCabPaint);
            CreateVisualPart(visualRoot, "Cab_Upper", PrimitiveType.Cube, new Vector3(2.40f, 1.35f, 2.85f), new Vector3(0f, 2.85f, 2.38f), matCabPaint);
            CreateVisualPart(visualRoot, "Cab_RoofSpoiler", PrimitiveType.Cube, new Vector3(2.34f, 0.55f, 1.65f), new Vector3(0f, 3.68f, 1.85f), matCabPaint, Quaternion.Euler(-14f, 0f, 0f));

            // Brazilian gold-silver side accent stripes
            CreateVisualPart(visualRoot, "Stripe_Left", PrimitiveType.Cube, new Vector3(0.04f, 0.16f, 2.88f), new Vector3(-1.225f, 1.85f, 2.45f), matCabAccent);
            CreateVisualPart(visualRoot, "Stripe_Right", PrimitiveType.Cube, new Vector3(0.04f, 0.16f, 2.88f), new Vector3(1.225f, 1.85f, 2.45f), matCabAccent);

            // Windshield & side windows
            CreateVisualPart(visualRoot, "Windshield", PrimitiveType.Cube, new Vector3(2.18f, 0.92f, 0.08f), new Vector3(0f, 2.78f, 3.82f), matGlass, Quaternion.Euler(-7f, 0f, 0f));
            CreateVisualPart(visualRoot, "Window_Left", PrimitiveType.Cube, new Vector3(0.06f, 0.82f, 1.25f), new Vector3(-1.20f, 2.72f, 2.92f), matGlass);
            CreateVisualPart(visualRoot, "Window_Right", PrimitiveType.Cube, new Vector3(0.06f, 0.82f, 1.25f), new Vector3(1.20f, 2.72f, 2.92f), matGlass);
            CreateVisualPart(visualRoot, "SunVisor", PrimitiveType.Cube, new Vector3(2.38f, 0.24f, 0.32f), new Vector3(0f, 3.36f, 3.92f), matGrillDark, Quaternion.Euler(14f, 0f, 0f));

            // Multi-slat dark chrome Scania/Volvo-style front grille
            CreateVisualPart(visualRoot, "Grill_Back", PrimitiveType.Cube, new Vector3(1.88f, 1.12f, 0.10f), new Vector3(0f, 1.68f, 3.92f), matGrillDark);
            for (int slat = 0; slat < 4; slat++)
            {
                float ySlat = 1.28f + slat * 0.24f;
                CreateVisualPart(visualRoot, $"Grill_Slat_{slat}", PrimitiveType.Cube, new Vector3(1.78f, 0.07f, 0.14f), new Vector3(0f, ySlat, 3.96f), matChrome);
            }

            // Heavy steel front bumper + Mercosul license plate + headlights
            CreateVisualPart(visualRoot, "Front_Bumper", PrimitiveType.Cube, new Vector3(2.50f, 0.44f, 0.38f), new Vector3(0f, 0.84f, 4.02f), matChassis);
            CreateVisualPart(visualRoot, "Plate_White", PrimitiveType.Cube, new Vector3(0.46f, 0.15f, 0.04f), new Vector3(0f, 0.78f, 4.22f), matWhiteLine);
            CreateVisualPart(visualRoot, "Plate_BlueStrip", PrimitiveType.Cube, new Vector3(0.46f, 0.04f, 0.045f), new Vector3(0f, 0.84f, 4.225f), matPlateBlue);

            // Headlights + real SpotLights
            CreateVisualPart(visualRoot, "Headlight_L", PrimitiveType.Cube, new Vector3(0.42f, 0.22f, 0.08f), new Vector3(-0.92f, 0.90f, 4.19f), matHeadlight);
            CreateVisualPart(visualRoot, "Headlight_R", PrimitiveType.Cube, new Vector3(0.42f, 0.22f, 0.08f), new Vector3(0.92f, 0.90f, 4.19f), matHeadlight);
            Light spotL = CreateHeadlightSpot(visualRoot, "HeadlightSpot_L", new Vector3(-0.92f, 0.95f, 4.25f));
            Light spotR = CreateHeadlightSpot(visualRoot, "HeadlightSpot_R", new Vector3(0.92f, 0.95f, 4.25f));

            // Top cab amber clearance markers
            CreateVisualPart(visualRoot, "Marker_L", PrimitiveType.Cube, new Vector3(0.18f, 0.09f, 0.09f), new Vector3(-0.95f, 3.55f, 3.72f), matAmberLight);
            CreateVisualPart(visualRoot, "Marker_C", PrimitiveType.Cube, new Vector3(0.24f, 0.09f, 0.09f), new Vector3(0f, 3.58f, 3.72f), matAmberLight);
            CreateVisualPart(visualRoot, "Marker_R", PrimitiveType.Cube, new Vector3(0.18f, 0.09f, 0.09f), new Vector3(0.95f, 3.55f, 3.72f), matAmberLight);

            // Side mirrors
            CreateVisualPart(visualRoot, "MirrorArm_L", PrimitiveType.Cube, new Vector3(0.32f, 0.06f, 0.06f), new Vector3(-1.35f, 2.75f, 3.45f), matChassis);
            CreateVisualPart(visualRoot, "Mirror_L", PrimitiveType.Cube, new Vector3(0.10f, 0.48f, 0.22f), new Vector3(-1.48f, 2.68f, 3.45f), matChassis);
            CreateVisualPart(visualRoot, "MirrorArm_R", PrimitiveType.Cube, new Vector3(0.32f, 0.06f, 0.06f), new Vector3(1.35f, 2.75f, 3.45f), matChassis);
            CreateVisualPart(visualRoot, "Mirror_R", PrimitiveType.Cube, new Vector3(0.10f, 0.48f, 0.22f), new Vector3(1.48f, 2.68f, 3.45f), matChassis);

            // Dual chrome vertical exhaust stacks behind cab
            CreateVisualPart(visualRoot, "Exhaust_L", PrimitiveType.Cylinder, new Vector3(0.16f, 1.55f, 0.16f), new Vector3(-1.05f, 2.45f, 0.78f), matChrome);
            CreateVisualPart(visualRoot, "Exhaust_R", PrimitiveType.Cylinder, new Vector3(0.16f, 1.55f, 0.16f), new Vector3(1.05f, 2.45f, 0.78f), matChrome);

            // Polished aluminum cylindrical diesel fuel tanks
            CreateVisualPart(visualRoot, "FuelTank_L", PrimitiveType.Cylinder, new Vector3(0.68f, 0.95f, 0.68f), new Vector3(-0.98f, 0.78f, 0.0f), matChrome, Quaternion.Euler(90f, 0f, 0f));
            CreateVisualPart(visualRoot, "FuelTank_R", PrimitiveType.Cylinder, new Vector3(0.68f, 0.95f, 0.68f), new Vector3(0.98f, 0.78f, 0.0f), matChrome, Quaternion.Euler(90f, 0f, 0f));

            // Fifth wheel coupling & rear mudguards & brake light bar
            CreateVisualPart(visualRoot, "FifthWheel_Plate", PrimitiveType.Cylinder, new Vector3(1.15f, 0.10f, 1.15f), new Vector3(0f, 1.12f, -2.15f), matChassis);
            CreateVisualPart(visualRoot, "Fender_RearL", PrimitiveType.Cube, new Vector3(0.68f, 0.12f, 2.85f), new Vector3(-1.12f, 1.24f, -2.25f), matCabPaint);
            CreateVisualPart(visualRoot, "Fender_RearR", PrimitiveType.Cube, new Vector3(0.68f, 0.12f, 2.85f), new Vector3(1.12f, 1.24f, -2.25f), matCabPaint);
            CreateVisualPart(visualRoot, "Rear_Bumper", PrimitiveType.Cube, new Vector3(2.38f, 0.28f, 0.22f), new Vector3(0f, 0.68f, -4.05f), matChassis);

            Renderer brakeL = CreateVisualPart(visualRoot, "BrakeLight_L", PrimitiveType.Cube, new Vector3(0.45f, 0.18f, 0.08f), new Vector3(-0.88f, 0.72f, -4.16f), matBrakeLight).GetComponent<Renderer>();
            Renderer brakeR = CreateVisualPart(visualRoot, "BrakeLight_R", PrimitiveType.Cube, new Vector3(0.45f, 0.18f, 0.08f), new Vector3(0.88f, 0.72f, -4.16f), matBrakeLight).GetComponent<Renderer>();

            // Detailed 6x4 Wheels (with rims & hubs)
            Transform wfL = CreateDetailedWheel(visualRoot, "Wheel_FrontL", new Vector3(-1.22f, 0.56f, 2.75f), 0.36f, matTire, matChrome, matChassis);
            Transform wfR = CreateDetailedWheel(visualRoot, "Wheel_FrontR", new Vector3(1.22f, 0.56f, 2.75f), 0.36f, matTire, matChrome, matChassis);
            Transform wr1L = CreateDetailedWheel(visualRoot, "Wheel_Rear1L", new Vector3(-1.18f, 0.56f, -1.55f), 0.52f, matTire, matChrome, matChassis);
            Transform wr1R = CreateDetailedWheel(visualRoot, "Wheel_Rear1R", new Vector3(1.18f, 0.56f, -1.55f), 0.52f, matTire, matChrome, matChassis);
            Transform wr2L = CreateDetailedWheel(visualRoot, "Wheel_Rear2L", new Vector3(-1.18f, 0.56f, -2.95f), 0.52f, matTire, matChrome, matChassis);
            Transform wr2R = CreateDetailedWheel(visualRoot, "Wheel_Rear2R", new Vector3(1.18f, 0.56f, -2.95f), 0.52f, matTire, matChrome, matChassis);

            // Wire wheels & lights to TruckVehicleController
            SerializedObject truckSo = new SerializedObject(truckController);
            SetObjectArray(truckSo.FindProperty("m_frontWheels"), new Object[] { wfL, wfR });
            SetObjectArray(truckSo.FindProperty("m_rearWheels"), new Object[] { wr1L, wr1R, wr2L, wr2R });
            SetObjectArray(truckSo.FindProperty("m_headlights"), new Object[] { spotL, spotR });
            SetObjectArray(truckSo.FindProperty("m_brakeLightRenderers"), new Object[] { brakeL, brakeR });
            truckSo.ApplyModifiedPropertiesWithoutUndo();

            // 4. Main Camera & Smooth Cinematic Camera Controller
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            UnityEngine.Camera cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = UnityEngine.CameraClearFlags.Skybox;
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 650f;
            camObj.AddComponent<UniversalAdditionalCameraData>();
            camObj.AddComponent<AudioListener>();
            TruckCameraController camController = camObj.AddComponent<TruckCameraController>();

            SerializedObject camSo = new SerializedObject(camController);
            camSo.FindProperty("m_target").objectReferenceValue = truckObj.transform;
            camSo.ApplyModifiedPropertiesWithoutUndo();

            // 5. Modern Dark-Glass Mobile Automotive HUD Canvas
            BuildModernHud(truckController, camController, timeManager);

            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            Debug.Log("[TruckBrasil] Realistic MainScene rebuilt with detailed 6x4 truck, PBR BR-116 Serra highway, HDRI skyboxes, and modern mobile HUD!");
        }

        private static void BuildModernHud(TruckVehicleController truck, TruckCameraController camCtrl, TimeOfDayManager todMgr)
        {
            GameObject canvasObj = new GameObject("TruckDashboard_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();
            TruckHudController hud = canvasObj.AddComponent<TruckHudController>();

            Color glassDark = new Color(0.05f, 0.08f, 0.13f, 0.84f);
            Color glassPill = new Color(0.08f, 0.12f, 0.19f, 0.88f);
            Color accentCyan = new Color(0.16f, 0.80f, 0.96f, 1f);
            Color accentAmber = new Color(0.96f, 0.72f, 0.16f, 1f);

            // --- TOP-LEFT ROUTE BADGE ---
            GameObject routePill = CreatePanel(canvasObj.transform, "RouteBadge", glassDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(540f, 58f));
            CreateAccentBar(routePill.transform, accentAmber, true);
            Text distanceText = CreateUiText(routePill.transform, "DistanceText", "BR-116 SERRA DO MAR  |  KM 0.0",
                22, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-16f, 0f));

            // --- TOP-RIGHT ACTION PILLS ---
            Button camBtn = CreatePillButton(canvasObj.transform, "CameraButton", "CAM: PERSEGUICAO", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(245f, 58f), out Text camLbl);
            Button timeBtn = CreatePillButton(canvasObj.transform, "TimeButton", "CLIMA: DIA", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-288f, -24f), new Vector2(190f, 58f), out Text timeLbl);
            Button steerBtn = CreatePillButton(canvasObj.transform, "SteeringButton", "DIR: BOTOES", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-493f, -24f), new Vector2(210f, 58f), out Text steerLbl);
            Button audioBtn = CreatePillButton(canvasObj.transform, "AudioButton", "SOM: ON", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-718f, -24f), new Vector2(150f, 58f), out Text audioLbl);

            // --- BOTTOM-CENTER DIGITAL INSTRUMENT CLUSTER ---
            GameObject cluster = CreatePanel(canvasObj.transform, "InstrumentCluster", glassDark,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(680f, 185f));
            CreateAccentBar(cluster.transform, accentCyan, true);

            // Speedometer (Left-center of cluster)
            Text speedText = CreateUiText(cluster.transform, "SpeedText", "000", 72, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(24f, 34f), new Vector2(210f, -14f));
            CreateUiText(cluster.transform, "SpeedUnit", "KM/H", 18, FontStyle.Bold, accentCyan, TextAnchor.UpperCenter,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 14f), new Vector2(210f, 44f));

            // Center RPM bar + Fuel & Air bars
            GameObject rpmTrack = CreatePanel(cluster.transform, "RpmBarTrack", new Color(0.14f, 0.19f, 0.27f, 1f),
                new Vector2(0.32f, 0.68f), new Vector2(0.76f, 0.80f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            GameObject rpmFillObj = CreatePanel(rpmTrack.transform, "RpmBarFill", accentCyan,
                new Vector2(0f, 0f), new Vector2(0.3f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform rpmFillRt = rpmFillObj.GetComponent<RectTransform>();
            Image rpmFillImg = rpmFillObj.GetComponent<Image>();

            Text rpmText = CreateUiText(cluster.transform, "RpmText", "600 RPM", 20, FontStyle.Bold, new Color(0.85f, 0.92f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0.32f, 0.48f), new Vector2(0.76f, 0.66f), Vector2.zero, Vector2.zero);

            // Fuel mini bar
            Text fuelText = CreateUiText(cluster.transform, "FuelText", "DIESEL 100%", 15, FontStyle.Bold, new Color(0.78f, 0.85f, 0.92f), TextAnchor.MiddleLeft,
                new Vector2(0.32f, 0.28f), new Vector2(0.53f, 0.44f), Vector2.zero, Vector2.zero);
            GameObject fuelTrack = CreatePanel(cluster.transform, "FuelTrack", new Color(0.14f, 0.19f, 0.27f, 1f),
                new Vector2(0.32f, 0.16f), new Vector2(0.52f, 0.24f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform fuelFillRt = CreatePanel(fuelTrack.transform, "FuelFill", new Color(0.18f, 0.78f, 0.45f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero).GetComponent<RectTransform>();

            // Air brake mini bar
            Text airText = CreateUiText(cluster.transform, "AirText", "AR 9.5 BAR", 15, FontStyle.Bold, new Color(0.78f, 0.85f, 0.92f), TextAnchor.MiddleLeft,
                new Vector2(0.55f, 0.28f), new Vector2(0.76f, 0.44f), Vector2.zero, Vector2.zero);
            GameObject airTrack = CreatePanel(cluster.transform, "AirTrack", new Color(0.14f, 0.19f, 0.27f, 1f),
                new Vector2(0.55f, 0.16f), new Vector2(0.76f, 0.24f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform airFillRt = CreatePanel(airTrack.transform, "AirFill", accentAmber,
                new Vector2(0f, 0f), new Vector2(0.95f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero).GetComponent<RectTransform>();

            // Gear display + manual shift buttons (Right side of cluster)
            GameObject gearBox = CreatePanel(cluster.transform, "GearBox", new Color(0.10f, 0.15f, 0.24f, 0.95f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 16f), new Vector2(118f, 92f));
            Text gearText = CreateUiText(gearBox.transform, "GearText", "1", 48, FontStyle.Bold, accentAmber, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0f, 14f), Vector2.zero);
            CreateUiText(gearBox.transform, "GearCaption", "MARCHA", 13, FontStyle.Bold, new Color(0.7f, 0.78f, 0.88f), TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0f, 6f), Vector2.zero);

            Button shiftDownBtn = CreatePillButton(cluster.transform, "ShiftDownBtn", "-", new Color(0.14f, 0.19f, 0.28f, 0.95f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-84f, 14f), new Vector2(56f, 40f), out _);
            Button shiftUpBtn = CreatePillButton(cluster.transform, "ShiftUpBtn", "+", new Color(0.14f, 0.19f, 0.28f, 0.95f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 14f), new Vector2(56f, 40f), out _);

            // --- BOTTOM-LEFT MOBILE STEERING BUTTONS ---
            TouchHoldButton steerLeft = CreateTouchControl(canvasObj.transform, "SteerLeftBtn", "<",
                new Color(0.08f, 0.12f, 0.19f, 0.84f), new Color(0.16f, 0.62f, 0.86f, 0.96f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 36f), new Vector2(165f, 145f), 58);
            TouchHoldButton steerRight = CreateTouchControl(canvasObj.transform, "SteerRightBtn", ">",
                new Color(0.08f, 0.12f, 0.19f, 0.84f), new Color(0.16f, 0.62f, 0.86f, 0.96f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(222f, 36f), new Vector2(165f, 145f), 58);

            // --- BOTTOM-RIGHT MOBILE PEDALS (BRAKE + GAS) ---
            TouchHoldButton brakePedal = CreateTouchControl(canvasObj.transform, "BrakePedalBtn", "FREIO",
                new Color(0.42f, 0.10f, 0.12f, 0.86f), new Color(0.86f, 0.18f, 0.18f, 0.98f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-216f, 36f), new Vector2(165f, 145f), 26);
            TouchHoldButton gasPedal = CreateTouchControl(canvasObj.transform, "GasPedalBtn", "ACELERAR",
                new Color(0.08f, 0.36f, 0.22f, 0.88f), new Color(0.14f, 0.72f, 0.40f, 0.98f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 36f), new Vector2(160f, 215f), 24);

            // Wire every reference in TruckHudController
            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("m_truckController").objectReferenceValue = truck;
            hudSo.FindProperty("m_cameraController").objectReferenceValue = camCtrl;
            hudSo.FindProperty("m_timeOfDayManager").objectReferenceValue = todMgr;
            hudSo.FindProperty("m_speedText").objectReferenceValue = speedText;
            hudSo.FindProperty("m_rpmText").objectReferenceValue = rpmText;
            hudSo.FindProperty("m_gearText").objectReferenceValue = gearText;
            hudSo.FindProperty("m_distanceText").objectReferenceValue = distanceText;
            hudSo.FindProperty("m_fuelText").objectReferenceValue = fuelText;
            hudSo.FindProperty("m_airText").objectReferenceValue = airText;
            hudSo.FindProperty("m_rpmBarFill").objectReferenceValue = rpmFillRt;
            hudSo.FindProperty("m_rpmBarImage").objectReferenceValue = rpmFillImg;
            hudSo.FindProperty("m_fuelBarFill").objectReferenceValue = fuelFillRt;
            hudSo.FindProperty("m_airBarFill").objectReferenceValue = airFillRt;
            hudSo.FindProperty("m_cameraButton").objectReferenceValue = camBtn;
            hudSo.FindProperty("m_timeButton").objectReferenceValue = timeBtn;
            hudSo.FindProperty("m_steeringModeButton").objectReferenceValue = steerBtn;
            hudSo.FindProperty("m_audioButton").objectReferenceValue = audioBtn;
            hudSo.FindProperty("m_cameraButtonLabel").objectReferenceValue = camLbl;
            hudSo.FindProperty("m_timeButtonLabel").objectReferenceValue = timeLbl;
            hudSo.FindProperty("m_steeringButtonLabel").objectReferenceValue = steerLbl;
            hudSo.FindProperty("m_audioButtonLabel").objectReferenceValue = audioLbl;
            hudSo.FindProperty("m_steerLeftButton").objectReferenceValue = steerLeft;
            hudSo.FindProperty("m_steerRightButton").objectReferenceValue = steerRight;
            hudSo.FindProperty("m_gasPedalButton").objectReferenceValue = gasPedal;
            hudSo.FindProperty("m_brakePedalButton").objectReferenceValue = brakePedal;
            hudSo.FindProperty("m_shiftUpButton").objectReferenceValue = shiftUpBtn;
            hudSo.FindProperty("m_shiftDownButton").objectReferenceValue = shiftDownBtn;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureUrpPipelineConfigured()
        {
            const string rendererPath = "Assets/Settings/TruckBrasil_URP_Renderer.asset";
            const string assetPath = "Assets/Settings/TruckBrasil_URP_Asset.asset";

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, assetPath);
            }

            urpAsset.supportsHDR = true;
            urpAsset.msaaSampleCount = 4;
            urpAsset.shadowDistance = 150f;
            urpAsset.shadowCascadeCount = 2;
            EditorUtility.SetDirty(urpAsset);
            EditorUtility.SetDirty(rendererData);

            GraphicsSettings.defaultRenderPipeline = urpAsset;

            int originalQuality = QualitySettings.GetQualityLevel();
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urpAsset;
            }
            QualitySettings.SetQualityLevel(originalQuality, false);
            AssetDatabase.SaveAssets();
        }

        private static Material CreateUrpMat(string assetName, Color color, float metallic, float smoothness)
        {
            string path = $"{MaterialsDir}/{assetName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveUrpMat(string assetName, Color baseColor, Color emissionColor)
        {
            Material mat = CreateUrpMat(assetName, baseColor, 0.1f, 0.85f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateTexturedUrpMat(string assetName, Color tint, float metallic, float smoothness, string diffPath, string normalPath, Vector2 tiling)
        {
            Material mat = CreateUrpMat(assetName, tint, metallic, smoothness);
            Texture2D diffTex = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
            Texture2D normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (diffTex != null)
            {
                mat.SetTexture("_BaseMap", diffTex);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (normTex != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normTex);
                mat.SetFloat("_BumpScale", 0.7f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateSkyboxMat(string assetName, string hdriPath, float exposure)
        {
            string path = $"{MaterialsDir}/{assetName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader panoShader = Shader.Find("Skybox/Panoramic");
            if (panoShader == null) panoShader = Shader.Find("Skybox/Procedural");
            if (mat == null)
            {
                mat = new Material(panoShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = panoShader;
            }

            Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(hdriPath);
            if (tex != null && mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Exposure"))
            {
                mat.SetFloat("_Exposure", exposure);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateVisualPart(Transform parent, string name, PrimitiveType type, Vector3 scale, Vector3 localPos, Material mat, Quaternion? localRot = null)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            if (localRot.HasValue) obj.transform.localRotation = localRot.Value;
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            return obj;
        }

        private static Transform CreateDetailedWheel(Transform parent, string name, Vector3 localPos, float width, Material tireMat, Material rimMat, Material hubMat)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPos;

            CreateVisualPart(pivot.transform, "Tire", PrimitiveType.Cylinder, new Vector3(1.06f, width * 0.5f, 1.06f), Vector3.zero, tireMat, Quaternion.Euler(0f, 0f, 90f));
            CreateVisualPart(pivot.transform, "Rim", PrimitiveType.Cylinder, new Vector3(0.62f, width * 0.53f, 0.62f), Vector3.zero, rimMat, Quaternion.Euler(0f, 0f, 90f));
            CreateVisualPart(pivot.transform, "Hub", PrimitiveType.Cylinder, new Vector3(0.28f, width * 0.57f, 0.28f), Vector3.zero, hubMat, Quaternion.Euler(0f, 0f, 90f));

            return pivot.transform;
        }

        private static Light CreateHeadlightSpot(Transform parent, string name, Vector3 localPos)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            Light spot = obj.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 65f;
            spot.spotAngle = 62f;
            spot.intensity = 6f;
            spot.color = new Color(1f, 0.95f, 0.82f);
            spot.enabled = false;
            return spot;
        }

        private static void SetObjectArray(SerializedProperty prop, Object[] values)
        {
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static GameObject CreatePanel(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            Image img = obj.AddComponent<Image>();
            img.color = color;
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return obj;
        }

        private static void CreateAccentBar(Transform parent, Color color, bool top)
        {
            GameObject bar = new GameObject("AccentBar");
            bar.transform.SetParent(parent, false);
            bar.AddComponent<Image>().color = color;
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = top ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
            rt.anchorMax = top ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 4f);
        }

        private static Text CreateUiText(Transform parent, string name, string content, int fontSize, FontStyle style, Color color, TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            Text text = obj.AddComponent<Text>();
            text.font = s_uiFont;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return text;
        }

        private static Button CreatePillButton(Transform parent, string name, string label, Color bgColor, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, out Text labelText)
        {
            GameObject obj = CreatePanel(parent, name, bgColor, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            Button btn = obj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.2f, 1f);
            cb.pressedColor = new Color(0.75f, 0.85f, 1f, 1f);
            btn.colors = cb;

            labelText = CreateUiText(obj.transform, "Label", label, 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return btn;
        }

        private static TouchHoldButton CreateTouchControl(Transform parent, string name, string label, Color normalColor, Color pressedColor, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, int fontSize)
        {
            GameObject obj = CreatePanel(parent, name, normalColor, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            CreateAccentBar(obj.transform, pressedColor, true);
            CreateUiText(obj.transform, "Label", label, fontSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            TouchHoldButton hold = obj.AddComponent<TouchHoldButton>();
            hold.ConfigureColors(obj.GetComponent<Image>(), normalColor, pressedColor);
            return hold;
        }
    }
}
#endif
