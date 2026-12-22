using UnityEngine;
using TruckBrasil.Core;
using TruckBrasil.Input;

namespace TruckBrasil.Vehicle
{
    [RequireComponent(typeof(Rigidbody))]
    public class TruckVehicleController : MonoBehaviour
    {
        [Header("Engine & Drivetrain")]
        [SerializeField] private float m_maxHorsepower = 540f;
        [SerializeField] private float m_idleRpm = 600f;
        [SerializeField] private float m_maxRpm = 2200f;
        [SerializeField] private int m_totalGears = 12;

        [Header("Vehicle Dynamics")]
        [SerializeField] private float m_maxSteeringAngle = 35f;
        [SerializeField] private float m_brakeForce = 8000f;
        [SerializeField] private float m_drag = 0.05f;

        private Rigidbody m_rb;
        private float m_currentRpm;
        private int m_currentGear = 1;
        private float m_fuelPercent = 100f;
        private float m_airPressureBar = 8.5f;
        private bool m_engineRunning = true;
        private float m_currentSpeedKmh;

        public TruckTelemetry Telemetry => new TruckTelemetry
        {
            SpeedKmh = m_currentSpeedKmh,
            Rpm = m_currentRpm,
            Gear = m_currentGear,
            Throttle = TruckInput.Instance != null ? TruckInput.Instance.Throttle : 0f,
            Brake = TruckInput.Instance != null ? TruckInput.Instance.Brake : 0f,
            Steering = TruckInput.Instance != null ? TruckInput.Instance.Steering : 0f,
            EngineRunning = m_engineRunning,
            FuelPercent = m_fuelPercent,
            AirPressureBar = m_airPressureBar
        };

        private void Awake()
        {
            m_rb = GetComponent<Rigidbody>();
            m_rb.mass = 12000f; // 12 tons heavy truck
            m_rb.linearDamping = m_drag;
            m_currentRpm = m_idleRpm;
        }

        private void FixedUpdate()
        {
            if (!m_engineRunning)
            {
                m_currentRpm = Mathf.MoveTowards(m_currentRpm, 0f, Time.fixedDeltaTime * 1000f);
                return;
            }

            TruckInput input = TruckInput.Instance;
            float throttle = input != null ? input.Throttle : 0f;
            float brake = input != null ? input.Brake : 0f;
            float steeringInput = input != null ? input.Steering : 0f;

            m_currentSpeedKmh = m_rb.linearVelocity.magnitude * 3.6f;

            // Simple realistic longitudinal propulsion for 6x4 truck
            float targetRpm = m_idleRpm + (m_maxRpm - m_idleRpm) * throttle * (m_currentSpeedKmh / 90f + 0.2f);
            m_currentRpm = Mathf.Lerp(m_currentRpm, Mathf.Clamp(targetRpm, m_idleRpm, m_maxRpm), Time.fixedDeltaTime * 5f);

            if (throttle > 0.01f)
            {
                Vector3 forwardForce = transform.forward * (throttle * m_maxHorsepower * 35f);
                m_rb.AddForce(forwardForce, ForceMode.Acceleration);
            }

            if (brake > 0.01f)
            {
                Vector3 brakeForceVector = -m_rb.linearVelocity.normalized * (brake * m_brakeForce);
                m_rb.AddForce(brakeForceVector, ForceMode.Force);
            }

            // Steering torque / rotation
            float turn = steeringInput * m_maxSteeringAngle;
            Quaternion deltaRotation = Quaternion.Euler(0f, turn * Time.fixedDeltaTime * 2f, 0f);
            m_rb.MoveRotation(m_rb.rotation * deltaRotation);

            // Fuel & Air pressure simulation
            if (throttle > 0f)
            {
                m_fuelPercent = Mathf.Max(0f, m_fuelPercent - Time.fixedDeltaTime * 0.002f * throttle);
            }
        }
    }
}
