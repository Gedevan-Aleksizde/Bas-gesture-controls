using System;
using ImmersiveGestures;

internal static class GestureTests
{
    private static int passed;
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }
    private static void Test(string name, Action body)
    {
        body(); passed++; Console.WriteLine("PASS " + name);
    }
    private static HandSample Hand(float x = 0, float y = -.35f, float z = .35f) => new HandSample
    {
        Position = new V3(x, y, z), Palm = new V3(0, 1, 0),
        IndexDirection = new V3(0, 1, 0), Available = true
    };
    private static void Join(out HandSample left, out HandSample right)
    {
        left = Hand(-.04f); right = Hand(.04f);
        left.Palm = new V3(1, 0, 0); right.Palm = new V3(-1, 0, 0);
    }
    private static void Ready(BookGesture book, HandSample left, HandSample right)
    {
        for (int i = 0; i < 55; i++) Check(book.Step(left, right, false, .01f) == BookAction.None, "Premature book open");
    }
    public static void Main()
    {
        Test("Hold requires half a second", () =>
        {
            var h = new HoldGesture();
            for (int i = 0; i < 49; i++) Check(!h.Step(true, .01f), "Too early");
            for (int i = 0; i < 3; i++) h.Step(true, .01f);
            Check(h.Active, "Did not activate");
        });
        Test("Brief hand tremor preserves recognition", () =>
        {
            var h = new HoldGesture();
            for (int i = 0; i < 30; i++) h.Step(true, .01f);
            for (int i = 0; i < 5; i++) h.Step(false, .01f);
            for (int i = 0; i < 23; i++) h.Step(true, .01f);
            Check(h.Active, "Brief gap reset hold");
        });
        Test("Pose release cancels and requires a new full hold", () =>
        {
            var h = new HoldGesture();
            h.Step(true, .6f); h.Step(false, .15f);
            Check(!h.Active && !h.Step(true, .2f), "Pose stuck active");
        });
        Test("Palm pose tolerates inclination with release hysteresis", () =>
        {
            var h = Hand(0, -.2f, .5f); h.Palm = new V3(.3f, .2f, .9f);
            Check(Poses.Wheel(h, 1, false), "Valid palm pose rejected");
            h.Palm.Z = .72f;
            Check(!Poses.Wheel(h, 1, false) && Poses.Wheel(h, 1, true), "Missing hysteresis");
        });
        Test("Held items and disabled mode cannot trigger wheels", () =>
        {
            var h = Hand(0, -.2f, .5f); h.Palm = new V3(0, 0, 1);
            Check(!Poses.Wheel(h, 0, false), "Disabled pose active");
            h.Available = false; Check(!Poses.Wheel(h, 1, false), "Occupied hand active");
        });
        Test("Point-up requires index extended and other fingers curled", () =>
        {
            var h = Hand(0, .1f); h.Middle = h.Ring = h.Little = .8f;
            Check(Poses.Wheel(h, 2, false), "Point-up rejected");
            h.Index = .9f; Check(!Poses.Wheel(h, 2, false), "Fist accepted");
            h.Index = 0; h.IndexDirection = new V3(0, 0, 1);
            Check(!Poses.Wheel(h, 2, false), "Horizontal pointing accepted");
        });
        Test("Book preview precedes opening and requires palms opening upward", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); Ready(b, l, r);
            Check(b.Preview, "No book preview");
            l.Position.X = -.2f; r.Position.X = .2f;
            Check(b.Step(l, r, false, .01f) == BookAction.None, "Separation alone opened book");
            l.Palm = r.Palm = new V3(0, 1, 0);
            Check(b.Step(l, r, false, .01f) == BookAction.Open && !b.Preview, "Book did not open");
        });
        Test("Book gesture away from chest is ignored", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); l.Position.Y = r.Position.Y = .2f;
            Ready(b, l, r); Check(!b.Preview, "Above-head book accepted");
        });
        Test("Book preview expires without opening", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r); Ready(b, l, r);
            l.Position.X = -.1f; r.Position.X = .1f;
            for (int i = 0; i < 410; i++) b.Step(l, r, false, .01f);
            Check(!b.Preview, "Preview never expired");
        });
        Test("Closing book requires an inward movement after opening", () =>
        {
            var b = new BookGesture(); Join(out var l, out var r);
            Check(b.Step(l, r, true, .01f) == BookAction.None, "Closed on entry");
            l.Position.X = -.2f; r.Position.X = .2f;
            b.Step(l, r, true, .01f); b.Step(l, r, true, .01f);
            l.Position.X = -.04f; r.Position.X = .04f;
            Check(b.Step(l, r, true, .01f) == BookAction.Close, "Closing ignored");
        });
        Test("Left swipe opens and reverse closes without releasing the pose", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .01f); h.Position.X = -.10f;
            Check(s.Step(h, false, .1f) == BookAction.Open, "Swipe did not open");
            h.Position.X = .3f;
            Check(s.Step(h, true, .1f) == BookAction.None, "Swipe retriggered");
            Check(s.Step(h, true, .1f) == BookAction.None, "Swipe ignored cooldown");
            Check(s.Step(h, true, .1f) == BookAction.Close, "Reverse swipe did not close");
            Check(s.Step(h, false, .1f) == BookAction.None, "Stationary endpoint reopened menu");
        });
        Test("Swipe feedback follows valid pose and clears on release or reset", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            Check(!s.PoseActive, "Feedback before gesture");
            s.Step(h, false, .01f); Check(s.PoseActive, "Missing swipe feedback");
            h.Position.X = -.1f; s.Step(h, false, .1f);
            Check(s.PoseActive, "Feedback lost on success");
            h.Available = false; s.Step(h, true, .01f);
            Check(!s.PoseActive, "Feedback persisted after pose release");
            h.Available = true; s.Step(h, true, .01f); s.Reset();
            Check(!s.PoseActive, "Feedback persisted after mode or scene reset");
        });
        Test("Occupied hands and off-height poses never display swipe feedback", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.25f, 0); h.Middle = h.Ring = h.Little = .8f;
            h.Available = false; s.Step(h, false, .01f);
            Check(!s.PoseActive, "Occupied hand emitted trail");
            h.Available = true; h.Position.Y = -.4f; s.Step(h, false, .01f);
            Check(!s.PoseActive, "Off-height hand emitted trail");
        });
        Test("Vertical and very slow swipes are ignored", () =>
        {
            var s = new SwipeGesture(); var h = Hand(.2f, 0); h.Middle = h.Ring = h.Little = .8f;
            s.Step(h, false, .01f); h.Position = new V3(-.2f, .18f, .35f);
            Check(s.Step(h, false, .1f) == BookAction.None, "Diagonal swipe accepted");
            s.Reset(); h.Position = new V3(.2f, 0, .35f); s.Step(h, false, .01f);
            h.Position.X = -.2f;
            Check(s.Step(h, false, 1.2f) == BookAction.None, "Slow swipe accepted");
        });
        Test("UI entry with thumb already curled never clicks", () =>
        {
            var t = new ThumbClick(); t.Step(.9f, true, out var down, out _);
            Check(!down, "Click on focus entry");
            t.Step(.1f, true, out _, out _); t.Step(.9f, true, out down, out _);
            Check(down && t.Pressed, "Thumb click ignored");
            t.Step(.8f, true, out down, out var up); Check(!down && !up, "Repeated click while held");
            t.Step(.1f, true, out down, out up); Check(up && !down, "No click release");
        });
        Test("UI focus loss releases thumb click and requires rearm", () =>
        {
            var t = new ThumbClick(); t.Step(0, true, out _, out _); t.Step(1, true, out _, out _);
            t.Step(1, false, out _, out var up); Check(up && !t.Pressed, "Stuck UI click");
            t.Step(1, true, out var down, out _); Check(!down, "Click after focus return");
        });
        Test("Native and gesture clicks cannot release each other", () =>
        {
            var c = new CombinedClick(); c.Step(true, false, true, false, out var down, out _);
            Check(down, "Native click ignored");
            c.Step(false, true, true, true, out down, out var up);
            Check(!down && !up, "Native release cancelled thumb hold");
            c.Step(false, false, true, false, out down, out up); Check(up, "No final release");
        });
        Test("Blocking native clicks leaves gesture clicks operational", () =>
        {
            var c = new CombinedClick(); c.Step(true, false, false, false, out var down, out _);
            Check(!down, "Blocked native click passed through");
            c.Step(false, false, false, true, out down, out _); Check(down, "Gesture blocked");
            Check(c.Reset(), "Reset lost release");
        });
        Test("Resting thumb and tiny tremor do not scroll", () =>
        {
            var s = new ThumbScroll(); s.Step(.1f, true, .01f);
            Check(s.Step(.1f, true, .01f) == 0 && s.Step(.12f, true, .01f) == 0, "Idle scrolling");
        });
        Test("Thumb flex and extension scroll in opposite directions only in UI", () =>
        {
            var s = new ThumbScroll(); s.Step(.2f, true, .01f);
            Check(s.Step(.7f, true, .01f) < 0, "No downward scroll");
            Check(s.Step(.2f, true, .01f) > 0, "No upward scroll");
            Check(s.Step(.9f, false, .01f) == 0, "Scrolled outside UI");
            Check(s.Step(.9f, true, .01f) == 0, "Scrolled on reentry");
        });
        Test("Hold recognition behaves consistently at common frame rates", () =>
        {
            foreach (int rate in new[] { 72, 90, 120, 144 })
            {
                var h = new HoldGesture(); int frame = 0;
                while (!h.Active && frame < rate) { h.Step(true, 1f / rate); frame++; }
                Check(Math.Abs((float)frame / rate - .5f) < .025f, "Frame-rate-dependent timing");
            }
        });
        Test("Invalid finger samples release clicks and cannot poison scrolling", () =>
        {
            var t = new ThumbClick(); t.Step(0, true, out _, out _); t.Step(1, true, out _, out _);
            t.Step(float.NaN, true, out var down, out var up);
            Check(up && !down && !t.Pressed, "Invalid sample retained click");
            var s = new ThumbScroll(); s.Step(.2f, true, .01f);
            Check(s.Step(float.NaN, true, .01f) == 0, "Invalid sample scrolled");
            Check(s.Step(.2f, true, .01f) == 0 && s.Step(.8f, true, .01f) < 0, "Scroll did not recover");
        });
        Console.WriteLine(passed + " recognition tests passed.");
    }
}
