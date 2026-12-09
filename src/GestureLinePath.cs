using System;
using System.Collections.Generic;

namespace ImmersiveGestures
{
    // Display geometry only. Recognition retains the unsimplified input.
    public sealed class GestureLinePath
    {
        private readonly List<V3> vertices = new List<V3>();
        private readonly List<V3> pending = new List<V3>();
        public IReadOnlyList<V3> Points => vertices;

        public void Step(V3 point, bool corners)
        {
            if (!GestureShape.Finite(point.X) || !GestureShape.Finite(point.Y) || !GestureShape.Finite(point.Z))
            { Reset(); return; }
            if (vertices.Count == 0)
            {
                vertices.Add(point); vertices.Add(point); pending.Add(point); return;
            }
            vertices[vertices.Count - 1] = point;
            if (!corners || vertices.Count >= 128 || (point - pending[pending.Count - 1]).Length < .001f) return;
            pending.Add(point);
            if (pending.Count < 3) return;
            V3 start = pending[0], direction = point - start;
            float lengthSquared = V3.Dot(direction, direction), maximum = 0, span = 0;
            int corner = 0;
            for (int i = 1; i < pending.Count - 1; i++)
            {
                V3 delta = pending[i] - start;
                span = Math.Max(span, V3.Dot(delta, delta));
                float t = lengthSquared > .00000001f ? Math.Max(0, Math.Min(1, V3.Dot(delta, direction) / lengthSquared)) : 0;
                V3 offset = delta - direction * t;
                float distance = V3.Dot(offset, offset);
                if (distance > maximum) { maximum = distance; corner = i; }
            }
            span = Math.Max(span, lengthSquared);
            // Relative tolerance follows drawing size; the small floor rejects
            // millimetre hand tremor. No fixed nine-point grid is imposed.
            float toleranceSquared = Math.Max(.003f * .003f, span * .06f * .06f);
            if (corner == 0 || maximum <= toleranceSquared || (point - pending[corner]).Length < .003f) return;
            vertices.Insert(vertices.Count - 1, pending[corner]);
            pending.RemoveRange(0, corner);
        }

        public void Reset() { vertices.Clear(); pending.Clear(); }
    }
}
