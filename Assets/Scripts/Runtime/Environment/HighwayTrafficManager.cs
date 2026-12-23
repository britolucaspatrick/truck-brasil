using System.Collections.Generic;
using UnityEngine;
using TruckBrasil.Core;

namespace TruckBrasil.Environment
{
    /// <summary>
    /// Tráfego IA contínuo ao longo de 100% da BR-101 (acompanha o caminhão em uma janela de ±550m com Floating Origin).
    /// Usa malhas procedurais puras (zero CreatePrimitive) para 60 FPS limpos no Android.
    /// </summary>
    public class HighwayTrafficManager : MonoBehaviour
    {
        [Header("Shared Materials")]
        [SerializeField] private Material m_glassMaterial;
        [SerializeField] private Material m_tireMaterial;
        [SerializeField] private Material m_headlightMaterial;
        [SerializeField] private Material m_taillightMaterial;
        [SerializeField] private Material[] m_bodyPalette;

        [Header("Traffic Settings")]
        [SerializeField] private int m_vehicleCount = 12;

        private struct TrafficAgent
        {
            public Transform Root;
            public double S;
            public float SpeedMs;
            public float LaneOffset;
            public bool Oncoming;
        }

        private readonly List<TrafficAgent> m_agents = new List<TrafficAgent>();
        private Mesh m_boxMesh;
        private BR101ChunkStreamer m_streamer;

        private void Start()
        {
            m_streamer = FindFirstObjectByType<BR101ChunkStreamer>();
            EnsureMaterials();
            m_boxMesh = CreateBoxMesh();
            SpawnTraffic();
        }

        public void RespawnTraffic()
        {
            if (m_streamer == null) m_streamer = FindFirstObjectByType<BR101ChunkStreamer>();
            for (int i = m_agents.Count - 1; i >= 0; i--)
            {
                if (m_agents[i].Root != null) Destroy(m_agents[i].Root.gameObject);
            }
            m_agents.Clear();
            if (m_boxMesh == null) m_boxMesh = CreateBoxMesh();
            EnsureMaterials();
            SpawnTraffic();
        }

        private void EnsureMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (m_glassMaterial == null)
            {
                m_glassMaterial = new Material(urpLit) { color = new Color(0.08f, 0.12f, 0.18f) };
                m_glassMaterial.SetFloat("_Smoothness", 0.9f);
            }
            if (m_tireMaterial == null)
            {
                m_tireMaterial = new Material(urpLit) { color = new Color(0.08f, 0.08f, 0.09f) };
            }
            if (m_headlightMaterial == null)
            {
                m_headlightMaterial = new Material(urpLit) { color = new Color(1f, 0.96f, 0.85f) };
                m_headlightMaterial.EnableKeyword("_EMISSION");
                m_headlightMaterial.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.8f) * 1.8f);
            }
            if (m_taillightMaterial == null)
            {
                m_taillightMaterial = new Material(urpLit) { color = new Color(0.9f, 0.08f, 0.06f) };
                m_taillightMaterial.EnableKeyword("_EMISSION");
                m_taillightMaterial.SetColor("_EmissionColor", new Color(0.9f, 0.05f, 0.04f) * 1.4f);
            }

            if (m_bodyPalette == null || m_bodyPalette.Length == 0)
            {
                Color[] colors =
                {
                    new Color(0.86f, 0.88f, 0.90f),
                    new Color(0.76f, 0.12f, 0.14f),
                    new Color(0.16f, 0.20f, 0.26f),
                    new Color(0.93f, 0.94f, 0.95f),
                    new Color(0.10f, 0.36f, 0.24f),
                    new Color(0.14f, 0.34f, 0.62f)
                };
                m_bodyPalette = new Material[colors.Length];
                for (int i = 0; i < colors.Length; i++)
                {
                    m_bodyPalette[i] = new Material(urpLit) { color = colors[i] };
                    m_bodyPalette[i].SetFloat("_Metallic", 0.55f);
                    m_bodyPalette[i].SetFloat("_Smoothness", 0.78f);
                }
            }
        }

        private void SpawnTraffic()
        {
            double baseS = m_streamer != null ? m_streamer.CurrentGameMeters : 0.0;
            for (int i = 0; i < m_vehicleCount; i++)
            {
                bool oncoming = (i % 2 == 0);
                bool isCargoTruck = (i % 5 == 0);
                double offset = 65.0 + i * 75.0;
                double startS = System.Math.Min(BR101Data.TotalGameMeters - 20.0, baseS + offset);
                float laneOffset = oncoming ? -2.9f : 2.9f;
                float speedKmh = isCargoTruck ? 54f : (oncoming ? 66f + (i % 4) * 5f : 58f + (i % 3) * 6f);

                Material bodyMat = m_bodyPalette[i % m_bodyPalette.Length];
                GameObject vehicle = isCargoTruck
                    ? CreateCargoTruckVisual($"AI_Truck_{i}", bodyMat)
                    : CreateCarVisual($"AI_Car_{i}", bodyMat, i % 3 == 1);

                vehicle.transform.SetParent(transform, false);

                TrafficAgent agent = new TrafficAgent
                {
                    Root = vehicle.transform,
                    S = startS,
                    SpeedMs = speedKmh / 3.6f,
                    LaneOffset = laneOffset,
                    Oncoming = oncoming
                };
                UpdateAgentTransform(agent);
                m_agents.Add(agent);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            double playerS = m_streamer != null ? m_streamer.CurrentGameMeters : 0.0;

            for (int i = 0; i < m_agents.Count; i++)
            {
                TrafficAgent a = m_agents[i];
                a.S += (a.Oncoming ? -a.SpeedMs : a.SpeedMs) * dt;

                // Recicla veículos dinamicamente dentro da janela de streaming da BR-101
                if (a.S < playerS - 260.0)
                {
                    a.S = System.Math.Min(BR101Data.TotalGameMeters - 20.0, playerS + 480.0 + (i % 4) * 45.0);
                }
                else if (a.S > playerS + 680.0)
                {
                    a.S = System.Math.Max(10.0, playerS - 180.0 - (i % 3) * 35.0);
                }

                UpdateAgentTransform(a);
                m_agents[i] = a;
            }
        }

        private static void UpdateAgentTransform(TrafficAgent a)
        {
            BR101Sample sample = BR101Data.SampleAt(a.S);
            Vector3 localPos = FloatingOriginShifter.Instance != null
                ? FloatingOriginShifter.Instance.WorldToLocal(sample.WorldX, sample.WorldY, sample.WorldZ)
                : new Vector3((float)sample.WorldX, (float)sample.WorldY, (float)sample.WorldZ);

            a.Root.position = localPos + sample.Right * a.LaneOffset;
            Vector3 forward = a.Oncoming ? -sample.Forward : sample.Forward;
            a.Root.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        private GameObject CreateCarVisual(string name, Material bodyMat, bool isSuv)
        {
            GameObject root = new GameObject(name);
            float bodyH = isSuv ? 0.72f : 0.56f;
            float cabinH = isSuv ? 0.62f : 0.50f;
            float cabinLen = isSuv ? 2.65f : 2.10f;

            AddPart(root.transform, "Body", new Vector3(1.86f, bodyH, 4.35f), new Vector3(0f, 0.62f, 0f), bodyMat);
            AddPart(root.transform, "Cabin", new Vector3(1.66f, cabinH, cabinLen), new Vector3(0f, 0.62f + bodyH * 0.5f + cabinH * 0.45f, -0.22f), m_glassMaterial);
            AddPart(root.transform, "Roof", new Vector3(1.60f, 0.08f, cabinLen * 0.88f), new Vector3(0f, 0.62f + bodyH * 0.5f + cabinH * 0.92f, -0.22f), bodyMat);
            AddPart(root.transform, "HeadL", new Vector3(0.32f, 0.14f, 0.08f), new Vector3(-0.62f, 0.68f, 2.18f), m_headlightMaterial);
            AddPart(root.transform, "HeadR", new Vector3(0.32f, 0.14f, 0.08f), new Vector3(0.62f, 0.68f, 2.18f), m_headlightMaterial);
            AddPart(root.transform, "TailL", new Vector3(0.36f, 0.14f, 0.08f), new Vector3(-0.62f, 0.68f, -2.18f), m_taillightMaterial);
            AddPart(root.transform, "TailR", new Vector3(0.36f, 0.14f, 0.08f), new Vector3(0.62f, 0.68f, -2.18f), m_taillightMaterial);
            AddPart(root.transform, "W_FL", new Vector3(0.26f, 0.64f, 0.64f), new Vector3(-0.88f, 0.34f, 1.32f), m_tireMaterial);
            AddPart(root.transform, "W_FR", new Vector3(0.26f, 0.64f, 0.64f), new Vector3(0.88f, 0.34f, 1.32f), m_tireMaterial);
            AddPart(root.transform, "W_RL", new Vector3(0.26f, 0.64f, 0.64f), new Vector3(-0.88f, 0.34f, -1.32f), m_tireMaterial);
            AddPart(root.transform, "W_RR", new Vector3(0.26f, 0.64f, 0.64f), new Vector3(0.88f, 0.34f, -1.32f), m_tireMaterial);
            return root;
        }

        private GameObject CreateCargoTruckVisual(string name, Material cabMat)
        {
            GameObject root = new GameObject(name);
            Material boxMat = m_bodyPalette[3 % m_bodyPalette.Length];

            AddPart(root.transform, "Cab", new Vector3(2.25f, 2.25f, 2.15f), new Vector3(0f, 1.65f, 2.55f), cabMat);
            AddPart(root.transform, "Windshield", new Vector3(2.05f, 0.80f, 0.08f), new Vector3(0f, 2.15f, 3.63f), m_glassMaterial);
            AddPart(root.transform, "CargoBox", new Vector3(2.38f, 2.65f, 5.45f), new Vector3(0f, 2.10f, -1.35f), boxMat);
            AddPart(root.transform, "HeadL", new Vector3(0.36f, 0.18f, 0.08f), new Vector3(-0.82f, 0.88f, 3.64f), m_headlightMaterial);
            AddPart(root.transform, "HeadR", new Vector3(0.36f, 0.18f, 0.08f), new Vector3(0.82f, 0.88f, 3.64f), m_headlightMaterial);
            AddPart(root.transform, "TailL", new Vector3(0.42f, 0.18f, 0.08f), new Vector3(-0.86f, 0.88f, -4.10f), m_taillightMaterial);
            AddPart(root.transform, "TailR", new Vector3(0.42f, 0.18f, 0.08f), new Vector3(0.86f, 0.88f, -4.10f), m_taillightMaterial);
            AddPart(root.transform, "W_FL", new Vector3(0.34f, 0.96f, 0.96f), new Vector3(-1.08f, 0.48f, 2.45f), m_tireMaterial);
            AddPart(root.transform, "W_FR", new Vector3(0.34f, 0.96f, 0.96f), new Vector3(1.08f, 0.48f, 2.45f), m_tireMaterial);
            AddPart(root.transform, "W_RL", new Vector3(0.46f, 0.96f, 0.96f), new Vector3(-1.04f, 0.48f, -2.35f), m_tireMaterial);
            AddPart(root.transform, "W_RR", new Vector3(0.46f, 0.96f, 0.96f), new Vector3(1.04f, 0.48f, -2.35f), m_tireMaterial);
            return root;
        }

        private void AddPart(Transform parent, string name, Vector3 scale, Vector3 localPos, Material mat)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            obj.AddComponent<MeshFilter>().sharedMesh = m_boxMesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Mesh CreateBoxMesh()
        {
            Mesh m = new Mesh { name = "TrafficBox" };
            Vector3[] v =
            {
                new(-0.5f,-0.5f,-0.5f), new(-0.5f, 0.5f,-0.5f), new( 0.5f, 0.5f,-0.5f), new( 0.5f,-0.5f,-0.5f),
                new( 0.5f,-0.5f, 0.5f), new( 0.5f, 0.5f, 0.5f), new(-0.5f, 0.5f, 0.5f), new(-0.5f,-0.5f, 0.5f),
                new(-0.5f,-0.5f, 0.5f), new(-0.5f, 0.5f, 0.5f), new(-0.5f, 0.5f,-0.5f), new(-0.5f,-0.5f,-0.5f),
                new( 0.5f,-0.5f,-0.5f), new( 0.5f, 0.5f,-0.5f), new( 0.5f, 0.5f, 0.5f), new( 0.5f,-0.5f, 0.5f),
                new(-0.5f, 0.5f,-0.5f), new(-0.5f, 0.5f, 0.5f), new( 0.5f, 0.5f, 0.5f), new( 0.5f, 0.5f,-0.5f),
                new(-0.5f,-0.5f, 0.5f), new(-0.5f,-0.5f,-0.5f), new( 0.5f,-0.5f,-0.5f), new( 0.5f,-0.5f, 0.5f)
            };
            int[] t = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4, ti = f * 6;
                t[ti] = b; t[ti + 1] = b + 1; t[ti + 2] = b + 2;
                t[ti + 3] = b; t[ti + 4] = b + 2; t[ti + 5] = b + 3;
            }
            m.vertices = v; m.triangles = t; m.RecalculateNormals();
            return m;
        }
    }
}
