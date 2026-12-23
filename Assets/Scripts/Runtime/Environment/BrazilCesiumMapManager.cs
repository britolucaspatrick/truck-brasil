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
    /// Gerencia o carregamento em tela cheia dos mapas 3D reais do Brasil (Cesium for Unity)
    /// e aplica estabilizacao continua de solo (Ground Clamping) para que o caminhao e a carreta
    /// NUNCA caiam no vazio durante trocas de LOD dos tiles 3D do Google Maps.
    /// </summary>
    public class BrazilCesiumMapManager : MonoBehaviour
    {
        [SerializeField] private BrazilHighwayPreset m_activePreset = BrazilHighwayPreset.BR101_PonteRioNiteroi;

        private Coroutine m_landingCoroutine;
        private bool m_isLoadingTiles;
        private float m_loadingProgress;
        private string m_loadingStatus = string.Empty;
        private bool m_cesiumGroundClampActive;
        private float m_lastValidGroundY;

        private TruckVehicleController m_truck;
        private Rigidbody m_truckRb;
        private Rigidbody m_trailerRb;

        public BrazilHighwayPreset ActivePreset => m_activePreset;
        public bool IsLoadingTiles => m_isLoadingTiles;
        public float LoadingProgress => m_loadingProgress;
        public string LoadingStatus => m_loadingStatus;
        public string ActiveDisplayName => GetLocation(m_activePreset).DisplayName;

        public static BrazilMapLocation GetLocation(BrazilHighwayPreset preset) => preset switch
        {
            BrazilHighwayPreset.BR101_PonteRioNiteroi => new BrazilMapLocation
            {
                DisplayName = "PONTE RIO-NITEROI BR-101 (RJ)",
                Latitude = -22.8712,
                Longitude = -43.1538,
                HeightMeters = 45.0,
                HeadingDegrees = 86f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR116_SerraDasAraras => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DAS ARARAS (RJ)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 415.0,
                HeadingDegrees = 215f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.SP160_RodoviaDosImigrantes => new BrazilMapLocation
            {
                DisplayName = "RODOVIA DOS IMIGRANTES (SP)",
                Latitude = -23.9285,
                Longitude = -46.4620,
                HeightMeters = 320.0,
                HeadingDegrees = 155f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR376_SerraDeGuaratuba => new BrazilMapLocation
            {
                DisplayName = "BR-376 SERRA DE GUARATUBA (PR/SC)",
                Latitude = -25.8870,
                Longitude = -48.9250,
                HeightMeters = 520.0,
                HeadingDegrees = 170f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR040_SerraDePetropolis => new BrazilMapLocation
            {
                DisplayName = "BR-040 SERRA DE PETROPOLIS (RJ/MG)",
                Latitude = -22.5590,
                Longitude = -43.2080,
                HeightMeters = 720.0,
                HeadingDegrees = 25f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR116_RegisBittencourt => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DO CAFEZAL (SP/PR)",
                Latitude = -24.0650,
                Longitude = -47.1850,
                HeightMeters = 580.0,
                HeadingDegrees = 225f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR381_FernaoDias => new BrazilMapLocation
            {
                DisplayName = "BR-381 FERNAO DIAS (SP/MG)",
                Latitude = -22.8450,
                Longitude = -46.3050,
                HeightMeters = 890.0,
                HeadingDegrees = 30f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR101_MorroDosCavalos => new BrazilMapLocation
            {
                DisplayName = "BR-101 MORRO DOS CAVALOS (SC)",
                Latitude = -27.7980,
                Longitude = -48.6450,
                HeightMeters = 120.0,
                HeadingDegrees = 185f,
                UseCesium3D = true
            },
            BrazilHighwayPreset.Procedural_Offline => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DO MAR (OFFLINE)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 415.0,
                HeadingDegrees = 0f,
                UseCesium3D = false
            },
            _ => new BrazilMapLocation
            {
                DisplayName = "PONTE RIO-NITEROI BR-101 (RJ)",
                Latitude = -22.8712,
                Longitude = -43.1538,
                HeightMeters = 45.0,
                HeadingDegrees = 86f,
                UseCesium3D = true
            }
        };

        private void Start()
        {
            CacheVehicles();
            ApplyPreset(m_activePreset);
        }

        private void FixedUpdate()
        {
            // Estabilizacao continua no modo Cesium 3D: mantem caminhao e carreta firmes na rua real
            // mesmo quando o Cesium troca tiles de LOD embaixo dos pneus (impede queda no infinito!).
            if (!m_cesiumGroundClampActive || m_isLoadingTiles || m_truckRb == null || m_truckRb.isKinematic)
            {
                return;
            }

            ClampVehicleToRealRoad(m_truckRb, 0.08f, true);
            if (m_trailerRb != null && !m_trailerRb.isKinematic)
            {
                ClampVehicleToRealRoad(m_trailerRb, 0.08f, false);
            }
        }

        private void ClampVehicleToRealRoad(Rigidbody body, float heightOffset, bool updateLastGround)
        {
            Vector3 pos = body.position;
            if (TrySampleGroundAt(pos.x, pos.z, pos.y + 18f, 80f, out float groundY))
            {
                if (updateLastGround) m_lastValidGroundY = groundY;
                float targetY = groundY + heightOffset;
                float newY = Mathf.Lerp(pos.y, targetY, Time.fixedDeltaTime * 14f);
                body.MovePosition(new Vector3(pos.x, newY, pos.z));
            }
            else
            {
                // Tile em troca de LOD: segura a altura atual em vez de despencar no vazio!
                float safeY = Mathf.Max(pos.y, m_lastValidGroundY + heightOffset);
                body.MovePosition(new Vector3(pos.x, safeY, pos.z));
            }

            Vector3 vel = body.linearVelocity;
            if (Mathf.Abs(vel.y) > 0.01f)
            {
                body.linearVelocity = new Vector3(vel.x, 0f, vel.z);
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

        public void SwitchToOfflineMode()
        {
            ApplyPreset(BrazilHighwayPreset.Procedural_Offline);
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

            m_cesiumGroundClampActive = false;
            ToggleProceduralWorld(!loc.UseCesium3D);

            // Neblina bem mais suave no modo Cesium 3D para enxergar as cidades e serras reais ao longe
            RenderSettings.fogDensity = loc.UseCesium3D ? 0.00045f : 0.0028f;

#if HAS_CESIUM_UNITY
            CesiumGeoreference georef = GetComponent<CesiumGeoreference>();
            if (georef == null) georef = FindFirstObjectByType<CesiumGeoreference>();
            Cesium3DTileset tileset = georef != null ? georef.GetComponentInChildren<Cesium3DTileset>(true) : null;
            if (tileset != null)
            {
                tileset.createPhysicsMeshes = true;
                tileset.gameObject.SetActive(loc.UseCesium3D);
            }

            if (loc.UseCesium3D && georef != null)
            {
                georef.SetOriginLongitudeLatitudeHeight(loc.Longitude, loc.Latitude, loc.HeightMeters);
                Debug.Log($"[TruckBrasil] Carregando mapa 3D real: {loc.DisplayName}");
            }
#endif

            if (loc.UseCesium3D)
            {
                if (Application.isPlaying)
                {
                    m_landingCoroutine = StartCoroutine(LoadMapThenPlaceTruck(loc));
                }
            }
            else
            {
                m_isLoadingTiles = false;
                m_loadingProgress = 1f;
                m_loadingStatus = string.Empty;
                SetVehiclesGravity(true);
                PlaceVehiclePair(new Vector3(2.8f, 0.25f, 0f), Quaternion.identity, false);
            }
        }

        private IEnumerator LoadMapThenPlaceTruck(BrazilMapLocation loc)
        {
            m_isLoadingTiles = true;
            m_loadingProgress = 0.05f;
            m_loadingStatus = "Conectando ao Cesium 3D / Google Maps...";

            Quaternion targetRot = Quaternion.Euler(0f, loc.HeadingDegrees, 0f);
            SetVehiclesGravity(false);
            PlaceVehiclePair(new Vector3(0f, 15f, 0f), targetRot, true);

#if HAS_CESIUM_UNITY
            CesiumGeoreference georef = GetComponent<CesiumGeoreference>();
            if (georef == null) georef = FindFirstObjectByType<CesiumGeoreference>();
            Cesium3DTileset tileset = georef != null ? georef.GetComponentInChildren<Cesium3DTileset>(true) : null;
#endif

            yield return new WaitForSeconds(0.8f);

            float timeout = 18f;
            float elapsed = 0f;
            bool groundFound = false;
            Vector3 confirmedGround = Vector3.zero;

            while (elapsed < timeout)
            {
                float tilePct = 0f;
#if HAS_CESIUM_UNITY
                if (tileset != null)
                {
                    tilePct = Mathf.Clamp01(tileset.ComputeLoadProgress() / 100f);
                }
#endif
                if (TryFindRealRoadPointSpiral(out Vector3 candidate))
                {
                    confirmedGround = candidate;
                    groundFound = true;
                }

                float timePct = Mathf.Clamp01(elapsed / 6f);
                float visualPct = groundFound
                    ? Mathf.Clamp01(Mathf.Max(0.75f, tilePct))
                    : Mathf.Clamp01(Mathf.Max(tilePct * 0.7f, timePct * 0.65f));
                m_loadingProgress = Mathf.Max(m_loadingProgress, visualPct);

                if (groundFound)
                {
                    m_loadingStatus = $"Rodovia 3D encontrada! Carregando detalhes ({Mathf.RoundToInt(m_loadingProgress * 100f)}%)...";
                    if (elapsed >= 2.5f && (tilePct >= 0.92f || elapsed >= 5.5f))
                    {
                        break;
                    }
                }
                else
                {
                    m_loadingStatus = $"Baixando relevo e asfalto 3D real ({Mathf.RoundToInt(m_loadingProgress * 100f)}%)...";
                }

                yield return new WaitForSeconds(0.25f);
                elapsed += 0.25f;
            }

            if (groundFound)
            {
                m_loadingProgress = 1f;
                m_loadingStatus = "Posicionando caminhao na rodovia...";
                if (TryFindRealRoadPointSpiral(out Vector3 refined))
                {
                    confirmedGround = refined;
                }

                m_lastValidGroundY = confirmedGround.y;
                // Mantem gravidade desligada no Cesium 3D porque o GroundClamping controla a altura exata na pista real!
                SetVehiclesGravity(false);
                PlaceVehiclePair(confirmedGround + Vector3.up * 0.12f, targetRot, false);
                m_cesiumGroundClampActive = true;

                yield return new WaitForSeconds(0.2f);
                m_isLoadingTiles = false;
                m_landingCoroutine = null;
            }
            else
            {
                Debug.LogWarning($"[TruckBrasil] Nao foi possivel localizar solo 3D em {loc.DisplayName}. Voltando ao modo offline.");
                m_landingCoroutine = null;
                SwitchToOfflineMode();
            }
        }

        private bool TrySampleGroundAt(float x, float z, float startY, float maxDistance, out float groundY)
        {
            Vector3 origin = new Vector3(x, startY, z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, maxDistance);
            float highestY = float.NegativeInfinity;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitT = hits[i].transform;
                if (m_truck != null && (hitT == m_truck.transform || hitT.IsChildOf(m_truck.transform))) continue;
                if (m_trailerRb != null && (hitT == m_trailerRb.transform || hitT.IsChildOf(m_trailerRb.transform))) continue;

                if (hits[i].point.y > highestY)
                {
                    highestY = hits[i].point.y;
                    found = true;
                }
            }

            groundY = found ? highestY : 0f;
            return found;
        }

        private bool TryFindRealRoadPointSpiral(out Vector3 bestPoint)
        {
            Vector2[] offsets =
            {
                Vector2.zero,
                new Vector2(8f, 0f), new Vector2(-8f, 0f),
                new Vector2(0f, 8f), new Vector2(0f, -8f),
                new Vector2(18f, 18f), new Vector2(-18f, -18f),
                new Vector2(18f, -18f), new Vector2(-18f, 18f)
            };

            bestPoint = Vector3.zero;
            for (int o = 0; o < offsets.Length; o++)
            {
                if (TrySampleGroundAt(offsets[o].x, offsets[o].y, 800f, 2000f, out float y))
                {
                    bestPoint = new Vector3(offsets[o].x, y, offsets[o].y);
                    return true;
                }
            }

            return false;
        }

        private void SetVehiclesGravity(bool useGravity)
        {
            if (m_truckRb != null) m_truckRb.useGravity = useGravity;
            if (m_trailerRb != null) m_trailerRb.useGravity = useGravity;
        }

        private void PlaceVehiclePair(Vector3 truckPos, Quaternion truckRot, bool kinematic)
        {
            if (m_truckRb != null)
            {
                if (!m_truckRb.isKinematic)
                {
                    m_truckRb.linearVelocity = Vector3.zero;
                    m_truckRb.angularVelocity = Vector3.zero;
                }
                m_truckRb.isKinematic = true;
                m_truckRb.transform.SetPositionAndRotation(truckPos, truckRot);
            }

            if (m_trailerRb != null)
            {
                if (!m_trailerRb.isKinematic)
                {
                    m_trailerRb.linearVelocity = Vector3.zero;
                    m_trailerRb.angularVelocity = Vector3.zero;
                }
                m_trailerRb.isKinematic = true;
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
