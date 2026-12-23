using System;
using System.Collections;
using UnityEngine;
using TruckBrasil.Vehicle;
#if HAS_CESIUM_UNITY
using CesiumForUnity;
#endif

namespace TruckBrasil.Environment
{
    public enum BrazilHighwayPreset
    {
        BR101_PonteRioNiteroi,
        BR116_SerraDasAraras,
        SP160_RodoviaDosImigrantes,
        BR376_SerraDeGuaratuba,
        BR040_SerraDePetropolis,
        BR116_RegisBittencourt,
        BR381_FernaoDias,
        BR101_MorroDosCavalos,
        Procedural_Offline
    }

    [Serializable]
    public struct BrazilMapLocation
    {
        public string DisplayName;
        public double Latitude;
        public double Longitude;
        public double HeightMeters;
        public float HeadingDegrees;
        public bool UseCesium3D;
    }

    /// <summary>
    /// Permite dirigir o caminhão + carreta DIRETAMENTE nas rodovias reais 3D do Brasil via Cesium for Unity
    /// (Google Photorealistic 3D Tiles com colisor físico + pouso automático por Raycast).
    /// </summary>
    public class BrazilCesiumMapManager : MonoBehaviour
    {
        [SerializeField] private BrazilHighwayPreset m_activePreset = BrazilHighwayPreset.BR101_PonteRioNiteroi;

        private Coroutine m_landingCoroutine;
        private bool m_isLoadingTiles;
        private TruckVehicleController m_truck;
        private Rigidbody m_truckRb;
        private Rigidbody m_trailerRb;

        public BrazilHighwayPreset ActivePreset => m_activePreset;
        public bool IsLoadingTiles => m_isLoadingTiles;
        public string ActiveDisplayName => m_isLoadingTiles
            ? $"CARREGANDO 3D: {GetLocation(m_activePreset).DisplayName}"
            : GetLocation(m_activePreset).DisplayName;

        public static BrazilMapLocation GetLocation(BrazilHighwayPreset preset) => preset switch
        {
            BrazilHighwayPreset.BR101_PonteRioNiteroi => new BrazilMapLocation
            {
                DisplayName = "PONTE RIO-NITEROI BR-101 (RJ)",
                Latitude = -22.8712,
                Longitude = -43.1538,
                HeightMeters = 60.0,
                HeadingDegrees = 86f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR116_SerraDasAraras => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DAS ARARAS (RJ)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 410.0,
                HeadingDegrees = 215f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.SP160_RodoviaDosImigrantes => new BrazilMapLocation
            {
                DisplayName = "RODOVIA DOS IMIGRANTES (SP)",
                Latitude = -23.9285,
                Longitude = -46.4620,
                HeightMeters = 460.0,
                HeadingDegrees = 155f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR376_SerraDeGuaratuba => new BrazilMapLocation
            {
                DisplayName = "BR-376 SERRA DE GUARATUBA (PR/SC)",
                Latitude = -25.8870,
                Longitude = -48.9250,
                HeightMeters = 570.0,
                HeadingDegrees = 170f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR040_SerraDePetropolis => new BrazilMapLocation
            {
                DisplayName = "BR-040 SERRA DE PETROPOLIS (RJ/MG)",
                Latitude = -22.5590,
                Longitude = -43.2080,
                HeightMeters = 750.0,
                HeadingDegrees = 25f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR116_RegisBittencourt => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DO CAFEZAL (SP/PR)",
                Latitude = -24.0650,
                Longitude = -47.1850,
                HeightMeters = 595.0,
                HeadingDegrees = 225f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR381_FernaoDias => new BrazilMapLocation
            {
                DisplayName = "BR-381 FERNAO DIAS (SP/MG)",
                Latitude = -22.8450,
                Longitude = -46.3050,
                HeightMeters = 930.0,
                HeadingDegrees = 30f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR101_MorroDosCavalos => new BrazilMapLocation
            {
                DisplayName = "BR-101 MORRO DOS CAVALOS (SC)",
                Latitude = -27.7980,
                Longitude = -48.6450,
                HeightMeters = 125.0,
                HeadingDegrees = 185f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.Procedural_Offline => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DO MAR (OFFLINE)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 410.0,
                HeadingDegrees = 0f,
                UseCesium3D = false
            },
            _ => new BrazilMapLocation
            {
                DisplayName = "PONTE RIO-NITEROI BR-101 (RJ)",
                Latitude = -22.8712,
                Longitude = -43.1538,
                HeightMeters = 60.0,
                HeadingDegrees = 86f,
                UseCesium3D = true
            }
        };

        private void Start()
        {
            CacheVehicles();
            ApplyPreset(m_activePreset);
        }

        private void Update()
        {
            // Rede de segurança: se o caminhão cair fora da estrada real, recoloca automaticamente na pista
            if (!m_isLoadingTiles && m_truck != null && m_truck.transform.position.y < -140f)
            {
                ApplyPreset(m_activePreset);
            }
        }

        private void CacheVehicles()
        {
            if (m_truck == null)
            {
                m_truck = FindFirstObjectByType<TruckVehicleController>();
                if (m_truck != null) m_truckRb = m_truck.GetComponent<Rigidbody>();
            }
            if (m_trailerRb == null)
            {
                GameObject trailerObj = GameObject.Find("Trailer_Bau_3Eixos");
                if (trailerObj != null) m_trailerRb = trailerObj.GetComponent<Rigidbody>();
            }
        }

        public void ApplyPreset(BrazilHighwayPreset preset)
        {
            CacheVehicles();
            m_activePreset = preset;
            BrazilMapLocation loc = GetLocation(preset);

            if (m_landingCoroutine != null)
            {
                StopCoroutine(m_landingCoroutine);
                m_landingCoroutine = null;
            }

            // No modo Cesium 3D: oculta TODA a rodovia procedural e o tráfego offline para dirigir direto na rua real!
            ToggleProceduralWorld(!loc.UseCesium3D);

#if HAS_CESIUM_UNITY
            CesiumGeoreference georef = GetComponent<CesiumGeoreference>();
            if (georef == null) georef = FindFirstObjectByType<CesiumGeoreference>();
            if (georef != null)
            {
                Cesium3DTileset tileset = georef.GetComponentInChildren<Cesium3DTileset>(true);
                if (tileset != null)
                {
                    tileset.createPhysicsMeshes = true;
                    tileset.gameObject.SetActive(loc.UseCesium3D);
                }

                if (loc.UseCesium3D)
                {
                    georef.SetOriginLongitudeLatitudeHeight(loc.Longitude, loc.Latitude, loc.HeightMeters);
                    Debug.Log($"[TruckBrasil] Cesium 3D Real Road -> {loc.DisplayName} ({loc.Latitude:F4}, {loc.Longitude:F4})");
                }
            }
#endif

            if (loc.UseCesium3D)
            {
                if (Application.isPlaying)
                {
                    m_landingCoroutine = StartCoroutine(WaitForCesiumGroundAndLand(loc));
                }
            }
            else
            {
                m_isLoadingTiles = false;
                PlaceVehiclePair(new Vector3(2.8f, 0.25f, 0f), Quaternion.identity, false);
            }
        }

        private IEnumerator WaitForCesiumGroundAndLand(BrazilMapLocation loc)
        {
            m_isLoadingTiles = true;
            Quaternion targetRot = Quaternion.Euler(0f, loc.HeadingDegrees, 0f);

            // Segura o caminhão no ar enquanto os blocos 3D do Google Maps carregam o colisor
            PlaceVehiclePair(new Vector3(0f, 35f, 0f), targetRot, true);

            // Aguarda um instante para o Cesium iniciar o streaming da nova coordenada
            yield return new WaitForSeconds(0.8f);

            float timeout = 12f;
            float elapsed = 0f;
            bool landed = false;

            while (elapsed < timeout)
            {
                if (TryFindRealRoadPoint(out Vector3 groundPoint))
                {
                    PlaceVehiclePair(groundPoint + Vector3.up * 0.45f, targetRot, false);
                    landed = true;
                    Debug.Log($"[TruckBrasil] Caminhao pousado na rua real 3D em Y={groundPoint.y:F2}m ({loc.DisplayName})");
                    break;
                }

                yield return new WaitForSeconds(0.25f);
                elapsed += 0.25f;
            }

            if (!landed)
            {
                // Fallback seguro caso o celular esteja sem internet
                PlaceVehiclePair(new Vector3(0f, 5f, 0f), targetRot, false);
                Debug.LogWarning("[TruckBrasil] Tempo esgotado aguardando colisor 3D do Cesium (verifique conexao com a internet).");
            }

            m_isLoadingTiles = false;
            m_landingCoroutine = null;
        }

        private bool TryFindRealRoadPoint(out Vector3 hitPoint)
        {
            Vector3 origin = new Vector3(0f, 300f, 0f);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 700f);
            float highestY = float.NegativeInfinity;
            bool found = false;
            hitPoint = Vector3.zero;

            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitT = hits[i].transform;
                // Ignora colisores do próprio caminhão ou carreta
                if (m_truck != null && (hitT == m_truck.transform || hitT.IsChildOf(m_truck.transform))) continue;
                if (m_trailerRb != null && (hitT == m_trailerRb.transform || hitT.IsChildOf(m_trailerRb.transform))) continue;

                if (hits[i].point.y > highestY)
                {
                    highestY = hits[i].point.y;
                    hitPoint = hits[i].point;
                    found = true;
                }
            }

            return found;
        }

        private void PlaceVehiclePair(Vector3 truckPos, Quaternion truckRot, bool kinematic)
        {
            if (m_truckRb != null)
            {
                m_truckRb.isKinematic = true;
                m_truckRb.linearVelocity = Vector3.zero;
                m_truckRb.angularVelocity = Vector3.zero;
                m_truckRb.transform.SetPositionAndRotation(truckPos, truckRot);
            }

            if (m_trailerRb != null)
            {
                m_trailerRb.isKinematic = true;
                m_trailerRb.linearVelocity = Vector3.zero;
                m_trailerRb.angularVelocity = Vector3.zero;
                Vector3 trailerPos = truckPos - (truckRot * Vector3.forward) * 7.25f;
                m_trailerRb.transform.SetPositionAndRotation(trailerPos, truckRot);
            }

            if (!kinematic)
            {
                if (m_truckRb != null) m_truckRb.isKinematic = false;
                if (m_trailerRb != null) m_trailerRb.isKinematic = false;
            }
        }

        private static void ToggleProceduralWorld(bool showProcedural)
        {
            HighwayProceduralRenderer hw = FindFirstObjectByType<HighwayProceduralRenderer>(FindObjectsInactive.Include);
            if (hw != null)
            {
                hw.gameObject.SetActive(showProcedural);
            }

            HighwayTrafficManager traffic = FindFirstObjectByType<HighwayTrafficManager>(FindObjectsInactive.Include);
            if (traffic != null)
            {
                traffic.gameObject.SetActive(showProcedural);
            }
        }

        public void NextPreset()
        {
            int count = Enum.GetValues(typeof(BrazilHighwayPreset)).Length;
            int next = ((int)m_activePreset + 1) % count;
            ApplyPreset((BrazilHighwayPreset)next);
        }
    }
}
