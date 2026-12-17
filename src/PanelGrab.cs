using System;

namespace ImmersiveGestures
{
    // The two bars use panel coordinates. Translation uses world metres.
    internal sealed class PanelGrab
    {
        internal const float BarY = 401, BarWidth = 360;
        private int held = 3;
        private V3 offset;
        internal int Owner { get; private set; } = -1;
        internal int Bar { get; private set; }
        internal V3 Position { get; private set; }

        internal void Reset()
        {
            held = 3; // Require a fresh grip after opening or losing tracking.
            Owner = -1;
            Bar = 0;
        }

        internal bool Pressed(int hand, bool grip)
        {
            int bit = 1 << hand;
            bool pressed = grip && (held & bit) == 0;
            held = grip ? held | bit : held & ~bit;
            return pressed;
        }

        internal void Begin(int hand, V3 local, V3 grip, V3 panel)
        {
            if (Owner >= 0 || !(Math.Abs(local.X) <= BarWidth / 2 + 35 &&
                Math.Abs(Math.Abs(local.Y) - BarY) <= 60 && local.Z >= -230 && local.Z <= 70)) return;
            Owner = hand;
            Bar = local.Y > 0 ? 1 : -1;
            offset = panel - grip;
            Position = panel;
        }

        internal bool Move(int hand, V3 grip)
        {
            if (hand != Owner) return false;
            V3 next = grip + offset;
            if (!((next - Position).Length < .4f)) { Reset(); return false; }
            Position = next;
            return true;
        }
    }
}
