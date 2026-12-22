using UnityEngine;

namespace TruckBrasil.Core
{
    public struct SplineSample
    {
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Right; // Unity left-handed: +X is right when facing +Z.
        public Vector3 Up;
    }

    /// <summary>
    /// Deterministic 1.8 km BR-116 Serra highway spline in Unity left-handed coordinates
    /// (+Z = forward, +Y = up, +X = right).
    /// </summary>
    public static class HighwaySpline
    {
        public const float StartS = -60f;
        public const float EndS = 1800f;

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static Vector3 PositionAt(float s)
        {
            float blend = SmoothStep(40f, 140f, s);
            float ds = Mathf.Max(0f, s - 40f);

            // Mirror X relative to right-handed Filament spline so curve direction matches player view.
            float x = -blend * (
                Mathf.Sin(ds * 0.0085f) * 34f +
                Mathf.Sin(ds * 0.0036f + 0.7f) * 26f
            );

            float y = blend * (
                (1f - Mathf.Cos(ds * 0.0060f)) * 10.5f +
                Mathf.Sin(ds * 0.0115f) * 2.2f
            );

            return new Vector3(x, y, s);
        }

        public static SplineSample Sample(float s)
        {
            const float eps = 0.5f;
            Vector3 pos = PositionAt(s);
            Vector3 p0 = PositionAt(s - eps);
            Vector3 p1 = PositionAt(s + eps);

            Vector3 forward = (p1 - p0).normalized;
            // In Unity left-handed coords: Cross(Up, Forward) points +X (right).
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

        /// <summary>
        /// Signed horizontal curvature (rad/m). Positive = curving right, negative = curving left.
        /// </summary>
        public static float HorizontalCurvature(float s)
        {
            SplineSample a = Sample(s - 4f);
            SplineSample b = Sample(s + 4f);
            Vector3 cross = Vector3.Cross(a.Forward, b.Forward);
            return cross.y / 8f;
        }
    }
}
