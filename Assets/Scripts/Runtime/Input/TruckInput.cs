using UnityEngine;

namespace TruckBrasil.Input
{
    public enum SteeringControlMode
    {
        Buttons,
        Tilt,
        SteeringWheel
    }

    public static class SteeringControlModeExtensions
    {
        public static string GetLabel(this SteeringControlMode mode) => mode switch
        {
            SteeringControlMode.Buttons => "Botões",
            SteeringControlMode.Tilt => "Acelerômetro",
            SteeringControlMode.SteeringWheel => "Volante Virtual",
            _ => "Botões"
        };

        public static SteeringControlMode Next(this SteeringControlMode mode) => mode switch
        {
            SteeringControlMode.Buttons => SteeringControlMode.Tilt,
            SteeringControlMode.Tilt => SteeringControlMode.SteeringWheel,
            SteeringControlMode.SteeringWheel => SteeringControlMode.Buttons,
            _ => SteeringControlMode.Buttons
        };
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TruckInput : MonoBehaviour
    {
        private static TruckInput s_instance;
        public static TruckInput Instance => s_instance;

        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Steering { get; private set; }
        public bool ShiftUpRequested { get; private set; }
        public bool ShiftDownRequested { get; private set; }
        public bool IgnitionPressed { get; private set; }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }
            s_instance = this;
        }

        private void Update()
        {
            float rawThrottle = UnityEngine.Input.GetAxis("Vertical");
            float rawSteering = UnityEngine.Input.GetAxis("Horizontal");

            float tiltSteering = 0f;
            if (Core.GamePreferences.SteeringMode == SteeringControlMode.Tilt)
            {
                float accelX = UnityEngine.Input.acceleration.x;
                if (Mathf.Abs(accelX) > 0.06f)
                {
                    tiltSteering = Mathf.Clamp(accelX * 2.2f, -1f, 1f);
                }
            }

            Throttle = Mathf.Clamp01(Mathf.Max(rawThrottle, m_uiThrottle));
            Brake = Mathf.Clamp01(Mathf.Max(-rawThrottle * (rawThrottle < 0 ? 1f : 0f), m_uiBrake));

            float targetSteering = Mathf.Clamp(rawSteering + m_uiSteering + tiltSteering, -1f, 1f);
            // Esterçamento progressivo ao apertar, retorno rápido e firme ao centro ao soltar
            float steerRate = Mathf.Abs(targetSteering) > 0.05f ? 3.2f : 6.8f;
            Steering = Mathf.MoveTowards(Steering, targetSteering, Time.deltaTime * steerRate);

            ShiftUpRequested = UnityEngine.Input.GetKeyDown(KeyCode.E) || m_shiftUpTriggered;
            ShiftDownRequested = UnityEngine.Input.GetKeyDown(KeyCode.Q) || m_shiftDownTriggered;
            IgnitionPressed = UnityEngine.Input.GetKeyDown(KeyCode.I);

            m_shiftUpTriggered = false;
            m_shiftDownTriggered = false;
        }

        private float m_uiThrottle;
        private float m_uiBrake;
        private float m_uiSteering;
        private bool m_shiftUpCorrected;
        private bool m_shiftUpTriggered;
        private bool m_shiftDownTriggered;

        public void SetUiThrottle(float value) => m_uiThrottle = Mathf.Clamp01(value);
        public void SetUiBrake(float value) => m_uiBrake = Mathf.Clamp01(value);
        public void SetUiSteering(float value) => m_uiSteering = Mathf.Clamp(value, -1f, 1f);
        public void TriggerShiftUp() => m_shiftUpTriggered = true;
        public void TriggerShiftDown() => m_shiftDownTriggered = true;
    }
}
