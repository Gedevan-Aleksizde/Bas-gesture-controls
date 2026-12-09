using System;
using System.Collections.Generic;

namespace ImmersiveGestures
{
    // Translation and uniform-scale invariance; retain aspect ratio, orientation,
    // starting point and drawing direction so distinct gestures stay distinct.
    public static class GestureShape
    {
        public const int Samples = 64;
        public const float MaximumError = .10f, MinimumMargin = .035f;

        public static V3[] Normalize(IReadOnlyList<V3> points)
        {
            if (points == null || points.Count < 2) return Array.Empty<V3>();
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, length = 0;
            for (int i = 0; i < points.Count; i++)
            {
                V3 p = points[i];
                if (!Finite(p.X) || !Finite(p.Y) || !Finite(p.Z)) return Array.Empty<V3>();
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
                if (i > 0) length += Distance(points[i - 1], p);
            }
            float size = Math.Max(maxX - minX, maxY - minY);
            if (!Finite(size) || !Finite(length) || size <= .000001f || length <= .000001f) return Array.Empty<V3>();
            var result = new V3[Samples];
            int segment = 1; float before = 0;
            for (int i = 0; i < Samples; i++)
            {
                float target = length * i / (Samples - 1);
                float part = Distance(points[segment - 1], points[segment]);
                while (segment < points.Count - 1 && (part <= .000001f || before + part < target))
                { before += part; segment++; part = Distance(points[segment - 1], points[segment]); }
                float t = part > .000001f ? Math.Max(0, Math.Min(1, (target - before) / part)) : 0;
                V3 p = points[segment - 1] + (points[segment] - points[segment - 1]) * t;
                result[i] = new V3((p.X - (minX + maxX) * .5f) / size, (p.Y - (minY + maxY) * .5f) / size, 0);
            }
            return result;
        }

        public static V3[] Template(string pattern)
        {
            if (!SpellBindings.ValidPattern(pattern) || pattern.Length < 2) return Array.Empty<V3>();
            var nodes = new V3[pattern.Length];
            for (int i = 0; i < nodes.Length; i++) nodes[i] = PatternTrace.Node(pattern[i] - '0');
            return Normalize(nodes);
        }

        public static float Error(IReadOnlyList<V3> a, IReadOnlyList<V3> b)
        {
            if (a == null || b == null || a.Count != Samples || b.Count != Samples) return float.PositiveInfinity;
            float sum = 0;
            for (int i = 0; i < Samples; i++) sum += Distance(a[i], b[i]);
            return sum / Samples;
        }

        public static string ToPattern(IReadOnlyList<V3> normalized)
        {
            if (normalized == null || normalized.Count != Samples) return "";
            var trace = new PatternTrace();
            foreach (V3 p in normalized) trace.Step(p * (PatternTrace.Spacing * 2), true, .01f);
            string pattern = trace.Step(default, false, .13f) ?? "";
            return Error(normalized, Template(pattern)) <= MaximumError ? pattern : "";
        }

        private static float Distance(V3 a, V3 b)
        { float x = a.X - b.X, y = a.Y - b.Y; return (float)Math.Sqrt(x * x + y * y); }
        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public sealed class FreeformTrace
    {
        public int PointCount => points.Count;
        public bool Active { get; private set; }
        public bool Accepting { get; private set; }
        public GestureLinePath Feedback { get; } = new GestureLinePath();
        private readonly List<V3> points = new List<V3>();
        private float age, gap;
        private bool rejected;

        public V3[] Step(V3 point, bool drawing, float dt)
        {
            Accepting = false;
            if (!(dt > 0 && dt <= .2f)) { Reset(); return null; }
            if (!drawing)
            {
                if (!Active) return null;
                age += dt; if (age > 6) rejected = true;
                gap += dt;
                if (gap <= .12f) return null;
                V3[] result = Finish(); Reset(); return result;
            }
            if (!Active) { Reset(); Active = true; }
            age += dt; gap = 0;
            if (age > 6 || !GestureShape.Finite(point.X) || !GestureShape.Finite(point.Y) || !GestureShape.Finite(point.Z)) rejected = true;
            if (rejected) return null;
            if (points.Count == 0 || (point - points[points.Count - 1]).Length >= .001f)
            {
                if (points.Count >= 2048) { rejected = true; return null; }
                points.Add(point);
            }
            Feedback.Step(point, true);
            Accepting = true;
            return null;
        }

        private V3[] Finish()
        {
            if (rejected || points.Count < 2) return Array.Empty<V3>();
            float minX = points[0].X, maxX = minX, minY = points[0].Y, maxY = minY, minZ = points[0].Z, maxZ = minZ;
            foreach (V3 p in points)
            {
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
                minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z);
            }
            float size = Math.Max(maxX - minX, maxY - minY);
            // Reject tremor and mostly depth-wise movement, rather than imposing
            // a particular keypad size or a fixed world-space drawing position.
            if (size < .02f || maxZ - minZ > Math.Max(.04f, size * .6f)) return Array.Empty<V3>();
            return GestureShape.Normalize(points);
        }

        public void Reset() { Active = Accepting = rejected = false; points.Clear(); Feedback.Reset(); age = gap = 0; }
    }
}
