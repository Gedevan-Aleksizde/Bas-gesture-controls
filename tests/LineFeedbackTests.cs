using System;
using ImmersiveGestures;

internal static partial class GestureTests
{
    private static void LineFeedbackTests()
    {
        Test("Menu feedback is a single start-to-finger segment even along a curved movement", () =>
        {
            var line = new GestureLinePath(); var start = new V3(1, 2, 3);
            line.Step(start, false);
            for (int i = 0; i <= 100; i++) line.Step(new V3(1 + i * .01f, 2 + (float)Math.Sin(i), 3), false);
            Check(line.Points.Count == 2 && (line.Points[0] - start).Length == 0, "Menu line retained historical bends or moved its start");
            Check((line.Points[1] - new V3(2, 2 + (float)Math.Sin(100), 3)).Length < .0001f, "Menu endpoint does not follow the finger");
        });
        Test("Magic feedback pins a turn and moves only the last segment endpoint", () =>
        {
            var line = new GestureLinePath();
            for (int i = 0; i <= 20; i++) line.Step(new V3(i * .005f, 0, 0), true);
            Check(line.Points.Count == 2, "Straight movement added knots");
            for (int i = 1; i <= 20; i++) line.Step(new V3(.1f, i * .005f, 0), true);
            Check(line.Points.Count == 3 && (line.Points[1] - new V3(.1f, 0, 0)).Length < .001f, "Turn was not pinned at the corner");
            V3 corner = line.Points[1]; line.Step(new V3(.1f, .1004f, 0), true);
            Check(line.Points.Count == 3 && (line.Points[1] - corner).Length == 0, "Live endpoint dragged a fixed corner");
            Check(Math.Abs(line.Points[2].Y - .1004f) < .00001f, "Submillimetre endpoint motion was lost");
        });
        Test("Corner feedback tolerates tremor at different drawing sizes", () =>
        {
            foreach (float size in new[] { .05f, .2f, 1f })
            {
                var line = new GestureLinePath();
                for (int i = 0; i <= 100; i++) line.Step(new V3(size * i / 100, (i % 2) * .0005f, 0), true);
                Check(line.Points.Count == 2, "Tremor produced knots at size " + size);
                for (int i = 1; i <= 100; i++) line.Step(new V3(size, size * i / 100, 0), true);
                Check(line.Points.Count == 3, "Scaled right angle lost its corner at size " + size);
            }
        });
        Test("Reversals and revisits remain visible instead of collapsing to a zero-length line", () =>
        {
            var line = new GestureLinePath();
            for (int i = 0; i <= 20; i++) line.Step(new V3(i * .005f, 0, 0), true);
            for (int i = 19; i >= 0; i--) line.Step(new V3(i * .005f, 0, 0), true);
            Check(line.Points.Count == 3 && Math.Abs(line.Points[1].X - .1f) < .001f, "Reversal lost its farthest vertex");
            Check(line.Points[2].Length == 0, "Revisit endpoint is incorrect");
            line.Reset(); line.Step(new V3(2, 3, 4), true);
            Check(line.Points.Count == 2 && line.Points[0].X == 2, "Reset retained an old corner");
        });
        Test("Feedback survives brief input gaps and clears on committed or rejected traces", () =>
        {
            var trace = new FreeformTrace(); trace.Step(default, true, .1f);
            trace.Step(new V3(.1f, 0, 0), true, .1f); trace.Step(new V3(.1f, .1f, 0), true, .1f);
            int count = trace.Feedback.Points.Count;
            trace.Step(default, false, .1f);
            Check(trace.Active && trace.Feedback.Points.Count == count, "Brief gap discarded feedback vertices");
            trace.Step(new V3(.1f, .12f, 0), true, .1f);
            Check(trace.Feedback.Points.Count == count && trace.Feedback.Points[0].Length == 0, "Resuming input moved its start");
            trace.Step(default, false, .13f);
            Check(!trace.Active && trace.Feedback.Points.Count == 0, "Committed stroke leaked feedback into the next gesture");
            trace.Step(default, true, .1f); trace.Reset();
            Check(trace.Feedback.Points.Count == 0, "Runtime reset did not clear feedback");
        });
        Test("Simplified feedback never replaces the raw recognition stroke", () =>
        {
            var trace = new FreeformTrace(); var raw = new V3[101];
            for (int i = 0; i < raw.Length; i++)
            {
                raw[i] = new V3(i * .002f, (float)Math.Sin(i * .03f) * .02f, 0);
                trace.Step(raw[i], true, .01f);
            }
            Check(trace.Feedback.Points.Count < trace.PointCount / 2, "Feedback retained every raw sample");
            V3[] result = trace.Step(default, false, .13f);
            Check(GestureShape.Error(result, GestureShape.Normalize(raw)) < .000001f, "Display simplification changed spell recognition");
        });
        Test("Menu feedback starts before the display delay and renews its anchor on reversal", () =>
        {
            var swipe = new SwipeGesture(); var hand = Hand(0, 0, .4f);
            hand.Index = 0; hand.Middle = hand.Ring = hand.Little = 1;
            swipe.Step(hand, false, .05f); int first = swipe.StrokeVersion;
            Check(swipe.PoseActive && !swipe.TrailReady, "Menu stroke start waits for visible feedback");
            hand.Position.X = -.35f;
            Check(swipe.Step(hand, false, .2f) == BookAction.Open && swipe.StrokeVersion != first, "Opening did not renew the reverse gesture anchor");
        });
    }
}
