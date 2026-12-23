using UnityEngine;
using TruckBrasil.Core;
using TruckBrasil.Input;
using TruckBrasil.Environment;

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
        [SerializeField] private float m_maxSteeringAngle = 30f;
        [SerializeField] private float m_brakeForce = 8000f;
        [SerializeField] private float m_drag = 0.04f;
        [SerializeField] private float m_serviceBrakeForce = 12000f;
        [SerializeField] private float m_parkingBrakeForce = 20000f;
        [SerializeField] private float m_aerodynamicDrag = 0.35f;
        [SerializeField] private float m_maxSpeedKmh = 108f;

        [Header("Visual Wheels & Lights (Optional)")]
        [SerializeField] private Transform[] m_frontWheels;
        [SerializeField] private Transform[] m_rearWheels;
        [SerializeField] private Transform[] m_trailerWheels;
        [SerializeField] private Transform m_steeringWheelVisual;
        [SerializeField] private Light[] m_headlights;
        [SerializeField] private Renderer[] m_brakeLightRenderers;

        private Rigidbody m_rb;
        private Rigidbody m_trailerRb;
        private BR101ChunkStreamer m_streamer;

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
        private bool m_isReversing;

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
            Gear = m_isReversing ? -1 : m_currentGear,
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
                if (m_headlights[i] != null) m_headlights[i].enabled = enabled;
            }
        }

        private void Awake()
        {
            m_rb = GetComponent<Rigidbody>();
            m_rb.mass = 14500f;
            m_rb.linearDamping = m_drag;
            m_rb.angularDamping = 5.5f;
            m_rb.centerOfMass = new Vector3(0f, 0.50f, 0.35f);
            m_rb.constraints = RigidbodyConstraints.FreezeRotationZ;
            m_currentRpm = m_idleRpm;
            m_currentGear = 1;
            m_lastPosition = transform.position;
        }

        private void Start()
        {
            m_streamer = FindFirstObjectByType<BR101ChunkStreamer>();
            GameObject trailer = GameObject.Find("Trailer_Bau_3Eixos");
            if (trailer != null) m_trailerRb = trailer.GetComponent<Rigidbody>();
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

            // Ignora saltos grandes de teletransporte/Floating Origin no odômetro
            float frameDist = Vector3.Distance(transform.position, m_lastPosition);
            if (frameDist < 40f)
            {
                m_distanceTraveledMeters += frameDist;
            }
            m_lastPosition = transform.position;

            if (!m_engineRunning)
            {
                m_currentRpm = Mathf.MoveTowards(m_currentRpm, 0f, dt * 1000f);
                return;
            }

            float throttle = input != null ? input.Throttle : 0f;
            float brake = input != null ? input.Brake : 0f;
            float steeringInput = input != null ? input.Steering : 0f;

            // Troca manual de marchas
            if (input != null && input.ShiftUpRequested)
            {
                m_currentGear = Mathf.Clamp(m_currentGear + 1, -1, m_totalGears);
                m_shiftCooldown = 0.85f;
            }
            else if (input != null && input.ShiftDownRequested)
            {
                m_currentGear = Mathf.Clamp(m_currentGear - 1, -1, m_totalGears);
                m_shiftCooldown = 0.85f;
            }

            // Câmbio automático inteligente de 12 marchas (suave em subidas e cruzeiro na BR-101)
            if (m_shiftCooldown <= 0f && m_currentGear >= 1)
            {
                if (m_currentRpm > 1820f && m_currentGear < m_totalGears && throttle > 0.15f)
                {
                    m_currentGear++;
                    m_shiftCooldown = 0.45f;
                }
                else if (m_currentRpm < 950f && m_currentGear > 1 && m_currentSpeedKmh < (m_currentGear - 1) * 8.5f)
                {
                    m_currentGear--;
                    m_shiftCooldown = 0.45f;
                }
            }

            // Cálculo realista de RPM diesel
            float absSpeed = Mathf.Abs(m_currentSpeedKmh);
            float gearTopSpeed = m_currentGear <= 0 ? 20f : Mathf.Lerp(14f, m_maxSpeedKmh, (m_currentGear - 1f) / (m_totalGears - 1f));
            float speedRatioInGear = Mathf.Clamp01(absSpeed / Mathf.Max(gearTopSpeed, 1f));
            float targetRpm = m_idleRpm + (m_maxRpm - m_idleRpm) * Mathf.Clamp01(speedRatioInGear * 0.82f + throttle * 0.28f);
            m_currentRpm = Mathf.Lerp(m_currentRpm, Mathf.Clamp(targetRpm, m_idleRpm, m_maxRpm), dt * 6.5f);

            // Tração diesel 6x4 responsiva (arrancada firme mesmo com carreta 3 eixos carregada!)
            m_isReversing = (m_currentGear < 0) || (brake > 0.1f && forwardSpeedMs < -0.2f);
            if (throttle > 0.01f && !m_parkingBrakeActive && m_fuelPercent > 0f)
            {
                if (m_currentGear < 0)
                {
                    if (forwardSpeedMs > -6.0f)
                    {
                        m_rb.AddForce(-transform.forward * (throttle * 5.2f), ForceMode.Acceleration);
                    }
                }
                else if (m_currentGear > 0 && m_currentSpeedKmh < m_maxSpeedKmh)
                {
                    // Torque forte nas baixas velocidades para saída ágil, suavizando até 108 km/h
                    float speedFactor = Mathf.Lerp(1.18f, 0.58f, Mathf.Clamp01(absSpeed / m_maxSpeedKmh));
                    float accel = 7.4f * speedFactor;
                    m_rb.AddForce(transform.forward * (throttle * accel), ForceMode.Acceleration);
                }
            }

            // Freio a ar firme e progressivo + ré automática ao segurar freio parado
            float effectiveBrake = m_parkingBrakeActive ? 1f : brake;
            if (effectiveBrake > 0.01f)
            {
                if (forwardSpeedMs > 0.35f)
                {
                    float decel = Mathf.Lerp(8.5f, 14.5f, Mathf.Clamp01(m_airPressureBar / 9.5f));
                    m_rb.AddForce(-transform.forward * (effectiveBrake * decel), ForceMode.Acceleration);
                    m_airPressureBar = Mathf.Max(4.0f, m_airPressureBar - dt * 0.08f * effectiveBrake);
                }
                else if (!m_parkingBrakeActive && throttle < 0.05f && forwardSpeedMs > -5.5f)
                {
                    m_isReversing = true;
                    m_rb.AddForce(-transform.forward * (effectiveBrake * 4.2f), ForceMode.Acceleration);
                }
                else
                {
                    m_rb.linearVelocity = new Vector3(0f, m_rb.linearVelocity.y, 0f);
                }
            }
            else
            {
                m_airPressureBar = Mathf.Min(9.5f, m_airPressureBar + dt * 0.25f);
            }

            // Aderência lateral firme no cavalo mecânico (zero derrapagem tipo gelo)
            Vector3 lateralVel = Vector3.Project(horizontalVel, transform.right);
            m_rb.AddForce(-lateralVel * 11.0f, ForceMode.Acceleration);

            // Estabilização da Carreta 3 Eixos (acompanha suavemente as curvas sem dar "L" ou chicotear!)
            StabilizeTrailer();

            // Resistência aerodinâmica + freio motor suave ao soltar acelerador
            if (horizontalVel.sqrMagnitude > 0.02f)
            {
                float coastDrag = throttle < 0.05f ? 0.045f : 0.014f;
                Vector3 dragForce = -horizontalVel * (coastDrag + horizontalVel.magnitude * m_aerodynamicDrag * 0.0018f);
                m_rb.AddForce(dragForce, ForceMode.Acceleration);
            }

            // Direção progressiva sensível à velocidade (precisão fina em alta velocidade na BR-101!)
            if (absSpeed > 0.35f)
            {
                float directionSign = forwardSpeedMs >= 0f ? 1f : -1f;
                // Curva exponencial suave: toques curtos fazem micro-ajustes precisos na faixa
                float shapedSteer = Mathf.Sign(steeringInput) * Mathf.Pow(Mathf.Abs(steeringInput), 1.35f);
                float lowSpeedRamp = Mathf.Clamp01(absSpeed / 8f);
                float highSpeedDamp = Mathf.Lerp(1.0f, 0.28f, Mathf.Clamp01(absSpeed / m_maxSpeedKmh));
                float yawRate = shapedSteer * m_maxSteeringAngle * 1.25f * lowSpeedRamp * highSpeedDamp * directionSign;
                Quaternion deltaRotation = Quaternion.Euler(0f, yawRate * dt, 0f);
                m_rb.MoveRotation(m_rb.rotation * deltaRotation);
            }

            // Contenção suave nas defensas da BR-101 (nunca cai fora da ponte ou da serra!)
            ApplyRoadGuardrailContainment();

            // Consumo realista de diesel
            if (throttle > 0f)
            {
                m_fuelPercent = Mathf.Max(0f, m_fuelPercent - dt * 0.0012f * throttle);
            }

            UpdateVisuals(forwardSpeedMs, steeringInput, effectiveBrake > 0.1f, dt);
        }

        private void StabilizeTrailer()
        {
            if (m_trailerRb == null || m_trailerRb.isKinematic) return;
            Vector3 tVel = new Vector3(m_trailerRb.linearVelocity.x, 0f, m_trailerRb.linearVelocity.z);
            Vector3 tLateral = Vector3.Project(tVel, m_trailerRb.transform.right);
            m_trailerRb.AddForce(-tLateral * 9.5f, ForceMode.Acceleration);
        }

        private void ApplyRoadGuardrailContainment()
        {
            if (m_streamer == null) return;
            BR101Sample sample = m_streamer.CurrentSample;
            Vector3 roadCenter = FloatingOriginShifter.Instance != null
                ? FloatingOriginShifter.Instance.WorldToLocal(sample.WorldX, sample.WorldY, sample.WorldZ)
                : new Vector3((float)sample.WorldX, (float)sample.WorldY, (float)sample.WorldZ);

            Vector3 offset = m_rb.position - roadCenter;
            float lateral = Vector3.Dot(offset, sample.Right);
            const float maxLateral = 5.35f; // Dentro das defensas (pista tem 13m = ±6.5m)

            if (Mathf.Abs(lateral) > maxLateral)
            {
                float excess = Mathf.Sign(lateral) * (Mathf.Abs(lateral) - maxLateral);
                m_rb.position -= sample.Right * excess;

                // Remove apenas a componente de velocidade indo contra a defensa
                float latVel = Vector3.Dot(m_rb.linearVelocity, sample.Right);
                if (latVel * Mathf.Sign(lateral) > 0f)
                {
                    m_rb.linearVelocity -= sample.Right * latVel;
                }
            }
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
