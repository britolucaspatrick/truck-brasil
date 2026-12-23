using UnityEngine;
using TruckBrasil.Core;
using TruckBrasil.Vehicle;

namespace TruckBrasil.Environment
{
    /// <summary>
    /// Gerencia as 3 rodovias brasileiras 100% offline e de alta performance (60 FPS Android):
    /// BR-116 Serra das Araras, Ponte Rio-Niterói BR-101 e Rodovia dos Imigrantes SP-160.
    /// </summary>
    public class BrazilRouteManager : MonoBehaviour
    {
        [SerializeField] private BrazilRouteId m_activeRoute = BrazilRouteId.BR116_SerraDasAraras;

        public BrazilRouteId ActiveRoute => m_activeRoute;
        public string ActiveDisplayName => m_activeRoute.GetDisplayName();

        private void Awake()
        {
            HighwaySpline.ActiveRoute = m_activeRoute;
        }

        public void SelectRoute(BrazilRouteId route)
        {
            m_activeRoute = route;
            HighwaySpline.ActiveRoute = route;

            HighwayProceduralRenderer hw = FindFirstObjectByType<HighwayProceduralRenderer>();
            if (hw != null)
            {
                hw.RebuildHighway();
            }

            HighwayTrafficManager traffic = FindFirstObjectByType<HighwayTrafficManager>();
            if (traffic != null)
            {
                traffic.RespawnTraffic();
            }

            RepositionTruckAndTrailer();
        }

        public void NextRoute()
        {
            SelectRoute(m_activeRoute.Next());
        }

        private void RepositionTruckAndTrailer()
        {
            SplineSample startSample = HighwaySpline.Sample(0f);
            Vector3 truckPos = startSample.Position + startSample.Right * 2.8f + Vector3.up * 0.25f;
            Quaternion truckRot = Quaternion.LookRotation(startSample.Forward, Vector3.up);

            TruckVehicleController truck = FindFirstObjectByType<TruckVehicleController>();
            if (truck != null)
            {
                Rigidbody rb = truck.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.position = truckPos;
                    rb.rotation = truckRot;
                }
                truck.transform.SetPositionAndRotation(truckPos, truckRot);
            }

            GameObject trailerObj = GameObject.Find("Trailer_Bau_3Eixos");
            if (trailerObj != null)
            {
                Vector3 trailerPos = truckPos - startSample.Forward * 7.25f;
                Rigidbody trb = trailerObj.GetComponent<Rigidbody>();
                if (trb != null)
                {
                    trb.linearVelocity = Vector3.zero;
                    trb.angularVelocity = Vector3.zero;
                    trb.position = trailerPos;
                    trb.rotation = truckRot;
                }
                trailerObj.transform.SetPositionAndRotation(trailerPos, truckRot);
            }
        }
    }
}
