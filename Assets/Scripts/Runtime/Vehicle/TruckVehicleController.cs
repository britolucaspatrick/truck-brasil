using UnityEngine;
using TruckBrasil.Core;
using TruckBrasil.Input;

namespace TruckBrasil.Vehicle
{
    [RequireComponent(typeof(Rigidbody))]
    public class TruckVehicleController : MonoBehaviour
    {
        [Header("Engine & Realistic Drivetrain (6x4 Diesel)")]
        [SerializeField] private float m_maxHorsepower = 540f;
        [SerializeField] private float m_idleRpm = 600f;
        [SerializeField] private float m_maxRpm = 2200f;
        [SerializeField] private int m_totalGears = 12;
        private readonly float[] m_gearRatios = { 0f, 14.5f, 10.2f, 7.5f, 5.4f, 4.0f, 3.0f, 2.2f, 1.6f, 1.2f, 1.0f, 0.82f, 0.65f };

        [Header("Vehicle Dynamics & Air Brakes")]
        [SerializeField] private float m_maxSteeringAngle = 32f;
        [SerializeField] private float m_brakeForce = 8000f;
        [SerializeField] private float m_drag = 0.05f;
        [SerializeField] private float m_serviceBrakeForce = 12000f;
        [SerializeField] private float m_parkingBrakeForce = 20000f;
        [SerializeField] private float m_aerodynamicDrag = 0.4f;

        private Rigidbody m_rb;
        private float m_currentRpm;
        private int m_currentGear = 1;
        private float m_fuelPercent = 100f;
        private float m_airPressureBar = 9.5f;
        private bool m_engineRunning = true;
        private float m_currentSpeedKmh;
        private bool m_parkingBrakeActive = false;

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
            m_rb.mass = 14500f; // 14.5 tons realistic heavy 6x4 truck
            m_rb.linearDamping = m_drag;
            m_rb.angularDamping = 1.5f;
            m_currentRpm = m_idleRpm;
            m_currentGear = 1;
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

            // Realistic 6x4 diesel engine torque & RPM calculation based on gear ratio
            float gearRatio = (m_currentGear > 0 && m_currentGear < m_gearRatios.Length) ? m_gearRatios[m_currentGear] : 1f;
            float targetRpm = m_idleRpm + (m_maxRpm - m_idleRpm) * throttle * Mathf.Clamp01(m_currentSpeedKmh * gearRatio / 40f);
            m_currentRpm = Mathf.Lerp(m_currentRpm, Mathf.Clamp(targetRpm, m_idleRpm, m_maxRpm), Time.fixedDeltaTime * 6f);

            // Longitudinal propulsion (6x4 dual rear wheel drive)
            if (throttle > 0.01f && !m_parkingBrakeActive)
            {
                float torqueMultiplier = m_maxHorsepower * 45f / Mathf.Max(gearRatio, 0.5f);
                Vector3 propulsionForce = transform.forward * (throttle * torqueMultiplier);
                m_rb.AddForce(propulsionForce, ForceMode.Acceleration);
            }

            // Air brake simulation
            float effectiveBrake = m_parkingBrakeActive ? 1f : brake;
            if (effectiveBrake > 0.01f && m_airPressureBar > 2f)
            {
                Vector3 brakeForceVector = -m_rb.linearVelocity.normalized * (effectiveBrake * m_serviceBrakeForce);
                m_rb.AddForce(brakeForceVector, ForceMode.Force);
                m_airPressureBar = Mathf.Max(0f, m_airPressureBar - Time.fixedDeltaTime * 0.05f * effectiveBrake);
            }

            // Aerodynamic resistance
            Vector3 dragForce = -m_rb.linearVelocity * (m_rb.linearVelocity.magnitude * m_aerodynamicDrag);
            m_rb.AddForce(dragForce, ForceMode.Force);

            // Realistic steering with speed damping
            float speedSteeringFactor = Mathf.Clamp01(1f - (m_currentSpeedKmh / 140f));
            float turn = steeringInput * m_maxSteeringAngle * speedSteeringFactor;
            Quaternion deltaRotation = Quaternion.Euler(0f, turn * Time.fixedDeltaTime * 2.5f, 0f);
            m_rb.MoveRotation(m_rb.rotation * deltaRotation);

            // Fuel consumption
            if (throttle > 0f)
            {
                m_fuelPercent = Mathf.Max(0f, m_fuelPercent - Time.fixedDeltaTime * 0.0015f * throttle);
            }
        }
    }
}
