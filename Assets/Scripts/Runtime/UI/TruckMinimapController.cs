using UnityEngine;
using UnityEngine.UI;
using TruckBrasil.Vehicle;
using TruckBrasil.Environment;

namespace TruckBrasil.UI
{
    /// <summary>
    /// Controla o Minimapa GPS em tempo real (visão aérea ortográfica do mapa 3D/Cesium)
    /// e o Mapa Expandido em tela cheia com zoom (+/-), bússola, coordenadas e troca de rota.
    /// </summary>
    public class TruckMinimapController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private UnityEngine.Camera m_minimapCamera;
        [SerializeField] private Transform m_truckTarget;
        [SerializeField] private TruckVehicleController m_truckController;
        [SerializeField] private BrazilCesiumMapManager m_cesiumMapManager;

        [Header("Minimap Widget UI")]
        [SerializeField] private RawImage m_minimapRawImage;
        [SerializeField] private Button m_minimapExpandButton;
        [SerializeField] private RectTransform m_minimapPlayerArrow;
        [SerializeField] private Text m_minimapCompassText;

        [Header("Full-Screen Expanded Map UI")]
        [SerializeField] private GameObject m_expandedMapOverlay;
        [SerializeField] private RawImage m_expandedMapRawImage;
        [SerializeField] private RectTransform m_expandedPlayerArrow;
        [SerializeField] private Text m_expandedTitleText;
        [SerializeField] private Text m_expandedCoordsText;
        [SerializeField] private Text m_expandedStatsText;
        [SerializeField] private Button m_closeExpandedButton;
        [SerializeField] private Button m_zoomInButton;
        [SerializeField] private Button m_zoomOutButton;
        [SerializeField] private Button m_expandedNextRouteButton;

        [Header("Camera Zoom Settings")]
        [SerializeField] private float m_minimapOrthoSize = 115f;
        [SerializeField] private float m_expandedOrthoSize = 360f;
        [SerializeField] private float m_minZoomSize = 75f;
        [SerializeField] private float m_maxZoomSize = 950f;

        private RenderTexture m_renderTexture;
        private bool m_isExpanded;

        private void Awake()
        {
            m_renderTexture = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32)
            {
                name = "TruckBrasil_MinimapRT",
                filterMode = FilterMode.Bilinear
            };
            m_renderTexture.Create();

            if (m_minimapCamera != null)
            {
                m_minimapCamera.targetTexture = m_renderTexture;
                m_minimapCamera.orthographic = true;
                m_minimapCamera.orthographicSize = m_minimapOrthoSize;
            }

            if (m_minimapRawImage != null) m_minimapRawImage.texture = m_renderTexture;
            if (m_expandedMapRawImage != null) m_expandedMapRawImage.texture = m_renderTexture;
        }

        private void Start()
        {
            if (m_truckController == null) m_truckController = FindFirstObjectByType<TruckVehicleController>();
            if (m_truckTarget == null && m_truckController != null) m_truckTarget = m_truckController.transform;
            if (m_cesiumMapManager == null) m_cesiumMapManager = FindFirstObjectByType<BrazilCesiumMapManager>();

            if (m_minimapExpandButton != null)
            {
                m_minimapExpandButton.onClick.AddListener(OpenExpandedMap);
            }
            if (m_closeExpandedButton != null)
            {
                m_closeExpandedButton.onClick.AddListener(CloseExpandedMap);
            }
            if (m_zoomInButton != null)
            {
                m_zoomInButton.onClick.AddListener(() => AdjustExpandedZoom(0.72f));
            }
            if (m_zoomOutButton != null)
            {
                m_zoomOutButton.onClick.AddListener(() => AdjustExpandedZoom(1.38f));
            }
            if (m_expandedNextRouteButton != null)
            {
                m_expandedNextRouteButton.onClick.AddListener(() =>
                {
                    if (m_cesiumMapManager == null) m_cesiumMapManager = FindFirstObjectByType<BrazilCesiumMapManager>();
                    if (m_cesiumMapManager != null)
                    {
                        CloseExpandedMap();
                        m_cesiumMapManager.NextPreset();
                    }
                });
            }

            if (m_expandedMapOverlay != null)
            {
                m_expandedMapOverlay.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (m_minimapCamera != null) m_minimapCamera.targetTexture = null;
            if (m_renderTexture != null)
            {
                m_renderTexture.Release();
                Destroy(m_renderTexture);
            }
        }

        public void OpenExpandedMap()
        {
            m_isExpanded = true;
            if (m_expandedMapOverlay != null) m_expandedMapOverlay.SetActive(true);
            if (m_minimapCamera != null) m_minimapCamera.orthographicSize = m_expandedOrthoSize;
        }

        public void CloseExpandedMap()
        {
            m_isExpanded = false;
            if (m_expandedMapOverlay != null) m_expandedMapOverlay.SetActive(false);
            if (m_minimapCamera != null) m_minimapCamera.orthographicSize = m_minimapOrthoSize;
        }

        private void AdjustExpandedZoom(float multiplier)
        {
            m_expandedOrthoSize = Mathf.Clamp(m_expandedOrthoSize * multiplier, m_minZoomSize, m_maxZoomSize);
            if (m_isExpanded && m_minimapCamera != null)
            {
                m_minimapCamera.orthographicSize = m_expandedOrthoSize;
            }
        }

        private void LateUpdate()
        {
            if (m_truckTarget == null || m_minimapCamera == null) return;

            Vector3 truckPos = m_truckTarget.position;
            float yaw = m_truckTarget.eulerAngles.y;

            if (m_isExpanded)
            {
                // Mapa expandido orientado ao Norte (Norte para cima, estilo Google Maps / GPS rodoviário)
                m_minimapCamera.transform.position = new Vector3(truckPos.x, truckPos.y + 420f, truckPos.z);
                m_minimapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                if (m_expandedPlayerArrow != null)
                {
                    m_expandedPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, -yaw);
                }
                UpdateExpandedTelemetry(yaw, truckPos.y);
            }
            else
            {
                // Minimapa acompanha a direção do caminhão (frente sempre para cima!)
                m_minimapCamera.transform.position = new Vector3(truckPos.x, truckPos.y + 260f, truckPos.z);
                m_minimapCamera.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
                if (m_minimapPlayerArrow != null)
                {
                    m_minimapPlayerArrow.localRotation = Quaternion.identity;
                }
            }

            if (m_minimapCompassText != null)
            {
                m_minimapCompassText.text = $"GPS  {GetCardinalDirection(yaw)}  ({Mathf.RoundToInt(yaw):000}°)";
            }
        }

        private void UpdateExpandedTelemetry(float yaw, float unityY)
        {
            BrazilMapLocation loc = m_cesiumMapManager != null
                ? BrazilCesiumMapManager.GetLocation(m_cesiumMapManager.ActivePreset)
                : BrazilCesiumMapManager.GetLocation(BrazilHighwayPreset.BR101_PonteRioNiteroi);

            if (m_expandedTitleText != null)
            {
                m_expandedTitleText.text = $"MAPA DETALHADO  |  {loc.DisplayName.ToUpperInvariant()}";
            }

            if (m_expandedCoordsText != null)
            {
                double alt = loc.HeightMeters + unityY;
                m_expandedCoordsText.text = $"GPS: {loc.Latitude:F4}, {loc.Longitude:F4}   |   ALT: {alt:F0}m   |   RUMO: {GetCardinalDirection(yaw)} ({Mathf.RoundToInt(yaw)}°)   |   ZOOM: {Mathf.RoundToInt(m_expandedOrthoSize * 2f)}m";
            }

            if (m_expandedStatsText != null && m_truckController != null)
            {
                var tel = m_truckController.Telemetry;
                m_expandedStatsText.text = $"VEL: {tel.DisplaySpeedKmh} km/h   |   MARCHA: {tel.GearLabel}   |   PERCORRIDO: {m_truckController.DistanceKm:0.0} km   |   DIESEL: {Mathf.RoundToInt(tel.FuelPercent)}%";
            }
        }

        private static string GetCardinalDirection(float yaw)
        {
            float normalized = ((yaw % 360f) + 360f) % 360f;
            if (normalized >= 337.5f || normalized < 22.5f) return "N";
            if (normalized < 67.5f) return "NE";
            if (normalized < 112.5f) return "L";
            if (normalized < 157.5f) return "SE";
            if (normalized < 202.5f) return "S";
            if (normalized < 247.5f) return "SO";
            if (normalized < 292.5f) return "O";
            return "NO";
        }
    }
}
