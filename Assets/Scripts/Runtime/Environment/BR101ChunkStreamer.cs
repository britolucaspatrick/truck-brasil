using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TruckBrasil.Core;
using TruckBrasil.Vehicle;

namespace TruckBrasil.Environment
{
    /// <summary>
    /// Streamer dinâmico de chunks de 400m para 100% da BR-101 (Touros/RN até São José do Norte/RS — 12 estados).
    /// Mantém apenas 5 chunks ativos simultaneamente (2 km visíveis) para garantir 60 FPS constantes no Android.
    /// Suporta 3 biomas brasileiros (Nordeste, Sudeste, Sul), pontes sobre o mar/rios, túneis iluminados, pedágios e postos.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class BR101ChunkStreamer : MonoBehaviour
    {
        public const float ChunkLength = 400f;
        private const float SampleStep = 10f;
        private const float RoadWidth = 13.0f;
        private const int ChunksBehind = 1;
        private const int ChunksAhead = 3;

        [Header("Materials")]
        [SerializeField] private Material m_asphaltMaterial;
        [SerializeField] private Material m_grassMaterial;
        [SerializeField] private Material m_yellowLineMaterial;
        [SerializeField] private Material m_whiteLineMaterial;
        [SerializeField] private Material m_guardrailMaterial;
        [SerializeField] private Material m_trunkMaterial;
        [SerializeField] private Material m_foliageMaterial;
        [SerializeField] private Material m_foliageDarkMaterial;
        [SerializeField] private Material m_signGreenMaterial;

        private readonly Dictionary<int, GameObject> m_activeChunks = new Dictionary<int, GameObject>();
        private readonly List<int> m_chunksToRemove = new List<int>();

        private Mesh m_cubeMesh;
        private Mesh m_cylMesh;
        private Mesh m_coneMesh;

        private Material m_nordesteSoilMat;
        private Material m_sulGrassMat;
        private Material m_concreteMat;
        private Material m_oceanMat;
        private Material m_warmLampMat;
        private Material m_tollGreenGlowMat;
        private Material m_stationBlueMat;

        private Transform m_truckTransform;
        private Rigidbody m_truckRb;
        private Rigidbody m_trailerRb;

        public double CurrentGameMeters { get; private set; }
        public double CurrentRealKm => BR101Data.SampleAt(CurrentGameMeters).RealKm;
        public BR101Sample CurrentSample => BR101Data.SampleAt(CurrentGameMeters);
        public int CurrentChunkIndex { get; private set; } = -1;

        public event Action<int> OnTollPassed;
        public event Action OnFuelStationEntered;

        private int m_lastTollChunk = -1;
        private int m_lastFuelChunk = -1;

        private void Awake()
        {
            BR101Data.Load();
            EnsureMaterials();
            BuildSharedMeshes();
        }

        private void Start()
        {
            CacheVehicles();
            if (FloatingOriginShifter.Instance != null)
            {
                FloatingOriginShifter.Instance.OnOriginShifted += HandleOriginShifted;
            }

            // Inicia no KM 0 (Touros/RN) com folga segura dentro do asfalto
            TeleportToGameMeters(25.0);
        }

        private void OnDestroy()
        {
            if (FloatingOriginShifter.Instance != null)
            {
                FloatingOriginShifter.Instance.OnOriginShifted -= HandleOriginShifted;
            }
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

        private void HandleOriginShifted(Vector3 shift)
        {
            foreach (var kvp in m_activeChunks)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.transform.position -= shift;
                }
            }
        }

        public void TeleportToStateIndex(int stateIndex)
        {
            if (!BR101Data.IsLoaded || BR101Data.Dataset.states == null) return;
            int idx = Mathf.Clamp(stateIndex, 0, BR101Data.Dataset.states.Length - 1);
            TeleportToGameMeters(BR101Data.Dataset.states[idx].gameMeters);
        }

        public void NextState()
        {
            if (!BR101Data.IsLoaded || BR101Data.Dataset.states == null) return;
            var states = BR101Data.Dataset.states;
            double km = CurrentRealKm;
            int curIdx = 0;
            for (int i = 0; i < states.Length; i++)
            {
                if (km >= states[i].realKm - 1f) curIdx = i;
            }
            int nextIdx = (curIdx + 1) % states.Length;
            TeleportToStateIndex(nextIdx);
        }

        public void TeleportToGameMeters(double targetS)
        {
            CacheVehicles();
            CurrentGameMeters = Math.Max(25.0, Math.Min(BR101Data.TotalGameMeters - 100.0, targetS));
            BR101Sample sample = BR101Data.SampleAt(CurrentGameMeters);

            // Centraliza Floating Origin exatamente no ponto de teletransporte
            if (FloatingOriginShifter.Instance != null)
            {
                FloatingOriginShifter.Instance.SetOrigin(sample.WorldX, sample.WorldZ);
            }

            // Limpa chunks antigos e gera os novos imediatamente
            ClearAllChunks();
            CurrentChunkIndex = -1;
            UpdateChunksAround(CurrentGameMeters);

            // Direção horizontal nivelada e altura segura cobrindo cavalo mecânico e carreta
            Vector3 flatForward = new Vector3(sample.Forward.x, 0f, sample.Forward.z);
            if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
            else flatForward.Normalize();
            Quaternion truckRot = Quaternion.LookRotation(flatForward, Vector3.up);

            BR101Sample trailerSample = BR101Data.SampleAt(Math.Max(0.0, CurrentGameMeters - 7.25));
            float safeY = Mathf.Max((float)sample.WorldY, (float)trailerSample.WorldY) + 0.35f;

            Vector3 baseLocal = ToLocal(sample);
            Vector3 truckPos = new Vector3(baseLocal.x, safeY, baseLocal.z) + sample.Right * 2.8f;
            Vector3 trailerPos = truckPos - flatForward * 7.25f;

            if (m_truckRb != null)
            {
                if (!m_truckRb.isKinematic)
                {
                    m_truckRb.linearVelocity = Vector3.zero;
                    m_truckRb.angularVelocity = Vector3.zero;
                }
                m_truckRb.isKinematic = true;
                m_truckRb.position = truckPos;
                m_truckRb.rotation = truckRot;
            }
            if (m_truckTransform != null)
            {
                m_truckTransform.SetPositionAndRotation(truckPos, truckRot);
            }

            if (m_trailerRb != null)
            {
                if (!m_trailerRb.isKinematic)
                {
                    m_trailerRb.linearVelocity = Vector3.zero;
                    m_trailerRb.angularVelocity = Vector3.zero;
                }
                m_trailerRb.isKinematic = true;
                m_trailerRb.position = trailerPos;
                m_trailerRb.rotation = truckRot;
                m_trailerRb.transform.SetPositionAndRotation(trailerPos, truckRot);
            }

            Physics.SyncTransforms();

            if (m_truckRb != null)
            {
                m_truckRb.isKinematic = false;
                m_truckRb.linearVelocity = Vector3.zero;
                m_truckRb.angularVelocity = Vector3.zero;
            }
            if (m_trailerRb != null)
            {
                m_trailerRb.isKinematic = false;
                m_trailerRb.linearVelocity = Vector3.zero;
                m_trailerRb.angularVelocity = Vector3.zero;
            }

            HighwayTrafficManager traffic = FindFirstObjectByType<HighwayTrafficManager>();
            if (traffic != null)
            {
                traffic.RespawnTraffic();
            }
        }

        private void Update()
        {
            if (m_truckTransform == null)
            {
                CacheVehicles();
                return;
            }

            // Atualiza progresso contínuo ao longo dos 232,5 km da BR-101
            BR101Sample cur = BR101Data.SampleAt(CurrentGameMeters);
            Vector3 curLocal = ToLocal(cur);
            Vector3 delta = m_truckTransform.position - curLocal;
            float along = Vector3.Dot(delta, cur.Forward);

            if (Mathf.Abs(along) > 1.5f)
            {
                CurrentGameMeters = Math.Max(0.0, Math.Min(BR101Data.TotalGameMeters, CurrentGameMeters + along));
            }

            UpdateChunksAround(CurrentGameMeters);
            CheckInteractiveLandmarks();
        }

        private void CheckInteractiveLandmarks()
        {
            int chunk = (int)Math.Floor(CurrentGameMeters / ChunkLength);
            double localInChunk = CurrentGameMeters - chunk * ChunkLength;

            // Pedágio no meio de cada 8º chunk
            if (chunk > 0 && chunk % 8 == 2 && chunk != m_lastTollChunk && Math.Abs(localInChunk - 200.0) < 12.0)
            {
                m_lastTollChunk = chunk;
                OnTollPassed?.Invoke(chunk);
            }

            // Posto Rodoviário no meio de cada 6º chunk (sem ser ponte/túnel)
            if (chunk > 0 && chunk % 6 == 4 && chunk != m_lastFuelChunk && Math.Abs(localInChunk - 200.0) < 22.0)
            {
                BR101Sample s = BR101Data.SampleAt(chunk * ChunkLength + 200.0);
                if (s.SegmentType != BR101SegmentType.Bridge && s.SegmentType != BR101SegmentType.Tunnel)
                {
                    m_lastFuelChunk = chunk;
                    OnFuelStationEntered?.Invoke();
                }
            }
        }

        private void UpdateChunksAround(double gameMeters)
        {
            int centerChunk = (int)Math.Floor(gameMeters / ChunkLength);
            if (centerChunk == CurrentChunkIndex) return;
            CurrentChunkIndex = centerChunk;

            int maxChunk = (int)Math.Floor(BR101Data.TotalGameMeters / ChunkLength);
            int minIdx = Mathf.Max(0, centerChunk - ChunksBehind);
            int maxIdx = Mathf.Min(maxChunk, centerChunk + ChunksAhead);

            // Remove chunks fora da janela ativa
            m_chunksToRemove.Clear();
            foreach (var kvp in m_activeChunks)
            {
                if (kvp.Key < minIdx || kvp.Key > maxIdx)
                {
                    m_chunksToRemove.Add(kvp.Key);
                }
            }
            for (int i = 0; i < m_chunksToRemove.Count; i++)
            {
                int id = m_chunksToRemove[i];
                if (m_activeChunks[id] != null) Destroy(m_activeChunks[id]);
                m_activeChunks.Remove(id);
            }

            // Cria chunks que entraram na janela
            for (int c = minIdx; c <= maxIdx; c++)
            {
                if (!m_activeChunks.ContainsKey(c))
                {
                    m_activeChunks[c] = BuildChunk(c);
                }
            }
        }

        private void ClearAllChunks()
        {
            foreach (var kvp in m_activeChunks)
            {
                if (kvp.Value != null) Destroy(kvp.Value);
            }
            m_activeChunks.Clear();
        }

        private Vector3 ToLocal(BR101Sample s)
        {
            if (FloatingOriginShifter.Instance != null)
            {
                return FloatingOriginShifter.Instance.WorldToLocal(s.WorldX, s.WorldY, s.WorldZ);
            }
            return new Vector3((float)s.WorldX, (float)s.WorldY, (float)s.WorldZ);
        }

        private GameObject BuildChunk(int chunkIndex)
        {
            double startS = chunkIndex * ChunkLength;
            double endS = Math.Min(BR101Data.TotalGameMeters, startS + ChunkLength);

            GameObject chunkRoot = new GameObject($"BR101_Chunk_{chunkIndex}");
            chunkRoot.transform.SetParent(transform, false);

            List<BR101Sample> samples = new List<BR101Sample>();
            List<Vector3> localPositions = new List<Vector3>();

            // Estende 60m de asfalto pavimentado atrás do KM 0 para impedir qualquer queda no vazio ao iniciar ou dar ré
            if (chunkIndex == 0)
            {
                BR101Sample s0 = BR101Data.SampleAt(0.0);
                Vector3 flatForward0 = new Vector3(s0.Forward.x, 0f, s0.Forward.z);
                if (flatForward0.sqrMagnitude < 1e-4f) flatForward0 = Vector3.forward;
                else flatForward0.Normalize();

                for (double backDist = 60.0; backDist >= SampleStep; backDist -= SampleStep)
                {
                    BR101Sample extSample = s0;
                    extSample.GameMeters = -backDist;
                    extSample.RealKm = 0.0;
                    extSample.WorldX = s0.WorldX - flatForward0.x * backDist;
                    extSample.WorldY = s0.WorldY;
                    extSample.WorldZ = s0.WorldZ - flatForward0.z * backDist;
                    extSample.Forward = flatForward0;
                    samples.Add(extSample);
                    localPositions.Add(ToLocal(extSample));
                }
            }

            for (double s = startS; s <= endS + 0.1; s += SampleStep)
            {
                BR101Sample sample = BR101Data.SampleAt(s);
                samples.Add(sample);
                localPositions.Add(ToLocal(sample));
            }

            if (samples.Count < 2) return chunkRoot;

            BR101Sample midSample = samples[samples.Count / 2];
            bool isBridge = midSample.SegmentType == BR101SegmentType.Bridge;
            bool isTunnel = midSample.SegmentType == BR101SegmentType.Tunnel;
            bool isCoastal = midSample.SegmentType == BR101SegmentType.Coastal;

            BuildRoadMesh(chunkRoot.transform, samples, localPositions);
            BuildMarkings(chunkRoot.transform, samples, localPositions);
            BuildGuardrails(chunkRoot.transform, samples, localPositions, isBridge);

            if (isBridge)
            {
                BuildBridgeChunkProps(chunkRoot.transform, samples, localPositions);
            }
            else
            {
                Material terrainMat = midSample.Biome switch
                {
                    BrazilBiome.Nordeste => m_nordesteSoilMat,
                    BrazilBiome.Sul => m_sulGrassMat,
                    _ => m_grassMaterial
                };

                BuildTerrainSide(chunkRoot.transform, samples, localPositions, -1f, terrainMat, isCoastal);
                BuildTerrainSide(chunkRoot.transform, samples, localPositions, 1f, terrainMat, false);

                if (isCoastal)
                {
                    // Oceano Atlântico brilhando ao lado leste (-X) nos trechos litorâneos da BR-101!
                    Vector3 oceanCenter = localPositions[localPositions.Count / 2] - midSample.Right * 240f;
                    oceanCenter.y = -2.5f;
                    GameObject sea = CreateProp(chunkRoot.transform, "AtlanticOcean", m_cubeMesh, m_oceanMat, oceanCenter, new Vector3(440f, 1f, ChunkLength + 60f));
                    sea.transform.rotation = Quaternion.LookRotation(midSample.Forward, Vector3.up);
                    sea.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }

                if (isTunnel)
                {
                    BuildTunnelShell(chunkRoot.transform, samples, localPositions);
                }
                else
                {
                    BuildBiomeVegetation(chunkRoot.transform, samples, localPositions, midSample.Biome, isCoastal, chunkIndex);
                }
            }

            // Pedágio periódico (a cada 8 chunks)
            if (chunkIndex > 0 && chunkIndex % 8 == 2 && !isTunnel)
            {
                BuildTollPlaza(chunkRoot.transform, localPositions[localPositions.Count / 2], midSample);
            }

            // Posto Rodoviário periódico (a cada 6 chunks em terreno normal/litoral)
            if (chunkIndex > 0 && chunkIndex % 6 == 4 && !isBridge && !isTunnel)
            {
                BuildFuelStation(chunkRoot.transform, localPositions[localPositions.Count / 2], midSample);
            }

            return chunkRoot;
        }

        private void BuildRoadMesh(Transform parent, List<BR101Sample> samples, List<Vector3> pos)
        {
            int count = samples.Count;
            Vector3[] verts = new Vector3[count * 2];
            Vector2[] uvs = new Vector2[count * 2];
            int[] tris = new int[(count - 1) * 6];
            float halfW = RoadWidth * 0.5f;

            for (int i = 0; i < count; i++)
            {
                Vector3 r = samples[i].Right * halfW;
                verts[i * 2] = pos[i] - r;
                verts[i * 2 + 1] = pos[i] + r;
                float v = i * (SampleStep / 6f);
                uvs[i * 2] = new Vector2(0f, v);
                uvs[i * 2 + 1] = new Vector2(2f, v);

                if (i < count - 1)
                {
                    int b = i * 2, t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 2; tris[t + 4] = b + 3; tris[t + 5] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = "ChunkAsphalt" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject obj = new GameObject("Asphalt");
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m_asphaltMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            obj.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void BuildMarkings(Transform parent, List<BR101Sample> samples, List<Vector3> pos)
        {
            BuildRibbon(parent, samples, pos, -0.14f, 0.11f, 0.02f, m_yellowLineMaterial);
            BuildRibbon(parent, samples, pos, 0.14f, 0.11f, 0.02f, m_yellowLineMaterial);
            float edge = RoadWidth * 0.5f - 1.15f;
            BuildRibbon(parent, samples, pos, -edge, 0.16f, 0.02f, m_whiteLineMaterial);
            BuildRibbon(parent, samples, pos, edge, 0.16f, 0.02f, m_whiteLineMaterial);
        }

        private void BuildRibbon(Transform parent, List<BR101Sample> samples, List<Vector3> pos, float offset, float width, float yLift, Material mat)
        {
            int count = samples.Count;
            Vector3[] verts = new Vector3[count * 2];
            int[] tris = new int[(count - 1) * 6];
            float halfW = width * 0.5f;

            for (int i = 0; i < count; i++)
            {
                Vector3 c = pos[i] + samples[i].Right * offset + samples[i].Up * yLift;
                verts[i * 2] = c - samples[i].Right * halfW;
                verts[i * 2 + 1] = c + samples[i].Right * halfW;
                if (i < count - 1)
                {
                    int b = i * 2, t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 2; tris[t + 4] = b + 3; tris[t + 5] = b + 1;
                }
            }

            Mesh m = new Mesh();
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();

            GameObject obj = new GameObject("Stripe");
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildGuardrails(Transform parent, List<BR101Sample> samples, List<Vector3> pos, bool concrete)
        {
            float railOffset = RoadWidth * 0.5f + 0.35f;
            Material mat = concrete ? m_concreteMat : m_guardrailMaterial;
            float bY = concrete ? 0f : 0.45f;
            float tY = concrete ? 1.05f : 0.85f;
            float th = concrete ? 0.32f : 0.12f;

            BuildRailSide(parent, samples, pos, -railOffset, -1f, mat, bY, tY, th);
            BuildRailSide(parent, samples, pos, railOffset, 1f, mat, bY, tY, th);
        }

        private void BuildRailSide(Transform parent, List<BR101Sample> samples, List<Vector3> pos, float offset, float side, Material mat, float bY, float tY, float th)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            for (int i = 0; i < samples.Count; i++)
            {
                Vector3 inner = pos[i] + samples[i].Right * offset;
                Vector3 outer = inner + samples[i].Right * (side * th);
                verts.Add(inner + Vector3.up * bY);
                verts.Add(inner + Vector3.up * tY);
                verts.Add(outer + Vector3.up * tY);
                verts.Add(outer + Vector3.up * bY);

                if (i < samples.Count - 1)
                {
                    int c = i * 4, n = (i + 1) * 4;
                    AddQuad(tris, c + 1, n + 1, n + 2, c + 2, side < 0f);
                    AddQuad(tris, c + 0, n + 0, n + 1, c + 1, side < 0f);
                    AddQuad(tris, c + 2, n + 2, n + 3, c + 3, side < 0f);
                }
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();

            GameObject obj = new GameObject("Guardrail");
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = m;
            obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private void BuildTerrainSide(Transform parent, List<BR101Sample> samples, List<Vector3> pos, float sideSign, Material mat, bool slopeToOcean)
        {
            float[] steps = { 0f, 3.5f, 12f, 26f, 46f };
            int rows = samples.Count;
            int cols = steps.Length;
            Vector3[] verts = new Vector3[rows * cols];
            Vector2[] uvs = new Vector2[rows * cols];
            int[] tris = new int[(rows - 1) * (cols - 1) * 6];
            float roadHalf = RoadWidth * 0.5f;

            for (int r = 0; r < rows; r++)
            {
                double distS = samples[r].GameMeters;
                for (int c = 0; c < cols; c++)
                {
                    float distOut = steps[c];
                    float totalOffset = roadHalf + distOut;
                    float yDelta = -0.15f;

                    if (c > 0)
                    {
                        if (slopeToOcean)
                        {
                            // Declive suave até a praia / nível do mar
                            yDelta = -Mathf.Pow(distOut / 46f, 1.15f) * Mathf.Max(4f, (float)samples[r].WorldY + 3f);
                        }
                        else
                        {
                            float w1 = Mathf.Sin((float)distS * 0.014f + c * 0.7f) * 0.5f + 0.5f;
                            float w2 = Mathf.Cos((float)distS * 0.007f - sideSign) * 0.5f + 0.5f;
                            float heightScale = samples[r].Biome == BrazilBiome.Nordeste ? 5.5f : 11.5f;
                            yDelta = Mathf.Pow(distOut / 46f, 1.25f) * (heightScale + w1 * 7f + w2 * 4f) - 0.15f;
                        }
                    }

                    int idx = r * cols + c;
                    verts[idx] = pos[r] + samples[r].Right * (sideSign * totalOffset) + Vector3.up * yDelta;
                    uvs[idx] = new Vector2(totalOffset / 14f, (float)distS / 14f);
                }
            }

            int ti = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int bl = r * cols + c, br = bl + 1, tl = (r + 1) * cols + c, tr = tl + 1;
                    if (sideSign > 0f)
                    {
                        tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = br;
                        tris[ti++] = tl; tris[ti++] = tr; tris[ti++] = br;
                    }
                    else
                    {
                        tris[ti++] = bl; tris[ti++] = br; tris[ti++] = tl;
                        tris[ti++] = tl; tris[ti++] = br; tris[ti++] = tr;
                    }
                }
            }

            Mesh m = new Mesh();
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();

            GameObject obj = new GameObject("Terrain");
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildBridgeChunkProps(Transform parent, List<BR101Sample> samples, List<Vector3> pos)
        {
            Vector3 midPos = pos[pos.Count / 2];
            GameObject water = CreateProp(parent, "BridgeWater", m_cubeMesh, m_oceanMat,
                new Vector3(midPos.x, -1.5f, midPos.z), new Vector3(1200f, 1f, ChunkLength + 80f));
            water.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            for (int i = 2; i < samples.Count - 2; i += 6)
            {
                Quaternion rot = Quaternion.LookRotation(samples[i].Forward, Vector3.up);
                float h = Mathf.Max(6f, pos[i].y + 3f);
                GameObject pL = CreateProp(parent, "PierL", m_cubeMesh, m_concreteMat, pos[i] - samples[i].Right * 4.5f - Vector3.up * (h * 0.5f + 0.5f), new Vector3(1.8f, h, 2.2f));
                pL.transform.rotation = rot;
                GameObject pR = CreateProp(parent, "PierR", m_cubeMesh, m_concreteMat, pos[i] + samples[i].Right * 4.5f - Vector3.up * (h * 0.5f + 0.5f), new Vector3(1.8f, h, 2.2f));
                pR.transform.rotation = rot;

                // Postes de iluminação na ponte
                GameObject pole = CreateProp(parent, "BridgeLamp", m_cylMesh, m_guardrailMaterial, pos[i] + samples[i].Right * (RoadWidth * 0.5f + 0.6f) + Vector3.up * 4.2f, new Vector3(0.18f, 8.4f, 0.18f));
                pole.transform.rotation = rot;
                GameObject bulb = CreateProp(parent, "BridgeBulb", m_cubeMesh, m_warmLampMat, pos[i] + samples[i].Right * (RoadWidth * 0.5f - 0.8f) + Vector3.up * 8.1f, new Vector3(0.7f, 0.15f, 0.35f));
                bulb.transform.rotation = rot;
            }
        }

        private void BuildTunnelShell(Transform parent, List<BR101Sample> samples, List<Vector3> pos)
        {
            float wallHalf = RoadWidth * 0.5f + 0.9f;
            for (int i = 0; i < samples.Count - 1; i++)
            {
                Vector3 center = (pos[i] + pos[i + 1]) * 0.5f;
                Quaternion rot = Quaternion.LookRotation(samples[i].Forward, Vector3.up);
                GameObject seg = new GameObject("TunnelSeg");
                seg.transform.SetParent(parent, false);
                seg.transform.position = center;
                seg.transform.rotation = rot;

                CreateProp(seg.transform, "WallL", m_cubeMesh, m_concreteMat, new Vector3(-wallHalf, 3.4f, 0f), new Vector3(1.1f, 6.8f, SampleStep + 0.8f));
                CreateProp(seg.transform, "WallR", m_cubeMesh, m_concreteMat, new Vector3(wallHalf, 3.4f, 0f), new Vector3(1.1f, 6.8f, SampleStep + 0.8f));
                CreateProp(seg.transform, "Roof", m_cubeMesh, m_concreteMat, new Vector3(0f, 7.1f, 0f), new Vector3(wallHalf * 2f + 1.2f, 1.0f, SampleStep + 0.8f));
                if (i % 2 == 0)
                {
                    CreateProp(seg.transform, "Lamp", m_cubeMesh, m_warmLampMat, new Vector3(0f, 6.52f, 0f), new Vector3(1.8f, 0.14f, 2.2f));
                }
            }
        }

        private void BuildBiomeVegetation(Transform parent, List<BR101Sample> samples, List<Vector3> pos, BrazilBiome biome, bool isCoastal, int chunkIdx)
        {
            float roadHalf = RoadWidth * 0.5f;
            for (int i = 2; i < samples.Count - 2; i += 3)
            {
                // Mantém área do posto/pedágio livre no meio do chunk
                if ((chunkIdx % 6 == 4 || chunkIdx % 8 == 2) && Mathf.Abs(i - samples.Count / 2) < 5) continue;

                float h1 = Mathf.Abs(Mathf.Sin((float)samples[i].GameMeters * 12.9898f) * 43758.5453f) % 1f;
                float h2 = Mathf.Abs(Mathf.Sin((float)samples[i].GameMeters * 78.233f) * 24634.6345f) % 1f;

                // Lado direito (+X)
                float rightDist = roadHalf + 7.5f + h1 * 15f;
                Vector3 rightPos = pos[i] + samples[i].Right * rightDist + Vector3.up * 0.4f;
                SpawnBiomeTree(parent, rightPos, 0.85f + h2 * 0.65f, biome, h1 > 0.5f);

                // Lado esquerdo (-X) se não for oceano
                if (!isCoastal && i % 6 == 0)
                {
                    float leftDist = roadHalf + 8.5f + h2 * 14f;
                    Vector3 leftPos = pos[i] - samples[i].Right * leftDist + Vector3.up * 0.5f;
                    SpawnBiomeTree(parent, leftPos, 0.9f + h1 * 0.6f, biome, h2 > 0.5f);
                }

                // Placa verde BR-101 periódica
                if (i == samples.Count / 4)
                {
                    Vector3 signPos = pos[i] + samples[i].Right * (roadHalf + 1.9f);
                    GameObject sign = new GameObject("Sign_BR101");
                    sign.transform.SetParent(parent, false);
                    sign.transform.position = signPos;
                    sign.transform.rotation = Quaternion.LookRotation(samples[i].Forward, Vector3.up);
                    CreateProp(sign.transform, "Pole", m_cylMesh, m_guardrailMaterial, new Vector3(0f, 1.8f, 0f), new Vector3(0.12f, 3.6f, 0.12f));
                    CreateProp(sign.transform, "Board", m_cubeMesh, m_signGreenMaterial, new Vector3(0f, 3.4f, 0f), new Vector3(2.4f, 1.15f, 0.08f));
                }
            }
        }

        private void SpawnBiomeTree(Transform parent, Vector3 pos, float scale, BrazilBiome biome, bool dark)
        {
            GameObject tree = new GameObject("BiomeTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;
            Material leaf = dark ? m_foliageDarkMaterial : m_foliageMaterial;

            if (biome == BrazilBiome.Nordeste)
            {
                // Coqueiro litorâneo do Nordeste
                CreateProp(tree.transform, "PalmTrunk", m_cylMesh, m_trunkMaterial, new Vector3(0f, 3.2f, 0f), new Vector3(0.32f, 6.4f, 0.32f));
                CreateProp(tree.transform, "Frond1", m_cubeMesh, leaf, new Vector3(0f, 6.4f, 0f), new Vector3(4.2f, 0.25f, 0.7f));
                CreateProp(tree.transform, "Frond2", m_cubeMesh, leaf, new Vector3(0f, 6.4f, 0f), new Vector3(0.7f, 0.25f, 4.2f));
                CreateProp(tree.transform, "Top", m_coneMesh, leaf, new Vector3(0f, 6.9f, 0f), new Vector3(2.4f, 1.2f, 2.4f));
            }
            else if (biome == BrazilBiome.Sul)
            {
                // Araucária / Pinheiro do Sul
                CreateProp(tree.transform, "AraucariaTrunk", m_cylMesh, m_trunkMaterial, new Vector3(0f, 3.4f, 0f), new Vector3(0.42f, 6.8f, 0.42f));
                CreateProp(tree.transform, "CrownTop", m_cylMesh, leaf, new Vector3(0f, 6.8f, 0f), new Vector3(4.6f, 0.9f, 4.6f));
                CreateProp(tree.transform, "CrownMid", m_coneMesh, leaf, new Vector3(0f, 5.2f, 0f), new Vector3(3.2f, 1.4f, 3.2f));
            }
            else
            {
                // Mata Atlântica do Sudeste
                CreateProp(tree.transform, "Trunk", m_cylMesh, m_trunkMaterial, new Vector3(0f, 1.6f, 0f), new Vector3(0.45f, 3.2f, 0.45f));
                CreateProp(tree.transform, "Crown1", m_coneMesh, leaf, new Vector3(0f, 4.0f, 0f), new Vector3(3.8f, 3.4f, 3.8f));
                CreateProp(tree.transform, "Crown2", m_coneMesh, leaf, new Vector3(0f, 5.8f, 0f), new Vector3(2.7f, 2.8f, 2.7f));
            }
        }

        private void BuildTollPlaza(Transform parent, Vector3 pos, BR101Sample s)
        {
            GameObject plaza = new GameObject("Pedagio_BR101");
            plaza.transform.SetParent(parent, false);
            plaza.transform.position = pos;
            plaza.transform.rotation = Quaternion.LookRotation(s.Forward, Vector3.up);

            CreateProp(plaza.transform, "Roof", m_cubeMesh, m_whiteLineMaterial, new Vector3(0f, 6.8f, 0f), new Vector3(18.5f, 1.1f, 8.5f));
            CreateProp(plaza.transform, "GreenBand", m_cubeMesh, m_signGreenMaterial, new Vector3(0f, 6.55f, -4.3f), new Vector3(18.55f, 0.55f, 0.15f));
            CreateProp(plaza.transform, "YellowBand", m_cubeMesh, m_yellowLineMaterial, new Vector3(0f, 6.2f, -4.32f), new Vector3(18.55f, 0.22f, 0.15f));
            CreateProp(plaza.transform, "ColL", m_cubeMesh, m_concreteMat, new Vector3(-8.2f, 3.3f, 0f), new Vector3(1.1f, 6.6f, 2.2f));
            CreateProp(plaza.transform, "ColR", m_cubeMesh, m_concreteMat, new Vector3(8.2f, 3.3f, 0f), new Vector3(1.1f, 6.6f, 2.2f));
            CreateProp(plaza.transform, "Island", m_cubeMesh, m_concreteMat, new Vector3(0f, 1.5f, 0f), new Vector3(1.1f, 3.0f, 4.2f));
            CreateProp(plaza.transform, "TagR", m_cubeMesh, m_tollGreenGlowMat, new Vector3(3.4f, 5.75f, -4.25f), new Vector3(1.4f, 0.45f, 0.18f));
            CreateProp(plaza.transform, "TagL", m_cubeMesh, m_tollGreenGlowMat, new Vector3(-3.4f, 5.75f, -4.25f), new Vector3(1.4f, 0.45f, 0.18f));
        }

        private void BuildFuelStation(Transform parent, Vector3 pos, BR101Sample s)
        {
            GameObject station = new GameObject("Posto_BR101");
            station.transform.SetParent(parent, false);
            station.transform.position = pos + s.Right * (RoadWidth * 0.5f + 10.5f);
            station.transform.rotation = Quaternion.LookRotation(s.Forward, Vector3.up);

            CreateProp(station.transform, "Forecourt", m_cubeMesh, m_concreteMat, new Vector3(-1.5f, -0.05f, 0f), new Vector3(18f, 0.2f, 34f));
            CreateProp(station.transform, "Canopy", m_cubeMesh, m_stationBlueMat, new Vector3(0f, 6.2f, 0f), new Vector3(12f, 0.9f, 20f));
            CreateProp(station.transform, "Accent", m_cubeMesh, m_yellowLineMaterial, new Vector3(-6.05f, 6.1f, 0f), new Vector3(0.15f, 0.35f, 20.1f));
            CreateProp(station.transform, "Col1", m_cubeMesh, m_whiteLineMaterial, new Vector3(-2.5f, 3.0f, -6f), new Vector3(0.6f, 6.0f, 0.6f));
            CreateProp(station.transform, "Col2", m_cubeMesh, m_whiteLineMaterial, new Vector3(-2.5f, 3.0f, 6f), new Vector3(0.6f, 6.0f, 0.6f));
            CreateProp(station.transform, "Pump1", m_cubeMesh, m_signGreenMaterial, new Vector3(-2.5f, 1.1f, -2.5f), new Vector3(0.8f, 1.9f, 1.3f));
            CreateProp(station.transform, "Pump2", m_cubeMesh, m_signGreenMaterial, new Vector3(-2.5f, 1.1f, 2.5f), new Vector3(0.8f, 1.9f, 1.3f));
            CreateProp(station.transform, "Building", m_cubeMesh, m_whiteLineMaterial, new Vector3(5.8f, 2.4f, 0f), new Vector3(6.5f, 4.8f, 22f));
        }

        private GameObject CreateProp(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return obj;
        }

        private void EnsureMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (m_asphaltMaterial == null) m_asphaltMaterial = new Material(urpLit) { color = new Color(0.18f, 0.19f, 0.21f) };
            if (m_grassMaterial == null) m_grassMaterial = new Material(urpLit) { color = new Color(0.16f, 0.36f, 0.13f) };
            if (m_yellowLineMaterial == null) m_yellowLineMaterial = new Material(urpLit) { color = new Color(0.95f, 0.76f, 0.12f) };
            if (m_whiteLineMaterial == null) m_whiteLineMaterial = new Material(urpLit) { color = new Color(0.92f, 0.93f, 0.94f) };
            if (m_guardrailMaterial == null) m_guardrailMaterial = new Material(urpLit) { color = new Color(0.70f, 0.73f, 0.76f) };
            if (m_trunkMaterial == null) m_trunkMaterial = new Material(urpLit) { color = new Color(0.32f, 0.21f, 0.13f) };
            if (m_foliageMaterial == null) m_foliageMaterial = new Material(urpLit) { color = new Color(0.12f, 0.38f, 0.15f) };
            if (m_foliageDarkMaterial == null) m_foliageDarkMaterial = new Material(urpLit) { color = new Color(0.08f, 0.26f, 0.11f) };
            if (m_signGreenMaterial == null) m_signGreenMaterial = new Material(urpLit) { color = new Color(0.04f, 0.42f, 0.20f) };

            m_nordesteSoilMat = new Material(m_grassMaterial) { color = new Color(0.76f, 0.64f, 0.42f) };
            m_sulGrassMat = new Material(m_grassMaterial) { color = new Color(0.24f, 0.44f, 0.20f) };
            m_concreteMat = new Material(urpLit) { color = new Color(0.62f, 0.63f, 0.65f) };
            m_oceanMat = new Material(urpLit) { color = new Color(0.05f, 0.28f, 0.48f) };
            m_oceanMat.SetFloat("_Smoothness", 0.88f);
            m_warmLampMat = new Material(urpLit) { color = new Color(1f, 0.92f, 0.72f) };
            m_warmLampMat.EnableKeyword("_EMISSION");
            m_warmLampMat.SetColor("_EmissionColor", new Color(1f, 0.88f, 0.6f) * 2.2f);
            m_tollGreenGlowMat = new Material(urpLit) { color = new Color(0.12f, 0.92f, 0.38f) };
            m_tollGreenGlowMat.EnableKeyword("_EMISSION");
            m_tollGreenGlowMat.SetColor("_EmissionColor", new Color(0.12f, 0.92f, 0.38f) * 1.8f);
            m_stationBlueMat = new Material(urpLit) { color = new Color(0.06f, 0.28f, 0.64f) };
        }

        private void BuildSharedMeshes()
        {
            m_cubeMesh = CreateBoxMesh();
            m_cylMesh = CreateCylinderMesh(8);
            m_coneMesh = CreateConeMesh(8);
        }

        private static void AddQuad(List<int> tris, int a, int b, int c, int d, bool flip)
        {
            if (!flip) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
            else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c); }
        }

        private static Mesh CreateBoxMesh()
        {
            Mesh m = new Mesh { name = "BR101Box" };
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

        private static Mesh CreateCylinderMesh(int sides)
        {
            Mesh m = new Mesh { name = "BR101Cyl" };
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.5f, Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 3);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals();
            return m;
        }

        private static Mesh CreateConeMesh(int sides)
        {
            Mesh m = new Mesh { name = "BR101Cone" };
            List<Vector3> verts = new List<Vector3> { new Vector3(0f, 0.5f, 0f) };
            List<int> tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
            }
            for (int i = 1; i <= sides; i++) { tris.Add(0); tris.Add(i + 1); tris.Add(i); }
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals();
            return m;
        }
    }
}
