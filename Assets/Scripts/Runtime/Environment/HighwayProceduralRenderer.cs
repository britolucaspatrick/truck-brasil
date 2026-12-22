using UnityEngine;
using TruckBrasil.Core;

namespace TruckBrasil.Environment
{
    public class HighwayProceduralRenderer : MonoBehaviour
    {
        [SerializeField] private Material m_asphaltMaterial;
        [SerializeField] private float m_segmentLength = 20f;
        [SerializeField] private float m_roadWidth = 12f;

        private void Start()
        {
            GenerateHighway();
        }

        private void GenerateHighway()
        {
            for (float s = HighwaySpline.StartS; s < HighwaySpline.EndS; s += m_segmentLength)
            {
                CreateRoadSegment(s);
            }
        }

        private void CreateRoadSegment(float s)
        {
            GameObject segment = new GameObject($"RoadSegment_{s:F0}");
            segment.transform.parent = transform;

            MeshFilter mf = segment.AddComponent<MeshFilter>();
            MeshRenderer mr = segment.AddComponent<MeshRenderer>();

            Material mat = m_asphaltMaterial;
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.2f, 0.22f, 0.25f) // Realistic dark asphalt gray
                };
            }
            mr.material = mat;

            SplineSample sampleA = HighwaySpline.Sample(s);
            SplineSample sampleB = HighwaySpline.Sample(s + m_segmentLength);

            Mesh mesh = new Mesh();
            Vector3 halfRight = sampleA.Right * (m_roadWidth * 0.5f);
            Vector3 halfRightB = sampleB.Right * (m_roadWidth * 0.5f);

            Vector3[] vertices = new Vector3[4]
            {
                sampleA.Position - halfRight,
                sampleA.Position + halfRight,
                sampleB.Position - halfRightB,
                sampleB.Position + halfRightB
            };

            int[] triangles = new int[6] { 0, 1, 2, 2, 1, 3 };
            Vector2[] uv = new Vector2[4]
            {
                new Vector2(0, 0),
                new Vector2(1, 0),
                new Vector2(0, 1),
                new Vector2(1, 1)
            };

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.uv = uv;
            mesh.RecalculateNormals();

            mf.mesh = mesh;

            MeshCollider mc = segment.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }
    }
}
