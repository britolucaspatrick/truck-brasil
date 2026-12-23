using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TruckBrasil.Core;

namespace TruckBrasil.Environment
{
    public class HighwayProceduralRenderer : MonoBehaviour
    {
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

        [Header("Geometry Settings")]
        [SerializeField] private float m_segmentLength = 8f;
        [SerializeField] private float m_roadWidth = 12.5f;

        private Mesh m_sharedCubeMesh;
        private Mesh m_sharedCylinderMesh;
        private Mesh m_sharedConeMesh;

        private void Start()
        {
            EnsureFallbackMaterials();
            BuildSharedPropMeshes();
            GenerateHighway();
        }

        private void BuildSharedPropMeshes()
        {
            m_sharedCubeMesh = CreateBoxMesh();
            m_sharedCylinderMesh = CreateCylinderMesh(8);
            m_sharedConeMesh = CreateConeMesh(8);
        }

        private GameObject CreatePropMeshObject(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return obj;
        }

        private static Mesh CreateBoxMesh()
        {
            Mesh m = new Mesh { name = "ProcBox" };
            Vector3[] v =
            {
                // Front (-Z)
                new(-0.5f,-0.5f,-0.5f), new(-0.5f, 0.5f,-0.5f), new( 0.5f, 0.5f,-0.5f), new( 0.5f,-0.5f,-0.5f),
                // Back (+Z)
                new( 0.5f,-0.5f, 0.5f), new( 0.5f, 0.5f, 0.5f), new(-0.5f, 0.5f, 0.5f), new(-0.5f,-0.5f, 0.5f),
                // Left (-X)
                new(-0.5f,-0.5f, 0.5f), new(-0.5f, 0.5f, 0.5f), new(-0.5f, 0.5f,-0.5f), new(-0.5f,-0.5f,-0.5f),
                // Right (+X)
                new( 0.5f,-0.5f,-0.5f), new( 0.5f, 0.5f,-0.5f), new( 0.5f, 0.5f, 0.5f), new( 0.5f,-0.5f, 0.5f),
                // Top (+Y)
                new(-0.5f, 0.5f,-0.5f), new(-0.5f, 0.5f, 0.5f), new( 0.5f, 0.5f, 0.5f), new( 0.5f, 0.5f,-0.5f),
                // Bottom (-Y)
                new(-0.5f,-0.5f, 0.5f), new(-0.5f,-0.5f,-0.5f), new( 0.5f,-0.5f,-0.5f), new( 0.5f,-0.5f, 0.5f)
            };
            int[] t = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                int ti = f * 6;
                t[ti] = b; t[ti + 1] = b + 1; t[ti + 2] = b + 2;
                t[ti + 3] = b; t[ti + 4] = b + 2; t[ti + 5] = b + 3;
            }
            m.vertices = v;
            m.triangles = t;
            m.RecalculateNormals();
            return m;
        }

        private static Mesh CreateCylinderMesh(int sides)
        {
            Mesh m = new Mesh { name = "ProcCylinder" };
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * 0.5f;
                float z = Mathf.Sin(a) * 0.5f;
                verts.Add(new Vector3(x, -0.5f, z));
                verts.Add(new Vector3(x, 0.5f, z));
            }
            for (int i = 0; i < sides; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 3);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private static Mesh CreateConeMesh(int sides)
        {
            Mesh m = new Mesh { name = "ProcCone" };
            List<Vector3> verts = new List<Vector3> { new Vector3(0f, 0.5f, 0f) };
            List<int> tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
            }
            for (int i = 1; i <= sides; i++)
            {
                tris.Add(0);
                tris.Add(i + 1);
                tris.Add(i);
            }
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private void EnsureFallbackMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            if (m_asphaltMaterial == null)
            {
                m_asphaltMaterial = new Material(urpLit) { color = new Color(0.18f, 0.19f, 0.21f) };
                m_asphaltMaterial.SetFloat("_Smoothness", 0.18f);
            }
            if (m_grassMaterial == null)
            {
                m_grassMaterial = new Material(urpLit) { color = new Color(0.16f, 0.34f, 0.13f) };
                m_grassMaterial.SetFloat("_Smoothness", 0.08f);
            }
            if (m_yellowLineMaterial == null)
            {
                m_yellowLineMaterial = new Material(urpLit) { color = new Color(0.95f, 0.76f, 0.12f) };
                m_yellowLineMaterial.SetFloat("_Smoothness", 0.25f);
            }
            if (m_whiteLineMaterial == null)
            {
                m_whiteLineMaterial = new Material(urpLit) { color = new Color(0.92f, 0.93f, 0.94f) };
                m_whiteLineMaterial.SetFloat("_Smoothness", 0.25f);
            }
            if (m_guardrailMaterial == null)
            {
                m_guardrailMaterial = new Material(urpLit) { color = new Color(0.70f, 0.73f, 0.76f) };
                m_guardrailMaterial.SetFloat("_Metallic", 0.72f);
                m_guardrailMaterial.SetFloat("_Smoothness", 0.55f);
            }
            if (m_trunkMaterial == null)
            {
                m_trunkMaterial = new Material(urpLit) { color = new Color(0.32f, 0.21f, 0.13f) };
                m_trunkMaterial.SetFloat("_Smoothness", 0.05f);
            }
            if (m_foliageMaterial == null)
            {
                m_foliageMaterial = new Material(urpLit) { color = new Color(0.12f, 0.36f, 0.14f) };
                m_foliageMaterial.SetFloat("_Smoothness", 0.1f);
            }
            if (m_foliageDarkMaterial == null)
            {
                m_foliageDarkMaterial = new Material(urpLit) { color = new Color(0.08f, 0.26f, 0.11f) };
                m_foliageDarkMaterial.SetFloat("_Smoothness", 0.1f);
            }
            if (m_signGreenMaterial == null)
            {
                m_signGreenMaterial = new Material(urpLit) { color = new Color(0.04f, 0.42f, 0.20f) };
                m_signGreenMaterial.SetFloat("_Smoothness", 0.4f);
            }
        }

        private void GenerateHighway()
        {
            List<SplineSample> samples = new List<SplineSample>();
            for (float s = HighwaySpline.StartS; s <= HighwaySpline.EndS; s += m_segmentLength)
            {
                samples.Add(HighwaySpline.Sample(s));
            }

            BuildRoadSurface(samples);
            BuildRoadMarkings(samples);
            BuildGuardrails(samples);
            BuildSerraTerrain(samples);
            BuildRoadsideScenery(samples);
        }

        private void BuildRoadSurface(List<SplineSample> samples)
        {
            int count = samples.Count;
            Vector3[] verts = new Vector3[count * 2];
            Vector2[] uvs = new Vector2[count * 2];
            int[] tris = new int[(count - 1) * 6];
            float halfWidth = m_roadWidth * 0.5f;

            for (int i = 0; i < count; i++)
            {
                SplineSample sample = samples[i];
                Vector3 right = sample.Right * halfWidth;
                verts[i * 2] = sample.Position - right;
                verts[i * 2 + 1] = sample.Position + right;

                float v = i * (m_segmentLength / 6f);
                uvs[i * 2] = new Vector2(0f, v);
                uvs[i * 2 + 1] = new Vector2(2f, v);

                if (i < count - 1)
                {
                    int b = i * 2;
                    int t = i * 6;
                    // Clockwise from above (+Y normal in Unity left-handed coordinates)
                    tris[t] = b;
                    tris[t + 1] = b + 2;
                    tris[t + 2] = b + 1;
                    tris[t + 3] = b + 2;
                    tris[t + 4] = b + 3;
                    tris[t + 5] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = "BR116_AsphaltMesh", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject roadObj = new GameObject("BR116_AsphaltRoad");
            roadObj.transform.SetParent(transform, false);
            roadObj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = roadObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m_asphaltMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            roadObj.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void BuildRoadMarkings(List<SplineSample> samples)
        {
            // Double yellow center lines (DNIT BR-116 Serra no-passing)
            BuildStripeRibbon(samples, -0.14f, 0.11f, 0.018f, "CenterYellow_L", m_yellowLineMaterial);
            BuildStripeRibbon(samples, 0.14f, 0.11f, 0.018f, "CenterYellow_R", m_yellowLineMaterial);

            // Crisp white shoulder edge lines
            float edgeOffset = m_roadWidth * 0.5f - 1.15f;
            BuildStripeRibbon(samples, -edgeOffset, 0.16f, 0.018f, "EdgeWhite_L", m_whiteLineMaterial);
            BuildStripeRibbon(samples, edgeOffset, 0.16f, 0.018f, "EdgeWhite_R", m_whiteLineMaterial);
        }

        private void BuildStripeRibbon(List<SplineSample> samples, float lateralOffset, float stripeWidth, float yLift, string objName, Material mat)
        {
            int count = samples.Count;
            Vector3[] verts = new Vector3[count * 2];
            Vector2[] uvs = new Vector2[count * 2];
            int[] tris = new int[(count - 1) * 6];
            float halfW = stripeWidth * 0.5f;

            for (int i = 0; i < count; i++)
            {
                SplineSample s = samples[i];
                Vector3 center = s.Position + s.Right * lateralOffset + s.Up * yLift;
                verts[i * 2] = center - s.Right * halfW;
                verts[i * 2 + 1] = center + s.Right * halfW;

                float v = i * 0.5f;
                uvs[i * 2] = new Vector2(0f, v);
                uvs[i * 2 + 1] = new Vector2(1f, v);

                if (i < count - 1)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t] = b;
                    tris[t + 1] = b + 2;
                    tris[t + 2] = b + 1;
                    tris[t + 3] = b + 2;
                    tris[t + 4] = b + 3;
                    tris[t + 5] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = objName, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject obj = new GameObject(objName);
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildGuardrails(List<SplineSample> samples)
        {
            float railOffset = m_roadWidth * 0.5f + 0.35f;
            BuildGuardrailSide(samples, -railOffset, -1f, "Guardrail_Left");
            BuildGuardrailSide(samples, railOffset, 1f, "Guardrail_Right");
        }

        private void BuildGuardrailSide(List<SplineSample> samples, float offset, float sideSign, string objName)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            float bottomY = 0.45f;
            float topY = 0.85f;
            float thickness = 0.12f;

            // Continuous double-faced guardrail beam
            for (int i = 0; i < samples.Count; i++)
            {
                SplineSample s = samples[i];
                Vector3 innerPos = s.Position + s.Right * offset;
                Vector3 outerPos = innerPos + s.Right * (sideSign * thickness);

                verts.Add(innerPos + Vector3.up * bottomY); // +0
                verts.Add(innerPos + Vector3.up * topY);    // +1
                verts.Add(outerPos + Vector3.up * topY);    // +2
                verts.Add(outerPos + Vector3.up * bottomY); // +3

                if (i < samples.Count - 1)
                {
                    int c = i * 4;
                    int n = (i + 1) * 4;

                    // Top face
                    AddQuad(tris, c + 1, n + 1, n + 2, c + 2, sideSign < 0f);
                    // Road-facing face
                    AddQuad(tris, c + 0, n + 0, n + 1, c + 1, sideSign < 0f);
                    // Outer face
                    AddQuad(tris, c + 2, n + 2, n + 3, c + 3, sideSign < 0f);
                }
            }

            Mesh mesh = new Mesh { name = objName, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject obj = new GameObject(objName);
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m_guardrailMaterial;

            // Add guardrail posts every 16m
            GameObject postsRoot = new GameObject($"{objName}_Posts");
            postsRoot.transform.SetParent(obj.transform, false);
            for (int i = 0; i < samples.Count; i += 2)
            {
                SplineSample s = samples[i];
                GameObject post = CreatePropMeshObject(postsRoot.transform, "Post", m_sharedCubeMesh, m_guardrailMaterial,
                    s.Position + s.Right * (offset + sideSign * 0.08f) + Vector3.up * 0.42f, new Vector3(0.1f, 0.85f, 0.1f));
                post.transform.rotation = Quaternion.LookRotation(s.Forward, Vector3.up);
            }
        }

        private static void AddQuad(List<int> tris, int a, int b, int c, int d, bool flip)
        {
            if (!flip)
            {
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(d);
            }
            else
            {
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(a); tris.Add(d); tris.Add(c);
            }
        }

        private void BuildSerraTerrain(List<SplineSample> samples)
        {
            // Keep lateral reach within curve radius so Serra hills stay smooth with zero self-intersection spikes
            float[] offsets = { 0f, 3.2f, 11f, 24f, 44f };
            BuildTerrainSide(samples, -1f, offsets, "SerraTerrain_Left");
            BuildTerrainSide(samples, 1f, offsets, "SerraTerrain_Right");
        }

        private void BuildTerrainSide(List<SplineSample> samples, float sideSign, float[] lateralSteps, string objName)
        {
            int rows = samples.Count;
            int cols = lateralSteps.Length;
            Vector3[] verts = new Vector3[rows * cols];
            Vector2[] uvs = new Vector2[rows * cols];
            int[] tris = new int[(rows - 1) * (cols - 1) * 6];

            float roadHalf = m_roadWidth * 0.5f;

            for (int r = 0; r < rows; r++)
            {
                SplineSample s = samples[r];
                float distS = HighwaySpline.StartS + r * m_segmentLength;

                for (int c = 0; c < cols; c++)
                {
                    float distOut = lateralSteps[c];
                    float totalOffset = roadHalf + distOut;
                    float yDelta = -0.12f;

                    if (c > 0)
                    {
                        // Left side rises into Serra mountains; right side forms scenic hills and valley
                        float hillWave = Mathf.Sin(distS * 0.015f + c * 0.7f) * 0.5f + 0.5f;
                        float ridgeWave = Mathf.Cos(distS * 0.008f - sideSign * 1.2f) * 0.5f + 0.5f;
                        if (sideSign < 0f)
                        {
                            // Smooth rising Atlantic forest mountain slope
                            yDelta = Mathf.Pow(distOut / 44f, 1.3f) * (9f + hillWave * 8f + ridgeWave * 5f) - 0.15f;
                        }
                        else
                        {
                            // Gentle rolling Serra valley & hillside
                            float valleyDip = -Mathf.Sin(Mathf.Clamp01(distOut / 32f) * Mathf.PI) * (3.5f + hillWave * 3f);
                            float farHill = Mathf.Max(0f, (distOut - 22f) / 22f) * (6f + ridgeWave * 6f);
                            yDelta = valleyDip + farHill - 0.2f;
                        }
                    }

                    int idx = r * cols + c;
                    verts[idx] = s.Position + s.Right * (sideSign * totalOffset) + Vector3.up * yDelta;
                    uvs[idx] = new Vector2(totalOffset / 14f, distS / 14f);
                }
            }

            int ti = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int bl = r * cols + c;
                    int br = r * cols + (c + 1);
                    int tl = (r + 1) * cols + c;
                    int tr = (r + 1) * cols + (c + 1);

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

            Mesh mesh = new Mesh { name = objName, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject obj = new GameObject(objName);
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m_grassMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildRoadsideScenery(List<SplineSample> samples)
        {
            GameObject sceneryRoot = new GameObject("BR116_Scenery");
            sceneryRoot.transform.SetParent(transform, false);

            float roadHalf = m_roadWidth * 0.5f;

            for (int i = 2; i < samples.Count - 2; i += 2)
            {
                SplineSample s = samples[i];
                float distS = HighwaySpline.StartS + i * m_segmentLength;

                // Deterministic pseudo-random per segment
                float h1 = Mathf.Abs(Mathf.Sin(distS * 12.9898f) * 43758.5453f) % 1f;
                float h2 = Mathf.Abs(Mathf.Sin(distS * 78.233f) * 24634.6345f) % 1f;

                // Left mountain trees
                float leftDist = roadHalf + 6.5f + h1 * 18f;
                float leftY = Mathf.Pow((leftDist - roadHalf) / 45f, 1.35f) * 16f - 0.3f;
                Vector3 leftPos = s.Position - s.Right * leftDist + Vector3.up * leftY;
                CreateSerraTree(sceneryRoot.transform, leftPos, 0.85f + h2 * 0.75f, h1 > 0.5f);

                // Right hillside trees
                if (i % 4 == 0)
                {
                    float rightDist = roadHalf + 7.5f + h2 * 16f;
                    Vector3 rightPos = s.Position + s.Right * rightDist + Vector3.up * (-1.2f);
                    CreateSerraTree(sceneryRoot.transform, rightPos, 0.9f + h1 * 0.7f, h2 > 0.5f);
                }

                // Brazilian green highway km sign every ~128m
                if (i % 16 == 0)
                {
                    Vector3 signPos = s.Position + s.Right * (roadHalf + 1.8f);
                    CreateHighwaySign(sceneryRoot.transform, signPos, s.Forward);
                }
            }
        }

        private void CreateSerraTree(Transform parent, Vector3 position, float scale, bool darkVariant)
        {
            GameObject tree = new GameObject("SerraTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            tree.transform.localScale = Vector3.one * scale;

            CreatePropMeshObject(tree.transform, "Trunk", m_sharedCylinderMesh, m_trunkMaterial,
                new Vector3(0f, 1.6f, 0f), new Vector3(0.42f, 3.2f, 0.42f));

            Material leafMat = darkVariant ? m_foliageDarkMaterial : m_foliageMaterial;

            // Layered Serra pine / Atlantic forest canopy
            CreatePropMeshObject(tree.transform, "Crown1", m_sharedConeMesh, leafMat,
                new Vector3(0f, 4.0f, 0f), new Vector3(3.6f, 3.4f, 3.6f));
            CreatePropMeshObject(tree.transform, "Crown2", m_sharedConeMesh, leafMat,
                new Vector3(0f, 5.8f, 0f), new Vector3(2.6f, 2.8f, 2.6f));
        }

        private void CreateHighwaySign(Transform parent, Vector3 position, Vector3 forward)
        {
            GameObject sign = new GameObject("BR116_Sign");
            sign.transform.SetParent(parent, false);
            sign.transform.position = position;
            sign.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            CreatePropMeshObject(sign.transform, "Pole", m_sharedCylinderMesh, m_guardrailMaterial,
                new Vector3(0f, 1.8f, 0f), new Vector3(0.12f, 3.6f, 0.12f));
            CreatePropMeshObject(sign.transform, "Board", m_sharedCubeMesh, m_signGreenMaterial,
                new Vector3(0f, 3.4f, 0f), new Vector3(2.4f, 1.15f, 0.08f));
            CreatePropMeshObject(sign.transform, "Border", m_sharedCubeMesh, m_whiteLineMaterial,
                new Vector3(0f, 3.4f, -0.045f), new Vector3(2.15f, 0.12f, 0.02f));
        }
    }
}
