namespace ImmersiveGestures
{
    public enum TKAction { None, Grab, Spin, Pull, Repel, Release }

    public sealed class TelekinesisGesture
    {
        private TKAction candidate;
        private float elapsed, gap;
        public bool Capturing => candidate == TKAction.Grab && elapsed > 0;

        public static TKAction Match(int mask, int grab, int spin, int pull, int repel)
        {
            if (mask < 0 || mask > 31) return TKAction.None;
            int matches = (mask == grab ? 1 : 0) + (mask == spin ? 1 : 0) + (mask == pull ? 1 : 0) + (mask == repel ? 1 : 0);
            if (matches != 1) return TKAction.None;
            return mask == grab ? TKAction.Grab : mask == spin ? TKAction.Spin : mask == pull ? TKAction.Pull : TKAction.Repel;
        }

        public TKAction Step(HandSample hand, bool tracking, bool held, bool target,
            int grab, int spin, int pull, int repel, float dt)
        {
            if (!tracking || !hand.Available || !(dt > 0 && dt <= .2f))
            { Reset(); return TKAction.Release; }
            TKAction action = Match(HandSignGesture.Read(hand), grab, spin, pull, repel);
            // Only acquisition needs a forward-facing hand. Once held, wrist
            // orientation remains free so that objects can actually be manipulated.
            if (!held && (!target || !(hand.ArmDirection.Z > .35f && hand.Palm.Z > .65f) || action != TKAction.Grab))
                action = TKAction.None;
            if (action == TKAction.None)
            {
                elapsed = 0; candidate = TKAction.None; gap += dt;
                return gap > .2f ? TKAction.Release : TKAction.None;
            }
            gap = 0;
            if (candidate != action) { candidate = action; elapsed = 0; }
            elapsed += dt;
            return elapsed >= .5f ? action : TKAction.None;
        }

        public void Reset() { candidate = TKAction.None; elapsed = gap = 0; }
    }
}
