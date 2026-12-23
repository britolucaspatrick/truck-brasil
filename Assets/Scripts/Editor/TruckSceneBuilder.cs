#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TruckBrasil.Core;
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
            Material matTrailerWhite = CreateUrpMat("Trailer_WhiteMetallic", new Color(0.92f, 0.93f, 0.95f), 0.28f, 0.72f);
            Material matBrazilGreen = CreateUrpMat("Trailer_BrazilGreen", new Color(0.04f, 0.52f, 0.24f), 0.35f, 0.65f);
            Material matDashDark = CreateUrpMat("Truck_DashInterior", new Color(0.10f, 0.11f, 0.13f), 0.15f, 0.30f);
            Material matDashGlow = CreateEmissiveUrpMat("Truck_DashGlow", new Color(0.12f, 0.78f, 0.96f), new Color(0.12f, 0.78f, 0.96f) * 1.4f);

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

            // 2. 100% BR-101 Continuous World (Floating Origin + 400m Chunk Streamer + Freight Manager + AI Traffic)
            GameObject originObj = new GameObject("FloatingOriginShifter");
            originObj.AddComponent<FloatingOriginShifter>();

            GameObject streamerObj = new GameObject("BR101_ChunkStreamer");
            BR101ChunkStreamer chunkStreamer = streamerObj.AddComponent<BR101ChunkStreamer>();
            SerializedObject hwSo = new SerializedObject(chunkStreamer);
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

            GameObject freightObj = new GameObject("BR101_FreightManager");
            BR101FreightManager freightManager = freightObj.AddComponent<BR101FreightManager>();

            // 2b. Procedural Brazilian Highway AI Traffic (streams along 100% of BR-101)
            GameObject trafficObj = new GameObject("Highway_AI_Traffic");
            HighwayTrafficManager trafficMgr = trafficObj.AddComponent<HighwayTrafficManager>();
            SerializedObject trSo = new SerializedObject(trafficMgr);
            trSo.FindProperty("m_glassMaterial").objectReferenceValue = matGlass;
            trSo.FindProperty("m_tireMaterial").objectReferenceValue = matTire;
            trSo.FindProperty("m_headlightMaterial").objectReferenceValue = matHeadlight;
            trSo.FindProperty("m_taillightMaterial").objectReferenceValue = matBrakeLight;
            trSo.ApplyModifiedPropertiesWithoutUndo();

            // 3. Detailed 6x4 Brazilian Cabover Heavy Truck
            GameObject truckObj = new GameObject("Truck_Cabover_6x4");
            truckObj.transform.position = new Vector3(2.8f, 4.55f, 25f); // Right lane at BR-101 KM 0 starting elevation
            Rigidbody rb = truckObj.AddComponent<Rigidbody>();
            rb.mass = 14500f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Single clean compound BoxCollider on root for smooth, non-jittery driving
            string physPath = $"{MaterialsDir}/TruckSlidePhys.asset";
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

            // Cab main lower body + open-cockpit upper cab walls (so Cab camera sees cleanly out the windshield!)
            CreateVisualPart(visualRoot, "Cab_Lower", PrimitiveType.Cube, new Vector3(2.44f, 1.35f, 2.95f), new Vector3(0f, 1.65f, 2.45f), matCabPaint);
            // Back sleeper wall & roof panel
            CreateVisualPart(visualRoot, "Cab_BackWall", PrimitiveType.Cube, new Vector3(2.40f, 1.40f, 0.75f), new Vector3(0f, 2.86f, 1.35f), matCabPaint);
            CreateVisualPart(visualRoot, "Cab_Roof", PrimitiveType.Cube, new Vector3(2.40f, 0.16f, 2.85f), new Vector3(0f, 3.50f, 2.38f), matCabPaint);
            // Left & right A-pillars + upper door frames
            CreateVisualPart(visualRoot, "Cab_Pillar_FL", PrimitiveType.Cube, new Vector3(0.16f, 1.28f, 0.18f), new Vector3(-1.12f, 2.86f, 3.74f), matCabPaint);
            CreateVisualPart(visualRoot, "Cab_Pillar_FR", PrimitiveType.Cube, new Vector3(0.16f, 1.28f, 0.18f), new Vector3(1.12f, 2.86f, 3.74f), matCabPaint);
            CreateVisualPart(visualRoot, "Cab_SideRear_L", PrimitiveType.Cube, new Vector3(0.14f, 1.28f, 1.05f), new Vector3(-1.14f, 2.86f, 1.95f), matCabPaint);
            CreateVisualPart(visualRoot, "Cab_SideRear_R", PrimitiveType.Cube, new Vector3(0.14f, 1.28f, 1.05f), new Vector3(1.14f, 2.86f, 1.95f), matCabPaint);
            CreateVisualPart(visualRoot, "Cab_RoofSpoiler", PrimitiveType.Cube, new Vector3(2.34f, 0.55f, 1.65f), new Vector3(0f, 3.72f, 1.85f), matCabPaint, Quaternion.Euler(-14f, 0f, 0f));

            // Detailed 3D Cab Cockpit Interior (visible in CameraMode.Cab!)
            CreateVisualPart(visualRoot, "Interior_Dashboard", PrimitiveType.Cube, new Vector3(2.16f, 0.42f, 0.65f), new Vector3(0f, 2.28f, 3.45f), matDashDark);
            CreateVisualPart(visualRoot, "Interior_GaugeScreen", PrimitiveType.Cube, new Vector3(0.55f, 0.18f, 0.04f), new Vector3(-0.52f, 2.48f, 3.24f), matDashGlow, Quaternion.Euler(-18f, 0f, 0f));
            CreateVisualPart(visualRoot, "Interior_CenterConsole", PrimitiveType.Cube, new Vector3(0.45f, 0.35f, 0.48f), new Vector3(0.08f, 2.25f, 3.32f), matGrillDark);
            CreateVisualPart(visualRoot, "Interior_SteerColumn", PrimitiveType.Cylinder, new Vector3(0.11f, 0.30f, 0.11f), new Vector3(-0.52f, 2.34f, 3.16f), matChassis, Quaternion.Euler(64f, 0f, 0f));

            // Animated 3D Steering Wheel (rotates with player steering!)
            GameObject steerWheelPivot = new GameObject("SteeringWheel_Pivot");
            steerWheelPivot.transform.SetParent(visualRoot, false);
            steerWheelPivot.transform.localPosition = new Vector3(-0.52f, 2.44f, 3.04f);
            steerWheelPivot.transform.localRotation = Quaternion.Euler(26f, 0f, 0f);
            CreateVisualPart(steerWheelPivot.transform, "Wheel_Hub", PrimitiveType.Cylinder, new Vector3(0.14f, 0.04f, 0.14f), Vector3.zero, matDashDark, Quaternion.Euler(90f, 0f, 0f));
            CreateVisualPart(steerWheelPivot.transform, "Wheel_SpokeH", PrimitiveType.Cube, new Vector3(0.42f, 0.045f, 0.03f), Vector3.zero, matChrome);
            CreateVisualPart(steerWheelPivot.transform, "Wheel_SpokeV", PrimitiveType.Cube, new Vector3(0.045f, 0.22f, 0.03f), new Vector3(0f, -0.10f, 0f), matChrome);
            // Octagonal steering rim segments
            for (int seg = 0; seg < 8; seg++)
            {
                float ang = seg * 45f;
                float rad = ang * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 0.22f, Mathf.Sin(rad) * 0.22f, 0f);
                CreateVisualPart(steerWheelPivot.transform, $"Rim_{seg}", PrimitiveType.Cube, new Vector3(0.045f, 0.19f, 0.045f), pos, matDashDark, Quaternion.Euler(0f, 0f, ang));
            }

            // Brazilian gold-silver side accent stripes
            CreateVisualPart(visualRoot, "Stripe_Left", PrimitiveType.Cube, new Vector3(0.04f, 0.16f, 2.88f), new Vector3(-1.225f, 1.85f, 2.45f), matCabAccent);
            CreateVisualPart(visualRoot, "Stripe_Right", PrimitiveType.Cube, new Vector3(0.04f, 0.16f, 2.88f), new Vector3(1.225f, 1.85f, 2.45f), matCabAccent);

            // Roof air horns + sun visor (clear windshield opening so Cab view has unobstructed road visibility)
            CreateVisualPart(visualRoot, "AirHorn_L", PrimitiveType.Cylinder, new Vector3(0.10f, 0.35f, 0.10f), new Vector3(-0.72f, 3.64f, 3.35f), matChrome, Quaternion.Euler(90f, 0f, 0f));
            CreateVisualPart(visualRoot, "AirHorn_R", PrimitiveType.Cylinder, new Vector3(0.10f, 0.35f, 0.10f), new Vector3(0.72f, 3.64f, 3.35f), matChrome, Quaternion.Euler(90f, 0f, 0f));
            CreateVisualPart(visualRoot, "SunVisor", PrimitiveType.Cube, new Vector3(2.38f, 0.22f, 0.32f), new Vector3(0f, 3.44f, 3.92f), matGrillDark, Quaternion.Euler(14f, 0f, 0f));

            // Multi-slat dark chrome heavy cabover front grille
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

            // 3b. Articulated 3-Axle Brazilian Semi-Trailer (Carreta Baú) coupled to Fifth Wheel
            GameObject trailerObj = new GameObject("Trailer_Bau_3Eixos");
            trailerObj.transform.position = truckObj.transform.position + new Vector3(0f, 0f, -7.25f);
            Rigidbody trailerRb = trailerObj.AddComponent<Rigidbody>();
            trailerRb.mass = 6500f;
            trailerRb.linearDamping = 0.05f;
            trailerRb.angularDamping = 2.5f;
            trailerRb.interpolation = RigidbodyInterpolation.Interpolate;
            trailerRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            trailerRb.constraints = RigidbodyConstraints.FreezeRotationZ;

            BoxCollider trailerCollider = trailerObj.AddComponent<BoxCollider>();
            trailerCollider.center = new Vector3(0f, 1.98f, 0f);
            trailerCollider.size = new Vector3(2.50f, 3.88f, 11.4f);
            trailerCollider.sharedMaterial = slideMat;

            // Articulated Fifth-Wheel Hinge (free Y-axis yaw for realistic turns!)
            ConfigurableJoint hitch = trailerObj.AddComponent<ConfigurableJoint>();
            hitch.connectedBody = rb;
            hitch.autoConfigureConnectedAnchor = false;
            hitch.anchor = new Vector3(0f, 1.15f, 5.10f);
            hitch.connectedAnchor = new Vector3(0f, 1.15f, -2.15f);
            hitch.xMotion = ConfigurableJointMotion.Locked;
            hitch.yMotion = ConfigurableJointMotion.Locked;
            hitch.zMotion = ConfigurableJointMotion.Locked;
            hitch.angularXMotion = ConfigurableJointMotion.Limited;
            hitch.angularYMotion = ConfigurableJointMotion.Limited;
            hitch.angularZMotion = ConfigurableJointMotion.Locked;
            SoftJointLimit yawLimit = new SoftJointLimit { limit = 68f };
            hitch.angularYLimit = yawLimit;
            SoftJointLimit pitchLimit = new SoftJointLimit { limit = 12f };
            hitch.lowAngularXLimit = new SoftJointLimit { limit = -12f };
            hitch.highAngularXLimit = pitchLimit;
            hitch.enableCollision = false;

            Transform tVis = new GameObject("TrailerVisuals").transform;
            tVis.SetParent(trailerObj.transform, false);

            // Trailer chassis frame & white metallic cargo box
            CreateVisualPart(tVis, "Trailer_Chassis", PrimitiveType.Cube, new Vector3(1.85f, 0.34f, 11.2f), new Vector3(0f, 1.12f, 0f), matChassis);
            CreateVisualPart(tVis, "Trailer_CargoBox", PrimitiveType.Cube, new Vector3(2.52f, 2.75f, 11.4f), new Vector3(0f, 2.66f, 0f), matTrailerWhite);
            // Brazilian Green / Gold / Blue side livery stripes
            CreateVisualPart(tVis, "Livery_Green_L", PrimitiveType.Cube, new Vector3(0.04f, 0.24f, 10.8f), new Vector3(-1.265f, 2.45f, 0f), matBrazilGreen);
            CreateVisualPart(tVis, "Livery_Gold_L", PrimitiveType.Cube, new Vector3(0.04f, 0.14f, 10.8f), new Vector3(-1.265f, 2.22f, 0f), matCabAccent);
            CreateVisualPart(tVis, "Livery_Blue_L", PrimitiveType.Cube, new Vector3(0.04f, 0.18f, 10.8f), new Vector3(-1.265f, 2.02f, 0f), matCabPaint);
            CreateVisualPart(tVis, "Livery_Green_R", PrimitiveType.Cube, new Vector3(0.04f, 0.24f, 10.8f), new Vector3(1.265f, 2.45f, 0f), matBrazilGreen);
            CreateVisualPart(tVis, "Livery_Gold_R", PrimitiveType.Cube, new Vector3(0.04f, 0.14f, 10.8f), new Vector3(1.265f, 2.22f, 0f), matCabAccent);
            CreateVisualPart(tVis, "Livery_Blue_R", PrimitiveType.Cube, new Vector3(0.04f, 0.18f, 10.8f), new Vector3(1.265f, 2.02f, 0f), matCabPaint);

            // Rear doors chrome locking bars, reflective safety bumper, side underrun bars, landing legs
            CreateVisualPart(tVis, "RearDoor_Bar1", PrimitiveType.Cylinder, new Vector3(0.05f, 1.32f, 0.05f), new Vector3(-0.35f, 2.66f, -5.73f), matChrome);
            CreateVisualPart(tVis, "RearDoor_Bar2", PrimitiveType.Cylinder, new Vector3(0.05f, 1.32f, 0.05f), new Vector3(0.35f, 2.66f, -5.73f), matChrome);
            CreateVisualPart(tVis, "SideGuard_L", PrimitiveType.Cube, new Vector3(0.08f, 0.28f, 4.6f), new Vector3(-1.20f, 0.78f, 0.8f), matChrome);
            CreateVisualPart(tVis, "SideGuard_R", PrimitiveType.Cube, new Vector3(0.08f, 0.28f, 4.6f), new Vector3(1.20f, 0.78f, 0.8f), matChrome);
            CreateVisualPart(tVis, "LandingLeg_L", PrimitiveType.Cube, new Vector3(0.14f, 0.65f, 0.14f), new Vector3(-0.92f, 0.82f, 3.6f), matChassis);
            CreateVisualPart(tVis, "LandingLeg_R", PrimitiveType.Cube, new Vector3(0.14f, 0.65f, 0.14f), new Vector3(0.92f, 0.82f, 3.6f), matChassis);
            CreateVisualPart(tVis, "Trailer_RearBumper", PrimitiveType.Cube, new Vector3(2.44f, 0.22f, 0.16f), new Vector3(0f, 0.62f, -5.74f), matWhiteLine);
            CreateVisualPart(tVis, "Trailer_TopMarker_L", PrimitiveType.Cube, new Vector3(0.16f, 0.10f, 0.08f), new Vector3(-1.12f, 3.92f, -5.72f), matBrakeLight);
            CreateVisualPart(tVis, "Trailer_TopMarker_R", PrimitiveType.Cube, new Vector3(0.16f, 0.10f, 0.08f), new Vector3(1.12f, 3.92f, -5.72f), matBrakeLight);

            Renderer tBrakeL = CreateVisualPart(tVis, "Trailer_BrakeL", PrimitiveType.Cube, new Vector3(0.46f, 0.18f, 0.08f), new Vector3(-0.92f, 0.96f, -5.73f), matBrakeLight).GetComponent<Renderer>();
            Renderer tBrakeR = CreateVisualPart(tVis, "Trailer_BrakeR", PrimitiveType.Cube, new Vector3(0.46f, 0.18f, 0.08f), new Vector3(0.92f, 0.96f, -5.73f), matBrakeLight).GetComponent<Renderer>();

            // 3 Rear Trailer Axles (6 detailed wheels)
            Transform tw1L = CreateDetailedWheel(tVis, "TrailerWheel_1L", new Vector3(-1.18f, 0.56f, -2.35f), 0.50f, matTire, matChrome, matChassis);
            Transform tw1R = CreateDetailedWheel(tVis, "TrailerWheel_1R", new Vector3(1.18f, 0.56f, -2.35f), 0.50f, matTire, matChrome, matChassis);
            Transform tw2L = CreateDetailedWheel(tVis, "TrailerWheel_2L", new Vector3(-1.18f, 0.56f, -3.65f), 0.50f, matTire, matChrome, matChassis);
            Transform tw2R = CreateDetailedWheel(tVis, "TrailerWheel_2R", new Vector3(1.18f, 0.56f, -3.65f), 0.50f, matTire, matChrome, matChassis);
            Transform tw3L = CreateDetailedWheel(tVis, "TrailerWheel_3L", new Vector3(-1.18f, 0.56f, -4.95f), 0.50f, matTire, matChrome, matChassis);
            Transform tw3R = CreateDetailedWheel(tVis, "TrailerWheel_3R", new Vector3(1.18f, 0.56f, -4.95f), 0.50f, matTire, matChrome, matChassis);

            // Wire wheels, steering wheel & lights to TruckVehicleController
            SerializedObject truckSo = new SerializedObject(truckController);
            SetObjectArray(truckSo.FindProperty("m_frontWheels"), new Object[] { wfL, wfR });
            SetObjectArray(truckSo.FindProperty("m_rearWheels"), new Object[] { wr1L, wr1R, wr2L, wr2R });
            SetObjectArray(truckSo.FindProperty("m_trailerWheels"), new Object[] { tw1L, tw1R, tw2L, tw2R, tw3L, tw3R });
            truckSo.FindProperty("m_steeringWheelVisual").objectReferenceValue = steerWheelPivot.transform;
            SetObjectArray(truckSo.FindProperty("m_headlights"), new Object[] { spotL, spotR });
            SetObjectArray(truckSo.FindProperty("m_brakeLightRenderers"), new Object[] { brakeL, brakeR, tBrakeL, tBrakeR });
            truckSo.ApplyModifiedPropertiesWithoutUndo();

            // 4. Main Camera & Smooth Cinematic Camera Controller
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            UnityEngine.Camera cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = UnityEngine.CameraClearFlags.Skybox;
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 2500f;
            camObj.AddComponent<UniversalAdditionalCameraData>();
            camObj.AddComponent<AudioListener>();
            TruckCameraController camController = camObj.AddComponent<TruckCameraController>();

            SerializedObject camSo = new SerializedObject(camController);
            camSo.FindProperty("m_target").objectReferenceValue = truckObj.transform;
            camSo.ApplyModifiedPropertiesWithoutUndo();

            // 4b. Top-Down Orthographic Minimap Camera (renders real-time satellite/3D GPS view)
            GameObject minimapCamObj = new GameObject("Minimap_Camera");
            UnityEngine.Camera minimapCam = minimapCamObj.AddComponent<UnityEngine.Camera>();
            minimapCam.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
            minimapCam.backgroundColor = new Color(0.05f, 0.09f, 0.14f, 1f);
            minimapCam.orthographic = true;
            minimapCam.orthographicSize = 115f;
            minimapCam.nearClipPlane = 1f;
            minimapCam.farClipPlane = 2000f;
            minimapCam.depth = -10f;
            minimapCamObj.AddComponent<UniversalAdditionalCameraData>();
            minimapCamObj.transform.position = new Vector3(0f, 260f, 0f);
            minimapCamObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            // 5. Modern Dark-Glass Mobile Automotive HUD Canvas + 12-State BR-101 GPS Minimap
            BuildModernHud(truckController, camController, timeManager, chunkStreamer, freightManager, minimapCam);

            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            Debug.Log("[TruckBrasil] Realistic MainScene rebuilt with detailed 6x4 truck, PBR BR-116 Serra highway, HDRI skyboxes, and modern mobile HUD!");
        }

        private static void BuildModernHud(TruckVehicleController truck, TruckCameraController camCtrl, TimeOfDayManager todMgr, BR101ChunkStreamer chunkStreamer, BR101FreightManager freightMgr, UnityEngine.Camera minimapCam)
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

            // --- TOP-LEFT ROUTE & FREIGHT BADGE ---
            GameObject routePill = CreatePanel(canvasObj.transform, "RouteBadge", glassDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(640f, 76f));
            CreateAccentBar(routePill.transform, accentAmber, true);
            Text distanceText = CreateUiText(routePill.transform, "DistanceText", "BR-101 KM 0  |  RN - TOUROS (MARCO ZERO)",
                20, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(18f, 6f), new Vector2(-14f, -10f));
            Text freightText = CreateUiText(routePill.transform, "FreightText", "R$ 2.500  |  CARGA DE CAFE -> NATAL (RN) (85 KM)",
                15, FontStyle.Bold, accentCyan, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(18f, 8f), new Vector2(-14f, -6f));

            // --- TOP-RIGHT ACTION PILLS + SETTINGS GEAR ICON ---
            Button settingsBtn = CreateGearIconButton(canvasObj.transform, "SettingsButton", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(58f, 58f),
                accentCyan, Color.white);
            Button camBtn = CreatePillButton(canvasObj.transform, "CameraButton", "CAM: PERSEGUICAO", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-102f, -24f), new Vector2(245f, 58f), out Text camLbl);
            Button timeBtn = CreatePillButton(canvasObj.transform, "TimeButton", "CLIMA: DIA", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-362f, -24f), new Vector2(190f, 58f), out Text timeLbl);
            Button steerBtn = CreatePillButton(canvasObj.transform, "SteeringButton", "DIR: BOTOES", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-567f, -24f), new Vector2(210f, 58f), out Text steerLbl);
            Button audioBtn = CreatePillButton(canvasObj.transform, "AudioButton", "SOM: ON", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-792f, -24f), new Vector2(150f, 58f), out Text audioLbl);
            Button routeBtn = CreatePillButton(canvasObj.transform, "RouteButton", "UF: RN", glassPill,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-957f, -24f), new Vector2(135f, 58f), out Text routeLbl);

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

            // --- MINIMAP WIDGET (directly below the current route & freight badge) ---
            GameObject minimapFrame = CreatePanel(canvasObj.transform, "MinimapWidget", glassDark,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -110f), new Vector2(280f, 224f));
            CreateAccentBar(minimapFrame.transform, accentCyan, true);
            Button minimapBtn = minimapFrame.AddComponent<Button>();

            GameObject minimapImgObj = new GameObject("MinimapRawImage");
            minimapImgObj.transform.SetParent(minimapFrame.transform, false);
            RawImage minimapRawImg = minimapImgObj.AddComponent<RawImage>();
            minimapRawImg.raycastTarget = false;
            RectTransform minimapImgRt = minimapImgObj.GetComponent<RectTransform>();
            minimapImgRt.anchorMin = Vector2.zero;
            minimapImgRt.anchorMax = Vector2.one;
            minimapImgRt.offsetMin = new Vector2(6f, 30f);
            minimapImgRt.offsetMax = new Vector2(-6f, -30f);

            Text minimapCompassText = CreateUiText(minimapFrame.transform, "MinimapCompass", "GPS  N  (000°)", 14, FontStyle.Bold, accentCyan, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -28f), new Vector2(-6f, -4f));
            CreateUiText(minimapFrame.transform, "MinimapHint", "TOQUE PARA EXPANDIR", 13, FontStyle.Bold, new Color(0.85f, 0.92f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(6f, 4f), new Vector2(-6f, 28f));

            RectTransform minimapArrowRt = CreateGpsArrowMarker(minimapImgObj.transform, "PlayerArrow", 20f, accentAmber);

            // --- FULL-SCREEN EXPANDED DETAILED MAP OVERLAY ---
            GameObject expandedOverlay = CreatePanel(canvasObj.transform, "ExpandedMapOverlay", new Color(0.03f, 0.05f, 0.09f, 0.95f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject expandedMapContainer = CreatePanel(expandedOverlay.transform, "ExpandedMapFrame", new Color(0.06f, 0.10f, 0.15f, 1f),
                new Vector2(0.03f, 0.21f), new Vector2(0.97f, 0.87f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CreateAccentBar(expandedMapContainer.transform, accentCyan, true);

            GameObject expandedRawObj = new GameObject("ExpandedMapRawImage");
            expandedRawObj.transform.SetParent(expandedMapContainer.transform, false);
            RawImage expandedRawImg = expandedRawObj.AddComponent<RawImage>();
            expandedRawImg.raycastTarget = false;
            RectTransform expandedRawRt = expandedRawObj.GetComponent<RectTransform>();
            expandedRawRt.anchorMin = Vector2.zero;
            expandedRawRt.anchorMax = Vector2.one;
            expandedRawRt.offsetMin = new Vector2(6f, 6f);
            expandedRawRt.offsetMax = new Vector2(-6f, -6f);

            RectTransform expandedArrowRt = CreateGpsArrowMarker(expandedRawObj.transform, "ExpandedPlayerArrow", 32f, accentAmber);

            // Top bar of expanded map
            GameObject expTopBar = CreatePanel(expandedOverlay.transform, "ExpandedTopBar", glassDark,
                new Vector2(0.03f, 0.89f), new Vector2(0.97f, 0.97f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CreateAccentBar(expTopBar.transform, accentAmber, true);
            Text expandedTitleText = CreateUiText(expTopBar.transform, "ExpandedTitle", "BR-101 COMPLETA (4.650 KM)  |  RN - TOUROS", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-180f, 0f));

            Button closeExpandedBtn = CreatePillButton(expTopBar.transform, "CloseExpandedMapBtn", "FECHAR (X)", new Color(0.62f, 0.14f, 0.16f, 0.96f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(146f, 54f), out _);

            // 12-State Direct Teleport Bar along BR-101 (RN -> RS)
            GameObject statesBar = CreatePanel(expandedOverlay.transform, "StatesJumpBar", glassDark,
                new Vector2(0.03f, 0.125f), new Vector2(0.97f, 0.195f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            string[] stateCodes = { "RN", "PB", "PE", "AL", "SE", "BA", "ES", "RJ", "SP", "PR", "SC", "RS" };
            Object[] stateBtns = new Object[stateCodes.Length];
            float stepAnchor = 1f / stateCodes.Length;
            for (int i = 0; i < stateCodes.Length; i++)
            {
                GameObject sBtnObj = new GameObject($"Jump_{stateCodes[i]}");
                sBtnObj.transform.SetParent(statesBar.transform, false);
                Image sImg = sBtnObj.AddComponent<Image>();
                sImg.color = (i < 6) ? new Color(0.52f, 0.34f, 0.12f, 0.92f)
                           : (i < 9) ? new Color(0.10f, 0.36f, 0.56f, 0.92f)
                                     : new Color(0.10f, 0.42f, 0.24f, 0.92f);
                Button sBtn = sBtnObj.AddComponent<Button>();
                RectTransform sRt = sBtnObj.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(i * stepAnchor, 0f);
                sRt.anchorMax = new Vector2((i + 1) * stepAnchor, 1f);
                sRt.offsetMin = new Vector2(4f, 6f);
                sRt.offsetMax = new Vector2(-4f, -6f);
                CreateUiText(sBtnObj.transform, "Label", stateCodes[i], 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                stateBtns[i] = sBtn;
            }

            // Zoom +/- buttons on right side of expanded map
            Button zoomInBtn = CreatePillButton(expandedMapContainer.transform, "MapZoomInBtn", "+", glassDark,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 44f), new Vector2(68f, 68f), out _);
            Button zoomOutBtn = CreatePillButton(expandedMapContainer.transform, "MapZoomOutBtn", "-", glassDark,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, -44f), new Vector2(68f, 68f), out _);

            // Bottom detailed telemetry bar of expanded map
            GameObject expBottomBar = CreatePanel(expandedOverlay.transform, "ExpandedBottomBar", glassDark,
                new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.115f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Text expandedCoordsText = CreateUiText(expBottomBar.transform, "ExpandedCoords", "GPS: -22.8712, -43.1538  |  ALT: 45m  |  RUMO: L (086°)", 18, FontStyle.Bold, accentCyan, TextAnchor.UpperCenter,
                Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -8f));
            Text expandedStatsText = CreateUiText(expBottomBar.transform, "ExpandedStats", "VEL: 0 km/h  |  MARCHA: 1  |  PERCORRIDO: 0.0 km  |  DIESEL: 100%", 18, FontStyle.Bold, Color.white, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -4f));
            expandedOverlay.SetActive(false);

            // Wire TruckMinimapController
            TruckMinimapController minimapCtrl = canvasObj.AddComponent<TruckMinimapController>();
            SerializedObject mmSo = new SerializedObject(minimapCtrl);
            mmSo.FindProperty("m_minimapCamera").objectReferenceValue = minimapCam;
            mmSo.FindProperty("m_truckTarget").objectReferenceValue = truck.transform;
            mmSo.FindProperty("m_truckController").objectReferenceValue = truck;
            mmSo.FindProperty("m_chunkStreamer").objectReferenceValue = chunkStreamer;
            mmSo.FindProperty("m_freightManager").objectReferenceValue = freightMgr;
            mmSo.FindProperty("m_minimapRawImage").objectReferenceValue = minimapRawImg;
            mmSo.FindProperty("m_minimapExpandButton").objectReferenceValue = minimapBtn;
            mmSo.FindProperty("m_minimapPlayerArrow").objectReferenceValue = minimapArrowRt;
            mmSo.FindProperty("m_minimapCompassText").objectReferenceValue = minimapCompassText;
            mmSo.FindProperty("m_expandedMapOverlay").objectReferenceValue = expandedOverlay;
            mmSo.FindProperty("m_expandedMapRawImage").objectReferenceValue = expandedRawImg;
            mmSo.FindProperty("m_expandedPlayerArrow").objectReferenceValue = expandedArrowRt;
            mmSo.FindProperty("m_expandedTitleText").objectReferenceValue = expandedTitleText;
            mmSo.FindProperty("m_expandedCoordsText").objectReferenceValue = expandedCoordsText;
            mmSo.FindProperty("m_expandedStatsText").objectReferenceValue = expandedStatsText;
            mmSo.FindProperty("m_closeExpandedButton").objectReferenceValue = closeExpandedBtn;
            mmSo.FindProperty("m_zoomInButton").objectReferenceValue = zoomInBtn;
            mmSo.FindProperty("m_zoomOutButton").objectReferenceValue = zoomOutBtn;
            SetObjectArray(mmSo.FindProperty("m_stateJumpButtons"), stateBtns);
            mmSo.ApplyModifiedPropertiesWithoutUndo();

            // Wire every reference in TruckHudController
            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("m_truckController").objectReferenceValue = truck;
            hudSo.FindProperty("m_cameraController").objectReferenceValue = camCtrl;
            hudSo.FindProperty("m_timeOfDayManager").objectReferenceValue = todMgr;
            hudSo.FindProperty("m_chunkStreamer").objectReferenceValue = chunkStreamer;
            hudSo.FindProperty("m_freightManager").objectReferenceValue = freightMgr;
            hudSo.FindProperty("m_speedText").objectReferenceValue = speedText;
            hudSo.FindProperty("m_rpmText").objectReferenceValue = rpmText;
            hudSo.FindProperty("m_gearText").objectReferenceValue = gearText;
            hudSo.FindProperty("m_distanceText").objectReferenceValue = distanceText;
            hudSo.FindProperty("m_freightText").objectReferenceValue = freightText;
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
            hudSo.FindProperty("m_routeButton").objectReferenceValue = routeBtn;
            hudSo.FindProperty("m_cameraButtonLabel").objectReferenceValue = camLbl;
            hudSo.FindProperty("m_timeButtonLabel").objectReferenceValue = timeLbl;
            hudSo.FindProperty("m_steeringButtonLabel").objectReferenceValue = steerLbl;
            hudSo.FindProperty("m_audioButtonLabel").objectReferenceValue = audioLbl;
            hudSo.FindProperty("m_routeButtonLabel").objectReferenceValue = routeLbl;
            hudSo.FindProperty("m_steerLeftButton").objectReferenceValue = steerLeft;
            hudSo.FindProperty("m_steerRightButton").objectReferenceValue = steerRight;
            hudSo.FindProperty("m_gasPedalButton").objectReferenceValue = gasPedal;
            hudSo.FindProperty("m_brakePedalButton").objectReferenceValue = brakePedal;
            hudSo.FindProperty("m_shiftUpButton").objectReferenceValue = shiftUpBtn;
            hudSo.FindProperty("m_shiftDownButton").objectReferenceValue = shiftDownBtn;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            // --- SETTINGS & COMMUNITY RELEASE NOTES MODAL (renders on top of everything) ---
            GameObject settingsOverlay = CreatePanel(canvasObj.transform, "SettingsOverlay", new Color(0.02f, 0.04f, 0.08f, 0.94f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject settingsCard = CreatePanel(settingsOverlay.transform, "SettingsCard", new Color(0.06f, 0.09f, 0.14f, 0.98f),
                new Vector2(0.10f, 0.08f), new Vector2(0.90f, 0.92f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CreateAccentBar(settingsCard.transform, accentCyan, true);

            // Header bar
            GameObject settingsHeader = CreatePanel(settingsCard.transform, "SettingsHeader", glassDark,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(0f, 76f));
            CreateUiText(settingsHeader.transform, "SettingsTitle", "CONFIGURACOES  |  RELEASE NOTES DA COMUNIDADE",
                24, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(28f, 0f), new Vector2(-390f, 0f));

            Button refreshNotesBtn = CreatePillButton(settingsHeader.transform, "RefreshNotesBtn", "ATUALIZAR", new Color(0.10f, 0.38f, 0.62f, 0.96f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(180f, 48f), out _);
            Button closeSettingsBtn = CreatePillButton(settingsHeader.transform, "CloseSettingsBtn", "FECHAR (X)", new Color(0.62f, 0.14f, 0.16f, 0.96f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(146f, 48f), out _);

            // Status & Contributors strip
            GameObject creditsStrip = CreatePanel(settingsCard.transform, "CreditsStrip", new Color(0.08f, 0.12f, 0.19f, 0.95f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(0f, 78f));
            Text settingsStatusText = CreateUiText(creditsStrip.transform, "SettingsStatusText", "NOTAS LOCAIS  |  britolucaspatrick/truck-brasil",
                16, FontStyle.Bold, accentAmber, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(28f, 8f), new Vector2(-28f, -12f));
            Text contributorsText = CreateUiText(creditsStrip.transform, "ContributorsText", "CREDITOS:  @britolucaspatrick",
                17, FontStyle.Bold, new Color(0.85f, 0.92f, 1f), TextAnchor.LowerLeft,
                Vector2.zero, Vector2.one, new Vector2(28f, 12f), new Vector2(-28f, -8f));
            contributorsText.supportRichText = true;

            // Scrollable Release Notes body
            GameObject scrollObj = new GameObject("ReleaseNotesScrollView");
            scrollObj.transform.SetParent(settingsCard.transform, false);
            Image scrollBg = scrollObj.AddComponent<Image>();
            scrollBg.color = new Color(0.04f, 0.06f, 0.10f, 0.90f);
            RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0.02f, 0.115f);
            scrollRt.anchorMax = new Vector2(0.98f, 0.80f);
            scrollRt.offsetMin = Vector2.zero;
            scrollRt.offsetMax = Vector2.zero;

            ScrollRect scrollRect = scrollObj.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 35f;

            GameObject viewportObj = new GameObject("Viewport");
            viewportObj.transform.SetParent(scrollObj.transform, false);
            viewportObj.AddComponent<RectMask2D>();
            RectTransform viewportRt = viewportObj.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = Vector2.zero;
            viewportRt.offsetMax = Vector2.zero;

            GameObject contentObj = new GameObject("Content");
            contentObj.transform.SetParent(viewportObj.transform, false);
            RectTransform contentRt = contentObj.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup contentLayout = contentObj.AddComponent<VerticalLayoutGroup>();
            contentLayout.padding = new RectOffset(20, 20, 20, 20);
            contentLayout.childAlignment = TextAnchor.UpperLeft;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;

            ContentSizeFitter contentFitter = contentObj.AddComponent<ContentSizeFitter>();
            contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject bodyTextObj = new GameObject("ReleaseNotesBodyText");
            bodyTextObj.transform.SetParent(contentObj.transform, false);
            Text releaseNotesBodyText = bodyTextObj.AddComponent<Text>();
            releaseNotesBodyText.font = s_uiFont;
            releaseNotesBodyText.fontSize = 20;
            releaseNotesBodyText.color = Color.white;
            releaseNotesBodyText.alignment = TextAnchor.UpperLeft;
            releaseNotesBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            releaseNotesBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            releaseNotesBodyText.lineSpacing = 1.25f;
            releaseNotesBodyText.supportRichText = true;
            releaseNotesBodyText.raycastTarget = false;
            releaseNotesBodyText.text = "Carregando notas da comunidade...";

            scrollRect.viewport = viewportRt;
            scrollRect.content = contentRt;

            // Footer bar
            GameObject settingsFooter = CreatePanel(settingsCard.transform, "SettingsFooter", glassDark,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 76f));
            Button settingsAudioBtn = CreatePillButton(settingsFooter.transform, "SettingsAudioBtn", "SOM: ON", glassPill,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(160f, 48f), out Text settingsAudioLbl);
            CreateUiText(settingsFooter.transform, "VersionBadge", "Truck Brasil v1.3.0 — MIT Open Source",
                17, FontStyle.Bold, new Color(0.75f, 0.85f, 0.96f), TextAnchor.MiddleCenter,
                new Vector2(0.22f, 0f), new Vector2(0.62f, 1f), Vector2.zero, Vector2.zero);
            CreateUiText(settingsFooter.transform, "CommunityCallout", "Envie um PR no GitHub — seu @ aparece aqui!",
                16, FontStyle.Bold, accentCyan, TextAnchor.MiddleRight,
                new Vector2(0.58f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-24f, 0f));

            settingsOverlay.SetActive(false);

            // Wire TruckSettingsController
            TruckSettingsController settingsCtrl = canvasObj.AddComponent<TruckSettingsController>();
            SerializedObject setSo = new SerializedObject(settingsCtrl);
            setSo.FindProperty("m_openSettingsButton").objectReferenceValue = settingsBtn;
            setSo.FindProperty("m_settingsOverlay").objectReferenceValue = settingsOverlay;
            setSo.FindProperty("m_closeSettingsButton").objectReferenceValue = closeSettingsBtn;
            setSo.FindProperty("m_refreshNotesButton").objectReferenceValue = refreshNotesBtn;
            setSo.FindProperty("m_statusText").objectReferenceValue = settingsStatusText;
            setSo.FindProperty("m_contributorsText").objectReferenceValue = contributorsText;
            setSo.FindProperty("m_releaseNotesBodyText").objectReferenceValue = releaseNotesBodyText;
            setSo.FindProperty("m_notesScrollRect").objectReferenceValue = scrollRect;
            setSo.FindProperty("m_settingsAudioToggleButton").objectReferenceValue = settingsAudioBtn;
            setSo.FindProperty("m_settingsAudioLabel").objectReferenceValue = settingsAudioLbl;
            setSo.ApplyModifiedPropertiesWithoutUndo();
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

        private static Button CreateGearIconButton(Transform parent, string name, Color bgColor, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color accentColor, Color iconColor)
        {
            GameObject obj = CreatePanel(parent, name, bgColor, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            CreateAccentBar(obj.transform, accentColor, true);
            Button btn = obj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.2f, 1f);
            cb.pressedColor = new Color(0.75f, 0.85f, 1f, 1f);
            btn.colors = cb;

            float iconSize = Mathf.Min(sizeDelta.x, sizeDelta.y) * 0.62f;
            CreateGearIcon(obj.transform, iconSize, iconColor, bgColor);
            return btn;
        }

        private static void CreateGearIcon(Transform parent, float size, Color iconColor, Color holeColor)
        {
            GameObject iconRoot = new GameObject("GearIcon");
            iconRoot.transform.SetParent(parent, false);
            RectTransform rootRt = iconRoot.AddComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.5f, 0.5f);
            rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.anchoredPosition = new Vector2(0f, -1f);
            rootRt.sizeDelta = new Vector2(size, size);

            // 4 rotated bars forming 8 gear teeth
            for (int i = 0; i < 4; i++)
            {
                GameObject tooth = new GameObject($"Tooth_{i}");
                tooth.transform.SetParent(iconRoot.transform, false);
                Image img = tooth.AddComponent<Image>();
                img.color = iconColor;
                img.raycastTarget = false;
                RectTransform rt = tooth.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(size * 0.22f, size * 0.88f);
                rt.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            }

            // 2 rotated squares forming the octagonal gear body
            for (int i = 0; i < 2; i++)
            {
                GameObject body = new GameObject($"Body_{i}");
                body.transform.SetParent(iconRoot.transform, false);
                Image img = body.AddComponent<Image>();
                img.color = iconColor;
                img.raycastTarget = false;
                RectTransform rt = body.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(size * 0.58f, size * 0.58f);
                rt.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            }

            // 2 rotated squares forming the hollow center hole
            for (int i = 0; i < 2; i++)
            {
                GameObject hole = new GameObject($"Hole_{i}");
                hole.transform.SetParent(iconRoot.transform, false);
                Image img = hole.AddComponent<Image>();
                img.color = holeColor;
                img.raycastTarget = false;
                RectTransform rt = hole.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(size * 0.26f, size * 0.26f);
                rt.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            }
        }

        private static RectTransform CreateGpsArrowMarker(Transform parent, string name, float size, Color color)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            RectTransform pivotRt = pivot.AddComponent<RectTransform>();
            pivotRt.anchorMin = new Vector2(0.5f, 0.5f);
            pivotRt.anchorMax = new Vector2(0.5f, 0.5f);
            pivotRt.pivot = new Vector2(0.5f, 0.5f);
            pivotRt.anchoredPosition = Vector2.zero;
            pivotRt.sizeDelta = new Vector2(size, size);

            // Outer white border diamond
            GameObject border = new GameObject("Border");
            border.transform.SetParent(pivot.transform, false);
            Image borderImg = border.AddComponent<Image>();
            borderImg.color = Color.white;
            borderImg.raycastTarget = false;
            RectTransform bRt = border.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 0.5f);
            bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.sizeDelta = new Vector2(size * 0.78f, size * 0.78f);
            bRt.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // Inner amber marker
            GameObject core = new GameObject("Core");
            core.transform.SetParent(pivot.transform, false);
            Image coreImg = core.AddComponent<Image>();
            coreImg.color = color;
            coreImg.raycastTarget = false;
            RectTransform cRt = core.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(size * 0.58f, size * 0.58f);
            cRt.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // Forward heading nose tip
            GameObject nose = new GameObject("NoseTip");
            nose.transform.SetParent(pivot.transform, false);
            Image noseImg = nose.AddComponent<Image>();
            noseImg.color = new Color(0.16f, 0.85f, 1f, 1f);
            noseImg.raycastTarget = false;
            RectTransform nRt = nose.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0.5f, 0.5f);
            nRt.anchorMax = new Vector2(0.5f, 0.5f);
            nRt.anchoredPosition = new Vector2(0f, size * 0.45f);
            nRt.sizeDelta = new Vector2(size * 0.28f, size * 0.36f);

            return pivotRt;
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
