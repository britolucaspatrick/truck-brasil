using System;
using UnityEngine;

namespace TruckBrasil.Core
{
    public enum BrazilBiome
    {
        Nordeste = 0,
        Sudeste = 1,
        Sul = 2
    }

    public enum BR101SegmentType
    {
        Normal = 0,
        Bridge = 1,
        Tunnel = 2,
        Coastal = 3
    }

    [Serializable]
    public struct BR101StateEntry
    {
        public string state;
        public string name;
        public float realKm;
        public float gameMeters;
        public float lat;
        public float lon;
        public int biome;
    }

    [Serializable]
    public struct BR101CityEntry
    {
        public string state;
        public string name;
        public float realKm;
        public float gameMeters;
        public float lat;
        public float lon;
        public int biome;
        public bool isLandmark;
    }

    [Serializable]
    public struct BR101Waypoint
    {
        public float s;
        public float km;
        public float x;
        public float y;
        public float z;
        public float lat;
        public float lon;
        public int b;
        public int t;
    }

    [Serializable]
    public class BR101Dataset
    {
        public string name;
        public float scale;
        public float totalRealKm;
        public float totalGameMeters;
        public float stepMeters;
        public BR101StateEntry[] states;
        public BR101CityEntry[] cities;
        public BR101Waypoint[] waypoints;
    }

    public struct BR101Sample
    {
        public double GameMeters;
        public double RealKm;
        public double WorldX;
        public double WorldY;
        public double WorldZ;
        public Vector3 Forward;
        public Vector3 Right;
        public Vector3 Up;
        public float Lat;
        public float Lon;
        public BrazilBiome Biome;
        public BR101SegmentType SegmentType;
    }

    /// <summary>
    /// Carrega e interpola em O(1) todos os 4.650 km da BR-101 (RN ao RS, 12 estados) a partir de Resources/Routes/br101_full.json.
    /// </summary>
    public static class BR101Data
    {
        private static BR101Dataset s_dataset;

        public static BR101Dataset Dataset
        {
            get
            {
                if (s_dataset == null) Load();
                return s_dataset;
            }
        }

        public static bool IsLoaded => Dataset != null && Dataset.waypoints != null && Dataset.waypoints.Length > 1;
        public static double TotalGameMeters => IsLoaded ? Dataset.totalGameMeters : 232500.0;
        public static double TotalRealKm => IsLoaded ? Dataset.totalRealKm : 4650.0;

        public static void Load()
        {
            TextAsset asset = Resources.Load<TextAsset>("Routes/br101_full");
            if (asset == null)
            {
                Debug.LogError("[BR101Data] Arquivo Resources/Routes/br101_full.json nao encontrado!");
                return;
            }
            s_dataset = JsonUtility.FromJson<BR101Dataset>(asset.text);
            Debug.Log($"[BR101Data] Carregado: {s_dataset.name} ({s_dataset.waypoints.Length} waypoints, {s_dataset.states.Length} estados, {s_dataset.cities.Length} cidades).");
        }

        public static BR101Sample SampleAt(double gameMeters)
        {
            if (!IsLoaded)
            {
                return new BR101Sample
                {
                    GameMeters = gameMeters,
                    RealKm = gameMeters * 0.02,
                    WorldX = 0, WorldY = 0, WorldZ = gameMeters,
                    Forward = Vector3.forward, Right = Vector3.right, Up = Vector3.up,
                    Biome = BrazilBiome.Nordeste, SegmentType = BR101SegmentType.Normal
                };
            }

            BR101Waypoint[] wps = s_dataset.waypoints;
            double step = s_dataset.stepMeters;
            double clampedS = Math.Max(0.0, Math.Min(s_dataset.totalGameMeters, gameMeters));
            double fIdx = clampedS / step;
            int idx0 = Mathf.Clamp((int)Math.Floor(fIdx), 0, wps.Length - 2);
            int idx1 = idx0 + 1;
            float t = Mathf.Clamp01((float)(fIdx - idx0));

            BR101Waypoint w0 = wps[idx0];
            BR101Waypoint w1 = wps[idx1];

            double wx = w0.x + (w1.x - w0.x) * t;
            double wy = w0.y + (w1.y - w0.y) * t;
            double wz = w0.z + (w1.z - w0.z) * t;

            // Tangente suave usando vizinhos
            int prev = Mathf.Max(0, idx0 - 1);
            int next = Mathf.Min(wps.Length - 1, idx1 + 1);
            Vector3 tangent = new Vector3(
                wps[next].x - wps[prev].x,
                wps[next].y - wps[prev].y,
                wps[next].z - wps[prev].z
            ).normalized;

            if (tangent.sqrMagnitude < 1e-4f) tangent = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            Vector3 up = Vector3.Cross(tangent, right).normalized;

            return new BR101Sample
            {
                GameMeters = clampedS,
                RealKm = w0.km + (w1.km - w0.km) * t,
                WorldX = wx,
                WorldY = wy,
                WorldZ = wz,
                Forward = tangent,
                Right = right,
                Up = up,
                Lat = Mathf.Lerp(w0.lat, w1.lat, t),
                Lon = Mathf.Lerp(w0.lon, w1.lon, t),
                Biome = (BrazilBiome)(t < 0.5f ? w0.b : w1.b),
                SegmentType = (BR101SegmentType)(t < 0.5f ? w0.t : w1.t)
            };
        }

        public static BR101CityEntry GetNearestCity(double realKm)
        {
            if (!IsLoaded || s_dataset.cities == null || s_dataset.cities.Length == 0)
            {
                return new BR101CityEntry { state = "RN", name = "Touros (KM 0)", realKm = 0f };
            }

            BR101CityEntry best = s_dataset.cities[0];
            double bestDist = Math.Abs(realKm - best.realKm);
            for (int i = 1; i < s_dataset.cities.Length; i++)
            {
                double d = Math.Abs(realKm - s_dataset.cities[i].realKm);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = s_dataset.cities[i];
                }
            }
            return best;
        }

        public static BR101StateEntry GetStateAtKm(double realKm)
        {
            if (!IsLoaded || s_dataset.states == null || s_dataset.states.Length == 0)
            {
                return new BR101StateEntry { state = "RN", name = "Touros" };
            }

            BR101StateEntry current = s_dataset.states[0];
            for (int i = 0; i < s_dataset.states.Length; i++)
            {
                if (realKm >= s_dataset.states[i].realKm)
                {
                    current = s_dataset.states[i];
                }
            }
            return current;
        }
    }
}
