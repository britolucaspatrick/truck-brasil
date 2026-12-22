using UnityEngine;
using TruckBrasil.Core;

namespace TruckBrasil.Camera
{
    public class TruckCameraController : MonoBehaviour
    {
        [SerializeField] private Transform m_target;
        [SerializeField] private Vector3 m_cabOffset = new Vector3(0f, 2.2f, 1.2f);
        [SerializeField] private Vector3 m_chaseOffset = new Vector3(0f, 4.5f, -10f);
        [SerializeField] private float m_smoothSpeed = 10f;

        private CameraMode m_currentMode = CameraMode.Cab;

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

        private void LateUpdate()
        {
            if (m_target == null) return;

            Vector3 targetPosition;
            Quaternion targetRotation;

            switch (m_currentMode)
            {
                case CameraMode.Cab:
                    targetPosition = m_target.TransformPoint(m_cabOffset);
                    targetRotation = m_target.rotation;
                    break;
                case CameraMode.Chase:
                    targetPosition = m_target.TransformPoint(m_chaseOffset);
                    targetRotation = Quaternion.LookRotation(m_target.position - transform.position, Vector3.up);
                    break;
                case CameraMode.Orbit:
                default:
                    Vector3 orbitOffset = new Vector3(0f, 6f, -14f);
                    targetPosition = m_target.TransformPoint(orbitOffset);
                    targetRotation = Quaternion.LookRotation(m_target.position - transform.position, Vector3.up);
                    break;
            }

            transform.position = Vector3.Lerp(transform.position, targetPosition, Time.deltaTime * m_smoothSpeed);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * m_smoothSpeed);
        }
    }
}
