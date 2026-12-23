using UnityEngine;

namespace TruckBrasil.Core
{
    public enum BrazilRouteId
    {
        BR116_SerraDasAraras,
        BR101_PonteRioNiteroi,
        SP160_Imigrantes
    }

    public static class BrazilRouteExtensions
    {
        public static string GetDisplayName(this BrazilRouteId route) => route switch
        {
            BrazilRouteId.BR116_SerraDasAraras => "BR-116 SERRA DAS ARARAS (RJ)",
            BrazilRouteId.BR101_PonteRioNiteroi => "PONTE RIO-NITEROI BR-101 (RJ)",
            BrazilRouteId.SP160_Imigrantes => "RODOVIA DOS IMIGRANTES (SP)",
            _ => "BR-116 SERRA DAS ARARAS (RJ)"
        };

        public static string GetShortCoords(this BrazilRouteId route) => route switch
        {
            BrazilRouteId.BR116_SerraDasAraras => "-22.6815, -43.8455",
            BrazilRouteId.BR101_PonteRioNiteroi => "-22.8712, -43.1538",
            BrazilRouteId.SP160_Imigrantes => "-23.9285, -46.4620",
            _ => "-22.6815, -43.8455"
        };

        public static BrazilRouteId Next(this BrazilRouteId route) => route switch
        {
            BrazilRouteId.BR116_SerraDasAraras => BrazilRouteId.BR101_PonteRioNiteroi,
            BrazilRouteId.BR101_PonteRioNiteroi => BrazilRouteId.SP160_Imigrantes,
            BrazilRouteId.SP160_Imigrantes => BrazilRouteId.BR116_SerraDasAraras,
            _ => BrazilRouteId.BR116_SerraDasAraras
        };
    }

    public struct SplineSample
    {
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Right; // Unity left-handed: +X is right when facing +Z.
        public Vector3 Up;
    }

    /// <summary>
    /// Deterministic 3.2 km Brazilian highway splines in Unity left-handed coordinates
    /// (+Z = forward, +Y = up, +X = right). 100% offline, 60 FPS Android ready.
    /// </summary>
    public static class HighwaySpline
    {
        public const float StartS = -80f;
        public const float EndS = 3200f;

        public static BrazilRouteId ActiveRoute { get; set; } = BrazilRouteId.BR116_SerraDasAraras;

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static Vector3 PositionAt(float s)
        {
            float blend = SmoothStep(40f, 140f, s);
            float ds = Mathf.Max(0f, s - 40f);

            switch (ActiveRoute)
            {
                case BrazilRouteId.BR101_PonteRioNiteroi:
                {
                    // Iconic sweeping coastal bridge rising smoothly to the central Guanabara Bay arch (Vão Central)
                    float x = blend * Mathf.Sin(ds * 0.0018f) * 32f;
                    float arch = Mathf.Exp(-Mathf.Pow((s - 1250f) / 480f, 2f)) * 28f;
                    float y = 14f + arch;
                    return new Vector3(x, y, s);
                }

                case BrazilRouteId.SP160_Imigrantes:
                {
                    // Dramatic sweeping Serra do Mar viaducts & steady mountain climb
                    float x = blend * (
                        Mathf.Sin(ds * 0.0052f) * 48f +
                        Mathf.Cos(ds * 0.0024f) * 24f - 24f
                    );
                    float y = blend * (ds * 0.022f + Mathf.Sin(ds * 0.0045f) * 5.5f);
                    return new Vector3(x, y, s);
                }

                case BrazilRouteId.BR116_SerraDasAraras:
                default:
                {
                    // Winding Serra das Araras mountain highway
                    float x = -blend * (
                        Mathf.Sin(ds * 0.0082f) * 36f +
                        Mathf.Sin(ds * 0.0034f + 0.7f) * 26f
                    );
                    float y = blend * (
                        (1f - Mathf.Cos(ds * 0.0055f)) * 10.5f +
                        Mathf.Sin(ds * 0.0105f) * 2.4f
                    );
                    return new Vector3(x, y, s);
                }
            }
        }

        public static SplineSample Sample(float s)
        {
            const float eps = 0.5f;
            Vector3 pos = PositionAt(s);
            Vector3 p0 = PositionAt(s - eps);
            Vector3 p1 = PositionAt(s + eps);

            Vector3 forward = (p1 - p0).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            if (right.sqrMagnitude < 1e-4f)
            {
                right = Vector3.right;
            }
            Vector3 up = Vector3.Cross(forward, right).normalized;

            return new SplineSample
            {
                Position = pos,
                Forward = forward,
                Right = right,
                Up = up
            };
        }

        public static float HorizontalCurvature(float s)
        {
            SplineSample a = Sample(s - 4f);
            SplineSample b = Sample(s + 4f);
            Vector3 cross = Vector3.Cross(a.Forward, b.Forward);
            return cross.y / 8f;
        }
    }
}
