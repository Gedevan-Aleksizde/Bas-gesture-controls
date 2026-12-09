using System;

namespace ImmersiveGestures
{
    internal static class TouchRippleTiming
    {
        internal const float Duration = .45f;
        internal static void Sample(float elapsed, int ring, out float radius, out float opacity)
        {
            float age = elapsed - ring * .08f;
            float progress = Math.Max(0, Math.Min(1, age / (Duration - ring * .08f)));
            radius = .06f + .44f * (1 - (1 - progress) * (1 - progress));
            opacity = age < 0 ? 0 : .9f * (1 - progress) * (1 - progress);
        }
    }
}
