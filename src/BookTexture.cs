using System;

namespace ImmersiveGestures
{
    // Deterministic, opaque leather tooling and paper edges; no external bundle.
    public static class BookTexture
    {
        public const int Size = 128;
        public static V3 Pixel(bool paper, int x, int y)
        {
            float grain = ((x * 17 + y * 31 + x * y * 7) & 31) / 31f;
            if (paper)
            {
                float shade = y % 6 == 0 ? .64f : .88f + grain * .1f;
                return new V3(shade, shade * .94f, shade * .78f);
            }
            int edge = Math.Min(Math.Min(x, Size - 1 - x), Math.Min(y, Size - 1 - y));
            int diamond = Math.Abs(x - Size / 2) + Math.Abs(y - Size / 2);
            if ((edge >= 9 && edge <= 11) || (diamond >= 24 && diamond <= 26))
                return new V3(.82f, .58f, .22f);
            float leather = .18f + grain * .08f;
            return new V3(leather, leather * .32f, leather * .16f);
        }
    }
}
