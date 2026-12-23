using UnityEngine;
using TruckBrasil.Core;
using TruckBrasil.Vehicle;

namespace TruckBrasil.Camera
{
    [DefaultExecutionOrder(50)]
    public class TruckCameraController : MonoBehaviour
    {
        [SerializeField] private Transform m_target;
        [SerializeField] private Vector3 m_cabOffset = new Vector3(-0.52f, 2.76f, 2.68f);
        [SerializeField] private Vector3 m_chaseOffset = new Vector3(0f, 6.2f, -18.5f);
        [SerializeField] private float m_smoothSpeed = 8f;
        [SerializeField] private float m_baseFov = 62f;
        [SerializeField] private float m_maxSpeedFov = 70f;

        private CameraMode m_currentMode = CameraMode.Chase;
        private float m_orbitAngle = 32f;
        private UnityEngine.Camera m_camera;
        private TruckVehicleController m_truck;

        public CameraMode CurrentMode => m_currentMode;

        public void SetCameraMode(CameraMode mode)
        {
            m_currentMode = mode;
            GamePreferences.CameraMode = mode;
        }

        public void CycleCameraMode()
        {
            m_currentMode = m_currentMode.Next();
            SetCameraMode(m_currentMode);
        }

        private void Start()
        {
            m_camera = GetComponent<UnityEngine.Camera>();
            m_truck = FindFirstObjectByType<TruckVehicleController>();
            if (m_target == null && m_truck != null)
            {
                m_target = m_truck.transform;
            }

            m_currentMode = GamePreferences.CameraMode;
            SnapToTarget();
        }

        private void Update()
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.C))
            {
                CycleCameraMode();
            }

            if (m_camera != null && m_truck != null)
            {
                float speedNorm = m_truck.NormalizedSpeed;
                float targetFov = m_currentMode == CameraMode.Cab
                    ? Mathf.Lerp(64f, 70f, speedNorm)
                    : Mathf.Lerp(m_baseFov, m_maxSpeedFov, speedNorm);
                m_camera.fieldOfView = Mathf.Lerp(m_camera.fieldOfView, targetFov, Time.deltaTime * 4f);
            }
        }

        private void SnapToTarget()
        {
            if (m_target == null) return;
            ComputeDesiredPose(out Vector3 pos, out Quaternion rot);
            transform.position = pos;
            transform.rotation = rot;
        }

        private void LateUpdate()
        {
            if (m_target == null) return;

            ComputeDesiredPose(out Vector3 targetPosition, out Quaternion targetRotation);

            if (m_currentMode == CameraMode.Cab)
            {
                // Subtle air-ride cab suspension micro-sway when moving
                float speedNorm = m_truck != null ? m_truck.NormalizedSpeed : 0f;
                float bobY = Mathf.Sin(Time.time * 9.5f) * 0.015f * speedNorm;
                transform.position = targetPosition + Vector3.up * bobY;
                transform.rotation = targetRotation;
            }
            else
            {
                float t = 1f - Mathf.Exp(-m_smoothSpeed * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, targetPosition, t);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, t);
            }
        }

        private void ComputeDesiredPose(out Vector3 targetPosition, out Quaternion targetRotation)
        {
            switch (m_currentMode)
            {
                case CameraMode.Cab:
                    targetPosition = m_target.TransformPoint(m_cabOffset);
                    Vector3 cabLookPoint = m_target.TransformPoint(new Vector3(-0.35f, 2.38f, 28f));
                    targetRotation = Quaternion.LookRotation(cabLookPoint - targetPosition, Vector3.up);
                    break;

                case CameraMode.Orbit:
                    m_orbitAngle += Time.deltaTime * 11f;
                    float rad = m_orbitAngle * Mathf.Deg2Rad;
                    Vector3 orbitOffset = new Vector3(Mathf.Sin(rad) * 17.5f, 5.6f, -Mathf.Cos(rad) * 17.5f - 3.0f);
                    targetPosition = m_target.TransformPoint(orbitOffset);
                    Vector3 orbitLook = m_target.TransformPoint(new Vector3(0f, 2.0f, -2.5f));
                    targetRotation = Quaternion.LookRotation(orbitLook - targetPosition, Vector3.up);
                    break;

                case CameraMode.Chase:
                default:
                    float steerInput = TruckBrasil.Input.TruckInput.Instance != null ? TruckBrasil.Input.TruckInput.Instance.Steering : 0f;
                    Vector3 dynamicChaseOffset = m_chaseOffset + new Vector3(-steerInput * 1.4f, 0f, 0f);
                    targetPosition = m_target.TransformPoint(dynamicChaseOffset);
                    Vector3 chaseLook = m_target.TransformPoint(new Vector3(steerInput * 2.2f, 2.4f, 6.5f));
                    targetRotation = Quaternion.LookRotation(chaseLook - targetPosition, Vector3.up);
                    break;
            }
        }
    }
}
