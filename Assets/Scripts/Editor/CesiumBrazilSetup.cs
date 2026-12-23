#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using TruckBrasil.Environment;
using CesiumForUnity;

namespace TruckBrasil.Editor
{
    public static class CesiumBrazilSetup
    {
        // Cesium ion official public asset IDs:
        // 2275207 = Google Photorealistic 3D Tiles
        // 1       = Cesium World Terrain
        private const long GooglePhotorealistic3DTilesAssetId = 2275207;

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Adicionar Mapa Real 3D (Brasil)")]
        public static void AddCesiumBrazilWorld()
        {
            CesiumGeoreference georef = Object.FindFirstObjectByType<CesiumGeoreference>();
            if (georef == null)
            {
                GameObject geoObj = new GameObject("CesiumGeoreference_Brasil");
                georef = geoObj.AddComponent<CesiumGeoreference>();
            }

            BrazilCesiumMapManager mapManager = georef.GetComponent<BrazilCesiumMapManager>();
            if (mapManager == null)
            {
                mapManager = georef.gameObject.AddComponent<BrazilCesiumMapManager>();
            }

            // Ensure Google Photorealistic 3D Tiles tileset exists under CesiumGeoreference
            Cesium3DTileset tileset = georef.GetComponentInChildren<Cesium3DTileset>();
            if (tileset == null)
            {
                GameObject tilesetObj = new GameObject("Google_Photorealistic_3D_Tiles_Brasil");
                tilesetObj.transform.SetParent(georef.transform, false);
                tileset = tilesetObj.AddComponent<Cesium3DTileset>();
                tileset.ionAssetID = GooglePhotorealistic3DTilesAssetId;
                tileset.createPhysicsMeshes = true;
                tileset.maximumScreenSpaceError = 16.0f;
            }

            // Attach CesiumOriginShift to main camera so floating point precision stays crisp while driving
            UnityEngine.Camera mainCam = UnityEngine.Camera.main;
            if (mainCam != null && mainCam.GetComponent<CesiumOriginShift>() == null)
            {
                mainCam.gameObject.AddComponent<CesiumOriginShift>();
            }

            mapManager.ApplyPreset(BrazilHighwayPreset.BR116_SerraDasAraras);
            Selection.activeGameObject = georef.gameObject;
            EditorUtility.DisplayDialog(
                "Cesium Brasil Configurado",
                "CesiumGeoreference + Google Photorealistic 3D Tiles adicionados na cena (BR-116 Serra das Araras).\n\n" +
                "Lembre-se de conectar sua conta gratuita no menu Cesium > Cesium (Connect to Cesium ion) para carregar os blocos 3D.",
                "OK");
        }

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Ir para BR-116 Serra das Araras (RJ)")]
        public static void GoToSerraDasAraras() => MoveToPreset(BrazilHighwayPreset.BR116_SerraDasAraras);

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Ir para Rodovia dos Imigrantes (SP)")]
        public static void GoToImigrantes() => MoveToPreset(BrazilHighwayPreset.SP160_RodoviaDosImigrantes);

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Ir para BR-376 Serra de Guaratuba (PR-SC)")]
        public static void GoToGuaratuba() => MoveToPreset(BrazilHighwayPreset.BR376_SerraDeGuaratuba);

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Ir para Ponte Rio-Niteroi BR-101 (RJ)")]
        public static void GoToPonteRioNiteroi() => MoveToPreset(BrazilHighwayPreset.BR101_PonteRioNiteroi);

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Ir para BR-040 Serra de Petropolis (RJ-MG)")]
        public static void GoToPetropolis() => MoveToPreset(BrazilHighwayPreset.BR040_SerraDePetropolis);

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Ir para BR-116 Serra do Cafezal - Regis (SP-PR)")]
        public static void GoToRegis() => MoveToPreset(BrazilHighwayPreset.BR116_RegisBittencourt);

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Ir para BR-381 Fernao Dias - Mantiqueira (SP-MG)")]
        public static void GoToFernaoDias() => MoveToPreset(BrazilHighwayPreset.BR381_FernaoDias);

        [MenuItem("Truck Brasil/Mapas Reais (Cesium)/Ir para BR-101 Morro dos Cavalos (SC)")]
        public static void GoToMorroDosCavalos() => MoveToPreset(BrazilHighwayPreset.BR101_MorroDosCavalos);

        private static void MoveToPreset(BrazilHighwayPreset preset)
        {
            BrazilCesiumMapManager mgr = Object.FindFirstObjectByType<BrazilCesiumMapManager>();
            if (mgr == null)
            {
                AddCesiumBrazilWorld();
                mgr = Object.FindFirstObjectByType<BrazilCesiumMapManager>();
            }
            if (mgr != null)
            {
                mgr.ApplyPreset(preset);
            }
        }
    }
}
#endif
