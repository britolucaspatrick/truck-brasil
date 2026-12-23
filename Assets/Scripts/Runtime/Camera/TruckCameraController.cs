using UnityEngine;
using TruckBrasil.Core;
using TruckBrasil.Vehicle;

namespace TruckBrasil.Camera
{
    public class TruckCameraController : MonoBehaviour
    {
        [SerializeField] private Transform m_target;
        [SerializeField] private Vector3 m_cabOffset = new Vector3(-0.55f, 2.75f, 3.35f);
        [SerializeField] private Vector3 m_chaseOffset = new Vector3(0f, 5.2f, -12.5f);
        [SerializeField] private float m_smoothSpeed = 8f;

        private CameraMode m_currentMode = CameraMode.Chase;
        private float m_orbitAngle = 28f;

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
            if (m_target == null)
            {
                TruckVehicleController truck = FindFirstObjectByType<TruckVehicleController>();
                if (truck != null) m_target = truck.transform;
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
                transform.position = targetPosition;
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
                    Vector3 cabLookPoint = m_target.TransformPoint(new Vector3(-0.3f, 2.2f, 25f));
                    targetRotation = Quaternion.LookRotation(cabLookPoint - targetPosition, Vector3.up);
                    break;

                case CameraMode.Orbit:
                    m_orbitAngle += Time.deltaTime * 12f;
                    float rad = m_orbitAngle * Mathf.Deg2Rad;
                    Vector3 orbitOffset = new Vector3(Mathf.Sin(rad) * 12.5f, 4.8f, -Mathf.Cos(rad) * 12.5f);
                    targetPosition = m_target.TransformPoint(orbitOffset);
                    Vector3 orbitLook = m_target.TransformPoint(new Vector3(0f, 1.8f, 0.5f));
                    targetRotation = Quaternion.LookRotation(orbitLook - targetPosition, Vector3.up);
                    break;

                case CameraMode.Chase:
                default:
                    targetPosition = m_target.TransformPoint(m_chaseOffset);
                    Vector3 chaseLook = m_target.TransformPoint(new Vector3(0f, 2.2f, 8.0f));
                    targetRotation = Quaternion.LookRotation(chaseLook - targetPosition, Vector3.up);
                    break;
            }
        }
    }
}
