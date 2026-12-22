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

    public class TruckInput : MonoBehaviour
    {
        public static TruckInput Instance { get; private set; }

        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Steering { get; private set; }
        public bool ShiftUpRequested { get; private set; }
        public bool ShiftDownRequested { get; private set; }
        public bool IgnitionPressed { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            // Keyboard / Emulator fallback inputs
            float rawThrottle = UnityEngine.Input.GetAxis("Vertical");
            float rawSteering = UnityEngine.Input.GetAxis("Horizontal");

            // Allow overriding via UI buttons or steering wheel
            Throttle = Mathf.Clamp01(Mathf.Max(rawThrottle, m_uiThrottle));
            Brake = Mathf.Clamp01(Mathf.Max(-rawThrottle * (rawThrottle < 0 ? 1f : 0f), m_uiBrake));

            float targetSteering = Mathf.Clamp(rawSteering + m_uiSteering, -1f, 1f);
            Steering = Mathf.MoveTowards(Steering, targetSteering, Time.deltaTime * 4f);

            ShiftUpRequested = UnityEngine.Input.GetKeyDown(KeyCode.E) || m_shiftUpTriggered;
            ShiftDownRequested = UnityEngine.Input.GetKeyDown(KeyCode.Q) || m_shiftDownTriggered;
            IgnitionPressed = UnityEngine.Input.GetKeyDown(KeyCode.I);

            // Reset transient triggers
            m_shiftUpTriggered = false;
            m_shiftDownTriggered = false;
        }

        private float m_uiThrottle;
        private float m_uiBrake;
        private float m_uiSteering;
        private bool m_shiftUpTriggered;
        private bool m_shiftDownTriggered;

        public void SetUiThrottle(float value) => m_uiThrottle = Mathf.Clamp01(value);
        public void SetUiBrake(float value) => m_uiBrake = Mathf.Clamp01(value);
        public void SetUiSteering(float value) => m_uiSteering = Mathf.Clamp(value, -1f, 1f);
        public void TriggerShiftUp() => m_shiftUpTriggered = true;
        public void TriggerShiftDown() => m_shiftDownTriggered = true;
    }
}
