using System;
using UnityEngine;
using TruckBrasil.Vehicle;

namespace TruckBrasil.Core
{
    /// <summary>
    /// Mantém precisão de ponto flutuante (zero tremor) ao longo de todos os 232,5 km jogáveis (4.650 km reais) da BR-101.
    /// Sempre que o caminhão se afasta mais de 750m da origem Unity, desloca o mundo inteiro de volta para (0, y, 0).
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class FloatingOriginShifter : MonoBehaviour
    {
        public static FloatingOriginShifter Instance { get; private set; }

        [SerializeField] private float m_shiftThreshold = 750f;

        public double OriginX { get; private set; }
        public double OriginZ { get; private set; }

        public event Action<Vector3> OnOriginShifted;

        private Transform m_truckTransform;
        private Rigidbody m_truckRb;
        private Rigidbody m_trailerRb;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            CacheVehicles();
        }

        private void CacheVehicles()
        {
            if (m_truckTransform == null)
            {
                TruckVehicleController truck = FindFirstObjectByType<TruckVehicleController>();
                if (truck != null)
                {
                    m_truckTransform = truck.transform;
                    m_truckRb = truck.GetComponent<Rigidbody>();
                }
            }
            if (m_trailerRb == null)
            {
                GameObject trailer = GameObject.Find("Trailer_Bau_3Eixos");
                if (trailer != null) m_trailerRb = trailer.GetComponent<Rigidbody>();
            }
        }

        public void SetOrigin(double worldX, double worldZ)
        {
            OriginX = worldX;
            OriginZ = worldZ;
        }

        public Vector3 WorldToLocal(double worldX, double worldY, double worldZ)
        {
            return new Vector3((float)(worldX - OriginX), (float)worldY, (float)(worldZ - OriginZ));
        }

        public void LocalToWorld(Vector3 localPos, out double worldX, out double worldY, out double worldZ)
        {
            worldX = localPos.x + OriginX;
            worldY = localPos.y;
            worldZ = localPos.z + OriginZ;
        }

        private void LateUpdate()
        {
            if (m_truckTransform == null)
            {
                CacheVehicles();
                if (m_truckTransform == null) return;
            }

            Vector3 pos = m_truckTransform.position;
            if (Mathf.Abs(pos.x) > m_shiftThreshold || Mathf.Abs(pos.z) > m_shiftThreshold)
            {
                Vector3 shift = new Vector3(pos.x, 0f, pos.z);
                OriginX += shift.x;
                OriginZ += shift.z;

                // Desloca caminhão, carreta e câmera principal juntos
                if (m_truckRb != null) m_truckRb.position -= shift;
                m_truckTransform.position -= shift;

                if (m_trailerRb != null)
                {
                    m_trailerRb.position -= shift;
                    m_trailerRb.transform.position -= shift;
                }

                UnityEngine.Camera mainCam = UnityEngine.Camera.main;
                if (mainCam != null)
                {
                    mainCam.transform.position -= shift;
                }

                OnOriginShifted?.Invoke(shift);
            }
        }
    }
}
