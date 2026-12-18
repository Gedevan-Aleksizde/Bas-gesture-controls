using System;
using System.Collections.Generic;
namespace ImmersiveGestures
{
    public sealed class FixedGridTrace
    {
        public const float HalfSize = .125f;
        private readonly PatternTrace trace = new PatternTrace();
        private readonly List<V3> vertices = new List<V3>();
        private int nodes; private float age;
        private readonly bool skipInitialCenter;
        private bool waitingForStart;
        public FixedGridTrace(bool skipInitialCenter = false) { this.skipInitialCenter = skipInitialCenter; }
        public bool GuideReady => Active && age <= 6;
        public bool AwaitingRelease { get; private set; }
        public bool Active => trace.Active; public bool Accepting => trace.Accepting;
        public int PointCount => trace.Digits.Length;
        public IReadOnlyList<V3> Points => vertices;
        public static V3 Node(int number) => PatternTrace.Node(number) * 1.25f;
        public string Step(V3 point, bool drawing, float dt)
        {
            if (AwaitingRelease)
            {
                if (!drawing) AwaitingRelease = false;
                return null;
            }
            // Allow a small overshoot beyond the hit area on the finger-centred grid.
            if (skipInitialCenter && Active && drawing &&
                (Math.Abs(point.X) > .20f || Math.Abs(point.Y) > .20f || Math.Abs(point.Z) > .10f))
            {
                Reset();
                AwaitingRelease = true;
                return null;
            }
            if (!Active && drawing) { vertices.Clear(); nodes = 0; age = 0; waitingForStart = skipInitialCenter; }
            age += dt;
            bool inside = Math.Abs(point.X) <= .16f && Math.Abs(point.Y) <= .16f && Math.Abs(point.Z) <= .05f;
            // The starting finger defines the centre; it is not an intentional node hit.
            if (waitingForStart && drawing)
            {
                if (point.X * point.X + point.Y * point.Y <= .035f * .035f) inside = false;
                else waitingForStart = false;
            }
            string result = trace.Step(inside ? point * .8f : new V3(0, 0, 1), drawing, dt);
            if (result != null) { vertices.Clear(); nodes = 0; return result; }
            if (Accepting)
            {
                if (vertices.Count > nodes) vertices.RemoveAt(vertices.Count - 1);
                while (nodes < trace.Digits.Length) { vertices.Add(Node(trace.Digits[nodes] - '0')); nodes++; }
                vertices.Add(point);
            }
            return null;
        }
        public void Reset() { trace.Reset(); vertices.Clear(); nodes = 0; AwaitingRelease = false; }
    }
}
