using System;
using UnityEngine;
#if HAS_CESIUM_UNITY
using CesiumForUnity;
#endif

namespace TruckBrasil.Environment
{
    public enum BrazilHighwayPreset
    {
        Procedural_Offline,
        BR116_SerraDasAraras,
        SP160_RodoviaDosImigrantes,
        BR376_SerraDeGuaratuba,
        BR101_PonteRioNiteroi,
        BR040_SerraDePetropolis,
        BR116_RegisBittencourt,
        BR381_FernaoDias,
        BR101_MorroDosCavalos
    }

    [Serializable]
    public struct BrazilMapLocation
    {
        public string DisplayName;
        public double Latitude;
        public double Longitude;
        public double HeightMeters;
        public bool UseCesium3D;
    }

    /// <summary>
    /// Gerencia o modo offline (BR-116 procedural) e todos os 8 mapas reais do Brasil em 3D via Cesium for Unity.
    /// Ao ativar qualquer rota Cesium 3D, oculta o terreno procedural lateral para revelar o mapa real 3D do Google Maps ao redor da rodovia.
    /// </summary>
    public class BrazilCesiumMapManager : MonoBehaviour
    {
        [SerializeField] private BrazilHighwayPreset m_activePreset = BrazilHighwayPreset.BR116_SerraDasAraras;

        public BrazilHighwayPreset ActivePreset => m_activePreset;
        public string ActiveDisplayName => GetLocation(m_activePreset).DisplayName;

        public static BrazilMapLocation GetLocation(BrazilHighwayPreset preset) => preset switch
        {
            BrazilHighwayPreset.Procedural_Offline => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DO MAR (OFFLINE)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 435.0,
                UseCesium3D = false
            },
            BrazilHighwayPreset.BR116_SerraDasAraras => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DAS ARARAS (RJ)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 420.0,
                UseCesium3D = true
            },
            BrazilHighwayPreset.SP160_RodoviaDosImigrantes => new BrazilMapLocation
            {
                DisplayName = "RODOVIA DOS IMIGRANTES (SP)",
                Latitude = -23.9285,
                Longitude = -46.4620,
                HeightMeters = 470.0,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR376_SerraDeGuaratuba => new BrazilMapLocation
            {
                DisplayName = "BR-376 SERRA DE GUARATUBA (PR/SC)",
                Latitude = -25.8870,
                Longitude = -48.9250,
                HeightMeters = 580.0,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR101_PonteRioNiteroi => new BrazilMapLocation
            {
                DisplayName = "PONTE RIO-NITEROI BR-101 (RJ)",
                Latitude = -22.8710,
                Longitude = -43.1530,
                HeightMeters = 72.0,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR040_SerraDePetropolis => new BrazilMapLocation
            {
                DisplayName = "BR-040 SERRA DE PETROPOLIS (RJ/MG)",
                Latitude = -22.5590,
                Longitude = -43.2080,
                HeightMeters = 760.0,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR116_RegisBittencourt => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DO CAFEZAL (SP/PR)",
                Latitude = -24.0650,
                Longitude = -47.1850,
                HeightMeters = 605.0,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR381_FernaoDias => new BrazilMapLocation
            {
                DisplayName = "BR-381 FERNAO DIAS (SP/MG)",
                Latitude = -22.8450,
                Longitude = -46.3050,
                HeightMeters = 940.0,
                UseCesium3D = true
            },
            BrazilHighwayPreset.BR101_MorroDosCavalos => new BrazilMapLocation
            {
                DisplayName = "BR-101 MORRO DOS CAVALOS (SC)",
                Latitude = -27.7980,
                Longitude = -48.6450,
                HeightMeters = 135.0,
                UseCesium3D = true
            },
            _ => new BrazilMapLocation
            {
                DisplayName = "BR-116 SERRA DAS ARARAS (RJ)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 420.0,
                UseCesium3D = true
            }
        };

        private void Start()
        {
            // Apply after HighwayProceduralRenderer generates its terrain children
            Invoke(nameof(ApplyCurrentPreset), 0.15f);
        }

        private void ApplyCurrentPreset()
        {
            ApplyPreset(m_activePreset);
        }

        public void ApplyPreset(BrazilHighwayPreset preset)
        {
            m_activePreset = preset;
            BrazilMapLocation loc = GetLocation(preset);

            // Toggle procedural Serra hills & trees so Cesium 3D real-world terrain is 100% visible!
            ToggleProceduralSurroundings(!loc.UseCesium3D);

#if HAS_CESIUM_UNITY
            CesiumGeoreference georef = GetComponent<CesiumGeoreference>();
            if (georef == null) georef = FindFirstObjectByType<CesiumGeoreference>();
            if (georef != null)
            {
                Cesium3DTileset tileset = georef.GetComponentInChildren<Cesium3DTileset>(true);
                if (tileset != null)
                {
                    tileset.gameObject.SetActive(loc.UseCesium3D);
                }

                if (loc.UseCesium3D)
                {
                    georef.SetOriginLongitudeLatitudeHeight(loc.Longitude, loc.Latitude, loc.HeightMeters);
                    Debug.Log($"[TruckBrasil] Cesium 3D ativo -> {loc.DisplayName} ({loc.Latitude:F4}, {loc.Longitude:F4}, {loc.HeightMeters:F0}m)");
                }
                else
                {
                    Debug.Log("[TruckBrasil] Modo Offline BR-116 Procedural ativo.");
                }
            }
#else
            Debug.LogWarning($"[TruckBrasil] Pacote com.cesium.unity nao carregado. Destino selecionado: {loc.DisplayName}");
#endif
        }

        private static void ToggleProceduralSurroundings(bool showProceduralHills)
        {
            HighwayProceduralRenderer hw = FindFirstObjectByType<HighwayProceduralRenderer>();
            if (hw == null) return;

            Transform t = hw.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform child = t.GetChild(i);
                string n = child.name;
                if (n == "SerraTerrain_Left" || n == "SerraTerrain_Right" || n == "BR116_Scenery")
                {
                    child.gameObject.SetActive(showProceduralHills);
                }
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
