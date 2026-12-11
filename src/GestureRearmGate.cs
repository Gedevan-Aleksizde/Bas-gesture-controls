namespace ImmersiveGestures
{
    public sealed class GestureRearmGate
    {
        public bool NeedsRelease { get; private set; }
        public bool Step(bool uiInteraction, bool pose)
        {
            if (uiInteraction) { NeedsRelease = true; return false; }
            if (!NeedsRelease) return true;
            if (!pose) NeedsRelease = false;
            return false;
        }
    }
}
