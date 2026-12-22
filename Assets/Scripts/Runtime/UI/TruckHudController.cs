using UnityEngine;
using UnityEngine.UI;
using TMPro;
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

        [Header("UI Elements")]
        [SerializeField] private TextMeshProUGUI m_speedText;
        [SerializeField] private TextMeshProUGUI m_rpmText;
        [SerializeField] private TextMeshProUGUI m_gearText;
        [SerializeField] private Button m_cameraButton;
        [SerializeField] private Button m_timeButton;
        [SerializeField] private Button m_steeringModeButton;

        private void Start()
        {
            if (m_cameraButton != null)
            {
                m_cameraButton.onClick.AddListener(() =>
                {
                    if (m_cameraController != null) m_cameraController.CycleCameraMode();
                });
            }

            if (m_timeButton != null)
            {
                m_timeButton.onClick.AddListener(() =>
                {
                    if (m_timeOfDayManager != null) m_timeOfDayManager.CycleTimeOfDay();
                });
            }

            if (m_steeringModeButton != null)
            {
                m_steeringModeButton.onClick.AddListener(() =>
                {
                    SteeringControlMode nextMode = GamePreferences.SteeringMode.Next();
                    GamePreferences.SteeringMode = nextMode;
                });
            }
        }

        private void Update()
        {
            if (m_truckController == null) return;

            TruckTelemetry tel = m_truckController.Telemetry;

            if (m_speedText != null)
            {
                m_speedText.text = $"{tel.DisplaySpeedKmh} km/h";
            }

            if (m_rpmText != null)
            {
                m_rpmText.text = $"{Mathf.RoundToInt(tel.Rpm)} RPM";
            }

            if (m_gearText != null)
            {
                m_gearText.text = $"Marchar: {tel.GearLabel}";
            }
        }
    }
}
