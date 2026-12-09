using ImmersiveGestures;

internal static partial class GestureTests
{
    private static HandSample SignHand(int mask)
    {
        var hand = Hand(0, -.3f, .08f);
        hand.ArmDirection = new V3(0, 0, 1); hand.Palm = new V3(0, 0, 1);
        hand.Little = (mask & 1) != 0 ? 1 : 0;
        hand.Ring = (mask & 2) != 0 ? 1 : 0;
        hand.Middle = (mask & 4) != 0 ? 1 : 0;
        hand.Index = (mask & 8) != 0 ? 1 : 0;
        hand.Thumb = (mask & 16) != 0 ? 1 : 0;
        return hand;
    }
    private static TKAction TKStep(TelekinesisGesture recognizer, HandSample hand, bool held = false, bool target = true,
        bool tracking = true, float dt = .1f) => recognizer.Step(hand, tracking, held, target, 0, 22, 15, 23, dt);

    private static void TelekinesisTests()
    {
        Test("TK defaults use the specified fingers and distinguish disabled from all-open", () =>
        {
            int[] masks = { 0, 22, 15, 23 };
            for (int i = 0; i < masks.Length; i++)
                Check(TelekinesisGesture.Match(HandSignGesture.Read(SignHand(masks[i])), 0, 22, 15, 23) == (TKAction)(i + 1), "Wrong TK finger assignment");
            Check(TelekinesisGesture.Match(0, -1, 22, 15, 23) == TKAction.None, "Disabled interpreted as open hand");
            Check(TelekinesisGesture.Match(0, 0, 0, 15, 23) == TKAction.None, "Duplicate sign selected arbitrarily");
        });
        Test("TK grab requires a stable forward tracked hand and a native target", () =>
        {
            var gesture = new TelekinesisGesture(); var hand = SignHand(0);
            for (int i = 0; i < 4; i++) Check(TKStep(gesture, hand) == TKAction.None, "Grab too early");
            Check(TKStep(gesture, hand) == TKAction.Grab, "Short-arm grab not recognized");
            gesture.Reset(); hand.ArmDirection = new V3(0, -1, 0);
            for (int i = 0; i < 6; i++) Check(TKStep(gesture, hand) != TKAction.Grab, "Lowered hand grabbed");
            hand = SignHand(0); gesture.Reset();
            for (int i = 0; i < 6; i++) Check(TKStep(gesture, hand, target: false) != TKAction.Grab, "Grab without a target");
            Check(TKStep(gesture, hand, tracking: false) == TKAction.Release, "Unsupported tracking active");
            hand.ArmDirection.Z = float.NaN;
            for (int i = 0; i < 6; i++) Check(TKStep(gesture, hand) != TKAction.Grab, "Invalid arm direction grabbed");
        });
        Test("Held TK objects accept spin pull and repel without constraining wrist orientation", () =>
        {
            int[] masks = { 22, 15, 23 };
            for (int n = 0; n < masks.Length; n++)
            {
                var gesture = new TelekinesisGesture(); var hand = SignHand(masks[n]);
                hand.ArmDirection = hand.Palm = new V3(0, -1, 0);
                for (int i = 0; i < 4; i++) Check(TKStep(gesture, hand, true) == TKAction.None, "TK action too early");
                Check(TKStep(gesture, hand, true) == (TKAction)(n + 2), "Held TK command rejected");
                for (int i = 0; i < 8; i++) Check(TKStep(gesture, hand, true) == (TKAction)(n + 2), "TK command did not remain active");
            }
        });
        Test("TK transitions preserve holding but suspend motion until the new sign stabilizes", () =>
        {
            var gesture = new TelekinesisGesture();
            for (int i = 0; i < 6; i++) TKStep(gesture, SignHand(15), true);
            Check(TKStep(gesture, SignHand(23), true) == TKAction.None, "Pull continued during repel transition");
            for (int i = 0; i < 3; i++) Check(TKStep(gesture, SignHand(23), true) == TKAction.None, "Repel too early");
            Check(TKStep(gesture, SignHand(23), true) == TKAction.Repel, "Repel transition failed");
            Check(TKStep(gesture, SignHand(31), true) == TKAction.None, "Brief transition released object");
            Check(TKStep(gesture, SignHand(31), true) == TKAction.None, "Grace shorter than 0.2 seconds");
            Check(TKStep(gesture, SignHand(31), true) == TKAction.Release, "Unassigned sign never released object");
        });
        Test("TK resets on unavailable hands and stalled frames; invalid curls never match", () =>
        {
            var gesture = new TelekinesisGesture(); var hand = SignHand(0);
            for (int i = 0; i < 6; i++) TKStep(gesture, hand);
            Check(TKStep(gesture, hand, dt: .3f) == TKAction.Release, "Stall preserved TK");
            Check(TKStep(gesture, hand, dt: float.NaN) == TKAction.Release, "Invalid time preserved TK");
            Check(TKStep(gesture, hand) == TKAction.None, "Reset retained prior hold time");
            hand.Available = false; Check(TKStep(gesture, hand, true) == TKAction.Release, "Busy hand remained active");
            foreach (float bad in new[] { -1f, 2f, float.NaN, float.PositiveInfinity, .5f })
            { hand = SignHand(0); hand.Thumb = bad; Check(HandSignGesture.Read(hand) == -1, "Invalid curl accepted"); }
        });
        Test("Custom TK assignments support all 32 signs and reject conflicts", () =>
        {
            for (int mask = 0; mask < 32; mask++)
            {
                Check(TelekinesisGesture.Match(mask, -1, mask, -1, -1) == TKAction.Spin, "Custom sign unavailable");
                Check(TelekinesisGesture.Match(mask, mask, mask, -1, -1) == TKAction.None, "Conflicting custom sign accepted");
            }
        });
        Test("TK acquisition and release agree across common VR frame rates", () =>
        {
            foreach (int rate in new[] { 72, 90, 120, 144 })
            {
                var gesture = new TelekinesisGesture(); int frames = 0; TKAction action;
                do { action = TKStep(gesture, SignHand(0), dt: 1f / rate); frames++; } while (action == TKAction.None && frames < rate);
                Check(action == TKAction.Grab && System.Math.Abs(frames / (float)rate - .5f) < .02f && gesture.Capturing, "TK acquisition timing at " + rate);
                frames = 0;
                do { action = TKStep(gesture, SignHand(31), true, dt: 1f / rate); frames++; } while (action == TKAction.None && frames < rate);
                Check(action == TKAction.Release && System.Math.Abs(frames / (float)rate - .2f) < .02f && !gesture.Capturing, "TK release timing at " + rate);
            }
        });
    }
}
