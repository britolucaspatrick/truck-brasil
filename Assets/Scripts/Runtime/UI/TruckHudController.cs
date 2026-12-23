using UnityEngine;
using UnityEngine.UI;
using TruckBrasil.Core;
using TruckBrasil.Vehicle;
using TruckBrasil.Camera;
using TruckBrasil.Environment;
using TruckBrasil.Input;

namespace TruckBrasil.UI
{
    public class TruckHudController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TruckVehicleController m_truckController;
        [SerializeField] private TruckCameraController m_cameraController;
        [SerializeField] private TimeOfDayManager m_timeOfDayManager;
        [SerializeField] private BrazilCesiumMapManager m_cesiumMapManager;

        [Header("Telemetry UI")]
        [SerializeField] private Text m_speedText;
        [SerializeField] private Text m_rpmText;
        [SerializeField] private Text m_gearText;
        [SerializeField] private Text m_distanceText;
        [SerializeField] private Text m_fuelText;
        [SerializeField] private Text m_airText;
        [SerializeField] private RectTransform m_rpmBarFill;
        [SerializeField] private Image m_rpmBarImage;
        [SerializeField] private RectTransform m_fuelBarFill;
        [SerializeField] private RectTransform m_airBarFill;

        [Header("Top Action Buttons")]
        [SerializeField] private Button m_cameraButton;
        [SerializeField] private Button m_timeButton;
        [SerializeField] private Button m_steeringModeButton;
        [SerializeField] private Button m_audioButton;
        [SerializeField] private Button m_routeButton;
        [SerializeField] private Text m_cameraButtonLabel;
        [SerializeField] private Text m_timeButtonLabel;
        [SerializeField] private Text m_steeringButtonLabel;
        [SerializeField] private Text m_audioButtonLabel;
        [SerializeField] private Text m_routeButtonLabel;

        [Header("Touch Controls")]
        [SerializeField] private TouchHoldButton m_steerLeftButton;
        [SerializeField] private TouchHoldButton m_steerRightButton;
        [SerializeField] private TouchHoldButton m_gasPedalButton;
        [SerializeField] private TouchHoldButton m_brakePedalButton;
        [SerializeField] private Button m_shiftUpButton;
        [SerializeField] private Button m_shiftDownButton;

        [Header("Full-Screen Map Loading Overlay")]
        [SerializeField] private GameObject m_loadingOverlay;
        [SerializeField] private Text m_loadingRouteTitle;
        [SerializeField] private Text m_loadingStatusText;
        [SerializeField] private RectTransform m_loadingBarFill;
        [SerializeField] private Button m_loadingOfflineButton;

        private void Start()
        {
            if (m_truckController == null) m_truckController = FindFirstObjectByType<TruckVehicleController>();
            if (m_cameraController == null) m_cameraController = FindFirstObjectByType<TruckCameraController>();
            if (m_timeOfDayManager == null) m_timeOfDayManager = FindFirstObjectByType<TimeOfDayManager>();
            if (m_cesiumMapManager == null) m_cesiumMapManager = FindFirstObjectByType<BrazilCesiumMapManager>();

            if (m_cameraButton != null)
            {
                m_cameraButton.onClick.AddListener(() =>
                {
                    if (m_cameraController != null)
                    {
                        m_cameraController.CycleCameraMode();
                        RefreshButtonLabels();
                    }
                });
            }

            if (m_timeButton != null)
            {
                m_timeButton.onClick.AddListener(() =>
                {
                    if (m_timeOfDayManager != null)
                    {
                        m_timeOfDayManager.CycleTimeOfDay();
                        RefreshButtonLabels();
                    }
                });
            }

            if (m_steeringModeButton != null)
            {
                m_steeringModeButton.onClick.AddListener(() =>
                {
                    GamePreferences.SteeringMode = GamePreferences.SteeringMode.Next();
                    RefreshButtonLabels();
                });
            }

            if (m_audioButton != null)
            {
                m_audioButton.onClick.AddListener(() =>
                {
                    GamePreferences.AudioEnabled = !GamePreferences.AudioEnabled;
                    RefreshButtonLabels();
                });
            }

            if (m_routeButton != null)
            {
                m_routeButton.onClick.AddListener(() =>
                {
                    if (m_cesiumMapManager == null) m_cesiumMapManager = FindFirstObjectByType<BrazilCesiumMapManager>();
                    if (m_cesiumMapManager != null)
                    {
                        m_cesiumMapManager.NextPreset();
                        RefreshButtonLabels();
                    }
                });
            }

            if (m_shiftUpButton != null)
            {
                m_shiftUpButton.onClick.AddListener(() =>
                {
                    if (TruckInput.Instance != null) TruckInput.Instance.TriggerShiftUp();
                });
            }

            if (m_shiftDownButton != null)
            {
                m_shiftDownButton.onClick.AddListener(() =>
                {
                    if (TruckInput.Instance != null) TruckInput.Instance.TriggerShiftDown();
                });
            }

            if (m_loadingOfflineButton != null)
            {
                m_loadingOfflineButton.onClick.AddListener(() =>
                {
                    if (m_cesiumMapManager == null) m_cesiumMapManager = FindFirstObjectByType<BrazilCesiumMapManager>();
                    if (m_cesiumMapManager != null)
                    {
                        m_cesiumMapManager.SwitchToOfflineMode();
                    }
                });
            }

            RefreshButtonLabels();
        }

        private void RefreshButtonLabels()
        {
            if (m_cameraButtonLabel != null)
            {
                CameraMode mode = m_cameraController != null ? m_cameraController.CurrentMode : GamePreferences.CameraMode;
                m_cameraButtonLabel.text = $"CAM: {mode.GetLabel().ToUpperInvariant()}";
            }

            if (m_timeButtonLabel != null)
            {
                TimeOfDayMode mode = m_timeOfDayManager != null ? m_timeOfDayManager.CurrentMode : GamePreferences.TimeOfDay;
                m_timeButtonLabel.text = $"CLIMA: {mode.GetLabel().ToUpperInvariant()}";
            }

            if (m_steeringButtonLabel != null)
            {
                m_steeringButtonLabel.text = $"DIR: {GamePreferences.SteeringMode.GetLabel().ToUpperInvariant()}";
            }

            if (m_audioButtonLabel != null)
            {
                m_audioButtonLabel.text = GamePreferences.AudioEnabled ? "SOM: ON" : "SOM: OFF";
            }

            if (m_routeButtonLabel != null)
            {
                m_routeButtonLabel.text = "ROTA 3D";
            }
        }

        private void Update()
        {
            // Atualiza tela inteira de loading enquanto o mapa 3D do Cesium carrega
            if (m_loadingOverlay != null)
            {
                bool showLoading = m_cesiumMapManager != null && m_cesiumMapManager.IsLoadingTiles;
                if (m_loadingOverlay.activeSelf != showLoading)
                {
                    m_loadingOverlay.SetActive(showLoading);
                }

                if (showLoading)
                {
                    if (m_loadingRouteTitle != null)
                    {
                        m_loadingRouteTitle.text = m_cesiumMapManager.ActiveDisplayName.ToUpperInvariant();
                    }
                    if (m_loadingStatusText != null)
                    {
                        m_loadingStatusText.text = m_cesiumMapManager.LoadingStatus;
                    }
                    if (m_loadingBarFill != null)
                    {
                        m_loadingBarFill.anchorMax = new Vector2(Mathf.Clamp01(m_cesiumMapManager.LoadingProgress), 1f);
                    }
                }
            }

            // Push mobile touch pedal & steering state to TruckInput
            if (TruckInput.Instance != null)
            {
                float steer = 0f;
                if (m_steerLeftButton != null && m_steerLeftButton.IsPressed) steer -= 1f;
                if (m_steerRightButton != null && m_steerRightButton.IsPressed) steer += 1f;
                TruckInput.Instance.SetUiSteering(steer);

                float gas = (m_gasPedalButton != null && m_gasPedalButton.IsPressed) ? 1f : 0f;
                float brake = (m_brakePedalButton != null && m_brakePedalButton.IsPressed) ? 1f : 0f;
                TruckInput.Instance.SetUiThrottle(gas);
                TruckInput.Instance.SetUiBrake(brake);
            }

            if (m_truckController == null) return;

            TruckTelemetry tel = m_truckController.Telemetry;

            if (m_speedText != null)
            {
                m_speedText.text = tel.DisplaySpeedKmh.ToString("000");
            }

            if (m_rpmText != null)
            {
                m_rpmText.text = $"{Mathf.RoundToInt(tel.Rpm)} RPM";
            }

            if (m_gearText != null)
            {
                m_gearText.text = tel.GearLabel;
            }

            if (m_distanceText != null)
            {
                if (m_cesiumMapManager != null && m_cesiumMapManager.IsLoadingTiles)
                {
                    m_distanceText.text = m_cesiumMapManager.ActiveDisplayName.ToUpperInvariant();
                }
                else
                {
                    string routeName = m_cesiumMapManager != null
                        ? m_cesiumMapManager.ActiveDisplayName.ToUpperInvariant()
                        : "BR-116 SERRA DO MAR";
                    m_distanceText.text = $"{routeName}  |  KM {m_truckController.DistanceKm:0.0}";
                }
            }

            if (m_rpmBarFill != null)
            {
                float norm = tel.RpmNormalized;
                m_rpmBarFill.anchorMax = new Vector2(Mathf.Clamp01(norm), 1f);
                if (m_rpmBarImage != null)
                {
                    if (norm > 0.82f)
                        m_rpmBarImage.color = new Color(0.95f, 0.25f, 0.22f, 1f);
                    else if (norm > 0.62f)
                        m_rpmBarImage.color = new Color(0.98f, 0.68f, 0.16f, 1f);
                    else
                        m_rpmBarImage.color = new Color(0.16f, 0.80f, 0.96f, 1f);
                }
            }

            if (m_fuelBarFill != null)
            {
                m_fuelBarFill.anchorMax = new Vector2(Mathf.Clamp01(tel.FuelPercent / 100f), 1f);
            }
            if (m_fuelText != null)
            {
                m_fuelText.text = $"DIESEL {Mathf.RoundToInt(tel.FuelPercent)}%";
            }

            if (m_airBarFill != null)
            {
                m_airBarFill.anchorMax = new Vector2(Mathf.Clamp01(tel.AirPressureBar / 10f), 1f);
            }
            if (m_airText != null)
            {
                m_airText.text = $"AR {tel.AirPressureBar:0.0} BAR";
            }
        }
    }
}
