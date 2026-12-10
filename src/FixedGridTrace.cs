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
        public bool GuideReady => Active && age <= 6;
        public bool Active => trace.Active; public bool Accepting => trace.Accepting;
        public int PointCount => trace.Digits.Length;
        public IReadOnlyList<V3> Points => vertices;
        public static V3 Node(int number) => PatternTrace.Node(number) * 1.25f;
        public string Step(V3 point, bool drawing, float dt)
        {
            if (!Active && drawing) { vertices.Clear(); nodes = 0; age = 0; }
            age += dt;
            bool inside = Math.Abs(point.X) <= .16f && Math.Abs(point.Y) <= .16f && Math.Abs(point.Z) <= .05f;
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
        public void Reset() { trace.Reset(); vertices.Clear(); nodes = 0; }
    }
}
