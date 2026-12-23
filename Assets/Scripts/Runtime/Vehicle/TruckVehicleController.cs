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
        [SerializeField] private float m_maxSpeedKmh = 112f;

        [Header("Visual Wheels & Lights (Optional)")]
        [SerializeField] private Transform[] m_frontWheels;
        [SerializeField] private Transform[] m_rearWheels;
        [SerializeField] private Transform[] m_trailerWheels;
        [SerializeField] private Transform m_steeringWheelVisual;
        [SerializeField] private Light[] m_headlights;
        [SerializeField] private Renderer[] m_brakeLightRenderers;

        private Rigidbody m_rb;
        private float m_currentRpm;
        private int m_currentGear = 1;
        private float m_fuelPercent = 100f;
        private float m_airPressureBar = 9.5f;
        private bool m_engineRunning = true;
        private float m_currentSpeedKmh;
        private bool m_parkingBrakeActive = false;
        private float m_shiftCooldown;
        private float m_wheelSpinAngle;
        private float m_distanceTraveledMeters;
        private Vector3 m_lastPosition;

        public float DistanceKm => m_distanceTraveledMeters * 0.001f;
        public float NormalizedSpeed => Mathf.Clamp01(Mathf.Abs(m_currentSpeedKmh) / Mathf.Max(m_maxSpeedKmh, 1f));

        public void RefuelFull()
        {
            m_fuelPercent = 100f;
            m_airPressureBar = 9.5f;
        }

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

        public void SetHeadlightsEnabled(bool enabled)
        {
            if (m_headlights == null) return;
            for (int i = 0; i < m_headlights.Length; i++)
            {
                if (m_headlights[i] != null)
                {
                    m_headlights[i].enabled = enabled;
                }
            }
        }

        private void Awake()
        {
            m_rb = GetComponent<Rigidbody>();
            m_rb.mass = 14500f;
            m_rb.linearDamping = m_drag;
            m_rb.angularDamping = 4.0f;
            m_rb.centerOfMass = new Vector3(0f, 0.55f, 0.2f);
            m_rb.constraints = RigidbodyConstraints.FreezeRotationZ;
            m_currentRpm = m_idleRpm;
            m_currentGear = 1;
            m_lastPosition = transform.position;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            m_shiftCooldown = Mathf.Max(0f, m_shiftCooldown - dt);

            TruckInput input = TruckInput.Instance;
            if (input != null && input.IgnitionPressed)
            {
                m_engineRunning = !m_engineRunning;
            }

            Vector3 horizontalVel = new Vector3(m_rb.linearVelocity.x, 0f, m_rb.linearVelocity.z);
            float forwardSpeedMs = Vector3.Dot(m_rb.linearVelocity, transform.forward);
            m_currentSpeedKmh = forwardSpeedMs * 3.6f;

            m_distanceTraveledMeters += Vector3.Distance(transform.position, m_lastPosition);
            m_lastPosition = transform.position;

            if (!m_engineRunning)
            {
                m_currentRpm = Mathf.MoveTowards(m_currentRpm, 0f, dt * 1000f);
                return;
            }

            float throttle = input != null ? input.Throttle : 0f;
            float brake = input != null ? input.Brake : 0f;
            float steeringInput = input != null ? input.Steering : 0f;

            // Handle manual gear shifts
            if (input != null && input.ShiftUpRequested)
            {
                m_currentGear = Mathf.Clamp(m_currentGear + 1, -1, m_totalGears);
                m_shiftCooldown = 0.8f;
            }
            else if (input != null && input.ShiftDownRequested)
            {
                m_currentGear = Mathf.Clamp(m_currentGear - 1, -1, m_totalGears);
                m_shiftCooldown = 0.8f;
            }

            // Smooth automatic shifting for mobile accessibility (when in forward gears)
            if (m_shiftCooldown <= 0f && m_currentGear >= 1)
            {
                if (m_currentRpm > 1850f && m_currentGear < m_totalGears && throttle > 0.2f)
                {
                    m_currentGear++;
                    m_shiftCooldown = 0.55f;
                }
                else if (m_currentRpm < 900f && m_currentGear > 1 && m_currentSpeedKmh < (m_currentGear - 1) * 9f)
                {
                    m_currentGear--;
                    m_shiftCooldown = 0.55f;
                }
            }

            // Realistic diesel RPM calculation
            float absSpeed = Mathf.Abs(m_currentSpeedKmh);
            float gearTopSpeed = m_currentGear <= 0 ? 18f : Mathf.Lerp(12f, m_maxSpeedKmh, (m_currentGear - 1f) / (m_totalGears - 1f));
            float speedRatioInGear = Mathf.Clamp01(absSpeed / Mathf.Max(gearTopSpeed, 1f));
            float revBoost = throttle * 450f;
            float targetRpm = m_idleRpm + (m_maxRpm - m_idleRpm) * Mathf.Clamp01(speedRatioInGear * 0.85f + throttle * 0.22f) + revBoost * 0.25f;
            m_currentRpm = Mathf.Lerp(m_currentRpm, Mathf.Clamp(targetRpm, m_idleRpm, m_maxRpm), dt * 6f);

            // Longitudinal propulsion (tuned realistic heavy diesel acceleration)
            float gearRatio = (m_currentGear > 0 && m_currentGear < m_gearRatios.Length) ? m_gearRatios[m_currentGear] : 6f;
            if (throttle > 0.01f && !m_parkingBrakeActive && m_fuelPercent > 0f)
            {
                if (m_currentGear < 0)
                {
                    // Reverse gear
                    if (forwardSpeedMs > -5f)
                    {
                        m_rb.AddForce(-transform.forward * (throttle * 3.8f), ForceMode.Acceleration);
                    }
                }
                else if (m_currentGear > 0 && m_currentSpeedKmh < m_maxSpeedKmh)
                {
                    float torqueCurve = Mathf.Lerp(0.45f, 1.0f, Mathf.InverseLerp(m_idleRpm, 1500f, m_currentRpm));
                    float accel = Mathf.Clamp((m_maxHorsepower / 14500f) * 145f * torqueCurve * Mathf.Pow(gearRatio / 5f, 0.35f), 2.8f, 7.2f);
                    m_rb.AddForce(transform.forward * (throttle * accel), ForceMode.Acceleration);
                }
            }

            // Service brake & reverse-on-hold at standstill
            float effectiveBrake = m_parkingBrakeActive ? 1f : brake;
            if (effectiveBrake > 0.01f)
            {
                if (forwardSpeedMs > 0.3f)
                {
                    float decel = Mathf.Lerp(5f, 11f, Mathf.Clamp01(m_airPressureBar / 9.5f));
                    m_rb.AddForce(-transform.forward * (effectiveBrake * decel), ForceMode.Acceleration);
                    m_airPressureBar = Mathf.Max(3.5f, m_airPressureBar - dt * 0.12f * effectiveBrake);
                }
                else if (!m_parkingBrakeActive && throttle < 0.05f && forwardSpeedMs > -4.5f)
                {
                    // Gentle reverse when pressing brake at a stop
                    m_rb.AddForce(-transform.forward * (effectiveBrake * 2.8f), ForceMode.Acceleration);
                }
            }
            else
            {
                // Air compressor recharges pressure while engine runs
                m_airPressureBar = Mathf.Min(9.5f, m_airPressureBar + dt * 0.18f);
            }

            // Lateral tire grip (eliminates icy sideways drifting)
            Vector3 lateralVel = Vector3.Project(horizontalVel, transform.right);
            m_rb.AddForce(-lateralVel * 8.5f, ForceMode.Acceleration);

            // Aerodynamic & rolling resistance
            if (horizontalVel.sqrMagnitude > 0.01f)
            {
                Vector3 dragForce = -horizontalVel * (0.015f + horizontalVel.magnitude * m_aerodynamicDrag * 0.002f);
                m_rb.AddForce(dragForce, ForceMode.Acceleration);
            }

            // Realistic speed-dependent steering (only turns when moving)
            if (absSpeed > 0.4f)
            {
                float directionSign = forwardSpeedMs >= 0f ? 1f : -1f;
                float lowSpeedRamp = Mathf.Clamp01(absSpeed / 10f);
                float highSpeedDamp = Mathf.Lerp(1f, 0.38f, Mathf.Clamp01(absSpeed / m_maxSpeedKmh));
                float yawRate = steeringInput * m_maxSteeringAngle * 1.45f * lowSpeedRamp * highSpeedDamp * directionSign;
                Quaternion deltaRotation = Quaternion.Euler(0f, yawRate * dt, 0f);
                m_rb.MoveRotation(m_rb.rotation * deltaRotation);
            }

            // Fuel consumption
            if (throttle > 0f)
            {
                m_fuelPercent = Mathf.Max(0f, m_fuelPercent - dt * 0.0015f * throttle);
            }

            UpdateVisuals(forwardSpeedMs, steeringInput, effectiveBrake > 0.1f, dt);
        }

        private void UpdateVisuals(float forwardSpeedMs, float steeringInput, bool braking, float dt)
        {
            m_wheelSpinAngle += (forwardSpeedMs / 0.52f) * Mathf.Rad2Deg * dt;
            float steerDeg = steeringInput * 26f;

            if (m_frontWheels != null)
            {
                for (int i = 0; i < m_frontWheels.Length; i++)
                {
                    if (m_frontWheels[i] != null)
                    {
                        m_frontWheels[i].localRotation = Quaternion.Euler(0f, steerDeg, 0f) * Quaternion.Euler(m_wheelSpinAngle, 0f, 0f);
                    }
                }
            }

            if (m_rearWheels != null)
            {
                for (int i = 0; i < m_rearWheels.Length; i++)
                {
                    if (m_rearWheels[i] != null)
                    {
                        m_rearWheels[i].localRotation = Quaternion.Euler(m_wheelSpinAngle, 0f, 0f);
                    }
                }
            }

            if (m_trailerWheels != null)
            {
                for (int i = 0; i < m_trailerWheels.Length; i++)
                {
                    if (m_trailerWheels[i] != null)
                    {
                        m_trailerWheels[i].localRotation = Quaternion.Euler(m_wheelSpinAngle, 0f, 0f);
                    }
                }
            }

            if (m_steeringWheelVisual != null)
            {
                // Realistic multi-turn truck steering wheel animation
                m_steeringWheelVisual.localRotation = Quaternion.Euler(26f, 0f, -steeringInput * 360f);
            }

            if (m_brakeLightRenderers != null)
            {
                Color brakeColor = braking ? new Color(1.0f, 0.1f, 0.08f) : new Color(0.35f, 0.03f, 0.03f);
                for (int i = 0; i < m_brakeLightRenderers.Length; i++)
                {
                    if (m_brakeLightRenderers[i] != null && m_brakeLightRenderers[i].material != null)
                    {
                        m_brakeLightRenderers[i].material.color = brakeColor;
                    }
                }
            }
        }
    }
}
