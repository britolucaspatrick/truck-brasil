using System;
using UnityEngine;
#if HAS_CESIUM_UNITY
using CesiumForUnity;
#endif

namespace TruckBrasil.Environment
{
    public enum BrazilHighwayPreset
    {
        BR116_SerraDasAraras,
        SP160_RodoviaDosImigrantes,
        BR376_SerraDeGuaratuba,
        BR101_PonteRioNiteroi,
        BR040_SerraDePetropolis
    }

    [Serializable]
    public struct BrazilMapLocation
    {
        public string DisplayName;
        public double Latitude;
        public double Longitude;
        public double HeightMeters;
    }

    /// <summary>
    /// Gerencia presets de rodovias reais do Brasil usando Cesium for Unity (Google Photorealistic 3D Tiles / Cesium World Terrain).
    /// </summary>
    public class BrazilCesiumMapManager : MonoBehaviour
    {
        [SerializeField] private BrazilHighwayPreset m_activePreset = BrazilHighwayPreset.BR116_SerraDasAraras;

        public BrazilHighwayPreset ActivePreset => m_activePreset;
        public string ActiveDisplayName => GetLocation(m_activePreset).DisplayName;

        public static BrazilMapLocation GetLocation(BrazilHighwayPreset preset) => preset switch
        {
            BrazilHighwayPreset.BR116_SerraDasAraras => new BrazilMapLocation
            {
                DisplayName = "BR-116 Serra das Araras (RJ)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 420.0
            },
            BrazilHighwayPreset.SP160_RodoviaDosImigrantes => new BrazilMapLocation
            {
                DisplayName = "Rodovia dos Imigrantes - Serra do Mar (SP)",
                Latitude = -23.9285,
                Longitude = -46.4620,
                HeightMeters = 480.0
            },
            BrazilHighwayPreset.BR376_SerraDeGuaratuba => new BrazilMapLocation
            {
                DisplayName = "BR-376 Serra de Guaratuba (PR/SC)",
                Latitude = -25.8870,
                Longitude = -48.9250,
                HeightMeters = 580.0
            },
            BrazilHighwayPreset.BR101_PonteRioNiteroi => new BrazilMapLocation
            {
                DisplayName = "BR-101 Ponte Rio-Niteroi (RJ)",
                Latitude = -22.8710,
                Longitude = -43.1530,
                HeightMeters = 75.0
            },
            BrazilHighwayPreset.BR040_SerraDePetropolis => new BrazilMapLocation
            {
                DisplayName = "BR-040 Serra de Petropolis (RJ/MG)",
                Latitude = -22.5590,
                Longitude = -43.2080,
                HeightMeters = 760.0
            },
            _ => new BrazilMapLocation
            {
                DisplayName = "BR-116 Serra das Araras (RJ)",
                Latitude = -22.6815,
                Longitude = -43.8455,
                HeightMeters = 420.0
            }
        };

        public void ApplyPreset(BrazilHighwayPreset preset)
        {
            m_activePreset = preset;
            BrazilMapLocation loc = GetLocation(preset);

#if HAS_CESIUM_UNITY
            CesiumGeoreference georef = GetComponent<CesiumGeoreference>();
            if (georef == null) georef = FindFirstObjectByType<CesiumGeoreference>();
            if (georef != null)
            {
                georef.SetOriginLongitudeLatitudeHeight(loc.Longitude, loc.Latitude, loc.HeightMeters);
                Debug.Log($"[TruckBrasil] Cesium georeference movido para {loc.DisplayName} ({loc.Latitude:F4}, {loc.Longitude:F4})");
            }
#else
            Debug.LogWarning($"[TruckBrasil] Pacote com.cesium.unity ainda nao carregado. Destino selecionado: {loc.DisplayName}");
#endif
        }

        public void NextPreset()
        {
            int count = Enum.GetValues(typeof(BrazilHighwayPreset)).Length;
            int next = ((int)m_activePreset + 1) % count;
            ApplyPreset((BrazilHighwayPreset)next);
        }
    }
}
